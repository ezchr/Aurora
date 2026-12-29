using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Vortice.Direct2D1;

namespace Aureola;

/// Un dibujo sencillo para reconocer cada plataforma de un vistazo.
public static class Logos
{
    static readonly Color B = Color.White;
    public static void Pinta(Dibujo d, string id, float x, float y, float r, float a = 1)
    {
        void Placa(Color c) => d.Caja(x - r, y - r, r * 2, r * 2, r * 0.46f, c, a);
        switch (id)
        {
            case "spotify" or "sdk":
                d.Punto(x, y, r, Color.FromArgb(30, 215, 96), a); var t = Color.FromArgb(18, 18, 18); d.Arco(x - r * 0.05f, y + r * 0.95f, r * 1.30f, -0.50f, 0.52f, t, a, r * 0.17f); d.Arco(x - r * 0.05f, y + r * 0.98f, r * 0.98f, -0.54f, 0.56f, t, a, r * 0.15f); d.Arco(x - r * 0.05f, y + r * 1.00f, r * 0.68f, -0.62f, 0.64f, t, a, r * 0.13f);
                if (id == "sdk") { d.Punto(x + r * 0.72f, y + r * 0.72f, r * 0.46f, Color.FromArgb(24, 22, 30), a); d.Caja(x + r * 0.46f, y + r * 0.67f, r * 0.52f, r * 0.12f, 1, B, a); d.Caja(x + r * 0.66f, y + r * 0.46f, r * 0.12f, r * 0.52f, 1, B, a); } break;
            case "ytm": d.Punto(x, y, r, Color.FromArgb(255, 20, 50), a); d.Aro(x, y, r * 0.58f, B, a, r * 0.11f); d.Mancha(B, a, new Vector2[] { new(x - r * 0.20f, y - r * 0.32f), new(x + r * 0.34f, y), new(x - r * 0.20f, y + r * 0.32f) }); break;
            case "soundcloud": Placa(Color.FromArgb(255, 110, 20)); for (int i = 0; i < 4; i++) { float h = r * new[] { 0.34f, 0.56f, 0.50f, 0.78f }[i]; d.Caja(x - r * 0.74f + i * r * 0.17f, y + r * 0.36f - h, r * 0.10f, h, r * 0.05f, B, a); } d.Mancha(B, a, Nube(x, y, r)); break;
            case "amazon": Placa(Color.FromArgb(28, 190, 214)); d.Mancha(B, a, new Vector2[] { new(x - r * 0.24f, y - r * 0.60f), new(x + r * 0.40f, y - r * 0.18f), new(x - r * 0.24f, y + r * 0.24f) }); d.Arco(x, y - r * 0.35f, r * 0.95f, MathF.PI + 0.62f, MathF.PI - 0.56f, B, a, r * 0.13f); d.Mancha(B, a, new Vector2[] { new(x + r * 0.34f, y + r * 0.34f), new(x + r * 0.68f, y + r * 0.30f), new(x + r * 0.62f, y + r * 0.62f) }); break;
            case "apple": Placa(Color.FromArgb(250, 48, 88)); foreach (float dx in new[] { -0.34f, 0.30f }) { d.Punto(x + r * dx, y + r * (dx < 0 ? 0.42f : 0.30f), r * 0.21f, B, a); d.Caja(x + r * (dx + 0.12f), y - r * (dx < 0 ? 0.42f : 0.54f), r * 0.11f, r * 0.86f, 1, B, a); } d.Mancha(B, a, new Vector2[] { new(x - r * 0.22f, y - r * 0.46f), new(x + r * 0.53f, y - r * 0.62f), new(x + r * 0.53f, y - r * 0.34f), new(x - r * 0.22f, y - r * 0.18f) }); break;
            case "deezer": Placa(Color.FromArgb(150, 70, 255)); for (int i = 0; i < 5; i++) for (int j = 0; j < new[] { 1, 3, 2, 4, 2 }[i]; j++) d.Caja(x - r * 0.68f + i * r * 0.28f, y + r * 0.40f - j * r * 0.26f, r * 0.23f, r * 0.18f, r * 0.05f, B, a); break;
            case "mia": Placa(Color.FromArgb(92, 100, 128)); d.Punto(x - r * 0.14f, y + r * 0.38f, r * 0.24f, B, a); d.Caja(x, y - r * 0.55f, r * 0.12f, r * 0.94f, 1, B, a); d.Caja(x, y - r * 0.55f, r * 0.42f, r * 0.17f, 1, B, a); break;
            default: d.Punto(x, y, r, Color.FromArgb(30, 27, 38), a); for (int i = 0; i < 30; i++) { float q = i / 30f; var c = Vector3.Lerp(Paleta.Propia[(int)(q * 5)], Paleta.Propia[((int)(q * 5) + 1) % 5], q * 5 % 1); d.Arco(x, y, r * 0.62f, q * MathF.Tau, (q + 0.05f) * MathF.Tau, Paleta.Rgb(c), a, r * 0.26f); } break;
        }
    }
    static Vector2[] Nube(float x, float y, float r) { var p = new List<Vector2> { new(x - r * 0.04f, y + r * 0.36f), new(x - r * 0.04f, y - r * 0.44f) }; for (int i = 0; i <= 10; i++) { float a = -2.0f + i * 0.26f; p.Add(new(x + r * 0.18f + MathF.Sin(a + 0.5f) * r * 0.32f, y - r * 0.18f - MathF.Cos(a + 0.5f) * r * 0.32f)); } for (int i = 0; i <= 10; i++) { float a = 0.1f + i * 0.30f; p.Add(new(x + r * 0.52f + MathF.Sin(a) * r * 0.24f, y + r * 0.12f - MathF.Cos(a) * r * 0.24f)); } return p.ToArray(); }
}
