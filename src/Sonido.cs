using System;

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
        gBombo = new Golpe(0.22, 0.36); gPlatos = new Golpe(0.09, 0.36);
    }

    public volatile Cinta Graba; public int Hz => hz; // si alguien quiere oir lo mismo
    public void Meter(ReadOnlySpan<float> s, int canales)
    {
        Graba?.Escribir(s, canales);
        lock (candado)
            for (int i = 0; i + canales <= s.Length; i += canales)
            {
                anilloL[cabeza] = s[i]; anilloR[cabeza] = canales > 1 ? s[i + 1] : s[i];
                cabeza = (cabeza + 1) % anilloL.Length;
            }
    }

    /// Windows no manda nada en silencio: se rellena para que la luz se apague sola.
    public void Callar(int muestras)
    {
        lock (candado)
            for (int i = 0; i < muestras; i++) { anilloL[cabeza] = anilloR[cabeza] = 0; cabeza = (cabeza + 1) % anilloL.Length; }
    }

    public void Analizar()
    {
        lock (candado)
        {
            int j = (cabeza - N + anilloL.Length) % anilloL.Length;
            for (int i = 0; i < N; i++, j = (j + 1) % anilloL.Length) { re[i] = anilloL[j] * ventana[i]; im[i] = anilloR[j] * ventana[i]; }
        }
        Fft(re, im);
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
            double cuesta = 3.2 * Math.Log2(corte[i] / 100); // la musica pierde fuerza hacia arriba: se compensa
            dl[i] = Db(magL, i) + cuesta; dr[i] = Db(magR, i) + cuesta;
            pico = Math.Max(pico, Math.Max(dl[i], dr[i]));
        }
        // Techo que se adapta: una cancion baja mueve la luz igual que una fuerte, el silencio no.
        techo = pico > techo ? techo + (pico - techo) * 0.25 : techo + (Math.Max(pico, -62) - techo) * 0.0016;
        float nivel = 0;
        for (int i = 0; i < Bandas; i++)
        {
            Izq[i] = Seguir(Izq[i], dl[i], i); Der[i] = Seguir(Der[i], dr[i], i);
            nivel += (Izq[i] + Der[i]) / (2 * Bandas);
        }
        Nivel += (nivel - Nivel) * 0.08f;
        bool hay = suma > 1e-9;
        Bombo = gBombo.Paso(hay ? fB : 0, eB); Platos = gPlatos.Paso(hay ? fP : 0, eP);
    }

    float Seguir(float antes, double db, int i)
    {
        // Cada banda se mide a medias contra la cancion entera y contra si misma: los agudos tambien viven.
        techoB[i] = db > techoB[i] ? techoB[i] + (db - techoB[i]) * 0.2 : techoB[i] - 0.03;
        double tope = 0.5 * techo + 0.5 * Math.Clamp(techoB[i], techo - 26, techo);
        float x = (float)Math.Clamp((db - (tope - 32)) / 32, 0, 1); x = MathF.Pow(x, 1.8f);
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

    static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            float ang = -2 * MathF.PI / len, wr = MathF.Cos(ang), wi = MathF.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = a + len / 2; float xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    float t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t;
                }
            }
        }
    }
}
