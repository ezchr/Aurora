using System;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace Aureola;

/// Cinco colores de una portada, en OKLab, ordenados por tono para que el degradado no salte.
public static class Paleta
{
    public static readonly Vector3[] Propia = Hex("#ff5d8f", "#ff9e5e", "#ffd76b", "#54d6c4", "#6f7bff");

    public static Vector3[] Hex(params string[] h) => h.Select(x => Lab(ColorTranslator.FromHtml(x))).ToArray();
    static float Lin(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    static float Gam(float c) { c = Math.Clamp(c, 0, 1); return c <= 0.0031308f ? 12.92f * c : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f; }

    public static Vector3 Lab(Color c)
    {
        float r = Lin(c.R / 255f), g = Lin(c.G / 255f), b = Lin(c.B / 255f);
        float l = MathF.Cbrt(0.41222147f * r + 0.53633254f * g + 0.05144599f * b), m = MathF.Cbrt(0.2119035f * r + 0.68069955f * g + 0.10739696f * b), s = MathF.Cbrt(0.08830246f * r + 0.28171884f * g + 0.6299787f * b);
        return new(0.21045426f * l + 0.79361779f * m - 0.00407205f * s, 1.9779985f * l - 2.42859221f * m + 0.45059371f * s, 0.02590404f * l + 0.78277177f * m - 0.80867577f * s);
    }

    public static Color Rgb(Vector3 v)
    {
        float l = v.X + 0.39633778f * v.Y + 0.21580376f * v.Z, m = v.X - 0.10556135f * v.Y - 0.06385417f * v.Z, s = v.X - 0.08948418f * v.Y - 1.29148555f * v.Z;
        l = l * l * l; m = m * m * m; s = s * s * s;
        int B(float x) => (int)MathF.Round(Gam(x) * 255);
        return Color.FromArgb(B(4.07674166f * l - 3.30771159f * m + 0.23096993f * s), B(-1.268438f * l + 2.6097574f * m - 0.3413194f * s), B(-0.00419609f * l - 0.70341861f * m + 1.7076147f * s));
    }

    public static Vector3[] De(Android.Graphics.Bitmap portada)
    {
        var px = new int[1600]; using (var chica = Android.Graphics.Bitmap.CreateScaledBitmap(portada, 40, 40, true)!) chica.GetPixels(px, 0, 40, 0, 0, 40, 40);
        var p = new Vector3[1600]; var peso = new float[1600];
        for (int i = 0; i < 1600; i++)
        {
            p[i] = Lab(Color.FromArgb(px[i]));
            float croma = MathF.Sqrt(p[i].Y * p[i].Y + p[i].Z * p[i].Z);
            peso[i] = 0.02f + croma * croma * 30 * Math.Clamp(p[i].X * 1.6f, 0, 1); // manda el color, no el fondo gris
        }
        // Semillas lejos unas de otras y luego k-medias.
        var c = new Vector3[5]; c[0] = p[Array.IndexOf(peso, peso.Max())];
        for (int k = 1; k < 5; k++)
        {
            float mejor = -1;
            for (int i = 0; i < 1600; i++) { float d = float.MaxValue; for (int q = 0; q < k; q++) d = Math.Min(d, Vector3.DistanceSquared(p[i], c[q])); d *= peso[i]; if (d > mejor) { mejor = d; c[k] = p[i]; } }
        }
        for (int vuelta = 0; vuelta < 12; vuelta++)
        {
            var s = new Vector3[5]; var w = new float[5];
            for (int i = 0; i < 1600; i++) { int m = 0; for (int k = 1; k < 5; k++) if (Vector3.DistanceSquared(p[i], c[k]) < Vector3.DistanceSquared(p[i], c[m])) m = k; s[m] += p[i] * peso[i]; w[m] += peso[i]; }
            for (int k = 0; k < 5; k++) if (w[k] > 0) c[k] = s[k] / w[k];
        }
        float viva = c.Max(v => MathF.Sqrt(v.Y * v.Y + v.Z * v.Z));
        for (int k = 0; k < 5; k++)
        {   // Como luz: mas claro y mas vivo que en papel. Una portada gris da luz de plata, no colores inventados.
            float croma = MathF.Sqrt(c[k].Y * c[k].Y + c[k].Z * c[k].Z), quiere = viva < 0.035f ? croma : Math.Clamp(croma * 1.35f, 0.1f, 0.24f);
            float f = croma > 0.004f ? quiere / croma : 1;
            c[k] = new(Math.Clamp(0.5f + c[k].X * 0.36f, 0.6f, 0.86f), c[k].Y * f, c[k].Z * f);
        }
        return c.OrderBy(v => MathF.Atan2(v.Z, v.Y)).ToArray();
    }
}
