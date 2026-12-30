using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Aureola;

/// De donde sale la musica cuando Aureola la toca ella misma.
public sealed record Sitio(string Id, string Nombre, string Nota, string Casa, string Busca, string Dominio, Color Tinte, string Letra);

/// La web oficial de cada plataforma, dentro de Aureola y con la cuenta de cada quien. Vive en una ventana que se puede ver o esconder; la musica sigue.
public sealed class Web : IDisposable
{
    public const string Propia = "aureola.example"; // direccion inventada que solo existe dentro de Aureola
    public static readonly Sitio[] Sitios = {
        new("ytm", "YouTube Music", "Tus listas y la búsqueda salen aquí mismo. Se puede usar sin cuenta.", "https://music.youtube.com/", "https://music.youtube.com/search?q=", "music.youtube.com", Color.FromArgb(255, 84, 84), "Y"),
        new("spotify", "Spotify", "Con tu cuenta, gratis o Premium. Tus listas y la búsqueda salen aquí mismo.", "https://open.spotify.com/", "https://open.spotify.com/search/", "open.spotify.com", Color.FromArgb(88, 214, 141), "S"),
        new("sdk", "Spotify Premium", "Listas, búsqueda y cola aquí mismo. Pide Premium y una clave tuya.", "https://" + Propia + "/spotify.html", null, Propia, Color.FromArgb(88, 214, 141), "S+"),
        new("soundcloud", "SoundCloud", "Con tu cuenta, gratis o de pago. Eliges la música en su ventana.", "https://soundcloud.com/discover", "https://soundcloud.com/search/sounds?q=", "soundcloud.com", Color.FromArgb(255, 150, 70), "So"),
        new("amazon", "Amazon Music", "Con tu cuenta, gratis o de pago. Eliges la música en su ventana.", "https://music.amazon.com/", "https://music.amazon.com/search/", "music.amazon.com", Color.FromArgb(37, 209, 218), "Am"),
        new("apple", "Apple Music", "Con tu suscripción. Sin ella solo suenan avances.", "https://music.apple.com/" + Clip.Pais.ToLowerInvariant() + "/new", "https://music.apple.com/search?term=", "music.apple.com", Color.FromArgb(255, 110, 150), "A"),
        new("deezer", "Deezer", "Con tu cuenta, gratis o de pago. Eliges la música en su ventana.", "https://www.deezer.com/", "https://www.deezer.com/search/", "deezer.com", Color.FromArgb(178, 120, 255), "D"),
    };
    public static Sitio De(string id) => Sitios.FirstOrDefault(s => s.Id == id);

    /// Lo que suena en la web, tal como ella lo cuenta.
    public sealed class Dato { public string Titulo = "", Artista = "", Album = "", Foto = "", Uri = "", Lista = ""; public double Dur, Pos; public DateTime En = DateTime.UtcNow, Empezo; public bool Toca, Medio, Anuncio; public Pista Antes; public List<Pista> Luego = new(); public Dato Tapado() { var d = (Dato)MemberwiseClone(); d.Titulo = Di("Anuncio"); d.Artista = d.Foto = ""; d.Anuncio = true; return d; } }

    readonly Ajustes aj; readonly Icon ico; readonly int lejos; readonly bool muda; VentanaWeb v; Sitio puesto; CoreWebView2Environment env; int caidas, vez; Brave bv; Puente puente; /// El enlace con la extension: por ahi habla el Brave de Aureola.
    public Puente Puente { get => puente; set { puente = value; puente.Suena += j => EnHilo(() => { if (bv != null && puesto?.Id == "ytm") Contar(j, puesto); }); } } bool contesta; (string V, string L) ultima = ("", ""); public bool EnBrave => bv != null; public nint AsaBrave => bv?.Asa ?? 0; public bool PuedeBrave => Brave.Ruta != null; readonly Control hilo; MediaPlayer mp; SystemMediaTransportControls st; string publicado = "";
    public volatile Dato Ahora; public volatile string Estado = ""; public event Action Cambio; public sealed record Fila(Pista Ahora, Pista Antes, List<Pista> Luego, DateTime En, bool Anuncio = false); public volatile Fila Cola; /* la cola que cuenta la propia plataforma */ public event Action<JsonElement> Aparte; /* mensajes del reproductor de Spotify */ public event Action<JsonElement> Pide; /* lo que contesta pide_spotify.js */ public Func<string, bool> Toma; /* quien lleva una lista propia atiende antes el anterior y el siguiente */ public Sitio Puesto => puesto; public int Pid { get; private set; } public nint Asa => v?.Handle ?? 0; public WebView2 Vista => v?.W;
    static readonly bool SinPublicar = Environment.GetEnvironmentVariable("AUREOLA_CALLADA") == "1"; /* ensayos con Aureola abierta: que la de verdad no vea la de prueba */ static readonly bool Ensayando = Environment.GetEnvironmentVariable("AUREOLA_WEB") != null; static string Carpeta => Path.Combine(Ajustes.Carpeta, "web"); static readonly string Paginas = Environment.GetEnvironmentVariable("AUREOLA_WEB") ?? Path.Combine(AppContext.BaseDirectory, "web");

    public Web(Ajustes aj, Icon ico, int lejos, bool muda, Control hilo)
    {
        this.aj = aj; this.ico = ico; this.lejos = lejos; this.muda = muda; this.hilo = hilo;
    }
    /// El control de Windows tarda en crearse y solo hace falta cuando la plataforma toca algo.
    void Presentarse()
    {
        if (st != null) return; mp = new MediaPlayer(); mp.CommandManager.IsEnabled = false; st = mp.SystemMediaTransportControls; st.IsEnabled = false; st.IsPlayEnabled = st.IsPauseEnabled = st.IsNextEnabled = st.IsPreviousEnabled = true;
        st.ButtonPressed += (_, a) => { switch (a.Button) { case SystemMediaTransportControlsButton.Play or SystemMediaTransportControlsButton.Pause: Mandar("pausa"); break; case SystemMediaTransportControlsButton.Next: Mandar("sig"); break; case SystemMediaTransportControlsButton.Previous: Mandar("ant"); break; } };
    }
    void EnHilo(Action a) { try { if (hilo.IsDisposed) return; if (hilo.InvokeRequired) hilo.BeginInvoke(a); else a(); } catch (InvalidOperationException) { } }

    /// Cambia de plataforma. "" = ninguna, como antes: Aureola acompana a la app que uses.
    public void Usar(string id) => EnHilo(async () =>
    {
        var s = De(id); if (s == puesto && (s == null || v != null || bv != null)) return; puesto = s; int yo = ++vez; Cerrar(); aj.Plataforma = s?.Id ?? ""; aj.Guardar(); if (s == null) { Estado = ""; Cambio?.Invoke(); return; }
        Estado = Di("Abriendo ") + s.Nombre + "…"; Cambio?.Invoke(); try { await Abrir(s, yo); } catch (WebView2RuntimeNotFoundException) { Estado = Di("Falta «Microsoft Edge WebView2» en este Windows."); } catch (Exception e) { if (yo == vez) Estado = Di("No se pudo abrir: ") + e.Message; Diario.Apuntar("plataforma", e); } Cambio?.Invoke();
    });
    /// La misma pagina, pero en un Brave aparte que ya trae bloqueo de anuncios.
    async Task ConBrave(Sitio s, int yo, (string V, string L, double Va)? sigue = null)
    {
        contesta = false; bool nuevo = !Brave.Listas; Estado = nuevo ? Di("Preparando Brave. Solo la primera vez, un minuto…") : Di("Abriendo ") + s.Nombre + "…"; Cambio?.Invoke(); var b = bv = new Brave(s.Casa, muda, lejos); Pid = b.Pid; b.Salio += () => EnHilo(() => Cerraron(b, s)); await b.Acostar(); if (yo != vez) return;
        if (nuevo) { for (int i = 0; i < 120 && !Brave.Listas && yo == vez; i++) await Task.Delay(1000); if (yo != vez) return; await Task.Delay(2500); if (yo != vez || bv != b) return; bv = null; b.Dispose(); Ahora = null; await ConBrave(s, yo); return; } // con las listas ya bajadas, se abre de nuevo y ya bloquea desde el principio
        for (int i = 0; i < 125 && yo == vez && !(puente?.Conectada == true && contesta); i++) await Task.Delay(200); if (yo != vez) return; Estado = puente?.Conectada == true && contesta ? "" : Di("Brave se abrió, pero no contesta. Prueba a quitar y volver a elegir la plataforma."); Cambio?.Invoke();
        if (sigue is { } q && Estado == "") { await Task.Delay(1500); if (yo != vez) return; puente.Tocar(q.V, q.L); for (int i = 0; i < 60 && yo == vez; i++) { await Task.Delay(250); if (Ahora is { Toca: true, Anuncio: false, Dur: > 0 }) { if (q.Va > 0.02) Mandar("ir", q.Va); break; } } }
    }
    /// Cerraron su ventana con la X: se vuelve a abrir escondida y la cancion sigue por donde iba.
    void Cerraron(Brave b, Sitio s)
    {
        if (bv != b) return; bv = null; b.Dispose(); var a = Ahora; var (v1, l1) = ultima; Ahora = null; Publicar(); int yo = ++vez; if (caidas++ > 6) { puesto = null; Estado = Di("Brave se cerró varias veces."); Cambio?.Invoke(); return; }
        (string, string, double)? q = a is { Toca: true, Anuncio: false } && v1 != "" ? (v1, l1, a.Dur > 0 ? Math.Clamp((a.Pos + (DateTime.UtcNow - a.En).TotalSeconds) / a.Dur, 0, 0.98) : 0) : null; _ = Otra(); async Task Otra() { try { await ConBrave(s, yo, q); } catch (Exception e) { Diario.Apuntar("brave", e); } }
    }
    /// Si su pagina desaparecio por lo que sea, se abre otra vez.
    public void Vigilar() { bv?.Vigilar(); if (v is { IsDisposed: true } && puesto is { } s && Estado == "") { Diario.Apuntar("la pagina de " + s.Nombre + " ya no estaba: se abre otra vez"); Recargar(); } }
    /// Abre la pagina de nuevo desde cero, con la misma sesion.
    public void Recargar() => EnHilo(() => { if (puesto is not { } s || bv != null) return; vez++; Cerrar(); puesto = null; Usar(s.Id); });
    /// Con o sin Brave: se cierra y se abre de la otra forma.
    public void CambiarBrave(bool si) => EnHilo(() => { aj.ConBrave = si; aj.Guardar(); if (puesto?.Id != "ytm") return; vez++; Cerrar(); puesto = null; Usar("ytm"); });

    async Task Abrir(Sitio s, int yo)
    {
        if (s.Id == "ytm" && aj.ConBrave && Brave.Ruta != null) { await ConBrave(s, yo); return; }
        env ??= await CoreWebView2Environment.CreateAsync(null, Carpeta, new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --disable-features=HardwareMediaKeyHandling,CalculateNativeWinOcclusion,IntensiveWakeUpThrottling,SpareRendererForSitePerProcess,msWebOOUI,msPdfOOUI --js-flags=--optimize-for-size" /* las ultimas, para que ocupe menos memoria */ + (s.Busca != null && s.Id is "spotify" or "ytm" or "sdk" ? " --disable-gpu" : "") /* estas casi nunca se ven: su ventana la pinta el procesador y se ahorra el proceso de la grafica */) { AreBrowserExtensionsEnabled = true, Language = System.Globalization.CultureInfo.CurrentUICulture.Name /* el del Windows de cada quien */ }); if (yo != vez) return;
        var x = v = new VentanaWeb(s, ico, lejos); x.Nacer(); var op = env.CreateCoreWebView2ControllerOptions(); op.ProfileName = s.Id; /* cada plataforma con su propia sesion */ await x.W.EnsureCoreWebView2Async(env, op); if (yo != vez) { x.Dispose(); return; }
        var c = x.W.CoreWebView2; Pid = navegador = (int)c.BrowserProcessId; c.IsMuted = muda; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false; c.Settings.IsPasswordAutosaveEnabled = false; c.Settings.IsGeneralAutofillEnabled = false;
        c.PermissionRequested += (_, a) => { if (a.PermissionKind is not CoreWebView2PermissionKind.Autoplay) a.State = CoreWebView2PermissionState.Deny; }; c.DownloadStarting += (_, a) => a.Cancel = true; c.LaunchingExternalUriScheme += (_, a) => a.Cancel = true; c.WindowCloseRequested += (_, _) => x.Hide(); c.ContainsFullScreenElementChanged += (_, _) => { };
        c.NavigationStarting += (_, a) => { if (yo == vez) Destapar(); if (!a.Uri.StartsWith("https://") && !a.Uri.StartsWith("about:")) a.Cancel = true; else if (factor != 1) Confirmado = 0; }; c.WebMessageReceived += (_, a) => Llego(a, s); c.ProcessFailed += (_, a) => { Diario.Apuntar("la web se cayo: " + a.ProcessFailedKind); if (a.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited && yo == vez && caidas++ < 4) { env = a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited ? null : env; puesto = null; Ahora = null; Usar(s.Id); } };
        if (Ensayando && s.Id != "sdk") c.SetVirtualHostNameToFolderMapping(Propia, Paginas, CoreWebView2HostResourceAccessKind.Allow);
        if (s.Id == "sdk") { c.SetVirtualHostNameToFolderMapping(Propia, Paginas, CoreWebView2HostResourceAccessKind.DenyCors); c.NewWindowRequested += (_, a) => { a.Handled = true; if (a.Uri.StartsWith("https://open.spotify.com/")) Hoja.AbrirFuera(a.Uri); }; } else { if (s.Id == "spotify") await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(Paginas, "cola_spotify.js"))); await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(Paginas, "adaptador.js"))); if (s.Id == "spotify") await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(Paginas, "pide_spotify.js"))); await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(Paginas, "cuenta.js"))); }
        if (s.Id == "ytm") try { await c.Profile.AddBrowserExtensionAsync(Path.Combine(AppContext.BaseDirectory, "extension")); } catch (Exception e) { Diario.Apuntar("extension dentro", e); }
        if (yo != vez) return; c.DOMContentLoaded += (_, _) => { if (aj.VolumenWeb != 1) Mandar("volumen", aj.VolumenWeb); if (factor != 1) Mandar("factor", factor); }; c.Navigate(Environment.GetEnvironmentVariable("AUREOLA_IR") ?? s.Casa); Estado = ""; x.Acostar();
    }
    void Cerrar() { Cuenta = null; Cola = null; Ahora = null; Pid = 0; factor = Confirmado = 1; Publicar(); if (bv != null) { var y = bv; bv = null; y.Dispose(); } if (v == null) return; var x = v; v = null; x.Dispose(); }

    void Llego(CoreWebView2WebMessageReceivedEventArgs a, Sitio s)
    {
        if (s != puesto || !Uri.TryCreate(a.Source, UriKind.Absolute, out var u) || !(u.Host == s.Dominio || u.Host.EndsWith("." + s.Dominio) || s.Id == "amazon" && u.Host.StartsWith("music.amazon.") /* cada pais, el suyo */ || Ensayando && u.Host == Propia)) return; JsonElement j; try { j = JsonDocument.Parse(a.WebMessageAsJson).RootElement; } catch (JsonException) { return; } if (j.ValueKind == JsonValueKind.Object) Contar(j, s);
    }
    /// Los anuncios de la cuenta gratis se distinguen por la cola de Spotify; su titulo llega un poco antes o un poco despues.
    bool enAnuncio; string titAnuncio, titCrudo = ""; DateTime titDesde;
    void Contar(JsonElement j, Sitio s)
    {
        contesta = true; if (S(j, "t") == "factor") { Confirmado = (float)N(j, "x"); if (MathF.Abs(Confirmado - factor) > 0.0001f) Mandar("factor", factor); if (Math.Abs(N(j, "v") - aj.VolumenWeb) > 0.004) Mandar("volumen", aj.VolumenWeb); return; }
        if (S(j, "t") == "listo") Mandar("volumen", aj.VolumenWeb); if (S(j, "t") == "cola" && s.Id == "spotify")
        {
            Pista Q(JsonElement x) { string u = S(x, "uri"); return new Pista { Id = "sp:" + u.Split(':')[^1], Titulo = S(x, "titulo"), Artista = S(x, "artista"), Foto = Foto(S(x, "foto")), App = "Spotify" }; } IEnumerable<JsonElement> E(string k) => j.TryGetProperty(k, out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).Take(8) : Array.Empty<JsonElement>();
            if (j.TryGetProperty("ahora", out var ah) && ah.ValueKind == JsonValueKind.Object) { if (!B(j, "anuncio")) enAnuncio = false; else if (!enAnuncio) { enAnuncio = true; titAnuncio = Ahora != null && (DateTime.UtcNow - titDesde).TotalSeconds < 2 ? titCrudo : null; if (titAnuncio != null) Ahora = Ahora.Tapado(); } if (Cola == null) Diario.Apuntar($"la cola de Spotify llega: {E("luego").Count()} siguientes"); Cola = new Fila(Q(ah), E("antes").Select(Q).LastOrDefault(), E("luego").Select(Q).ToList(), DateTime.UtcNow, B(j, "anuncio")); Cambio?.Invoke(); } return;
        }
        if (S(j, "t") == "cuenta") { bool si = S(j, "cuenta") == "si"; if (Cuenta != si) { Cuenta = si; Cambio?.Invoke(); } return; }
        if (S(j, "t") == "pide") { if (s.Id == "spotify") Pide?.Invoke(j); return; }
        if (S(j, "t") != "sonando") { if (s.Id == "sdk") Aparte?.Invoke(j); return; } var ant = Ahora;
        var d = new Dato { Titulo = S(j, "titulo"), Artista = S(j, "artista"), Album = S(j, "album"), Foto = Foto(S(j, "foto")), Uri = S(j, "uri"), Lista = S(j, "lista"), Dur = N(j, "dur"), Pos = N(j, "pos"), Toca = B(j, "toca"), Medio = B(j, "medio"), Anuncio = B(j, "anuncio") }; if (d.Titulo == "") { if (ant != null) { Ahora = null; Publicar(); Cambio?.Invoke(); } return; }
        if (s.Id == "spotify") { if (d.Titulo != titCrudo) { titCrudo = d.Titulo; titDesde = DateTime.UtcNow; if (enAnuncio && titAnuncio == null) titAnuncio = d.Titulo; } d.Anuncio = titAnuncio != null && d.Titulo == titAnuncio; if (!enAnuncio && !d.Anuncio) titAnuncio = null; }
        if (bv != null && !d.Anuncio && puente is { SuenaV: { Length: > 0 } sv }) ultima = (sv, puente.SuenaLista); if (d.Anuncio) { d.Titulo = Di("Anuncio"); d.Artista = ""; d.Foto = ""; } if (s.Id == "sdk") { Pista P(JsonElement x) => new() { Id = "sp:" + S(x, "uri").Split(':')[^1], Titulo = S(x, "titulo"), Artista = S(x, "artista"), Album = S(x, "album"), Foto = Foto(S(x, "foto")), Dur = N(x, "dur"), App = "Spotify" }; IEnumerable<Pista> L(string k) => j.TryGetProperty(k, out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().Take(6).Where(x => S(x, "titulo") != "").Select(P) : Array.Empty<Pista>(); d.Antes = L("antes").LastOrDefault(); d.Luego = L("luego").ToList(); }
        d.Empezo = d.Toca ? ant is { Toca: true } ? ant.Empezo : DateTime.UtcNow : default; bool otra = ant == null || ant.Titulo != d.Titulo || ant.Artista != d.Artista || ant.Toca != d.Toca || ant.Foto != d.Foto || Math.Abs(ant.Dur - d.Dur) > 1 || Math.Abs(d.Pos - ant.Pos - (ant.Toca ? (d.En - ant.En).TotalSeconds : 0)) > 0.8; /* tambien si salto de sitio */ Ahora = d; Publicar(); if (otra) Cambio?.Invoke();
    }
    static string S(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() is { Length: > 900 } l ? l[..900] : v.GetString() : ""; static double N(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.TryGetDouble(out double x) && double.IsFinite(x) ? Math.Clamp(x, 0, 360000) : 0; static bool B(JsonElement j, string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    public static string Foto(string f) => Uri.TryCreate(f, UriKind.Absolute, out var u) && u.Scheme == "https" && !u.IsLoopback && u.HostNameType == UriHostNameType.Dns ? f : "";

    /// pausa, parar, sig, ant, antes, ir (0..1), factor (volumen interno, para los efectos), llave (la del SDK)
    public void Mandar(string que, object x = null) { if (que is "sig" or "ant" or "antes" && Toma?.Invoke(que) == true) return; Echar(que, x); }
    void Echar(string que, object x) => EnHilo(() => { if (que is not ("pausa" or "parar" or "sig" or "ant" or "antes" or "ir" or "factor" or "volumen")) Destapar(); try { if (bv != null) puente?.Mando(que, x); else if (v?.W.CoreWebView2 is { } c) c.PostWebMessageAsJson(JsonSerializer.Serialize(new { que, x = x ?? 0 })); } catch (Exception e) { Diario.Apuntar("mando web", e); } });
    /// Antes de ensenar su ventana: con el fondo al frente quedaria tapada, y pareceria que no paso nada.
    public Action Mostrada;
    public void Ensenar(string url = null) => EnHilo(() => { if (bv != null || v != null) Mostrada?.Invoke(); if (bv != null) { if (url != null) puente?.Mando("navega", url); bv.Ensenar(); return; } if (v == null) return; if (url != null && v.W.CoreWebView2 is { } c) c.Navigate(url); v.Ensenar(); });
    /// Hay sesion iniciada en su pagina? null = todavia no se sabe.
    public bool? Cuenta { get; private set; }
    /// Abre su ventana en la pagina de iniciar sesion.
    public void Entrar() { if (puesto?.Id == "ytm") Ensenar("https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fmusic.youtube.com%2F"); else { Ensenar(); Mandar("entrar"); } }
    public void AlFrente() => EnHilo(() => { if (v is { IsDisposed: false, Visible: true }) { v.TopMost = true; v.TopMost = false; if (lejos == 0) v.Activate(); } });
    public void Esconder() => EnHilo(() => { if (bv != null) bv.Apartar(); else v?.Hide(); });
    public void Buscar(string texto) { if (puesto?.Busca is { } b) IrA(b + Uri.EscapeDataString(texto)); }
    /// Ensena una pagina de la plataforma. En Spotify se cambia sin recargar, para no cortar lo que suena.
    public void IrA(string url) { if (puesto?.Id == "spotify" && Ahora != null) { Mandar("ruta", url.Replace("https://open.spotify.com", "")); Ensenar(); } else Ensenar(url); }
    /// Cierra la sesion de esta plataforma en Aureola: se borra todo lo que guardo en esta PC.
    public void Olvidar() => EnHilo(async () => { if (bv != null) { vez++; Cerrar(); puesto = null; Brave.Olvidar(); Usar("ytm"); return; } try { if (v?.W.CoreWebView2 is { } c) { await c.Profile.ClearBrowsingDataAsync(); c.Navigate(puesto.Casa); } } catch (Exception e) { Diario.Apuntar("olvidar", e); } });
    /// Vuelve a cargar la pagina de casa (tras entrar o salir de la cuenta).
    public void Reabrir() => EnHilo(() => { if (v?.W.CoreWebView2 is { } c) { Ahora = null; Publicar(); c.Navigate(puesto.Casa); Cambio?.Invoke(); } });
    float factor = 1; public float Confirmado { get; private set; } = 1; /* el volumen interno que la pagina dice tener ya; 0 = no se sabe */ /// Baja el volumen dentro de la web mientras Aureola saca el sonido ya mezclado. Falso si esa web no se deja.
    public bool Factor(float f) { if (f != 1 && (puesto?.Id == "sdk" || Ahora?.Medio != true)) return false; factor = f; Mandar("factor", f); return true; }
    public void Volumen(float x) => Mandar("volumen", x);
    [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool EmptyWorkingSet(nint h); /// La memoria que Aureola uso para abrirse y ya no necesita, de vuelta a Windows. Nunca mientras saca sonido: podria cortarse.
    public static void Soltar() { try { using var p = Process.GetCurrentProcess(); EmptyWorkingSet(p.Handle); } catch (InvalidOperationException) { } }
    /// Mientras suena no se toca lo que lleva la musica: adelgazarlo entero la corta 80 ms. Solo se sueltan los procesos de al lado (otros marcos de la pagina, el que pinta), que con la ventana escondida no hacen nada. En silencio, todos.
    public void Aligerar(bool suena) => EnHilo(async () =>
    {
        try { if (env == null || v is not { Visible: false } || v.W.CoreWebView2 is not { } c) return; string casa = new Uri(c.Source).Host; foreach (var i in await env.GetProcessExtendedInfosAsync()) { var k = i.ProcessInfo.Kind; bool marco = k == CoreWebView2ProcessKind.Renderer && i.AssociatedFrameInfos.Count > 0 && !i.AssociatedFrameInfos.Any(f => Uri.TryCreate(f.Source, UriKind.Absolute, out var u) && u.Host == casa); if (!suena || k != CoreWebView2ProcessKind.Renderer || marco) try { using var p = Process.GetProcessById(i.ProcessInfo.ProcessId); EmptyWorkingSet(p.Handle); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { } } }
        catch (Exception e) { Diario.Apuntar("aligerar", e); }
    });
    /// Con su ventana escondida, la pagina seguia creyendose a la vista: se redibujaba 200 veces por segundo y pasaba sus videos para nadie, hasta medio nucleo del procesador. Aqui se le dice la verdad, con cuidado:
    /// solo cuando ya suena algo (el navegador no deja empezar a sonar a una pagina que nunca se vio), y a la vista otra vez si hay que buscar o abrir algo en ella, porque sus listas solo se llenan asi.
    DateTime usada = DateTime.UtcNow, sonoDe, callaDe; public bool Ciega => v?.Ciega == true;
    public void Destapar() { usada = DateTime.UtcNow; v?.Cegar(false); }
    public void Cegar()
    {
        if (v is not { IsDisposed: false } x) return; var ya = DateTime.UtcNow; var a = Ahora; bool suena = a is { Toca: true, Medio: true }; if (suena) { if (sonoDe == default) sonoDe = ya; callaDe = default; } else { sonoDe = default; if (a?.Toca == true) { if (callaDe == default) callaDe = ya; } else callaDe = default; }
        if (x.Ciega) { if (x.Visible || (ya - usada).TotalSeconds < 15) x.Cegar(false); else if (callaDe != default && (ya - callaDe).TotalSeconds > 5) { Diario.Apuntar("la pagina escondida dice que suena y no suena: se destapa"); Destapar(); callaDe = default; } }
        else if (!x.Visible && suena && (ya - sonoDe).TotalSeconds > 5 && (ya - usada).TotalSeconds > 20) x.Cegar(true);
    }
    /// Con todo quieto, que ocupe menos memoria.
    public void Reposo(bool si) => EnHilo(() => { try { if (v?.W.CoreWebView2 is { } c) { var q = si && !v.Visible ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; if (c.MemoryUsageTargetLevel != q) c.MemoryUsageTargetLevel = q; } } catch (Exception e) { Diario.Apuntar("reposo", e); } });
    [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(nint h, ref Mem m, int n); [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Mem { public uint cb, f; public nuint pw, ws, a, b, c, d, pf, ppf, pu, pws, sc; }
    static long Priv(Process p) { var m = new Mem { cb = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Mem>() }; return GetProcessMemoryInfo(p.Handle, ref m, (int)m.cb) ? (long)m.pws >> 20 : -1; }
    public string Reparto() { long tot = 0; var s = new List<string>(); try { foreach (var i in env.GetProcessInfos()) try { using var p = Process.GetProcessById(i.ProcessId); long pv = Priv(p); tot += pv; s.Add($"{i.Kind} {pv} (reservada {p.PrivateMemorySize64 >> 20})"); } catch (ArgumentException) { } } catch (Exception e) { s.Add(e.Message); } return $"EN USO {tot} MB: " + string.Join(" | ", s); } /* solo pruebas */
    public long Memoria(bool real = false) { long m = 0; try { if (env != null) foreach (var i in env.GetProcessInfos()) try { using var p = Process.GetProcessById(i.ProcessId); m += real ? p.WorkingSet64 : p.PrivateMemorySize64; } catch (ArgumentException) { } } catch (Exception) { } return m >> 20; }

    /// Las teclas de musica del teclado y el control de Windows ven a Aureola.
    void Publicar()
    {
        if (SinPublicar) return;
        var d = Ahora; string k = d == null ? "" : d.Titulo + "\n" + d.Artista + d.Foto; try
        {
            if (d == null) { if (publicado != "") { publicado = ""; st.IsEnabled = false; } return; } Presentarse(); st.IsEnabled = true; st.PlaybackStatus = d.Toca ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused; if (k == publicado) return; publicado = k;
            var u = st.DisplayUpdater; u.ClearAll(); u.Type = MediaPlaybackType.Music; u.MusicProperties.Title = d.Titulo; u.MusicProperties.Artist = d.Artista; u.MusicProperties.AlbumTitle = d.Album; if (d.Foto != "") u.Thumbnail = RandomAccessStreamReference.CreateFromUri(new Uri(d.Foto)); u.Update();
        }
        catch (Exception e) { Diario.Apuntar("publicar", e); }
    }
    public bool EsMia(string titulo) => Ahora is { } d && d.Titulo == titulo;
    int navegador;
    public void Dispose() { vez++; Cerrar(); if (st != null) st.IsEnabled = false; mp?.Dispose(); Rematar(); }
    /// Al salir, su navegador se cierra solo; pero a veces se queda vivo sin nadie que lo use. Se le da un momento y, si sigue ahi, se cierra. Es solo el de Aureola.
    void Rematar()
    {
        if (navegador == 0) return; try { using var p = Process.GetProcessById(navegador); if (!p.ProcessName.StartsWith("msedgewebview2", StringComparison.OrdinalIgnoreCase)) return; for (int i = 0; i < 60 && !p.HasExited; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); } if (!p.HasExited) { p.Kill(true); Diario.Apuntar("el navegador de la plataforma no se cerraba: cerrado"); } } catch (ArgumentException) { } catch (Exception e) { Diario.Apuntar("cerrar el navegador", e); }
    }
}

/// La ventana de la plataforma. Cerrarla solo la esconde.
public sealed class VentanaWeb : Form
{
    public readonly WebView2 W = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(22, 21, 28) }; readonly int lejos; Rectangle sitio;
    public VentanaWeb(Sitio s, Icon ico, int lejos)
    {
        this.lejos = lejos; Text = "Aureola · " + s.Nombre; Icon = ico; BackColor = Color.FromArgb(22, 21, 28); AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(560, 420); float e = DeviceDpi / 96f; var a = Screen.PrimaryScreen.WorkingArea; int w = Math.Min(a.Width - 60, (int)(1180 * e)), h = Math.Min(a.Height - 60, (int)(780 * e)); sitio = new Rectangle(a.Left + (a.Width - w) / 2 + lejos, a.Top + (a.Height - h) / 2, w, h); Controls.Add(W); int si = 1; Win.DwmSetWindowAttribute(Handle, 20, ref si, 4);
    }
    protected override bool ShowWithoutActivation => true;
    /// El navegador necesita haber estado a la vista una vez: nace fuera de la pantalla.
    public void Nacer() { ShowInTaskbar = false; Bounds = new Rectangle(-30000, -30000, sitio.Width, sitio.Height); Show(); }
    /// El control de Microsoft no le cuenta a la pagina que su ventana se escondio, y su mando no esta a la vista: se busca por dentro. Si un dia no aparece, todo sigue como antes.
    static readonly System.Reflection.FieldInfo mando = typeof(WebView2).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).FirstOrDefault(f => f.FieldType == typeof(CoreWebView2Controller)); public bool Ciega { get; private set; }
    public void Cegar(bool si) { if (si == Ciega) return; try { if (mando?.GetValue(W) is CoreWebView2Controller c) { c.IsVisible = !si; Ciega = si; } } catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) { Diario.Apuntar("cegar", e); } }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) Cegar(false); }
    public void Acostar() { if (Left < -20000) Hide(); }
    public void Ensenar() { if (Left < -20000) Bounds = sitio; ShowInTaskbar = lejos == 0; Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; if (lejos == 0) Activate(); }
    /// Se cierre como se cierre (la X, la barra de tareas, el administrador), solo se esconde: si se destruyera, la musica y los mandos se quedarian sin pagina.
    protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason is not (CloseReason.ApplicationExitCall or CloseReason.WindowsShutDown)) { e.Cancel = true; Hide(); } base.OnFormClosing(e); }
}
