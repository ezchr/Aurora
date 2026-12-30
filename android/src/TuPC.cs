using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;

using OperationCanceledException = System.OperationCanceledException;

namespace Aureola;

/// La PC que se maneja desde el telefono. Se encuentra sola en el wifi de casa y da permiso alli mismo; solo se habla con ella, sin pasar por internet ni por un navegador.
static class PC
{
    // Conexion propia: por su camino normal, Android no deja hablar sin cifrar, y dentro de casa la PC no tiene con que cifrar.
    static readonly HttpClient red = new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(4), PooledConnectionIdleTimeout = TimeSpan.FromSeconds(15) }) { Timeout = TimeSpan.FromSeconds(6) }; public const int P0 = 47841, P1 = 47843;
    public static bool Hay => Ajustes.PcDire != "" && Ajustes.PcClave != ""; public static void Olvida() { Ajustes.PcDire = Ajustes.PcClave = Ajustes.PcNombre = ""; }
    static bool DeCasa(IPAddress a)
    {
        if (a.AddressFamily != AddressFamily.InterNetwork) return false; var b = a.GetAddressBytes();
#if PRUEBAS
        if (b[0] == 127) return true;
#endif
        return b[0] == 10 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254;
    }
    /// Cualquier pagina podria mandar un enlace: solo vale una direccion de red de casa, uno de los puertos de Aureola y una llave con su forma.
    public static bool Lee(string? url, out string dire, out string clave)
    {
        dire = clave = ""; if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != "http" || !IPAddress.TryParse(u.Host, out var ip) || !DeCasa(ip) || u.Port < P0 || u.Port > P1) return false; var m = Regex.Match(u.Query, "^\\?k=([A-Za-z0-9_-]{20,64})$"); if (!m.Success) return false; dire = $"{ip}:{u.Port}"; clave = m.Groups[1].Value; return true;
    }

    static byte[] Json(params (string K, object V)[] v) { using var m = new MemoryStream(); using (var w = new Utf8JsonWriter(m)) { w.WriteStartObject(); foreach (var (k, x) in v) if (x is string s) w.WriteString(k, s); else if (x is bool b) w.WriteBoolean(k, b); else w.WriteNumber(k, Convert.ToDouble(x)); w.WriteEndObject(); } return m.ToArray(); }
    /// Codigo 0: no contesta.
    static async Task<(int, byte[])> Va(string ruta, byte[]? cuerpo, string dire, CancellationToken t = default)
    {
        try { using var q = new HttpRequestMessage(cuerpo == null ? HttpMethod.Get : HttpMethod.Post, $"http://{dire}{ruta}"); q.Headers.TryAddWithoutValidation("X-Aureola", "1"); if (Hay && dire == Ajustes.PcDire) q.Headers.TryAddWithoutValidation("Cookie", "aureola=" + Ajustes.PcClave); if (cuerpo != null) q.Content = new ByteArrayContent(cuerpo); using var r = await red.SendAsync(q, t).ConfigureAwait(false); return ((int)r.StatusCode, await r.Content.ReadAsByteArrayAsync(t).ConfigureAwait(false)); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.IO.IOException or SocketException) { return (0, Array.Empty<byte>()); }
    }
    static JsonElement? Lee(byte[] b) { try { using var j = JsonDocument.Parse(b); return j.RootElement.Clone(); } catch (JsonException) { return null; } }
    public static async Task<(int, JsonElement?)> Pide(string ruta) { var (c, b) = await Va(ruta, null, Ajustes.PcDire); return (c, c == 200 ? Lee(b) : null); }
    public static async Task<byte[]?> Foto(int n) { var (c, b) = await Va("/foto?s=" + n, null, Ajustes.PcDire); return c == 200 && b.Length > 100 ? b : null; }
    public static void Manda(string q, double x = 0) => _ = Va("/orden", Json(("q", q), ("x", x)), Ajustes.PcDire);
    public static async Task<bool> Mio(Cancion? c) => (await Va("/mio", Json(("ti", c?.Titulo ?? ""), ("ar", c?.Artista ?? ""), ("toca", c?.Sonando == true)), Ajustes.PcDire)).Item1 == 200;

    // ---- encontrarla ----
    static HashSet<string> Redes()
    {
        var r = new HashSet<string>(); foreach (string a in new[] { Ajustes.PcDire.Split(':')[0], "8.8.8.8", "192.168.0.1", "10.0.0.1" }) try { if (!IPAddress.TryParse(a, out var ip)) continue; if (a != "8.8.8.8" && a == Ajustes.PcDire.Split(':')[0] && DeCasa(ip)) r.Add(a[..a.LastIndexOf('.')]); using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Connect(ip, 9); /* no manda nada: solo dice por donde saldria */ if ((s.LocalEndPoint as IPEndPoint)?.Address is { } yo && DeCasa(yo)) { string t = yo.ToString(); r.Add(t[..t.LastIndexOf('.')]); } } catch (SocketException) { } return r;
    }
    static async Task<bool> Abre(string ip, int p, int ms, CancellationToken t) { using var c = new TcpClient(); using var lim = CancellationTokenSource.CreateLinkedTokenSource(t); lim.CancelAfter(ms); try { await c.ConnectAsync(ip, p, lim.Token).ConfigureAwait(false); return true; } catch (Exception e) when (e is SocketException or OperationCanceledException) { return false; } }
    /// Llama a cada puerta de la red de casa y avisa de las que contestan como Aureola. Primero deprisa; si no sale ninguna, otra vez con mas paciencia, que hay telefonos y redes lentos.
    public static async Task Explora(Action<string, string> halla, CancellationToken t)
    {
        var redes = Redes(); var ips = redes.SelectMany(r => Enumerable.Range(1, 254).Select(n => r + "." + n)).ToList();
#if PRUEBAS
        ips.Insert(0, "127.0.0.1");
#endif
        using var cupo = new SemaphoreSlim(64); int van = 0; async Task Una(string ip, int p, int ms) { try { await cupo.WaitAsync(t).ConfigureAwait(false); } catch (OperationCanceledException) { return; } try { if (!await Abre(ip, p, ms, t).ConfigureAwait(false)) return; var (c, b) = await Va("/hola", null, $"{ip}:{p}", t).ConfigureAwait(false); if (c == 200 && Lee(b) is { } j && j.TryGetProperty("aureola", out _) && Interlocked.Increment(ref van) > 0) halla($"{ip}:{p}", S(j, "pc")); } finally { cupo.Release(); } }
        await Task.WhenAll(ips.Select(x => Una(x, P0, 900))).ConfigureAwait(false); if (van == 0 && !t.IsCancellationRequested) await Task.WhenAll(ips.Select(x => Una(x, P0, 3000))).ConfigureAwait(false); if (!t.IsCancellationRequested) await Task.WhenAll(ips.SelectMany(x => new[] { Una(x, P0 + 1, 900), Una(x, P1, 900) })).ConfigureAwait(false);
    }
    /// El router le cambio la direccion: se busca otra vez, y vale la que acepte la llave que ya tenemos.
    public static async Task<bool> Rebusca()
    {
        string antes = Ajustes.PcDire; using var fin = new CancellationTokenSource(TimeSpan.FromSeconds(28)); var van = new System.Collections.Concurrent.ConcurrentBag<string>(); await Explora((d, _) => van.Add(d), fin.Token); foreach (var d in van) { if (!Hay) return false; Ajustes.PcDire = d; if ((await Va("/estado", null, d)).Item1 == 200) return true; } if (Hay) Ajustes.PcDire = antes; return false;
    }

    // ---- pedir permiso ----
    static string Yo { get { if (Ajustes.MiId.Length < 32) Ajustes.MiId = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)); return Ajustes.MiId; } }
    static string MiNombre { get { string? n = null; try { n = Settings.Global.GetString(global::Android.App.Application.Context.ContentResolver, "device_name"); } catch (Exception) { } return string.IsNullOrWhiteSpace(n) ? Build.Model ?? "Android" : n; } }
    /// numero avisa de lo que hay que comprobar en la PC. Devuelve "" si entro, o por que no.
    public static async Task<string> Entra(string dire, Action<string> numero, CancellationToken t)
    {
        var (c, b) = await Va("/pareja", Json(("id", Yo), ("nombre", MiNombre)), dire, t); if (c == 403) return Di("Tu PC dijo que no. Prueba otra vez en diez minutos."); if (c == 409) return Di("Otro teléfono está pidiendo permiso ahora. Prueba en un minuto."); if (c != 200 || Lee(b) is not { } j) return Di("Tu PC no contesta."); string bo = S(j, "boleto"); numero(S(j, "numero"));
        for (int i = 0, mal = 0; i < 140 && !t.IsCancellationRequested; i++) { try { await Task.Delay(700, t); } catch (TaskCanceledException) { break; } var (c2, b2) = await Va("/pareja?b=" + bo, null, dire, t); if (c2 == 0) { if (++mal > 5) return Di("Tu PC no contesta."); continue; } mal = 0; if (c2 != 200 || Lee(b2) is not { } r) return Di("El permiso caducó. Prueba otra vez."); string q = S(r, "que"); if (q == "espera") continue; if (q != "si") return Di("En tu PC no se aceptó."); Ajustes.PcDire = dire; Ajustes.PcNombre = S(r, "pc"); Ajustes.PcClave = S(r, "clave"); return ""; } return Di("El permiso caducó. Prueba otra vez.");
    }
    public static string S(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : ""; public static double N(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0; public static bool B(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
}

/// Lo que dice la PC de si misma, una vez por segundo.
sealed class EstadoPC
{
    public string Pc = "", Ti = "", Ar = "", App = "", Kq = ""; public bool Toca, Kar, Luz, Gusta, Frente; public double Pos, Dur, En; public float Vol, Voz; public int Foto, Ef, Le; public Color Co = Piel.Viva; public List<string> Pide = new();
    public double Ahora => Math.Clamp(Pos + (Toca ? Oido.Reloj - En : 0), 0, Dur > 0 ? Dur : 1e9);
    public static EstadoPC De(JsonElement j)
    {
        var e = new EstadoPC { Pc = PC.S(j, "pc"), Ti = PC.S(j, "ti"), Ar = PC.S(j, "ar"), App = PC.S(j, "app"), Kq = PC.S(j, "kq"), Toca = PC.B(j, "toca"), Kar = PC.B(j, "kar"), Luz = PC.B(j, "luz"), Gusta = PC.B(j, "gusta"), Frente = PC.B(j, "frente"), Pos = PC.N(j, "pos"), Dur = PC.N(j, "dur"), Vol = (float)PC.N(j, "vol"), Voz = (float)PC.N(j, "voz"), Foto = (int)PC.N(j, "foto"), Ef = (int)PC.N(j, "ef"), Le = (int)PC.N(j, "le"), En = Oido.Reloj };
        if (j.TryGetProperty("pide", out var p) && p.ValueKind == JsonValueKind.Array) foreach (var x in p.EnumerateArray()) if (x.GetString() is "pausa" or "sig") e.Pide.Add(x.GetString()!); if (j.TryGetProperty("col", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() > 1) try { var k = Color.ParseColor(c[1].GetString()); float l = 0.3f * k.R + 0.59f * k.G + 0.11f * k.B, q = l < 150 ? (150 - l) / (255 - l) : 0; int M(int v) => (int)(v + (255 - v) * q); e.Co = new Color(M(k.R), M(k.G), M(k.B)); } catch (Java.Lang.IllegalArgumentException) { } return e;
    }
}

/// La pestana «Tu PC».
public sealed partial class Inicio
{
    EstadoPC? pc; int late, pcMal, pcTab, pcVe = -1; bool pcSinLlave, pcBuscando; Action? pcPinta, pcTic; Bitmap? pcFoto; int pcFotoDe = -9, pcLetraDe = -9; List<(double T, string S)> pcLetra = new(); List<string> pcEfectos = new(); static readonly string[] Efectos_ = { "Tal cual", "Graves hondos", "Voz clara", "Concierto", "Audio 8D", "Lo-fi", "Radio antigua", "Fiesta al lado", "Tono agudo", "Tono grave", "Catedral", "De noche" }; /* los que conoce esta version, para traducirlos; la lista de verdad la da la PC */ CancellationTokenSource? pcFin; static readonly Color Oscuro = new(18, 17, 26);
    int PcEstado => !PC.Hay ? 0 : pcSinLlave ? 3 : pc != null ? 1 : 2; /* 0: elegir, 1: mandos, 2: no contesta todavia, 3: le quitaron el permiso */

    /// aureola://pc?u=... : lo manda la pagina que sale al leer el codigo de la PC con la camara.
    void Enlaza(Intent? i)
    {
        var d = i?.Data; if (i?.Action != Intent.ActionView || d?.Scheme != "aureola") return; i.SetData(null); if (!PC.Lee(d.GetQueryParameter("u"), out string di, out string cl)) { Toast.MakeText(this, Di("Ese código no es de Aureola."), ToastLength.Long)!.Show(); return; }
        void Pon() { Ajustes.PcDire = di; Ajustes.PcClave = cl; Ajustes.PcNombre = ""; pag = 4; pc = null; pcSinLlave = false; pcMal = 0; Arma(); Late(); } if (!PC.Hay || Ajustes.PcClave == cl) { h.Post(Pon); return; }
        new AlertDialog.Builder(this).SetTitle(Di("¿Cambiar de PC?"))!.SetMessage(Di("Aureola dejará de manejar la PC de antes y manejará la del código que acabas de leer."))!.SetPositiveButton(Di("Cambiar"), (_, _) => Pon())!.SetNegativeButton(Di("Cancelar"), (_, _) => { })!.Show();
    }

    /// Mientras la app esta abierta, los dos se hablan: el telefono manda y ve lo de la PC, y la PC ve y para lo del telefono.
    async void Late()
    {
        int yo = ++late; string dicho = "?"; for (int n = 0; yo == late && visible && PC.Hay && !IsDestroyed; n++)
        {
            var k = Musica.Actual; string mio = k == null ? "" : k.Titulo + "\n" + k.Artista + "\n" + k.Sonando; if ((mio != dicho || n % 10 == 0) && await PC.Mio(k)) dicho = mio; var (co, j) = await PC.Pide("/estado"); if (yo != late || IsDestroyed) return;
            if (co == 200 && j is { } e) { pc = Junta(EstadoPC.De(e)); pcMal = 0; pcSinLlave = false; if (pc.Pc != "" && pc.Pc != Ajustes.PcNombre) Ajustes.PcNombre = pc.Pc; if (Musica.Actual != null) foreach (var q in pc.Pide) Musica.Manda(q); if (pag == 4) Trae(); }
            else if (co == 401) { pc = null; pcSinLlave = true; PintaPC(); return; }
            else if (++pcMal >= 3) { pc = null; if (pcMal % 12 == 3 && pag == 4) { pcBuscando = true; PintaPC(); bool si = await PC.Rebusca(); if (yo != late) return; pcBuscando = false; if (si) pcMal = 0; } }
            PintaPC(); await Task.Delay(pag != 4 ? 2500 : pc == null ? 1800 : 850);
        }
    }
    void PintaPC() { if (pag != 4 || IsDestroyed) return; if (PcEstado != pcVe) { Arma(); return; } pcPinta?.Invoke(); }
    /// La portada, la letra y los efectos se piden solo cuando cambian.
    async void Trae()
    {
        var e = pc; if (e == null) return; if (e.Foto != pcFotoDe) { pcFotoDe = e.Foto; var b = e.Foto < 0 ? null : await PC.Foto(e.Foto); if (pcFotoDe != e.Foto) return; pcFoto = b == null ? null : await BitmapFactory.DecodeByteArrayAsync(b, 0, b.Length); PintaPC(); }
        if (e.Le != pcLetraDe) { pcLetraDe = e.Le; var (c, j) = await PC.Pide("/letra"); if (c != 200 || j is not { } l) { pcLetraDe = -9; return; } pcLetra = l.EnumerateArray().Where(x => x.GetArrayLength() == 2).Select(x => (x[0].GetDouble(), x[1].GetString() ?? "")).ToList(); if (pag == 4 && pcTab == 1) Arma(); }
        if (pcEfectos.Count == 0) { var (c, j) = await PC.Pide("/efectos"); if (c == 200 && j is { } l) { pcEfectos = l.EnumerateArray().Select(x => x.GetString() ?? "").ToList(); if (pag == 4 && pcTab == 0) Arma(); } }
    }

    void PagPC(LinearLayout c) { pcVe = PcEstado; if (pcVe == 0) Elige(c); else if (pcVe == 1) Mandos(c); else NoEsta(c); if (pcVe != 0) CabezaPC(c); }
    /// Con que PC se habla, y como dejar de hacerlo.
    void CabezaPC(LinearLayout c) => c.AddView(Piel.Pon(Piel.Carton(this, Piel.Linea_(this, Ajustes.PcNombre == "" ? Di("Tu PC") : Ajustes.PcNombre, pc != null ? Di("Conectada por tu wifi") : Di("Sin conexión"), Piel.Boton(this, Di("Olvidar"), () => { new AlertDialog.Builder(this).SetTitle(Di("¿Olvidar esta PC?"))!.SetMessage(Di("Para volver a manejarla habrá que pedirle permiso otra vez."))!.SetPositiveButton(Di("Olvidar"), (_, _) => { late++; PC.Olvida(); pc = null; pcSinLlave = false; pcFotoDe = pcLetraDe = -9; pcEfectos.Clear(); Arma(); })!.SetNegativeButton(Di("Cancelar"), (_, _) => { })!.Show(); }, false))), ar: 22));

    // ---- sin PC: buscarla y pedirle permiso ----
    async void Elige(LinearLayout c)
    {
        Titulo(c, Di("Tu PC")); c.AddView(Piel.Nota(this, Di("Maneja desde aquí la música de tu ordenador: pausa, cambia de canción, sube el volumen, canta o sigue la letra. Y desde la PC, la de tu teléfono."))); var es = Piel.Texto(this, Di("Buscando en tu wifi…"), 16, Piel.Tx, Piel.Medio); var gi = new ProgressBar(this) { Indeterminate = true }; gi.IndeterminateTintList = ColorStateList.ValueOf(Piel.Viva); var fi = Piel.Fila(this, Piel.Pon(gi, Dp(26), Dp(26)), Piel.Pon(es, 0, -2, 1, 14)); fi.SetPadding(0, Dp(16), 0, Dp(16)); var ca = Piel.Carton(this, fi); c.AddView(ca);
        var otra = Piel.Pon(Piel.Boton(this, Di("Buscar otra vez"), Arma, false), ar: 12); otra.Visibility = ViewStates.Gone; c.AddView(otra); c.AddView(Piel.Rotulo(this, Di("¿No sale?"))); string[] pasos = { Di("Abre Aureola en la PC, entra en Ajustes, Teléfono, y enciende el control."), Di("El teléfono y la PC tienen que estar en el mismo wifi."), Di("Si Windows preguntó por el firewall, tiene que estar permitido en redes privadas.") };
        var l = Piel.Carton(this); for (int i = 0; i < pasos.Length; i++) { if (i > 0) l.AddView(Piel.Raya(this)); var n = Piel.Texto(this, (i + 1).ToString(), 15, Oscuro, Piel.Fuerte, GravityFlags.Center); n.Background = Piel.Caja(Piel.Viva, 15); var f = Piel.Fila(this, Piel.Pon(n, Dp(30), Dp(30)), Piel.Pon(Piel.Texto(this, pasos[i], 15, Piel.Tx), 0, -2, 1, 14)); f.SetPadding(0, Dp(14), 0, Dp(14)); l.AddView(f); } c.AddView(l); c.AddView(Piel.Nota(this, Di("Todo queda en tu casa: no pasa por internet.")));
        var fin = pcFin = new CancellationTokenSource(); int van = 0; await Task.Run(() => PC.Explora((dire, nom) => h.Post(() => { if (fin.IsCancellationRequested || IsDestroyed) return; van++; ca.AddView(Piel.Raya(this), 0); ca.AddView(Piel.Linea_(this, nom == "" ? dire : nom, Di("Tiene Aureola abierta"), Piel.Boton(this, Di("Conectar"), () => Llama(dire, nom)), null), 0); es.Text = Di("Buscando más…"); }), fin.Token)); if (fin.IsCancellationRequested || IsDestroyed) return;
        h.Post(() => { if (fin.IsCancellationRequested) return; gi.Visibility = ViewStates.Gone; otra.Visibility = ViewStates.Visible; if (van == 0) es.Text = Di("No encontré ninguna PC con Aureola."); else { int k = ca.IndexOfChild(fi); ca.RemoveViewAt(k); if (k > 0) ca.RemoveViewAt(k - 1); /* con su raya */ } });
    }
    async void Llama(string dire, string nom)
    {
        pcFin?.Cancel(); var fin = pcFin = new CancellationTokenSource(); pcPinta = null; hueco!.RemoveAllViews(); var nu = Piel.Texto(this, "", 58, Piel.Tx, Piel.Titulo, GravityFlags.Center); var ti = Piel.Texto(this, Di("Llamando a {0}…").Replace("{0}", nom), 21, Piel.Tx, Piel.Fuerte, GravityFlags.Center); var ex = Piel.Texto(this, "", 15.5f, Piel.Tx2, null, GravityFlags.Center); var l = Piel.Col(this, ti, Piel.Pon(nu, ar: 26), Piel.Pon(ex, ar: 26), Piel.Pon(Piel.Boton(this, Di("Cancelar"), Arma, false), ar: 34)); l.SetGravity(GravityFlags.Center); l.SetPadding(Dp(34), 0, Dp(34), 0); hueco.AddView(l, new FrameLayout.LayoutParams(-1, -1));
        string mal = await PC.Entra(dire, n => { nu.Text = n.Length == 4 ? n[..2] + " " + n[2..] : n; nu.ContentDescription = n; ti.Text = Di("Acepta en {0}").Replace("{0}", nom); ex.Text = Di("En la pantalla de la PC salió una ventana de Aureola. Si el número es este mismo, pulsa «Permitir»."); }, fin.Token); if (fin.IsCancellationRequested || IsDestroyed) return;
        if (mal != "") { Toast.MakeText(this, mal, ToastLength.Long)!.Show(); Arma(); return; } pc = null; pcSinLlave = false; pcMal = 0; Arma(); Late();
    }

    // ---- con PC, pero no contesta ----
    void NoEsta(LinearLayout c)
    {
        Titulo(c, Di("Tu PC")); if (pcVe == 3) { c.AddView(Piel.Carton(this, Piel.Linea_(this, Di("Tu PC le quitó el permiso a este teléfono"), Di("Puedes volver a pedirlo."), null))); c.AddView(Piel.Pon(Piel.Boton(this, Di("Pedir permiso otra vez"), () => { PC.Olvida(); pcSinLlave = false; Arma(); }), ar: 12)); return; }
        var t = Piel.Texto(this, "", 16.5f, Piel.Tx, Piel.Medio); var x = Piel.Texto(this, "", 13.5f, Piel.Tx2); var gi = new ProgressBar(this) { Indeterminate = true }; gi.IndeterminateTintList = ColorStateList.ValueOf(Piel.Viva); var f = Piel.Fila(this, Piel.Pon(gi, Dp(26), Dp(26)), Piel.Pon(Piel.Col(this, t, Piel.Pon(x, ar: 4)), 0, -2, 1, 14)); f.SetPadding(0, Dp(16), 0, Dp(16)); c.AddView(Piel.Carton(this, f)); pcPinta = () => { t.Text = pcBuscando ? Di("Buscando tu PC en el wifi…") : pcMal < 3 ? Di("Conectando…") : Di("No encuentro tu PC"); x.Text = pcMal < 3 && !pcBuscando ? "" : Di("Tiene que estar encendida, con Aureola abierta, el control del teléfono puesto y en el mismo wifi. En cuanto aparezca, sigo solo."); x.Visibility = x.Text == "" ? ViewStates.Gone : ViewStates.Visible; }; pcPinta();
    }

    // ---- los mandos ----
    FrameLayout Redondo(char ic, float dp, float ico, Action a, string que, out Dibujito di, Color fondo, Color co) { di = new Dibujito(this, ic, co); var f = new FrameLayout(this) { ContentDescription = que, Clickable = true, Focusable = true, Background = Piel.Tacto(fondo, dp / 2) }; f.AddView(di, new FrameLayout.LayoutParams(Dp(ico), Dp(ico), GravityFlags.Center)); f.Click += (_, _) => { f.PerformHapticFeedback(FeedbackConstants.VirtualKey); a(); }; return Piel.Pon(f, Dp(dp), Dp(dp)); }
    SeekBar Tira(int max, string que, Action<int, bool> mueve) { var b = new SeekBar(this) { Max = max, ContentDescription = que }; b.SetPadding(Dp(8), 0, Dp(8), 0); b.ProgressBackgroundTintList = ColorStateList.ValueOf(new Color(120, 117, 140)); b.ProgressTintList = b.ThumbTintList = ColorStateList.ValueOf(Piel.Viva); b.ProgressChanged += (_, e) => { if (e.FromUser) mueve(e.Progress, false); }; b.StopTrackingTouch += (_, _) => mueve(b.Progress, true); return b; }
    static string Hora(double s) => $"{(int)s / 60}:{(int)s % 60:00}"; double volDado = -9; readonly Dictionary<string, double> tocado = new(); /* lo que se acaba de tocar no se pisa con lo que la PC decia antes */ bool Suelto(string q) => !tocado.TryGetValue(q, out var t) || Oido.Reloj - t > 1.6; void Toca(string q) => tocado[q] = Oido.Reloj;
    void Mandos(LinearLayout c)
    {
        c.AddView(Piel.Fichas(this, new[] { Di("Mandos"), Di("Letra") }, pcTab, i => { pcTab = i; Arma(); })); if (pcTab == 1) { Verso(c); return; }
        var dm = Resources!.DisplayMetrics!; int la = Math.Min(Math.Min(dm.WidthPixels, dm.HeightPixels) - Dp(96), Dp(300)); var im = new ImageView(this) { ContentDescription = Di("Portada") }; im.SetScaleType(ImageView.ScaleType.CenterCrop); var cara = new FrameLayout(this) { Background = Piel.Caja(Piel.Carta, 22), ClipToOutline = true }; cara.AddView(new Dibujito(this, Iconos.Nota, Piel.Linea), new FrameLayout.LayoutParams(Dp(84), Dp(84), GravityFlags.Center)); cara.AddView(im, new FrameLayout.LayoutParams(-1, -1)); var lp = new LinearLayout.LayoutParams(la, la) { Gravity = GravityFlags.CenterHorizontal, TopMargin = Dp(10) }; c.AddView(cara, lp);
        var ti = Piel.Texto(this, "", 21, Piel.Tx, Piel.Fuerte); ti.SetMaxLines(1); ti.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End; var ar = Piel.Texto(this, "", 15, Piel.Tx2); ar.SetMaxLines(1); ar.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End; var co = Redondo(Iconos.Corazon, 46, 24, () => { if (pc == null) return; pc.Gusta = !pc.Gusta; Toca("gusta"); PC.Manda("gusta"); pcPinta?.Invoke(); }, Di("Me gusta"), out var dc, Color.Transparent, Piel.Tx2); c.AddView(Piel.Pon(Piel.Fila(this, Piel.Pon(Piel.Col(this, ti, Piel.Pon(ar, ar: 3)), 0, -2, 1), co), ar: 18));
        var t1 = Piel.Texto(this, "0:00", 12.5f, Piel.Tx2); var t2 = Piel.Texto(this, "0:00", 12.5f, Piel.Tx2, null, GravityFlags.End); var ir = Tira(1000, Di("Avance"), (v, fin) => { if (pc == null || pc.Dur <= 0) return; Toca("ir"); t1.Text = Hora(v / 1000.0 * pc.Dur); if (!fin) return; pc.Pos = v / 1000.0 * pc.Dur; pc.En = Oido.Reloj; PC.Manda("ir", v / 1000.0); }); c.AddView(Piel.Pon(ir, -1, Dp(38), ar: 8)); c.AddView(Piel.Fila(this, Piel.Pon(t1, 0, -2, 1, 6), Piel.Pon(t2, 0, -2, 1, 0, 0, 6)));
        void Orden(string q) { PC.Manda(q); h.PostDelayed(() => { if (pag == 4) _ = Ya(); }, 350); } var an = Redondo(Iconos.Ant, 60, 30, () => Orden("antes"), Di("Anterior"), out _, Color.Transparent, Piel.Tx); var pa = Redondo(Iconos.Pausa, 78, 34, () => { if (pc == null) return; pc.Pos = pc.Ahora; pc.En = Oido.Reloj; pc.Toca = !pc.Toca; Toca("toca"); Orden("pausa"); pcPinta?.Invoke(); }, Di("Pausa"), out var dp, Piel.Viva, Oscuro); var si = Redondo(Iconos.Sig, 60, 30, () => Orden("sigue"), Di("Siguiente"), out _, Color.Transparent, Piel.Tx); foreach (var x in new[] { an, si }) { var q = (LinearLayout.LayoutParams)x.LayoutParameters!; q.LeftMargin = q.RightMargin = Dp(20); } var bo = Piel.Fila(this, an, pa, si); bo.SetGravity(GravityFlags.Center); c.AddView(Piel.Pon(bo, ar: 10));
        var vo = Tira(100, Di("Volumen"), (v, fin) => { Toca("vol"); if (fin || Oido.Reloj - volDado > 0.09) { volDado = Oido.Reloj; PC.Manda("vol", v / 100.0); } }); c.AddView(Piel.Pon(Piel.Fila(this, Piel.Pon(new Dibujito(this, Iconos.Volumen, Piel.Tx2), Dp(24), Dp(24), 0, 4), Piel.Pon(vo, 0, Dp(40), 1, 6)), ar: 14)); c.AddView(Piel.Nota(this, Di("Los botones de volumen del teléfono también mueven el de la PC.")));
        var vz = Tira(100, Di("Voz que queda"), (v, fin) => { Toca("voz"); PC.Manda("voz", v / 100.0); }); var kq = Piel.Texto(this, "", 13.5f, Piel.Tx2); var ca = Piel.Boton(this, "", () => { if (pc == null) return; bool fr = pc.Frente; pc.Frente = !fr; Toca("frente"); PC.Manda(fr ? "quitar" : "cantar"); pcPinta?.Invoke(); }); var mas = Piel.Col(this, kq, Piel.Pon(Piel.Fila(this, Piel.Texto(this, Di("Voz"), 14, Piel.Tx2), Piel.Pon(vz, 0, Dp(38), 1, 8)), ar: 4), Piel.Pon(ca, ar: 6, ab: 14)); bool sy = false; Switch kl, sl; var ka = Piel.Linea_(this, Di("Karaoke"), Di("Quita la voz de lo que suena en la PC."), kl = Piel.Llave(this, pc?.Kar == true, s => { if (sy || pc == null) return; pc.Kar = s; pc.Kq = ""; Toca("kar"); PC.Manda("kar", s ? 1 : 0); pcPinta?.Invoke(); }, Di("Karaoke")), () => kl!.Toggle()); c.AddView(Piel.Carton(this, ka, mas, Piel.Raya(this), Piel.Linea_(this, Di("Luz del borde"), "", sl = Piel.Llave(this, pc?.Luz == true, s => { if (sy || pc == null) return; pc.Luz = s; Toca("luz"); PC.Manda("luz", s ? 1 : 0); }, Di("Luz del borde")), () => sl!.Toggle())));
        Action<int>? efe = null; if (pcEfectos.Count > 0) { c.AddView(Piel.Rotulo(this, Di("Efectos"))); var fx = (ViewGroup)Piel.Fichas(this, pcEfectos.Select(Di).ToArray(), pc?.Ef ?? 0, i => { if (pc != null) pc.Ef = i; Toca("ef"); PC.Manda("ef", i); efe?.Invoke(i); }); c.AddView(fx); int puesto = pc?.Ef ?? 0; efe = k => { if (k == puesto) return; puesto = k; for (int i = 0; i < fx.ChildCount; i++) if (fx.GetChildAt(i) is TextView v) { bool es = i == k; v.Background = Piel.Tacto(es ? Piel.Viva : Piel.Carta2, 20); v.SetTextColor(es ? Oscuro : Piel.Tx); v.Selected = es; } }; }
        Bitmap? foto = null; Color tinte = Color.Transparent; bool? va = null; pcPinta = () =>
        {
            var e = pc; if (e == null) return; bool hay = e.Ti != ""; ti.Text = hay ? e.Ti : Di("No suena nada"); ar.Text = hay ? e.Ar != "" ? e.Ar : e.App : Di("Pon música en tu PC"); if (foto != pcFoto) { foto = pcFoto; im.SetImageBitmap(foto); } dc.Co = e.Gusta ? e.Co : Piel.Tx2; dc.Invalidate(); if (va != e.Toca) { va = e.Toca; ((FrameLayout)pa).RemoveAllViews(); dp = new Dibujito(this, e.Toca ? Iconos.Pausa : Iconos.Toca, Oscuro); ((FrameLayout)pa).AddView(dp, new FrameLayout.LayoutParams(Dp(34), Dp(34), GravityFlags.Center)); pa.ContentDescription = e.Toca ? Di("Pausa") : Di("Reproducir"); cara.Animate()!.ScaleX(e.Toca ? 1 : 0.92f)!.ScaleY(e.Toca ? 1 : 0.92f)!.SetDuration(320)!.Start(); }
            if (tinte != e.Co) { tinte = e.Co; var tl = ColorStateList.ValueOf(e.Co); foreach (var b in new[] { ir, vo, vz }) b.ProgressTintList = b.ThumbTintList = tl; pa.Background = Piel.Tacto(e.Co, 39); } if (Suelto("vol") && e.Vol >= 0) vo.Progress = (int)MathF.Round(e.Vol * 100); if (Suelto("voz")) vz.Progress = (int)MathF.Round(e.Voz * 100); sy = true; if (Suelto("kar") && kl.Checked != e.Kar) kl.Checked = e.Kar; if (Suelto("luz") && sl.Checked != e.Luz) sl.Checked = e.Luz; sy = false; mas.Visibility = e.Kar ? ViewStates.Visible : ViewStates.Gone; kq.Text = e.Kq; ca.Text = e.Frente ? Di("Quitar la pantalla completa") : Di("Cantar a pantalla completa"); if (Suelto("ef")) efe?.Invoke(e.Ef); t2.Text = Hora(e.Dur);
        }; pcTic = () => { if (pc is not { } e || !Suelto("ir")) return; ir.Progress = e.Dur > 0 ? (int)(1000 * e.Ahora / e.Dur) : 0; t1.Text = Hora(e.Ahora); }; pcPinta(); Tic();
    }
    /// Lo que se acaba de tocar aqui manda un momento sobre lo que dice la PC, que puede ser de justo antes.
    EstadoPC Junta(EstadoPC n) { if (pc is not { } a || a.Ti != n.Ti) return n; if (!Suelto("toca")) n.Toca = a.Toca; if (!Suelto("kar")) { n.Kar = a.Kar; if (n.Kq == "") n.Kq = a.Kq; } if (!Suelto("luz")) n.Luz = a.Luz; if (!Suelto("gusta")) n.Gusta = a.Gusta; if (!Suelto("frente")) n.Frente = a.Frente; if (!Suelto("ef")) n.Ef = a.Ef; if (!Suelto("vol")) n.Vol = a.Vol; if (!Suelto("voz")) n.Voz = a.Voz; if (!Suelto("ir")) n.Pos = a.Ahora; return n; }
    /// Pregunta ya, sin esperar al siguiente latido: para que un boton se note.
    async Task Ya() { var (co, j) = await PC.Pide("/estado"); if (co != 200 || j is not { } x || IsDestroyed || pag != 4) return; var n = EstadoPC.De(x); if (Musica.Actual != null) foreach (var q in n.Pide) Musica.Manda(q); pc = Junta(n); Trae(); PintaPC(); }
    int tic; void Tic() { int yo = ++tic; void Una() { if (yo != tic || IsDestroyed || !visible) return; pcTic?.Invoke(); h.PostDelayed(Una, 200); } Una(); }

    // ---- la letra de la PC ----
    void Verso(LinearLayout c)
    {
        if (pcLetra.Count == 0) { c.AddView(Piel.Pon(Piel.Texto(this, pc?.Ti is null or "" ? Di("No suena nada") : Di("Esta canción no tiene letra con tiempos."), 18, Piel.Tx2, null, GravityFlags.Center), ar: 60, ab: 60)); pcPinta = () => { }; return; }
        c.AddView(Piel.Nota(this, Di("Toca una línea para saltar a ella."))); var li = new List<TextView>(); foreach (var (t, s) in pcLetra) { double q = t; var v = Piel.Texto(this, s == "" ? "♪" : s, 25, Piel.Tx, Piel.Fuerte); v.Alpha = 0.32f; v.SetPadding(0, Dp(9), 0, Dp(9)); v.Clickable = true; v.Click += (_, _) => { if (pc is not { Dur: > 0 } e) return; e.Pos = q + 0.05; e.En = Oido.Reloj; Toca("ir"); PC.Manda("ir", (q + 0.05) / e.Dur); }; li.Add(v); c.AddView(v); }
        int va = -1; double tocada = -9; sc!.Touch += (_, e) => { tocada = Oido.Reloj; e.Handled = false; }; pcPinta = () => { }; pcTic = () => { if (pc is not { } e) return; double a = e.Ahora + 0.1; int i = pcLetra.FindLastIndex(x => x.T <= a); if (i == va || i >= li.Count) return; if (va >= 0 && va < li.Count) { li[va].SetTextColor(Piel.Tx); li[va].Animate()!.Alpha(0.32f)!.SetDuration(260)!.Start(); } va = i; if (i < 0) return; li[i].Animate()!.Alpha(1)!.SetDuration(200)!.Start(); li[i].SetTextColor(e.Co); if (Oido.Reloj - tocada > 4) sc?.SmoothScrollTo(0, Math.Max(0, li[i].Top - sc.Height * 2 / 5)); }; Tic();
    }

    /// Con los mandos de la PC a la vista, las teclas de volumen del telefono mueven el de la PC.
    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (pag != 4 || pc is not { } s || e?.KeyCode is not (Keycode.VolumeUp or Keycode.VolumeDown)) return base.DispatchKeyEvent(e); if (e.Action == KeyEventActions.Down) { s.Vol = Math.Clamp(s.Vol + (e.KeyCode == Keycode.VolumeUp ? 0.05f : -0.05f), 0, 1); tocado.Remove("vol"); pcPinta?.Invoke(); Toca("vol"); PC.Manda("vol", s.Vol); } return true;
    }
}
