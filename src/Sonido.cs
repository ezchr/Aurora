using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Aureola;

/// Oye la musica: 64 bandas por canal, y dos golpes separados (bombo y platos).
/// No sabe de donde viene el sonido: se le dan muestras y cada 1/120 s saca una fila.
public sealed class Oido
{
    public const int Bandas = 64, N = 2048;
    public const double Paso = 1.0 / 120;
    public readonly float[] Izq = new float[Bandas], Der = new float[Bandas];
    public float Bombo, Platos, Nivel;
    public (int, int) Golpes => (gBombo.Van, gPlatos.Van);

    readonly float[] anilloL = new float[N * 4], anilloR = new float[N * 4];
    int cabeza; readonly object candado = new();
    readonly float[] re = new float[N], im = new float[N], ventana = new float[N];
    readonly float[] magL = new float[N / 2], magR = new float[N / 2], antes = new float[N / 2];
    readonly double[] corte = new double[Bandas + 1], techoB = new double[Bandas];
    readonly int hz; double techo = -30;
    readonly Golpe gBombo, gPlatos;

    public Oido(int hz)
    {
        this.hz = hz;
        for (int i = 0; i < N; i++) ventana[i] = 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / (N - 1));
        for (int i = 0; i <= Bandas; i++) corte[i] = 38 * Math.Pow(13500.0 / 38, i / (double)Bandas);
        for (int i = 0; i < Bandas; i++) cuesta[i] = 3.2 * Math.Log2(corte[i] / 100); gBombo = new Golpe(0.22, 0.36); gPlatos = new Golpe(0.09, 0.36);
    }

    int callado = N * 4; /* cuantas muestras seguidas van en silencio del todo */ readonly double[] cuesta = new double[Bandas]; /* la musica pierde fuerza hacia arriba: se compensa */
    public volatile Cinta Graba2; /* la letra de oido */ public volatile Cinta Graba; public int Hz => hz; // si alguien quiere oir lo mismo
    public void Meter(ReadOnlySpan<float> s, int canales)
    {
        Graba?.Escribir(s, canales); Graba2?.Escribir(s, canales);
        lock (candado)
        {
            int c = cabeza, q = callado; for (int i = 0; i + canales <= s.Length; i += canales)
            {
                float l = s[i], r = canales > 1 ? s[i + 1] : l; anilloL[c] = l; anilloR[c] = r; q = l == 0 && r == 0 ? q + 1 : 0; c = (c + 1) & (N * 4 - 1);
            }
            cabeza = c; callado = Math.Min(q, N * 4);
        }
    }

    /// Windows no manda nada en silencio: se rellena para que la luz se apague sola.
    public void Callar(int muestras)
    {
        lock (candado)
        {
            if (callado < N * 4) for (int i = 0; i < muestras; i++) { anilloL[cabeza] = anilloR[cabeza] = 0; cabeza = (cabeza + 1) & (N * 4 - 1); } callado = Math.Min(callado + muestras, N * 4); // si ya es todo silencio, no hay nada que borrar
        }
    }

    public void Analizar()
    {
        bool mudo; lock (candado)
        {
            mudo = callado >= N; if (!mudo) { int j = (cabeza - N) & (N * 4 - 1), a = Math.Min(N, N * 4 - j); Por(anilloL.AsSpan(j, a), ventana, re); Por(anilloR.AsSpan(j, a), ventana, im); if (a < N) { Por(anilloL.AsSpan(0, N - a), ventana.AsSpan(a), re.AsSpan(a)); Por(anilloR.AsSpan(0, N - a), ventana.AsSpan(a), im.AsSpan(a)); } }
        }
        if (mudo) { Silencio(); return; } Fft(re, im);
        // Dos canales reales en una sola transformada: se separan por simetria.
        float fB = 0, fP = 0, eB = 1e-5f, eP = 1e-5f; double suma = 0;
        for (int k = 1; k < N / 2; k++)
        {
            float a = re[k], b = im[k], c = re[N - k], d = im[N - k];
            float l = MathF.Sqrt((a + c) * (a + c) + (b - d) * (b - d)) / N, r = MathF.Sqrt((b + d) * (b + d) + (c - a) * (c - a)) / N;
            magL[k] = l; magR[k] = r;
            float m = l + r, sube = MathF.Max(m - antes[k], 0); antes[k] = m; suma += m * m;
            float f = k * (float)hz / N;
            if (f >= 35 && f < 135) { fB += sube; eB += m; }
            else if (f >= 6000 && f < 14000) { fP += sube; eP += m; }
        }
        double pico = -100;
        Span<double> dl = stackalloc double[Bandas], dr = stackalloc double[Bandas];
        for (int i = 0; i < Bandas; i++)
        {
            dl[i] = Db(magL, i) + cuesta[i]; dr[i] = Db(magR, i) + cuesta[i];
            pico = Math.Max(pico, Math.Max(dl[i], dr[i]));
        }
        Acabar(dl, dr, pico, suma > 1e-9, fB, eB, fP, eP);
    }
    /// Sin sonido no hace falta la transformada: todas las bandas estan en el suelo y solo queda que la luz se apague.
    void Silencio()
    {
        Array.Clear(antes); Span<double> d = stackalloc double[Bandas]; d.Fill(-200); /* de verdad nada: con -120, los agudos se quedaban un pelo por encima de cero y la luz volvia a encenderse sola tras un rato en silencio */ Acabar(d, d, -100, false, 0, 1e-5f, 0, 1e-5f);
    }
    void Acabar(Span<double> dl, Span<double> dr, double pico, bool hay, float fB, float eB, float fP, float eP)
    {
        // Techo que se adapta: una cancion baja mueve la luz igual que una fuerte, el silencio no.
        techo = pico > techo ? techo + (pico - techo) * 0.25 : techo + (Math.Max(pico, -62) - techo) * 0.0016;
        float nivel = 0;
        for (int i = 0; i < Bandas; i++)
        {
            Izq[i] = Seguir(Izq[i], dl[i], i); Der[i] = Seguir(Der[i], dr[i], i);
            nivel += (Izq[i] + Der[i]) / (2 * Bandas);
        }
        Nivel += (nivel - Nivel) * 0.08f;
        Bombo = gBombo.Paso(hay ? fB : 0, eB); Platos = gPlatos.Paso(hay ? fP : 0, eP);
    }

    float Seguir(float antes, double db, int i)
    {
        // Cada banda se mide a medias contra la cancion entera y contra si misma: los agudos tambien viven.
        techoB[i] = db > techoB[i] ? techoB[i] + (db - techoB[i]) * 0.2 : techoB[i] - 0.03;
        double tope = 0.5 * techo + 0.5 * Math.Clamp(techoB[i], techo - 26, techo);
        float x = (float)Math.Clamp((db - (tope - 32)) / 32, 0, 1); x = x <= 0 ? 0 : MathF.Pow(x, 1.8f);
        return x > antes ? antes + (x - antes) * 0.55f : antes + (x - antes) * (0.055f + 0.06f * i / Bandas);
    }

    double Db(float[] m, int banda)
    {
        double a = corte[banda] * N / hz, b = corte[banda + 1] * N / hz, v = 0;
        if (b - a < 1.5) { double c = (a + b) / 2; int k = (int)c; double t = c - k; v = m[k] * (1 - t) + m[Math.Min(k + 1, N / 2 - 1)] * t; }
        else { int n = 0; for (int k = (int)a; k < Math.Min((int)Math.Ceiling(b), N / 2); k++, n++) v += m[k] * m[k]; v = Math.Sqrt(v / Math.Max(n, 1)); }
        return 20 * Math.Log10(v + 1e-6);
    }

    /// Un golpe: un salto de energia comparable a los mayores de los ultimos segundos.
    sealed class Golpe
    {
        readonly double cae; double media, pico, normal, luz, ant1, ant2; int espera; public int Van;
        readonly double exige; public Golpe(double segundos, double exige) { cae = Math.Exp(-Oido.Paso / segundos); this.exige = exige; }
        public float Paso(double flujo, double energia)
        {
            normal += (energia - normal) * (energia > normal ? 0.03 : 0.004);
            double x = flujo + ant1 + ant2; ant2 = ant1; ant1 = flujo; // el salto entero dura unas tres filas
            media += (x - media) * 0.01; pico = Math.Max(x, pico * 0.9975);
            luz *= cae; if (espera > 0) espera--;
            if (espera == 0 && x > exige * pico && x > 2.2 * media && x > 0.12 * normal && energia > 2e-4)
            { luz = Math.Max(luz, 0.45 + 0.55 * Math.Min(1, x / pico)); espera = 22; Van++; }
            return (float)luz;
        }
    }

    static void Por(ReadOnlySpan<float> a, ReadOnlySpan<float> v, Span<float> d) { int i = 0, n = a.Length, w = Vector<float>.Count; for (; i + w <= n; i += w) (new Vector<float>(a[i..]) * new Vector<float>(v[i..])).CopyTo(d[i..]); for (; i < n; i++) d[i] = a[i] * v[i]; }

    // Las vueltas y el orden de la transformada, hechos una vez.
    static readonly (int, int)[] cambia = Cambia(); static (int, int)[] Cambia() { var r = new System.Collections.Generic.List<(int, int)>(); for (int i = 1, j = 0; i < N; i++) { int bit = N >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) r.Add((i, j)); } return r.ToArray(); }
    static readonly float[] vr = Vueltas(false), vi = Vueltas(true); static float[] Vueltas(bool im) { var r = new float[N]; for (int len = 2; len <= N; len <<= 1) for (int k = 0; k < len / 2; k++) { double a = -2 * Math.PI * k / len; r[len / 2 + k] = (float)(im ? Math.Sin(a) : Math.Cos(a)); } return r; }
    static void Fft(float[] re, float[] im)
    {
        foreach (var (i, j) in cambia) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); } int w = Vector<float>.Count;
        for (int i = 0; i < N; i += 4)
        {   // las dos primeras pasadas juntas: no llevan multiplicaciones
            float a = re[i], b = re[i + 1], c = re[i + 2], d = re[i + 3], e = im[i], f = im[i + 1], g = im[i + 2], h = im[i + 3], s0 = a + b, s1 = a - b, s2 = c + d, s3 = c - d, t0 = e + f, t1 = e - f, t2 = g + h, t3 = g - h; re[i] = s0 + s2; re[i + 2] = s0 - s2; im[i] = t0 + t2; im[i + 2] = t0 - t2; re[i + 1] = s1 + t3; re[i + 3] = s1 - t3; im[i + 1] = t1 - s3; im[i + 3] = t1 + s3;
        }
        for (int m = 4; m < N; m <<= 1) for (int i = 0; i < N; i += m * 2)
        {
            var ar = re.AsSpan(i, m); var ai = im.AsSpan(i, m); var br = re.AsSpan(i + m, m); var bi = im.AsSpan(i + m, m); var cr = vr.AsSpan(m, m); var ci = vi.AsSpan(m, m); int k = 0;
            if (m >= w) { var A = MemoryMarshal.Cast<float, Vector<float>>(ar); var B = MemoryMarshal.Cast<float, Vector<float>>(ai); var C = MemoryMarshal.Cast<float, Vector<float>>(br); var D = MemoryMarshal.Cast<float, Vector<float>>(bi); var U = MemoryMarshal.Cast<float, Vector<float>>(cr); var V = MemoryMarshal.Cast<float, Vector<float>>(ci); for (int q = 0; q < A.Length; q++) { var x = C[q] * U[q] - D[q] * V[q]; var y = C[q] * V[q] + D[q] * U[q]; C[q] = A[q] - x; D[q] = B[q] - y; A[q] += x; B[q] += y; } k = A.Length * w; }
            for (; k < m; k++) { float x = br[k] * cr[k] - bi[k] * ci[k], y = br[k] * ci[k] + bi[k] * cr[k]; br[k] = ar[k] - x; bi[k] = ai[k] - y; ar[k] += x; ai[k] += y; }
        }
    }
}
