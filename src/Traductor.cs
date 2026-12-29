using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Aureola;

/// Traduce la letra en esta PC, con el traductor de Firefox. La primera vez baja el idioma (unos 25 MB); la letra nunca sale de aqui.
/// Cada cancion se traduce una vez y queda guardada en datos\traducciones.
public sealed class Traductor : IDisposable
{
    const string Lista = "https://storage.googleapis.com/moz-fx-translations-data--303e-prod-translations-data/db/models.json"; public static readonly (string Id, string Nombre)[] Idiomas = { ("es", "Español"), ("en", "English"), ("pt", "Português"), ("fr", "Français"), ("it", "Italiano"), ("de", "Deutsch"), ("pl", "Polski"), ("tr", "Türkçe"), ("ru", "Русский"), ("ja", "日本語"), ("ko", "한국어"), ("zh", "中文") };
    static string Casa => Path.Combine(Ajustes.Carpeta, "traductor"); static string Hechas => Path.Combine(Ajustes.Carpeta, "traducciones"); static readonly HttpClient web = new() { Timeout = TimeSpan.FromMinutes(6) };
    readonly Ajustes aj; readonly Control hilo; Form marco; WebView2 w; TaskCompletionSource<bool> nace; readonly Dictionary<int, TaskCompletionSource<JsonElement>> pend = new(); int n; readonly SemaphoreSlim una = new(1, 1); DateTime uso = DateTime.UtcNow; readonly System.Windows.Forms.Timer sobra = new() { Interval = 15000 }; volatile string estado = ""; Letra ultima; string ultimaA = "";
    public string Estado => estado; public Traductor(Ajustes aj, Control hilo) { this.aj = aj; this.hilo = hilo; sobra.Tick += (_, _) => { if (w != null && una.CurrentCount == 1 && (DateTime.UtcNow - uso).TotalSeconds > 90) Cerrar(); }; sobra.Start(); }
    /// A que idioma: el elegido, o el de Aureola.
    public static string Destino(Ajustes aj) => aj.TraducirA != "" ? aj.TraducirA : aj.Lengua != "" ? aj.Lengua : System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is var c && Idiomas.Any(x => x.Id == c) ? c : "en";

    /// Se llama a menudo, desde el hilo de ventanas. Si falta traducir la letra que suena, se pone a ello.
    public void Mirar(Letra l, Cancion c)
    {
        if (!aj.Traducir || l == null || c == null) return; string a = Destino(aj); if (ReferenceEquals(l, ultima) && ultimaA == a) return; ultima = l; ultimaA = a; l.Trad = null; estado = ""; _ = Hacer(l, c.Clave, a);
    }
    public void OtraVez() => ultima = null;
    async Task Hacer(Letra l, string clave, string a)
    {
        string f = Path.Combine(Hechas, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(clave + "\n" + string.Join("\n", l.Lineas.Select(x => x.S)))))[..18] + "." + a + ".json"); try
        {
            if (File.Exists(f)) { var ya = JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(f)); if (ya?.Length == l.Lineas.Count) { l.Trad = ya; estado = ya.All(x => x == "") ? Di("Esta letra ya está en ese idioma.") : ""; return; } }
            await una.WaitAsync(); try
            {
                if (!ReferenceEquals(l, ultima) || ultimaA != a) return; var de = Lenguas(l.Lineas.Select(x => x.S).ToArray()); var r = new string[l.Lineas.Count]; Array.Fill(r, ""); foreach (var g in Enumerable.Range(0, r.Length).Where(i => de[i] != "" && de[i] != a).GroupBy(i => de[i]).OrderByDescending(g => g.Count()))
                {
                    var pasos = await Pasos(g.Key, a); if (pasos == null) { estado = Dif($"Todavía no hay traductor de {Nombre(g.Key)}."); continue; } if (!ReferenceEquals(l, ultima)) return; estado = Di("Traduciendo…"); var tx = g.Select(i => l.Lineas[i].S).Distinct().ToArray(); var j = await Pedir(new { lineas = tx, pasos }); if (j.ValueKind != JsonValueKind.Object || !j.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) throw new Exception(j.ValueKind == JsonValueKind.Object && j.TryGetProperty("por", out var po) ? po.GetString() : "sin respuesta");
                    var z = j.GetProperty("lineas").EnumerateArray().Select(x => x.GetString() ?? "").ToArray(); for (int q = 0; q < Math.Min(tx.Length, z.Length); q++) foreach (int i in g.Where(i => l.Lineas[i].S == tx[q])) r[i] = Igual(tx[q], z[q]) ? "" : Como(tx[q], z[q].Trim()); l.Trad = (string[])r.Clone();
                }
                l.Trad = r; if (r.All(x => x == "")) { if (estado is "" || estado == Di("Traduciendo…")) estado = Di("Esta letra ya está en ese idioma."); } else estado = ""; Directory.CreateDirectory(Hechas); if (estado == "" || estado == Di("Esta letra ya está en ese idioma.")) await File.WriteAllTextAsync(f, JsonSerializer.Serialize(r)); Diario.Apuntar($"traducción: {r.Count(x => x != "")} de {r.Length} líneas, de {string.Join("+", de.Where(x => x != "").Distinct())} a {a}");
            }
            finally { una.Release(); uso = DateTime.UtcNow; }
        }
        catch (Exception e) { Diario.Apuntar("traducción", e); if (ReferenceEquals(l, ultima)) { estado = e is HttpRequestException or TaskCanceledException ? Di("Sin conexión: no se pudo bajar el idioma.") : e is WebView2RuntimeNotFoundException ? Di("Falta «Microsoft Edge WebView2» en este Windows.") : Di("No se pudo traducir esta letra."); } }
    }
    /// Si la linea empieza en minuscula, su traduccion tambien.
    static string Como(string a, string b) => a.Length > 0 && b.Length > 1 && char.IsLower(a[0]) && char.IsUpper(b[0]) && !char.IsUpper(b[1]) && !(b[0] == 'I' && !char.IsLetter(b[1])) ? char.ToLower(b[0]) + b[1..] : b;
    static bool Igual(string a, string b) => Clip.Llano(a) == Clip.Llano(b); public static string Nombre(string id) => Idiomas.FirstOrDefault(x => x.Id == id).Nombre ?? id;

    // ---- en que idioma esta cada linea ----
    static readonly Dictionary<string, HashSet<string>> comunes = new() {
        ["es"] = P("que de no la el y en me tu te mi es lo un los una se por con para si yo como pero más ya quiero cuando todo eres las del al soy está esta nada porque hoy voy muy sin contigo conmigo hay estoy tengo siempre nunca vida amor noche"), ["en"] = P("the you i to and me a my it in of your that on is all be for i'm we with but so don't just can like when what do know it's this no love are was she he if up down out never got"),
        ["pt"] = P("que não você eu de e o a me meu minha é um uma do da pra em se mas com por tá mais quando seu sua ela ele isso nós vou tudo muito sem até foi ser está gente amor nada"), ["fr"] = P("je tu de la le et les que est pas mon ma un une moi toi dans pour on à des qui nous mais c'est j'ai me te sur ne plus tout comme sans avec ce elle il t'as suis"),
        ["it"] = P("che di non la il e un una mi ti è per io tu sono con ma se come più del della ho hai solo questo quando mio mia tutto lo gli le nel anche perché senza notte"), ["de"] = P("ich du und die der das nicht ist ein eine mir mich dich dir wir es in zu auf mit so wenn wie nur bin hab was aber sind für noch mein dein alles nie doch"),
        ["pl"] = P("nie to i w się na że mnie ja ty jest z do mi co tak jak już bo ale po gdy dla cię tylko jestem moje kiedy ze za"), ["tr"] = P("bir ve bu ben sen beni seni ne de da var yok için gibi çok her benim bana sana gel aşk kadar ama şimdi değil"), ["ca"] = P("que de i la el no em és amb per un una els les si tu jo com més però quan sóc vull ets"), ["nl"] = P("ik je en de het een niet dat is van mij jij wat maar met voor zo als op in ben heb nog naar"), ["ro"] = P("și nu eu tu că de la mă te în un o ce mai cu pe sunt e să am când dar"), ["id"] = P("aku kau yang di dan tak ku ini itu dengan untuk cinta kamu tidak hati ada akan"), ["sv"] = P("jag du och det är att en inte på som för mig dig med vi så kan har när"),
    }; static HashSet<string> P(string s) => s.Split(' ').ToHashSet();
    static readonly char[] Corta = " ,.;:!?¡¿\"()[]…—-«»“”*♪\t".ToCharArray();
    /// Un idioma por linea ("" = no hay nada que traducir). La linea corta o dudosa se queda con el de la cancion; asi una frase en ingles dentro de una letra en espanol tambien se traduce.
    public static string[] Lenguas(string[] l)
    {
        static string PorLetra(string s) { int ha = 0, ka = 0, han = 0, ci = 0, gr = 0, ar = 0, he = 0, th = 0, hi = 0, la = 0; foreach (char c in s) { if (c >= 0xAC00 && c <= 0xD7A3 || c >= 0x1100 && c <= 0x11FF) ha++; else if (c >= 0x3040 && c <= 0x30FF) ka++; else if (c >= 0x4E00 && c <= 0x9FFF) han++; else if (c >= 0x0400 && c <= 0x04FF) ci++; else if (c >= 0x0370 && c <= 0x03FF) gr++; else if (c >= 0x0600 && c <= 0x06FF) ar++; else if (c >= 0x0590 && c <= 0x05FF) he++; else if (c >= 0x0E00 && c <= 0x0E7F) th++; else if (c >= 0x0900 && c <= 0x097F) hi++; else if (char.IsLetter(c)) la++; } int o = ha + ka + han + ci + gr + ar + he + th + hi; if (o == 0 || o * 3 < la) return la > 0 ? "la" : ""; return ha > 0 && ha >= han ? "ko" : ka > 0 ? "ja" : han > 0 ? "zh" : ci > 0 ? s.IndexOfAny("іїєґІЇЄҐ".ToCharArray()) >= 0 ? "uk" : "ru" : gr > 0 ? "el" : ar > 0 ? "ar" : he > 0 ? "he" : th > 0 ? "th" : "hi"; }
        var r = l.Select(PorLetra).ToArray(); bool kana = r.Contains("ja"); for (int i = 0; i < r.Length; i++) if (r[i] == "zh" && kana) r[i] = "ja"; bool uk = r.Contains("uk"); for (int i = 0; i < r.Length; i++) if (r[i] == "ru" && uk) r[i] = "uk";
        Dictionary<string, int> Votos(IEnumerable<string> ls) { var v = comunes.Keys.ToDictionary(k => k, _ => 0); foreach (var w0 in ls.SelectMany(s => s.ToLowerInvariant().Replace('’', '\'').Split(Corta, StringSplitOptions.RemoveEmptyEntries))) foreach (var (k, h) in comunes) if (h.Contains(w0)) v[k]++; return v; }
        var latin = Enumerable.Range(0, l.Length).Where(i => r[i] == "la").ToArray(); if (latin.Length == 0) return r; var todo = Votos(latin.Select(i => l[i]).Distinct()); string mas = todo.OrderByDescending(x => x.Value).First() is { Value: > 0 } m ? m.Key : "en"; var suyos = todo.Where(x => x.Value >= Math.Max(3, todo[mas] * 0.12)).Select(x => x.Key).ToHashSet(); suyos.Add(mas); suyos.Add("en");
        foreach (int i in latin) { var v = Votos(new[] { l[i] }); var g = v.Where(x => suyos.Contains(x.Key)).OrderByDescending(x => x.Value).ThenByDescending(x => x.Key == mas).First(); r[i] = g.Key != mas && g.Value >= 2 && g.Value >= v[mas] + 2 ? g.Key : mas; } return r;
    }

    // ---- los idiomas que se bajan ----
    static JsonDocument registro; async Task<JsonElement> Registro() { if (registro != null) return registro.RootElement; string f = Path.Combine(Casa, "models.json"); if (!File.Exists(f) || DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(45)) try { Directory.CreateDirectory(Casa); var s = await web.GetStringAsync(Lista); using (JsonDocument.Parse(s)) { } await File.WriteAllTextAsync(f, s); } catch (Exception) when (File.Exists(f)) { } registro = JsonDocument.Parse(await File.ReadAllTextAsync(f)); return registro.RootElement; }
    /// Los modelos que hacen falta para ir de un idioma a otro: uno, o dos pasando por el ingles. Los baja si no estan. Nulo si no existen.
    async Task<List<object>> Pasos(string de, string a) { var r = new List<object>(); foreach (var (x, y) in de == "en" || a == "en" ? new[] { (de, a) } : new[] { (de, "en"), ("en", a) }) { var p = await Uno(x, y); if (p == null) return null; r.Add(p); } return r; }
    async Task<object> Uno(string de, string a)
    {
        var j = await Registro(); if (!j.GetProperty("models").TryGetProperty(de + "-" + a, out var l) || l.GetArrayLength() == 0) return null; static int Nota(JsonElement m) { string e = m.TryGetProperty("releaseStatus", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : "", q = m.GetProperty("architecture").GetString(); return (e.StartsWith("Release") ? e.Contains("Android") ? 0 : 1 : 10) + (q == "base-memory" ? 0 : q == "tiny" ? 1 : 2); }
        var mo = l.EnumerateArray().Where(m => m.TryGetProperty("releaseStatus", out var s) && s.ValueKind == JsonValueKind.String && s.GetString() != "").OrderBy(Nota).FirstOrDefault(); if (mo.ValueKind != JsonValueKind.Object) return null; string ba = j.GetProperty("baseUrl").GetString().TrimEnd('/'), dir = Path.Combine(Casa, de + "-" + a), eti = mo.GetProperty("files").GetProperty("model").GetProperty("path").GetString(), marca = Path.Combine(dir, "cual.txt"); var fs = mo.GetProperty("files").EnumerateObject().Select(x => (Que: x.Name, Ruta: x.Value.GetProperty("path").GetString(), Huella: x.Value.TryGetProperty("uncompressedHash", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() : null)).ToList(); static string Nom(string ruta) => Path.GetFileName(ruta).Replace(".gz", "");
        if (!File.Exists(marca) || await File.ReadAllTextAsync(marca) != eti || fs.Any(x => !File.Exists(Path.Combine(dir, Nom(x.Ruta)))))
        {
            Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir)) File.Delete(f); string que = Nombre(de) + " → " + Nombre(a); estado = Di("Bajando el idioma…"); foreach (var (_, ruta, huella) in fs)
            {
                using var r = await web.GetAsync(ba + "/" + ruta, HttpCompletionOption.ResponseHeadersRead); r.EnsureSuccessStatusCode(); long tot = r.Content.Headers.ContentLength ?? 0, va = 0; string f = Path.Combine(dir, Nom(ruta)), t = f + ".baja"; using (var s = await r.Content.ReadAsStreamAsync()) using (var o = File.Create(t)) { var b = new byte[1 << 16]; int k; while ((k = await s.ReadAsync(b)) > 0) { await o.WriteAsync(b.AsMemory(0, k)); va += k; if (tot > 4_000_000) estado = Dif($"Bajando: {va * 100 / tot} %"); } }
                if (ruta.EndsWith(".gz")) { using (var e = new GZipStream(File.OpenRead(t), CompressionMode.Decompress)) using (var o = File.Create(f)) await e.CopyToAsync(o); File.Delete(t); } else File.Move(t, f, true); if (huella != null) { using var q = File.OpenRead(f); if (!Convert.ToHexString(await SHA256.HashDataAsync(q)).Equals(huella, StringComparison.OrdinalIgnoreCase)) { q.Close(); File.Delete(f); throw new IOException("el idioma llegó incompleto"); } }
            }
            await File.WriteAllTextAsync(marca, eti); Diario.Apuntar("traductor: bajado " + que);
        }
        string U(string ruta) => "https://modelos.example/" + de + "-" + a + "/" + Uri.EscapeDataString(Nom(ruta)); string Busca(string q) => fs.Where(x => x.Que.Equals(q, StringComparison.OrdinalIgnoreCase)).Select(x => U(x.Ruta)).FirstOrDefault(); var vo = fs.Where(x => x.Que.Contains("vocab", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.Que.StartsWith("src", StringComparison.OrdinalIgnoreCase) ? 0 : 1).Select(x => U(x.Ruta)).ToArray(); return new { par = de + ">" + a, modelo = Busca("model"), lex = Busca("lexicalShortlist"), vocab = vo, suma = !eti.Contains("alpha") };
    }

    // ---- la pagina escondida ----
    async Task<JsonElement> Pedir(object x)
    {
        var f = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously); int yo = ++n; var listo = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); hilo.BeginInvoke(async () => { try { await Abrir(); lock (pend) pend[yo] = f; var d = JsonSerializer.SerializeToNode(x).AsObject(); d["n"] = yo; w.CoreWebView2.PostWebMessageAsJson(d.ToJsonString()); listo.TrySetResult(true); } catch (Exception e) { listo.TrySetException(e); } }); await listo.Task; uso = DateTime.UtcNow; if (await Task.WhenAny(f.Task, Task.Delay(150000)) != f.Task) { lock (pend) pend.Remove(yo); hilo.BeginInvoke(Cerrar); throw new TimeoutException("el traductor no contestó"); } return await f.Task;
    }
    async Task Abrir()
    {
        if (w != null) { await nace.Task; return; } nace = new(TaskCreationOptions.RunContinuationsAsynchronously); marco = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), Size = new Size(200, 100) }; w = new WebView2 { Dock = DockStyle.Fill }; marco.Controls.Add(w); _ = marco.Handle; try
        {
            Directory.CreateDirectory(Casa); var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Casa, "navegador"), new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-extensions")); await w.EnsureCoreWebView2Async(env); var c = w.CoreWebView2; c.SetVirtualHostNameToFolderMapping("traductor.example", Path.Combine(AppContext.BaseDirectory, "web", "traductor"), CoreWebView2HostResourceAccessKind.Allow); c.SetVirtualHostNameToFolderMapping("modelos.example", Casa, CoreWebView2HostResourceAccessKind.Allow);
            c.WebMessageReceived += (quien, m) => { using var j = JsonDocument.Parse(m.WebMessageAsJson); var r = j.RootElement; if (r.TryGetProperty("listo", out _)) { nace.TrySetResult(true); return; } if (r.TryGetProperty("error", out var er)) { Diario.Apuntar("traductor: " + er); lock (pend) { foreach (var p in pend.Values) p.TrySetException(new Exception(er.GetString())); pend.Clear(); } return; } if (r.TryGetProperty("n", out var q)) lock (pend) if (pend.Remove(q.GetInt32(), out var f)) f.TrySetResult(r.Clone()); }; c.ProcessFailed += (_, _) => { Diario.Apuntar("traductor: la página se cerró"); lock (pend) { foreach (var p in pend.Values) p.TrySetException(new Exception("la página se cerró")); pend.Clear(); } hilo.BeginInvoke(Cerrar); };
            c.Navigate("https://traductor.example/traductor.html"); if (await Task.WhenAny(nace.Task, Task.Delay(20000)) != nace.Task) throw new TimeoutException("la página del traductor no abrió");
        }
        catch { nace.TrySetResult(false); Cerrar(); throw; }
    }
    void Cerrar() { var x = w; var m = marco; w = null; marco = null; try { x?.Dispose(); m?.Dispose(); } catch (InvalidOperationException) { } }
    public void Dispose() { sobra.Dispose(); Cerrar(); }
}
