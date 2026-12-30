using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aureola;

public sealed class Ajustes
{
    public bool LuzOn { get; set; } = true;
    public int Estilo { get; set; } = 0;
    public float Grosor { get; set; } = 0.45f;
    public float Brillo { get; set; } = 0.7f;
    public float Chispas { get; set; } = 0.6f;
    public int Colores { get; set; } = 0; // 0 = portada; 1.. = paletas fijas
    public bool Reproductor { get; set; } = true;
    public bool Letra { get; set; } = true;
    public bool LetraNavegador { get; set; } = false; // manda titulos de videos a LRCLIB: solo si se pide
    public int Zona { get; set; } = 0;
    public int Fondo { get; set; } = 1; // 0 nada, 1 videoclip o portada, 2 portada, 3 video propio, 4 letra en movimiento
    public string FondoVideo { get; set; } = ""; public int EscenaFija { get; set; } = 0; /* de antes: ahora manda EscenasFuera */ public List<int> EscenasFuera { get; set; } = new(); // letra en movimiento: las que no se quieren ver
    public bool Acomodar { get; set; } = true; /* en las escenas, el reproductor se va a la esquina */ public bool LetraSola { get; set; } = true; // con ella, reproductor y reloj solo salen al mover el raton
    public bool VideoArtista { get; set; } = true; public float FondoOscuro { get; set; } = 0.35f;
    public int Diseno { get; set; } = 12; /* Cristal */ public string Plataforma { get; set; } = ""; /* de donde toca Aureola; "" = acompana a otra app */ public string SpotifyId { get; set; } = ""; public float VolumenWeb { get; set; } = 1; public float VolumenPropio { get; set; } = 1; public bool VolumenEnRepro { get; set; } = true; public bool ConBrave { get; set; } = true; /* YouTube Music con un Brave aparte, que quita los anuncios */ public bool Vecinas { get; set; } = true; // la de antes y la que sigue
    public float Esmerilado { get; set; } = 0.45f; public float CristalClaro { get; set; } = 0.25f;
    public int RelojEstilo { get; set; } = 6;
    public int LetraEstilo { get; set; } = 0;
    public bool LetraEncima { get; set; } = false;
    public float LetraTam { get; set; } = 0.5f; public float LetraX { get; set; } = -1; public float LetraY { get; set; } = -1;
    public Dictionary<string, float> Desfases { get; set; } = new(); // adelanto o atraso de la letra, por cancion
    [JsonIgnore] public float Desfase; public void Cargar(Cancion c) => Desfase = c != null && Desfases.TryGetValue(c.Clave, out var v) ? v : 0;
    public void Mover(Cancion c, float d) { if (c == null) return; Desfase = MathF.Round((Desfase + d) * 10) / 10; if (Desfase == 0) Desfases.Remove(c.Clave); else Desfases[c.Clave] = Desfase; }
    public Sonidos Sonido { get; set; } = new(); public bool SonidoOn { get; set; } = false; public float Velocidad { get; set; } = 1;
    public List<Sticker> Stickers { get; set; } = new();
    public bool TodasPantallas { get; set; } = true; public bool IconoPortada { get; set; } = true;
    public bool Reloj { get; set; } = true; public string Lengua { get; set; } = ""; /* "" = la de Windows, "es" o "en" */
    [JsonIgnore] public bool Karaoke { get; set; } /* no se queda puesto de un dia para otro */ public float KarVoz { get; set; } = 0; /* cuanta voz queda */ public float KarTono { get; set; } = 0; public bool KarPantalla { get; set; } = true;
    public bool Traducir { get; set; } = false; public string TraducirA { get; set; } = "";
    public bool LucesOn { get; set; } = false; public int LucesModo { get; set; } = 0; public float LucesBrillo { get; set; } = 0.8f; public List<string> LucesFuera { get; set; } = new(); public List<string> Wled { get; set; } = new(); public string OpenRgb { get; set; } = "";
    public int ClipForma { get; set; } = 0; public int ClipEscena { get; set; } = -1; /* -1: las que tengas elegidas */ public bool ClipRotulo { get; set; } = true; public bool ClipTrad { get; set; } = false; public bool ClipSonido { get; set; } = true;
    public bool SoloMusica { get; set; } = true; public bool MusicaNavegador { get; set; } = false; /* pregunta a Apple y a Deezer si lo del navegador es una cancion: solo si se pide */ public Dictionary<string, bool> Apps { get; set; } = new(); /* las que se dijo a mano que cuentan, o que no */ public Dictionary<string, string> AppsVistas { get; set; } = new(); public List<string> ConCuenta { get; set; } = new(); /* plataformas en las que ya se entro alguna vez */ public List<string> SinCuenta { get; set; } = new(); /* plataformas en las que se eligio seguir sin entrar */
    public List<EstiloGuardado> Estilos { get; set; } = new(); public string EstiloAntes { get; set; } = ""; public bool ClipMarca { get; set; } = true; public bool AvisaVersion { get; set; } = true; public string VersionVista { get; set; } = ""; public bool Escuchar { get; set; } = false; /* sacar de oido la letra que no esta publicada */ public bool Telefono { get; set; } = false; public List<Movil> Moviles { get; set; } = new(); /* los que tienen la app y ya tienen permiso */ public string TelefonoClave { get; set; } = "";
    public bool ApagarEnJuegos { get; set; } = true;
    public bool OcultaAlGrabar { get; set; } = false;
    public float ReproX { get; set; } = -1; public float ReproY { get; set; } = -1;

    public static string Carpeta = Environment.GetEnvironmentVariable("AUREOLA_DATOS") ?? Donde();
    /// Junto a la app; si ahi no se puede escribir (por ejemplo, en Archivos de programa), en la carpeta del usuario.
    static string Donde()
    {
        string c = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "datos")); try { Directory.CreateDirectory(c); string p = Path.Combine(c, ".prueba" + Environment.ProcessId); File.WriteAllText(p, ""); File.Delete(p); return c; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aureola"); }
    }
    static string Ruta => Path.Combine(Carpeta, "ajustes.json");
    public static Ajustes Leer() { try { var a = JsonSerializer.Deserialize(File.ReadAllText(Ruta), Hecho.Default.Ajustes) ?? new(); a.EscenasFuera ??= new(); if (a.EscenaFija > 0) { a.EscenasFuera = LetraViva.Solo(a.EscenaFija - 1); a.EscenaFija = 0; } return a; } catch { return new(); } }
    [JsonIgnore] public volatile bool EnDemo; /* lo de la demostracion no se guarda */
    public void Guardar() { if (EnDemo) return; try { Directory.CreateDirectory(Carpeta); File.WriteAllText(Ruta, JsonSerializer.Serialize(this, Hecho.Bonito.Ajustes)); } catch (Exception e) { Diario.Apuntar("ajustes", e); } }
}

public static class Diario
{
    public static void Apuntar(string donde, Exception e) => Apuntar(donde + ": " + e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n')[0].Trim());
    public static void Apuntar(string s) { try { Directory.CreateDirectory(Ajustes.Carpeta); var f = Path.Combine(Ajustes.Carpeta, "diario.txt"); if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:HH:mm:ss} {s}\n"); } catch { } }
}

/// Solo pruebas (AUREOLA_HITOS=1): a que milisegundo, desde que se abrio, se llega a cada paso del arranque.
static class Hito
{
    static readonly bool si = Environment.GetEnvironmentVariable("AUREOLA_HITOS") == "1"; static readonly DateTime de = si ? System.Diagnostics.Process.GetCurrentProcess().StartTime : default; static readonly List<string> l = new();
    public static void Paso(string q) { if (si) lock (l) l.Add($"{(DateTime.Now - de).TotalMilliseconds,5:0} {q}"); } public static string Todos { get { lock (l) return string.Join("\n", l); } }
}
