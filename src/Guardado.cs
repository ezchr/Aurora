using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Aureola;

enum Trazos : byte { Caja, Marco, Punto, Aro, Linea, Mancha, Poligono, Texto, Foto, Recorta, FinRecorte }

/// Una orden de dibujo apuntada, con todo lo que hace falta para repetirla igual.
struct Orden_
{
    public Trazos K; public bool Cierra; public int Co; public float X, Y, W, H, R, G, A; public Matrix3x2 T; public object O; public Vector2[] P;
    public readonly bool Igual(in Orden_ b) => K == b.K && Co == b.Co && X == b.X && Y == b.Y && W == b.W && H == b.H && R == b.R && G == b.G && A == b.A && Cierra == b.Cierra && ReferenceEquals(O, b.O) && T == b.T && (ReferenceEquals(P, b.P) || P != null && b.P != null && P.AsSpan().SequenceEqual(b.P));
    /// Lo que cuesta repetirla, a ojo.
    public readonly int Peso => K switch { Trazos.Texto => G > 0 ? 5 : 1, Trazos.Linea or Trazos.Mancha or Trazos.Poligono => 3, _ => 1 };
    /// El rectangulo de la pantalla que puede tocar, con un poco de margen.
    public readonly RectangleF Donde()
    {
        float x0, y0, x1, y1; switch (K)
        {
            case Trazos.Punto: case Trazos.Aro: { float r = R + G; x0 = X - r; x1 = X + r; y0 = Y - r; y1 = Y + r; break; }
            case Trazos.Linea: case Trazos.Mancha: case Trazos.Poligono: x0 = y0 = 1e9f; x1 = y1 = -1e9f; foreach (var p in P) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); } { float g = G + 2; x0 -= g; y0 -= g; x1 += g; y1 += g; } break;
            case Trazos.Texto: { var l = (IDWriteTextLayout)O; var o = l.OverhangMetrics; float s = G > 0 ? 5 : 0; x0 = X - Math.Max(0, o.Left) - 2 - s; y0 = Y - Math.Max(0, o.Top) - 1 - s; x1 = X + l.MaxWidth + Math.Max(-l.MaxWidth, o.Right) + 2 + s; y1 = Y + l.MaxHeight + Math.Max(-l.MaxHeight, o.Bottom) + 1 + s; if (-o.Left > 0) x0 = X - o.Left - 2 - s; break; }
            default: x0 = X - G; y0 = Y - G; x1 = X + W + G; y1 = Y + H + G; break;
        }
        float a = 1e9f, b = 1e9f, c = -1e9f, d = -1e9f; foreach (var q in new[] { new Vector2(x0, y0), new(x1, y0), new(x0, y1), new(x1, y1) }) { var p = Vector2.Transform(q, T); a = Math.Min(a, p.X); b = Math.Min(b, p.Y); c = Math.Max(c, p.X); d = Math.Max(d, p.Y); } return RectangleF.FromLTRB(a - 1.5f, b - 1.5f, c + 1.5f, d + 1.5f);
    }
}

/// Lo que no cambia de un cuadro a otro (textos, sombras, botones) se dibuja una vez en una imagen y luego solo se pega.
/// Se apuntan las ordenes de cada cuadro y se comparan con las del anterior: las que llevan mas de un segundo iguales se juntan por tandas seguidas, asi el orden no cambia y el resultado tampoco.
public sealed class Guardado : IDisposable
{
    const int Asienta = 44; /* cuadros iguales antes de guardarla: mas de un segundo, para que el minutero no entre y salga */
    sealed class Tanda { public int De, A, X, Y; public ID2D1Bitmap1 B; }
    internal Orden_[] Va = new Orden_[256]; Orden_[] antes = new Orden_[256]; int[] edad = new int[256], edad0 = new int[256]; internal int N; int n0; readonly List<Tanda> tandas = new(); public int Pegadas, Sueltas; public static bool Apagado; /* solo pruebas */
    internal ref Orden_ Otra() { if (N == Va.Length) { Array.Resize(ref Va, N * 2); Array.Resize(ref edad, N * 2); } return ref Va[N++]; }
    public void Soltar() { foreach (var t in tandas) t.B.Dispose(); tandas.Clear(); n0 = 0; } public void Dispose() => Soltar();

    internal void Pintar(Dibujo d, ID2D1Bitmap1 destino, bool borrar)
    {
        for (int i = 0; i < N; i++) edad[i] = i < n0 && Va[i].Igual(antes[i]) ? Math.Min(edad0[i] + 1, 1 << 20) : 0; if (Apagado) Array.Clear(edad, 0, N);
        for (int q = tandas.Count - 1; q >= 0; q--) { var t = tandas[q]; bool vale = t.A <= N; for (int i = t.De; vale && i < t.A; i++) vale = edad[i] > 0; if (!vale) { t.B.Dispose(); tandas.RemoveAt(q); } }
        // Tandas nuevas, pocas por cuadro para no dar tirones.
        int hechas = 0, hondo = 0; for (int i = 0; i < N && hechas < 3;)
        {
            if (Va[i].K == Trazos.Recorta) { hondo++; i++; continue; } if (Va[i].K == Trazos.FinRecorte) { hondo--; i++; continue; } int ya = Dentro(i); if (ya >= 0) { i = tandas[ya].A; continue; } if (hondo > 0 || edad[i] < Asienta) { i++; continue; }
            int de = i, peso = 0; var r = RectangleF.Empty; float suma = 0; while (i < N && edad[i] >= Asienta && Va[i].K < Trazos.Recorta && Dentro(i) < 0) { var x = Va[i].Donde(); var u = r.IsEmpty ? x : RectangleF.Union(r, x); float s = suma + x.Width * x.Height; if (!r.IsEmpty && u.Width * u.Height > 1.6f * s + 30000) break; /* juntarlas dejaria mucho hueco vacio */ r = u; suma = s; peso += Va[i].Peso; i++; }
            if (i == de) { i++; continue; } if (peso < 4) { for (int j = de; j < i; j++) edad[j] = Asienta - 200; continue; } var li = destino.PixelSize; int x0 = Math.Max(0, (int)MathF.Floor(r.Left)), y0 = Math.Max(0, (int)MathF.Floor(r.Top)), x1 = Math.Min((int)li.Width, (int)MathF.Ceiling(r.Right)), y1 = Math.Min((int)li.Height, (int)MathF.Ceiling(r.Bottom)); if (x1 <= x0 || y1 <= y0) continue;
            var b = d.Lamina(x1 - x0, y1 - y0); d.Dc.Target = b; d.Dc.BeginDraw(); d.Dc.Transform = Matrix3x2.Identity; d.Dc.Clear(new Color4(0, 0, 0, 0)); var mu = Matrix3x2.CreateTranslation(-x0, -y0); for (int j = de; j < i; j++) d.Haz(Va[j], mu); d.Dc.EndDraw(); d.Dc.Target = null; tandas.Add(new Tanda { De = de, A = i, X = x0, Y = y0, B = b }); hechas++;
        }
        d.Dc.Target = destino; d.Dc.BeginDraw(); d.Dc.Transform = Matrix3x2.Identity; if (borrar) d.Dc.Clear(new Color4(0, 0, 0, 0)); Pegadas = Sueltas = 0; Matrix3x2? nada = null;
        for (int i = 0; i < N;) { int q = Dentro(i); if (q >= 0) { var t = tandas[q]; d.Dc.Transform = Matrix3x2.Identity; var s = t.B.PixelSize; d.Dc.DrawBitmap(t.B, new Vortice.RawRectF(t.X, t.Y, t.X + s.Width, t.Y + s.Height), 1, Vortice.Direct2D1.InterpolationMode.NearestNeighbor, null, null); Pegadas += t.A - t.De; i = t.A; } else { d.Haz(Va[i], nada); Sueltas++; i++; } }
        d.Dc.EndDraw(); d.Dc.Target = null; (antes, Va) = (Va, antes); (edad0, edad) = (edad, edad0); n0 = N; N = 0; if (Va.Length < antes.Length) { Va = new Orden_[antes.Length]; edad = new int[antes.Length]; }
    }
    int Dentro(int i) { for (int q = 0; q < tandas.Count; q++) if (tandas[q].De == i) return q; return -1; }
}
