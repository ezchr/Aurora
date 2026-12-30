using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Text.Json;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Aureola;

/// Lo que se puede mover en la mesa de sonido. Todo en 0 = el sonido tal cual.
public sealed class Sonidos
{
    public float[] Eq { get; set; } = new float[10]; // decibelios, de 31 Hz a 16 kHz
    public float Graves { get; set; } public float Sala { get; set; } public float Tamano { get; set; } = 0.5f; public float Tono { get; set; } public float Ancho { get; set; } public float Gira { get; set; } public float SinVoz { get; set; } public float Pared { get; set; } public float Radio { get; set; } public float Lofi { get; set; } public float Eco { get; set; } public float Nocturno { get; set; }
    public bool Plano => Eq.All(x => Math.Abs(x) < 0.05f) && Graves + Sala + Math.Abs(Tono) + Math.Abs(Ancho) + Gira + SinVoz + Pared + Radio + Lofi + Eco + Nocturno < 0.01f;
    public Sonidos Copia() { var c = (Sonidos)MemberwiseClone(); c.Eq = (float[])Eq.Clone(); return c; }

    static Sonidos S(float[] eq = null, float graves = 0, float sala = 0, float tam = 0.5f, float tono = 0, float ancho = 0, float gira = 0, float sinVoz = 0, float pared = 0, float radio = 0, float lofi = 0, float eco = 0, float noche = 0) => new() { Eq = eq ?? new float[10], Graves = graves, Sala = sala, Tamano = tam, Tono = tono, Ancho = ancho, Gira = gira, SinVoz = sinVoz, Pared = pared, Radio = radio, Lofi = lofi, Eco = eco, Nocturno = noche };
    public static readonly (string Nombre, Sonidos S)[] Ajustados = {
        ("Tal cual", S()), ("Graves hondos", S(new float[] { 4, 3, 1, 0, -1, 0, 0, 1, 1, 0 }, graves: 0.65f)), ("Voz clara", S(new float[] { -3, -3, -2, 0, 2, 4, 4, 2, 1, 0 })), ("Rock", S(new float[] { 4, 3, 1, -1, -2, 0, 2, 3, 4, 3 })), ("Electrónica", S(new float[] { 5, 4, 1, 0, -2, 1, 1, 2, 4, 4 }, graves: 0.3f, ancho: 0.25f)), ("Acústico", S(new float[] { 2, 2, 1, 1, 2, 1, 2, 3, 2, 1 }, sala: 0.12f, tam: 0.3f)),
        ("Audio 8D", S(gira: 0.8f, sala: 0.22f, tam: 0.5f)), ("Concierto", S(new float[] { 2, 2, 0, 0, 0, 1, 1, 0, 0, 0 }, sala: 0.42f, tam: 0.75f, ancho: 0.4f)), ("Catedral", S(sala: 0.75f, tam: 1f)), ("Fiesta al lado", S(pared: 1f, sala: 0.25f, tam: 0.4f, graves: 0.3f)), ("Radio antigua", S(radio: 1f)), ("Lo-fi", S(lofi: 0.8f)),
        ("Tono agudo", S(tono: 3)), ("Tono grave", S(tono: -3, sala: 0.35f, tam: 0.7f)), ("Sin centro", S(sinVoz: 1f)), ("Estéreo amplio", S(ancho: 0.8f)), ("Eco", S(eco: 0.55f)), ("De noche", S(noche: 1f)),
    };
}

/// La mesa: recibe muestras estereo a 48 kHz y las devuelve con los efectos.
public sealed class Mesa
{
    const float Hz = 48000; static readonly float[] Frec = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
    struct Bi { float b0, b1, b2, a1, a2, x1, x2, y1, y2; float Q(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = MathF.Abs(y) < 1e-20f ? 0 : y; return y; } public float Paso(float x) => Q(x);
        /// Una cadena de filtros sobre los dos canales a la vez. La cuenta es la misma que en Q, en el mismo orden.
        public static void Cadena(Bi[,] f, int cuantos, float[] l, float[] r, int n)
        {
            var no = Vector128.Create(1e-20f); for (int k = 0; k < cuantos; k++)
            {
                ref Bi a = ref f[0, k]; ref Bi b = ref f[1, k]; var B0 = Vector128.Create(a.b0, b.b0, 0, 0); var B1 = Vector128.Create(a.b1, b.b1, 0, 0); var B2 = Vector128.Create(a.b2, b.b2, 0, 0); var A1 = Vector128.Create(a.a1, b.a1, 0, 0); var A2 = Vector128.Create(a.a2, b.a2, 0, 0); var X1 = Vector128.Create(a.x1, b.x1, 0, 0); var X2 = Vector128.Create(a.x2, b.x2, 0, 0); var Y1 = Vector128.Create(a.y1, b.y1, 0, 0); var Y2 = Vector128.Create(a.y2, b.y2, 0, 0);
                for (int i = 0; i < n; i++) { var x = Vector128.Create(l[i], r[i], 0, 0); var y = B0 * x + B1 * X1 + B2 * X2 - A1 * Y1 - A2 * Y2; X2 = X1; X1 = x; Y2 = Y1; Y1 = Vector128.AndNot(y, Vector128.LessThan(Vector128.Abs(y), no)); l[i] = y.GetElement(0); r[i] = y.GetElement(1); }
                a.x1 = X1.GetElement(0); b.x1 = X1.GetElement(1); a.x2 = X2.GetElement(0); b.x2 = X2.GetElement(1); a.y1 = Y1.GetElement(0); b.y1 = Y1.GetElement(1); a.y2 = Y2.GetElement(0); b.y2 = Y2.GetElement(1);
            }
        }
        void N(float a0) { b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0; }
        public void Pico(float f, float q, float db) { float A = MathF.Pow(10, db / 40), w = MathF.Tau * f / Hz, al = MathF.Sin(w) / (2 * q), c = MathF.Cos(w); b0 = 1 + al * A; b1 = -2 * c; b2 = 1 - al * A; a1 = -2 * c; a2 = 1 - al / A; N(1 + al / A); }
        public void Bajo(float f, float q) { float w = MathF.Tau * f / Hz, al = MathF.Sin(w) / (2 * q), c = MathF.Cos(w); b1 = 1 - c; b0 = b2 = b1 / 2; a1 = -2 * c; a2 = 1 - al; N(1 + al); }
        public void Alto(float f, float q) { float w = MathF.Tau * f / Hz, al = MathF.Sin(w) / (2 * q), c = MathF.Cos(w); b0 = b2 = (1 + c) / 2; b1 = -(1 + c); a1 = -2 * c; a2 = 1 - al; N(1 + al); }
        public void Repisa(float f, float db) { float A = MathF.Pow(10, db / 40), w = MathF.Tau * f / Hz, c = MathF.Cos(w), s = MathF.Sin(w) * 0.7071f, r = 2 * MathF.Sqrt(A) * s; b0 = A * (A + 1 - (A - 1) * c + r); b1 = 2 * A * (A - 1 - (A + 1) * c); b2 = A * (A + 1 - (A - 1) * c - r); a1 = -2 * (A - 1 + (A + 1) * c); a2 = A + 1 + (A - 1) * c - r; N(A + 1 + (A - 1) * c + r); } }
    readonly Bi[,] eq = new Bi[2, 10]; readonly Bi[] gra = new Bi[2], par1 = new Bi[2], par2 = new Bi[2], ra1 = new Bi[2], ra2 = new Bi[2], lo = new Bi[2], vb = new Bi[2], va = new Bi[2];
    static readonly int[] Peine = { 1214, 1293, 1390, 1476, 1548, 1623, 1695, 1760 }, Todo = { 605, 480, 371, 245 };
    readonly float[,][] pe = new float[2, 8][], to = new float[2, 4][]; readonly int[,] pi = new int[2, 8], ti = new int[2, 4]; readonly float[,] pf = new float[2, 8]; readonly float[][] ton = { new float[8192], new float[8192] }, ecoB = { new float[48000], new float[48000] }, wow = { new float[4096], new float[4096] }, gir = { new float[256], new float[256] }; int tw, ew, ww, gw; float fase, ang, wf; double sala, comp = 1, lim = 1; uint sem = 77; float chas;
    Sonidos s = new(); volatile Sonidos llega; public bool Activa { get; private set; }
    public Mesa() { for (int c = 0; c < 2; c++) { for (int i = 0; i < 8; i++) pe[c, i] = new float[Peine[i] + c * 25]; for (int i = 0; i < 4; i++) to[c, i] = new float[Todo[i] + c * 25]; } Afinar(); }
    public void Poner(Sonidos n) => llega = n.Copia();
    void Afinar()
    {
        for (int c = 0; c < 2; c++) { for (int i = 0; i < 10; i++) eq[c, i].Pico(Frec[i], 1.1f, s.Eq[i]); gra[c].Repisa(95, s.Graves * 11); par1[c].Bajo(420 - 120 * s.Pared, 0.54f); par2[c].Bajo(420 - 120 * s.Pared, 1.3f); ra1[c].Alto(380, 0.8f); ra2[c].Bajo(3300, 0.8f); lo[c].Bajo(12000 - 7600 * s.Lofi, 0.7f); vb[c].Alto(170, 0.7f); va[c].Bajo(7000, 0.7f); } Activa = !s.Plano;
    }
    float Az() { sem = sem * 1664525 + 1013904223; return (sem >> 9) / 4194304f - 1; }

    /// La sala, por trozos mas cortos que su cola mas corta: cada peine y cada pasatodo recorre su memoria de seguido. Mismas cuentas y mismo orden que muestra a muestra.
    readonly float[] sl = new float[Trozo], sr = new float[Trozo], se = new float[Trozo], sy = new float[Trozo]; const int Trozo = 240;
    void Sala(int n)
    {
        float vu = 0.70f + 0.255f * s.Tamano, am = 0.42f - 0.22f * s.Tamano, seco = 1 - 0.40f * s.Sala; for (int i = 0; i < n; i++) se[i] = (sl[i] + sr[i]) * 0.016f;
        for (int c = 0; c < 2; c++)
        {
            var v = c == 0 ? sl : sr; Array.Clear(sy); for (int k = 0; k < 8; k++)
            {
                var q = pe[c, k]; int p = pi[c, k]; float f = pf[c, k]; for (int i = 0; i < n;) { int m = Math.Min(n - i, q.Length - p); var Q = q.AsSpan(p, m); var Y = sy.AsSpan(i, m); var E = se.AsSpan(i, m); for (int j = 0; j < Q.Length && j < Y.Length && j < E.Length; j++) { float z = Q[j]; Y[j] += z; f = z * (1 - am) + f * am; if (MathF.Abs(f) < 1e-15f) f = 0; Q[j] = E[j] + f * vu; } i += m; p += m; if (p == q.Length) p = 0; } pi[c, k] = p; pf[c, k] = f;
            }
            for (int k = 0; k < 4; k++) { var q = to[c, k]; int p = ti[c, k]; for (int i = 0; i < n;) { int m = Math.Min(n - i, q.Length - p), j = 0, w = Vector<float>.Count; var Q = q.AsSpan(p, m); var Y = sy.AsSpan(i, m); for (; j + w <= m; j += w) { var z = new Vector<float>(Q[j..]); var y = new Vector<float>(Y[j..]); (y + z * 0.5f).CopyTo(Q[j..]); (z - y).CopyTo(Y[j..]); } for (; j < m; j++) { float z = Q[j]; Q[j] = Y[j] + z * 0.5f; Y[j] = z - Y[j]; } i += m; p += m; if (p == q.Length) p = 0; } ti[c, k] = p; }
            for (int i = 0; i < n; i++) v[i] = v[i] * seco + sy[i] * 1.15f * s.Sala;
        }
    }
    public void Pasar(float[] b, int n)
    {
        var nu = llega; if (nu != null) { llega = null; s = nu; Afinar(); } if (!Activa) return; bool hayEq = s.Eq.Any(x => MathF.Abs(x) > 0.05f); float razon = MathF.Pow(2, s.Tono / 12), baja = hayEq || s.Graves > 0 ? MathF.Pow(10, -(MathF.Max(0, s.Eq.Max()) * 0.35f + s.Graves * 3.5f) / 20) : 1; Span<float> v = stackalloc float[2], seco = stackalloc float[2];
        bool sueltos = MathF.Abs(s.Tono) > 0.01f || s.Lofi > 0 || s.Radio > 0 || s.Pared > 0 || s.Ancho != 0 || s.Gira > 0 || s.Eco > 0; for (int de = 0; de + 1 < n; de += Trozo * 2)
        {
        int cu = Math.Min(Trozo, (n - de) / 2); for (int j = 0; j < cu; j++) { sl[j] = b[de + j * 2] * baja; sr[j] = b[de + j * 2 + 1] * baja; }
        if (s.SinVoz > 0) for (int j = 0; j < cu; j++) { float m = (sl[j] + sr[j]) / 2, l = (sl[j] - sr[j]) / 2, me = va[0].Paso(vb[0].Paso(m)); m -= me * s.SinVoz; sl[j] = m + l; sr[j] = m - l; } // la voz suele ir al centro: se quita el centro en su registro
        if (hayEq) Bi.Cadena(eq, 10, sl, sr, cu); if (s.Graves > 0) for (int j = 0; j < cu; j++) { sl[j] = gra[0].Paso(sl[j]); sr[j] = gra[1].Paso(sr[j]); }
        if (sueltos) for (int j = 0; j < cu; j++)
        {
            v[0] = sl[j]; v[1] = sr[j];
            if (MathF.Abs(s.Tono) > 0.01f)
            {   // dos lectores que se relevan sobre una cola corta
                const float V = 2600; for (int c = 0; c < 2; c++) ton[c][tw] = v[c]; fase += (1 - razon) / V; fase -= MathF.Floor(fase); for (int c = 0; c < 2; c++) { float r = 0; for (int q = 0; q < 2; q++) { float f = fase + q * 0.5f; f -= MathF.Floor(f); float at = f * V + 2, p = tw - at; if (p < 0) p += 8192; int p0 = (int)p; float fr = p - p0, y = ton[c][p0 & 8191] * (1 - fr) + ton[c][(p0 + 1) & 8191] * fr, w = MathF.Sin(MathF.PI * f); r += y * w * w; } v[c] = r; } tw = (tw + 1) & 8191;
            }
            if (s.Lofi > 0)
            {
                wf += 0.0000152f; if (wf > 1) wf -= 1; float at = 900 + s.Lofi * (120 * MathF.Sin(wf * MathF.Tau) + 14 * MathF.Sin(wf * MathF.Tau * 9)); if (Az() > 0.99985f) chas = Az() * 0.10f; chas *= 0.72f; for (int c = 0; c < 2; c++) { wow[c][ww] = v[c]; float p = ww - at; if (p < 0) p += 4096; int p0 = (int)p; float fr = p - p0, y = wow[c][p0 & 4095] * (1 - fr) + wow[c][(p0 + 1) & 4095] * fr; y = lo[c].Paso(MathF.Tanh(y * (1 + s.Lofi)) / (1 + s.Lofi * 0.55f)); v[c] = y + (chas + Az() * 0.0012f) * s.Lofi; } ww = (ww + 1) & 4095;
            }
            if (s.Radio > 0) for (int c = 0; c < 2; c++) { float m = (v[0] + v[1]) / 2, y = ra2[c].Paso(ra1[c].Paso(MathF.Tanh(m * 2.6f) * 1.7f)); v[c] = v[c] * (1 - s.Radio) + y * s.Radio; if (c == 0) seco[0] = v[0]; }
            if (s.Pared > 0) for (int c = 0; c < 2; c++) v[c] = v[c] * (1 - s.Pared) + par2[c].Paso(par1[c].Paso(v[c])) * 1.5f * s.Pared;
            if (s.Ancho != 0) { float m = (v[0] + v[1]) / 2, l = (v[0] - v[1]) / 2 * (1 + 1.5f * s.Ancho); v[0] = m + l; v[1] = m - l; }
            if (s.Gira > 0)
            {   // da la vuelta a la cabeza: mas fuerte y antes en el oido cercano
                ang += MathF.Tau / (Hz * 8.5f); if (ang > MathF.Tau) ang -= MathF.Tau; float si = MathF.Sin(ang), m = (v[0] + v[1]) / 2, l = (v[0] - v[1]) / 2 * 0.35f, fr = 0.86f + 0.14f * MathF.Cos(ang); gir[0][gw] = m + l; gir[1][gw] = m - l; float r0 = gir[0][(gw - (int)(MathF.Max(0, si) * 28) + 256) & 255], r1 = gir[1][(gw - (int)(MathF.Max(0, -si) * 28) + 256) & 255]; gw = (gw + 1) & 255; float gi = MathF.Sqrt(0.5f - 0.44f * si) * 1.38f * fr, gd = MathF.Sqrt(0.5f + 0.44f * si) * 1.38f * fr; v[0] += (r0 * gi - v[0]) * s.Gira; v[1] += (r1 * gd - v[1]) * s.Gira;
            }
            if (s.Eco > 0) { int at = 17280; for (int c = 0; c < 2; c++) { float y = ecoB[c][(ew - at + 48000) % 48000]; ecoB[1 - c][ew] = v[c] + y * 0.52f * s.Eco; seco[c] = y; } v[0] += seco[0] * s.Eco * 0.7f; v[1] += seco[1] * s.Eco * 0.7f; ew = (ew + 1) % 48000; }
            sl[j] = v[0]; sr[j] = v[1];
        }
        if (s.Sala > 0) Sala(cu);
        for (int j = 0, i = de; j < cu; j++, i += 2)
        {
            v[0] = sl[j]; v[1] = sr[j];
            if (s.Nocturno > 0) { float p = MathF.Max(MathF.Abs(v[0]), MathF.Abs(v[1])); sala += (p - sala) * (p > sala ? 0.004 : 0.00004); double g = Math.Min(4, 0.34 / Math.Max(0.02, sala)); g = 1 + (Math.Min(g, 3.2) * 0.8 - 1) * s.Nocturno; comp += (g - comp) * 0.002; v[0] *= (float)comp; v[1] *= (float)comp; }
            // Freno final: nunca distorsiona por pasarse de volumen.
            float pi2 = MathF.Max(MathF.Abs(v[0]), MathF.Abs(v[1])); double ob = pi2 * lim > 0.96 ? 0.96 / pi2 : lim + (1 - lim) * 0.00006; lim = Math.Min(ob, 1); b[i] = (float)Math.Clamp(v[0] * lim, -0.99, 0.99); b[i + 1] = (float)Math.Clamp(v[1] * lim, -0.99, 0.99);
        }
        }
    }
}

/// Pone la mesa en medio: baja la app de musica al 1 %, recoge su sonido, lo devuelve a su nivel con efectos y lo hace sonar.
/// El volumen original queda apuntado en disco antes de tocarlo, y un guardian lo repone si Aureola se cierra de golpe.
public sealed class Intermedio : IDisposable
{
    const float Resto = 0.01f; static string Nota => Path.Combine(Ajustes.Carpeta, "volumen_original.json");
    sealed class Cola : IWaveProvider
    {
        readonly float[] b = new float[96000]; int e, l, hay; readonly object k = new(); bool lleno; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2); public int Hay => hay;
        public void Meter(float[] s, int n) { lock (k) { for (int i = 0; i < n; i++) { b[e] = s[i]; e = (e + 1) % b.Length; } hay += n; int tope = 9600; if (hay > tope) { l = (e - 3840 + b.Length) % b.Length; hay = 3840; } } } // si se atrasa mas de 100 ms, salta
        public int Read(byte[] d, int o, int n) { var f = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(d.AsSpan(o, n)); lock (k) { if (!lleno && hay < 1920) { f.Clear(); return n; } lleno = true; for (int i = 0; i < f.Length; i++) { if (hay > 0) { f[i] = b[l]; l = (l + 1) % b.Length; hay--; } else { f[i] = 0; lleno = false; } } } return n; }
    }
    public readonly Mesa Mesa = new(); readonly Cola cola = new(); WasapiOut sal; string app; float original = 1; Process guardian; float[] tmp = new float[9600]; public bool Puesto => app != null; public string Fallo; public volatile SinVoz Voz; /* karaoke: quita la voz antes de los efectos */ public volatile Oido Sale; /* quien quiera oir lo mismo que se oye */ public volatile bool Quieta; /* la cancion esta en pausa */
    public float Ganancia => Puesto && Bajada ? 1 / Resto : 1; public float Medida;

    static void PorSesion(string app, Func<float, float> f)
    {
        using var en = new MMDeviceEnumerator(); foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) using (d) { var ss = d.AudioSessionManager.Sessions; for (int i = 0; i < ss.Count; i++) using (var s = ss[i]) { try { using var p = Process.GetProcessById((int)s.GetProcessID); if (string.Equals(p.ProcessName, app, StringComparison.OrdinalIgnoreCase)) s.SimpleAudioVolume.Volume = f(s.SimpleAudioVolume.Volume); } catch (ArgumentException) { } } }
    }
    /// Lo mismo, pero sin recorrer cada vez todas las sesiones del PC: las de esa app se guardan unos segundos.
    static readonly object kg = new(); static string gApp; static long gHasta; static readonly System.Collections.Generic.List<AudioSessionControl> gSes = new();
    static float Leido(string app)
    {
        lock (kg)
        {
            long ya = Environment.TickCount64; if (gApp != app || ya > gHasta)
            {
                foreach (var s in gSes) s.Dispose(); gSes.Clear(); gApp = app; using var en = new MMDeviceEnumerator(); foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) using (d) { var ss = d.AudioSessionManager.Sessions; for (int i = 0; i < ss.Count; i++) { var s = ss[i]; bool es = false; try { using var p = Process.GetProcessById((int)s.GetProcessID); es = string.Equals(p.ProcessName, app, StringComparison.OrdinalIgnoreCase); } catch (ArgumentException) { } if (es) gSes.Add(s); else s.Dispose(); } }
                gHasta = ya + (gSes.Count > 0 ? 8000 : 4000);
            }
            float v = -1; try { foreach (var s in gSes) v = Math.Max(v, s.SimpleAudioVolume.Volume); } catch (System.Runtime.InteropServices.COMException) { gHasta = 0; } return v;
        }
    }
    public static float Volumen(string app) { float v = -1; PorSesion(app, x => { v = Math.Max(v, x); return x; }); return v; }
    /// Baja y sube el volumen de la plataforma que toca dentro de Aureola: lo hace su propia ventana, sin tocar el mezclador de Windows.
    public static Func<float, bool> DeWeb; public static Func<float> WebDice; long bajado; /// Ya esta bajada la app de verdad? Hasta entonces no se amplifica ni se saca nada: seria un golpe de sonido.
    bool Bajada { get { if (app == "web" && MathF.Abs((WebDice?.Invoke() ?? 0) - Resto) > Resto * 0.2f) { bajado = Stopwatch.GetTimestamp(); return false; } return Stopwatch.GetElapsedTime(bajado).TotalSeconds > 0.15; } }
    static Intermedio puesto; static readonly object uno = new();
    /// El volumen de verdad de una app, aunque ahora este bajada por los efectos. -1 si no tiene sonido.
    public static float Real(string a) { lock (uno) { if (puesto?.app == a) return puesto.original; float v = Leido(a); return v >= 0 && Debe().TryGetValue(a, out var d) && v >= 0 && v <= d * Resto * 1.6f ? d : v; } }
    public static void Ajustar(string a, float v) { lock (uno) { if (puesto?.app == a) { puesto.original = v; Deber(a, v); PorSesion(a, _ => v * Resto); } else PorSesion(a, _ => v); } }
    public bool Entrar(string nombre) { if (app == nombre) return true; lock (uno) { bool si = Poner(nombre); puesto = si ? this : null; return si; } }
    public void Salir() { if (app == null && sal == null) return; lock (uno) { Quitar(); puesto = null; } }
    bool Poner(string nombre)
    {
        Quitar();
        try
        {
            if (nombre == "web") { if (DeWeb?.Invoke(Resto) != true) { Fallo = "esta plataforma no deja tocar su sonido"; return false; } original = 1; sal = new WasapiOut(AudioClientShareMode.Shared, true, 30); sal.Init(cola); sal.Play(); app = nombre; bajado = Stopwatch.GetTimestamp(); Fallo = null; return true; }
            float v = -1; PorSesion(nombre, x => { v = Math.Max(v, x); return x; }); if (v <= 0) { Fallo = "esa app no tiene sonido abierto"; return false; } if (Debe().TryGetValue(nombre, out var real) && v <= real * Resto * 1.6f) v = real; original = v; Deber(nombre, v); // si quedo bajada de antes, su volumen de verdad es el apuntado
            if (guardian is not { HasExited: false }) try { guardian = Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--guardian {Environment.ProcessId}") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception e) { Diario.Apuntar("guardian", e); }
            sal = new WasapiOut(AudioClientShareMode.Shared, true, 30); sal.Init(cola); sal.Play(); app = nombre; PorSesion(nombre, _ => original * Resto); bajado = Stopwatch.GetTimestamp(); Fallo = null; return true;
        }
        catch (Exception e) { Fallo = e.Message; Diario.Apuntar("efectos", e); Quitar(); return false; }
    }
    /// Las muestras ya vienen a su nivel original.
    public void Suena(ReadOnlySpan<float> s) { if (!Puesto || !Bajada) return; if (tmp.Length < s.Length) tmp = new float[s.Length * 2]; s.CopyTo(tmp); if (Voz is { } vo) { bool callada = true; for (int i = 0; i < s.Length; i += 7) if (MathF.Abs(tmp[i]) > 1e-5f) { callada = false; break; } if (callada && Quieta) Array.Clear(tmp, 0, s.Length); /* en pausa, lo que falta por sonar espera dentro */ else vo.Pasar(tmp, s.Length); } Mesa.Pasar(tmp, s.Length); Sale?.Meter(tmp.AsSpan(0, s.Length), 2); Medida = 0; for (int i = 0; i < s.Length; i++) Medida = Math.Max(Medida, Math.Abs(tmp[i])); cola.Meter(tmp, s.Length); }
    void Quitar()
    {
        if (app == "web") { DeWeb?.Invoke(1); app = null; } else if (app != null) { Devolver(app, original); app = null; }
        try { sal?.Dispose(); } catch { } sal = null; try { if (guardian is { HasExited: false } && Debe().Count == 0) { guardian.Kill(); guardian = null; } } catch { }
    }
    // Lo que se le debe a cada app. Windows recuerda el volumen de una app cerrada: si se cierra bajada, se le devuelve en cuanto vuelva a abrir.
    static readonly object kn = new(); static System.Collections.Generic.Dictionary<string, float> debe;
    static System.Collections.Generic.Dictionary<string, float> Debe() { lock (kn) { try { return JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, float>>(File.ReadAllText(Nota)); } catch (IOException) { return new(); } catch (JsonException) { return new(); } } }
    static void Deber(string a, float v) { lock (kn) { var d = Debe(); if (v > 0) d[a] = v; else d.Remove(a); debe = d; Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Nota, JsonSerializer.Serialize(d)); } }
    static bool Devolver(string a, float v) { try { int n = 0; PorSesion(a, x => { n++; return x <= v * Resto * 1.6f ? v : x; }); if (n == 0) return false; Deber(a, 0); return true; } catch (Exception e) { Diario.Apuntar("devolver volumen", e); return false; } }
    /// Devuelve lo que se pueda. True si ya no se debe nada a nadie.
    public static bool Reponer() { debe ??= Debe(); if (debe.Count == 0) return true; bool todo = true; foreach (var (a, v) in debe.ToArray()) todo &= Devolver(a, v); return todo; }
    /// Espera a que Aureola termine y salda lo pendiente, aunque la app de musica tarde en volver a abrirse.
    public static void Guardian(int pid) { try { using var p = Process.GetProcessById(pid); p.WaitForExit(); } catch (ArgumentException) { } Thread.Sleep(300); for (int i = 0; i < 20000; i++) { debe = null; if (Reponer()) return; Thread.Sleep(2000); } }
    public void Dispose() => Salir();
}
