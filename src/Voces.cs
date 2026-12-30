using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace Aureola;

public sealed class Cantante { public long Id { get; set; } public string Nombre { get; set; } = ""; public volatile string Foto = ""; public volatile float[] Huella; }

/// Quien canta cada linea de una cancion a varias voces. Al principio son conjeturas; se afina con cada linea que se oye.
public sealed class Dueto
{
    public readonly string Clave; public readonly Cantante[] Quien; public readonly float[][] H; public readonly int[] De, /* lo que se cree */ Ve, /* lo que se ensena: una burbuja ya puesta no anda brincando */ Antes, Fijo; public volatile bool AMano; public int[] Mano; /* a mano: solo cambia donde lo dijo el usuario */ readonly bool[] puesta, movida; public readonly double[] Cambio; public readonly bool[] Hecha; readonly string[] tx; readonly double[] T; readonly object k = new();
    public Dueto(string clave, Cantante[] q, Letra l) { Clave = clave; Quien = q; int n = l.Lineas.Count; H = new float[n][]; De = new int[n]; Ve = new int[n]; puesta = new bool[n]; movida = new bool[n]; Antes = new int[n]; Fijo = Enumerable.Repeat(-1, n).ToArray(); Cambio = Enumerable.Repeat(-99.0, n).ToArray(); Hecha = l.Lineas.Select(x => x.S.Trim() == "").ToArray(); tx = l.Lineas.Select(x => Clip.Llano(x.S)).ToArray(); T = l.Lineas.Select(x => x.T).ToArray(); }
    public int Oidas => Enumerable.Range(0, De.Length).Count(i => Hecha[i] && tx[i] != ""); public int Total => tx.Count(x => x != ""); public bool Sabe => Quien.Count(q => q.Huella != null) >= 2;
    readonly Dictionary<float[], float[]> limpias = new(ReferenceEqualityComparer.Instance); float[] Li(float[] h) { if (h == null) return null; if (limpias.TryGetValue(h, out var x)) return x; if (limpias.Count > 900) limpias.Clear(); return limpias[h] = Voz.Limpia(h); }
    /// Lo mas probable para toda la cancion a la vez. Se parte de como suena cada cantante en sus canciones y, en unas vueltas, cada voz se ajusta a como suena en esta:
    /// asi se distinguen dos voces parecidas aunque la grabacion entera tire hacia una. Entre lineas se supone que se cambia de cantante de vez en cuando, no a cada paso.
    /// viva: la linea que se acaba de oir a medias; solo esa puede cruzar en pantalla, y si pasa del limite.
    public void Decidir(double ahora, int viva = -1, double limite = 2)
    {
        lock (k)
        {
            int n = De.Length, A = Quien.Length; if (n == 0) return; if (AMano && Mano != null) { for (int i = 0; i < n; i++) { De[i] = Mano[i]; Pasar(i, ahora); } return; } var E = H.Select(Li).ToArray(); var U = Quien.Select(q => Li(q.Huella)).ToArray(); var C = (float[][])U.Clone(); double[,] P = null;
            for (int v = 0; v < 7; v++)
            {
                var e = new double[n, A]; for (int i = 0; i < n; i++) { if (E[i] == null) continue; double m = 0; for (int a = 0; a < A; a++) m += e[i, a] = 14 * (C[a] == null ? 0.2 : Voz.Parecido(E[i], C[a])); for (int a = 0; a < A; a++) e[i, a] -= m / A; }
                for (int i = 0; i < n; i++) if (Fijo[i] >= 0) for (int a = 0; a < A; a++) e[i, a] = Fijo[i] == a ? 60 : 0;
                P = Reparto(e, n, A); if (v == 6 || U.All(u => u == null)) break; for (int a = 0; a < A; a++) { var c = new float[192]; if (U[a] != null) for (int j = 0; j < 192; j++) c[j] = 4 * U[a][j]; float su = U[a] != null ? 1 : 0; for (int i = 0; i < n; i++) if (E[i] != null) { float w = (float)P[i, a] * (Fijo[i] >= 0 ? 3 : 1); /* de lo que corrige el usuario se aprende mas */ su += w; for (int j = 0; j < 192; j++) c[j] += w * E[i][j]; } C[a] = su > 0.5f ? Voz.Norma(c) : null; }
            }
            if (viva >= 0) Traza?.Invoke($"      linea {viva}, {ahora - T[viva]:0.0} s: " + string.Join(" / ", Enumerable.Range(0, A).Select(a => $"{Quien[a].Nombre} {P[viva, a]:0.00}")) + $" (pide {limite:0.00})");
            for (int i = 0; i < n; i++) { int u = 0; for (int a = 1; a < A; a++) if (P[i, a] > P[i, u] + 1e-9) u = a; De[i] = u; if (Fijo[i] >= 0 || !puesta[i]) Pasar(i, ahora); else if (i == viva && !movida[i] && Ve[i] != u && P[i, u] > limite) { movida[i] = true; Pasar(i, ahora); } }
        }
    }
    /// Medido con 48 duetos simulados: 15 cruces por cada 100 burbujas (los cambios de verdad son 13), y equivocados el 1.5 %.
    public static readonly double[] Limites = { 2, 0.95, 0.80, 0.90 }; public int Brincos; public static Action<string> Traza; /* pruebas */ void Pasar(int i, double ahora) { if (Ve[i] == De[i]) return; if (puesta[i]) Brincos++; Antes[i] = Ve[i]; Cambio[i] = puesta[i] ? ahora : -99; Ve[i] = De[i]; }
    /// En cada cuadro. Lo que aun no sale se cambia sin que se note (el globo de «...» se desliza); al empezar a cantarse, la burbuja se queda en su lado: como mucho cruza una vez, al principio y si esta claro.
    public void Mira(double t) { if (!Monitor.TryEnter(k)) return; /* esta decidiendo: al proximo cuadro */ try { for (int i = 0; i < T.Length; i++) if (t < T[i] + 0.12) { puesta[i] = movida[i] = false; if (Ve[i] != De[i]) { Antes[i] = Ve[i]; Cambio[i] = t > T[i] - 0.80 ? t : -99; Ve[i] = De[i]; } } else puesta[i] = true; } finally { Monitor.Exit(k); } }
    /// La primera vez, a mano empieza con lo que se cree ahora. Al ir y volver no se pierde nada.
    public void PonerAMano(bool si) { lock (k) { if (si) Mano ??= (int[])De.Clone(); AMano = si; } }
    /// A mano: desde esa linea hasta el siguiente cambio, canta otro. En automatico, solo esa linea.
    public void Marcar(int i, int a) { lock (k) { if (!AMano || Mano == null) { Fijo[i] = a; return; } int era = Mano[i]; for (int j = i; j < Mano.Length && Mano[j] == era; j++) Mano[j] = a; } }
    /// Que tan probable es cada cantante en cada linea, mirando hacia atras y hacia delante.
    static double[,] Reparto(double[,] e, int n, int A)
    {
        double otro = Math.Exp(-1), to = 1 + (A - 1) * otro, si = 1 / to, no = otro / to; var p = new double[n, A]; for (int i = 0; i < n; i++) { double m = double.MinValue; for (int a = 0; a < A; a++) m = Math.Max(m, e[i, a]); for (int a = 0; a < A; a++) p[i, a] = Math.Exp(Math.Max(-60, e[i, a] - m)); } var F = new double[n, A]; var G = new double[n, A];
        for (int i = 0; i < n; i++) { double s = 0; for (int a = 0; a < A; a++) { double v = 0; if (i == 0) v = 1; else for (int q = 0; q < A; q++) v += F[i - 1, q] * (q == a ? si : no); s += F[i, a] = v * p[i, a]; } for (int a = 0; a < A; a++) F[i, a] /= s; }
        for (int a = 0; a < A; a++) G[n - 1, a] = 1; for (int i = n - 2; i >= 0; i--) { double s = 0; for (int a = 0; a < A; a++) { double v = 0; for (int q = 0; q < A; q++) v += (q == a ? si : no) * p[i + 1, q] * G[i + 1, q]; s += G[i, a] = v; } for (int a = 0; a < A; a++) G[i, a] /= s; }
        for (int i = 0; i < n; i++) { double s = 0; for (int a = 0; a < A; a++) s += F[i, a] *= G[i, a]; for (int a = 0; a < A; a++) F[i, a] /= s; } return F;
    }
}

/// Averigua quien canta cada linea: los cantantes, sus fotos y los avances de sus canciones salen del catalogo publico de Deezer; reconocerlos se hace aqui, con lo que suena.
public sealed class Voces : IDisposable
{
    readonly Musica mus; readonly Ajustes aj; volatile Dueto actual; public Dueto Ahora => actual; volatile bool fin; string de = ""; Letra deL; readonly object k = new(); readonly HashSet<string> sinSuerte = new(); static readonly string dir = Path.Combine(Ajustes.Carpeta, "voces"); double visto; int guardadas; volatile bool nueva = true; // falsa mientras queden lineas aprendidas con la version anterior
    static readonly HttpClient web = Web_(); static HttpClient Web_() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(12) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Aureola/0.1"); return h; }
    public Voces(Musica m, Ajustes a) { mus = m; aj = a; new Thread(() => { while (!fin) { try { Paso(); } catch (Exception e) { Diario.Apuntar("voces", e); Thread.Sleep(3000); } Thread.Sleep(Quiere && mus.Actual is { Sonando: true } ? 90 : 400); } }) { IsBackground = true, Name = "voces", Priority = ThreadPriority.BelowNormal }.Start(); }
    public bool Quiere => aj.Fondo == 4 && !aj.EscenasFuera.Contains(LetraViva.Dueto_) && Voz.Hay;
    public bool Escucha => Quiere && (actual is not { } d || d.Quien.Length > 1 && d.Oidas < d.Total); // hace falta oir solo a la app de musica
    public string Estado { get { var d = actual; if (Voz.Falta) return Di("Falta «Visual C++» de Microsoft, gratis. Instálalo y reinicia Aureola."); if (!Quiere) return Di("Apagado"); if (mus.Actual == null) return Di("No suena nada"); if (mus.Letra == null) return Di("Esta canción no tiene letra con tiempos"); if (d == null) return de == "" ? "" : Di("Mirando quién canta…"); if (d.Quien.Length < 2) return Di("Esta canción es de una sola voz"); string q = string.Join(" y ", d.Quien.Select(x => x.Nombre)); return d.AMano ? Dif($"{q}: a mano, solo cambia donde tú digas") : !d.Sabe ? Dif($"{q}: aprendiendo cómo suenan…") : d.Oidas < d.Total * 0.97 ? Dif($"{q}: {d.Oidas} de {d.Total} líneas reconocidas") : Dif($"{q}: canción aprendida"); } }

    // ---- el reloj: que muestra de la cinta es que segundo de la cancion ----
    Cinta cinta; double ancla = double.NaN, desde = 1e9, t; string claveR = ""; bool suena;
    public Cinta Grabar(int hz) { lock (k) { if (cinta?.Hz != hz) { cinta = new Cinta(hz); ancla = double.NaN; } return cinta; } }
    public void Marcar(string clave, double seg, bool toca)
    {
        lock (k) { t = seg; suena = toca; if (cinta == null) return; double a = cinta.Van - seg * cinta.Hz; double sa = Math.Abs(a - ancla) / cinta.Hz; if (clave != claveR || !toca || double.IsNaN(ancla) || sa > 1.4) { claveR = clave; ancla = a; desde = seg + 0.05; } else ancla += (a - ancla) * (sa > 0.12 ? 1 : 0.04); /* si el reloj se corrige unas decimas, lo grabado sigue valiendo */ }
    }

    Voz voz; readonly Dictionary<int, int> etapa = new();
    void Paso()
    {
        if (voz != null && Environment.TickCount64 / 1000.0 - visto > 60) { voz.Dispose(); voz = null; GC.Collect(2, GCCollectionMode.Forced, false); } // ya se la sabe: se suelta la memoria
        var c = mus.Actual; var l = mus.Letra; if (!Quiere || c == null || l == null || c.Artista == "" || c.ArtistaDeducido && !aj.LetraNavegador) { if (actual is { } v && v.Clave != c?.Clave) { Guardar(v); actual = null; de = ""; deL = null; } return; }
        if (de != c.Clave || !ReferenceEquals(deL, l)) { if (actual != null) Guardar(actual); actual = null; de = c.Clave; deL = l; etapa.Clear(); if (!sinSuerte.Contains(c.Clave)) _ = Cargar(c, l); }
        var d = actual; if (d == null || d.Quien.Length < 2) return; Cinta ci; double an, ini, ah; lock (k) { if (!suena || claveR != d.Clave || cinta == null) return; ci = cinta; an = ancla; ini = desde; ah = t; }
        int i = l.Indice(ah); for (int j = Math.Max(0, i - 2); j <= i; j++)
        {
            if (d.Hecha[j] || l.Lineas[j].T < ini) continue; double T0 = l.Lineas[j].T, T1 = T0 + l.Canta(j), pas = ah - T0; bool todo = ah > T1 + 0.12; etapa.TryGetValue(j, out int e); if (!todo && e == 0 && d.H[j] != null) continue; /* ya hay algo mejor que un trozo */ if (!todo && !(pas > 1.05 && e < 1) && !(pas > 1.9 && e < 2) && !(pas > 3.2 && e < 3)) continue; etapa[j] = pas > 3.2 ? 3 : pas > 1.9 ? 2 : 1; double A = todo ? T1 : ah - 0.05;
            var h = Oir(ci, an, T0 - 0.05, A, todo ? 8 : 5); if (h != null) d.H[j] = h; if (todo) d.Hecha[j] = true; if (todo) d.Decidir(ah); else d.Decidir(ah, j, Dueto.Limites[etapa[j]]); if (todo && d.Oidas - guardadas >= 8) Guardar(d); return;
        }
    }
    /// La huella de quien canta entre dos segundos de la cancion.
    float[] Oir(Cinta ci, double an, double de, double a, double mas)
    {
        if (a - de < 0.55) return null; de = Math.Max(de, a - mas); visto = Environment.TickCount64 / 1000.0; voz ??= new Voz(); long f = (long)(an + a * ci.Hz), i = Math.Max(0, Math.Min((long)(an + de * ci.Hz), f - (long)(mas * ci.Hz))); var x = ci.Leer(i, f); if (x == null) return null; return Quien(voz, Voz.Ritmo(x.Value.L, ci.Hz, 44100), Voz.Ritmo(x.Value.R, ci.Hz, 44100), Math.Max(0, (int)((an + de * ci.Hz - i) / ci.Hz * 44100)));
    }
    public static float[] Quien(Voz voz, float[] l, float[] r, int de) { var v = voz.Separar(l, r); float fu = Voz.Fuerza(v, de), to = Voz.Fuerza(l, de); if (to < 1e-6f || fu < 0.006f) return null; /* ahi no canta nadie */ var x = Voz.Ritmo(v[de..], 44100, 16000); return voz.Huella(x); }

    // ---- de quien es la cancion ----
    static string Fich(string clave) => Path.Combine(dir, "c_" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(clave)))[..16] + ".json"); sealed class Hoja_ { public int V { get; set; } /* desde la 2 se oye solo a la app y con el reloj fino */ public List<Cantante> Quien { get; set; } = new(); public List<string> H { get; set; } = new(); public Dictionary<int, int> Fijo { get; set; } = new(); public bool AMano { get; set; } public int[] Mano { get; set; } }
    async Task Cargar(Cancion c, Letra l)
    {
        try
        {
            Directory.CreateDirectory(dir); string f = Fich(c.Clave); Hoja_ h = null; if (File.Exists(f)) try { h = JsonSerializer.Deserialize<Hoja_>(await File.ReadAllTextAsync(f)); } catch (JsonException) { } bool vale = h != null; List<Cantante> q = h?.Quien; if (q == null) { q = await Quienes(c.Artista, c.Titulo, c.Duracion); if (q == null) { sinSuerte.Add(c.Clave); q = new(); } else if (q.Count < 2) await File.WriteAllTextAsync(f, JsonSerializer.Serialize(new Hoja_ { Quien = q })); }
            var d = new Dueto(c.Clave, q.ToArray(), l); if (vale && h.H.Count == d.H.Length) { for (int i = 0; i < d.H.Length; i++) if (h.H[i] is { Length: > 0 } s) { d.H[i] = Suelto(s); d.Hecha[i] = h.V >= 2; /* lo de antes vale de momento, y se vuelve a oir */ } } if (vale) foreach (var (i, a) in h.Fijo) if (i < d.Fijo.Length && a < q.Count) d.Fijo[i] = a; if (vale && h.Mano?.Length == d.De.Length && h.Mano.All(x => x >= 0 && x < q.Count)) { d.Mano = h.Mano; d.AMano = h.AMano; }
            if (q.Count > 1) { foreach (var x in q) { string a = Path.Combine(dir, $"a_{x.Id}.bin"), fo = Path.Combine(dir, $"f_{x.Id}.jpg"); if (File.Exists(a)) { var b = await File.ReadAllBytesAsync(a); var u = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, u, 0, b.Length); x.Huella = u; } if (File.Exists(fo)) x.Foto = fo; } } d.Decidir(-1); guardadas = d.Oidas; if (de != c.Clave) return; nueva = !vale || h.V >= 2; actual = d; if (q.Count < 2) return;
            foreach (var x in q.Where(x => x.Foto == "")) try { string u = J(await web.GetStringAsync($"https://api.deezer.com/artist/{x.Id}")).GetProperty("picture_big").GetString(); if (u.Contains("/artist//")) continue; /* no tiene */ string fo = Path.Combine(dir, $"f_{x.Id}.jpg"); await File.WriteAllBytesAsync(fo, await web.GetByteArrayAsync(u)); x.Foto = fo; } catch (Exception e) { Diario.Apuntar("foto de " + x.Nombre, e); }
            var falta = q.Where(x => x.Huella == null).ToList(); if (falta.Count > 0) { var av = new List<(Cantante C, List<string> U)>(); foreach (var x in falta) av.Add((x, await Avances(x.Id, x.Nombre))); var hi = new Thread(() => { try { Aprender(av, () => fin || de != c.Clave, () => { double a; lock (k) a = t; d.Decidir(a); }); } catch (Exception e) { Diario.Apuntar("aprender voces", e); } }) { IsBackground = true, Name = "aprender", Priority = ThreadPriority.BelowNormal }; hi.Start(); }
        }
        catch (Exception e) { Diario.Apuntar("quien canta", e); sinSuerte.Add(c.Clave); }
    }
    static JsonElement J(string s) => JsonDocument.Parse(s).RootElement; static string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; public static string Limpio(string t) { string b = Regex.Replace(t, @"\s*[\(\[][^)\]]*[\)\]]|\s+-\s.*$|\s+(feat|ft)\b.*$", "", RegexOptions.IgnoreCase).Trim(); return b == "" ? t : b; }
    public static string[] Nombres(string a) => Regex.Split(a, @"\s*(?:,|;|&|\+|/|\by\b|\band\b|\bx\b|\bwith\b|\bcon\b|\bfeat\b\.?|\bft\b\.?)\s*", RegexOptions.IgnoreCase).Select(x => x.Trim()).Where(x => x.Length > 1).ToArray();
    /// Los que cantan, en orden. Nulo si no se encontro la cancion.
    public static async Task<List<Cantante>> Quienes(string artista, string titulo, double dur)
    {
        string t = Limpio(titulo), lt = Clip.Llano(t), la = Clip.Llano(artista); JsonElement? me = null; double pu = -1; foreach (string q in new[] { $"artist:\"{Nombres(artista).FirstOrDefault() ?? artista}\" track:\"{t}\"", $"{artista} {t}" })
        {
            var r = J(await web.GetStringAsync("https://api.deezer.com/search/track?limit=15&q=" + Uri.EscapeDataString(q))); if (!r.TryGetProperty("data", out var da)) continue; foreach (var e in da.EnumerateArray()) { string et = S(e, "title"), ea = Clip.Llano(S(e.GetProperty("artist"), "name")); if (Clip.Llano(Limpio(et)) != lt || ea == "" || !la.Contains(ea) && !ea.Contains(la)) continue; double du = Math.Abs(e.GetProperty("duration").GetDouble() - dur), p = 3 - (dur > 0 ? Math.Min(2.5, du / 4) : 0) - (Regex.IsMatch(et, "remix|live|vivo|karaoke", RegexOptions.IgnoreCase) && !Regex.IsMatch(titulo, "remix|live|vivo", RegexOptions.IgnoreCase) ? 1.5 : 0); if (p > pu) { pu = p; me = e; } } if (pu > 1.4) break;
        }
        var l = new List<Cantante>(); if (me is { } m) { var tr = J(await web.GetStringAsync("https://api.deezer.com/track/" + m.GetProperty("id").GetInt64())); if (tr.TryGetProperty("contributors", out var co)) foreach (var x in co.EnumerateArray()) if (l.All(y => y.Id != x.GetProperty("id").GetInt64())) l.Add(new Cantante { Id = x.GetProperty("id").GetInt64(), Nombre = S(x, "name") }); }
        // Lo que dice el reproductor manda si nombra a alguien que el catalogo no trae.
        if (l.Count < 2) { var fe = Regex.Match(titulo, @"[\(\[](?:feat\.?|ft\.?|with|con|junto a)\s+([^)\]]+)[\)\]]", RegexOptions.IgnoreCase); var no = Nombres(artista); if (l.Any(x => Clip.Llano(x.Nombre) == la)) no = Array.Empty<string>(); /* «Earth, Wind & Fire» es uno */ if (fe.Success) no = (no.Length > 0 ? no : new[] { artista }).Concat(Nombres(fe.Groups[1].Value)).ToArray(); if (no.Length > 1) foreach (string n in no.Take(4)) { if (l.Any(x => Clip.Llano(x.Nombre) == Clip.Llano(n))) continue; var r = J(await web.GetStringAsync("https://api.deezer.com/search/artist?limit=5&q=" + Uri.EscapeDataString(n))).GetProperty("data").EnumerateArray().FirstOrDefault(x => Clip.Llano(S(x, "name")) == Clip.Llano(n)); if (r.ValueKind == JsonValueKind.Object) l.Add(new Cantante { Id = r.GetProperty("id").GetInt64(), Nombre = S(r, "name") }); } }
        if (l.Count == 0 && me == null) return null; l = l.OrderBy(x => { int i = la.IndexOf(Clip.Llano(x.Nombre), StringComparison.Ordinal); return i < 0 ? 999 : i; }).Take(4).ToList(); return l;
    }

    // ---- como suena cada uno ----
    static readonly Regex mal = new(@"remix|live|vivo|ac[uú]sti|acoustic|karaoke|instrumental|interlud|intro\b|sped|slowed|mixed|skit", RegexOptions.IgnoreCase);
    /// Direcciones de avances de 30 s de canciones que canta el solo.
    public static async Task<List<string>> Avances(long id, string nombre)
    {
        var u = new List<string>(); try { var al = new Dictionary<long, int>(); var ti = new HashSet<string>(); foreach (var e in J(await web.GetStringAsync($"https://api.deezer.com/artist/{id}/top?limit=80")).GetProperty("data").EnumerateArray()) { string p = S(e, "preview"); if (p == "" || mal.IsMatch(S(e, "title")) || !e.TryGetProperty("contributors", out var c) || c.GetArrayLength() != 1 || !ti.Add(Clip.Llano(Limpio(S(e, "title"))))) continue; long a = e.GetProperty("album").GetProperty("id").GetInt64(); al.TryGetValue(a, out int n); if (n >= 2) continue; al[a] = n + 1; u.Add(p); if (u.Count == 5) break; } } catch (Exception e) { Diario.Apuntar("avances de " + nombre, e); }
        if (u.Count < 3) try { string ln = Clip.Llano(nombre); var ti = new HashSet<string>(); foreach (var e in J(await web.GetStringAsync("https://itunes.apple.com/search?entity=song&attribute=artistTerm&limit=60&term=" + Uri.EscapeDataString(nombre))).GetProperty("results").EnumerateArray()) { string p = S(e, "previewUrl"), tn = S(e, "trackName"); if (p == "" || Clip.Llano(S(e, "artistName")) != ln || mal.IsMatch(tn) || Regex.IsMatch(tn, @"feat|with |ft\.", RegexOptions.IgnoreCase) || !ti.Add(Clip.Llano(Limpio(tn)))) continue; u.Add(p); if (u.Count == 5) break; } } catch (Exception e) { Diario.Apuntar("avances de " + nombre, e); }
        return u;
    }
    /// Por turnos, para que los dos tengan algo cuanto antes. Cada avance que entra mejora la huella.
    public static void Aprender(List<(Cantante C, List<string> U)> av, Func<bool> basta, Action hecho)
    {
        var v = new Voz(); var su = av.ToDictionary(x => x.C, _ => new float[192]); string tmp = Path.Combine(dir, "tmp"); Directory.CreateDirectory(tmp);
        for (int n = 0; n < 5; n++) foreach (var (c, u) in av)
        {
            if (n >= u.Count || basta()) continue; string f = Path.Combine(tmp, $"{c.Id}_{n}" + (u[n].Contains(".m4a") ? ".m4a" : ".mp3")); try { File.WriteAllBytes(f, web.GetByteArrayAsync(u[n]).GetAwaiter().GetResult()); var (l, r) = Abrir(f); var s = v.Separar(l, r); var x = Voz.Ritmo(s, 44100, 16000); float to = Voz.Fuerza(x); const int W = 48000; int q = 0; for (int i = 0; i + W <= x.Length && !basta(); i += 40000) { if (Voz.Fuerza(x, i, i + W) < Math.Max(0.01f, 0.6f * to)) continue; var h = v.Huella(x[i..(i + W)]); if (h == null) continue; for (int j = 0; j < 192; j++) su[c][j] += h[j]; q++; } if (q > 0) { c.Huella = Voz.Norma((float[])su[c].Clone()); hecho(); } } catch (Exception e) { Diario.Apuntar("avance de " + c.Nombre, e); } finally { try { File.Delete(f); } catch (IOException) { } GC.Collect(2, GCCollectionMode.Forced, false); } // sin parar a los demas
        }
        foreach (var (c, u) in av) if (c.Huella != null && !basta()) { var b = new byte[192 * 4]; Buffer.BlockCopy(c.Huella, 0, b, 0, b.Length); File.WriteAllBytes(Path.Combine(dir, $"a_{c.Id}.bin"), b); }
        v.Dispose(); GC.Collect(2, GCCollectionMode.Aggressive, true, true); // fue mucha memoria de golpe: se devuelve
    }
    /// Un archivo de sonido entero, en dos canales a 44100.
    public static (float[] L, float[] R) Abrir(string f)
    {
        using var m = new MediaFoundationReader(f, new MediaFoundationReader.MediaFoundationReaderSettings { RequestFloatOutput = true }); var s = m.ToSampleProvider(); int ca = s.WaveFormat.Channels; var todo = new List<float>((int)Math.Min(20_000_000, (m.TotalTime.TotalSeconds + 1) * s.WaveFormat.SampleRate * ca)); var b = new float[65536 / ca * ca]; int k; while ((k = s.Read(b, 0, b.Length)) > 0) todo.AddRange(b.AsSpan(0, k)); int n = todo.Count / ca; var l = new float[n]; var r = new float[n]; for (int i = 0; i < n; i++) { l[i] = todo[i * ca]; r[i] = ca > 1 ? todo[i * ca + 1] : l[i]; } return (Voz.Ritmo(l, s.WaveFormat.SampleRate, 44100), Voz.Ritmo(r, s.WaveFormat.SampleRate, 44100));
    }

    // ---- lo aprendido ----
    static string Junto(float[] h) { var b = new byte[h.Length]; for (int i = 0; i < b.Length; i++) b[i] = (byte)(sbyte)Math.Clamp(MathF.Round(h[i] * 300), -127, 127); return Convert.ToBase64String(b); } public static float[] Suelto(string s) => Voz.Norma(Convert.FromBase64String(s).Select(x => (sbyte)x / 300f).ToArray());
    void Guardar(Dueto d) { if (d == null || d.Quien.Length < 2 || d.Oidas == guardadas && d.Mano == null && d.Fijo.All(x => x < 0)) return; try { guardadas = d.Oidas; File.WriteAllText(Fich(d.Clave), JsonSerializer.Serialize(new Hoja_ { V = d.Hecha.All(x => x) || nueva ? 2 : 0, Quien = d.Quien.ToList(), H = d.H.Select((h, i) => h != null && (d.Hecha[i] || !nueva) ? Junto(h) : "").ToList(), Fijo = d.Fijo.Select((a, i) => (a, i)).Where(x => x.a >= 0).ToDictionary(x => x.i, x => x.a), AMano = d.AMano, Mano = d.Mano })); } catch (IOException e) { Diario.Apuntar("guardar voces", e); } }
    public void Corregir(int i, int a) { var d = actual; if (d == null || i < 0 || i >= d.Fijo.Length) return; d.Marcar(i, a); double x; lock (k) x = t; d.Decidir(x); Guardar(d); } public void AMano(bool si) { var d = actual; if (d == null) return; d.PonerAMano(si); double x; lock (k) x = t; d.Decidir(x); Guardar(d); }
    public void Olvidar() { var d = actual; if (d == null) return; try { File.Delete(Fich(d.Clave)); } catch (IOException) { } actual = null; de = ""; sinSuerte.Remove(d.Clave); guardadas = 0; }
    public void Dispose() { fin = true; if (actual is { } d) Guardar(d); }
}
