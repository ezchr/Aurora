using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace Aureola;

public sealed class Cancion
{
    public string App = "", Proceso = "", Titulo = "", Artista = ""; public int Pid; public bool SinExtras; /* Spotify no permite letra ajena ni video con su reproductor para apps */ public bool Sonando, ArtistaDeducido; public double Duracion, Pos; public DateTime PosEn = DateTime.UtcNow;
    public Bitmap Portada; public string Foto; /* copia pequena, en el disco */ public System.Numerics.Vector3[] Paleta; public int Serie;
    public double Ahora => Math.Clamp(Sonando ? Pos + (DateTime.UtcNow - PosEn).TotalSeconds : Pos, 0, Duracion > 0 ? Duracion : double.MaxValue);
    public string Clave => Artista + "\n" + Titulo;
}

/// Lo que suena, preguntado a Windows: vale para Rustify, Spotify, navegadores y casi cualquier reproductor.
public sealed class Musica : IDisposable
{
    public volatile Cancion Actual; public volatile Letra Letra; public event Action Cambio; readonly CancellationTokenSource fin = new(); GlobalSystemMediaTransportControlsSession ses; readonly Ajustes aj; int serie; string buscada; readonly Dictionary<string, DateTime> empezo = new();
    public Func<Cancion> Prestada; public Web Web; public Filtro Filtro; public Func<bool> PropioSuena; bool enWeb; string fotoDe = "", fotoPide = ""; Bitmap fotoB; readonly SemaphoreSlim ya = new(0, 1); public void Despertar() { try { ya.Release(); } catch (SemaphoreFullException) { } }
    public Musica(Ajustes aj) { this.aj = aj; Task.Run(Bucle); }

    async Task Bucle()
    {
        GlobalSystemMediaTransportControlsSessionManager m = null;
        while (!fin.IsCancellationRequested)
        {
            try { if (m == null) { m = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); m.SessionsChanged += (_, _) => Despertar(); m.CurrentSessionChanged += (_, _) => Despertar(); } await Mirar(m); Atender(); }
            catch (Exception e) { Diario.Apuntar("musica", e); m = null; }
            // Windows avisa de los cambios: el vistazo de cada poco es por si alguna app no lo hace.
            try { await Task.Delay(90, fin.Token); await ya.WaitAsync(Atendida != null || Web?.Ahora?.Toca == true ? 900 : 310, fin.Token); } catch { }
        }
    }

    /// Se queda escuchando los avisos de la app que tiene la musica.
    GlobalSystemMediaTransportControlsSession Atendida; string atendidaId = "";
    void Atender()
    {
        var s = ses; string id = s?.SourceAppUserModelId ?? ""; if (id == atendidaId) return; if (Atendida is { } v) try { v.PlaybackInfoChanged -= Aviso1; v.MediaPropertiesChanged -= Aviso2; v.TimelinePropertiesChanged -= Aviso3; } catch (Exception) { } /* esa app ya se cerro */
        Atendida = s; atendidaId = id; if (s != null) { s.PlaybackInfoChanged += Aviso1; s.MediaPropertiesChanged += Aviso2; s.TimelinePropertiesChanged += Aviso3; }
    }
    void Aviso1(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs a) => Despertar(); void Aviso2(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs a) => Despertar(); void Aviso3(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs a) => Despertar();

    async Task Mirar(GlobalSystemMediaTransportControlsSessionManager m)
    {
        if (Environment.GetEnvironmentVariable("AUREOLA_FINGE") is { Length: > 0 } fin) { if (fin[0] == '@') try { fin = File.ReadAllText(fin[1..]).Trim(); } catch (IOException) { return; } var tr = fin.Split('|'); string ti = tr.Length > 2 ? tr[2] : "prueba"; bool otra = Actual?.Titulo != ti; if (otra) _ = Task.Delay(30).ContinueWith(_ => Cambio?.Invoke()); Actual = new Cancion { App = tr[0], Proceso = tr[0], Titulo = ti, Artista = tr.Length > 1 ? tr[1] : "", Sonando = true, Duracion = 200, Pos = otra ? double.Parse(Environment.GetEnvironmentVariable("AUREOLA_DESDE") ?? "0") : Actual.Ahora, Serie = otra ? ++serie : Actual.Serie }; if (otra && aj.Fondo == 4) { var f0 = Actual; _ = Task.Run(async () => { var l0 = await Letra.Buscar(f0.Artista, f0.Titulo, 0); Letra = l0; }); } return; } // solo pruebas
        if (Prestada != null) { var ant0 = Actual; var c0 = Prestada(); if (c0 == null) { Actual = null; Letra = null; buscada = null; return; } if (ant0?.Clave == c0.Clave) { c0.Serie = ant0.Serie; c0.Portada = ant0.Portada ?? c0.Portada; c0.Paleta = ant0.Paleta ?? c0.Paleta; } else c0.Serie = ++serie; Poner(c0, ant0); return; } // ensayos: solo lo suyo, nunca lo que oye el usuario
        GlobalSystemMediaTransportControlsSession mejor = null; GlobalSystemMediaTransportControlsSessionMediaProperties prop = null; int nota = -1; DateTime desde = default; bool solo = Environment.GetEnvironmentVariable("AUREOLA_SOLO_PROPIA") == "1";
        if (Environment.GetEnvironmentVariable("AUREOLA_SORDA") != "1") foreach (var s in m.GetSessions())
        {
            try
            {
                var p = await s.TryGetMediaPropertiesAsync(); if (string.IsNullOrWhiteSpace(p.Title) || solo && Nombre(s.SourceAppUserModelId) != "Aureola" || Web is { Ahora: not null } && Nombre(s.SourceAppUserModelId) == "Aureola" && (Web.EsMia(p.Title) || PropioSuena?.Invoke() == false)) continue; /* esa somos nosotros mismos */
                string id = s.SourceAppUserModelId; if (Filtro != null && !Filtro.Vale(id, Nombre(id), p.Title, p.Artist ?? "", p.AlbumTitle ?? "", p.PlaybackType == Windows.Media.MediaPlaybackType.Video, s.GetTimelineProperties().EndTime.TotalSeconds)) { empezo.Remove(id); continue; } bool to = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; if (!to) empezo.Remove(id); else if (!empezo.ContainsKey(id)) empezo[id] = DateTime.UtcNow; empezo.TryGetValue(id, out var em); // a igualdad, la ultima que empezo a sonar
                int n = (s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 8 : 0) + (string.IsNullOrEmpty(p.Artist) ? 0 : 2) + (p.Thumbnail != null ? 1 : 0);
                if (n > nota || n == nota && em > desde) { nota = n; desde = em; mejor = s; prop = p; }
            }
            catch { } // una app que se cierra a mitad de la pregunta
        }
        if (Web?.Puesto != null && nota < 8) { mejor = null; nota = -1; } // con una plataforma elegida, lo que otra app tenga en pausa no pinta nada
        if (Web?.Ahora is { } w && Web.Puesto is { } si && ((w.Toca ? 8 : 0) + (w.Artista == "" ? 0 : 2) + 1 is var nw) && (nw > nota || nw == nota && (w.Empezo > desde || !w.Toca))) { DeWeb(w, si); return; }
        enWeb = false; ses = mejor; if (mejor == null) { Actual = null; Letra = null; buscada = null; return; }
        var t = mejor.GetTimelineProperties(); var (tit, art, ded) = Limpiar(prop.Title, prop.Artist); var ant = Actual;
        var nom = Nombre(mejor.SourceAppUserModelId); var c = new Cancion { App = nom, Proceso = nom, Titulo = tit, Artista = art, ArtistaDeducido = ded, Sonando = mejor.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, Duracion = t.EndTime.TotalSeconds, Pos = t.Position.TotalSeconds, PosEn = t.LastUpdatedTime.Year > 2000 ? t.LastUpdatedTime.UtcDateTime : DateTime.UtcNow };
        if (ant != null && ant.Clave == c.Clave) { c.Portada = ant.Portada; c.Paleta = ant.Paleta; c.Serie = ant.Serie; c.Foto = ant.Foto; } else c.Serie = ++serie;
        if (c.Portada == null && prop.Thumbnail != null)
            try { using var r = await prop.Thumbnail.OpenReadAsync(); using var ms = new MemoryStream(); await r.AsStreamForRead().CopyToAsync(ms); ms.Position = 0; using var b = new Bitmap(ms); c.Portada = new Bitmap(b, 512, 512); c.Paleta = Aureola.Paleta.De(c.Portada); c.Serie = ++serie; if (c.Artista != "") c.Foto = Miniaturas.Guardar(c.Portada, c.Clave); } catch { }
        Poner(c, ant);
    }
    /// Lo que toca la plataforma de dentro. La portada llega por internet y se pone en cuanto esta.
    void DeWeb(Web.Dato w, Sitio s)
    {
        enWeb = true; ses = null; var ant = Actual; var (tit, art, _) = Limpiar(w.Titulo, w.Artista); var c = new Cancion { App = s.Id == "sdk" ? "Spotify" : s.Nombre, Proceso = "web", Pid = Web.Pid, SinExtras = s.Id == "sdk", Titulo = tit, Artista = w.Artista == "" ? "" : art, Sonando = w.Toca, Duracion = w.Dur, Pos = w.Pos, PosEn = w.En };
        if (ant != null && ant.Clave == c.Clave) { c.Portada = ant.Portada; c.Paleta = ant.Paleta; c.Serie = ant.Serie; c.Foto = ant.Foto; } else c.Serie = ++serie;
        if (c.Portada == null && w.Foto != "") { if (fotoDe == w.Foto && fotoB != null) { c.Portada = fotoB; c.Paleta = Aureola.Paleta.De(fotoB); c.Serie = ++serie; if (c.Artista != "") c.Foto = Miniaturas.Guardar(fotoB, c.Clave); } else if (fotoPide != w.Foto) { string f = fotoPide = w.Foto; _ = Task.Run(async () => { var b = await Biblioteca.Portada(f, 512); if (b == null) { await Task.Delay(3000); if (fotoPide == f) fotoPide = ""; return; } fotoB = b; fotoDe = f; Despertar(); }); } }
        Poner(c, ant);
    }
    /// La cancion que ya se busco y no tiene letra publicada.
    public volatile string SinLetra = ""; public (string Clave, Letra L)? Fija; /* la de la demostracion */ public Func<string> PropioArchivo; public void PonerDeOido(string clave) { var c = Actual; if (c?.Clave != clave || buscada != clave) return; Letra = Letra.DeFicha(c.Artista, c.Titulo); SinLetra = ""; }
    void Poner(Cancion c, Cancion ant)
    {
        Actual = c; if (ant?.Clave != c.Clave) Cambio?.Invoke();
        if (Fija is { } fj && fj.Clave == c.Clave) { buscada = c.Clave; Letra = fj.L; return; }
        if (!aj.Letra && aj.Fondo != 4 || c.SinExtras) { Letra = null; buscada = null; }
        else if (buscada != c.Clave) { buscada = c.Clave; Letra = null; if (c.Artista != "" && (!c.ArtistaDeducido || aj.LetraNavegador)) { var k = c; _ = Task.Run(async () => { var l = await Letra.Buscar(k.Artista, k.Titulo, k.Duracion); if (buscada == k.Clave) { Letra = l; SinLetra = l == null ? k.Clave : ""; } }); } }
    }

    static string Nombre(string id) { id = id.Split('!')[^1]; id = Regex.Replace(id, @"\.exe$|_.*$", "", RegexOptions.IgnoreCase); return id.Length > 0 ? char.ToUpper(id[0]) + id[1..] : id; }

    public static (string, string, bool) Limpiar(string titulo, string artista)
    {
        string t = Regex.Replace(titulo, @"\s*[\(\[][^)\]]*(official|oficial|video|audio|lyric|letra|visuali[sz]er|remaster|\bhd\b|\b4k\b|\bmv\b)[^)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Trim(), a = (artista ?? "").Replace(" - Topic", "").Trim();
        if (a != "") return (t, a, false);
        var p = Regex.Split(t, @"\s+[-–—]\s+"); return p.Length == 2 ? (p[1].Trim(), p[0].Trim(), true) : (t, "", true);
    }

    static readonly bool Ensayo_ = Environment.GetEnvironmentVariable("AUREOLA_CALLADA") == "1"; // un ensayo no puede tocar lo que el usuario esta oyendo en otra app
    public async void Mandar(string que, double x = 0)
    {
        if (enWeb) { Web.Mandar(que == "sigue" ? "sig" : que, x); return; } var s = ses; if (s == null) return; if (Ensayo_) { Diario.Apuntar("ensayo: «" + que + "» no se manda a otra app"); return; }
        try
        {
            if (que == "pausa") await s.TryTogglePlayPauseAsync(); else if (que is "sig" or "sigue") await s.TrySkipNextAsync(); else if (que == "antes") { if (Actual is { Ahora: > 2.5 }) { await s.TryChangePlaybackPositionAsync(0); for (int i = 0; i < 14; i++) { await Task.Delay(90); if (s.GetTimelineProperties().Position.TotalSeconds < 2) break; } } await s.TrySkipPreviousAsync(); } /* desde el principio, casi todas las apps van a la anterior y no reinician esta */ else if (que == "ant") await s.TrySkipPreviousAsync();
            else if (que == "ir" && Actual is { Duracion: > 0 } c) await s.TryChangePlaybackPositionAsync((long)(c.Duracion * x * 1e7));
        }
        catch (Exception e) { Diario.Apuntar("mando", e); }
    }
    public void Dispose() => fin.Cancel();
}

public sealed class Letra
{
    public readonly List<(double T, string S)> Lineas = new(); /// La traduccion de cada linea, si se pidio; "" = esa no hace falta.
    public volatile string[] Trad; public bool DeOido; /* la escribio Oreja */
    public static string Ficha(string artista, string titulo) => Path.Combine(Ajustes.Carpeta, "letras", Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(artista + "\n" + titulo)))[..16]); public static Letra DeFicha(string artista, string titulo) { try { string f = Ficha(artista, titulo) + ".oida"; if (!File.Exists(f)) return null; var l = Leer(File.ReadAllText(f)); if (l != null) l.DeOido = true; return l; } catch (IOException) { return null; } }
    static readonly HttpClient web = Web(); static HttpClient Web() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(9) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Aureola/0.1"); return h; }

    public static Letra Leer(string lrc)
    {
        var l = new Letra();
        foreach (var fila in lrc.Split('\n'))
        {
            var ms = Regex.Matches(fila, @"\[(\d+):(\d+(?:\.\d+)?)\]"); if (ms.Count == 0) continue; string s = Regex.Replace(fila, @"\[[^\]]*\]", "").Trim();
            foreach (Match m in ms) l.Lineas.Add((int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), s));
        }
        l.Lineas.Sort((a, b) => a.T.CompareTo(b.T)); return l.Lineas.Count > 0 ? l : null;
    }

    /// Letra con tiempos de LRCLIB (abierta y sin cuenta). Solo se le manda artista, titulo y duracion.
    public static async Task<Letra> Buscar(string artista, string titulo, double dur)
    {
        string dir = Path.Combine(Ajustes.Carpeta, "letras"), f = Path.Combine(dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(artista + "\n" + titulo)))[..16] + ".lrc");
        try
        {
            if (File.Exists(f)) { string ya = await File.ReadAllTextAsync(f); if (ya.Length > 12 || ya != "" && DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromDays(2)) return Leer(ya) ?? DeFicha(artista, titulo); } /* si no habia, se vuelve a mirar a los dos dias */ string q = $"artist_name={Uri.EscapeDataString(artista)}&track_name={Uri.EscapeDataString(titulo)}", lrc = null;
            if (dur > 0) { using var r = await web.GetAsync($"https://lrclib.net/api/get?{q}&duration={(int)Math.Round(dur)}"); if (r.IsSuccessStatusCode) lrc = Campo(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement); else if (r.StatusCode != HttpStatusCode.NotFound) return null; }
            if (lrc == null)
            {
                var doc = JsonDocument.Parse(await web.GetStringAsync($"https://lrclib.net/api/search?{q}")).RootElement;
                lrc = doc.EnumerateArray().Where(x => Campo(x) != null).Select(x => (x, d: Math.Abs((x.GetProperty("duration") is { ValueKind: JsonValueKind.Number } du ? du.GetDouble() : 0) - dur))).Where(x => dur <= 0 || x.d < 4).OrderBy(x => x.d).Select(x => Campo(x.x)).FirstOrDefault();
            }
            if (lrc == null)
            {   // La base suele tener los duetos a nombre de uno solo, y el titulo sin «(feat. ...)».
                string t = Voces.Limpio(titulo), lt = Clip.Llano(t); var no = Voces.Nombres(artista).Append(artista).Distinct().ToArray(); var ln = no.Select(Clip.Llano).Where(x => x != "").ToArray(); foreach (string p in no.Take(4).Select(n => $"artist_name={Uri.EscapeDataString(n)}&track_name={Uri.EscapeDataString(t)}").Append("q=" + Uri.EscapeDataString(t + " " + no[0])))
                {
                    var doc = JsonDocument.Parse(await web.GetStringAsync("https://lrclib.net/api/search?" + p)).RootElement; double Du(JsonElement e) => e.TryGetProperty("duration", out var du) && du.ValueKind == JsonValueKind.Number ? du.GetDouble() : 0; string Te(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
                    lrc = doc.EnumerateArray().Where(e => Campo(e) != null && Clip.Llano(Voces.Limpio(Te(e, "trackName"))) == lt && Clip.Llano(Te(e, "artistName")) is var a && ln.Any(x => a.Contains(x) || x.Contains(a) && a != "") && (dur <= 0 || Math.Abs(Du(e) - dur) < 4)).OrderBy(e => dur > 0 ? Math.Abs(Du(e) - dur) : 0).Select(Campo).FirstOrDefault(); if (lrc != null) break;
                }
            }
            Directory.CreateDirectory(dir); await File.WriteAllTextAsync(f, lrc ?? "[no hay]"); return lrc == null ? DeFicha(artista, titulo) : Leer(lrc);
        }
        catch (Exception e) { Diario.Apuntar("letra", e); return null; }
    }
    static string Campo(JsonElement e) => e.TryGetProperty("syncedLyrics", out var v) && v.ValueKind == JsonValueKind.String && v.GetString() != "" ? v.GetString() : null;

    public int Indice(double t) { int i = -1; for (int k = 0; k < Lineas.Count && Lineas[k].T <= t + 0.08; k++) i = k; return i; }
    /// Cuanto dura cantada una linea: hasta la siguiente, o menos si despues hay un silencio largo.
    public double Canta(int i) { double hasta = i + 1 < Lineas.Count ? Lineas[i + 1].T : Lineas[i].T + 5; return Math.Max(0.3, Math.Min((hasta - Lineas[i].T) * 0.92, 0.6 + Lineas[i].S.Length * 0.085)); }

    /// Linea que toca, la siguiente, y cuanto va cantado de ella (0..1).
    public (string ahora, string luego, float va, float entra) En(double t)
    {
        int i = -1; for (int k = 0; k < Lineas.Count && Lineas[k].T <= t + 0.08; k++) i = k;
        string luego = i + 1 < Lineas.Count ? Lineas[i + 1].S : ""; if (i < 0) return ("", luego, 0, 1);
        double hasta = i + 1 < Lineas.Count ? Lineas[i + 1].T : Lineas[i].T + 5, canta = Math.Min(hasta - Lineas[i].T, 0.6 + Lineas[i].S.Length * 0.085);
        return (Lineas[i].S, luego, (float)Math.Clamp((t - Lineas[i].T) / Math.Max(canta, 0.3), 0, 1), (float)Math.Clamp((t - Lineas[i].T + 0.08) / 0.32, 0, 1));
    }
}
