using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Aureola;

/// La demostracion: 45 segundos en los que Aureola ensena lo que hace con una cancion que trae, antes de pedir nada.
/// Todo lo que cambia es de mentira: al acabar, o al saltarla, los ajustes quedan como estaban y la cancion no cuenta en lo escuchado.
public sealed class Demo : IDisposable
{
    public sealed record Cual(string Idioma, string Titulo, string Artista, double Compas); static readonly Cual[] Todas = { new("es", "Por Favor Baila Conmigo", "Nc Fx, Down With Ben", 1.92031), new("en", "This Way", "ScOmBer, Donnie Ozone", 1.90476) };
    static string Dir => Path.Combine(AppContext.BaseDirectory, "demo"); public static bool Hay => File.Exists(Path.Combine(Dir, "es.m4a")) && File.Exists(Path.Combine(Dir, "en.m4a")); public static bool EsSuya(string id) => id != null && id.StartsWith(Dir, StringComparison.OrdinalIgnoreCase);
    readonly Ajustes aj; readonly Musica mus; readonly Propio pro; readonly Action<bool> frente; readonly System.Windows.Forms.Timer reloj = new() { Interval = 40 }; Cual c; string guardado; bool volvia; double visto; int paso = -1, sub = -1; bool conVoz; DateTime empezo; float volAntes;
    /// Al terminar: verdadero si llego al final o se salto, para seguir con «donde escuchas musica».
    public Action Fin = () => { }; public bool Puesta { get; private set; }
    public Demo(Ajustes a, Musica m, Propio p, Action<bool> f) { aj = a; mus = m; pro = p; frente = f; reloj.Tick += (_, _) => Tic(); }
    const int Pa = 4, Co = 6; /* pasos, y compases de cada uno */ public int Paso => Math.Clamp(paso, 0, Pa - 1); public double Va => c == null ? 0 : Math.Clamp(visto / (c.Compas * Pa * Co), 0, 1);
    static readonly (string T, string S)[] Textos = { ("La luz sigue tu música", "Los bordes de la pantalla y el reproductor toman los colores de la portada."), ("La letra llena la pantalla", "Hay 21 escenas, y se mueven con lo que se canta."), ("Karaoke con cualquier canción", "Aureola le baja la voz al cantante. Ahora cantas tú."), ("Y suena como tú quieras", "Graves, radio antigua, concierto… con un clic.") }; public (string T, string S) Texto => (Di(Textos[Paso].T), Di(Textos[Paso].S)); public string Credito => c == null ? "" : $"{c.Titulo} · {c.Artista} · CC BY 3.0, ccmixter.org";

    public void Empezar()
    {
        if (Puesta || !Hay) return; c = Todas.First(x => x.Idioma == (En ? "en" : "es")); string f = Path.Combine(Dir, c.Idioma + ".m4a"); guardado = JsonSerializer.Serialize(aj); aj.EnDemo = true; Puesta = true; paso = sub = -1; visto = 0; empezo = DateTime.UtcNow; conVoz = Voz.Hay; volAntes = pro.Volumen; pro.Volumen = Math.Min(volAntes, 0.8f); mus.Fija = (c.Artista + "\n" + c.Titulo, Letra.Leer(File.ReadAllText(Path.Combine(Dir, c.Idioma + ".lrc"))));
        aj.Colores = 0; aj.Karaoke = conVoz; aj.KarVoz = 1; aj.KarTono = 0; aj.KarPantalla = false; aj.Traducir = false; aj.Velocidad = 1; aj.LetraEncima = false; aj.LetraEstilo = 0; Poner(0); var p = new Pista { Id = f, Titulo = c.Titulo, Artista = c.Artista, Foto = Path.Combine(Dir, "portada.jpg") }; pro.Tocar(new[] { p }, p); frente(true); reloj.Start();
    }
    /// El siguiente paso, o el final.
    public void Siguiente() { if (!Puesta) return; if (paso >= Pa - 1) { Acabar(); return; } pro.Ir((paso + 1) * Co * c.Compas + (conVoz ? 0 : 0)); visto = (paso + 1) * Co * c.Compas; }
    void Tic()
    {
        if (!Puesta) return; var a = pro.Ahora; bool mia = a != null && EsSuya(a.Id); if ((DateTime.UtcNow - empezo).TotalSeconds > 6 && (!mia || pro.Fallo != null)) { Acabar(); return; } if (!mia) return; double t = pro.Pos - (conVoz ? SinVoz.Retraso : 0); if (t < 0) t = 0; if (pro.Dur > 1 && !pro.Sonando && pro.Pos > pro.Dur - 1.5 || t > Pa * Co * c.Compas) { Acabar(); return; } visto = t; double co = t / c.Compas; int p = Math.Min(Pa - 1, (int)(co / Co)); if (p != paso) Poner(p); double x = co - p * Co; // compas dentro del paso
        if (p == 0) { int s = Math.Min(2, (int)(x / 2)); if (s != sub) { sub = s; aj.Estilo = new[] { 0, 10, 8 }[s]; aj.Diseno = new[] { 12, 3, 9 }[s]; } }
        else if (p == 2) aj.KarVoz = conVoz ? (float)Math.Clamp(1 - (x - 2) / 0.6, 0, 1) : 1; // dos compases con voz, y se va
        else if (p == 3) { int s = Math.Min(3, (int)(x / 1.5)); if (s != sub) { sub = s; aj.Sonido = Sonidos.Ajustados.First(z => z.Nombre == new[] { "Graves hondos", "Radio antigua", "Audio 8D", "Catedral" }[s]).S.Copia(); aj.SonidoOn = true; aj.Diseno = new[] { 7, 7, 3, 12 }[s]; } }
    }
    void Poner(int p)
    {
        paso = p; sub = -1; aj.LuzOn = true; aj.Zona = 0; aj.Grosor = 0.55f; aj.Brillo = 0.85f; aj.Chispas = 0.8f; aj.Reproductor = true; aj.Reloj = true; aj.RelojEstilo = 6; aj.Letra = false; aj.Fondo = 2; aj.FondoOscuro = 0.3f; aj.SonidoOn = false; aj.KarPantalla = false; aj.KarVoz = 1;
        if (p == 0) { aj.Estilo = 0; aj.Diseno = 12; } else if (p == 1) { aj.Fondo = 4; aj.LetraSola = true; aj.EscenasFuera = Enumerable.Range(0, LetraViva.Escenas.Length).Except(new[] { 0, 5, 6, 10, 16, 18 }).ToList(); aj.Grosor = 0.25f; aj.Brillo = 0.5f; } else if (p == 2) { aj.KarPantalla = true; aj.Karaoke = true; aj.Grosor = 0.3f; aj.Estilo = 0; } else aj.Estilo = 3;
    }
    public void Acabar()
    {
        if (!Puesta) return; Puesta = false; reloj.Stop(); try { pro.Seguir(false); lock (pro.Cola) { pro.Cola.Clear(); pro.Va = -1; } } catch (InvalidOperationException) { } pro.Volumen = volAntes; mus.Fija = null; var de = JsonSerializer.Deserialize<Ajustes>(guardado); foreach (var q in typeof(Ajustes).GetProperties().Where(q => q.CanWrite && q.GetIndexParameters().Length == 0 && !q.IsDefined(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), false))) q.SetValue(aj, q.GetValue(de)); aj.Karaoke = false; aj.EnDemo = false; frente(false); Fin();
    }
    public void Dispose() { if (Puesta) { Puesta = false; aj.EnDemo = false; } reloj.Dispose(); }
}
