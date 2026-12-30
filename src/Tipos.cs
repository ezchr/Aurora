using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// Letras como mapas de distancia: cada una se calcula una vez, aparte, y queda nitida a cualquier tamano, girada, en perspectiva o borrosa a proposito.
public sealed class Tipos : IDisposable
{
    public const float Em = 176, Borde = 20; const int AW = 4096, AH = 6144; /* 16 bits: de muy cerca, con 8 se ven escalones en las diagonales */
    /// Caja en unidades de letra (1 = tamano de la fuente) desde el origen en la linea base, y su sitio en la lamina.
    public sealed class Glifo { public float X0, Y0, X1, Y1, U0, V0, U1, V1; public bool Listo, Vacio; public int W, H; internal ushort[] D; public Vector2[] Pts; /* puntos de dentro de la letra, para hacerla de polvo */ public Vector2 Centro; public float Hondo; /* donde cabe el circulo mas grande, y su radio */ }
    public sealed class Medida { public float[] X; public float Ancho; public string S; }

    readonly ID3D11DeviceContext ctx; readonly ID3D11Texture2D tex; public readonly ID3D11ShaderResourceView Vista; readonly Dictionary<(string, char), Glifo> g = new(); readonly BlockingCollection<(string F, char C, Glifo G)> pide = new(); readonly ConcurrentQueue<Glifo> hechos = new(); readonly Dictionary<(string, string), Medida> medidas = new(); readonly Dibujo d; int px = 2, py = 2, fila; public int Van;
    static readonly Lazy<Dictionary<string, FontFamily>> familias = new(() => { var r = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase); foreach (var f in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fuentes"), "*.ttf")) try { var c = new PrivateFontCollection(); c.AddFontFile(f); guarda.Add(c); r[c.Families[0].Name] = c.Families[0]; } catch (Exception e) { Diario.Apuntar("fuente " + Path.GetFileName(f), e); } return r; }); static readonly List<PrivateFontCollection> guarda = new();

    public Tipos(Luz l, Dibujo d)
    {
        this.d = d; ctx = l.Ctx; tex = l.Dev.CreateTexture2D(new Texture2DDescription(Format.R16_UNorm, AW, AH, 1, 1, BindFlags.ShaderResource)); Vista = l.Dev.CreateShaderResourceView(tex);
        for (int i = 0; i < 2; i++) new Thread(() => { try { foreach (var (f, c, q) in pide.GetConsumingEnumerable()) { try { Hacer(f, c, q); } catch (Exception e) { q.Vacio = true; Diario.Apuntar("letra " + (int)c, e); } hechos.Enqueue(q); } } catch (ObjectDisposedException) { } }) { IsBackground = true, Name = "letras", Priority = ThreadPriority.BelowNormal }.Start();
    }
    public bool Faltan => pide.Count > 0 || !hechos.IsEmpty; public Glifo Dame(string f, char c) { if (g.TryGetValue((f, c), out var q)) return q; q = new Glifo(); g[(f, c)] = q; if (char.IsWhiteSpace(c)) { q.Listo = q.Vacio = true; return q; } pide.Add((f, c, q)); return q; }
    public void Pedir(string f, string s) { foreach (char c in s) Dame(f, c); }

    /// Pone en la lamina las que ya se calcularon. Unas pocas por cuadro, para no dar tirones.
    public unsafe void Subir(int max = 14)
    {
        while (max-- > 0 && hechos.TryDequeue(out var q))
        {
            if (q.Vacio) { q.Listo = true; continue; } if (px + q.W + 2 > AW) { px = 2; py += fila + 2; fila = 0; } if (py + q.H + 2 > AH) { px = py = 2; fila = 0; foreach (var x in g.Values) if (x.D == null) x.Listo = false; g.Clear(); medidas.Clear(); } // llena: se empieza otra vez
            fixed (ushort* p = q.D) ctx.UpdateSubresource(tex, 0, new Vortice.Mathematics.Box(px, py, 0, px + q.W, py + q.H, 1), (nint)p, (uint)q.W * 2, 0); q.U0 = px / (float)AW; q.V0 = py / (float)AH; q.U1 = (px + q.W) / (float)AW; q.V1 = (py + q.H) / (float)AH; px += q.W + 2; fila = Math.Max(fila, q.H); q.D = null; q.Listo = true; Van++;
        }
    }
    // Letra a letra y par a par: midiendo la palabra entera, las fuentes que enlazan letras las juntan en un solo dibujo y las posiciones no valen.
    readonly Dictionary<(string, char), float> pasos = new(); readonly Dictionary<(string, char, char), float> pares = new(); float Mide(string f, string s) { using var l = f == "Archivo Black" ? d.Suelta(s, "Archivo", Em, 900) : f == "Segoe UI Semibold" ? d.Suelta(s, "Segoe UI", Em, 600) : d.Suelta(s, f, Em, 400); /* para Windows es la negra de la familia Archivo */ return l.Metrics.WidthIncludingTrailingWhitespace / Em; }
    float Paso(string f, char c) => pasos.TryGetValue((f, c), out float v) ? v : pasos[(f, c)] = Mide(f, c.ToString()); float Par(string f, char a, char b) => pares.TryGetValue((f, a, b), out float v) ? v : pares[(f, a, b)] = a == 'f' && "fijlbhkt".Contains(b) ? 0.015f : Math.Clamp(Mide(f, a.ToString() + b) - Paso(f, a) - Paso(f, b), -0.14f, 0.04f);
    /// Donde empieza cada letra de una palabra, con el ajuste entre pares que trae la fuente.
    public Medida Medir(string f, string s)
    {
        if (medidas.TryGetValue((f, s), out var m)) return m; if (medidas.Count > 1500) medidas.Clear(); m = new Medida { S = s, X = new float[s.Length] }; float x = 0; for (int i = 0; i < s.Length; i++) { m.X[i] = x; x += Paso(f, s[i]); if (i + 1 < s.Length) x += Par(f, s[i], s[i + 1]); } m.Ancho = x; return medidas[(f, s)] = m;
    }

    static FontFamily Familia(string f, char c)
    {   // Lo que la fuente no trae (japones, coreano, ruso) sale con la mas gruesa que tenga Windows.
        string otra = c >= 0x3040 && c <= 0x30FF || c >= 0x4E00 && c <= 0x9FFF ? "Yu Gothic UI" : c >= 0xAC00 && c <= 0xD7AF ? "Malgun Gothic" : c >= 0x0250 ? "Segoe UI Black" : null; if (otra != null) try { return new FontFamily(otra); } catch (ArgumentException) { return FontFamily.GenericSansSerif; } if (familias.Value.TryGetValue(f, out var x)) return x; try { return new FontFamily(f); } catch (ArgumentException) { return FontFamily.GenericSansSerif; }
    }
    static void Hacer(string f, char c, Glifo q)
    {
        FontFamily fa; lock (guarda) fa = Familia(f, c); var es = fa.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold; if (fa.Name is "Yu Gothic UI" or "Malgun Gothic") es = FontStyle.Bold; using var p = new GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding); float sube = fa.GetCellAscent(es) * Em / fa.GetEmHeight(es); p.AddString(c.ToString(), fa, (int)es, Em, new PointF(0, -sube), StringFormat.GenericTypographic); var r = p.GetBounds(); if (r.Width < 0.5f || r.Height < 0.5f) { q.Vacio = true; return; }
        int x0 = (int)MathF.Floor(r.X - Borde - 1), y0 = (int)MathF.Floor(r.Y - Borde - 1), W = (int)MathF.Ceiling(r.Right + Borde + 1) - x0, H = (int)MathF.Ceiling(r.Bottom + Borde + 1) - y0; if (W > 900 || H > 900) { q.Vacio = true; return; } using var b = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb); using (var gr = Graphics.FromImage(b)) { gr.SmoothingMode = SmoothingMode.AntiAlias; gr.PixelOffsetMode = PixelOffsetMode.HighQuality; gr.TranslateTransform(-x0, -y0); gr.FillPath(Brushes.White, p); }
        var fu = new float[W * H]; var de = new float[W * H]; var bd = b.LockBits(new Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb); unsafe { for (int y = 0; y < H; y++) { byte* s = (byte*)bd.Scan0 + y * bd.Stride; for (int x = 0; x < W; x++) { float a = s[x * 4 + 3] / 255f; int i = y * W + x; fu[i] = a >= 1 ? 0 : a <= 0 ? 1e12f : MathF.Pow(Math.Max(0, 0.5f - a), 2); de[i] = a <= 0 ? 0 : a >= 1 ? 1e12f : MathF.Pow(Math.Max(0, a - 0.5f), 2); } } } b.UnlockBits(bd);
        Distancia(fu, W, H); Distancia(de, W, H); int ho = 0; for (int i = 1; i < de.Length; i++) if (de[i] > de[ho]) ho = i; q.Centro = new((x0 + ho % W + 0.5f) / Em, (y0 + ho / W + 0.5f) / Em); q.Hondo = MathF.Sqrt(de[ho]) / Em; var o = new ushort[W * H]; for (int i = 0; i < o.Length; i++) o[i] = (ushort)Math.Clamp(65535 * (0.5f - (MathF.Sqrt(fu[i]) - MathF.Sqrt(de[i])) / (2 * Borde)), 0, 65535); var de0 = new Random(c * 31 + f.Length); var pu = new List<Vector2>(); for (int i = 0; i < 40000 && pu.Count < 420; i++) { int x = de0.Next(W), y = de0.Next(H); if (o[y * W + x] > 34900) pu.Add(new((x0 + x) / Em, (y0 + y) / Em)); } q.Pts = pu.ToArray(); q.W = W; q.H = H; q.D = o; q.X0 = x0 / Em; q.Y0 = y0 / Em; q.X1 = (x0 + W) / Em; q.Y1 = (y0 + H) / Em;
    }
    /// Distancia al borde de cada punto, exacta, en dos pasadas (Felzenszwalb y Huttenlocher).
    static void Distancia(float[] m, int W, int H)
    {
        int n = Math.Max(W, H); var f = new float[n]; var v = new int[n]; var z = new float[n + 1];
        void Una(int k, Func<int, int> en) { for (int i = 0; i < k; i++) f[i] = m[en(i)]; int j = 0; v[0] = 0; z[0] = -1e20f; z[1] = 1e20f; for (int q = 1; q < k; q++) { float s; while (true) { int r = v[j]; s = (f[q] - f[r] + q * (float)q - r * (float)r) / (2 * (q - r)); if (s > z[j] || j == 0) break; j--; } if (s <= z[j]) { v[j] = q; z[j + 1] = 1e20f; } else { j++; v[j] = q; z[j] = s; z[j + 1] = 1e20f; } } j = 0; for (int q = 0; q < k; q++) { while (z[j + 1] < q) j++; int r = v[j]; m[en(q)] = (q - r) * (float)(q - r) + f[r]; } }
        for (int x = 0; x < W; x++) { int c = x; Una(H, i => i * W + c); } for (int y = 0; y < H; y++) { int c = y * W; Una(W, i => c + i); }
    }
    public void Dispose() { pide.CompleteAdding(); Vista.Dispose(); tex.Dispose(); }
}
