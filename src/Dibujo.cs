using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

using PixelFormat = Vortice.DCommon.PixelFormat;

namespace Aureola;

/// Lo minimo para dibujar texto, formas e imagenes encima de Direct3D.
public sealed class Dibujo : IDisposable
{
    public readonly ID2D1DeviceContext Dc; readonly ID2D1Factory1 fab; readonly ID2D1Device dev; readonly IDWriteFactory5 dw; readonly IDWriteFontCollection propias; readonly ID2D1SolidColorBrush b; readonly Dictionary<(int, int, int), IDWriteTextFormat> formatos = new(); readonly Dictionary<(string, int, int, int, int, int), IDWriteTextLayout> cajas = new();
    /// La letra de un traje: se usa en los titulos, o en todo, mientras este puesta.
    string letra; float letraK = 1; bool letraTodo, letraMayus; readonly Dictionary<(string, int, int, int, int, string), IDWriteTextLayout> trajes = new(); readonly Dictionary<(int, int, string), IDWriteTextFormat> formatosT = new(); public void Vestir(string fuente = null, float k = 1, bool todo = false, bool mayus = false) { letra = fuente; letraK = k; letraTodo = todo; letraMayus = mayus; }
    IDWriteTextLayout Trajeada(string s, float w, float h, float tam, int ali)
    {
        if (letraMayus) s = s.ToUpper(System.Globalization.CultureInfo.CurrentCulture); tam *= letraK; var k = (s, (int)w, (int)h, (int)(tam * 4), ali, letra); if (trajes.TryGetValue(k, out var l)) return l; if (trajes.Count > 160) { foreach (var v in trajes.Values) v.Dispose(); trajes.Clear(); }
        var kf = ((int)(tam * 4), ali, letra); if (!formatosT.TryGetValue(kf, out var f)) { bool mia = propias != null && propias.FindFamilyName(letra, out _); f = dw.CreateTextFormat(letra, mia ? propias : null, FontWeight.Normal, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, tam, "es"); f.WordWrapping = WordWrapping.NoWrap; f.ParagraphAlignment = ParagraphAlignment.Center; f.TextAlignment = ali == 0 ? TextAlignment.Leading : ali == 1 ? TextAlignment.Center : TextAlignment.Trailing; f.SetTrimming(new Trimming { Granularity = TrimmingGranularity.Character }, dw.CreateEllipsisTrimmingSign(f)); formatosT[kf] = f; } return trajes[k] = dw.CreateTextLayout(s, f, w, h);
    }
    IDWriteTextLayout Caja(string s, float w, float h, float tam, int peso, int ali) { if (letra != null && (letraTodo || peso >= 600)) return Trajeada(s, w, h, tam, ali); var k = (s, (int)w, (int)h, (int)(tam * 4), peso, ali); if (cajas.TryGetValue(k, out var l)) return l; if (cajas.Count > 160) { foreach (var v in cajas.Values) v.Dispose(); cajas.Clear(); } return cajas[k] = dw.CreateTextLayout(s, Formato(tam, peso, ali), w, h); }
    public Dibujo(ID3D11Device d3d)
    {
        fab = D2D1.D2D1CreateFactory<ID2D1Factory1>(Vortice.Direct2D1.FactoryType.MultiThreaded); using var dx = d3d.QueryInterface<IDXGIDevice>(); dev = fab.CreateDevice(dx); Dc = dev.CreateDeviceContext(DeviceContextOptions.None);
        dw = DWrite.DWriteCreateFactory<IDWriteFactory5>();
        try { string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "fuentes"); using var cj = dw.CreateFontSetBuilder(); foreach (var f in System.IO.Directory.GetFiles(dir, "*.ttf")) { using var ff = dw.CreateFontFileReference(f); cj.AddFontFile(ff); } using var fs = cj.CreateFontSet(); propias = dw.CreateFontCollectionFromFontSet(fs); } catch (Exception e) { Diario.Apuntar("fuentes", e); }
        b = Dc.CreateSolidColorBrush(new Color4(1, 1, 1, 1)); Dc.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
    }
    static readonly PixelFormat Pf = new(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
    public ID2D1Bitmap1 Destino(IDXGISurface s) => Dc.CreateBitmapFromDxgiSurface(s, new BitmapProperties1(Pf, 96, 96, BitmapOptions.Target | BitmapOptions.CannotDraw));
    public ID2D1Bitmap1 Leible(IDXGISurface s) => Dc.CreateBitmapFromDxgiSurface(s, new BitmapProperties1(Pf, 96, 96, BitmapOptions.None));
    /// Sombra de una figura recortada: su propia silueta, en negro.
    public void Silueta(ID2D1Bitmap1 f, float w, float h, float g) { foreach (var (x, y, a) in new[] { (0f, 0f, 0.20f), (g * 0.5f, g * 0.6f, 0.10f), (-g * 0.5f, g * 0.6f, 0.10f), (0f, g * 1.2f, 0.09f) }) { Dc.AntialiasMode = AntialiasMode.Aliased; Dc.FillOpacityMask(f, Tinta(System.Drawing.Color.Black, a), new Vortice.RawRectF(-w / 2 + x, -h / 2 + y, w / 2 + x, h / 2 + y), new Vortice.RawRectF(0, 0, w, h)); Dc.AntialiasMode = AntialiasMode.PerPrimitive; } }
    public void Empezar(ID2D1Bitmap1 d, float escala = 1, bool borrar = true) { Dc.Target = d; Dc.BeginDraw(); this.escala = escala; corr = default; Dc.Transform = Matrix3x2.CreateScale(escala); if (borrar) Dc.Clear(new Color4(0, 0, 0, 0)); }
    public void Acabar() { Dc.EndDraw(); Dc.Target = null; }
    public ID2D1Brush Tinta(System.Drawing.Color c, float a = 1) { b.Color = new Color4(c.R / 255f, c.G / 255f, c.B / 255f, Math.Clamp(a, 0, 1)); return b; }

    IDWriteTextFormat Formato(float tam, int peso, int ali)
    {
        var k = ((int)(tam * 4), peso, ali); if (formatos.TryGetValue(k, out var f)) return f;
        f = dw.CreateTextFormat(tam >= 20 ? "Segoe UI Variable Display" : "Segoe UI Variable Text", (FontWeight)peso, Vortice.DirectWrite.FontStyle.Normal, tam); f.WordWrapping = WordWrapping.NoWrap; f.ParagraphAlignment = ParagraphAlignment.Center;
        f.TextAlignment = ali == 0 ? TextAlignment.Leading : ali == 1 ? TextAlignment.Center : TextAlignment.Trailing; f.SetTrimming(new Trimming { Granularity = TrimmingGranularity.Character }, dw.CreateEllipsisTrimmingSign(f)); return formatos[k] = f;
    }
    public static bool Vigila; public static readonly HashSet<string> Cortados = new(); /* pruebas: los textos que no caben donde se ponen */
    public float Ancho(string s, float tam, int peso) { var l = Caja(s, 9999, 200, tam, peso, 0); return l.Metrics.WidthIncludingTrailingWhitespace; }
    public void Texto(string s, float x, float y, float w, float h, float tam, int peso, int ali, System.Drawing.Color c, float a = 1, float sombra = 0)
    {
        if (string.IsNullOrEmpty(s) || a <= 0.003f) return; if (Vigila && Ancho(s, tam, peso) > w + 0.5f) lock (Cortados) if (Cortados.Count < 300) Cortados.Add($"{s} [{(int)w}]"); /* antes de pedir la caja: medir puede vaciar las guardadas */ var l = Caja(s, w, h, tam, peso, ali);
        if (sombra > 0) foreach (var (dx, dy, k) in Sombra) Dc.DrawTextLayout(new Vector2(x + dx, y + dy), l, Tinta(System.Drawing.Color.Black, a * sombra * k));
        Dc.DrawTextLayout(new Vector2(x, y), l, Tinta(c, a));
    }
    /// Texto suelto para animar: con su fuente, cursiva y espacio entre letras. Se guarda ya medido.
    readonly Dictionary<(string, string, int, int, bool, int), IDWriteTextLayout> capas = new();
    public IDWriteTextLayout Capa(string s, string fuente, float tam, int peso, bool curs, float aire)
    {
        var k = (s, fuente, (int)(tam * 4), peso, curs, (int)(aire * 4)); if (capas.TryGetValue(k, out var l)) return l; if (capas.Count > 400) { foreach (var v in capas.Values) v.Dispose(); capas.Clear(); }
        bool mia = propias != null && propias.FindFamilyName(fuente, out _); using var f = dw.CreateTextFormat(fuente, mia ? propias : null, (FontWeight)peso, curs ? Vortice.DirectWrite.FontStyle.Italic : Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, tam, "es"); f.WordWrapping = WordWrapping.NoWrap; l = dw.CreateTextLayout(s, f, 4000, 1000);
        if (aire != 0) { using var l1 = l.QueryInterface<IDWriteTextLayout1>(); l1.SetCharacterSpacing(0, aire, 0, new TextRange(0, (uint)s.Length)); } return capas[k] = l;
    }
    /// Un texto medido y no guardado; lo suelta quien lo pide.
    public IDWriteTextLayout Suelta(string s, string fuente, float tam, int peso) { bool mia = propias != null && propias.FindFamilyName(fuente, out _); using var f = dw.CreateTextFormat(fuente, mia ? propias : null, (FontWeight)peso, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, tam, "es"); f.WordWrapping = WordWrapping.NoWrap; return dw.CreateTextLayout(s, f, 4000, 1000); }
    float escala = 1; Vector2 corr; public void Correr(float x, float y) { corr = new(x, y); Recto(); } public void Girar(float x, float y, float sx, float sy, float g) => Dc.Transform = Matrix3x2.CreateScale(sx, sy) * Matrix3x2.CreateRotation(g) * Matrix3x2.CreateTranslation(x + corr.X, y + corr.Y) * Matrix3x2.CreateScale(escala); public void Recto() => Dc.Transform = Matrix3x2.CreateTranslation(corr) * Matrix3x2.CreateScale(escala);
    /// Linea por puntos, abierta o cerrada. Los angulos de Arco salen de arriba y van como el reloj.
    public void Trazo(Vector2[] p, bool cierra, System.Drawing.Color c, float a, float w) { if (p.Length < 2) return; using var g = fab.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(p[0], FigureBegin.Hollow); s.AddLines(p[1..]); s.EndFigure(cierra ? FigureEnd.Closed : FigureEnd.Open); s.Close(); } redonda ??= fab.CreateStrokeStyle(new StrokeStyleProperties { StartCap = CapStyle.Round, EndCap = CapStyle.Round, LineJoin = LineJoin.Round }); Dc.DrawGeometry(g, Tinta(c, a), w, redonda); }
    ID2D1StrokeStyle redonda;
    public void Aro(float x, float y, float r, System.Drawing.Color c, float a, float w) => Dc.DrawEllipse(new Ellipse(new Vector2(x, y), r, r), Tinta(c, a), w);
    public void Arco(float x, float y, float r, float a0, float a1, System.Drawing.Color c, float a, float w) { int n = Math.Max(2, (int)(MathF.Abs(a1 - a0) * r / 5)); var p = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { float g = a0 + (a1 - a0) * i / n; p[i] = new(x + MathF.Sin(g) * r, y - MathF.Cos(g) * r); } if (MathF.Abs(a1 - a0) > 0.005f) Trazo(p, false, c, a, w); }
    public void Mancha(System.Drawing.Color c, float a, Vector2[] p) { using var g = fab.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(p[0], FigureBegin.Filled); s.AddLines(p[1..]); s.EndFigure(FigureEnd.Closed); s.Close(); } Dc.FillGeometry(g, Tinta(c, a)); }
    static readonly (float, float, float)[] Sombra = { (0, 1, 0.34f), (1.4f, 2.2f, 0.18f), (-1.4f, 2.2f, 0.18f), (0, 4, 0.12f) };
    public void Caja(float x, float y, float w, float h, float r, System.Drawing.Color c, float a = 1) => Dc.FillRoundedRectangle(new RoundedRectangle(new RectangleF(x, y, w, h), r, r), Tinta(c, a));
    public void Marco(float x, float y, float w, float h, float r, System.Drawing.Color c, float a, float g) => Dc.DrawRoundedRectangle(new RoundedRectangle(new RectangleF(x, y, w, h), r, r), Tinta(c, a), g);
    public void Punto(float x, float y, float r, System.Drawing.Color c, float a = 1) => Dc.FillEllipse(new Ellipse(new Vector2(x, y), r, r), Tinta(c, a));
    public void Poligono(System.Drawing.Color c, float a, params Vector2[] p) { using var g = fab.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(p[0], FigureBegin.Filled); s.AddLines(p[1..]); s.EndFigure(FigureEnd.Closed); s.Close(); } Dc.FillGeometry(g, Tinta(c, a)); Dc.DrawGeometry(g, Tinta(c, a), 2.2f); }

    /// Una imagen de Windows no aguanta que dos hilos la lean a la vez: quien la lee, la aparta. Vale para todas las portadas.
    public unsafe ID2D1Bitmap1 Subir(Bitmap m) { lock (m) return Subir_(m); }
    unsafe ID2D1Bitmap1 Subir_(Bitmap m)
    {
        var d = m.LockBits(new Rectangle(0, 0, m.Width, m.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { return Dc.CreateBitmap(new SizeI(m.Width, m.Height), d.Scan0, (uint)d.Stride, new BitmapProperties1(Pf, 96, 96, BitmapOptions.None)); } finally { m.UnlockBits(d); }
    }
    public void Foto(ID2D1Bitmap1 f, float x, float y, float w, float h, float r, float a = 1)
    {
        using var p = Dc.CreateBitmapBrush(f); p.Transform = Matrix3x2.CreateScale(w / f.PixelSize.Width, h / f.PixelSize.Height) * Matrix3x2.CreateTranslation(x, y); p.Opacity = a;
        if (r > 0) Dc.FillRoundedRectangle(new RoundedRectangle(new RectangleF(x, y, w, h), r, r), p); else Dc.FillRectangle(new Vortice.RawRectF(x, y, x + w, y + h), p);
    }
    /// La portada hecha resplandor: muy desenfocada y desvanecida hacia fuera. Se calcula una vez por cancion.
    public ID2D1Bitmap1 Halo(Bitmap m)
    {
        const int N = 64; Bitmap ch; lock (m) ch = new Bitmap(m, 12, 12); using var chica = ch; using var h = new Bitmap(N, N, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, r = 0, g = 0, bl = 0, w = 0;
            for (int j = 0; j < 12; j++) for (int i = 0; i < 12; i++) { float dx = u * 1.25f - ((i + .5f) / 6 - 1), dy = v * 1.25f - ((j + .5f) / 6 - 1), k = MathF.Exp(-(dx * dx + dy * dy) * 7); var c = chica.GetPixel(i, j); r += c.R * k; g += c.G * k; bl += c.B * k; w += k; }
            float d = Math.Clamp(1 - MathF.Sqrt(u * u + v * v), 0, 1); d = d * d * (3 - 2 * d); h.SetPixel(x, y, System.Drawing.Color.FromArgb((int)(d * 255), (int)Math.Min(255, r / w * 1.15f), (int)Math.Min(255, g / w * 1.15f), (int)Math.Min(255, bl / w * 1.15f)));
        }
        return Subir(h);
    }
    public void Dispose() { foreach (var v in cajas.Values) v.Dispose(); foreach (var v in capas.Values) v.Dispose(); foreach (var v in trajes.Values) v.Dispose(); foreach (var f in formatosT.Values) f.Dispose(); propias?.Dispose(); redonda?.Dispose(); foreach (var f in formatos.Values) f.Dispose(); b.Dispose(); Dc.Dispose(); dev.Dispose(); dw.Dispose(); fab.Dispose(); }
}
