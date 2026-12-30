using System;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware;
using Android.OS;
using Android.Views;

namespace Aureola;

/// La pantalla de musica. Sale encima del bloqueo cuando hay musica; no desbloquea nada: al deslizar hacia arriba se quita y queda el bloqueo del telefono.
[Activity(Name = "app.aureola.movil.PantallaMusica", Label = "Aureola", Theme = "@style/Oscura", Exported = false, LaunchMode = LaunchMode.SingleTask, TaskAffinity = "app.aureola.movil.bloqueo", ExcludeFromRecents = true, ShowWhenLocked = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.Locale | ConfigChanges.LayoutDirection, ResizeableActivity = true, ScreenOrientation = ScreenOrientation.FullUser)]
public sealed class PantallaMusica : Activity, ISurfaceHolderCallback
{
    public static PantallaMusica? Yo; static bool quitada; static readonly Handler hm = new(Looper.MainLooper!); static int turno; public static bool Visible => Yo?.vista == true; static Context C => global::Android.App.Application.Context;
    Lienzo? li; SurfaceView? sv; int W, H; bool vista, demo, sola /* la abrio Aureola, no el usuario */; int modo; long pausada; PowerManager.WakeLock? cerca; float x0, y0, ux; long t0; bool arrastra, sube, tira; VelocityTracker? vel; Hueco hu; int menus;

    // ---- cuando se abre sola ----
    bool carga; static bool Toca => Ajustes.Bloqueo && Musica.Actual?.Sonando == true && !Estado.Ahorrando && !Estado.Llamada && Estado.Grafica; /* la que se esta cerrando ya no cuenta */ static PantallaMusica? Viva => Yo is { IsFinishing: false, IsDestroyed: false } y ? y : null; public static bool PuedeAbrirse => Build.VERSION.SdkInt < BuildVersionCodes.Q || Android.Provider.Settings.CanDrawOverlays(C);
    static void Abrir(bool siempre, bool despierta) { if (!PuedeAbrirse) return; try { var i = new Intent(C, typeof(PantallaMusica)).AddFlags(ActivityFlags.NewTask | ActivityFlags.NoAnimation | ActivityFlags.NoUserAction).PutExtra("sola", true).PutExtra("siempre", siempre).PutExtra("despierta", despierta); C.StartActivity(i); } catch (Exception e) { Diario.Apuntar("abrir", e); } }
    /// La pantalla se apago. Se deja puesta debajo, para que al encender ya este; el telefono puede tardar unos segundos en bloquearse.
    public static void SeApaga()
    {
        quitada = false; var y = Viva; bool eraSiempre = y is { vista: true, modo: Modo.Siempre } || y?.modo == Modo.Siempre && y.sola; if (y is { sola: false }) { y.Finish(); y = null; } if (!Toca) { y?.Finish(); return; } int v = ++turno; if (Ajustes.SiempreAlApagar && !eraSiempre) { hm.PostDelayed(() => { if (v == turno && !Estado.Encendida && Toca) Abrir(true, true); }, 350); return; } if (eraSiempre && Ajustes.ModoAhora != Modo.Siempre) { y?.Finish(); y = null; } if (y != null && y.modo != Ajustes.ModoAhora) y.Ir(Ajustes.ModoAhora, false);
        int n = 0; void Prueba() { if (v != turno || Estado.Encendida || !Toca || Viva != null) return; if (Estado.Bloqueado) { Abrir(false, false); return; } if (++n < 12) hm.PostDelayed(Prueba, 500); } hm.PostDelayed(Prueba, 250);
    }
    public static void SeEnciende() { int v = ++turno; var y = Viva; if (y is { sola: true } && (!Estado.Bloqueado || !Toca)) { y.Finish(); return; } if (y == null && Toca && Estado.Bloqueado && !quitada) Abrir(false, false); Asegura(v, 0); }
    /// Que exista no quiere decir que se vea: pudo quedar detras del bloqueo. Se mira poco despues de encender y, si no esta delante, se trae.
    static void Asegura(int v, int vez) => hm.PostDelayed(() => { if (v != turno || !Estado.Interactiva || !Toca || quitada || !Estado.Bloqueado || Viva is { vista: true }) return; Diario.Apuntar("no estaba delante al encender, se trae (" + (Viva == null ? "no existia" : "detras") + ")"); Abrir(Viva?.modo == Modo.Siempre, false); if (vez < 2) Asegura(v, vez + 1); }, vez == 0 ? 450 : 1300);
    public static void Desbloqueado() { turno++; if (Yo is { sola: true } y) y.Finish(); }
    /// Cambio algo de la musica o del cargador.
    public static void Musica_() => hm.Post(() => { var y = Viva; if (y != null) { y.Mira(); return; } if (Estado.Encendida && Toca && Estado.Bloqueado && !quitada) Abrir(false, false); });
    public static void Prueba(Context c, int modo) => c.StartActivity(new Intent(c, typeof(PantallaMusica)).AddFlags(ActivityFlags.NewTask).PutExtra("demo", true).PutExtra("modo", modo));

    protected override void OnCreate(Bundle? b)
    {
        base.OnCreate(b); Idioma.Mirar(); Yo = this; Leer(Intent); if (Build.VERSION.SdkInt >= BuildVersionCodes.OMr1) { SetShowWhenLocked(true); SetTurnScreenOn(Intent?.GetBooleanExtra("despierta", false) == true); } else Window!.AddFlags(WindowManagerFlags.ShowWhenLocked | (Intent?.GetBooleanExtra("despierta", false) == true ? WindowManagerFlags.TurnScreenOn : 0));
        sv = new SurfaceView(this); sv.Holder!.AddCallback(this); SetContentView(sv); li = new Lienzo("musica", l => new Pintor(l, false) { Botones = true, Modo = modo, Demo = demo }); li.Roto = () => { quitada = true; if (!IsFinishing) Finish(); }; Entera(); sv.Post(Entera); if (!Ajustes.Vista) { Ajustes.Vista = true; Avisar(Di("Desliza a los lados para cambiar de modo, toca para ver los botones"), 5200); }
    }
    protected override void OnNewIntent(Intent? i) { base.OnNewIntent(i); Leer(i); if (Build.VERSION.SdkInt >= BuildVersionCodes.OMr1) SetTurnScreenOn(i?.GetBooleanExtra("despierta", false) == true); Pon(p => { p.Modo = modo; p.Demo = demo; p.Entra(); }); Mira(); }
    void Leer(Intent? i) { sola = i?.GetBooleanExtra("sola", false) == true; demo = i?.GetBooleanExtra("demo", false) == true; carga = Estado.Cargando; modo = i?.GetBooleanExtra("siempre", false) == true ? Modo.Siempre : i?.GetIntExtra("modo", -1) is >= 0 and var m ? m : Ajustes.ModoAhora; }
    void Pon(Action<Pintor> a) => li?.Haz(a);
#pragma warning disable CA1422
    void Entera()
    {
        var w = Window!; if (Build.VERSION.SdkInt >= BuildVersionCodes.P) w.Attributes!.LayoutInDisplayCutoutMode = Build.VERSION.SdkInt >= BuildVersionCodes.R ? LayoutInDisplayCutoutMode.Always : LayoutInDisplayCutoutMode.ShortEdges; if (Build.VERSION.SdkInt >= BuildVersionCodes.R) { w.SetDecorFitsSystemWindows(false); var c = w.InsetsController; if (c != null) { c.Hide(WindowInsets.Type.SystemBars()); c.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe; } } else w.DecorView.SystemUiFlags = SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation | SystemUiFlags.ImmersiveSticky | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutStable;
    }
#pragma warning restore CA1422
    public override void OnWindowFocusChanged(bool si) { base.OnWindowFocusChanged(si); if (si) Entera(); }
    protected override void OnStart() { base.OnStart(); vista = true; if (demo) Musica.UsaMuestra(true); Escucha.Quiere(true); li?.Activa(true); Mira(); LuzEncima.Revisa(); Cerca(true); }
    protected override void OnStop() { base.OnStop(); vista = false; if (demo) Musica.UsaMuestra(false); Escucha.Quiere(false); li?.Activa(false); Cerca(false); LuzEncima.Revisa(); if (sola && !IsFinishing) hm.PostDelayed(() => { if (Yo == this && !vista && !IsFinishing && Estado.Interactiva) { quitada = true; Finish(); } }, 900); }
    protected override void OnDestroy() { base.OnDestroy(); if (Yo == this) Yo = null; li?.Cierra(); li = null; }
    /// En el bolsillo la pantalla se apaga sola, si el telefono sabe hacerlo.
    void Cerca(bool si) { try { if (si && sola && Ajustes.Bolsillo && cerca == null) { var pm = (PowerManager)GetSystemService(PowerService)!; if (pm.IsWakeLockLevelSupported((int)WakeLockFlags.ProximityScreenOff)) { cerca = pm.NewWakeLock(WakeLockFlags.ProximityScreenOff, "aureola:bolsillo"); cerca!.SetReferenceCounted(false); cerca.Acquire(); } } else if (!si && cerca != null) { cerca.Release(); cerca = null; } } catch (Exception e) { Diario.Apuntar("bolsillo", e); cerca = null; } }

    /// Ajusta brillo, ritmo y si la pantalla sigue encendida; y se va si ya no hay musica.
    void Mira()
    {
        if (IsFinishing || li == null) return; var k = Musica.Actual; bool suena = k?.Sonando == true || demo && k == null; if (suena) pausada = 0; else if (pausada == 0) pausada = SystemClock.ElapsedRealtime(); if (sola && !suena) { long lleva = SystemClock.ElapsedRealtime() - pausada, tope = k == null ? 2500 : Estado.Encendida ? 60000 : 0; if (lleva >= tope) { Finish(); return; } hm.PostDelayed(() => { if (Yo == this) Mira(); }, tope - lleva + 50); } if (sola && Estado.Ahorrando) { Finish(); return; }
        if (sola && carga != Estado.Cargando) { carga = Estado.Cargando; if (Ajustes.ModoCargando >= 0 && modo != Modo.Siempre && modo != Ajustes.ModoAhora) { modo = Ajustes.ModoAhora; int nu = modo; Pon(p => { p.Modo = nu; p.Pagina = 0; p.Entra(); }); } }
        bool sie = modo == Modo.Siempre, sigue = suena && (sie || Ajustes.Despierta == 2 || Ajustes.Despierta == 1 && Estado.Cargando); if (sigue) Window!.AddFlags(WindowManagerFlags.KeepScreenOn); else Window!.ClearFlags(WindowManagerFlags.KeepScreenOn); var at = Window.Attributes!; float br = sie ? 0.06f : -1; if (at.ScreenBrightness != br) { at.ScreenBrightness = br; Window.Attributes = at; }
        bool demo_ = demo, bl = sola || Estado.Bloqueado; float hora = Ajustes.Hora && modo is not (Modo.Reloj or Modo.Siempre or Modo.Luz) ? 1 : 0; Pon(p => { p.Demo = demo_; p.HoraV = hora; p.Hu = hu; }); Ritmo();
    }
    void Ritmo() { if (li == null) return; bool suena = Musica.Actual?.Sonando ?? demo; bool toca = arrastra || menus > 0; li.Fps = toca ? 60 : modo == Modo.Siempre ? 4 : suena ? 60 : 20; }
    void Avisar(string s, int ms) { Pon(p => p.Aviso = s); menus++; Ritmo(); hm.PostDelayed(() => { menus--; Pon(p => { if (p.Aviso == s) p.Aviso = ""; }); Ritmo(); }, ms); }
    int hudN; bool hud; void Hud(bool si) { hud = si; int v = ++hudN; Pon(p => p.Hud = si ? 1 : 0); if (si) { menus++; Ritmo(); hm.PostDelayed(() => { menus--; if (v == hudN) { hud = false; Pon(p => p.Hud = 0); } hm.PostDelayed(Ritmo, 400); }, 5000); } } int nomN; void Nombre() { int v = ++nomN; Pon(p => p.NombreV = 1); menus++; Ritmo(); hm.PostDelayed(() => { menus--; if (v == nomN) Pon(p => p.NombreV = 0); hm.PostDelayed(Ritmo, 400); }, 1500); }

    // ---- los dedos ----
    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null || li == null || W == 0) return false; float d = Resources!.DisplayMetrics!.Density, x = e.GetX(), y = e.GetY(); vel ??= VelocityTracker.Obtain(); vel!.AddMovement(e); switch (e.ActionMasked)
        {
            case MotionEventActions.Down: x0 = x; y0 = y; t0 = e.EventTime; arrastra = sube = tira = false; ux = 0; { var (q, u) = li.Pintor?.En(x, y, W, H) ?? ("", 0); if (q == "ir") { tira = true; } } break;
            case MotionEventActions.Move:
                float dx = x - x0, dy = y - y0; if (tira && MathF.Abs(dx) > 8 * d) break; if (!arrastra && !sube) { if (MathF.Abs(dx) > 14 * d && MathF.Abs(dx) > MathF.Abs(dy) * 1.2f) { arrastra = true; tira = false; Ritmo(); } else if (dy < -14 * d && -dy > MathF.Abs(dx)) { sube = true; tira = false; menus++; Ritmo(); } }
                if (arrastra) { float p = Math.Clamp(dx / W, -1, 1); int otro = Vecino(p > 0 ? -1 : 1); ux = p; Pon(q => { q.Otro = otro; q.Pagina = p; }); } if (sube) { float p = Math.Clamp(-(y - y0) / (H * 0.28f), 0, 1); Pon(q => q.Sube = p); } break;
            case MotionEventActions.Up or MotionEventActions.Cancel:
                vel.ComputeCurrentVelocity(1000); float vx = vel.XVelocity, vy = vel.YVelocity; vel.Recycle(); vel = null; bool anula = e.ActionMasked == MotionEventActions.Cancel; if (arrastra) { bool pasa = !anula && (MathF.Abs(ux) > 0.38f || MathF.Abs(vx) > 700 * d && Math.Sign(vx) == Math.Sign(ux)); Suelta(pasa ? Math.Sign(ux) : 0, vx / W); } else if (sube) { menus--; float p = (y0 - y) / (H * 0.28f); if (!anula && (p > 0.75f || vy < -900 * d)) Fuera(); else Pon(q => q.Sube = 0); Ritmo(); }
                else if (!anula) { var (q, u) = li.Pintor?.En(x, y, W, H) ?? ("", 0); if (tira && q == "ir") { Musica.Manda("ir", u); if (hud) Hud(true); } else if (e.EventTime - t0 < 600 && MathF.Abs(x - x0) < 24 * d && MathF.Abs(y - y0) < 24 * d) Toque(q); } arrastra = sube = tira = false; break;
        } return true;
    }
    void Toque(string q)
    {
        if (q == "" || q == "ir") { Hud(!hud); return; } sv?.PerformHapticFeedback(FeedbackConstants.VirtualKey); Pon(p => p.Pulsar(q)); menus++; Ritmo(); hm.PostDelayed(() => { menus--; Ritmo(); }, 500); if (hud) Hud(true); switch (q)
        {
            case "pausa" or "sig" or "ant": Musica.Manda(q); break; case "noche": Ir(modo == Modo.Siempre ? Ajustes.ModoAhora == Modo.Siempre ? Modo.Letra : Ajustes.ModoAhora : Modo.Siempre, false); break;
            case "diseno": if (modo == Modo.Reproductor) { Ajustes.Reproductor = (Ajustes.Reproductor + 1) % LetraViva.Reproductores.Length; Avisar(Di(LetraViva.Reproductores[Ajustes.Reproductor]), 1200); } else if (modo == Modo.Reloj) { Ajustes.Reloj = (Ajustes.Reloj + 1) % LetraViva.Relojes.Length; Avisar(Di(LetraViva.Relojes[Ajustes.Reloj]), 1200); } else { Ajustes.Estilo = (Ajustes.Estilo + 1) % Luz.Estilos.Length; Avisar(Di("Luz") + ": " + Di(Luz.Estilos[Ajustes.Estilo]), 1200); } break;
        }
    }
#if PRUEBAS
    public void PonModo(int m) => Ir(m, false);
#endif
    int Vecino(int d) => (modo + d + Modo.Nombres.Length) % Modo.Nombres.Length;
    /// Termina de pasar la pagina con un muelle, desde donde la solto el dedo y con su velocidad.
    void Suelta(int lado, float v)
    {
        int nuevo = lado == 0 ? modo : Vecino(-lado); float x = ux, meta = lado; long a = SystemClock.UptimeMillis(); menus++; Ritmo(); void Paso() { long b = SystemClock.UptimeMillis(); float dt = Math.Min(0.034f, (b - a) / 1000f); a = b; for (int i = 0; i < 2; i++) { float f = (meta - x) * 330 - v * 34; v += f * dt / 2; x += v * dt / 2; } if (MathF.Abs(meta - x) < 0.002f && MathF.Abs(v) < 0.05f || meta != 0 && MathF.Abs(x) >= 1) { Pon(p => { p.Pagina = 0; p.Otro = -1; p.Modo = nuevo; }); menus--; if (nuevo != modo) { modo = nuevo; if (!demo) Ajustes.ModoAhora = modo; Nombre(); } Mira(); return; } float q = x; Pon(p => p.Pagina = Math.Clamp(q, -1, 1)); Choreographer.Instance!.PostFrameCallback(new Vuelta(Paso)); } Paso();
    }
    sealed class Vuelta : Java.Lang.Object, Choreographer.IFrameCallback { readonly Action a; public Vuelta(Action a) => this.a = a; public void DoFrame(long n) => a(); }
    void Ir(int m, bool guarda) { modo = m; if (guarda && !demo) Ajustes.ModoAhora = m; Pon(p => { p.Modo = m; p.Pagina = 0; p.Entra(); }); Nombre(); Mira(); }
    void Fuera()
    {
        quitada = true; if (Ajustes.AlDeslizar == 1 && Estado.Bloqueado && Build.VERSION.SdkInt >= BuildVersionCodes.O) { Pon(q => q.Sube = 0); ((KeyguardManager)GetSystemService(KeyguardService)!).RequestDismissKeyguard(this, new Quita(this)); return; } Finish();
#pragma warning disable CA1422
        OverridePendingTransition(0, Android.Resource.Animation.FadeOut);
#pragma warning restore CA1422
    }
    sealed class Quita : KeyguardManager.KeyguardDismissCallback { readonly PantallaMusica p; public Quita(PantallaMusica p) => this.p = p; public override void OnDismissSucceeded() => p.Finish(); public override void OnDismissError() => p.Finish(); }

    public void SurfaceCreated(ISurfaceHolder h) { } public void SurfaceDestroyed(ISurfaceHolder h) => li?.Quita(); public void SurfaceChanged(ISurfaceHolder h, Android.Graphics.Format f, int w, int al) { W = w; H = al; hu = Hueco.De(sv!, w, al); li?.Pon(h.Surface!, w, al); var q = hu; Pon(p => p.Hu = q); }
}
