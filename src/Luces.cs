using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Aureola;

/// Las luces de verdad: teclado, raton, ventiladores, memoria y placa, a traves de OpenRGB; y tiras de LED con WLED, por la red de casa.
/// Siguen los colores de la portada y los golpes de la musica. Al parar, cada aparato vuelve al modo que tenia.
public sealed class Luces : IDisposable
{
    public const string Bajar = "https://openrgb.org/releases.html"; public static readonly string[] Modos = { "Colores que fluyen", "Ecualizador", "Golpes" };
    public sealed class Aparato { public string Nombre = "", Clase = "", De = ""; public int N, Id, Ancho; public Vector2[] Sitio; public string Clave => De + "|" + Nombre; internal byte[] Modo; internal int ModoI; internal uint[] Antes; internal bool PorLuz; /* su modo tiene un color por luz: hay que devolverselos */ internal bool Tomado; internal byte[] Ultimo; internal IPEndPoint Ip; }
    readonly Ajustes aj; readonly Motor motor; readonly Thread hilo; volatile bool fin, otra; TcpClient tcp; NetworkStream red; readonly UdpClient udp = new(AddressFamily.InterNetwork); static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(3) }; volatile List<Aparato> rgb = new(), tiras = new(); DateTime prueba, mirado; string wledDe = "?"; double fase; float golpe; int color; bool subia; public volatile string Estado = "", MalWled = ""; public int Envios; public long Vueltas;
    public List<Aparato> Aparatos => rgb.Concat(tiras).ToList(); public bool Conectado => red != null; static (string, int) Donde { get { var s = Environment.GetEnvironmentVariable("AUREOLA_ORGB")?.Split(':'); return s?.Length == 2 ? (s[0], int.Parse(s[1])) : ("127.0.0.1", 6742); } }
    public Luces(Ajustes aj, Motor motor) { this.aj = aj; this.motor = motor; hilo = new Thread(Vivir) { IsBackground = true, Name = "luces" }; hilo.Start(); }
    public void Buscar() { otra = true; mirado = default; prueba = default; wledDe = "?"; }

    void Vivir()
    {
        var sw = Stopwatch.StartNew(); double antes = 0, sono = -99; while (!fin)
        {
            if (!aj.LucesOn) { if (red != null || tiras.Count > 0) { Devolver(); Cortar(); tiras = new(); wledDe = "?"; } Estado = ""; Thread.Sleep(200); continue; }
            try
            {
                var ya = DateTime.UtcNow; if (otra) { otra = false; Devolver(); Cortar(); } if (red == null && (ya - prueba).TotalSeconds > 5) { prueba = ya; Conectar(); } if ((ya - mirado).TotalSeconds > 60 || wledDe != string.Join(",", aj.Wled)) { mirado = ya; wledDe = string.Join(",", aj.Wled); System.Threading.Tasks.Task.Run(Tiras); } while (red != null && tcp.Available >= 16) { var (que, _, _) = Llega(); if (que == 100) { Devolver(); Leer(); } } // OpenRGB avisa si cambia lo conectado
                double t = sw.Elapsed.TotalSeconds, dt = Math.Min(0.1, t - antes); antes = t; if (motor.Nivel > 0.012f) sono = t; bool toca = t - sono < 6; foreach (var a in Aparatos) { bool si = toca && !aj.LucesFuera.Contains(a.Clave); if (si) { Pintar(a, dt); Mandar(a); } else if (a.Tomado) Soltar(a); } Mover(dt); Vueltas++;
                Estado = red == null && tiras.Count == 0 ? "" : toca ? "" : Di("Sin música: cada luz tiene su modo de siempre.");
            }
            catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or InvalidDataException) { Diario.Apuntar("luces: " + e.Message); Cortar(); }
            catch (Exception e) { Diario.Apuntar("luces", e); Cortar(); Thread.Sleep(3000); }
            Thread.Sleep(28);
        }
        try { Devolver(); } catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException) { } Cortar();
    }

    // ---- que color le toca a cada luz ----
    void Mover(double dt) { float b = motor.OidoAhora?.Bombo ?? 0; fase += dt * (0.05 + 0.10 * motor.Nivel); if (b > 0.55f && !subia) { subia = true; color++; golpe = 1; } else if (b < 0.35f) subia = false; golpe *= (float)Math.Exp(-dt / 0.28); }
    static Vector3 Entre(Vector3[] p, double x) { x -= Math.Floor(x); x *= p.Length; int i = (int)x % p.Length; float f = (float)(x - Math.Floor(x)); return Vector3.Lerp(p[i], p[(i + 1) % p.Length], f); }
    /// Un LED lava los colores: se le da mas viveza, y se corrige el brillo para que lo oscuro sea oscuro.
    static (byte, byte, byte) Luz_(Vector3 lab, float br) { lab.Y *= 1.55f; lab.Z *= 1.55f; lab.X = Math.Clamp(lab.X, 0.45f, 0.78f); var c = Paleta.Rgb(lab); byte G(int v) => (byte)Math.Clamp(255 * Math.Pow(v / 255.0, 2.0) * br, 0, 255); return (G(c.R), G(c.G), G(c.B)); }
    void Pintar(Aparato a, double dt)
    {
        var p = motor.PalAhora ?? Paleta.Propia; var o = motor.OidoAhora; float bom = o?.Bombo ?? 0, ni = Math.Clamp(MathF.Pow(Math.Max(0, motor.Nivel), 0.5f) * 1.2f, 0, 1), br = 0.15f + 0.85f * aj.LucesBrillo; var s = new byte[a.N * 3]; for (int i = 0; i < a.N; i++)
        {
            var q = a.Sitio[i]; Vector3 c; float f; if (aj.LucesModo == 1 && o != null && a.N > 1) { int ba = Math.Clamp((int)(q.X * 52) + 2, 0, Oido.Bandas - 1); float v = (o.Izq[ba] + o.Der[ba]) / 2; c = Entre(p, q.X * 0.8 + fase); f = q.Y < 0 ? 0.06f + 0.94f * MathF.Pow(v, 1.2f) : Math.Clamp((v * 1.15f - (1 - q.Y)) * 6 + 0.5f, 0, 1) * 0.94f + 0.06f; }
            else if (aj.LucesModo == 2) { c = p[color % p.Length]; f = 0.10f + 0.90f * Math.Max(golpe, 0.25f * ni); } else { c = Entre(p, q.X * 0.55 + fase); f = 0.34f + 0.26f * ni + 0.40f * bom; } var (r, g, b) = Luz_(c, f * br); s[i * 3] = r; s[i * 3 + 1] = g; s[i * 3 + 2] = b;
        }
        if (a.Ultimo?.Length == s.Length) for (int i = 0; i < s.Length; i++) s[i] = (byte)(a.Ultimo[i] + (s[i] - a.Ultimo[i]) * (s[i] > a.Ultimo[i] ? 0.75f : 0.35f)); a.Ultimo = s;
    }
    void Mandar(Aparato a)
    {
        var s = a.Ultimo; if (a.De == "wled") { for (int i = 0; i < a.N; i += 489) { int n = Math.Min(489, a.N - i); var b = new byte[4 + n * 3]; b[0] = 4; b[1] = 2; b[2] = (byte)(i >> 8); b[3] = (byte)i; Array.Copy(s, i * 3, b, 4, n * 3); udp.Send(b, b.Length, a.Ip); } a.Tomado = true; Envios++; return; } // a los dos segundos de no recibir nada, WLED vuelve solo a lo suyo
        if (red == null) return; if (!a.Tomado) { a.Tomado = true; Escribe(a.Id, 1100, Array.Empty<byte>()); } var x = new byte[6 + a.N * 4]; BitConverter.TryWriteBytes(x, x.Length); BitConverter.TryWriteBytes(x.AsSpan(4), (ushort)a.N); for (int i = 0; i < a.N; i++) { x[6 + i * 4] = s[i * 3]; x[7 + i * 4] = s[i * 3 + 1]; x[8 + i * 4] = s[i * 3 + 2]; } Escribe(a.Id, 1050, x); Envios++;
    }
    void Soltar(Aparato a)
    {
        if (!a.Tomado) return; a.Tomado = false; a.Ultimo = null; if (a.De == "wled" || red == null) return; if (a.Modo != null) { var x = new byte[8 + a.Modo.Length]; BitConverter.TryWriteBytes(x, x.Length); BitConverter.TryWriteBytes(x.AsSpan(4), a.ModoI); a.Modo.CopyTo(x, 8); Escribe(a.Id, 1101, x); } if (a.PorLuz && a.Antes?.Length > 0) { var x = new byte[6 + a.Antes.Length * 4]; BitConverter.TryWriteBytes(x, x.Length); BitConverter.TryWriteBytes(x.AsSpan(4), (ushort)a.Antes.Length); for (int i = 0; i < a.Antes.Length; i++) BitConverter.TryWriteBytes(x.AsSpan(6 + i * 4), a.Antes[i]); Escribe(a.Id, 1050, x); }
    }
    void Devolver() { foreach (var a in Aparatos) Soltar(a); }

    // ---- OpenRGB: su protocolo de red, version 3 ----
    void Cortar() { try { red?.Dispose(); tcp?.Dispose(); } catch (IOException) { } red = null; tcp = null; rgb = new(); }
    void Escribe(int id, uint que, byte[] d) { var h = new byte[16 + d.Length]; Encoding.ASCII.GetBytes("ORGB", h); BitConverter.TryWriteBytes(h.AsSpan(4), id); BitConverter.TryWriteBytes(h.AsSpan(8), que); BitConverter.TryWriteBytes(h.AsSpan(12), d.Length); d.CopyTo(h, 16); red.Write(h); }
    (uint Que, int Id, byte[] D) Llega() { var h = new byte[16]; red.ReadExactly(h); if (Encoding.ASCII.GetString(h, 0, 4) != "ORGB") throw new InvalidDataException("eso no es OpenRGB"); int n = BitConverter.ToInt32(h, 12); if (n < 0 || n > 20_000_000) throw new InvalidDataException("respuesta de OpenRGB sin sentido"); var d = new byte[n]; red.ReadExactly(d); return (BitConverter.ToUInt32(h, 8), BitConverter.ToInt32(h, 4), d); }
    byte[] Pregunta(int id, uint que, byte[] d) { Escribe(id, que, d); for (int i = 0; i < 20; i++) { var (q, _, r) = Llega(); if (q == que) return r; } throw new InvalidDataException("OpenRGB no contesta"); }
    void Conectar()
    {
        var (ho, pu) = Donde; var t = new TcpClient { NoDelay = true, ReceiveTimeout = 4000, SendTimeout = 2000 }; try { if (!t.ConnectAsync(ho, pu).Wait(600)) { t.Dispose(); return; } } catch (AggregateException) { t.Dispose(); return; } tcp = t; red = t.GetStream(); Escribe(0, 50, Encoding.ASCII.GetBytes("Aureola\0")); Leer(); Diario.Apuntar($"luces: OpenRGB conectado, {rgb.Count} aparatos: " + string.Join(", ", rgb.Select(a => a.Nombre + " " + a.N)));
    }
    uint ver; void Leer()
    {
        ver = Math.Min(3, BitConverter.ToUInt32(Pregunta(0, 40, BitConverter.GetBytes(3u)))); int n = (int)BitConverter.ToUInt32(Pregunta(0, 0, Array.Empty<byte>())); var l = new List<Aparato>(); for (int i = 0; i < Math.Min(n, 64); i++) { var a = Descifrar(Pregunta(i, 1, BitConverter.GetBytes(ver)), i, ver); if (a.N > 0) l.Add(a); } rgb = l;
    }
    static readonly string[] Clases = { "Placa base", "Memoria", "Tarjeta gráfica", "Ventilador", "Tira de LED", "Teclado", "Ratón", "Alfombrilla", "Auriculares", "Base", "Mando", "Luz", "Altavoz", "Aparato virtual", "Disco duro", "Caja", "Micrófono" };
    public static Aparato Descifrar(byte[] d, int id, uint ver)
    {
        int p = 4; int I() { int v = BitConverter.ToInt32(d, p); p += 4; return v; } ushort S() { ushort v = BitConverter.ToUInt16(d, p); p += 2; return v; } string T() { int n = S(); string s = Encoding.UTF8.GetString(d, p, Math.Max(0, n - 1)); p += n; return s.TrimEnd('\0').Trim(); }
        var a = new Aparato { De = "rgb", Id = id }; int cl = I(); a.Clase = cl >= 0 && cl < Clases.Length ? Clases[cl] : "Aparato"; a.Nombre = T(); if (ver >= 1) T(); T(); T(); T(); T(); int nm = S(), act = I(); for (int i = 0; i < nm; i++) { int de = p; T(); p += ver >= 3 ? 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 : 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4 + 4; bool por = BitConverter.ToInt32(d, p - 4) == 1; int nc = S(); p += nc * 4; if (i == act) { a.Modo = d[de..p]; a.ModoI = i; a.PorLuz = por; } }
        int nz = S(); var si = new List<Vector2>(); int total = 0; var zo = new List<(int N, int W, int H, uint[] M)>(); for (int i = 0; i < nz; i++) { T(); I(); I(); I(); int n = I(); int ml = S(); uint[] m = null; int h = 0, w = 0; if (ml > 0) { h = I(); w = I(); m = new uint[h * w]; for (int k = 0; k < m.Length; k++) m[k] = (uint)I(); } zo.Add((n, w, h, m)); total += n; }
        foreach (var (n, w, h, m) in zo) { var s = new Vector2[n]; for (int k = 0; k < n; k++) s[k] = new(n > 1 ? k / (n - 1f) : 0.5f, -1); if (m != null && w > 1) { a.Ancho = w; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { uint q = m[y * w + x]; if (q < n) s[q] = new(x / (w - 1f), h > 1 ? y / (h - 1f) : 0.5f); } } si.AddRange(s); }
        int nl = S(); for (int i = 0; i < nl; i++) { T(); I(); } int co = S(); a.Antes = new uint[co]; for (int i = 0; i < co; i++) a.Antes[i] = (uint)I(); a.N = Math.Max(nl, co); while (si.Count < a.N) si.Add(new(a.N > 1 ? si.Count / (a.N - 1f) : 0.5f, -1)); a.Sitio = si.Take(a.N).ToArray(); return a;
    }
    /// Donde esta OpenRGB en este PC, si se sabe.
    public static string Ruta(Ajustes aj) { if (File.Exists(aj.OpenRgb)) return aj.OpenRgb; foreach (var c in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) { string f = Path.Combine(Environment.GetFolderPath(c), "OpenRGB", "OpenRGB.exe"); if (File.Exists(f)) return f; } return null; }
    /// Abre OpenRGB escondido y con su servidor puesto.
    public void Abrir(string exe) { try { Process.Start(new ProcessStartInfo(exe, "--server --startminimized") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); Estado = Di("Abriendo OpenRGB…"); prueba = DateTime.UtcNow; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Diario.Apuntar("abrir OpenRGB", e); Estado = Di("No se pudo abrir OpenRGB."); } }

    // ---- WLED ----
    void Tiras()
    {
        var l = new List<Aparato>(); string mal = ""; foreach (var ip in aj.Wled.ToArray()) try
        {
            var q = ip.Split(':'); using var j = JsonDocument.Parse(web.GetStringAsync("http://" + ip + "/json/info").GetAwaiter().GetResult()); var r = j.RootElement; int n = r.GetProperty("leds").GetProperty("count").GetInt32(); string no = r.TryGetProperty("name", out var nn) ? nn.GetString() : "WLED"; int udpP = r.TryGetProperty("udpport", out var up) && up.TryGetInt32(out int pp) ? pp : 21324; var di = IPAddress.TryParse(q[0], out var a0) ? a0 : Dns.GetHostAddresses(q[0]).First(x => x.AddressFamily == AddressFamily.InterNetwork); var y = tiras.FirstOrDefault(z => z.Ip?.Address.Equals(di) == true && z.N == n);
            l.Add(y ?? new Aparato { De = "wled", Nombre = no, Clase = "Tira de LED", N = n, Ip = new IPEndPoint(di, udpP), Sitio = Enumerable.Range(0, n).Select(i => new Vector2(n > 1 ? i / (n - 1f) : 0.5f, -1)).ToArray() });
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or SocketException or System.Threading.Tasks.TaskCanceledException or UriFormatException) { mal = Dif($"No contesta nadie en {ip}."); } if (aj.LucesOn) tiras = l; MalWled = mal;
    }
    public void Dispose() { fin = true; hilo.Join(1500); udp.Dispose(); }
}
