using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Aureola;

/// Lo ultimo que sono, en una cinta que da la vuelta. La llena quien oye la musica; la lee quien reconoce las voces.
public sealed class Cinta
{
    public readonly int Hz; readonly float[] l, r; long van; readonly object k = new(); public Cinta(int hz, double seg = 18) { Hz = hz; l = new float[(int)(hz * seg)]; r = new float[l.Length]; }
    public long Van { get { lock (k) return van; } }
    public void Escribir(ReadOnlySpan<float> s, int canales) { lock (k) for (int i = 0; i + canales <= s.Length; i += canales) { int p = (int)(van % l.Length); l[p] = s[i]; r[p] = canales > 1 ? s[i + 1] : s[i]; van++; } }
    /// De tal muestra a tal otra. Nulo si ya se borro o aun no llega.
    public (float[] L, float[] R)? Leer(long de, long a) { lock (k) { if (a > van) a = van; if (de < 0 || de < van - l.Length || a <= de) return null; var x = new float[a - de]; var y = new float[a - de]; for (long i = de; i < a; i++) { int p = (int)(i % l.Length); x[i - de] = l[p]; y[i - de] = r[p]; } return (x, y); } }
}

/// Separa la voz de la musica y la convierte en una huella: 192 numeros que se parecen cuando canta la misma persona.
/// Todo en esta PC. Separador: Spleeter (Deezer, MIT). Huella: CAM++ de 3D-Speaker (Apache 2.0).
public sealed class Voz : IDisposable
{
    const int N = 4096, H = 1024, Cu = 512, Ba = 1024; public const int Bloque = Cu * H; // un bloque son 11.9 s a 44100
    static InferenceSession sep, hue; static int usos; static readonly object kk = new(); bool ida; /* los modelos se comparten; se sueltan cuando nadie los usa */ static readonly float[] ven = Enumerable.Range(0, N).Select(i => 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / N)).ToArray();
    static string Mo(string f) => Path.Combine(AppContext.BaseDirectory, "modelos", f); static long mirado = long.MinValue / 2; static bool hay; public static bool Hay { get { long ya = Environment.TickCount64; if (ya - mirado > 10_000) { mirado = ya; hay = File.Exists(Mo("voz.onnx")) && File.Exists(Mo("huella.onnx")) && !Falta; } return hay; } } /* sin Visual C++ de Microsoft, el reconocimiento no arranca */ static readonly Lazy<bool> falta = new(() => new[] { "msvcp140.dll", "msvcp140_1.dll", "vcruntime140.dll", "vcruntime140_1.dll" }.Any(f => !System.Runtime.InteropServices.NativeLibrary.TryLoad(f, out _))); public static bool Falta => falta.Value; public const string Bajar = "https://aka.ms/vs/17/release/vc_redist.x64.exe";
    public Voz() { lock (kk) { if (usos++ > 0) return; using var op = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1, EnableCpuMemArena = false, EnableMemoryPattern = false }; sep = new InferenceSession(Mo("voz.onnx"), op); hue = new InferenceSession(Mo("huella.onnx"), op); } } // un solo hilo: que no se note
    public void Dispose() { lock (kk) { if (ida) return; ida = true; RE = IM = Array.Empty<float>(); entra = null; if (--usos == 0) { sep.Dispose(); hue.Dispose(); } } }

    float[] RE = Array.Empty<float>(), IM = Array.Empty<float>(); DenseTensor<float> entra; // se reutilizan: son grandes. Cada Voz, en un solo hilo
    /// Solo la voz, en un canal y al mismo ritmo. Entra y sale a 44100.
    public float[] Separar(float[] l, float[] r)
    {
        int n = l.Length; double e = 0; for (int i = 0; i < n; i++) e += l[i] * l[i] + r[i] * r[i]; float ga = (float)(0.16 / Math.Max(1e-5, Math.Sqrt(e / (2 * n)))); var sal = new float[n]; var peso = new float[n]; int cu = 1 + n / H; int pl = cu * Ba; if (RE.Length < 2 * pl) { RE = new float[2 * pl]; IM = new float[2 * pl]; } var re = RE; var im = IM; var tr = new float[N]; var ti = new float[N];
        for (int c = 0; c < 2; c++) { var x = c == 0 ? l : r; for (int f = 0; f < cu; f++) { int o = f * H - N / 2; for (int i = 0; i < N; i++) { int p = o + i; tr[i] = p >= 0 && p < n ? x[p] * ga * ven[i] : 0; ti[i] = 0; } Fft(tr, ti); Array.Copy(tr, 0, re, c * pl + f * Ba, Ba); Array.Copy(ti, 0, im, c * pl + f * Ba, Ba); } }
        for (int b = 0; b < cu; b += Cu)
        {
            var t = entra ??= new DenseTensor<float>(new[] { 2, 1, Cu, Ba }); var s = t.Buffer.Span; s.Clear(); for (int c = 0; c < 2; c++) for (int f = 0; f < Cu && b + f < cu; f++) { var a = re.AsSpan(c * pl + (b + f) * Ba, Ba); var d = im.AsSpan(c * pl + (b + f) * Ba, Ba); int o = (c * Cu + f) * Ba; for (int i = 0; i < Ba; i++) s[o + i] = MathF.Sqrt(a[i] * a[i] + d[i] * d[i]); }
            using var sa = sep.Run(new[] { NamedOnnxValue.CreateFromTensor("x", t) }); var v = ((DenseTensor<float>)sa.First().AsTensor<float>()).Buffer.Span;
            for (int c = 0; c < 2; c++) for (int f = 0; f < Cu && b + f < cu; f++) { var a = re.AsSpan(c * pl + (b + f) * Ba, Ba); var d = im.AsSpan(c * pl + (b + f) * Ba, Ba); int o = (c * Cu + f) * Ba; for (int i = 0; i < Ba; i++) { float k = Math.Min(1, v[o + i] / Math.Max(s[o + i], 1e-6f)); k *= MathF.Sqrt(k); a[i] *= k; d[i] *= k; } }
        }
        for (int f = 0; f < cu; f++)
        {   // los dos canales juntos, de vuelta a sonido
            Array.Clear(tr); Array.Clear(ti); for (int i = 0; i < Ba; i++) { int z = f * Ba + i; float a = (re[z] + re[pl + z]) / 2, d = (im[z] + im[pl + z]) / 2; tr[i] = a; ti[i] = -d; if (i > 0) { tr[N - i] = a; ti[N - i] = d; } } Fft(tr, ti); int o = f * H - N / 2; for (int i = 0; i < N; i++) { int p = o + i; if (p < 0 || p >= n) continue; sal[p] += tr[i] / N * ven[i]; peso[p] += ven[i] * ven[i]; }
        }
        for (int i = 0; i < n; i++) sal[i] /= Math.Max(peso[i], 1e-4f); return sal;
    }
    /// La huella de un trozo de voz a 16000. Nula si es demasiado corto.
    public float[] Huella(float[] x)
    {
        const int V = 400, P = 160, F = 512, M = 80; int n = x.Length, cu = (n + P / 2) / P; if (cu < 40) return null; filtros ??= Filtros(); var t = new DenseTensor<float>(new[] { 1, cu, M }); var s = t.Buffer.Span; var a = new float[F]; var b = new float[F];
        for (int f = 0; f < cu; f++)
        {
            int o = f * P + P / 2 - V / 2; float m = 0; for (int i = 0; i < V; i++) { int p = o + i; while (p < 0 || p >= n) p = p < 0 ? -p - 1 : 2 * n - 1 - p; a[i] = x[p]; m += a[i]; } m /= V; for (int i = 0; i < V; i++) a[i] -= m; for (int i = V - 1; i > 0; i--) a[i] -= 0.97f * a[i - 1]; a[0] -= 0.97f * a[0]; for (int i = 0; i < V; i++) a[i] *= povey[i]; Array.Clear(a, V, F - V); Array.Clear(b); Fft(a, b);
            for (int j = 0; j < M; j++) { var (de, w) = filtros[j]; float e = 0; for (int i = 0; i < w.Length; i++) { int k = de + i; e += w[i] * (a[k] * a[k] + b[k] * b[k]); } s[f * M + j] = MathF.Log(Math.Max(e, 1.1920929e-7f)); }
        }
        for (int j = 0; j < M; j++) { float m = 0; for (int f = 0; f < cu; f++) m += s[f * M + j]; m /= cu; for (int f = 0; f < cu; f++) s[f * M + j] -= m; }
        using var r = hue.Run(new[] { NamedOnnxValue.CreateFromTensor("x", t) }); return Norma(r.First().AsTensor<float>().ToArray());
    }
    /// Quita de una huella lo que cambia de una cancion a otra en la misma persona (microfono, mezcla, efectos). Aprendido de 24 cantantes: media y matriz, en voces.bin.
    static readonly Lazy<float[]> cal = new(() => { string f = Mo("voces.bin"); if (!File.Exists(f)) return null; var b = File.ReadAllBytes(f); var x = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, x, 0, b.Length); return x.Length == 192 * 193 ? x : null; });
    public static float[] Limpia(float[] h) { if (h == null || cal.Value is not { } m) return h; var r = new float[192]; for (int i = 0; i < 192; i++) { float d = h[i] - m[i]; int o = 192 + i * 192; for (int j = 0; j < 192; j++) r[j] += d * m[o + j]; } return Norma(r); }
    public static float[] Norma(float[] v) { float e = MathF.Sqrt(v.Sum(q => q * q)); if (e > 1e-9f) for (int i = 0; i < v.Length; i++) v[i] /= e; return v; } public static float Parecido(float[] a, float[] b) { float s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s; }
    public static float Fuerza(float[] x, int de = 0, int a = -1) { if (a < 0) a = x.Length; double e = 0; for (int i = de; i < a; i++) e += x[i] * x[i]; return (float)Math.Sqrt(e / Math.Max(1, a - de)); }

    static readonly float[] povey = Enumerable.Range(0, 400).Select(i => MathF.Pow(0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / 399), 0.85f)).ToArray(); (int, float[])[] filtros;
    static (int, float[])[] Filtros() { static double Mel(double f) => 1127 * Math.Log(1 + f / 700); double lo = Mel(20), hi = Mel(7600), d = (hi - lo) / 81; var r = new (int, float[])[80]; for (int j = 0; j < 80; j++) { double a = lo + j * d, c = a + d, z = c + d; int de = -1; var w = new List<float>(); for (int i = 0; i < 256; i++) { double m = Mel(i * 16000.0 / 512); if (m <= a || m >= z) continue; if (de < 0) de = i; w.Add((float)(m <= c ? (m - a) / (c - a) : (z - m) / (z - c))); } r[j] = (Math.Max(0, de), w.ToArray()); } return r; }

    /// Cambia el ritmo de muestreo con un filtro corto; de sobra para esto.
    public static float[] Ritmo(float[] x, int de, int a)
    {
        if (de == a) return x; double paso = de / (double)a, co = Math.Min(1, a / (double)de) * 0.94; int an = (int)Math.Ceiling(14 / co); var y = new float[(int)(x.Length / paso)]; const int Te = 512; var tab = new float[an * Te + 2]; for (int i = 0; i < tab.Length; i++) { double q = i / (double)Te, z = Math.PI * q * co, w = q >= an ? 0 : 0.5 + 0.5 * Math.Cos(Math.PI * q / an); tab[i] = (float)(co * (z < 1e-9 ? 1 : Math.Sin(z) / z) * w); }
        for (int i = 0; i < y.Length; i++) { double p = i * paso; int c = (int)p; float s = 0; for (int k = Math.Max(0, c - an + 1); k <= Math.Min(x.Length - 1, c + an); k++) { float q = (float)Math.Abs(p - k) * Te; int j = (int)q; if (j >= tab.Length - 1) continue; float f = q - j; s += x[k] * (tab[j] + (tab[j + 1] - tab[j]) * f); } y[i] = s; } return y;
    }
    static readonly Dictionary<int, (float[] C, float[] S, int[] R)> tablas = new();
    internal static void Fft(float[] a, float[] b)
    {
        int n = a.Length; (float[] C, float[] S, int[] R) t; lock (tablas) if (!tablas.TryGetValue(n, out t)) { int bi = System.Numerics.BitOperations.Log2((uint)n); t = (new float[n / 2], new float[n / 2], new int[n]); for (int i = 0; i < n / 2; i++) { t.C[i] = (float)Math.Cos(-2 * Math.PI * i / n); t.S[i] = (float)Math.Sin(-2 * Math.PI * i / n); } for (int i = 0; i < n; i++) { int r = 0; for (int q = 0; q < bi; q++) if ((i >> q & 1) != 0) r |= 1 << (bi - 1 - q); t.R[i] = r; } tablas[n] = t; }
        for (int i = 0; i < n; i++) { int j = t.R[i]; if (j > i) { (a[i], a[j]) = (a[j], a[i]); (b[i], b[j]) = (b[j], b[i]); } }
        for (int l = 2; l <= n; l <<= 1) { int h = l >> 1, st = n / l; for (int i = 0; i < n; i += l) for (int k = 0; k < h; k++) { float c = t.C[k * st], s = t.S[k * st]; int p = i + k, q = p + h; float x = a[q] * c - b[q] * s, y = a[q] * s + b[q] * c; a[q] = a[p] - x; b[q] = b[p] - y; a[p] += x; b[p] += y; } }
    }
}
