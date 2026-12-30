using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Android.Graphics;
using Android.OS;

using Path = Android.Graphics.Path;

namespace Aureola;

public sealed class Cancion
{
    public string App = "", Paquete = "", Titulo = "", Artista = ""; public bool Sonando, ArtistaDeducido, PuedeIr = true; public double Duracion, Pos, Vel = 1; public long PosEn = SystemClock.ElapsedRealtime(); public Bitmap? Portada; public System.Numerics.Vector3[]? Paleta; public int Serie;
    public double Ahora => Math.Clamp(Sonando ? Pos + (SystemClock.ElapsedRealtime() - PosEn) / 1000.0 * Vel : Pos, 0, Duracion > 0 ? Duracion : double.MaxValue); public string Clave => Artista + "\n" + Titulo;
    string? tit, art; public string TituloP => tit ??= Tipos.Prepara(Titulo) is { Length: > 0 } s ? s : "♪"; public string ArtistaP => art ??= Tipos.Prepara(Artista);
}

/// Letra con el segundo de cada linea. Mismo formato, limpieza y busqueda que en Windows.
public sealed class Letra
{
    public readonly List<(double T, string S)> Lineas = new(); static readonly HttpClient web = Web(); static HttpClient Web() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Aureola/0.1"); return h; }
    public static Letra? Leer(string lrc)
    {
        var l = new Letra(); foreach (var fila in lrc.Split('\n')) { var ms = Regex.Matches(fila, @"\[(\d+):(\d+(?:\.\d+)?)\]"); if (ms.Count == 0) continue; string s = Regex.Replace(fila, @"\[[^\]]*\]|<\d+:\d+(?:\.\d+)?>", "").Trim(); foreach (Match m in ms) l.Lineas.Add((int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), s)); } l.Lineas.Sort((a, b) => a.T.CompareTo(b.T)); return l.Lineas.Count > 0 ? l : null;
    }
    static string Llano(string s) => new(s.Normalize(NormalizationForm.FormD).Where(c => char.IsLetterOrDigit(c) && c < 128 || c > 591 && char.IsLetter(c)).Select(char.ToLowerInvariant).ToArray());
    static string Limpio(string t) { string b = Regex.Replace(t, @"\s*[\(\[][^)\]]*[\)\]]|\s+-\s.*$|\s+(feat|ft)\b.*$", "", RegexOptions.IgnoreCase).Trim(); return b == "" ? t : b; }
    static string[] Nombres(string a) => Regex.Split(a, @"\s*(?:,|;|&|\+|/|\by\b|\band\b|\bx\b|\bwith\b|\bcon\b|\bfeat\b\.?|\bft\b\.?)\s*", RegexOptions.IgnoreCase).Select(x => x.Trim()).Where(x => x.Length > 1).ToArray();
    static string? Campo(JsonElement e) => e.TryGetProperty("syncedLyrics", out var v) && v.ValueKind == JsonValueKind.String && v.GetString() != "" ? v.GetString() : null; static double Du(JsonElement e) => e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0; static string Te(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    /// Letra con tiempos de LRCLIB (abierta y sin cuenta). Solo se le manda artista, titulo y duracion. ok = false: no se pudo preguntar (sin red); se volvera a intentar.
    public static async Task<(Letra? L, bool Ok)> Buscar(string artista, string titulo, double dur)
    {
        string dir = System.IO.Path.Combine(Diario.Carpeta, "letras"), f = System.IO.Path.Combine(dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(artista + "\n" + titulo)))[..16] + ".lrc"); try
        {
            if (File.Exists(f)) { string ya = await File.ReadAllTextAsync(f); if (ya.Length > 12 || DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromDays(2)) return (ya.Length > 12 ? Leer(ya) : null, true); } /* si no habia, se vuelve a mirar a los dos dias */ if (!Ajustes.LetraRed) return (null, true); string q = $"artist_name={Uri.EscapeDataString(artista)}&track_name={Uri.EscapeDataString(titulo)}"; string? lrc = null;
            if (dur > 0) { using var r = await web.GetAsync($"https://lrclib.net/api/get?{q}&duration={(int)Math.Round(dur)}"); if (r.IsSuccessStatusCode) lrc = Campo(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement); else if (r.StatusCode != HttpStatusCode.NotFound) return (null, false); }
            if (lrc == null) lrc = JsonDocument.Parse(await web.GetStringAsync($"https://lrclib.net/api/search?{q}")).RootElement.EnumerateArray().Where(x => Campo(x) != null).Select(x => (x, d: Math.Abs(Du(x) - dur))).Where(x => dur <= 0 || x.d < 4).OrderBy(x => x.d).Select(x => Campo(x.x)).FirstOrDefault();
            if (lrc == null)
            {   // La base suele tener los duetos a nombre de uno solo, y el titulo sin «(feat. ...)».
                string t = Limpio(titulo), lt = Llano(t); var no = Nombres(artista).Append(artista).Distinct().ToArray(); var ln = no.Select(Llano).Where(x => x != "").ToArray(); if (ln.Length > 0) foreach (string p in no.Take(4).Select(n => $"artist_name={Uri.EscapeDataString(n)}&track_name={Uri.EscapeDataString(t)}").Append("q=" + Uri.EscapeDataString(t + " " + no[0])))
                { lrc = JsonDocument.Parse(await web.GetStringAsync("https://lrclib.net/api/search?" + p)).RootElement.EnumerateArray().Where(e => Campo(e) != null && Llano(Limpio(Te(e, "trackName"))) == lt && Llano(Te(e, "artistName")) is var a && ln.Any(x => a.Contains(x) || x.Contains(a) && a != "") && (dur <= 0 || Math.Abs(Du(e) - dur) < 4)).OrderBy(e => dur > 0 ? Math.Abs(Du(e) - dur) : 0).Select(Campo).FirstOrDefault(); if (lrc != null) break; }
            }
            Directory.CreateDirectory(dir); await File.WriteAllTextAsync(f, lrc ?? "[no hay]"); return (lrc == null ? null : Leer(lrc), true);
        }
        catch (Exception e) { Diario.Apuntar("letra", e); return (null, false); }
    }
    public int Indice(double t) { int a = 0, b = Lineas.Count; while (a < b) { int m = (a + b) / 2; if (Lineas[m].T <= t + 0.08) a = m + 1; else b = m; } return a - 1; }
    /// Cuanto dura cantada una linea: hasta la siguiente, o menos si despues hay un silencio largo.
    public double Canta(int i) { double hasta = i + 1 < Lineas.Count ? Lineas[i + 1].T : Lineas[i].T + 5; return Math.Max(0.3, Math.Min((hasta - Lineas[i].T) * 0.92, 0.6 + Lineas[i].S.Length * 0.085)); }
}

/// Lo que suena, venga de la app que venga. Lo llena Vigia; lo leen todas las pantallas.
static class Musica
{
    static volatile Cancion? actual; static volatile Letra? letra; static int serie; static string buscada = ""; static double otraVez; public static Android.Media.Session.MediaController? Mando; public static event Action? Cambio; public static Cancion? Actual => actual; public static Letra? Letra => letra; public static volatile bool Buscando;
    static int muestran; public static bool EsMuestra => actual == null && muestran > 0; public static void UsaMuestra(bool si) { System.Threading.Interlocked.Add(ref muestran, si ? 1 : -1); Escucha.Revisa(); }

    public static (string, string, bool) Limpiar(string titulo, string? artista)
    {
        string t = Regex.Replace(titulo, @"\s*[\(\[][^)\]]*(official|oficial|video|audio|lyric|letra|visuali[sz]er|remaster|\bhd\b|\b4k\b|\bmv\b)[^)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Trim(), a = (artista ?? "").Replace(" - Topic", "").Trim(); if (t == "") t = titulo.Trim(); if (a is "<unknown>") a = "";
        if (a != "") return (t, a, false); var p = Regex.Split(t, @"\s+[-–—]\s+"); return p.Length == 2 ? (p[1].Trim(), p[0].Trim(), true) : (t, "", true);
    }
    /// Pone lo que suena. La portada y sus colores llegan despues, sin parar a nadie.
    public static void Poner(Cancion? c, Func<Bitmap?>? portada)
    {
        var ant = actual; if (c == null) { if (ant == null) return; actual = null; letra = null; buscada = ""; Avisa(); return; } bool otra = ant?.Clave != c.Clave; if (!otra) { c.Portada = ant!.Portada; c.Paleta = ant.Paleta; c.Serie = ant.Serie; } else c.Serie = System.Threading.Interlocked.Increment(ref serie); actual = c;
        if (portada != null && (otra || c.Portada == null)) { string k = c.Clave; Task.Run(() => { try { var b = portada(); if (b == null) return; var u = Cuadrada(b); var pa = Paleta.De(u); var x = actual; if (x == null || x.Clave != k) return; x.Portada = u; x.Paleta = pa; x.Serie = System.Threading.Interlocked.Increment(ref serie); Avisa(); } catch (Exception e) { Diario.Apuntar("portada", e); } }); }
        if (buscada != c.Clave || letra == null && otraVez > 0 && Oido.Reloj > otraVez) Busca(c); Avisa();
    }
    static void Busca(Cancion c)
    {
        string k = buscada = c.Clave; otraVez = 0; letra = null; if (c.Titulo == "") return; Buscando = true; Task.Run(async () => { await Task.Delay(350); /* quien salta canciones seguidas no pregunta por todas */ if (buscada != k) return; var (l, ok) = await Aureola.Letra.Buscar(c.Artista, c.Titulo, actual?.Duracion ?? c.Duracion); if (buscada != k) return; letra = l; Buscando = false; otraVez = ok ? 0 : Oido.Reloj + 30; Avisa(); });
    }
    public static void Reintenta() { if (letra == null && otraVez > 0 && Oido.Reloj > otraVez && actual is { } c) Busca(c); }
    static Bitmap Cuadrada(Bitmap b) { using var s = b.GetConfig() == Bitmap.Config.Argb8888 ? null : b.Copy(Bitmap.Config.Argb8888!, false); var o = s ?? b; int l = Math.Min(o.Width, o.Height), t = Math.Clamp(l, 256, 1024); var r = Bitmap.CreateBitmap(t, t, Bitmap.Config.Argb8888!)!; using var cv = new Canvas(r); using var p = new Paint(PaintFlags.FilterBitmap | PaintFlags.AntiAlias); cv.DrawBitmap(o, new Rect((o.Width - l) / 2, (o.Height - l) / 2, (o.Width + l) / 2, (o.Height + l) / 2), new Rect(0, 0, t, t), p); return r; }
    static void Avisa() { Escucha.Revisa(); Cambio?.Invoke(); }

    public static void Manda(string que, double x = 0)
    {
        if (actual == null) { var m = Muestra.Cancion; if (que == "pausa") { m.Pos = m.Ahora; m.PosEn = SystemClock.ElapsedRealtime(); m.Sonando = !m.Sonando; Avisa(); } else if (que == "ir") { m.Pos = m.Duracion * x; m.PosEn = SystemClock.ElapsedRealtime(); } else { Muestra.Otra(que == "sig" ? 1 : -1); Avisa(); } return; }
        try { var t = Mando?.GetTransportControls(); if (t == null) return; switch (que) { case "pausa": if (actual.Sonando) t.Pause(); else t.Play(); break; case "sig": t.SkipToNext(); break; case "ant": t.SkipToPrevious(); break; case "ir": if (actual.Duracion > 0) t.SeekTo((long)(actual.Duracion * x * 1000)); break; } } catch (Exception e) { Diario.Apuntar("mando", e); }
    }
    /// Un golpe suave al empezar cada palabra, para el pulso.
    public static float Golpe(double t)
    {
        var l = actual != null ? letra : Muestra.Letra; double p; if (l != null && l.Indice(t) is >= 0 and var i && l.Lineas[i].S != "") { double a = l.Lineas[i].T, d = l.Canta(i); int n = Math.Max(1, l.Lineas[i].S.Count(c => c == ' ') + 1); p = t - a < d ? (t - a) % (d / n) : t - a - d + d / n; } else p = t % 1.1; return p < 0 ? 0 : MathF.Exp((float)(-p * 5.5));
    }
}

/// Una cancion inventada, con su portada dibujada y su letra propia, para ver los modos sin poner musica.
static class Muestra
{
    static readonly (string Es, string En, string Tono)[] titulos = { ("Luz de medianoche", "Midnight Light", "0"), ("Marea alta", "High Tide", "1"), ("Ciudad de papel", "Paper City", "2") }; static int cual; static Cancion? c; static Letra? l; static bool en;
    const string Es = "[00:01.20]Enciende la noche\n[00:03.60]que la ciudad respira\n[00:06.40]baja la luna\n[00:08.40]y se queda a bailar\n[00:11.40]Los bordes laten\n[00:13.60]con cada latido\n[00:16.20]todo el silencio\n[00:18.40]se vuelve color\n[00:21.60]Sube la marea\n[00:23.80]sube la canción\n[00:26.40]y en la pantalla\n[00:28.60]se enciende tu voz\n[00:32.00]Quédate un poco\n[00:34.20]que falta el final\n[00:37.00]la luz de la calle\n[00:39.40]nos va a acompañar\n[00:42.60]Sube la marea\n[00:44.80]sube la canción\n[00:47.40]y en la pantalla\n[00:49.60]se enciende tu voz\n[00:53.00]";
    const string En = "[00:01.20]Light up the evening\n[00:03.60]the city is breathing\n[00:06.40]down comes the moon\n[00:08.40]and it stays for a dance\n[00:11.40]Edges are beating\n[00:13.60]with every heartbeat\n[00:16.20]all of the silence\n[00:18.40]is turning to color\n[00:21.60]Tide keeps on rising\n[00:23.80]the song rises too\n[00:26.40]and here on the glass\n[00:28.60]your voice lights the room\n[00:32.00]Stay for a moment\n[00:34.20]the end is not near\n[00:37.00]the light of the street\n[00:39.40]will follow us here\n[00:42.60]Tide keeps on rising\n[00:44.80]the song rises too\n[00:47.40]and here on the glass\n[00:49.60]your voice lights the room\n[00:53.00]";
    public static Letra Letra { get { _ = Cancion; return l!; } }
    public static Cancion Cancion { get { var x = c; if (x == null || en != Idioma.En) x = Hacer(true); if (x.Sonando && x.Ahora >= x.Duracion - 0.05) { x.Pos = 0; x.PosEn = SystemClock.ElapsedRealtime(); } return x; } }
    static int nSerie = -10; public static void Otra(int d) { cual = (cual + d + titulos.Length) % titulos.Length; Hacer(c?.Sonando ?? true); }
    static Cancion Hacer(bool suena) { lock (titulos) { en = Idioma.En; l = Aureola.Letra.Leer(en ? En : Es)!; var b = Portada(cual); return c = new Cancion { App = "Aureola", Titulo = en ? titulos[cual].En : titulos[cual].Es, Artista = Di("Canción de muestra"), Sonando = suena, Duracion = 58, Portada = b, Paleta = Paleta.De(b), Serie = --nSerie }; } }
    public static Bitmap Portada(int cual)
    {
        const int T = 720; var b = Bitmap.CreateBitmap(T, T, Bitmap.Config.Argb8888!)!; using var cv = new Canvas(b); using var p = new Paint(PaintFlags.AntiAlias); Color H(string h) => Color.ParseColor(h); void Grad(string[] h) { using var g = new LinearGradient(0, 0, T * 0.25f, T, h.Select(x => H(x).ToArgb()).ToArray(), null, Shader.TileMode.Clamp!); p.SetShader(g); cv.DrawRect(0, 0, T, T, p); p.SetShader(null); }
        if (cual == 0) { Grad(new[] { "#241055", "#7a1f7d", "#ff4f7b" }); p.Color = H("#ffd8a0"); cv.DrawCircle(T * 0.62f, T * 0.36f, 118, p); for (int k = 0; k < 4; k++) { p.Color = H(new[] { "#d92f77", "#9b1f78", "#5b1866", "#2a0f45" }[k]); using var o = new Path(); float y0 = T * (0.52f + 0.115f * k); o.MoveTo(0, T); for (int x = 0; x <= T; x += 6) o.LineTo(x, y0 + 26 * MathF.Sin(x * 0.011f + k * 1.7f) + 12 * MathF.Sin(x * 0.023f + k)); o.LineTo(T, T); o.Close(); cv.DrawPath(o, p); } }
        else if (cual == 1) { Grad(new[] { "#032b43", "#0a6e8c", "#35d0ba" }); p.SetStyle(Paint.Style.Stroke); p.StrokeWidth = 15; for (int i = 9; i > 0; i--) { p.Color = H(i % 3 == 0 ? "#ffd23f" : i % 2 == 0 ? "#e8fff8" : "#0b4f6c"); p.Alpha = 70 + i * 20; cv.DrawCircle(T * 0.5f, T * 0.78f, i * 52, p); } p.SetStyle(Paint.Style.Fill); p.Color = H("#ff6b4a"); cv.DrawCircle(T * 0.5f, T * 0.78f, 34, p); }
        else { Grad(new[] { "#f6e7cf", "#f2c9a1", "#e98a6b" }); var r = new Random(5); for (int i = 0; i < 15; i++) { float w = 60 + r.Next(70), h = 150 + r.Next(360), x = -30 + i * 52; p.Color = H(new[] { "#1f4e5f", "#e4572e", "#f3a712", "#2a2d43", "#a8c686" }[i % 5]); cv.DrawRect(x, T - h, x + w, T, p); p.Color = new Color(255, 245, 220, 200); for (int j = 0; j < h / 46; j++) if (r.Next(3) > 0) cv.DrawRect(x + 14 + r.Next(3) * 12, T - h + 18 + j * 44, x + 26 + r.Next(3) * 12, T - h + 34 + j * 44, p); } p.Color = H("#e4572e"); cv.DrawCircle(T * 0.25f, T * 0.22f, 62, p); }
        return b;
    }
}
