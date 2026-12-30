using System;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Runtime;
using Android.Views;

namespace Aureola;

/// La luz del borde encima de todo, con el telefono desbloqueado. No recibe toques y pinta a la mitad de puntos: es luz, no se nota, y gasta la cuarta parte.
static class LuzEncima
{
    static readonly Handler h = new(Looper.MainLooper!); static Capa? capa; static int turno; public static bool Puede => Android.Provider.Settings.CanDrawOverlays(global::Android.App.Application.Context); public static bool Puesta => capa != null; public static string Medida => capa?.Li.Medida ?? "";
    static bool Debe => Estado.Grafica && Ajustes.Encima && Puede && Vigia.Vivo && Musica.Actual?.Sonando == true && Estado.Encendida && !Estado.Bloqueado && !PantallaMusica.Visible && !Estado.Ahorrando;
    public static void Revisa() => h.Post(() =>
    {
        int v = ++turno; try { if (Debe) { if (capa == null) capa = new Capa(Vigia.Yo!); capa.Presencia(1); } else if (capa != null) { bool ya = !Estado.Encendida || Estado.Bloqueado || PantallaMusica.Visible; capa.Presencia(0); if (ya) Fuera(); else h.PostDelayed(() => { if (v == turno) Fuera(); }, 900); } } catch (Exception e) { Diario.Apuntar("luz encima", e); }
    });
    static void Fuera() { capa?.Quita(); capa = null; } public static void Gira() => h.Post(() => { if (capa != null) { Fuera(); Revisa(); } });

    /// TextureView y no SurfaceView: esta ultima cuenta como otra capa, las dos juntas pasan del limite de opacidad y Android deja de dar los toques a la app de abajo.
    sealed class Capa : Java.Lang.Object, TextureView.ISurfaceTextureListener
    {
        readonly TextureView v; Surface? s; readonly IWindowManager wm; public readonly Lienzo Li; const float Parte = 0.5f; int W, H;
        public Capa(Context c)
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R && c.GetSystemService(Context.DisplayService) is Android.Hardware.Display.DisplayManager dm && dm.GetDisplay(0) is { } di) c = c.CreateDisplayContext(di)!.CreateWindowContext((int)WindowManagerTypes.ApplicationOverlay, null); wm = c.GetSystemService(Context.WindowService)!.JavaCast<IWindowManager>()!; Li = new Lienzo("encima", l => new Pintor(l, true)); v = new TextureView(c) { SurfaceTextureListener = this }; v.SetOpaque(false);
#pragma warning disable CA1422
            var p = new Point(); wm.DefaultDisplay!.GetRealSize(p); W = p.X; H = p.Y;
#pragma warning restore CA1422
            var lp = new WindowManagerLayoutParams(W, H, WindowManagerTypes.ApplicationOverlay, WindowManagerFlags.NotFocusable | WindowManagerFlags.NotTouchable | WindowManagerFlags.LayoutInScreen | WindowManagerFlags.LayoutNoLimits | WindowManagerFlags.HardwareAccelerated, Format.Translucent) { Gravity = GravityFlags.Top | GravityFlags.Left, Title = "Aureola" }; if (Build.VERSION.SdkInt >= BuildVersionCodes.P) lp.LayoutInDisplayCutoutMode = Build.VERSION.SdkInt >= BuildVersionCodes.R ? LayoutInDisplayCutoutMode.Always : LayoutInDisplayCutoutMode.ShortEdges;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.S) { lp.Alpha = Math.Min(0.79f, ((Android.Hardware.Input.InputManager)c.GetSystemService(Context.InputService)!).MaximumObscuringOpacityForTouch); lp.FitInsetsTypes = 0; } else if (Build.VERSION.SdkInt >= BuildVersionCodes.R) lp.FitInsetsTypes = 0; // desde Android 12, una capa mas opaca que eso no dejaria tocar lo de abajo
            wm.AddView(v, lp); Escucha.Quiere(true); Li.Activa(true);
        }
        public void Presencia(float x) => Li.Haz(p => p.Hud = x);
        public void Quita() { Escucha.Quiere(false); Li.Quita(); Li.Cierra(); try { wm.RemoveViewImmediate(v); } catch (Exception e) { Diario.Apuntar("quitar luz", e); } }
        void Pon(SurfaceTexture t) { int w = (int)(W * Parte), al = (int)(H * Parte); t.SetDefaultBufferSize(w, al); s ??= new Surface(t); Li.Pon(s, w, al); v.Post(() => { var hu = Hueco.De(v, W, H); hu.Esquina *= Parte; hu.Cam *= Parte; Li.Haz(p => { p.Hu = hu; p.Hud = 1; }); }); }
        public void OnSurfaceTextureAvailable(SurfaceTexture t, int w, int h) => Pon(t); public void OnSurfaceTextureSizeChanged(SurfaceTexture t, int w, int h) => Pon(t); public void OnSurfaceTextureUpdated(SurfaceTexture t) { } public bool OnSurfaceTextureDestroyed(SurfaceTexture t) { Li.Quita(); s?.Release(); s = null; return true; }
    }
}
