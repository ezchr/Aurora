using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Aureola;

public sealed class Sticker { public string Archivo { get; set; } = ""; public float X { get; set; } = 0.5f; public float Y { get; set; } = 0.5f; public float Tam { get; set; } = 200; public float Giro { get; set; } public bool Baila { get; set; } = true; }

/// Convierte cualquier imagen en sticker: le quita el fondo, la recorta y le pone el borde blanco.
public static unsafe class Recorte
{
    static string Modelo => Path.Combine(AppContext.BaseDirectory, "modelos", "u2netp.onnx");
    public static string Hacer(string imagen)
    {
        using var ori = new Bitmap(imagen); float k = Math.Min(1, 560f / Math.Max(ori.Width, ori.Height)); int w = Math.Max(1, (int)(ori.Width * k)), h = Math.Max(1, (int)(ori.Height * k)); using var b = new Bitmap(w, h, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(ori, new Rectangle(0, 0, w, h)); }
        var px = new byte[w * h * 4]; var r = new Rectangle(0, 0, w, h); var d = b.LockBits(r, ImageLockMode.ReadOnly, b.PixelFormat); for (int y = 0; y < h; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * w * 4, w * 4); b.UnlockBits(d); int huecos = 0; for (int i = 3; i < px.Length; i += 4) if (px[i] < 40) huecos++;
        if (huecos < w * h * 0.03 && File.Exists(Modelo)) { var m = Mascara(px, w, h); Limpiar(m, w, h); for (int i = 0; i < w * h; i++) px[i * 4 + 3] = (byte)(px[i * 4 + 3] * m[i]); } // si ya venia recortada, se respeta
        int x0 = w, x1 = -1, y0 = h, y1 = -1; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4 + 3] > 60) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); } if (x1 < 0) { x0 = y0 = 0; x1 = w - 1; y1 = h - 1; for (int i = 3; i < px.Length; i += 4) px[i] = 255; } // no encontro figura: la imagen entera
        const int M = 14, G = 8; int W = x1 - x0 + 1 + 2 * M, H = y1 - y0 + 1 + 2 * M; var sal = new byte[W * H * 4]; float A(int x, int y) { x += x0 - M; y += y0 - M; return x < 0 || y < 0 || x >= w || y >= h ? 0 : px[(y * w + x) * 4 + 3] / 255f; }
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            float a = A(x, y), bo = a; for (int j = -G; j <= G && bo < 1; j++) for (int i = -G; i <= G; i++) { float q = i * i + j * j; if (q > (G + 0.5f) * (G + 0.5f)) continue; float v = A(x + i, y + j); if (v > 0.5f) bo = Math.Max(bo, Math.Clamp(G + 0.5f - MathF.Sqrt(q), 0, 1)); }
            int s = (y * W + x) * 4, o = ((y + y0 - M) * w + x + x0 - M) * 4; for (int c = 0; c < 3; c++) sal[s + c] = (byte)(a > 0 ? px[o + c] * a + 250 * (1 - a) : 250); sal[s + 3] = (byte)(bo * 255);
        }
        string dir = Path.Combine(Ajustes.Carpeta, "stickers"), f = Path.Combine(dir, DateTime.Now.ToString("yyMMdd_HHmmss_fff") + ".png"); Directory.CreateDirectory(dir); using var fin = new Bitmap(W, H, PixelFormat.Format32bppArgb); d = fin.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, fin.PixelFormat); for (int y = 0; y < H; y++) Marshal.Copy(sal, y * W * 4, d.Scan0 + y * d.Stride, W * 4); fin.UnlockBits(d); fin.Save(f); return f;
    }
    /// Fuera las motas: solo quedan las piezas de al menos el 6 % de la mayor.
    static void Limpiar(float[] m, int w, int h)
    {
        var de = new int[w * h]; var tam = new System.Collections.Generic.List<int> { 0 }; var pila = new System.Collections.Generic.Stack<int>();
        for (int i = 0; i < m.Length; i++) { if (m[i] < 0.08f || de[i] != 0) continue; int n = tam.Count, c = 0; de[i] = n; pila.Push(i); while (pila.Count > 0) { int q = pila.Pop(), x = q % w; c++; void V(int o) { if (m[o] >= 0.08f && de[o] == 0) { de[o] = n; pila.Push(o); } } if (x > 0) V(q - 1); if (x < w - 1) V(q + 1); if (q >= w) V(q - w); if (q < w * (h - 1)) V(q + w); } tam.Add(c); }
        int ma = tam.Max(); for (int i = 0; i < m.Length; i++) if (tam[de[i]] < ma * 0.06) m[i] = 0;
    }
    static float[] Mascara(byte[] px, int w, int h)
    {
        const int N = 320; var t = new DenseTensor<float>(new[] { 1, 3, N, N }); float max = 1; for (int i = 0; i < px.Length; i++) if ((i & 3) != 3) max = Math.Max(max, px[i]); float[] me = { 0.485f, 0.456f, 0.406f }, de = { 0.229f, 0.224f, 0.225f };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int o = (Math.Min(h - 1, y * h / N) * w + Math.Min(w - 1, x * w / N)) * 4; for (int c = 0; c < 3; c++) t[0, c, y, x] = (px[o + 2 - c] / max - me[c]) / de[c]; }
        using var op = new SessionOptions { IntraOpNumThreads = 4 }; using var se = new InferenceSession(Modelo, op); using var re = se.Run(new[] { NamedOnnxValue.CreateFromTensor(se.InputMetadata.Keys.First(), t) }); var s = re.First().AsTensor<float>().ToArray(); float mi = s.Min(), ma = s.Max(); var m = new float[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float u = Math.Clamp((x + 0.5f) * N / w - 0.5f, 0, N - 1.001f), v = Math.Clamp((y + 0.5f) * N / h - 0.5f, 0, N - 1.001f); int a = (int)u, b = (int)v; float fu = u - a, fv = v - b, q = (s[b * N + a] * (1 - fu) + s[b * N + a + 1] * fu) * (1 - fv) + (s[(b + 1) * N + a] * (1 - fu) + s[(b + 1) * N + a + 1] * fu) * fv; q = (q - mi) / Math.Max(1e-5f, ma - mi); q = Math.Clamp((q - 0.32f) / 0.36f, 0, 1); m[y * w + x] = q * q * (3 - 2 * q); } return m;
    }
}
