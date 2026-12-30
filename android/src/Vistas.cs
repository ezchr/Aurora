using System;
using System.Collections.Generic;
using Android.Content;
using Android.Graphics;
using Android.Views;

namespace Aureola;

/// Un trozo de la app donde se ve un modo de verdad, moviendose. Con musica ensena la que suena; sin ella, la de muestra.
class Ventana : TextureView, TextureView.ISurfaceTextureListener
{
    protected readonly Lienzo Li; Surface? s; bool activa; protected int W, H; readonly bool redonda;
    public Ventana(Context c, Func<Lienzo, Pintor> hace, float radio, float escala = 1) : base(c) { Li = new Lienzo("vista", hace); SurfaceTextureListener = this; SetOpaque(true); redonda = radio > 0; if (redonda) { OutlineProvider = new Marco(Piel.Dp(radio)); ClipToOutline = true; } _ = escala; }
    sealed class Marco : ViewOutlineProvider { readonly float r; public Marco(float r) => this.r = r; public override void GetOutline(View? v, Outline? o) => o!.SetRoundRect(0, 0, v!.Width, v.Height, r); }
    public void Activa(bool si) { if (si == activa) return; activa = si; Musica.UsaMuestra(si); Escucha.Quiere(si); Li.Activa(si); } public void Haz(Action<Pintor> a) => Li.Haz(a); public string Medida => Li.Medida;
    public virtual void Cierra() { Activa(false); Li.Cierra(); } public void OnSurfaceTextureAvailable(SurfaceTexture t, int w, int h) { W = w; H = h; s = new Surface(t); Li.Pon(s, w, h); } public bool OnSurfaceTextureDestroyed(SurfaceTexture t) { Li.Quita(); s?.Release(); s = null; return true; } public void OnSurfaceTextureSizeChanged(SurfaceTexture t, int w, int h) { W = w; H = h; Li.Pon(s!, w, h); } public void OnSurfaceTextureUpdated(SurfaceTexture t) { }
}

/// Muchos modos a la vez, cada uno en su casilla y todos moviendose: escenas, reproductores, relojes o luces. Solo pinta las casillas que se ven.
sealed class Rejilla : Ventana
{
    public enum De { Escenas, Reproductores, Relojes, Luces } readonly De que; readonly int n, cols; public Action<int>? Toca, Larga; public Func<int, bool> Puesta = _ => true; readonly GestureDetector gd; readonly string[] nombres; int cw, ch, paso; readonly Paint p = new(PaintFlags.AntiAlias), t = new(PaintFlags.AntiAlias); readonly Marcas marcas; public View Encima => marcas;
    public Rejilla(Context c, De que, string[] nombres, int cols, float alto) : base(c, l => new Pintor(l, false, que != De.Escenas) { Demo = true }, 0)
    {
        this.que = que; this.nombres = nombres; n = nombres.Length; this.cols = cols; int an = c.Resources!.DisplayMetrics!.WidthPixels - Piel.Dp(40); cw = (an - Piel.Dp(10) * (cols - 1)) / cols; ch = (int)(cw * alto); paso = ch + Piel.Dp(30); marcas = new Marcas(this, c); gd = new GestureDetector(c, new Oye(this)); Filas = (n + cols - 1) / cols; Li.Fps = 30; Haz(q => q.Celdas = Pinta);
    }
    public readonly int Filas; public int Alto => Filas * paso; (int X, int Y) Sitio(int i) => (i % cols * (cw + Piel.Dp(10)), i / cols * paso); int En(float x, float y) { for (int i = 0; i < n; i++) { var (a, b) = Sitio(i); if (x >= a && x < a + cw && y >= b && y < b + paso) return i; } return -1; }
    volatile int desde, hasta = 1 << 20; public void Mira(int arr, int aba) { desde = arr; hasta = aba; }
    void Pinta(Pintor p, int W, int H, double dt) { for (int i = 0; i < n; i++) { var (x, y) = Sitio(i); if (y + ch < desde || y > hasta) continue; p.Celda((int)que, i, x, H - y - ch, cw, ch, dt); } }
    sealed class Oye : GestureDetector.SimpleOnGestureListener { readonly Rejilla r; public Oye(Rejilla r) => this.r = r; public override bool OnDown(MotionEvent? e) => true; public override bool OnSingleTapUp(MotionEvent? e) { int i = r.En(e!.GetX(), e.GetY()); if (i >= 0) { r.Toca?.Invoke(i); r.marcas.Invalidate(); r.marcas.PerformHapticFeedback(FeedbackConstants.VirtualKey); } return true; } public override void OnLongPress(MotionEvent? e) { int i = r.En(e!.GetX(), e.GetY()); if (i >= 0 && r.Larga != null) { r.Larga(i); r.marcas.Invalidate(); r.marcas.PerformHapticFeedback(FeedbackConstants.LongPress); } } }
    /// Los nombres, el borde de las elegidas y las esquinas redondas, por encima de lo que se mueve.
    sealed class Marcas : View
    {
        readonly Rejilla r; readonly Paint p = new(PaintFlags.AntiAlias), t = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center }; readonly Path bien = new(); public Marcas(Rejilla r, Context c) : base(c) { this.r = r; t.TextSize = Piel.Dp(13); t.SetTypeface(Piel.Medio); Clickable = true; Iconos.Traza(Iconos.Bien, bien, Piel.Dp(17)); }
        public override bool OnTouchEvent(MotionEvent? e) => r.gd.OnTouchEvent(e!) || base.OnTouchEvent(e);
        protected override void OnDraw(Canvas cv)
        {
            float R = Piel.Dp(16); p.SetStyle(Paint.Style.Fill); p.Color = Piel.Fondo; using (var h = new Path()) { h.AddRect(0, 0, Width, Height, Path.Direction.Cw!); for (int i = 0; i < r.n; i++) { var (x, y) = r.Sitio(i); h.AddRoundRect(new RectF(x, y, x + r.cw, y + r.ch), R, R, Path.Direction.Ccw!); } cv.DrawPath(h, p); }
            for (int i = 0; i < r.n; i++) { var (x, y) = r.Sitio(i); bool si = r.Puesta(i); float g = Piel.Dp(2.5f); if (!si && r.que == De.Escenas) { p.SetStyle(Paint.Style.Fill); p.Color = new Color(20, 19, 25, 175); cv.DrawRoundRect(x, y, x + r.cw, y + r.ch, R, R, p); } p.SetStyle(Paint.Style.Stroke); p.StrokeWidth = g; p.Color = si ? Piel.Viva : new Color(70, 68, 84); cv.DrawRoundRect(x + g / 2, y + g / 2, x + r.cw - g / 2, y + r.ch - g / 2, R - g / 2, R - g / 2, p); if (si) { float cx = x + r.cw - Piel.Dp(17), cy = y + Piel.Dp(17); p.SetStyle(Paint.Style.Fill); p.Color = Piel.Viva; cv.DrawCircle(cx, cy, Piel.Dp(10.5f), p); p.Color = new Color(18, 17, 26); cv.Save(); cv.Translate(cx, cy); cv.DrawPath(bien, p); cv.Restore(); } t.Color = si ? Piel.Tx : Piel.Tx2; cv.DrawText(Di(r.nombres[i]), x + r.cw / 2f, y + r.ch + Piel.Dp(18), t); }
        }
    }
}
