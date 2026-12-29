using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

public sealed class ListaYt { public string Id { get; set; } = ""; public string Titulo { get; set; } = ""; public string Sub { get; set; } = ""; public string Foto { get; set; } = ""; }

/// El enlace con la extension del navegador. Escucha solo en esta PC y solo a esa extension; sirve para leer y tocar, no para cambiar nada.
public sealed class Puente : IServicio, IDisposable
{
    public static readonly string Extension = LeerId(); static string LeerId() { using var r = new StreamReader(typeof(Puente).Assembly.GetManifestResourceStream("puente_id.txt")); return r.ReadToEnd().Trim(); }
    static readonly int[] Puertos = int.TryParse(Environment.GetEnvironmentVariable("AUREOLA_PUERTO"), out int pp) ? new[] { pp } : new[] { 47831, 47832, 47833 }; static string Ruta => Path.Combine(Ajustes.Carpeta, "ytm.json"); const int Tope = 12_000_000;
    readonly CancellationTokenSource fin = new(); TcpListener oye; volatile WebSocket ws; readonly List<WebSocket> todos = new(); readonly SemaphoreSlim turno = new(1); // puede haber varios navegadores: manda el que esta tocando, o el primero que llego
    readonly ConcurrentDictionary<int, (Action<JsonElement> Parte, TaskCompletionSource<JsonElement> Fin, WebSocket De)> pend = new(); int n;
    public volatile bool Conectada, Leyendo, Sonando, Anuncio, Falta; public volatile int Puerto, Version; public bool? Sesion; public volatile string SuenaV = "", SuenaLista = "", Aviso = ""; public volatile List<ListaYt> Listas = new(); public volatile string ColaTitulo = ""; string colaDe = ""; // la lista que suena
    public sealed record Cinta(Pista Ahora, Pista Antes, List<Pista> Luego); readonly ConcurrentDictionary<WebSocket, Cinta> cintas = new(); /* la cola de verdad de cada pagina: vale con azar, radios y mezclas */ public Cinta Viva => ws is { } w && cintas.TryGetValue(w, out var c) ? c : null;

    string IServicio.Nombre => "YouTube Music"; string IServicio.Prefijo => "yt:"; bool IServicio.Conectada => Conectada; bool IServicio.Leyendo => Leyendo; bool IServicio.Sonando => Sonando; bool IServicio.Anuncio => Anuncio; bool IServicio.Falta => Falta; bool? IServicio.Sesion => Sesion; string IServicio.SuenaV => SuenaV; string IServicio.SuenaLista => SuenaLista; string IServicio.Aviso => Aviso; string IServicio.ColaTitulo => ColaTitulo; List<ListaYt> IServicio.Listas => Listas;
    readonly HashSet<WebSocket> internos = new(); bool dentro; /// Con YouTube Music dentro de Aureola solo manda su propia ventana, no el navegador de fuera.
    public bool Dentro { get => dentro; set { lock (todos) { if (dentro == value) return; dentro = value; Repasar(); } } }
    void Repasar() { var q = dentro ? internos.LastOrDefault() : ws != null && !internos.Contains(ws) ? ws : todos.LastOrDefault(x => !internos.Contains(x)); if (q != ws) Elegir(q); }

    /// Lo que cuenta el Brave de Aureola, y los botones que se le mandan.
    public event Action<JsonElement> Suena; public async void Mando(string que, object x) { var w = ws; if (w == null || !dentro) return; try { await turno.WaitAsync(); try { await w.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { t = "mando", que, x = x ?? 0 }), WebSocketMessageType.Text, true, fin.Token); } finally { turno.Release(); } } catch (Exception e) when (e is WebSocketException or IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { } }

    public Puente(bool oir = true)
    {
        try { Listas = JsonSerializer.Deserialize<List<ListaYt>>(File.ReadAllText(Ruta)) ?? new(); } catch (IOException) { } catch (JsonException) { } // las listas se ven aunque el navegador este cerrado
        if (!oir) return; foreach (int p in Puertos) try { var o = new TcpListener(IPAddress.Loopback, p); o.Server.ExclusiveAddressUse = true; o.Start(8); oye = o; Puerto = p; break; } catch (SocketException) { }
        if (oye == null) Diario.Apuntar("puente: los tres puertos estan ocupados"); else Task.Run(Atender);
    }
    async Task Atender() { while (!fin.IsCancellationRequested) try { var c = await oye.AcceptTcpClientAsync(fin.Token); _ = Task.Run(() => Uno(c)); } catch (OperationCanceledException) { } catch (Exception e) when (e is SocketException or ObjectDisposedException) { if (!fin.IsCancellationRequested) await Task.Delay(300); } }

    async Task Uno(TcpClient c)
    {
        using (c) try
        {
            c.NoDelay = true; var s = c.GetStream(); var b = new byte[8192]; int k = 0; using var lim = CancellationTokenSource.CreateLinkedTokenSource(fin.Token); lim.CancelAfter(4000);
            while (k < b.Length) { int r = await s.ReadAsync(b.AsMemory(k), lim.Token); if (r == 0) return; k += r; if (Encoding.ASCII.GetString(b, 0, k).Contains("\r\n\r\n")) break; }
            var lin = Encoding.ASCII.GetString(b, 0, k).Split("\r\n"); string H(string h) => lin.FirstOrDefault(l => l.StartsWith(h + ":", StringComparison.OrdinalIgnoreCase))?[(h.Length + 1)..].Trim(); string clave = H("Sec-WebSocket-Key");
            // Una pagina web no puede fingir este origen: el navegador lo pone el mismo.
            if (!lin[0].StartsWith("GET /aureola ") || H("Origin") != "chrome-extension://" + Extension || H("Host") != "127.0.0.1:" + Puerto || clave == null) { await s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), lim.Token); return; }
            string ac = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(clave + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"))); await s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + ac + "\r\n\r\n"), lim.Token);
            using var w = WebSocket.CreateFromStream(s, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.FromSeconds(25) }); lock (todos) todos.Add(w); // manda cuando diga de donde es
            try { await Oir(w); } finally { cintas.TryRemove(w, out _); lock (todos) { todos.Remove(w); internos.Remove(w); if (ws == w) { ws = null; Repasar(); if (ws == null) Elegir(null); } } foreach (var (p, x) in pend.ToArray()) if (x.De == w && pend.TryRemove(p, out _)) x.Fin.TrySetException(new IOException("El navegador se desconectó")); }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or WebSocketException or SocketException) { } catch (Exception e) { Diario.Apuntar("puente", e); }
    }
    void Elegir(WebSocket w) { ws = w; Conectada = w != null; Sonando = Anuncio = false; SuenaV = SuenaLista = ""; Sesion = null; Version++; if (w != null) _ = Task.Run(Actualizar); }
    async Task Oir(WebSocket w)
    {
        var b = new byte[65536]; using var m = new MemoryStream();
        while (w.State == WebSocketState.Open)
        {
            m.SetLength(0); WebSocketReceiveResult r; do { r = await w.ReceiveAsync(b, fin.Token); if (r.MessageType == WebSocketMessageType.Close) return; m.Write(b, 0, r.Count); if (m.Length > Tope) return; } while (!r.EndOfMessage);
            JsonElement j; try { j = JsonDocument.Parse(m.ToArray()).RootElement; } catch (JsonException) { continue; } if (j.ValueKind != JsonValueKind.Object) continue; string t = S(j, "t");
            if (t == "hola") { lock (todos) { if (Si(j, "interno")) internos.Add(w); Repasar(); } }
            else if (t == "estado") { if (w != ws) { if (dentro || internos.Contains(w) || !Si(j, "sonando") || Sonando) continue; lock (todos) Elegir(w); } SuenaV = V(S(j, "v")); SuenaLista = L(S(j, "lista")); if (SuenaLista != colaDe) { string cual = colaDe = SuenaLista; ColaTitulo = Listas.FirstOrDefault(x => x.Id == cual)?.Titulo ?? Di("En YouTube Music"); } Sonando = Si(j, "sonando"); Anuncio = Si(j, "anuncio"); bool se = Si(j, "sesion"); if (Sesion != se && j.TryGetProperty("sesion", out var ds) && ds.ValueKind != JsonValueKind.Null) { bool entro = se && Sesion == false; Sesion = se; Version++; if (entro) _ = Task.Run(Actualizar); } }
            else if (t is "sonando" or "factor") { if (dentro && w == ws) Suena?.Invoke(j); }
            else if (t == "cola") { var l = Pistas(j).Where(p => p.EsYt).ToList(); var a = l.FirstOrDefault(); int an = j.TryGetProperty("hayAntes", out var ha) && ha.ValueKind == JsonValueKind.True && l.Count > 1 ? 1 : 0; if (a == null) cintas.TryRemove(w, out _); else cintas[w] = new Cinta(a, an == 1 ? l[1] : null, l.Skip(1 + an).Take(60).ToList()); }
            else if (j.TryGetProperty("r", out var id) && id.TryGetInt32(out int q) && pend.TryGetValue(q, out var p)) { if (!Si(j, "fin")) p.Parte?.Invoke(j); else if (pend.TryRemove(q, out _)) { if (S(j, "error") is { Length: > 0 } er) p.Fin.TrySetException(new IOException(er)); else p.Fin.TrySetResult(j); } }
        }
    }
    async Task<JsonElement> Pedir(object que, Action<JsonElement> parte = null, int seg = 40)
    {
        var w = ws ?? throw new IOException("El navegador no está conectado"); int q = Interlocked.Increment(ref n); var f = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously); pend[q] = (parte, f, w);
        var o = JsonSerializer.SerializeToNode(que).AsObject(); o["r"] = q; await turno.WaitAsync(); try { await w.SendAsync(Encoding.UTF8.GetBytes(o.ToJsonString()), WebSocketMessageType.Text, true, fin.Token); } finally { turno.Release(); }
        try { return await f.Task.WaitAsync(TimeSpan.FromSeconds(seg)); } finally { pend.TryRemove(q, out _); }
    }

    // Lo que llega se revisa siempre: identificadores con su forma, textos con tope, y fotos solo de los servidores de Google.
    static string S(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() is { Length: > 400 } l ? l[..400] : v.GetString()) : ""; static bool Si(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    static string V(string s) => Regex.IsMatch(s, @"^[\w-]{11}$") ? s : ""; static string L(string s) => Regex.IsMatch(s, @"^[\w-]{2,90}$") ? s : "";
    static string F(JsonElement j) => (j.TryGetProperty("foto", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "") is { Length: < 900 } s && Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == "https" && Regex.IsMatch(u.Host, @"(^|\.)(googleusercontent|ytimg|ggpht)\.com$") ? s : "";
    static IEnumerable<Pista> Pistas(JsonElement j) => !j.TryGetProperty("pistas", out var l) || l.ValueKind != JsonValueKind.Array ? Array.Empty<Pista>() : l.EnumerateArray().Take(6000).Where(p => p.ValueKind == JsonValueKind.Object).Select(p => new Pista { Id = Si(p, "falta") || V(S(p, "v")) == "" ? "falta:" + S(p, "titulo") : "yt:" + S(p, "v"), Titulo = S(p, "titulo"), Artista = S(p, "artista"), Album = S(p, "album"), Foto = F(p), App = "YouTube Music", Dur = p.TryGetProperty("dur", out var d) && d.TryGetDouble(out double x) ? Math.Clamp(x, 0, 360000) : 0 });

    /// Vuelve a leer tus listas. Las de antes se quedan hasta que llegan las nuevas.
    public async Task Actualizar()
    {
        if (!Conectada) return; for (int i = 0; Leyendo && i < 60; i++) await Task.Delay(500); if (Leyendo) return; Leyendo = true; Aviso = ""; Version++;
        try
        {
            var j = await Pedir(new { t = "listas" }); if (j.TryGetProperty("sesion", out var s) && s.ValueKind is JsonValueKind.True or JsonValueKind.False) Sesion = s.GetBoolean();
            var l = j.TryGetProperty("listas", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => new ListaYt { Id = L(S(x, "id")), Titulo = S(x, "titulo"), Sub = S(x, "sub"), Foto = F(x) }).Where(x => x.Id != "" && x.Titulo != "").Take(1000).ToList() : new();
            Falta = Si(j, "abrir"); if (l.Count > 0) { Listas = l; Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta, JsonSerializer.Serialize(l)); }
        }
        catch (Exception e) { Aviso = Di("No se pudieron leer tus listas: ") + e.Message; Diario.Apuntar("listas", e); } finally { Leyendo = false; Version++; }
    }
    /// Canciones de una lista. `parte` recibe lo que va llegando. Devuelve false si quedaron canciones por leer.
    public async Task<bool> Abrir(string lista, Action<List<Pista>> parte) { var j = await Pedir(new { t = "pistas", lista }, x => parte(Pistas(x).ToList()), 120); var p = Pistas(j).ToList(); if (p.Count > 0) parte(p); return !Si(j, "abrir"); }
    public async Task<List<Pista>> Buscar(string texto) { if (!Conectada) return new(); try { return Pistas(await Pedir(new { t = "buscar", texto }, null, 20)).Where(p => p.EsYt).ToList(); } catch (Exception e) { Diario.Apuntar("buscar en YouTube Music", e); return new(); } }
    public async void Tocar(string v, string lista = null, bool azar = false) { try { await Pedir(new { t = "tocar", v, lista = lista ?? "", azar }); Aviso = ""; } catch (Exception e) { Aviso = Di("No se pudo tocar: ") + e.Message; Version++; Diario.Apuntar("tocar en YouTube Music", e); } }
    /// Mueve, quita o pone una cancion de la cola de YouTube Music, en su propia pagina.
    public async Task CambiarCola(string que, string v, string tras) { try { await Pedir(new { t = "cambiar", que, v, tras }, null, 8); Aviso = ""; } catch (Exception e) { Aviso = Di("No se pudo cambiar la cola. Si usas la extensión, recárgala."); Version++; Diario.Apuntar("cola de YouTube Music", e); } }
    public async void Pausar() { try { await Pedir(new { t = "pausar" }); } catch (Exception e) { Diario.Apuntar("pausar YouTube Music", e); } }
    public async Task AbrirPestana() { try { await Pedir(new { t = "abrir" }, null, 30); } catch (Exception e) { Diario.Apuntar("abrir YouTube Music", e); } }
    public void Dispose() { fin.Cancel(); try { oye?.Stop(); } catch (SocketException) { } ws?.Abort(); }
}
