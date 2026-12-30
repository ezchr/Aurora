using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Aureola;

/// Un telefono con la app de Aureola que ya puede manejar esta PC. Cada uno con su llave: se le quita el permiso sin tocar a los demas.
public sealed class Movil { public string Id { get; set; } = ""; public string Nombre { get; set; } = ""; public string Clave { get; set; } = ""; }

/// Aureola desde el telefono, solo en la red de casa. Dos caminos: la app de Aureola, que encuentra esta PC sola y pide permiso con un numero, o una pagina para los demas, que se abre leyendo un codigo. Apagado mientras no se encienda.
/// Lo que puede hacer es lo que se ve en ella: pausar, cambiar, volumen, karaoke y efectos. No ensena archivos, cuentas ni ajustes.
public sealed class Telefono : IDisposable
{
    static readonly int[] Puertos = { 47841, 47842, 47843 }; readonly Ajustes aj; readonly Musica mus; readonly Motor mo; readonly Volumen vol; readonly Biblioteca bib; readonly Control hilo; readonly Action<string, float> orden; CancellationTokenSource fin; TcpListener oye; IPAddress en; public volatile int Puerto; public volatile string Fallo = "";
    /// Un telefono que esta mirando ahora, y lo que suena en el, si es la app.
    public sealed class Visto { public DateTime En; public string Nombre = "", Clave = ""; public string Ti = "", Ar = ""; public bool Toca; public readonly ConcurrentQueue<string> Pide = new(); }
    /// Un telefono que quiere entrar: en los dos sitios sale el mismo numero, y solo entra si aqui se acepta.
    public sealed class Pareja { public string Boleto = "", Id = "", Nombre = "", Numero = "", De = "", Clave = ""; public DateTime En = DateTime.UtcNow; public volatile int Que; /* 0: esperando, 1: si, 2: no */ public bool Viva => Que == 0 && (DateTime.UtcNow - En).TotalSeconds < 90; }
    public volatile Pareja Pide; public Action Piden; readonly ConcurrentDictionary<string, DateTime> noes = new(); readonly ConcurrentDictionary<string, Visto> vistos = new(); readonly ConcurrentDictionary<string, (int N, DateTime En)> malos = new(); byte[] foto; int fotoDe = -1; readonly object kf = new();
    static readonly string Solo = Environment.GetEnvironmentVariable("AUREOLA_TELEFONO"); /* ensayos: solo en esta PC, para que Windows no pregunte nada */ public static readonly string Nombre = (Solo != null ? Environment.GetEnvironmentVariable("AUREOLA_PC") : null) ?? Environment.MachineName;

    public Telefono(Ajustes a, Musica m, Motor o, Volumen v, Biblioteca b, Control h, Action<string, float> ord) { aj = a; mus = m; mo = o; vol = v; bib = b; hilo = h; orden = ord; }
    /// Cuantos telefonos lo estan mirando ahora.
    public int Cuantos => vistos.Count(x => (DateTime.UtcNow - x.Value.En).TotalSeconds < 6); public int SinApp => vistos.Count(x => x.Value.Clave == "" && (DateTime.UtcNow - x.Value.En).TotalSeconds < 6); /// Ese telefono, si esta mirando ahora.
    public Visto Ahora(Movil m) => vistos.TryGetValue(m.Clave, out var x) && (DateTime.UtcNow - x.En).TotalSeconds < 6 ? x : null; public bool Puesto => oye != null;
    public string Direccion => en == null ? "" : $"http://{en}:{Puerto}"; public string Enlace => en == null ? "" : $"{Direccion}/?k={aj.TelefonoClave}";
    static string Clave() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_');
    /// Otro codigo: los telefonos que ya habian entrado se quedan fuera.
    public void OtraClave() { aj.TelefonoClave = Clave(); vistos.Clear(); aj.Guardar(); }
    public void Responder(bool si) { var p = Pide; if (p is not { Viva: true }) return; if (si) { p.Clave = Clave(); aj.Moviles = aj.Moviles.Where(x => x.Id != p.Id).Append(new Movil { Id = p.Id, Nombre = p.Nombre, Clave = p.Clave }).TakeLast(8).ToList(); aj.Guardar(); } else noes[p.De] = DateTime.UtcNow; p.Que = si ? 1 : 2; }
    public void Olvidar(Movil m) { aj.Moviles = aj.Moviles.Where(x => x.Clave != m.Clave).ToList(); vistos.TryRemove(m.Clave, out _); aj.Guardar(); }
    static bool Igual(string a, string b) => b.Length >= 20 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b)); static string Corto(string s, int n) { s = string.Concat((s ?? "").Where(x => !char.IsControl(x))).Trim(); return s.Length > n ? s[..n] : s; }

    /// Se llama cada poco: enciende, apaga, o cambia de direccion si la red cambio.
    public void Mirar()
    {
        if (!aj.Telefono) { if (oye != null) Parar(); return; } if (aj.TelefonoClave.Length < 20) { aj.TelefonoClave = Clave(); aj.Guardar(); } var ip = Solo != null ? IPAddress.Loopback : Casa(); if (oye != null && Equals(ip, en)) return; Parar(); if (ip == null) { Fallo = Di("Esta PC no está en una red de casa."); return; }
        foreach (int p in Solo != null ? new[] { int.Parse(Solo) } : Puertos) try { var o = new TcpListener(ip, p); o.Server.ExclusiveAddressUse = true; o.Start(16); oye = o; en = ip; Puerto = p; Fallo = ""; fin = new(); var t = fin.Token; _ = Task.Run(() => Atender(o, t)); return; } catch (SocketException) { } Fallo = Di("No pude abrir el puerto. Reinicia Aureola.");
    }
    void Parar() { fin?.Cancel(); try { oye?.Stop(); } catch (SocketException) { } oye = null; en = null; vistos.Clear(); }
    /// La direccion de esta PC en la red de casa: la de la tarjeta que sale a internet, si es privada.
    static IPAddress Casa()
    {
        var l = new List<(int, IPAddress)>(); foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue; IPInterfaceProperties q; try { q = n.GetIPProperties(); } catch (NetworkInformationException) { continue; } bool sale = q.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)); foreach (var u in q.UnicastAddresses) if (u.Address.AddressFamily == AddressFamily.InterNetwork && Privada(u.Address)) l.Add(((sale ? 0 : 10) + (n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet ? 0 : 5) + (u.Address.GetAddressBytes()[0] == 169 ? 50 : 0), u.Address)); } return l.OrderBy(x => x.Item1).Select(x => x.Item2).FirstOrDefault();
    }
    static bool Privada(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (IPAddress.IsLoopback(a)) return Solo != null; if (a.AddressFamily != AddressFamily.InterNetwork) return false; var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254; }

    async Task Atender(TcpListener o, CancellationToken t) { using var cupo = new SemaphoreSlim(24); while (!t.IsCancellationRequested) try { var c = await o.AcceptTcpClientAsync(t); if (!await cupo.WaitAsync(0, t)) { c.Dispose(); continue; } _ = Task.Run(async () => { try { await Uno(c, t); } finally { try { cupo.Release(); } catch (ObjectDisposedException) { } } }); } catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; } catch (SocketException) { if (t.IsCancellationRequested) return; await Task.Delay(300); } }
    async Task Uno(TcpClient c, CancellationToken t)
    {
        using (c) try
        {
            c.NoDelay = true; if (c.Client.RemoteEndPoint is not IPEndPoint q || !Privada(q.Address)) return; string de = q.Address.ToString(); if (malos.TryGetValue(de, out var m) && m.N >= 12) { if ((DateTime.UtcNow - m.En).TotalMinutes < 10) return; malos.TryRemove(de, out _); }
            var s = c.GetStream(); for (int vez = 0; vez < 200; vez++)
            {   // la misma conexion sirve para varias peticiones
                var b = new byte[8192]; int k = 0, cab = -1; using var lim = CancellationTokenSource.CreateLinkedTokenSource(t); lim.CancelAfter(vez == 0 ? 5000 : 20000); while (k < b.Length) { int r = await s.ReadAsync(b.AsMemory(k), lim.Token); if (r == 0) return; k += r; cab = Encoding.ASCII.GetString(b, 0, k).IndexOf("\r\n\r\n", StringComparison.Ordinal); if (cab >= 0) break; } if (cab < 0) return;
                var lin = Encoding.ASCII.GetString(b, 0, cab).Split("\r\n"); var pr = lin[0].Split(' '); if (pr.Length != 3) return; string H(string h) => lin.FirstOrDefault(l => l.StartsWith(h + ":", StringComparison.OrdinalIgnoreCase))?[(h.Length + 1)..].Trim(); int.TryParse(H("Content-Length"), out int lar); if (lar is < 0 or > 4000 || cab + 4 + lar > b.Length) return; while (k < cab + 4 + lar) { int r = await s.ReadAsync(b.AsMemory(k), lim.Token); if (r == 0) return; k += r; } string cu = Encoding.UTF8.GetString(b, cab + 4, lar);
                if (H("Host") != $"{en}:{Puerto}" && !(Solo != null && H("Host") == Environment.GetEnvironmentVariable("AUREOLA_HOST")) /* el emulador llega por otra direccion */) { await Da(s, 403, "text/plain", Array.Empty<byte>(), null, lim.Token); return; } // que otra pagina web no pueda hacerse pasar por esta
                string ru = pr[1], cam = ru.Split('?')[0]; if (H("X-Aureola") == "1" && cam is "/hola" or "/pareja") { var (co, re) = Presentar(pr[0], ru, cu, de); await Da(s, co, "application/json", JsonSerializer.SerializeToUtf8Bytes(re), null, lim.Token); if (co != 200) return; continue; } string cl = ru.Contains("?k=") ? ru[(ru.IndexOf("?k=") + 3)..] : H("Cookie")?.Split(';').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("aureola="))?[8..] ?? ""; var movil = aj.Moviles.FirstOrDefault(x => Igual(cl, x.Clave)); bool vale = movil != null || Igual(cl, aj.TelefonoClave);
                if (!vale) { malos.AddOrUpdate(de, (1, DateTime.UtcNow), (_, x) => (x.N + 1, DateTime.UtcNow)); await Da(s, 401, "text/html; charset=utf-8", Encoding.UTF8.GetBytes($"<!doctype html><meta name=viewport content='width=device-width'><body style='background:#16151c;color:#fff;font:18px system-ui;padding:40px;text-align:center'><h2>Aureola</h2>{WebUtility.HtmlEncode(Di("Lee otra vez el código que sale en tu PC, en Ajustes, Teléfono."))}"), null, lim.Token); return; }
                malos.TryRemove(de, out _); var vi = vistos.GetOrAdd(movil?.Clave ?? de, _ => new Visto { Nombre = movil?.Nombre ?? "", Clave = movil?.Clave ?? "" }); vi.En = DateTime.UtcNow; string gal = $"aureola={aj.TelefonoClave}; Max-Age=31536000; Path=/; HttpOnly; SameSite=Strict";
                if (pr[0] == "GET" && cam == "/") await Da(s, 200, "text/html; charset=utf-8", Pagina(), gal, lim.Token);
                else if (H("X-Aureola") != "1" && cam != "/foto") { await Da(s, 403, "text/plain", Array.Empty<byte>(), null, lim.Token); return; }
                else if (pr[0] == "GET" && cam == "/estado") await Da(s, 200, "application/json", JsonSerializer.SerializeToUtf8Bytes(Estado(vi)), null, lim.Token);
                else if (pr[0] == "GET" && cam == "/letra") await Da(s, 200, "application/json", JsonSerializer.SerializeToUtf8Bytes((mus.Letra?.Lineas ?? new()).Select(x => new object[] { Math.Round(x.T, 2), x.S })), null, lim.Token);
                else if (pr[0] == "GET" && cam == "/efectos") await Da(s, 200, "application/json", JsonSerializer.SerializeToUtf8Bytes(Efectos), null, lim.Token);
                else if (pr[0] == "GET" && cam == "/foto") await Da(s, 200, "image/jpeg", Foto() ?? Array.Empty<byte>(), null, lim.Token, true);
                else if (pr[0] == "POST" && cam == "/mio" && movil != null) { Suyo(vi, cu); await Da(s, 200, "application/json", Encoding.ASCII.GetBytes("{}"), null, lim.Token); }
                else if (pr[0] == "POST" && cam == "/orden") { Hacer(cu); await Da(s, 200, "application/json", Encoding.ASCII.GetBytes("{}"), null, lim.Token); }
                else await Da(s, 404, "text/plain", Array.Empty<byte>(), null, lim.Token); if (H("Connection")?.Equals("close", StringComparison.OrdinalIgnoreCase) == true) return;
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or SocketException or ObjectDisposedException) { } catch (Exception e) { Diario.Apuntar("telefono", e); }
    }
    static async Task Da(NetworkStream s, int cod, string tipo, byte[] b, string galleta, CancellationToken t, bool guarda = false)
    {
        var h = $"HTTP/1.1 {cod} {(cod == 200 ? "OK" : cod == 401 ? "Unauthorized" : cod == 403 ? "Forbidden" : cod == 409 ? "Conflict" : "Not Found")}\r\nContent-Type: {tipo}\r\nContent-Length: {b.Length}\r\nCache-Control: {(guarda ? "private, max-age=600" : "no-store")}\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; manifest-src data:\r\n{(galleta != null ? "Set-Cookie: " + galleta + "\r\n" : "")}\r\n"; await s.WriteAsync(Encoding.ASCII.GetBytes(h), t); if (b.Length > 0) await s.WriteAsync(b, t); await s.FlushAsync(t);
    }

    public const string Descarga = "https://github.com/ezchr/Aurora/releases/latest";
    static readonly string[] Efectos = { "Tal cual", "Graves hondos", "Voz clara", "Concierto", "Audio 8D", "Lo-fi", "Radio antigua", "Fiesta al lado", "Tono agudo", "Tono grave", "Catedral", "De noche" };
    byte[] Pagina() { string h = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "web", "telefono.html")); var tx = new Dictionary<string, string> { ["nada"] = Di("No suena nada"), ["pon"] = Di("Pon música en tu PC"), ["voz"] = Di("Voz"), ["efectos"] = Di("Efectos"), ["volumen"] = Di("Volumen"), ["luz"] = Di("Luz"), ["letra"] = Di("Letra"), ["lejos"] = Di("Sin conexión con tu PC"), ["sin"] = Di("Esta canción no tiene letra con tiempos"), ["canta"] = Di("Cantar a pantalla completa"), ["salir"] = Di("Quitar la pantalla completa"), ["mandos"] = Di("Mandos"), ["app"] = Di("Abrir en la app de Aureola") }; return Encoding.UTF8.GetBytes(h.Replace("/*TEXTOS*/null", JsonSerializer.Serialize(tx)).Replace("/*EFECTOS*/null", JsonSerializer.Serialize(Efectos.Select(Di))).Replace("/*ENLACE*/null", JsonSerializer.Serialize($"intent://pc/?u={Uri.EscapeDataString(Enlace)}#Intent;scheme=aureola;package=app.aureola.movil;S.browser_fallback_url={Uri.EscapeDataString(Descarga)};end")).Replace("lang=\"es\"", En ? "lang=\"en\"" : "lang=\"es\"")); }
    object Estado(Visto vi)
    {
        var pide = new List<string>(); while (vi?.Clave != "" && vi.Pide.TryDequeue(out var q)) pide.Add(q); var c = mus.Actual; double ret = aj.Karaoke && c is { SinExtras: false } ? SinVoz.Retraso : 0; int ef = !aj.SonidoOn || aj.Sonido.Plano ? 0 : Array.FindIndex(Efectos, n => HojaRapida.Igual(Sonidos.Ajustados.First(x => x.Nombre == n).S, aj.Sonido)); var pal = mo.PalAhora ?? Paleta.Propia;
        return new { pc = Nombre, pide, ti = c?.Titulo ?? "", ar = c?.Artista ?? "", app = c == null ? "" : c.Proceso == "Aureola" ? "Aureola" : c.App, toca = c?.Sonando == true, pos = Math.Round(Math.Max(0, (c?.Ahora ?? 0) + aj.Desfase - ret), 2), dur = c?.Duracion ?? 0, foto = c?.Portada != null ? c.Serie : -1, vol = Math.Round(vol.Ahora, 3), kar = aj.Karaoke, kq = aj.Karaoke ? mo.KarQue : "", voz = Math.Round(aj.KarVoz, 2), sin = c?.SinExtras == true, ef, luz = aj.LuzOn, gusta = c != null && bib.Gusta(c), frente = mo.Frente, le = mus.Letra is { } l ? l.Lineas.Count + (c?.Clave.GetHashCode() ?? 0) % 100000 : 0, col = pal.Select(p => ColorTranslator.ToHtml(Paleta.Rgb(p))) };
    }
    /// Antes de tener permiso solo se puede saludar y pedirlo. Uno cada vez, y a quien se le dijo que no, no vuelve a molestar en diez minutos.
    (int, object) Presentar(string como, string ru, string cu, string de)
    {
        if (ru == "/hola" && como == "GET") return (200, new { aureola = 1, pc = Nombre, v = Novedades.Mia }); var p = Pide;
        if (como == "GET" && ru.StartsWith("/pareja?b=")) { if (p == null || !Igual(ru[10..], p.Boleto)) return (404, new { }); if (p.Que == 1) { Pide = null; return (200, new { que = "si", clave = p.Clave, pc = Nombre }); } return (200, new { que = p.Viva ? "espera" : "no" }); }
        if (como != "POST" || ru != "/pareja") return (404, new { }); if (noes.TryGetValue(de, out var no) && (DateTime.UtcNow - no).TotalMinutes < 10) return (403, new { }); if (p is { Viva: true } && p.De != de) return (409, new { });
        string id, nom; try { using var j = JsonDocument.Parse(cu); id = Corto(j.RootElement.GetProperty("id").GetString(), 40); nom = Corto(j.RootElement.GetProperty("nombre").GetString(), 28); } catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return (404, new { }); } if (id.Length < 16) return (404, new { });
        p = new Pareja { Boleto = Clave(), Id = id, Nombre = nom == "" ? "Android" : nom, Numero = RandomNumberGenerator.GetInt32(10000).ToString("0000"), De = de }; Pide = p; try { hilo.BeginInvoke(() => Piden?.Invoke()); } catch (InvalidOperationException) { } return (200, new { boleto = p.Boleto, numero = p.Numero, pc = Nombre });
    }
    /// Lo que suena en el telefono, para verlo y pausarlo desde aqui.
    static void Suyo(Visto v, string cu) { try { using var j = JsonDocument.Parse(cu); var r = j.RootElement; string S(string k) => r.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? Corto(x.GetString(), 120) : ""; v.Ti = S("ti"); v.Ar = S("ar"); v.Toca = r.TryGetProperty("toca", out var q) && q.ValueKind == JsonValueKind.True; } catch (Exception e) when (e is JsonException or InvalidOperationException) { } }
    byte[] Foto() { var c = mus.Actual; if (c?.Portada is not { } b) return null; lock (kf) { if (fotoDe == c.Serie && foto != null) return foto; using var ms = new MemoryStream(); lock (b) { using var g = new Bitmap(b, 512, 512); var e = ImageCodecInfo.GetImageEncoders().First(x => x.MimeType == "image/jpeg"); using var p = new EncoderParameters(1); p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L); g.Save(ms, e, p); } fotoDe = c.Serie; return foto = ms.ToArray(); } }
    /// Solo estas ordenes, y solo con numeros dentro de su sitio.
    void Hacer(string cu)
    {
        string q; double x; try { using var j = JsonDocument.Parse(cu); q = j.RootElement.GetProperty("q").GetString(); x = j.RootElement.TryGetProperty("x", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0; } catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return; } if (double.IsNaN(x)) return; float f = (float)Math.Clamp(x, 0, 1);
        void Ui(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } } switch (q)
        {
            case "pausa": case "antes": case "sigue": case "gusta": Ui(() => orden(q, 0)); break; case "ir": Ui(() => orden("ir", f)); break; case "vol": vol.Poner(f); break; case "kar": aj.Karaoke = f > 0.5f; break; case "voz": aj.KarVoz = f; break; case "luz": aj.LuzOn = f > 0.5f; aj.Guardar(); break;
            case "ef": { int i = (int)Math.Clamp(x, 0, Efectos.Length - 1); var s = Sonidos.Ajustados.First(z => z.Nombre == Efectos[i]).S; aj.Sonido = s.Copia(); aj.SonidoOn = !s.Plano; aj.Guardar(); break; } case "cantar": Ui(() => orden("cantar", 0)); break; case "quitar": Ui(() => orden("quitar", 0)); break;
        }
    }
    public void Dispose() => Parar();
}

public sealed partial class Panel
{
    public Telefono Tel; Vortice.Direct2D1.ID2D1Bitmap1 qr; string qrDe = "";
    void PTelefono()
    {
        Cabeza(Di("Teléfono"), 22, 62); aj.Telefono = Fila(Di("Control desde el teléfono"), Di("Pausar, cambiar de canción, volumen, karaoke y efectos desde el sofá"), 22, 100, 576, aj.Telefono); float y = 160; string en = aj.Telefono ? Tel?.Enlace ?? "" : "";
        if (en == "") { if (aj.Telefono && Tel?.Fallo is { Length: > 0 } fa) d.Texto(fa, 22, y, 576, 24, 13.5f, 500, 0, tono); else { y = Renglones(Di("Enciéndelo y conecta tu teléfono: con la app de Aureola en Android, que encuentra esta PC sola, o con una página en cualquier otro, también en iPhone."), 22, y, 560, 14, 0.8f) + 8; Renglones(Di("Solo funciona con el teléfono en el mismo wifi que esta PC. La primera vez, Windows pregunta si deja pasar a Aureola: dile que sí, en redes privadas."), 22, y, 560, 13, 0.55f); } return; }
        if (Tel.Pide is { Viva: true } p)
        {   // un telefono llama a la puerta
            d.Caja(22, y, 576, 118, 16, tono, 0.20f); d.Marco(22, y, 576, 118, 16, tono, 0.9f, 1.5f); d.Texto(Dif($"«{p.Nombre}» quiere conectarse"), 40, y + 14, 360, 26, 17, 650, 0, B); Renglones(Di("Acéptalo solo si en el teléfono sale este mismo número."), 40, y + 42, 330, 13, 0.8f); d.Texto(p.Numero[..2] + " " + p.Numero[2..], 400, y + 16, 180, 50, 40, 750, 2, B); if (Pastilla(Di("Permitir"), 40, y + 78, 130, true, 32)) Tel.Responder(true); if (Pastilla(Di("No"), 180, y + 78, 80, false, 32)) Tel.Responder(false); y += 132;
        }
        else
        {
            d.Caja(22, y, 576, 84, 16, B, 0.06f); d.Texto(Di("Con la app de Aureola"), 40, y + 12, 330, 24, 16, 650, 0, B); Renglones(Dif($"En el teléfono, abre la app, entra en «Tu PC» y toca «{Telefono.Nombre}». Aquí te pedirá permiso."), 40, y + 37, 380, 12.5f, 0.7f); if (Pastilla(Di("Bajar la app"), 452, y + 26, 128, false, 32)) Abrir(Telefono.Descarga); y += 98;
        }
        foreach (var m in aj.Moviles.TakeLast(4).Reverse().ToArray())
        {
            var v = Tel.Ahora(m); d.Punto(34, y + 17, 5, v != null ? Color.FromArgb(84, 214, 164) : B, v != null ? 1 : 0.3f); d.Texto(m.Nombre, 50, y, 190, 34, 14.5f, 600, 0, B); d.Texto(v == null ? Di("Sin conexión ahora") : v.Ti == "" ? Di("Conectado") : v.Ti + (v.Ar == "" ? "" : " · " + v.Ar), 244, y, v is { Ti: not "" } ? 170 : 254, 34, 13, 450, 0, B, 0.65f);
            if (v is { Ti: not "" }) { if (Pastilla(v.Toca ? "❚❚" : "▶", 420, y + 3, 40, false)) { v.Pide.Enqueue("pausa"); v.Toca = !v.Toca; } if (Pastilla("››", 464, y + 3, 40, false)) v.Pide.Enqueue("sig"); } if (Pastilla(Di("Quitar"), 512, y + 3, 86, false)) Tel.Olvidar(m); y += 38;
        }
        if (aj.Moviles.Count == 0) { d.Texto(Di("Todavía no hay ningún teléfono con permiso."), 34, y, 540, 28, 13, 450, 0, B, 0.5f); y += 32; } y += 10; d.Caja(22, y, 576, 1, 0, B, 0.12f); y += 14;
        if (qrDe != en) { qrDe = en; qr?.Dispose(); using var g = new QRCoder.QRCodeGenerator(); using var da = g.CreateQrCode(en, QRCoder.QRCodeGenerator.ECCLevel.M); int n = da.ModuleMatrix.Count; using var b = new Bitmap(n * 8, n * 8, PixelFormat.Format32bppPArgb); using (var gr = Graphics.FromImage(b)) { gr.Clear(Color.White); for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (da.ModuleMatrix[i][j]) gr.FillRectangle(Brushes.Black, j * 8, i * 8, 8, 8); } qr = d.Subir(b); }
        const float Q = 196; d.Caja(22, y, Q, Q, 16, Color.White); d.Dc.DrawBitmap(qr, new Vortice.RawRectF(28, y + 6, 22 + Q - 6, y + Q - 6), 1, Vortice.Direct2D1.BitmapInterpolationMode.Linear, null); float x = 22 + Q + 22, y2 = y + 2; d.Texto(Di("Sin la app, o en iPhone"), x, y2, 350, 26, 16, 650, 0, B); y2 = Renglones(Di("Apunta la cámara del teléfono a este código: se abre una página con los mismos mandos. No hay que instalar nada."), x, y2 + 30, 330, 13, 0.75f); int cu = Tel.SinApp;
        d.Punto(x + 6, y2 + 19, 5, cu > 0 ? Color.FromArgb(84, 214, 164) : B, cu > 0 ? 1 : 0.3f); d.Texto(cu == 0 ? Di("Ningún teléfono ahora") : cu == 1 ? Di("Un teléfono conectado") : Dif($"{cu} teléfonos conectados"), x + 20, y2 + 7, 250, 24, 13, 550, 0, B, 0.85f); d.Texto(Di("¿No abre? Escribe en su navegador:") + " " + Tel.Direccion, x, y2 + 36, 360, 20, 12, 450, 0, B, 0.6f); if (Pastilla(Di("Copiar el enlace"), x, y2 + 64, 136, false, 30)) Pide = "copiar:" + en; if (Pastilla(Di("Cambiar el código"), x + 144, y2 + 64, 138, false, 30)) Tel.OtraClave();
        y += Q + 14; Renglones(Di("Si el teléfono no llega, Windows lo está frenando: busca «Permitir una app a través del Firewall» y marca Aureola en redes privadas. Un teléfono con permiso puede manejar tu música, nada más: ni ve tus archivos ni tus cuentas."), 22, y, 560, 12, 0.5f);
    }
}
