using System;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Aureola;

/// Quita la voz de lo que va sonando, sin parar la musica. El sonido sale con un retraso fijo (Retraso); en ese hueco se separa la voz y se resta.
/// Si el procesador no llega a tiempo, ese trozo sale con la voz puesta: nunca hay cortes. Usa el mismo separador que Dueto (Spleeter, de Deezer).
public sealed class SinVoz : IDisposable
{
    const int N = 4096, H = 1024, Cu = 512, Ba = 1024, Mitad = N / 2 + 1; public static int Paso = 16, Mira = 5; public static float Fuerza = 0.75f; /* solo pruebas las cambian */
    public const int Hz = 48000, Muestras = 57600; public const double Retraso = Muestras / (double)Hz; const int An = 1 << 18, Ma = An - 1, An4 = 1 << 17, Ma4 = An4 - 1;
    /// 1 = sin voz, 0 = la cancion tal cual. Se puede mover mientras suena.
    public volatile float Cuanto = 1; public volatile string Fallo; public long Tarde; public long Listo => Volatile.Read(ref listo); public long Van => Volatile.Read(ref van); public int Cuadros = Paso; public double Ms; /* lo ultimo que tardo en separar */ public bool Lista => sep != null;

    readonly float[][] seco = { new float[An], new float[An] }, voz = { new float[An], new float[An] }, e44 = { new float[An4], new float[An4] }, v44 = { new float[An4], new float[An4] };
    long van, listo, desde; float mez; volatile bool fin; int vuelta; /* cada vez que se vacia */ readonly AutoResetEvent hay = new(false); readonly Thread hilo; InferenceSession sep;

    public SinVoz(string modelo = null) { modelo ??= Path.Combine(AppContext.BaseDirectory, "modelos", "voz.onnx"); hilo = new Thread(() => { try { Trabajar(modelo); } catch (Exception x) { Fallo = x.Message; } }) { IsBackground = true, Name = "sin voz", Priority = ThreadPriority.AboveNormal }; hilo.Start(); }

    /// Entra lo que suena y sale lo de hace un momento, ya sin voz. Estereo a 48 kHz. No espera a nadie.
    public void Pasar(float[] b, int n)
    {
        long l = Volatile.Read(ref listo); float quiere = Cuanto; for (int i = 0; i + 1 < n; i += 2)
        {
            int p = (int)(van & Ma); seco[0][p] = b[i]; seco[1][p] = b[i + 1]; long de = van - Muestras; van++; if (de < Interlocked.Read(ref desde)) { b[i] = b[i + 1] = 0; mez = quiere; continue; }
            bool ya = de < l; if (!ya) Tarde++; mez += ((ya ? quiere : 0) - mez) * 0.004f; int q = (int)(de & Ma); if (ya) { b[i] = seco[0][q] - mez * voz[0][q]; b[i + 1] = seco[1][q] - mez * voz[1][q]; } else { b[i] = seco[0][q]; b[i + 1] = seco[1][q]; }
        }
        hay.Set();
    }
    /// Otra cancion, o pausa: lo que estaba dentro ya no debe oirse.
    public void Vaciar() { Interlocked.Exchange(ref desde, van); Interlocked.Increment(ref vuelta); }

    // ---- el hilo que separa ----
    static readonly float[] ven = Enumerable.Range(0, N).Select(i => 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / N)).ToArray();
    void Trabajar(string modelo)
    {
        using var op = new SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1, EnableCpuMemArena = false, EnableMemoryPattern = false }; op.AddSessionConfigEntry("session.intra_op.allow_spinning", "0"); /* que no gaste mientras espera */ var se = new InferenceSession(modelo, op); var baja = new Ritmo_(147, 160); var sube = new Ritmo_(160, 147); var re = new float[2][]; var im = new float[2][]; for (int c = 0; c < 2; c++) { re[c] = new float[Cu * Mitad]; im[c] = new float[Cu * Mitad]; }
        var t = new DenseTensor<float>(new[] { 2, 1, Cu, Ba }); var tr = new float[N]; var ti = new float[N]; using (se.Run(new[] { NamedOnnxValue.CreateFromTensor("x", t) })) { } /* la primera tarda el doble: que no sea con musica */ sep = se; float ga = 1; long base48 = 0, n44 = 0, cu = 0, hecho = 0, sal = 0; int mia = 0; var sw = new System.Diagnostics.Stopwatch();
        void Empezar(long en) { for (long q = Math.Max(sal, en - An); q < en; q++) voz[0][q & Ma] = voz[1][q & Ma] = 0; base48 = en; n44 = cu = hecho = 0; sal = en; ga = 0; for (int c = 0; c < 2; c++) { Array.Clear(re[c]); Array.Clear(im[c]); Array.Clear(e44[c]); Array.Clear(v44[c]); } Volatile.Write(ref listo, en); } Empezar(0); int paso = Paso; double medio = 0;
        while (!fin)
        {
            hay.WaitOne(200); if (fin) break; int vu = Volatile.Read(ref vuelta); long lleno = Volatile.Read(ref van); if (vu != mia) { mia = vu; Empezar(Interlocked.Read(ref desde)); } if (lleno - base48 - (long)(cu * H * (160 / 147.0)) > An / 2) Empezar(lleno); // se quedo muy atras (el PC se durmio, por ejemplo)
            // de 48 a 44,1 kHz, que es como aprendio el separador
            long hasta = baja.Hasta(lleno - base48); for (; n44 < hasta; n44++) for (int c = 0; c < 2; c++) e44[c][n44 & Ma4] = baja.Una(seco[c], Ma, base48, n44);
            while (!fin && n44 >= (cu + paso - 1) * H + N / 2)
            {
                sw.Restart(); double en = 0; for (int f = 0; f < paso; f++, cu++) { long o = cu * H - N / 2; for (int i = 0; i < N; i++) { long p = o + i; if (p < 0) { tr[i] = ti[i] = 0; continue; } float a = e44[0][p & Ma4], b = e44[1][p & Ma4]; tr[i] = a * ven[i]; ti[i] = b * ven[i]; en += tr[i] * tr[i] + ti[i] * ti[i]; } Voz.Fft(tr, ti); int z = (int)(cu % Cu) * Mitad; for (int k = 0; k < Mitad; k++) { int m = (N - k) % N; re[0][z + k] = (tr[k] + tr[m]) / 2; im[0][z + k] = (ti[k] - ti[m]) / 2; re[1][z + k] = (ti[k] + ti[m]) / 2; im[1][z + k] = (tr[m] - tr[k]) / 2; } }
                float rms = (float)Math.Sqrt(en / (2.0 * paso * N * 0.375)), quiere = 0.16f / Math.Max(rms, 0.004f); ga = ga == 0 ? quiere : quiere < ga ? ga + (quiere - ga) * 0.35f : ga + (quiere - ga) * 0.06f; var s = t.Buffer.Span; for (int c = 0; c < 2; c++) for (int f = 0; f < Cu; f++) { long g = cu - Cu + f; int o = (c * Cu + f) * Ba; if (g < 0) { s.Slice(o, Ba).Clear(); continue; } int z = (int)(g % Cu) * Mitad; for (int k = 0; k < Ba; k++) s[o + k] = ga * MathF.Sqrt(re[c][z + k] * re[c][z + k] + im[c][z + k] * im[c][z + k]); }
                using (var r = sep.Run(new[] { NamedOnnxValue.CreateFromTensor("x", t) }))
                {
                    var v = ((DenseTensor<float>)r.First().AsTensor<float>()).Buffer.Span; for (int f = Cu - Mira - paso; f < Cu - Mira; f++)
                    {
                        long g = cu - Cu + f; if (g < 0) continue; int z = (int)(g % Cu) * Mitad; Array.Clear(tr); Array.Clear(ti); for (int c = 0; c < 2; c++)
                        {   // los dos canales vuelven en una sola transformada: uno en la parte real y otro en la imaginaria
                            int o = (c * Cu + f) * Ba; float alto = 0; for (int k = 0; k < Mitad; k++) { float q; if (k < Ba) { q = Math.Min(1, v[o + k] / Math.Max(s[o + k], 1e-5f)); if (Fuerza != 1) q = MathF.Pow(q, Fuerza); if (k >= Ba - 160) alto += q / 160; } else q = alto; /* por encima de 11 kHz no sabe: se sigue como iba */ float a = re[c][z + k] * q, b = im[c][z + k] * q; if (c == 0) { tr[k] += a; ti[k] += b; if (k > 0 && k < N / 2) { tr[N - k] += a; ti[N - k] -= b; } } else { tr[k] -= b; ti[k] += a; if (k > 0 && k < N / 2) { tr[N - k] += b; ti[N - k] += a; } } }
                        }
                        for (int i = 0; i < N; i++) ti[i] = -ti[i]; Voz.Fft(tr, ti); long x0 = g * H - N / 2; for (int i = 0; i < N; i++) { long p = x0 + i; if (p < 0) continue; int m = (int)(p & Ma4); float w = ven[i] / (N * 1.5f); if (i >= N - H) { v44[0][m] = tr[i] * w; v44[1][m] = -ti[i] * w; } else { v44[0][m] += tr[i] * w; v44[1][m] -= ti[i] * w; } }
                        hecho = Math.Max(hecho, x0 + H);
                    }
                }
                long al = base48 + sube.Hasta(hecho); for (; sal < al; sal++) for (int c = 0; c < 2; c++) voz[c][sal & Ma] = sube.Una(v44[c], Ma4, 0, sal - base48); if (Volatile.Read(ref vuelta) == mia) Volatile.Write(ref listo, sal); Ms = sw.Elapsed.TotalMilliseconds; medio = medio == 0 ? Ms : medio + (Ms - medio) * 0.15; double hueco = paso * H / 44.1; if (medio > hueco * 0.62 && paso < 28) { paso += 4; Cuadros = paso; } else if (medio < hueco * 0.30 && paso > Paso) { paso -= 4; Cuadros = paso; } if (Volatile.Read(ref vuelta) != mia) break;
            }
        }
        sep.Dispose(); sep = null;
    }

    /// Cambia el ritmo de muestreo de L a M sobre la marcha y sin mover el sonido de sitio.
    sealed class Ritmo_
    {
        const int P = 32; readonly int L, M; readonly float[] h; public Ritmo_(int l, int m) { L = l; M = m; h = new float[L * P]; double co = Math.Min(1, L / (double)M) * 0.95; for (int f = 0; f < L; f++) { double s = 0; for (int k = 0; k < P; k++) { double x = k - (P / 2 - 1) - f / (double)L, z = Math.PI * x * co, w = 0.5 + 0.5 * Math.Cos(Math.PI * x / (P / 2)); if (Math.Abs(x) >= P / 2) w = 0; double y = co * (Math.Abs(z) < 1e-9 ? 1 : Math.Sin(z) / z) * w; h[f * P + k] = (float)y; s += y; } for (int k = 0; k < P; k++) h[f * P + k] /= (float)s; } }
        /// Cuantas se pueden sacar teniendo n de entrada.
        public long Hasta(long n) => n <= P / 2 ? 0 : (n - P / 2 - 1) * L / M;
        public float Una(float[] x, int ma, long de, long i) { long q = i * M, c = q / L; int f = (int)(q - c * L) * P; float s = 0; for (int k = 0; k < P; k++) { long p = c - (P / 2 - 1) + k; if (p >= 0) s += x[(p + de) & ma] * h[f + k]; } return s; }
    }
    public void Dispose() { fin = true; hay.Set(); hilo.Join(1500); }
}
