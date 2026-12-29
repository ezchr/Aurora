using System;
using System.Drawing;
using System.Numerics;
using Vortice.Direct2D1;

namespace Aureola;

/// El aspecto de los menus que salen del reproductor: el mismo material, colores, letra y esquinas que el diseno que este puesto.
public sealed class Traje
{
    public Color Fondo = Color.FromArgb(40, 38, 48), Dentro, Tinta = Color.White, Acento, SobreAcento, Placa = Color.FromArgb(44, 41, 54); public bool Vidrio, Marco_, Claro, Redonda, Todo, Mayus; /* Marco_: una caja de un material con otra dentro */
    public float R = 18, Borde; /* Borde: ancho del marco */ public int Esquina = 1; /* 0 recta, 1 normal, 2 pastilla */ public string Letra; public float K = 1, Baja; public Action<Dibujo, float, float, float, Oido, double> Adorno; /* d, ancho, alto de la cabecera, alto, oido, reloj */ public Action<Dibujo, float> Encima; /* lo que sobresale por arriba */ public float Muesca; /* mordiscos a los lados, a esta altura */

    static Color Mz(Color a, Color b, float t) => Escritorio.Mezcla(a, b, t); static readonly Color B = Color.White, N = Color.Black;
    static float Luz(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255;
    /// Un acento que se lea: claro sobre oscuro y oscuro sobre claro.
    static Color Legible(Color c, bool sobreClaro) { for (int i = 0; i < 8; i++) { float l = Luz(c); if (sobreClaro ? l > 0.45f : l < 0.55f) c = Mz(c, sobreClaro ? N : B, 0.14f); else break; } return c; }

    public static Traje De(int diseno, Vector3[] pal)
    {
        Color c1 = Paleta.Rgb(pal[1]), c2 = Paleta.Rgb(pal[3]), c3 = Paleta.Rgb(pal[4]); var t = new Traje { Acento = Legible(c1, false) }; void Oscuro(Color f) { t.Fondo = f; t.Placa = Mz(f, B, 0.09f); } void Papel(Color dentro, Color tinta) { t.Dentro = dentro; t.Tinta = tinta; t.Claro = true; t.Placa = Mz(dentro, tinta, 0.07f); t.Acento = Legible(c1, true); }
        void Barras(Dibujo d, float w, float y, Oido o, float alto, int n, Func<float, Color> col, float g = 0.55f) { float p = (w - 24) / n; for (int i = 0; i < n; i++) { int q = i * 60 / n; float v = (o.Izq[q] + o.Der[q]) / 2, a = 2 + alto * v; d.Caja(12 + i * p, y - a, p * g, a, p * g / 2, col(i / (float)n), 0.8f); } }
        switch (diseno)
        {
            case 1: Oscuro(Color.FromArgb(17, 16, 20)); t.R = 22; t.Redonda = true; t.Adorno = (d, w, c, al, o, r) => { for (int i = 0; i < 13; i++) d.Aro(w - 40, c / 2, 20 + i * 9, B, 0.035f + 0.05f * o.Izq[Math.Min(63, i * 4)], 1); d.Punto(w - 40, c / 2, 13, Mz(c1, N, 0.35f), 0.35f); }; break;
            case 2: t.Fondo = Mz(c3, Color.FromArgb(30, 28, 36), 0.62f); Papel(Color.FromArgb(243, 236, 222), Color.FromArgb(38, 32, 50)); t.Marco_ = true; t.Borde = 6; t.R = 18; t.Letra = "Caveat Brush"; t.K = 1.22f; t.Todo = true; t.Adorno = (d, w, c, al, o, r) => { d.Caja(6, c - 7, w - 12, 5, 0, c1); d.Caja(6, c - 2, w - 12, 3, 0, Mz(c1, c2, 0.5f)); d.Caja(6, c + 1, w - 12, 2, 0, c2); }; break;
            case 3: Oscuro(Mz(c2, Color.FromArgb(14, 13, 18), 0.86f)); t.R = 30; t.Redonda = true; t.Esquina = 2; t.Adorno = (d, w, c, al, o, r) => { for (int i = 0; i < 60; i++) { float a = -1.45f + i / 59f * 2.9f, v = (o.Izq[Math.Abs(i - 30) * 2] + o.Der[Math.Abs(i - 30) * 2]) / 2; float x = w / 2 + MathF.Sin(a) * (w / 2 - 14); d.Caja(x - 1, c - 3 - 3 - 10 * v, 2, 3 + 10 * v, 1, Mz(c1, c2, i / 59f), 0.5f); } }; break;
            case 4: t.Vidrio = true; t.R = 34; t.Esquina = 2; t.Redonda = true; break;
            case 5: Papel(Mz(c1, B, 0.12f), Color.FromArgb(22, 18, 28)); t.Fondo = t.Dentro; t.R = 4; t.Esquina = 0; t.Letra = "Bebas Neue"; t.K = 1.2f; t.Baja = 1; t.Mayus = true; t.Acento = Color.FromArgb(22, 18, 28); t.SobreAcento = Mz(c1, B, 0.35f); t.Adorno = (d, w, c, al, o, r) => d.Caja(16, c - 4, w - 32, 3, 0, t.Tinta, 0.85f); break;
            case 6: t.Vidrio = true; t.R = 28; break;
            case 7: t.Fondo = Mz(c3, Color.FromArgb(120, 74, 46), 0.55f); Papel(Color.FromArgb(242, 232, 212), Color.FromArgb(58, 34, 22)); t.Marco_ = true; t.Borde = 7; t.R = 26; t.Letra = "Limelight"; t.K = 0.96f; t.Adorno = (d, w, c, al, o, r) => { float v = (float)((Math.Sin(r * 0.35) + 1) / 2); for (int i = 0; i <= 40; i++) d.Caja(18 + i * (w - 36) / 40, c - (i % 5 == 0 ? 9 : 6), 1.3f, i % 5 == 0 ? 7 : 4, 0, t.Tinta, 0.5f); d.Caja(18 + v * (w - 38), c - 12, 2.4f, 11, 1, Color.FromArgb(214, 44, 36), 0.9f); }; break;
            case 8: Papel(Color.FromArgb(247, 240, 226), Color.FromArgb(34, 28, 44)); t.Fondo = t.Dentro; t.R = 12; t.Letra = "Bebas Neue"; t.K = 1.2f; t.Baja = 1; t.Mayus = true; t.Muesca = 1; t.Adorno = (d, w, c, al, o, r) => { d.Caja(10, 0, w - 20, 5, 0, Mz(c1, N, 0.12f)); for (int i = 0; i < w / 12 - 2; i++) d.Caja(15 + i * 12, c - 2, 6, 1.6f, 0.8f, t.Tinta, 0.35f); }; break;
            case 9: t.Fondo = Color.FromArgb(206, 204, 198); t.Dentro = Color.FromArgb(14, 14, 18); t.Marco_ = true; t.Borde = 9; t.R = 16; t.Esquina = 0; t.Letra = "VT323"; t.K = 1.32f; t.Todo = true; t.Mayus = true; t.Tinta = Mz(c1, B, 0.62f); t.Placa = Color.FromArgb(40, 40, 50); t.Adorno = (d, w, c, al, o, r) => { int n = c < 50 ? 17 : 34, f = c < 50 ? 4 : 3; float x0 = c < 50 ? w / 2 : 14, p = (w - 14 - x0) / n; for (int i = 0; i < n; i++) { int q = i * 60 / n, h = (int)MathF.Round((o.Izq[q] + o.Der[q]) / 2 * f); for (int j = 0; j < f; j++) d.Caja(x0 + i * p, c - 6 - j * 5, p - 2, 3.4f, 0.8f, j < h ? Mz(c1, c2, j / (float)f) : Color.FromArgb(34, 34, 42), j < h ? 0.55f : 0.55f); } }; break;
            case 10: Papel(Color.FromArgb(250, 247, 240), Color.FromArgb(40, 36, 60)); t.Fondo = t.Dentro; t.R = 4; t.Esquina = 0; t.Letra = "Caveat Brush"; t.K = 1.22f; t.Todo = true; t.Encima = (d, w) => { d.Girar(Hoja.Mg + w / 2, Hoja.Mg, 1, 1, 0.035f); d.Mancha(Mz(c2, B, 0.35f), 0.78f, new Vector2[] { new(-52, -11), new(50, -12), new(54, -4), new(49, 3), new(53, 11), new(-50, 12), new(-54, 4), new(-50, -3) }); d.Recto(); }; break;
            case 11: Oscuro(Mz(c3, Color.FromArgb(14, 13, 18), 0.82f)); t.R = 24; t.Adorno = (d, w, c, al, o, r) => { const int M = 48; for (int k = 1; k >= 0; k--) { var p = new Vector2[M * 2]; for (int i = 0; i < M; i++) { float u = i / (M - 1f), v = (o.Izq[Math.Min(63, (int)(MathF.Abs(u - 0.5f) * 90))]), a = (1.5f + 22 * v) * MathF.Sin(u * MathF.PI) * (1 + k * 0.5f), on = MathF.Sin(u * 13 + (float)r * 1.6f + k) * 3 * (k + 1); p[i] = new(u * w, c * 0.5f - a + on); p[2 * M - 1 - i] = new(u * w, c * 0.5f + a + on); } d.Mancha(k == 0 ? c1 : c2, k == 0 ? 0.22f : 0.14f, p); } }; break;
            case 12: t.Vidrio = true; t.R = 32; break;
            case 13: t.Vidrio = true; t.R = 36; break;
            default: Oscuro(Mz(c1, Color.FromArgb(14, 13, 18), 0.86f)); t.R = 20; t.Adorno = (d, w, c, al, o, r) => Barras(d, w, c - 2, o, 18, 56, u => Mz(c1, c2, u)); break;
        }
        if (t.Vidrio) { t.Placa = Color.FromArgb(54, 52, 64); t.Acento = Color.White; } if (t.SobreAcento.IsEmpty) t.SobreAcento = Luz(t.Acento) > 0.5f ? Color.FromArgb(22, 17, 28) : Color.White; return t;
    }
}
