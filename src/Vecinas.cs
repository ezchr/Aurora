using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

/// La de antes y la que sigue, en un momento dado. Segura = lo dice la propia app; si no, es lo que otras veces ha sonado despues.
public sealed class Par
{
    public Pista Antes, Luego; public bool Segura, Espera; public List<Pista> Mas = new(); /* las siguientes, si la app las dice */ public string De = "", ListaYt, Nota = "";
}

/// Averigua que sono antes y que sigue. Windows solo cuenta la cancion de ahora, asi que cada app se mira por donde se deja:
/// la cola propia, la cola de la pagina de YouTube Music, la cancion que Rustify ya ha preparado; y para las demas, lo aprendido.
public sealed class Vecinas : IDisposable
{
    public sealed class Vez { public string T { get; set; } = ""; public string A { get; set; } = ""; public string App { get; set; } = ""; public string Foto { get; set; } = ""; public DateTime Cuando { get; set; } public string Clave => A + "\n" + T; public Pista P => new() { Id = "oida:" + Clip.Llano(Clave), Titulo = T, Artista = A, App = App, Foto = Foto }; }
    static string Ruta => Path.Combine(Ajustes.Carpeta, "seguidas.json"); const int Tope = 800;
    readonly Musica mus; readonly Servicio yt; readonly Propio pro; readonly Ajustes aj; readonly CancellationTokenSource fin = new(); readonly List<Vez> veces = new(); readonly Dictionary<string, (List<Vez> Cinta, int Va)> cintas = new(); readonly Rustify rus = new(); string vista = "", anotada = ""; DateTime vistaEn, cuadraba; readonly SemaphoreSlim ya = new(0, 1);
    public volatile Par Ahora = new();

    public Vecinas(Musica mus, Servicio yt, Propio pro, Ajustes aj)
    {
        this.mus = mus; this.yt = yt; this.pro = pro; this.aj = aj; try { veces = JsonSerializer.Deserialize(File.ReadAllText(Ruta), Hecho.Default.ListVez) ?? new(); } catch (IOException) { } catch (JsonException) { } mus.Cambio += () => { try { ya.Release(); } catch (SemaphoreFullException) { } }; /* otra cancion: se mira en el acto */ Task.Run(Bucle);
    }
    async Task Bucle() { Limpiar(); while (!fin.IsCancellationRequested) { try { Ahora = Mirar(mus.Actual); } catch (Exception e) { Diario.Apuntar("vecinas", e); } try { await ya.WaitAsync(400, fin.Token); } catch (OperationCanceledException) { } } }

    Par Mirar(Cancion c)
    {
        if (c == null) return new Par(); if (c.Clave != vista) { vista = c.Clave; vistaEn = DateTime.UtcNow; } if (anotada != c.App + c.Clave && (DateTime.UtcNow - vistaEn).TotalSeconds > 1) { anotada = c.App + c.Clave; Anotar(c); }
        var r = new Par(); if (!aj.Vecinas && aj.Diseno != 12) return r; string llano = Clip.Llano(c.Clave);
        if (c.Proceso == "Aureola") { (r.Antes, r.Mas) = pro.Vecinas(6); r.Luego = r.Mas.FirstOrDefault(); r.Segura = true; r.De = Di("En tu cola"); r.Nota = r.Luego == null ? Di("Es la última de tu cola.") : Dif($"Sigue «{r.Luego.Titulo}», de tu cola."); return r; }
        var cv = yt.Viva; if (yt.Conectada && cv != null && Misma(cv.Ahora, c)) { r.Antes = cv.Antes; r.Mas = cv.Luego; r.Luego = cv.Luego.FirstOrDefault(); r.Segura = true; r.De = yt.ColaTitulo == "" ? Dif($"En {yt.Nombre}") : yt.ColaTitulo; r.ListaYt = yt.SuenaLista; r.Nota = r.Luego == null ? Di("Es la última de la cola.") : Dif($"Sigue «{r.Luego.Titulo}», según {yt.Nombre}."); cuadraba = DateTime.UtcNow; return r; }

        if (yt.Turno?.Vecinas_(c) is { } tu) { r.Antes = tu.Antes; r.Mas = tu.Luego; r.Luego = tu.Luego.FirstOrDefault(); r.Segura = true; r.De = yt.Turno.Nombre == "" ? Di("En tu lista") : yt.Turno.Nombre; r.Nota = r.Luego == null ? Di("Es la última de la lista.") : Dif($"Sigue «{r.Luego.Titulo}», de {(yt.Turno.Nombre == "" ? Di("tu lista") : "«" + yt.Turno.Nombre + "»")}."); return r; }
        if (c.Proceso == "web" && yt.Web.Cola is { } f)
        {   // Spotify dentro de Aureola: la cola la dice su pagina. Se busca por donde va, porque la pagina y la lista no cambian a la vez.
            var todas = new List<Pista> { f.Ahora }; todas.AddRange(f.Luego); int va = -1, falta = 0; for (int i = 0; i < Math.Min(3, todas.Count); i++) { var p = rus.Completa(todas[i]); if (p == null) falta++; else if (Misma(p, c)) { va = i; break; } }
            bool pronto = (DateTime.UtcNow - vistaEn).TotalSeconds < 6; r.Antes = va == 0 ? rus.Completa(f.Antes) ?? DeCinta(c) : DeCinta(c); r.De = Di("En Spotify");
            if (va < 0 && (falta > 0 || pronto)) { r.Espera = true; r.Nota = Di("Mirando la cola de Spotify…"); return r; }
            if (va < 0 && f.En < vistaEn.AddSeconds(-2)) { r.Espera = false; } // esa lista es de otra cosa: no sirve
            else { var l = todas.Skip(Math.Max(0, va) + 1).Take(6).ToList(); if (l.Count == 0) { r.Segura = true; r.Nota = Di("Es la última de la cola de Spotify."); return r; } var s = rus.Completa(l[0]); if (s == null) { r.Espera = true; r.Nota = Di("Mirando la cola de Spotify…"); return r; } r.Luego = s; r.Segura = true; r.Mas = l.Select(rus.Completa).TakeWhile(p => p != null).ToList(); r.Nota = Dif($"Sigue «{s.Titulo}», según la cola de Spotify."); return r; }
        }
        r.Antes = DeCinta(c) ?? Suele(c.App, llano, -1); if ((Navegador(c.App) || c.Proceso == "web") && yt.Conectada && (DateTime.UtcNow - cuadraba).TotalSeconds < 3) { r.Espera = true; r.Nota = Dif($"Mirando la cola de {yt.Nombre}…"); return r; } // la pagina y Windows no cambian a la vez
        if (rus.Es(c)) { var (l, espera) = rus.Mirar(c); r.Luego = l; r.Segura = l != null; r.Espera = espera; r.Antes ??= rus.Anterior(llano); if (l != null) { r.Mas = new() { l }; r.De = Di("En Rustify"); r.Nota = Dif($"Sigue «{l.Titulo}», que Rustify ya tiene lista."); return r; } if (espera) { r.Nota = Di("Esperando a que Rustify prepare la siguiente…"); return r; } }
        r.Luego = Suele(c.App, llano, 1) ?? (rus.Es(c) ? rus.Quiza(llano) : null); if (r.Luego != null && Clip.Llano(r.Luego.Clave) == llano) r.Luego = null;
        r.Nota = r.Luego != null ? Dif($"Quizá siga «{r.Luego.Titulo}»: así sonó otras veces.") : Navegador(c.App) && !yt.Conectada ? Di("El navegador no lo dice sin la extensión: Biblioteca, YouTube Music.") : Dif($"{c.App} no dice cuál sigue. Aureola lo aprende según escuchas."); return r;
    }
    /// Los datos de una cancion de Spotify de la que solo se sabe el identificador. Nulo si aun se estan pidiendo.
    public Pista Completa(Pista p) => rus.Completa(p);
    static bool Navegador(string a) => Regex.IsMatch(a, "brave|chrome|edge|firefox|opera|vivaldi", RegexOptions.IgnoreCase);
    /// La misma cancion contada por dos sitios: a veces uno pone todos los artistas y el otro solo el primero.
    public static bool Misma(Pista p, Cancion c) { if (p == null || c == null) return false; string Lim(string t) => Clip.Llano(Musica.Limpiar(t, "x").Item1); string a = Lim(p.Titulo), b = Lim(c.Titulo); if (a != b || a == "" && p.Titulo.Trim() != c.Titulo.Trim()) return false; if (c.Artista == "" || p.Artista == "" || c.ArtistaDeducido) return true; string x = Clip.Llano(p.Artista), y = Clip.Llano(c.Artista); return x.Contains(y) || y.Contains(x) || x.StartsWith(Clip.Llano(c.Artista.Split(',')[0])) || y.StartsWith(Clip.Llano(p.Artista.Split(',')[0])); }

    // ---- lo aprendido ----
    void Anotar(Cancion c)
    {
        if (c.Artista == "") return; var v = new Vez { T = c.Titulo, A = c.Artista, App = c.App, Foto = (rus.Es(c) ? rus.Portada(c) : null) ?? c.Foto ?? "", Cuando = DateTime.Now }; string k = Clip.Llano(v.Clave);
        // Una cinta por app: volver a la de antes rebobina, elegir otra corta lo que habia despues.
        var (cin, va) = cintas.TryGetValue(c.App, out var x) ? x : (new List<Vez>(), -1); if (va >= 0 && Clip.Llano(cin[va].Clave) == k) return; if (va > 0 && Clip.Llano(cin[va - 1].Clave) == k) va--; else if (va >= 0 && va + 1 < cin.Count && Clip.Llano(cin[va + 1].Clave) == k) va++; else { cin.RemoveRange(va + 1, cin.Count - va - 1); cin.Add(v); va++; if (cin.Count > 200) { cin.RemoveAt(0); va--; } } cintas[c.App] = (cin, va);
        veces.Add(v); if (veces.Count > Tope) veces.RemoveRange(0, veces.Count - Tope); try { Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta + ".nueva", JsonSerializer.Serialize(veces, Hecho.Default.ListVez)); File.Move(Ruta + ".nueva", Ruta, true); } catch (Exception e) { Diario.Apuntar("seguidas", e); }
    }
    Pista DeCinta(Cancion c) { if (!cintas.TryGetValue(c.App, out var x) || x.Va < 0) return null; bool En(int i) => i >= 0 && i < x.Cinta.Count && x.Cinta[i].Clave == c.Clave; int j = En(x.Va) ? x.Va - 1 : En(x.Va - 1) ? x.Va - 2 : x.Va; return j >= 0 ? x.Cinta[j].P : null; } // vale tambien en el segundo en que aun no esta anotada
    /// Lo que mas veces ha sonado justo antes (-1) o justo despues (1) de esta cancion en esta app.
    Pista Suele(string app, string llano, int d)
    {
        var cu = new Dictionary<string, (int N, Vez V)>(); for (int i = 0; i < veces.Count; i++) { int j = i + d; if (j < 0 || j >= veces.Count || veces[i].App != app || veces[j].App != app || Clip.Llano(veces[i].Clave) != llano || Math.Abs((veces[j].Cuando - veces[i].Cuando).TotalMinutes) > 25) continue; string k = Clip.Llano(veces[j].Clave); if (k != llano) cu[k] = (cu.TryGetValue(k, out var q) ? q.N + 1 : 1, veces[j]); }
        return cu.Count == 0 ? null : cu.Values.OrderByDescending(q => q.N).ThenByDescending(q => q.V.Cuando).First().V.P;
    }
    /// Las miniaturas que ya no nombra nadie se van.
    void Limpiar() { try { var d = Miniaturas.Carpeta; if (!Directory.Exists(d)) return; var fs = Directory.GetFiles(d, "*.jpg"); if (fs.Length < 1500) return; var usa = veces.Select(v => v.Foto).ToHashSet(StringComparer.OrdinalIgnoreCase); foreach (var f in fs.Where(f => !usa.Contains(f))) File.Delete(f); } catch (Exception e) { Diario.Apuntar("miniaturas", e); } }
    public void Dispose() { fin.Cancel(); rus.Dispose(); }
}

/// Una copia pequena de cada portada escuchada, para poder ensenarla cuando ya suena otra cosa.
public static class Miniaturas
{
    public static string Carpeta => Path.Combine(Ajustes.Carpeta, "minis");
    public static string Guardar(System.Drawing.Bitmap b, string clave)
    {
        try { string f = Path.Combine(Carpeta, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(clave)))[..20] + ".jpg"); if (File.Exists(f)) return f; Directory.CreateDirectory(Carpeta); System.Drawing.Bitmap ch; lock (b) ch = new System.Drawing.Bitmap(b, 160, 160); using var m = ch; m.Save(f, System.Drawing.Imaging.ImageFormat.Jpeg); return f; } catch (Exception e) { Diario.Apuntar("miniatura", e); return ""; }
    }
}

/// Rustify no publica su cola, pero al segundo y medio de empezar una cancion baja la siguiente a su cache, y el archivo lleva el identificador.
/// Solo se leen los nombres y las fechas de esos archivos, y su historial; nunca la cuenta ni la sesion.
public sealed class Rustify : IDisposable
{
    static readonly string Base = Environment.GetEnvironmentVariable("AUREOLA_RUSTIFY") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "rustify");
    static string Ruta => Path.Combine(Ajustes.Carpeta, "rustify.json"); static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(9) };
    readonly ConcurrentDictionary<string, Pista> fichas = new(); readonly ConcurrentDictionary<string, DateTime> pedidas = new(); List<(string Id, DateTime T)> historia = new(); DateTime leida; readonly CancellationTokenSource fin = new(); (string Id, DateTime C, DateTime M)[] cache = Array.Empty<(string, DateTime, DateTime)>();

    public Rustify() { try { foreach (var (k, p) in JsonSerializer.Deserialize(File.ReadAllText(Ruta), Hecho.Default.DictionaryStringPista) ?? new()) fichas[k] = p; } catch (IOException) { } catch (JsonException) { } }
    (string Clave, string Id) firme; public string Portada(Cancion c) { string k = Clip.Llano(c.Clave); var f = fichas.Values.FirstOrDefault(p => p.Foto != "" && Clip.Llano(p.Clave) == k)?.Foto; return f; }
    public bool Es(Cancion c) => c.App.StartsWith("Rustify", StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.Combine(Base, "cache", "audio"));

    /// (la siguiente, o null; si todavia puede llegar)
    public (Pista, bool) Mirar(Cancion c)
    {
        Historia(); cache = new DirectoryInfo(Path.Combine(Base, "cache", "audio")).EnumerateFiles("*.ogg").Where(f => f.Name.Length > 22 && Regex.IsMatch(f.Name[..22], "^[0-9A-Za-z]{22}$") && f.Name[22] == '.').Select(f => (f.Name[..22], f.CreationTimeUtc, f.LastWriteTimeUtc)).OrderByDescending(x => x.Item3).ToArray();
        int va = -1, falta = 0; for (int i = 0; i < Math.Min(4, cache.Length); i++) { var p = Ficha(cache[i].Id); if (p == null) falta++; else if (Vecinas.Misma(p, c)) { va = i; break; } }
        if (va < 0) return (null, falta > 0 || c.Ahora < 7); var yo = cache[va]; // la de ahora queda tocada al empezar; lo que se cree despues es la siguiente
        string sig = cache.Take(va).Where(x => x.C > yo.M && x.Id != yo.Id).OrderByDescending(x => x.C).FirstOrDefault().Id; if (sig != null) firme = (c.Clave, sig); else if (firme.Clave == c.Clave) sig = firme.Id; /* al cambiar de altavoz Rustify reabre la de ahora y le mueve la fecha */ if (sig == null) return (null, c.Ahora < 5.5 && (DateTime.UtcNow - yo.M).TotalSeconds < 5.5 || c.Ahora < 45 && new DirectoryInfo(Path.Combine(Base, "cache", "audio")).EnumerateFiles("*.tmp").Any(f => f.CreationTimeUtc > yo.M && (DateTime.UtcNow - f.LastWriteTimeUtc).TotalSeconds < 6)); // un .tmp vivo: la esta bajando
        var s = Ficha(sig); return (s, s == null && !(pedidas.TryGetValue(sig, out var t) && (DateTime.UtcNow - t).TotalSeconds > 12));
    }
    /// Ya estaba en la cache y por eso no se bajo: se mira que vino despues las otras veces.
    public Pista Quiza(string llano)
    {
        var h = historia; for (int i = h.Count - 2; i >= 0; i--) if (Es(h[i].Id, llano) && (h[i + 1].T - h[i].T).TotalMinutes < 25 && cache.Any(x => x.Id == h[i + 1].Id)) return Ficha(h[i + 1].Id);
        var o = cache.OrderBy(x => x.C).ToArray(); int k = Array.FindIndex(o, x => Es(x.Id, llano)); return k >= 0 && k + 1 < o.Length && (o[k + 1].C - o[k].C).TotalMinutes < 25 ? Ficha(o[k + 1].Id) : null;
    }
    public Pista Anterior(string llano) { var h = historia; for (int i = h.Count - 1; i > 0; i--) if (Es(h[i].Id, llano) && (h[i].T - h[i - 1].T).TotalMinutes < 25) return Ficha(h[i - 1].Id); return null; }
    bool Es(string id, string llano) => fichas.TryGetValue(id, out var p) && Clip.Llano(p.Clave) == llano;

    /// Lo ultimo escuchado segun Rustify: da titulos y portadas sin preguntar a internet.
    void Historia()
    {
        var f = Path.Combine(Base, "interface.json"); if (!File.Exists(f)) return; var t = File.GetLastWriteTimeUtc(f); if (t == leida) return; leida = t;
        try
        {
            using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var j = JsonDocument.Parse(s); if (!j.RootElement.TryGetProperty("played", out var l) || l.ValueKind != JsonValueKind.Array) return; var h = new List<(string, DateTime)>();
            foreach (var x in l.EnumerateArray()) { string u = S(x, "uri"); if (!u.StartsWith("spotify:track:") || !DateTime.TryParse(S(x, "added_at"), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var cu)) continue; string id = u[14..], foto = x.TryGetProperty("art", out var a) && a.ValueKind == JsonValueKind.Object && a.TryGetProperty("sources", out var so) && so.ValueKind == JsonValueKind.Array && so.GetArrayLength() > 0 ? S(so[0], "url") : ""; h.Add((id, cu)); fichas.TryAdd(id, new Pista { Id = "sp:" + id, Titulo = S(x, "title"), Artista = S(x, "subtitle"), Foto = Foto(foto), App = "Rustify" }); }
            historia = h.OrderBy(x => x.Item2).ToList();
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { } // lo estaba escribiendo: a la proxima
    }
    static string S(JsonElement j, string k) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
    static string Foto(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Scheme == "https" && Regex.IsMatch(x.Host, @"(^|\.)(scdn\.co|spotifycdn\.com)$") ? u : "";

    /// Una cancion de la que quiza solo se sabe el identificador, con sus datos. null si aun se estan pidiendo.
    public Pista Completa(Pista p) => p == null ? null : p.Titulo != "" && p.Artista != "" ? p : Ficha(p.Id[3..]);
    /// Titulo, artista y portada de un identificador, de la ficha publica de Spotify (la que usan las webs para incrustar canciones). Sin cuenta.
    Pista Ficha(string id)
    {
        if (fichas.TryGetValue(id, out var p)) return p; if (pedidas.TryGetValue(id, out var t) && (DateTime.UtcNow - t).TotalSeconds < 60) return null; pedidas[id] = DateTime.UtcNow;
        Task.Run(async () => { var q = await Traer(id, fin.Token); if (q != null) { fichas[id] = q; Guardar(); } }); return null;
    }
    public static async Task<Pista> Traer(string id, CancellationToken corta = default)
    {
            try
            {
                string h = await web.GetStringAsync("https://open.spotify.com/embed/track/" + id, corta); var m = Regex.Match(h, @"<script id=""__NEXT_DATA__""[^>]*>(.*?)</script>", RegexOptions.Singleline); using var j = JsonDocument.Parse(m.Success ? m.Groups[1].Value : "{}"); var e = j.RootElement; foreach (string k in new[] { "props", "pageProps", "state", "data", "entity" }) if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(k, out e)) { e = default; break; }
                if (e.ValueKind != JsonValueKind.Object) { using var r = await web.GetAsync("https://open.spotify.com/oembed?url=https://open.spotify.com/track/" + id, corta); if (!r.IsSuccessStatusCode) return null; using var o = JsonDocument.Parse(await r.Content.ReadAsStringAsync()); if (S(o.RootElement, "title") == "") return null; return new Pista { Id = "sp:" + id, Titulo = S(o.RootElement, "title"), Foto = Foto(S(o.RootElement, "thumbnail_url")), App = "Rustify" }; } // alguna ficha viene incompleta
                string foto = ""; if (e.TryGetProperty("visualIdentity", out var vi) && vi.TryGetProperty("image", out var im) && im.ValueKind == JsonValueKind.Array) foto = im.EnumerateArray().Where(x => S(x, "url") != "").OrderBy(x => Math.Abs((x.TryGetProperty("maxWidth", out var w) && w.TryGetInt32(out int n) ? n : 0) - 300)).Select(x => S(x, "url")).FirstOrDefault() ?? "";
                var q = new Pista { Id = "sp:" + id, Titulo = S(e, "name"), Artista = e.TryGetProperty("artists", out var ar) && ar.ValueKind == JsonValueKind.Array ? string.Join(", ", ar.EnumerateArray().Select(x => S(x, "name")).Where(x => x != "")) : "", Foto = Foto(foto), Dur = e.TryGetProperty("duration", out var d) && d.TryGetDouble(out double ms) ? ms / 1000 : 0, App = "Rustify" };
                return q.Titulo == "" ? null : q;
            }
            catch (OperationCanceledException) { return null; } catch (Exception e) { Diario.Apuntar("ficha de Spotify", e); return null; }
    }
    void Guardar() { lock (pedidas) try { var d = fichas.ToArray(); if (d.Length > 1200) d = d.Where(x => cache.Any(c => c.Id == x.Key)).ToArray(); Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta, JsonSerializer.Serialize(d.ToDictionary(x => x.Key, x => x.Value))); } catch (Exception e) { Diario.Apuntar("fichas", e); } }
    public void Dispose() => fin.Cancel();
}
