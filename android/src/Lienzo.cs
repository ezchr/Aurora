using System;
using System.Numerics;
using System.Threading;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;

namespace Aureola;

/// Un hilo que pinta en una superficie de Android, al paso de la pantalla o mas despacio. Sin superficie o en pausa no hace nada.
sealed class Lienzo : Java.Lang.Object, Choreographer.IFrameCallback
{
    float hz = 60; void MiraHz() { try { hz = Math.Clamp(((Android.Hardware.Display.DisplayManager)global::Android.App.Application.Context.GetSystemService(Context.DisplayService)!).GetDisplay(0)?.RefreshRate ?? 60, 30, 240); } catch (Exception) { hz = 60; } }
    public Action? Roto; int fallos; void Falla(string q) { Diario.Apuntar(q); if (++fallos == 2) new Handler(Looper.MainLooper!).Post(() => Roto?.Invoke()); }
    readonly HandlerThread hilo; readonly Handler h; Choreographer? co; readonly Func<Lienzo, Pintor> hace; Pintor? pin; nint ctx, sup, ven, chica; int W, H; bool activo, puesto, dentro; long ult; double antes = -1; volatile bool muerto; volatile float fps = 60; public readonly string Nombre; public Pintor? Pintor => pin;
    public Lienzo(string nombre, Func<Lienzo, Pintor> hace) { Nombre = nombre; this.hace = hace; hilo = new HandlerThread("lienzo-" + nombre, (int)Android.OS.ThreadPriority.Display); hilo.Start(); h = new Handler(hilo.Looper!); h.Post(Abre); for (int i = 1; i < 7; i++) h.PostDelayed(Calienta, 120 * i); }
    void Abre() { try { if (ctx != 0 || muerto) return; ctx = Egl.Contexto(0); chica = Egl.Chica(); Egl.Usar(chica, ctx); Egl.eglSwapInterval(Egl.Dpy, 1); pin = hace(this); } catch (Exception e) { Diario.Apuntar("lienzo " + Nombre, e); } }
    /// Antes de tener superficie se hacen los sombreadores y las letras: al encender la pantalla el primer cuadro ya sale entero.
    void Calienta() { if (muerto || pin == null || sup != 0) return; try { var m = global::Android.App.Application.Context.Resources!.DisplayMetrics!; Egl.Usar(chica, ctx); pin.Cuadro(0, m.WidthPixels, m.HeightPixels); } catch (Exception e) { Diario.Apuntar("calentar " + Nombre, e); } }
    /// 60: suave. Menos: se duerme entre cuadros. 0: no pinta hasta que alguien lo despierte.
    public float Fps { get => fps; set { if (fps == value) return; bool des = value > fps; fps = value; if (des) h.Post(Sigue); } }
    Surface? ultima; public void Pon(Surface s, int w, int al) => h.Post(() => { try { ultima = s; W = w; H = al; if (ven != 0 && sup != 0) { Sigue(); return; } Abre(); sup = Egl.Ventana(s, out ven); if (sup == 0) { Falla("sin superficie en " + Nombre); Falla("no se puede pintar en " + Nombre); return; } fallos = 0; if (Build.VERSION.SdkInt >= BuildVersionCodes.R) try { s.SetFrameRate(60, 0); } catch (Exception) { } Egl.Usar(sup, ctx); Egl.eglSwapInterval(Egl.Dpy, 1); pin ??= hace(this); Sigue(); } catch (Exception e) { Diario.Apuntar("lienzo " + Nombre, e); fallos = 1; Falla("no se puede pintar en " + Nombre); } });
    /// Suelta la superficie y espera: al volver, Android ya puede destruirla.
    public void Quita() { using var ya = new ManualResetEventSlim(); if (!h.Post(() => { ultima = null; Suelta(); ya.Set(); })) return; ya.Wait(1500); }
    void Suelta() { if (sup == 0) return; Egl.Usar(chica, ctx); Egl.eglDestroySurface(Egl.Dpy, sup); Egl.ANativeWindow_release(ven); sup = ven = 0; }
    public void Activa(bool si) => h.Post(() => { activo = si; if (si) { antes = -1; MiraHz(); Sigue(); } }); public void Haz(Action<Pintor> a) => h.Post(() => { if (pin != null) a(pin); });
    public void Cierra() { if (muerto) return; muerto = true; h.Post(() => { Suelta(); if (ctx != 0) { Egl.Usar(chica, ctx); pin?.Dispose(); pin = null; Egl.Dejar(); Egl.eglDestroySurface(Egl.Dpy, chica); Egl.eglDestroyContext(Egl.Dpy, ctx); ctx = 0; } hilo.QuitSafely(); }); }
    void Sigue() { if (puesto || !activo || sup == 0 || muerto || fps <= 0) return; puesto = true; if (fps >= 25) (co ??= Choreographer.Instance!).PostFrameCallback(this); else h.PostDelayed(() => DoFrame(Java.Lang.JavaSystem.NanoTime()), (long)(1000 / fps)); }
    public void DoFrame(long ns)
    {
        puesto = false; if (!activo || sup == 0 || muerto || pin == null || dentro) return; if (fps >= 25) { int cada = Math.Max(1, (int)(hz / fps + 0.25f)); if (ns - ult < (cada - 0.5) * 1e9 / hz) { Sigue(); return; } } /* cada cuantas vueltas de la pantalla se pinta: con 120 Hz, una si y otra no; con 90, todas */ ult = ns; dentro = true;
        try { double a = Oido.Reloj, dt = antes < 0 ? 1 / 60.0 : Math.Min(a - antes, 0.25); antes = a; if (pin.Cuadro(dt, W, H)) { double b = Oido.Reloj; if (Egl.eglSwapBuffers(Egl.Dpy, sup) == 0) { int e = Egl.eglGetError(); Diario.Apuntar($"{Nombre}: no se pudo ensenar el cuadro (0x{e:x})"); if (e == 0x300E) { pin = null; Egl.eglMakeCurrent(Egl.Dpy, 0, 0, 0); Egl.eglDestroySurface(Egl.Dpy, sup); Egl.ANativeWindow_release(ven); sup = ven = 0; Egl.eglDestroyContext(Egl.Dpy, ctx); ctx = 0; if (ultima is { IsValid: true } u) Pon(u, W, H); /* el telefono solto la grafica: se empieza de nuevo */ } else if (e is 0x300D or 0x300B) Suelta(); } Mide(dt, b - a); } } catch (Exception e) { Diario.Apuntar("cuadro " + Nombre, e); fps = Math.Min(fps, 2); } finally { dentro = false; } Sigue();
    }
    int mN; double mCpu, mMax, mDt, mDtMax; int mTarde; public string Medida = "";
    void Mide(double dt, double cpu) { mN++; mCpu += cpu; mMax = Math.Max(mMax, cpu); mDt += dt; if (mN % 120 == 0) MiraHz(); if (mN > 5) mDtMax = Math.Max(mDtMax, dt); if (dt > 0.025) mTarde++; if (mDt < 5) return; Medida = $"{Nombre}: {mN / mDt:0.0} fps, cpu {mCpu / mN * 1000:0.0} ms (max {mMax * 1000:0.0}), peor cuadro {mDtMax * 1000:0} ms, tarde {mTarde}/{mN}, {pin?.Resumen}";
#if PRUEBAS
        Android.Util.Log.Info("AureolaMide", Medida);
#endif
        mN = mTarde = 0; mCpu = mMax = mDt = mDtMax = 0; }
}

/// Las esquinas, la camara y los margenes de la pantalla, en pixeles y tal como esta girada ahora.
struct Hueco
{
    public float Esquina, Arr, Aba; public Vector4 Cam;
    public static Hueco De(View v, int W, int H) => De(v.Display, v.RootWindowInsets, v.Resources!, W, H);
    public static Hueco De(Display? d, WindowInsets? i, Android.Content.Res.Resources re, int W, int H)
    {
        var r = new Hueco { Esquina = 0 }; try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.S) { for (int k = 0; k < 4; k++) r.Esquina = Math.Max(r.Esquina, (d?.GetRoundedCorner(k) ?? i?.GetRoundedCorner(k))?.Radius ?? 0); } else { int id = re.GetIdentifier("rounded_corner_radius", "dimen", "android"); if (id != 0) r.Esquina = re.GetDimensionPixelSize(id); }
            if (Build.VERSION.SdkInt >= BuildVersionCodes.P) { var c = (Build.VERSION.SdkInt >= BuildVersionCodes.Q ? d?.Cutout : null) ?? i?.DisplayCutout; if (c != null) { r.Arr = c.SafeInsetTop; RectF? q = null; if (Build.VERSION.SdkInt >= BuildVersionCodes.S && c.CutoutPath is { IsEmpty: false } p) { q = new RectF(); p.ComputeBounds(q, true); } else foreach (var b in c.BoundingRects) if (q == null || b.Width() * b.Height() < q.Width() * q.Height()) { q = new RectF(b); float l = Math.Min(q.Width(), q.Height()); if (q.Top <= 0 && q.Height() > l && q.Width() < W * 0.25f) q.Top = q.Bottom - l; } if (q != null && q.Width() > 4 && q.Width() < W * 0.7f && q.Height() < H * 0.4f) r.Cam = new(q.CenterX(), q.CenterY(), q.Width() / 2 + 4, q.Height() / 2 + 4); } }
            r.Arr = Math.Max(r.Arr, W < H ? H * 0.022f : 0); r.Aba = W < H ? H * 0.012f : 0;
        }
        catch (Exception e) { Diario.Apuntar("hueco", e); } return r;
    }
}

/// Junta las capas de una pantalla: el modo, la luz y los mandos. Vive en el hilo de su lienzo.
sealed class Pintor : IDisposable
{
    readonly Lienzo li; readonly Taller ta; readonly LetraViva? v; readonly Luz luz; public Hueco Hu; public string Resumen => v == null ? "solo luz" : $"{v.Que}, {v.Piezas} piezas, {v.Glifos} letras";
    /// solo = la luz encima de otras apps: fondo transparente y nada mas.
    public Pintor(Lienzo l, bool solo, bool chica = false) { li = l; ta = new Taller(EglAhora()); if (!solo) v = new LetraViva(ta, chica || Bajo()); luz = new Luz(ta); luz.Preparar(Ajustes.Estilo); luz.Fijar(Ajustes.PaletaDe(Musica.Actual)); }
    [System.Runtime.InteropServices.DllImport("libEGL.so")] static extern nint eglGetCurrentContext(); static nint EglAhora() => eglGetCurrentContext(); static bool Bajo() => ((global::Android.App.ActivityManager)global::Android.App.Application.Context.GetSystemService(Context.ActivityService)!).IsLowRamDevice;

    // lo que pone quien la usa
    public int Modo, Otro = -1, Escena = -1 /* >= 0: una escena de muestra */, EstiloFijo = -1; public float Pagina; /* cuanto se ha corrido hacia el otro modo, -1..1 */ public float Hud, NombreV, HoraV, Sube, AltoReloj; public string Aviso = ""; public bool Demo, Botones, Fondo /* es el fondo vivo */, SinLuz; public int RepFijo = -1, RelojFijo = -1; public Func<bool>? Calma; /* en el fondo: nada de letra, solo portada y luz */
    static readonly AjusteLuz fina = new() { Grosor = 0.05f, Brillo = 0.6f }; float presencia, entra, hud, nom, hor, calma; double seg = -1; string segDe = ""; Vector3[]? palUlt; double sinPal; public Cancion? K; double reloj;

    public bool Cuadro(double dt, int W, int H)
    {
        reloj += dt; K = Musica.Actual ?? (Demo ? Muestra.Cancion : null); var L = Musica.Actual != null ? Musica.Letra : Demo ? Muestra.Letra : null; if (K?.Paleta != null || K == null) { palUlt = K?.Paleta; sinPal = 0; } else sinPal += dt; var pal = Ajustes.PaletaDe(K); if (K is { Paleta: null } && sinPal < 1.6 && palUlt != null && Ajustes.Color == 0) pal = palUlt; luz.Colores = pal; var o = Escucha.Oido; luz.Avanzar(o, dt); bool suena = K?.Sonando == true;
        if (K != null) { double a = K.Ahora + (K == Musica.Actual ? Ajustes.Retraso : 0); if (segDe != K.Clave || seg < 0 || Math.Abs(a - seg) > 0.30) seg = a; else { seg += suena ? dt * K.Vel : 0; seg += (a - seg) * Math.Min(1, dt * 3); } segDe = K.Clave; }
        float S(float x, float m, float ve) => x + (m - x) * (1 - MathF.Exp((float)-dt * ve)); entra = Math.Min(1, entra + (float)dt / 0.45f); presencia = S(presencia, K == null ? 0 : suena ? 1 : 0.30f, 3); hud = S(hud, Hud, 11); nom = S(nom, NombreV, 9); hor = S(hor, HoraV, 7); calma = S(calma, Calma?.Invoke() == true ? 1 : 0, 4);
        G.glBindFramebuffer(G.FRAMEBUFFER, 0); G.glDisable(G.SCISSOR_TEST); G.glClearColor(0, 0, 0, v == null ? 0 : 1); G.glClear(G.COLOR_BUFFER_BIT); float esc = Math.Min(W, H) / 1080f * 0.95f; if (v == null) { luz.Pintar(W, H, 0, 0, esc, Hu.Esquina, Hu.Cam, Ajustes.LuzDe, o, presencia * hud); return true; } v.Prepara();
        if (Celdas is { } ce) { ce(this, W, H, dt); return true; }
        if (Escena >= 0) { var m = K ?? Muestra.Cancion; v.Muestra(W, H, 0, 0, Escena, reloj % LetraViva.MuestraDura, pal, o, m, reloj); return true; }
        if (Math.Abs(Pagina) > 0.002f && Otro >= 0) { int dx = (int)(Pagina * W); UnModo(Modo, W, H, dx, 1, L, pal, o, dt); UnModo(Otro, W, H, dx + (Pagina > 0 ? -W : W), 1, L, pal, o, 0); } else UnModo(Modo, W, H, 0, 1, L, pal, o, dt);
        bool tapa = Modo is Aureola.Modo.Reloj or Aureola.Modo.Siempre; float hv = hor * (tapa ? 0 : 1); if (Botones || hud > 0.01f || nom > 0.01f || hv > 0.01f || Aviso != "" || Sube > 0) { var x = T(W, H, 0, L, pal, o, dt); x.Mover = 0; x.Botones = false; v.Encima(x, hud, nom * (1 - Math.Min(1, Sube * 3)), hv, Modo, Estado.BloqueadoR, Aviso, Sube); }
        return true;
    }
    public Action<Pintor, int, int, double>? Celdas;
    /// Una casilla de la rejilla de la app: tipo 0 escenas, 1 reproductores, 2 relojes, 3 luces. y cuenta desde abajo.
    public void Celda(int tipo, int i, int x, int y, int w, int h, double dt)
    {
        var k = K ?? Muestra.Cancion; var pal = Ajustes.PaletaDe(k); var o = Escucha.Oido; var q = new Toma { W = w, H = h, Ox = x, Oy = y, K = k, Seg = Math.Max(0, seg), Reloj = reloj, Dt = dt / 6, Pal = pal, O = o, Alfa = 1, Hora = DateTime.Now, Diseno = i }; switch (tipo) { case 0: v!.Muestra(w, h, x, y, i, (reloj + i * 0.37) % LetraViva.MuestraDura, pal, o, k, reloj); break; case 1: v!.Reproductor(q); break; case 2: v!.Reloj(q); break; default: v!.SoloLuz(q); luz.Pintar(w, h, x, y, Math.Min(w, h) / 1080f * 1.5f, w * 0.13f, default, Ajustes.LuzDe, o, Math.Max(0.55f, presencia), i); break; }
    }
    Toma T(int W, int H, int dx, Letra? L, Vector3[] pal, Oido o, double dt) => new() { W = W, H = H, Ox = dx, K = K, L = L, Seg = Math.Max(0, seg), Reloj = reloj, Dt = dt, Pal = pal, O = o, Alfa = 1, Arr = Hu.Arr, Aba = Hu.Aba, Hora = DateTime.Now, Botones = dx == 0, Mover = (Fondo ? AltoReloj : hor * 175) };
    void UnModo(int m, int W, int H, int dx, float al, Letra? L, Vector3[] pal, Oido o, double dt)
    {
        var x = T(W, H, dx, L, pal, o, dt); float lu = Ajustes.LuzEnModos && !SinLuz || m == Aureola.Modo.Luz ? presencia : 0; if (Fondo && calma > 0.5f) { v!.Fluido(x, 0.30f, 0.25f, 0.35f); lu *= 0.8f; } else switch (m)
        {
            case Aureola.Modo.Letra: if (K == null) v!.Fluido(x, 0.45f, 0.2f, 0.3f); else if (L == null && Musica.Buscando && K == Musica.Actual) v!.Fluido(x, 0.30f, 0.25f, 0.35f); else v!.Letra(W, H, dx, 0, K, L, Math.Max(0, seg), pal, o, Ajustes.Escenas, 1, reloj); lu *= 0.72f; break; case Aureola.Modo.Karaoke: if (K == null) v!.Fluido(x, 0.45f, 0.2f, 0.3f); else v!.Karaoke(x); lu *= 0.8f; break; case Aureola.Modo.Reproductor when Fondo: v!.Fluido(x, 0.16f, 0.25f, 0.30f); break; /* un fondo no recibe toques: botones, no */ case Aureola.Modo.Reproductor: x.Diseno = RepFijo >= 0 ? RepFijo : Ajustes.Reproductor; v!.Reproductor(x); lu *= 0.75f; break;
            case Aureola.Modo.Reloj: x.Diseno = RelojFijo >= 0 ? RelojFijo : Ajustes.Reloj; x.Mover = 0; v!.Reloj(x); break; case Aureola.Modo.Siempre: x.Mover = 0; v!.Siempre(x, Sua(entra)); lu *= 0.13f; break; default: v!.SoloLuz(x); break;
        }
        luz.Pintar(W, H, dx, 0, Math.Min(W, H) / 1080f * 0.95f, Hu.Esquina, Hu.Cam, m == Aureola.Modo.Siempre ? fina : Ajustes.LuzDe, o, lu * entra, m == Aureola.Modo.Siempre ? 14 : EstiloFijo);
    }
    static float Sua(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); } public void Entra() => entra = 0; public void Pulsar(string q) => v?.Pulsar(q, reloj); public (string Q, float U) En(float x, float y, int W, int H) => v?.En(x, y, W, H) ?? ("", 0); public bool Quieto => hud < 0.02f && nom < 0.02f && Math.Abs(Hud) < 0.01f;
    public void Dispose() { v?.Dispose(); luz.Dispose(); ta.Dispose(); }
}
