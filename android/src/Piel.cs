using System;
using System.Collections.Generic;
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace Aureola;

/// El aspecto de la app: los colores de Aureola para Windows y las piezas con que se arman las paginas.
static class Piel
{
    public static readonly Color Fondo = new(20, 19, 25), Carta = new(31, 30, 38), Carta2 = new(43, 41, 53), Viva = new(124, 128, 255), Tx = new(240, 239, 246), Tx2 = new(170, 167, 184), Bien = new(104, 214, 160), Falta = new(255, 176, 92), Linea = new(56, 54, 68); static float d = global::Android.App.Application.Context.Resources!.DisplayMetrics!.Density; public static int Dp(float x) => (int)MathF.Round(x * d); static Typeface? fuerte, medio, titulo;
    public static Typeface Fuerte => fuerte ??= Peso(700); public static Typeface Medio => medio ??= Peso(550); public static Typeface Titulo => titulo ??= Typeface.CreateFromAsset(global::Android.App.Application.Context.Assets, "fuentes/ArchivoBlack-Regular.ttf")!; static Typeface Peso(int p) => global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.P ? Typeface.Create(Typeface.Create("sans-serif", TypefaceStyle.Normal), p, false)! : Typeface.Create("sans-serif-medium", p > 600 ? TypefaceStyle.Bold : TypefaceStyle.Normal)!;
    public static GradientDrawable Caja(Color c, float r, Color? borde = null, float g = 0) { var x = new GradientDrawable(); x.SetColor(c.ToArgb()); x.SetCornerRadius(Dp(r)); if (borde is { } b) x.SetStroke(Dp(g), b); return x; } public static Drawable Tacto(Color c, float r, Color? borde = null, float g = 0) => new RippleDrawable(ColorStateList.ValueOf(new Color(255, 255, 255, 40))!, Caja(c, r, borde, g), Caja(Color.White, r));
    public static TextView Texto(Context c, string s, float tam, Color? co = null, Typeface? t = null, GravityFlags g = GravityFlags.Start) { var v = new TextView(c) { Text = s, Gravity = g }; v.SetTextSize(global::Android.Util.ComplexUnitType.Sp, tam); v.SetTextColor(co ?? Tx); if (t != null) v.Typeface = t; v.SetLineSpacing(Dp(2), 1); v.SetIncludeFontPadding(false); return v; }
    public static LinearLayout Col(Context c, params View[] v) { var l = new LinearLayout(c) { Orientation = global::Android.Widget.Orientation.Vertical }; foreach (var x in v) l.AddView(x); return l; } public static LinearLayout Fila(Context c, params View[] v) { var l = new LinearLayout(c) { Orientation = global::Android.Widget.Orientation.Horizontal }; l.SetGravity(GravityFlags.CenterVertical); foreach (var x in v) l.AddView(x); return l; }
    public static T Pon<T>(T v, int w = -1, int h = -2, float peso = 0, float iz = 0, float ar = 0, float de = 0, float ab = 0) where T : View { v.LayoutParameters = new LinearLayout.LayoutParams(w, h, peso) { LeftMargin = Dp(iz), TopMargin = Dp(ar), RightMargin = Dp(de), BottomMargin = Dp(ab) }; return v; }
    public static LinearLayout Carton(Context c, params View[] v) { var l = Col(c, v); l.Background = Caja(Carta, 22); l.SetPadding(Dp(18), Dp(6), Dp(18), Dp(6)); return Pon(l, ar: 10); } public static TextView Rotulo(Context c, string s) { var t = Texto(c, s, 19, Tx, Fuerte); return Pon(t, iz: 4, ar: 28, ab: 2); } public static TextView Nota(Context c, string s) => Pon(Texto(c, s, 13.5f, Tx2), iz: 4, ar: 6);
    public static View Raya(Context c) { var v = new View(c); v.SetBackgroundColor(Linea); return Pon(v, h: Math.Max(1, Dp(0.75f))); }
    public static TextView Boton(Context c, string s, Action a, bool lleno = true) { var t = Texto(c, s, 15, lleno ? new Color(18, 17, 26) : Tx, Fuerte, GravityFlags.Center); t.Background = Tacto(lleno ? Viva : Carta2, 26); t.SetPadding(Dp(20), Dp(13), Dp(20), Dp(13)); t.Clickable = t.Focusable = true; t.SetMinHeight(Dp(48)); t.Click += (_, _) => a(); return t; }
    /// Una linea con titulo, explicacion y algo a la derecha.
    public static LinearLayout Linea_(Context c, string ti, string ex, View? der, Action? toca = null) { var t = Texto(c, ti, 16, Tx, Medio); var iz = Col(c, t); if (ex != "") iz.AddView(Pon(Texto(c, ex, 13.5f, Tx2), ar: 4)); var f = Fila(c, Pon(iz, 0, -2, 1)); if (der != null) f.AddView(Pon(der, -2, -2, 0, 14)); f.SetPadding(0, Dp(13), 0, Dp(13)); if (toca != null) { f.Clickable = true; f.Click += (_, _) => toca(); } return f; }
#pragma warning disable CA1422
    public static Switch Llave(Context c, bool si, Action<bool> a, string que) { var s = new Switch(c) { Checked = si, ContentDescription = que }; var es = new[] { new[] { global::Android.Resource.Attribute.StateChecked }, Array.Empty<int>() }; s.ThumbTintList = new ColorStateList(es, new int[] { Color.White, new Color(200, 198, 210) }); s.TrackTintList = new ColorStateList(es, new int[] { Viva, new Color(96, 93, 112) }); s.CheckedChange += (_, e) => a(e.IsChecked); return s; }
#pragma warning restore CA1422
    public static LinearLayout Interruptor(Context c, string ti, string ex, bool si, Action<bool> a) { var s = Llave(c, si, a, ti); return Linea_(c, ti, ex, s, () => s.Toggle()); }
    public static LinearLayout Barra(Context c, string ti, float v, Action<float> a, Func<float, string>? dice = null) { var n = Texto(c, dice?.Invoke(v) ?? "", 14, Tx2); var b = new SeekBar(c) { Max = 100, Progress = (int)(v * 100), ContentDescription = ti }; b.ProgressTintList = b.ThumbTintList = ColorStateList.ValueOf(Viva); b.ProgressBackgroundTintList = ColorStateList.ValueOf(new Color(120, 117, 140)); b.ProgressChanged += (_, e) => { if (e.FromUser) { a(e.Progress / 100f); if (dice != null) n.Text = dice(e.Progress / 100f); } }; var l = Col(c, Fila(c, Pon(Texto(c, ti, 16, Tx, Medio), 0, -2, 1), n), Pon(b, -1, Dp(36), ar: 4)); b.SetPadding(Dp(8), 0, Dp(8), 0); l.SetPadding(0, Dp(12), 0, Dp(4)); return l; }
    /// Varias opciones y una elegida. Pasan a otro renglon si no caben.
    public static View Fichas(Context c, IList<string> op, int cual, Action<int> a) { var g = new Flujo(c); var l = new List<TextView>(); void Ve(int k) { for (int i = 0; i < l.Count; i++) { bool si = i == k; l[i].Background = Tacto(si ? Viva : Carta2, 20); l[i].SetTextColor(si ? new Color(18, 17, 26) : Tx); l[i].Selected = si; } } for (int i = 0; i < op.Count; i++) { int k = i; var t = Texto(c, op[i], 14.5f, Tx, Medio, GravityFlags.Center); t.SetPadding(Dp(15), Dp(11), Dp(15), Dp(11)); t.Clickable = t.Focusable = true; t.Click += (_, _) => { Ve(k); a(k); }; l.Add(t); g.AddView(t); } Ve(cual); return Pon(g, ar: 8, ab: 8); }
}
/// Desde Android 15 la app llega hasta arriba del todo: esto tapa lo que, al bajar, pasaria por detras de la hora y los iconos. Donde el telefono ya deja ese sitio libre, mide 0.
sealed class Velo : View
{
    readonly Paint p = new(); int arr; public Velo(Context c) : base(c) { } public void Pon(int a) { if (a == arr) return; arr = a; RequestLayout(); Invalidate(); }
    protected override void OnMeasure(int w, int h) => SetMeasuredDimension(MeasureSpec.GetSize(w), arr > 0 ? arr + Piel.Dp(12) : 0);
    protected override void OnDraw(Canvas cv) { if (arr <= 0) return; p.SetShader(null); p.Color = Piel.Fondo; cv.DrawRect(0, 0, Width, arr, p); using var g = new LinearGradient(0, arr, 0, Height, new[] { Piel.Fondo.ToArgb(), new Color(20, 19, 25, 0).ToArgb() }, null, Shader.TileMode.Clamp!); p.SetShader(g); cv.DrawRect(0, arr, Width, Height, p); }
}
/// Reparte a sus hijos en renglones.
sealed class Flujo : ViewGroup
{
    public Flujo(Context c) : base(c) { } readonly int m = Piel.Dp(8); int Coloca(int an, bool pon) { int x = 0, y = 0, al = 0; for (int i = 0; i < ChildCount; i++) { var v = GetChildAt(i)!; int w = Math.Min(v.MeasuredWidth, an); if (x > 0 && x + w > an) { x = 0; y += al + m; al = 0; } if (pon) v.Layout(x, y, x + w, y + v.MeasuredHeight); x += w + m; al = Math.Max(al, v.MeasuredHeight); } return y + al; }
    protected override void OnMeasure(int w, int h) { int an = MeasureSpec.GetSize(w); MeasureChildren(MeasureSpec.MakeMeasureSpec(an, MeasureSpecMode.AtMost), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified)); SetMeasuredDimension(an, Coloca(an, false)); } protected override void OnLayout(bool c, int l, int t, int r, int b) => Coloca(r - l, true);
}
/// Un icono de los de Iconos, para los botones de la app.
sealed class Dibujito : View { readonly char c; public Color Co; readonly Paint p = new(PaintFlags.AntiAlias); Path? q; float de; public Dibujito(Context x, char c, Color co) : base(x) { this.c = c; Co = co; } protected override void OnDraw(Canvas cv) { base.OnDraw(cv); float l = Math.Min(Width, Height); if (q == null || de != l) { q = new Path(); Iconos.Traza(c, q, l); de = l; } p.Color = Co; cv.Save(); cv.Translate(Width / 2f, Height / 2f); cv.DrawPath(q, p); cv.Restore(); } }
