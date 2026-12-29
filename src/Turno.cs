using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

/// Spotify con la cuenta de cada quien, manejado desde Aureola: buscar, poner una cancion, abrir una lista y leerla entera.
/// Todo pasa por su propia pagina, que sigue escondida: se le pide con pide_spotify.js y contesta por el mismo camino.
public sealed class SpotifyWeb : IServicio
{
    readonly Web web; int n; readonly SemaphoreSlim una = new(1, 1); readonly ConcurrentDictionary<int, (TaskCompletionSource<JsonElement> Fin, Action<JsonElement> Parte)> pend = new(); volatile bool lista; volatile int esperando, ultima; bool? cuenta; public Action Suelta; /* al poner algo suelto, la lista que iba cancion a cancion se deja */
    public SpotifyWeb(Web web) { this.web = web; web.Pide += Llega; web.Cambio += () => { if (!Puesta) { lista = false; Listas = new(); Casa = new(); casaEn = default; SuenaLista = ""; Tirar(); } }; }
    public bool Puesta => web.Puesto?.Id == "spotify";
    public string Nombre => "Spotify"; public string Prefijo => "sp:"; public bool Conectada => Puesta && lista; public bool Leyendo { get; private set; } public bool Sonando => web.Ahora?.Toca == true; public bool Anuncio => web.Ahora?.Anuncio == true; public bool Falta => false; public bool? Sesion => cuenta; public string SuenaV => web.Cola?.Ahora.Id is { Length: > 3 } i ? i[3..] : ""; public string SuenaLista { get; private set; } = ""; string aviso = ""; DateTime avisoEn; public string Aviso { get => (DateTime.UtcNow - avisoEn).TotalSeconds < 12 ? aviso : ""; private set { aviso = value; avisoEn = DateTime.UtcNow; } } public string ColaTitulo => ""; public List<ListaYt> Listas { get; private set; } = new(); public Puente.Cinta Viva => null;

    void Tirar() { foreach (var (k, p) in pend.ToArray()) if (pend.TryRemove(k, out _)) p.Fin.TrySetResult(Mal("recarga")); }
    static JsonElement Mal(string por) => JsonDocument.Parse(JsonSerializer.Serialize(new { ok = false, por })).RootElement;
    void Llega(JsonElement j)
    {
        if (j.TryGetProperty("nace", out _)) { lista = false; Tirar(); return; }
        if (j.TryGetProperty("listo", out var l)) { lista = l.ValueKind == JsonValueKind.True; string c = S(j, "cuenta"); bool? era = cuenta; cuenta = c == "si" ? true : c == "no" ? false : null; if (lista && cuenta == true && (era != true || Listas.Count == 0) && !Leyendo) _ = Tras(2500); if (cuenta == false) Listas = new(); if (era != null && cuenta != null && era != cuenta) { Casa = new(); casaEn = default; } return; async Task Tras(int ms) { await Task.Delay(ms); if (Conectada && Listas.Count == 0) await Actualizar(); } }
        if (!j.TryGetProperty("n", out var q) || !q.TryGetInt32(out int k) || !pend.TryGetValue(k, out var p)) return; if (j.TryGetProperty("fin", out _)) { if (pend.TryRemove(k, out _)) p.Fin.TrySetResult(j.Clone()); } else p.Parte?.Invoke(j);
    }
    public static bool Ok(JsonElement j) => j.TryGetProperty("ok", out var v) && v.ValueKind == JsonValueKind.True; public static string S(JsonElement j, string k) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

    /// Pide algo a la pagina y espera la respuesta. De una en una: lo que pone musica pasa por delante de lo que solo lee.
    public async Task<JsonElement> Pedir(Dictionary<string, object> x, double tope, Action<JsonElement> parte = null)
    {
        string que = (string)x["que"]; bool toca = que is "toca" or "lista", espera = x.ContainsKey("espera"); for (int i = 0; !Conectada && i < 150; i++) { if (!Puesta) return Mal("no esta puesta"); await Task.Delay(200); } if (!Conectada) return Mal("sin respuesta");
        int mia = toca && !espera ? Interlocked.Increment(ref ultima) : ultima; bool Vieja() => toca && mia != ultima; double Resta() => web.Ahora is { Toca: true, Dur: > 0 } a ? a.Dur - a.Pos - (DateTime.UtcNow - a.En).TotalSeconds : 99; while (!toca && esperando != 0 && Resta() < 5) await Task.Delay(200); /* a punto de cambiar de cancion no se estorba */
        if (toca && !espera || esperando != 0) web.Mandar("pide", new { n = Interlocked.Increment(ref n), que = "nada" }); // deja lo que estuviera haciendo; si era leer, ya lo volvera a pedir
        await una.WaitAsync(); int yo = 0; try
        {
            if (Vieja()) return Mal("otro"); // ya se pidio otra cosa despues
            yo = Interlocked.Increment(ref n); x["n"] = yo; var f = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously); pend[yo] = (f, parte); if (espera) esperando = yo; web.Mandar("pide", x);
            if (await Task.WhenAny(f.Task, Task.Delay(TimeSpan.FromSeconds(tope))) != f.Task) { bool pausada = espera && web.Ahora?.Toca != true; if (!pausada) { Diario.Apuntar("Spotify no contesto a «" + que + "»" + (toca && !espera ? ": se abre su pagina otra vez" : "")); if (toca && !espera) { lista = false; web.Recargar(); } } return Mal("sin respuesta"); } var r = await f.Task; if (!Ok(r) && S(r, "por") is not ("otro" or "cambio")) Diario.Apuntar($"Spotify, {que}: {S(r, "por")}"); return r;
        }
        finally { pend.TryRemove(yo, out _); if (esperando == yo) esperando = 0; una.Release(); }
    }

    static Pista P(JsonElement x)
    {
        string u = S(x, "uri"); bool vale = x.TryGetProperty("vale", out var v) && v.ValueKind == JsonValueKind.True; double d = x.TryGetProperty("dur", out var du) && du.TryGetDouble(out double q) ? q : 0; return new Pista { Id = (vale ? "sp:" : "falta:") + (vale ? u.Split(':')[^1] : u), Titulo = S(x, "titulo") is { Length: > 0 } t ? t : Di("Ya no está en Spotify"), Artista = S(x, "artista"), Album = S(x, "album"), Foto = Web.Foto(S(x, "foto")), Dur = d, App = "Spotify", Cuando = DateTime.Now };
    }
    static IEnumerable<Pista> Canciones(JsonElement j) => j.TryGetProperty("canciones", out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().Select(P) : Array.Empty<Pista>();
    public static string Porque(string por) => por switch { "cuenta" => Di("Entra con tu cuenta en la ventana de Spotify y vuelve a intentarlo."), "no existe" => Di("Esa lista no existe o es privada de otra persona."), "a medias" => Di("Spotify no terminó de dar la lista. Prueba otra vez."), "no suena" => Di("Spotify no quiso poner esa canción."), _ => Di("Spotify no contestó. Prueba otra vez.") };

    public async Task Actualizar()
    {
        if (Leyendo) return; Leyendo = true; try { JsonElement r = default; for (int vez = 0; vez < 5; vez++) { r = await Pedir(new() { ["que"] = "mias" }, 40); if (S(r, "por") is not ("otro" or "recarga")) break; await Task.Delay(3000); } if (Ok(r)) { Listas = r.GetProperty("listas").EnumerateArray().Select(x => new ListaYt { Id = S(x, "id"), Titulo = S(x, "titulo"), Sub = S(x, "sub"), Foto = Web.Foto(S(x, "foto")) }).ToList(); Aviso = ""; Diario.Apuntar($"listas de Spotify: {Listas.Count}"); } else Aviso = Porque(S(r, "por")); } finally { Leyendo = false; }
    }
    public sealed record Grupo(string Titulo, List<Pista> Canciones, List<ListaYt> Listas); public volatile List<Grupo> Casa = new(); public volatile bool LeyendoCasa; public volatile string MalCasa = ""; DateTime casaEn;
    /// Lo que se prepara para cada quien (mezclas, En repeticion, Descubrimiento semanal, novedades) va primero; se reconoce por como empieza su identificador, no por el idioma ni el pais.
    static bool Suya(ListaYt l) => l.Id.StartsWith("playlist/37i9dQZEVX") || l.Id.StartsWith("playlist/37i9dQZF1E3") || l.Id.StartsWith("playlist/37i9dQZF1EP") || l.Id.StartsWith("playlist/37i9dQZF1Ep") || l.Id.StartsWith("playlist/37i9dQZF1EQ");
    /// Mira el inicio de Spotify si hace falta. Se puede llamar en cada cuadro.
    public void PedirCasa()
    {
        if (LeyendoCasa || !Conectada || (DateTime.UtcNow - casaEn).TotalMinutes < (Casa.Count > 0 ? 30 : 0.3)) return; LeyendoCasa = true; Task.Run(async () =>
        {
            try { var r = await Pedir(new() { ["que"] = "casa" }, 24); if (Ok(r)) { Casa = r.GetProperty("grupos").EnumerateArray().Select(g => new Grupo(S(g, "titulo") is { Length: > 0 } t ? t : Di("Para empezar"), Canciones(g).ToList(), g.GetProperty("listas").EnumerateArray().Select(x => new ListaYt { Id = S(x, "id"), Titulo = S(x, "titulo"), Sub = S(x, "sub"), Foto = Web.Foto(S(x, "foto")) }).ToList())).GroupBy(g => g.Titulo).Select(g => g.First()).OrderBy(g => g.Listas.Count(Suya) * 2 > g.Listas.Count ? 0 : g.Canciones.Count > 0 ? 1 : 2).ToList(); MalCasa = ""; Diario.Apuntar($"inicio de Spotify ({S(r, "via")}): {Casa.Count} grupos, {Casa.Sum(g => g.Canciones.Count)} canciones, {Casa.Sum(g => g.Listas.Count)} listas"); } else if (S(r, "por") != "otro") MalCasa = Porque(S(r, "por")); casaEn = S(r, "por") == "otro" ? default : DateTime.UtcNow; } catch (Exception e) { Diario.Apuntar("inicio de Spotify", e); casaEn = DateTime.UtcNow; } finally { LeyendoCasa = false; }
        });
    }
    /// Lee una lista en trozos, en su orden. Verdadero si vino entera.
    public async Task<bool> Abrir(string id, Action<List<Pista>> parte) => (await Leer(id, parte)).Entera;
    public static bool PorFilas; /* pruebas */ public sealed record Leida(string Nombre, string Foto, string De, int Total, bool Entera, List<Pista> P);
    public async Task<Leida> Leer(string id, Action<List<Pista>> parte = null, Action<string> va = null)
    {
        string no = "", fo = "", de = ""; int tot = 0; var todo = new List<Pista>(); for (int vez = 0; ; vez++)
        {
            int saltar = todo.Count, van = 0; var pe = new Dictionary<string, object> { ["que"] = "copia", ["id"] = id }; if (PorFilas) pe["filas"] = true; var r = await Pedir(pe, 240, j =>
            {
                if (S(j, "nombre") != "") { no = S(j, "nombre"); fo = Web.Foto(S(j, "foto")); de = S(j, "de"); } if (j.TryGetProperty("total", out var t) && t.TryGetInt32(out int q)) tot = q; var l = Canciones(j).ToList(); if (l.Count == 0) return; int sobra = Math.Clamp(saltar - van, 0, l.Count); van += l.Count; if (sobra > 0) l = l.Skip(sobra).ToList(); /* si se corto a medias, lo ya leido no se repite */ if (l.Count == 0) return; todo.AddRange(l); parte?.Invoke(l); va?.Invoke(Dif($"{todo.Count} de {tot}"));
            });
            if (Ok(r)) { if (S(r, "via") != "") Diario.Apuntar($"lista leida por filas: {todo.Count} de {tot}, {id.Split('/')[0]}"); return new(no, fo, de, tot, true, todo); } string por = S(r, "por"); if (por != "otro") Diario.Apuntar($"no se pudo leer {id}: {por}, {todo.Count} de {tot}"); if (por is "otro" or "recarga" && vez < 6) { await Task.Delay(1200); continue; } if (todo.Count == 0) throw new Exception(Porque(por)); return new(no, fo, de, tot, false, todo);
        }
    }
    public async Task<List<Pista>> Buscar(string t) { for (int vez = 0; ; vez++) { var r = await Pedir(new() { ["que"] = "busca", ["texto"] = t }, 16); if (Ok(r)) return Canciones(r).ToList(); if (S(r, "por") != "otro" || vez > 3) return new(); await Task.Delay(500); } }
    public void Tocar(string v, string l = null, bool azar = false) { Suelta?.Invoke(); if (l == null) _ = Poner(v); else _ = PonerLista(l, v, 0, azar); }
    async Task<bool> Poner(string id) { SuenaLista = ""; var r = await Pedir(new() { ["que"] = "toca", ["id"] = id, ["misma"] = true }, 34); Aviso = Ok(r) || S(r, "por") == "otro" ? "" : Porque(S(r, "por")); return Ok(r); }
    /// Pone una lista de Spotify tal cual, desde una cancion o desde el principio. A partir de ahi la lleva Spotify.
    public async Task<bool?> PonerLista(string id, string pista, int indice, bool azar) { SuenaLista = id; var r = await Pedir(new() { ["que"] = "lista", ["id"] = id, ["pista"] = pista ?? "", ["indice"] = indice, ["azar"] = azar }, 45); bool otro = S(r, "por") == "otro"; if (!Ok(r) && !otro) SuenaLista = ""; Aviso = Ok(r) || otro ? "" : Porque(S(r, "por")); return otro ? null : Ok(r); }
    public void Pausar() => web.Mandar("parar"); public Task AbrirPestana() => Task.CompletedTask; public void DejarLista() => SuenaLista = "";

    /// Un enlace de Spotify pegado, en la forma en que aqui se nombran: playlist/ID, album/ID, track/ID. null si no lo es.
    public static string Enlace(string s) { var m = Regex.Match(s ?? "", @"(?:open\.spotify\.com/(?:intl-[\w-]+/)?(?:embed/)?|spotify:)(playlist|album|track)[/:]([0-9A-Za-z]{22})", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.ToLowerInvariant() + "/" + m.Groups[2].Value : Regex.IsMatch(s ?? "", @"open\.spotify\.com/(?:intl-[\w-]+/)?collection/tracks") ? "collection/tracks" : null; }

    static readonly string[] Raras = { "live", "en vivo", "envivo", "karaoke", "remix", "instrumental", "cover", "tribute", "tributo", "acustic", "acoustic", "sped up", "slowed", "nightcore", "8d", "version", "edit" };
    /// De lo que encontro, la que de verdad es: mismo titulo, mismo artista, duracion parecida y nada de versiones que no se pidieron.
    public static Pista Elegir(Pista p, List<Pista> l)
    {
        string T(string s) => Clip.Llano(Voces.Limpio(Musica.Limpiar(s, "x").Item1)); string t = T(p.Titulo), a = Clip.Llano(p.Artista); var suyos = Voces.Nombres(p.Artista).Append(p.Artista).Select(Clip.Llano).Where(x => x.Length > 1).ToHashSet(); string crudo = p.Titulo.ToLowerInvariant(); Pista mejor = null; double max = 3.4;
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; string qt = T(q.Titulo), qa = Clip.Llano(q.Artista); double v = -i * 0.03; if (qt == t && t != "") v += 3; else if (t == "" && p.Titulo.Trim() == q.Titulo.Trim()) v += 3; else if (qt.Length > 3 && t.Length > 3 && (qt.StartsWith(t) || t.StartsWith(qt))) v += 2; else if (qt.Length > 5 && (qt.Contains(t) || t.Contains(qt))) v += 1; else continue;
            if (a == "") v += 1.2; else if (qa == a || suyos.Any(x => qa.Contains(x)) || Voces.Nombres(q.Artista).Select(Clip.Llano).Any(x => x.Length > 1 && a.Contains(x))) v += 2; if (p.Dur > 45 && q.Dur > 0) { double d = Math.Abs(p.Dur - q.Dur); v += d < 2.5 ? 1.2 : d < 8 ? 0.5 : d > 40 ? -1 : 0; } string qc = q.Titulo.ToLowerInvariant(); foreach (var r in Raras) if (qc.Contains(r) != crudo.Contains(r)) { v -= 1.3; break; } if (v > max) { max = v; mejor = q; }
        }
        return mejor;
    }
}

/// Una lista tuya puesta en Spotify cancion a cancion: Aureola lleva el orden y le pide a Spotify cada una justo cuando acaba la anterior.
public sealed class Turno : IDisposable
{
    readonly SpotifyWeb sp; readonly Web web; readonly Biblioteca bib; readonly Timer reloj; readonly object k = new(); List<Pista> cola = new(); int va = -1, gen, fallos, dentro; bool viva, pedida, vista, preparando; string sueTit = "", sueArt = "", pagina = ""; /* pagina: el titulo exacto que le da Spotify a la que se pidio */ double resta = 99; DateTime puesta, fin;
    public string Nombre { get; private set; } = ""; string aviso = ""; DateTime avisoEn; public string Aviso { get => (DateTime.UtcNow - avisoEn).TotalSeconds < 12 ? aviso : ""; private set { aviso = value; avisoEn = DateTime.UtcNow; } } public event Action Cambio;
    public Turno(SpotifyWeb sp, Web web, Biblioteca bib) { this.sp = sp; this.web = web; this.bib = bib; sp.Suelta = () => Soltar(); web.Toma = Toma; reloj = new Timer(_ => { if (Interlocked.Exchange(ref dentro, 1) == 1) return; try { Mirar(); } catch (Exception e) { Diario.Apuntar("lista en Spotify", e); } finally { dentro = 0; } }, null, 300, 300); }
    public bool Viva => viva; public Pista Ahora { get { lock (k) return viva && va >= 0 && va < cola.Count ? cola[va] : null; } } public int Van => va; public int Cuantas => cola.Count;

    /// Empieza por una cancion y sigue con las demas en su orden, o al azar.
    public void Poner(IEnumerable<Pista> l, Pista p, string nombre, bool azar = false)
    {
        var c = l.Where(x => !x.Id.StartsWith("falta:")).ToList(); if (c.Count == 0) return; if (azar) { p = p != null && c.Contains(p) ? p : c[Random.Shared.Next(c.Count)]; c.Remove(p); for (int i = c.Count - 1; i > 0; i--) { int j = Random.Shared.Next(i + 1); (c[i], c[j]) = (c[j], c[i]); } c.Insert(0, p); }
        lock (k) { cola = c; viva = true; fallos = 0; Nombre = nombre; } Ir(Math.Max(0, p == null ? 0 : c.IndexOf(p)));
    }
    /// Salta a una de esta misma lista.
    public bool Saltar(Pista p) { int i; lock (k) { if (!viva) return false; i = cola.IndexOf(p); } if (i < 0) return false; Ir(i); return true; }
    /// Se oye despues de la que suena.
    public bool Luego(Pista p) { lock (k) { if (!viva) return false; cola.Insert(Math.Clamp(va + 1, 0, cola.Count), p); if (preparando) { gen++; preparando = false; } } Cambio?.Invoke(); return true; }
    public List<Pista> Siguientes() { lock (k) return viva && va >= 0 ? cola.Skip(va + 1).ToList() : new(); }
    /// Lo que viene, en otro orden, o con menos canciones.
    public void PonerSiguientes(List<Pista> l) { lock (k) { if (!viva || va < 0) return; var era = va + 1 < cola.Count ? cola[va + 1] : null; cola = cola.Take(va + 1).Concat(l).ToList(); if (preparando && era != l.FirstOrDefault()) { gen++; preparando = false; } } Cambio?.Invoke(); }
    /// Toma el mando de lo que ya esta sonando en Spotify, sin cortarlo: a partir de aqui el orden es este.
    public void Adoptar(Pista ahora, List<Pista> l, string nombre) { lock (k) { cola = new List<Pista> { ahora }.Concat(l).ToList(); va = 0; viva = true; fallos = 0; Nombre = nombre; gen++; pedida = preparando = false; vista = true; resta = 99; fin = default; puesta = DateTime.UtcNow; pagina = web.Ahora?.Titulo ?? ""; sueTit = sueArt = ""; } sp.DejarLista(); Diario.Apuntar($"lista en Spotify: orden propio, {l.Count} canciones"); Cambio?.Invoke(); }
    public void Soltar(string porque = "") { lock (k) { if (!viva) return; viva = false; gen++; pedida = preparando = false; Aviso = porque; } if (porque != "") Diario.Apuntar("lista en Spotify: " + porque); Cambio?.Invoke(); }

    /// Los botones de anterior y siguiente, vengan de donde vengan. Falso: que los atienda Spotify.
    bool Toma(string que)
    {
        int d; lock (k) { if (!viva) return false; d = que == "sig" ? 1 : -1; if (que == "ant" && web.Ahora is { } a && Pos(a) > 4 && vista || va + d < 0) { d = 0; } else if (va + d >= cola.Count) { viva = false; gen++; } } if (!viva) { Cambio?.Invoke(); return false; } if (d == 0) web.Mandar("ir", 0.0); else Ir(va + d); return true;
    }
    static double Pos(Web.Dato a) => a.Pos + (a.Toca ? (DateTime.UtcNow - a.En).TotalSeconds : 0);
    void Ir(int i) { int yo; lock (k) { va = i; yo = ++gen; pedida = true; vista = preparando = false; resta = 99; fin = default; } Cambio?.Invoke(); _ = Task.Run(() => Dar(i, yo)); }

    async Task Dar(int i, int yo)
    {
        try
        {
            Pista p; lock (k) { if (yo != gen || i >= cola.Count) return; p = cola[i]; } if (Codigo(p) == null) Aviso = Dif($"Buscando «{p.Titulo}» en Spotify…"); string id = await Resolver(p); if (yo != gen) return; JsonElement r = default; string por = "no esta";
            if (id != null) for (int vez = 0; vez < 2; vez++) { Aviso = ""; bool misma = web.Ahora is { Toca: true } wa && Vecinas.Misma(p, new Cancion { Titulo = wa.Titulo, Artista = wa.Artista }); r = await sp.Pedir(new() { ["que"] = "toca", ["id"] = id, ["misma"] = misma }, 34); if (yo != gen) return; if (SpotifyWeb.Ok(r)) { Confirmar(r); Diario.Apuntar($"lista en Spotify: {i + 1} de {cola.Count} suena"); return; } por = SpotifyWeb.S(r, "por"); if (por == "cuenta") { Soltar(SpotifyWeb.Porque(por)); return; } if (por is not ("otro" or "recarga" or "no abre" or "sin respuesta")) break; await Task.Delay(700); if (yo != gen) return; }
            Aviso = id == null ? Dif($"«{p.Titulo}» no está en Spotify.") : Dif($"Spotify no pudo poner «{p.Titulo}»."); Diario.Apuntar("lista en Spotify: " + Aviso + " " + por); if (++fallos >= 4 || i + 1 >= cola.Count) { Soltar(fallos >= 4 ? Di("Varias canciones seguidas no se pudieron poner en Spotify.") : Aviso); return; } await Task.Delay(900); if (yo == gen) Ir(i + 1);
        }
        catch (Exception e) { Diario.Apuntar("lista en Spotify", e); if (yo == gen) Soltar(Di("No se pudo poner la lista.")); }
    }
    void Confirmar(JsonElement r) { lock (k) { pedida = false; vista = false; fallos = 0; puesta = DateTime.UtcNow; pagina = SpotifyWeb.S(r, "pagina"); sueTit = sueArt = ""; } /* lo primero que suene puede ser un anuncio: por eso no se da por bueno el titulo de ahora */ Aviso = ""; Cambio?.Invoke(); }

    static string Codigo(Pista p) => p.Sp != "" ? p.Sp : p.Id.StartsWith("sp:") ? p.Id[3..] : null;
    /// El identificador de Spotify de una cancion que quiza solo se conoce por su nombre. Se busca una vez y queda guardado.
    async Task<string> Resolver(Pista p)
    {
        if (Codigo(p) is { } ya) return ya; string t = Voces.Limpio(Musica.Limpiar(p.Titulo, "x").Item1), a = Voces.Nombres(p.Artista).FirstOrDefault() ?? p.Artista; var q = SpotifyWeb.Elegir(p, await sp.Buscar((a + " " + t).Trim())); if (q == null && t != "") q = SpotifyWeb.Elegir(p, await sp.Buscar(t)); if (q == null) return null; p.Sp = q.Id[3..]; if (!p.Foto.StartsWith("http") && q.Foto != "") p.Foto = q.Foto; bib.Cambio(); return p.Sp;
    }

    bool EsElla(Web.Dato a, Pista p) { if (a.Titulo == "") return false; if (pagina != "" && a.Titulo == pagina) return true; if (sueTit != "" && a.Titulo == sueTit && a.Artista == sueArt) return true; return Vecinas.Misma(p, new Cancion { Titulo = a.Titulo, Artista = a.Artista }); }
    /// Tres veces por segundo: por donde va, y si toca preparar o poner la siguiente.
    void Mirar()
    {
        Pista p, sig; int yo; lock (k) { if (!viva || pedida || va < 0 || va >= cola.Count) return; p = cola[va]; sig = va + 1 < cola.Count ? cola[va + 1] : null; yo = gen; } if (!sp.Puesta) { Soltar(); return; } var a = web.Ahora; var ya = DateTime.UtcNow; if (a == null) { if (!vista && (ya - puesta).TotalSeconds > 25) Soltar(Di("Spotify dejó de sonar.")); return; } if (a.Anuncio) { puesta = ya; return; } // los anuncios de la cuenta gratis suenan enteros
        if (EsElla(a, p))
        {
            vista = true; double du = a.Dur, q = resta = du > 0 ? du - Pos(a) : 99; if (sig == null) { if (du > 0 && q < 1.5) Soltar(); return; }
            if (a.Toca) { fin = default; if (Codigo(sig) == null && (ya - puesta).TotalSeconds > 4 && q > 40 && !preparando) { preparando = true; _ = Task.Run(async () => { try { await Resolver(sig); } catch (Exception e) { Diario.Apuntar("lista en Spotify", e); } finally { lock (k) if (yo == gen) preparando = false; } }); } else if (!preparando && q is < 22 and > 2.2) { preparando = true; _ = Task.Run(() => Preparar(sig, yo)); } } else if (du > 0 && q < 0.8) { if (fin == default) fin = ya; else if ((ya - fin).TotalSeconds > 1.3) Seguir(yo); } return;
        }
        if (!vista) { double t = (ya - puesta).TotalSeconds; if (t > 12 && a.Dur > 60 || t > 100) { sueTit = a.Titulo; sueArt = a.Artista; } return; } // Spotify la llama de otra manera
        if (preparando) { if (fin == default) fin = ya; if ((ya - fin).TotalSeconds < 20) return; } if (resta < 4) Seguir(yo); else Soltar(Di("Elegiste otra canción en Spotify.")); // acabo y Spotify siguio por su cuenta, o cambiaste tu
    }
    void Seguir(int yo) { lock (k) if (yo != gen) return; if (va + 1 < cola.Count) Ir(va + 1); else Soltar(); }
    /// Con la que suena a punto de acabar: deja la siguiente abierta, y la pagina pulsa en el momento justo.
    async Task Preparar(Pista sig, int yo)
    {
        try
        {
            string id = await Resolver(sig); if (yo != gen) return; if (id == null) { Diario.Apuntar($"lista en Spotify: «{sig.Titulo}» no está"); lock (k) { if (yo != gen) return; cola.Remove(sig); preparando = false; } Cambio?.Invoke(); return; }
            var r = await sp.Pedir(new() { ["que"] = "toca", ["id"] = id, ["espera"] = true }, 60); lock (k) { if (yo != gen) return; preparando = false; if (!SpotifyWeb.Ok(r)) return; va++; gen++; } Confirmar(r); Diario.Apuntar($"lista en Spotify: {va + 1} de {cola.Count} entra a tiempo");
        }
        catch (Exception e) { Diario.Apuntar("lista en Spotify", e); lock (k) if (yo == gen) preparando = false; }
    }

    /// La de antes y las que siguen, para las fichas del reproductor.
    public (Pista Antes, List<Pista> Luego)? Vecinas_(Cancion c) { lock (k) { if (!viva || va < 0 || va >= cola.Count || c.Proceso != "web" || !Vecinas.Misma(cola[va], c) && !(sueTit != "" && c.Titulo == Musica.Limpiar(sueTit, "x").Item1) && !(pagina != "" && c.Titulo == Musica.Limpiar(pagina, "x").Item1)) return null; return (va > 0 ? cola[va - 1] : null, cola.Skip(va + 1).Take(6).ToList()); } }
    public void Dispose() => reloj.Dispose();
}
