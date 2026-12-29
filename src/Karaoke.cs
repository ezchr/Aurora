using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Vortice.Direct2D1;

namespace Aureola;

/// La pantalla de cantar: la linea de ahora en grande, rellenandose palabra a palabra, con la de antes y las que vienen. Se dibuja sobre el fondo.
/// Todo sale del segundo de la cancion, asi que se puede saltar, pausar o volver atras.
public sealed class Tablado : IDisposable
{
    const string Tipo = "Segoe UI Variable Display"; const float Tam = 92, Paso = 1.14f; const int Peso = 800; readonly Dibujo d;
    sealed class Fila { public string S; public float An; public (double A, double B, float X0, float X1)[] P; }
    sealed class Verso { public double T, Fin, Entra; public int I; public Fila[] F; public string Trad = ""; public float K = 1; }
    List<Verso> v = new(); Letra de; string[] deTrad; bool deCon; float deAn; ID2D1Bitmap1 foto; int fotoSerie = -99; public string Que = "";
    public Tablado(Dibujo d) { this.d = d; }

    /// Cuando pasa a ser la de ahora: algo antes de cantarse, para poder leerla, pero nunca antes de que acabe la anterior.
    void Montar(Letra l, bool con, float an)
    {
        if (ReferenceEquals(l, de) && ReferenceEquals(l?.Trad, deTrad) && con == deCon && an == deAn) return; de = l; deTrad = l?.Trad; deCon = con; deAn = an; v = new(); if (l == null) return; for (int i = 0; i < l.Lineas.Count; i++)
        {
            string s = l.Lineas[i].S.Trim(); if (s == "") continue; var x = new Verso { I = i, T = l.Lineas[i].T, Fin = l.Lineas[i].T + l.Canta(i) }; x.Entra = v.Count == 0 ? x.T - 4 : Math.Min(x.T - 0.05, Math.Max(v[^1].Fin, x.T - 1.1)); if (con && deTrad != null && i < deTrad.Length) x.Trad = deTrad[i]; Partir(x, s, l.Canta(i), an); v.Add(x);
        }
    }
    void Partir(Verso x, string s, double dura, float an)
    {
        var w = s.Split(' ', StringSplitOptions.RemoveEmptyEntries); float esp = d.Ancho("a a", Tam, Peso) - d.Ancho("aa", Tam, Peso); var wi = w.Select(q => d.Ancho(q, Tam, Peso)).ToArray(); double tot = w.Sum(Letrero.Peso), ac = 0; float todo = wi.Sum() + esp * (w.Length - 1); int nf = Math.Clamp((int)MathF.Ceiling(todo / an), 1, 3); float meta = Math.Max(todo / nf * 1.06f, wi.Max()); var fs = new List<List<int>> { new() }; float va = 0;
        for (int i = 0; i < w.Length; i++) { if (fs[^1].Count > 0 && va + esp + wi[i] > meta && fs.Count < nf) { fs.Add(new()); va = 0; } va += (fs[^1].Count > 0 ? esp : 0) + wi[i]; fs[^1].Add(i); }
        x.F = fs.Select(f => { var r = new Fila { S = string.Join(" ", f.Select(i => w[i])), P = new (double, double, float, float)[f.Count] }; float px = 0; for (int k = 0; k < f.Count; k++) { int i = f[k]; double a = x.T + dura * ac / tot; ac += Letrero.Peso(w[i]); r.P[k] = (a, x.T + dura * ac / tot, px, px + wi[i]); px += wi[i] + esp; } r.An = d.Ancho(r.S, Tam, Peso); return r; }).ToArray(); x.K = Math.Min(1, an / x.F.Max(f => f.An));
    }
    /// Un color de la portada, siempre claro y vivo, para que lo cantado se distinga de lo que falta.
    public static Color Vivo(Vector3[] pal, int i) { var l = pal[i]; float k = MathF.Sqrt(l.Y * l.Y + l.Z * l.Z), q = k < 0.012f ? 0 : 0.135f / k; return Paleta.Rgb(new(0.86f, l.Y * q, l.Z * q)); }
    static float Sua(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); } static float Alto(Verso x, bool grande) => x.F.Length * Tam * Paso * x.K * (grande ? 1 : 0.56f) + (grande && x.Trad != "" ? 58 : 0);
    /// Donde va cada linea cuando la de ahora es k.
    (float Y, float S, float A) Sitio(int j, int k, float y0)
    {
        if (j == k) return (y0, 1, 1); float y = y0; if (j > k) { y += Alto(v[k], true) / 2 + 46; for (int i = k + 1; i < j; i++) y += Alto(v[i], false) + 26; return (y + Alto(v[j], false) / 2, 0.56f, j == k + 1 ? 0.62f : j == k + 2 ? 0.34f : 0); } y -= Alto(v[k], true) / 2 + 40; for (int i = k - 1; i > j; i--) y -= Alto(v[i], false) + 26; return (y - Alto(v[j], false) / 2, 0.56f, j == k - 1 ? 0.24f : 0);
    }

    public void Pintar(ID2D1Bitmap1 destino, int W, int H, Cancion c, Letra l, double t, Vector3[] pal, Oido o, Dueto duo, Ajustes aj, string estado)
    {
        float e = H / 1080f, an = W / e; if (an < 1300) { e = W / 1300f; an = 1300; } float al = H / e, y0 = al * 0.50f; Color B = Color.White, c1 = Vivo(pal, 1), c2 = Vivo(pal, 4); if (Math.Abs(c1.R - c2.R) + Math.Abs(c1.G - c2.G) + Math.Abs(c1.B - c2.B) < 90) c2 = Vivo(pal, 0); if (duo != null && (duo.Clave != c.Clave || duo.Quien.Length < 2 || l == null || duo.De.Length != l.Lineas.Count)) duo = null; d.Empezar(destino, e, false); Montar(l, aj.Traducir, an - 260);
        for (int i = 0; i < 60; i++) { float q = 1 - i / 60f; d.Dc.FillRectangle(new Vortice.RawRectF(0, 0, an, 210 * q), d.Tinta(Color.Black, 0.0085f)); d.Dc.FillRectangle(new Vortice.RawRectF(0, al - 190 * q, an, al), d.Tinta(Color.Black, 0.0085f)); }
        // arriba, que suena y como va la voz
        if (c.Serie != fotoSerie) { fotoSerie = c.Serie; foto?.Dispose(); foto = null; if (c.Portada != null) foto = d.Subir(c.Portada); } float tx = 56; if (foto != null) { d.Foto(foto, 56, 44, 84, 84, 14); tx = 162; } d.Texto(c.Titulo, tx, 44, an * 0.5f, 44, 32, 700, 0, B, 1, 0.5f); d.Texto(c.Artista, tx, 86, an * 0.5f, 34, 23, 500, 0, B, 0.72f, 0.5f); if (estado != "") d.Texto(estado, an - 756, 62, 700, 40, 22, 600, 2, B, 0.75f, 0.5f);
        if (c.Duracion > 0) { float p = (float)Math.Clamp(t / c.Duracion, 0, 1); d.Caja(56, al - 40, an - 112, 5, 2.5f, B, 0.20f); d.Caja(56, al - 40, Math.Max(5, (an - 112) * p), 5, 2.5f, c1, 0.95f); }
        if (v.Count == 0) { Que = "sin letra"; float la = 1 + 0.02f * o.Bombo; string ti = c.Titulo; float k = Math.Min(1, (an - 260) / Math.Max(1, d.Ancho(ti, 120, Peso))); d.Girar(an / 2, y0 - 40, k * la, k * la, 0); d.Texto(ti, -3000, -80, 6000, 160, 120, Peso, 1, B, 1, 0.5f); d.Recto(); d.Texto(l == null ? Di("Esta canción no tiene letra con tiempos. La música va sin voz igual.") : "", 100, y0 + 60, an - 200, 50, 28, 500, 1, B, 0.75f, 0.5f); d.Acabar(); return; }

        int cur = Math.Max(0, v.FindLastIndex(x => x.Entra <= t)); float u = cur == 0 ? 1 : Sua((float)((t - v[cur].Entra) / 0.42)); Que = $"línea {cur + 1} de {v.Count}"; bool espera = t < v[cur].T - 0.05; double hueco = v[cur].T - (cur > 0 ? v[cur - 1].Fin : 0);
        // si ya acabo y falta mucho para la siguiente, se va apagando
        float cansa = t > v[cur].Fin + 1.5 && (cur + 1 >= v.Count || v[cur + 1].Entra > t + 0.5) ? 1 - 0.6f * Sua((float)((t - v[cur].Fin - 1.5) / 1.2)) : 1;
        for (int j = Math.Max(0, cur - 2); j <= Math.Min(v.Count - 1, cur + 3); j++)
        {
            var a = Sitio(j, cur, y0); if (u < 1) { var z = Sitio(j, cur - 1, y0); a = (z.Y + (a.Y - z.Y) * u, z.S + (a.S - z.S) * u, z.A + (a.A - z.A) * u); } if (a.A < 0.01f) continue; var x = v[j]; int quien = duo != null ? Math.Clamp(duo.Ve[x.I], 0, duo.Quien.Length - 1) : 0; Color co = (quien & 1) == 0 ? c1 : c2; float ce = Math.Clamp((a.S - 0.56f) / 0.44f, 0, 1), alfa = a.A * (j == cur ? cansa : 1); Una(x, an / 2, a.Y, a.S, alfa, ce, t, co, j < cur, o);
            if (duo != null && ce > 0.02f) { string no = duo.Quien[quien].Nombre; float w = d.Ancho(no, 22, 650) + 36, yy = a.Y - Alto(x, true) / 2 - 58; d.Caja((an - w) / 2, yy, w, 38, 19, co, 0.92f * ce * alfa); d.Texto(no, (an - w) / 2, yy, w, 38, 22, 650, 1, Color.FromArgb(20, 16, 26), ce * alfa); }
        }
        if (espera && hueco > 4)
        {   // cuenta atras: tres puntos que se apagan uno por segundo
            double fa = v[cur].T - t; float yy = y0 - Alto(v[cur], true) / 2 - (duo != null ? 100 : 62), ap = Sua(u); for (int i = 0; i < 3; i++) { float q = (float)Math.Clamp(fa - i, 0, 1), r = 9 + 5 * Sua(q); d.Punto(an / 2 + (i - 1) * 46, yy, r, B, (0.18f + 0.72f * Sua(q)) * ap); } if (fa > 6) d.Texto($"{(int)Math.Ceiling(fa)}", an / 2 - 60, yy - 72, 120, 48, 30, 700, 1, B, 0.7f * ap, 0.4f);
        }
        d.Acabar();
    }
    void Una(Verso x, float cx, float cy, float s, float a, float ce, double t, Color co, bool pasada, Oido o)
    {
        float K = s * x.K, alto = Tam * Paso * K, y = cy - (x.F.Length * alto + (x.Trad != "" ? 58 * ce : 0)) / 2 + alto / 2; bool canta = t >= x.T && t < x.Fin; foreach (var f in x.F)
        {
            d.Girar(cx, y, K, K, 0); float x0 = -f.An / 2; d.Texto(f.S, -3000, -Tam, 6000, Tam * 2, Tam, Peso, 1, Color.White, a * (1 - 0.56f * ce), 0.55f); if (ce > 0.01f && t >= x.T && !pasada)
            {
                float h = 0; foreach (var (pa, pb, p0, p1) in f.P) { if (t >= pb) h = p1 + 8; else if (t > pa) { h = p0 + (p1 - p0) * (float)((t - pa) / Math.Max(0.05, pb - pa)); break; } else break; } if (h > 0) { d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(x0 - 20, -Tam, x0 + h, Tam), AntialiasMode.PerPrimitive); d.Texto(f.S, -3000, -Tam, 6000, Tam * 2, Tam, Peso, 1, co, a * ce); d.Dc.PopAxisAlignedClip(); }
            }
            y += alto;
        }
        d.Recto(); if (x.Trad != "" && ce > 0.02f) d.Texto(x.Trad, cx - 1400, y - alto / 2 + 8, 2800, 50, 34, 500, 1, Color.White, 0.80f * a * ce, 0.55f);
    }
    public void Dispose() { foto?.Dispose(); foto = null; }
}
