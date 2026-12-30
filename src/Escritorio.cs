using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using Vortice.Direct2D1;

namespace Aureola;

/// Los reproductores y los relojes del escritorio. Solo dibuja; no sabe de ventanas.
public sealed class Escritorio : IDisposable
{
    public const int An = 1000, Al = 500, RelojAn = 760, RelojAl = 260;
    public static readonly string[] Disenos = { "Horizonte", "Vinilo", "Casete", "Órbita", "Cápsula", "Cartel", "Tarjeta", "Radio", "Boleto", "Consola", "Polaroid", "Cinta", "Cristal", "Vitrina" };
    public static readonly string[] Relojes = { "Fino", "Cartel", "Agujas", "Digital", "En palabras", "Arco del día", "Cristal" };
    public readonly List<(RectangleF Zona, string Orden)> Zonas = new(); public Vector2 Raton = new(-1, -1); public bool Encima, Gusta; public float Volumen = -1, Tirando = -1, Arrastra = -1; public double Soltado; /* Arrastra: por donde lleva el raton la linea de avance, 0..1; Soltado: cuanto falta para volver a creer a la app, que tarda un momento en saltar */ /* -1: no hay nada que ajustar; Tirando: mientras se arrastra */
    const string UI = "Segoe UI Variable Display"; static readonly Color B = Color.White, Tinta = Color.FromArgb(22, 18, 28);
    ID2D1Bitmap1 foto, halo; int serie = -1; readonly float[] barras = new float[72]; float giro, brazo; Dibujo d, dDe; Cancion c; Oido o; Color c1, c2, c3; float va; string pulsado; double pulso;

    public void Pulsar(string orden) { pulsado = orden; pulso = 0.22; }
    public Surtido Lados = new(); readonly Estampas est = new(); public int Estampadas => est.Van; bool conCristal;
    /// Las piezas de cristal de cada diseno: x, y, ancho, alto, redondeo.
    static readonly Dictionary<int, (float X, float Y, float W, float H, float R)[]> Piezas = new() { [4] = new[] { (230f, 208f, 540f, 84f, 42f) }, [6] = new[] { (354f, 20f, 292f, 460f, 28f) }, [12] = new[] { (24f, 64f, 252f, 372f, 28f), (294f, 34f, 412f, 432f, 36f), (724f, 64f, 252f, 372f, 28f) }, [13] = new[] { (130f, 176f, 740f, 176f, 40f) } };
    public static bool EsCristal(int diseno) => Piezas.ContainsKey(diseno);
    public static void Molde(Dibujo d, int diseno, Surtido s = null) { foreach (var p in Piezas[diseno]) d.Caja(p.X, p.Y, p.W, p.H, p.R, B); if (s == null || diseno == 12) return; var z = Sitios[diseno]; if (s.HayAntes) d.Caja(z.Ax, z.Ay, z.W, z.H, 22, B); if (s.HayLuego) d.Caja(z.Sx, z.Sy, z.W, z.H, 22, B); }
    /// Donde van la de antes y la que sigue en cada diseno, y su tamano. Cristal (12) ya tiene un panel para eso.
    static readonly (float Ax, float Ay, float Sx, float Sy, float W, float H)[] Sitios = { (124, 372, 508, 372, 368, 60), (584, 386, 584, 442, 330, 50), (230, 434, 506, 434, 264, 54), (24, 186, 732, 186, 244, 58), (230, 306, 506, 306, 264, 58), (36, 222, 722, 222, 242, 58), (92, 221, 664, 221, 244, 58), (190, 420, 506, 420, 304, 56), (170, 384, 506, 384, 324, 58), (210, 424, 506, 424, 284, 56), (612, 58, 612, 118, 290, 54), (60, 16, 660, 16, 280, 54), default, (130, 366, 506, 366, 364, 60) };
    /// Lo que de verdad ocupa cada diseno dentro de su ventana, con la de antes y la que sigue.
    static readonly RectangleF[] Cuerpos = { new(124, 118, 752, 314), new(120, 70, 794, 424), new(224, 78, 552, 412), new(24, 26, 952, 450), new(230, 200, 540, 166), new(36, 22, 928, 456), new(92, 20, 816, 460), new(184, 50, 636, 428), new(166, 132, 670, 312), new(206, 90, 588, 392), new(226, 18, 680, 432), new(40, 14, 920, 454), new(24, 34, 952, 432), new(130, 110, 740, 318) }; public static RectangleF Cuerpo(int diseno) => Cuerpos[Math.Clamp(diseno, 0, Cuerpos.Length - 1)];
    readonly float[] vecA = new float[2]; readonly string[] vecK = new string[2];
    public static void MoldeReloj(Dibujo d, DateTime h) { var l = d.Capa(h.ToString("H:mm"), "Bebas Neue", 236, 400, false, 6); var m = l.Metrics; d.Dc.DrawTextLayout(new Vector2((RelojAn - m.WidthIncludingTrailingWhitespace) / 2 + 3, 104 - m.Height / 2 + 8), l, d.Tinta(B)); }
    /// Sin cristal de verdad (en las muestras pequenas) se insinua.
    const float Aro = 142; float orb;
    /// El anillo de avance de Orbita: se pulsa en cualquier punto de la vuelta para ir ahi.
    public static bool EnAro(RectangleF z, Vector2 p) { float l = Vector2.Distance(p, new(z.X + z.Width / 2, z.Y + z.Height / 2)); return l <= z.Width / 2 && l >= z.Width / 2 - 28; }
    public static float Vuelta(RectangleF z, Vector2 p) { float a = MathF.Atan2(p.X - z.X - z.Width / 2, z.Y + z.Height / 2 - p.Y) / MathF.Tau; return a < 0 ? a + 1 : a; }
    /// Que parte de la cancion es ese punto de la linea de avance. antes: por donde iba el arrastre, para que al pasar por lo alto del anillo no salte del final al principio.
    public static float Parte(RectangleF z, string o, Vector2 p, float antes = -1)
    {
        float a = o == "aro" ? Vuelta(z, p) : o == "ir" ? (p.X - z.X) / z.Width : (p.X - 100) / 800; /* la cinta entera */ if (o == "aro" && antes >= 0 && MathF.Abs(a - antes) > 0.5f) a = antes > 0.5f ? 1 : 0; return Math.Clamp(a, 0, 0.995f);
    }
    /// Mientras se arrastra: el minuto al que se va a ir, junto a la linea.
    void Globo()
    {
        var li = nuevas.Find(z => z.Item2 is "ir" or "aro" or "ir1" or "ir2"); if (li.Item2 == null || c.Duracion <= 0) return; var z = li.Item1; float x, y, az = va * MathF.Tau; if (li.Item2 == "aro") { x = z.X + z.Width / 2 + MathF.Sin(az) * (Aro + 26); y = z.Y + z.Height / 2 - MathF.Cos(az) * (Aro + 26); } else if (li.Item2 == "ir") { x = z.X + z.Width * va; y = z.Y + z.Height / 2 - 34; } else { x = 100 + 800 * va; y = z.Y - 24; }
        string s = Hora(Voy); float w = d.Ancho(s, 15, 700) + 26; x = Math.Clamp(x, w / 2 + 4, An - w / 2 - 4); y = Math.Clamp(y, 18, Al - 18); d.Caja(x - w / 2, y - 15, w, 30, 15, Color.FromArgb(20, 18, 26), 0.92f); d.Marco(x - w / 2 + .5f, y - 14.5f, w - 1, 29, 14.5f, B, 0.25f, 1); d.Texto(s, x - w / 2, y - 15, w, 30, 15, 700, 1, B);
    }
    void Fingir(int diseno) { if (conCristal) return; foreach (var p in Piezas[diseno]) { d.Caja(p.X, p.Y, p.W, p.H, p.R, B, 0.17f); d.Marco(p.X + 1, p.Y + 1, p.W - 2, p.H - 2, p.R, B, 0.5f, 2); } }

    public void Reproductor(Dibujo dib, Cancion can, Oido oi, Vector3[] pal, int diseno, double dt, bool cristal = false)
    {
        conCristal = cristal; d = dib; c = can; o = oi; if (c == null) { lock (Zonas) Zonas.Clear(); return; }
        if (!ReferenceEquals(d, dDe)) { dDe = d; serie = -1; est.Soltar(); } /* el dibujo se levanto de nuevo: las imagenes de antes ya no valen */ if (c.Serie != serie) { foto?.Dispose(); halo?.Dispose(); foto = halo = null; serie = c.Serie; if (c.Portada != null) { foto = d.Subir(c.Portada); halo = d.Halo(c.Portada); } }
        c1 = Paleta.Rgb(pal[1]); c2 = Paleta.Rgb(pal[3]); c3 = Paleta.Rgb(pal[4]); if (Soltado > 0 && ((Soltado -= dt) <= 0 || Math.Abs(c.Ahora - Arrastra * c.Duracion) < 1.2)) { Soltado = 0; Arrastra = -1; } va = c.Duracion > 0 ? Arrastra >= 0 ? Arrastra : (float)(c.Ahora / c.Duracion) : 0; pulso -= dt; if (c.Sonando) giro = (giro + (float)dt * 3.5f) % MathF.Tau; brazo += ((c.Sonando ? 1 : 0) - brazo) * (float)(1 - Math.Exp(-dt * 6));
        for (int i = 0; i < barras.Length; i++) { float q = c.Sonando ? Banda(i * 63f / (barras.Length - 1)) : 0; barras[i] += (q - barras[i]) * 0.5f; }
        nuevas.Clear();
        switch (Math.Clamp(diseno, 0, Disenos.Length - 1)) { case 1: Vinilo(); break; case 2: Casete(); break; case 3: Orbita(); break; case 4: Capsula(); break; case 5: Cartel(); break; case 6: Tarjeta(); break; case 7: Radio(); break; case 8: Boleto(); break; case 9: Consola(); break; case 10: Polaroid(); break; case 11: CintaOnda(); break; case 12: TresCristales(); break; case 13: Vitrina(); break; default: Horizonte(); break; }
        d.Recto(); if (Lados.Junto && diseno != 12) Vecinos(Math.Clamp(diseno, 0, Disenos.Length - 1), dt); if (Volumen >= 0) Medidor(Math.Clamp(diseno, 0, Disenos.Length - 1), dt); BotonFuente(Math.Clamp(diseno, 0, Disenos.Length - 1)); if (Arrastra >= 0 && Soltado <= 0) Globo(); var mov = nuevas.FindAll(z => z.Item2 == "mover"); nuevas.RemoveAll(z => z.Item2 == "mover"); nuevas.AddRange(mov); /* gana la primera zona: arrastrar va siempre por debajo de los botones */ lock (Zonas) { Zonas.Clear(); Zonas.AddRange(nuevas); Encima = false; foreach (var z in Zonas) if (z.Zona.Contains(Raton.X, Raton.Y)) Encima = true; }
    }
    readonly List<(RectangleF, string)> nuevas = new();

    // ---- piezas comunes ----
    float Banda(float b) { int i = Math.Clamp((int)b, 0, 63); return (o.Izq[i] + o.Der[i]) / 2; }
    /// Por donde va la cancion, o por donde ira si se suelta el raton ahora.
    double Voy => Arrastra >= 0 && c.Duracion > 0 ? Arrastra * c.Duracion : c.Ahora;
    static string Hora(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
    public static Color Mezcla(Color a, Color b, float t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    bool Dentro(float x, float y, float w, float h) => new RectangleF(x, y, w, h).Contains(Raton.X, Raton.Y);
    void Zona(float x, float y, float w, float h, string q) => nuevas.Add((new RectangleF(x, y, w, h), q));
    float Toque(string q) => pulsado == q && pulso > 0 ? 1 - 0.14f * MathF.Sin((float)(pulso / 0.22) * MathF.PI) : 1;
    void Portada(float x, float y, float t, float r, float sombra = 1)
    {
        for (int i = 6; i > 0 && sombra > 0; i--) d.Caja(x - i, y - i + 6, t + i * 2, t + i * 2, r + i, Color.Black, 0.05f * sombra);
        if (foto != null) d.Foto(foto, x, y, t, t, r); else { d.Caja(x, y, t, t, r, Mezcla(c1, Color.Black, 0.55f)); for (int i = 0; i < 9; i++) { float a = t * (0.09f + 0.42f * Banda(i * 7)), p = t * 0.08f; d.Caja(x + t / 2 + (i - 4) * p - p * 0.24f, y + t / 2 - a / 2, p * 0.48f, a, p * 0.24f, Mezcla(c1, c2, i / 8f), 0.95f); } }
        d.Marco(x + .5f, y + .5f, t - 1, t - 1, r, B, 0.14f, 1);
    }
    void Halo(float cx, float cy, float r) { if (halo != null) { r *= 1 + 0.08f * o.Bombo; d.Foto(halo, cx - r, cy - r, r * 2, r * 2, 0, 0.50f + 0.35f * o.Bombo); } }
    /// Texto que se encoge un poco y, si no basta, se corta con puntos.
    void Rotulo(string s, string f, float tam, int peso, float x, float y, float max, int ali, Color col, float a = 1, float sombra = 0, float aire = 0)
    {
        if (string.IsNullOrEmpty(s)) return; float w = d.Capa(s, f, tam, peso, false, aire).Metrics.WidthIncludingTrailingWhitespace; if (w > max) { tam *= Math.Max(0.62f, max / w); w = d.Capa(s, f, tam, peso, false, aire).Metrics.WidthIncludingTrailingWhitespace; while (w > max && s.Length > 3) { s = s[..^2].TrimEnd('…', ' ') + "…"; w = d.Capa(s, f, tam, peso, false, aire).Metrics.WidthIncludingTrailingWhitespace; } }
        var l = d.Capa(s, f, tam, peso, false, aire); float px = ali == 0 ? x : ali == 1 ? x + (max - w) / 2 : x + max - w, h = l.Metrics.Height; if (sombra > 0) { d.Letras(px, y - h / 2 + 1.5f, l, Color.Black, a * sombra * 0.5f); d.Letras(px, y - h / 2 + 3.5f, l, Color.Black, a * sombra * 0.25f); } d.Letras(px, y - h / 2, l, col, a);
    }
    void Salto(float x, float y, string q, Color col, float k = 1)
    {
        float r = 20 * k; bool e = Dentro(x - r, y - r, r * 2, r * 2); int s = q == "sig" ? 1 : -1; k *= Toque(q); if (e) d.Punto(x, y, r, col, 0.14f); float a = e ? 1 : 0.85f;
        d.Poligono(col, a, new(x - 6 * s * k, y - 6 * k), new(x + 3 * s * k, y), new(x - 6 * s * k, y + 6 * k)); d.Caja(s > 0 ? x + 5 * k : x - 7.6f * k, y - 7 * k, 2.6f * k, 14 * k, 1.3f * k, col, a); Zona(x - r, y - r, r * 2, r * 2, q);
    }
    void Play(float x, float y, float r, Color fondo, Color tinta, bool redondo = true)
    {
        bool e = Dentro(x - r, y - r, r * 2, r * 2); float k = Toque("pausa"), u = r / 25 * k; if (redondo) d.Punto(x, y, (e ? r + 1.5f : r) * k, e ? Mezcla(fondo, B, 0.35f) : fondo); else if (e) d.Punto(x, y, r, tinta, 0.14f);
        if (c.Sonando) { d.Caja(x - 7.5f * u, y - 8.5f * u, 5 * u, 17 * u, 1.6f * u, tinta); d.Caja(x + 2.5f * u, y - 8.5f * u, 5 * u, 17 * u, 1.6f * u, tinta); } else d.Poligono(tinta, 1, new(x - 5 * u, y - 8 * u), new(x + 8.5f * u, y), new(x - 5 * u, y + 8 * u)); Zona(x - r, y - r, r * 2, r * 2, "pausa");
    }
    void Mandos(float cx, float cy, Color fondo, Color tinta, Color sueltos, float k = 1) { Salto(cx - 58 * k, cy, "ant", sueltos, k); Play(cx, cy, 24 * k, fondo, tinta); Salto(cx + 58 * k, cy, "sig", sueltos, k); }
    void Corazon(float x, float y, Color col)
    {
        bool e = Dentro(x - 15, y - 15, 30, 30); float k = Toque("gusta") * 1.05f; var p = new Vector2[22]; for (int i = 0; i < 22; i++) { float t = i / 22f * MathF.Tau, s = MathF.Sin(t); p[i] = new(x + 0.50f * k * 16 * s * s * s, y - 0.50f * k * (13 * MathF.Cos(t) - 5 * MathF.Cos(2 * t) - 2 * MathF.Cos(3 * t) - MathF.Cos(4 * t))); }
        if (Gusta) d.Mancha(Mezcla(c1, Color.FromArgb(255, 80, 110), 0.6f), 1, p); else d.Trazo(p, true, col, e ? 1 : 0.7f, 1.8f); Zona(x - 15, y - 15, 30, 30, "gusta");
    }
    void Lista(float x, float y, Color col) { bool e = Dentro(x - 15, y - 15, 30, 30); for (int i = 0; i < 3; i++) { d.Caja(x - 5, y - 7 + i * 6, 14, 2, 1, col, e ? 1 : 0.7f); d.Punto(x - 9, y - 6 + i * 6, 1.4f, col, e ? 1 : 0.7f); } Zona(x - 15, y - 15, 30, 30, "biblioteca"); }
    void Mandas(float x, float y, Color col) { bool e = Dentro(x - 15, y - 15, 30, 30); for (int i = 0; i < 3; i++) { d.Caja(x - 9, y - 7 + i * 7, 18, 1.8f, 0.9f, col, e ? 1 : 0.6f); d.Punto(x - 9 + new[] { 5, 13, 8 }[i], y - 6.1f + i * 7, 3, col, e ? 1 : 0.8f); } Zona(x - 15, y - 15, 30, 30, "ajustes"); }
    void Extras(float x, float y, Color col, float paso = 34) { Corazon(x, y, col); Lista(x + paso, y, col); Mandas(x + paso * 2, y, col); }
    void Avance(float x, float y, float w, Color lleno, Color vacio, float g = 4) { bool e = Dentro(x - 6, y - 12, w + 12, 24) || Arrastra >= 0; if (e) g *= 1.5f; d.Caja(x, y - g / 2, w, g, g / 2, vacio, 0.28f); d.Caja(x, y - g / 2, Math.Max(g, w * va), g, g / 2, lleno); if (e) d.Punto(x + w * va, y, g + 2, B); if (c.Duracion > 0) Zona(x, y - 12, w, 24, "ir"); }

    /// Dos fichas al lado del reproductor: la de antes y la que sigue. Se pulsan para ir a ellas.
    void Vecinos(int dis, double dt)
    {
        var z = Sitios[dis]; bool vidrio = conCristal && Piezas.ContainsKey(dis), espejo = z.Ay == z.Sy;
        for (int i = 0; i < 2; i++)
        {
            bool sig = i == 1; if (sig ? !Lados.HayLuego : !Lados.HayAntes) { vecK[i] = null; continue; } var p = sig ? Lados.Luego : Lados.Antes; string q = sig ? "sigue" : "antes", k = p?.Clave ?? ""; if (vecK[i] != k) { vecK[i] = k; vecA[i] = 0; } float a = vecA[i] += (1 - vecA[i]) * (float)(1 - Math.Exp(-dt * 6));
            float x = sig ? z.Sx : z.Ax, y = sig ? z.Sy : z.Ay, w = z.W, h = z.H, m = 8, t = h - 2 * m; bool en = Dentro(x, y, w, h), der = sig && espejo; float toque = Toque(q) < 1 ? 0.10f : 0;
            if (vidrio) { if (en || toque > 0) d.Caja(x, y, w, h, 22, B, 0.12f + toque); } else { d.Caja(x, y, w, h, 18, Color.FromArgb(16, 13, 22), en ? 0.66f : 0.50f); d.Marco(x + .5f, y + .5f, w - 1, h - 1, 18, B, (en ? 0.36f : 0.14f) + toque, 1); }
            float fx = der ? x + w - m - t : x + m, tx = der ? x + 16 : x + m + t + 12, tw = w - t - m - 28, ty = y + h / 2 - 1, u = Math.Min(1, h / 58), dx = (1 - a) * (sig ? 9 : -9); int ali = der ? 2 : 0; Rotulo(!sig ? Di("ANTES") : Lados.Segura || p == null ? Di("SIGUE") : Di("QUIZÁ SIGUE"), UI, 9.5f, 700, tx, ty - 17 * u, tw, ali, Mezcla(c1, B, 0.62f), 0.95f, 0.5f, 1.1f);
            if (p == null) { float l = 0.10f + 0.07f * MathF.Sin(giro * 5); d.Caja(fx, y + m, t, t, 10, B, l); d.Caja(der ? tx + tw - 130 : tx, ty - 5, 130, 9, 4.5f, B, l); d.Caja(der ? tx + tw - 80 : tx, ty + 10, 80, 7, 3.5f, B, l); }
            else { Mini(p.Foto, fx, y + m, t, 10, a); d.Texto(p.Titulo, tx + dx, ty - 10.5f * u, tw, 19, 14 * u, 650, ali, B, a, 0.5f); d.Texto(p.Artista, tx + dx, ty + 8 * u - (1 - u) * 14, tw, 17, 12 * u, 500, ali, B, 0.74f * a, 0.5f); }
            if (en) { float cx = fx + t / 2, cy = y + m + t / 2; int s = sig ? 1 : -1; d.Caja(fx, y + m, t, t, 10, Color.Black, 0.5f); d.Poligono(B, 1, new(cx - 6 * s, cy - 7), new(cx + 4 * s, cy), new(cx - 6 * s, cy + 7)); d.Caja(sig ? cx + 5 : cx - 7.6f, cy - 7.5f, 2.6f, 15, 1.3f, B); } Zona(x, y, w, h, q);
        }
    }

    /// Donde va el volumen en cada diseno: x del altavoz, y, largo de la barra, y si va sobre algo claro.
    static readonly (float X, float Y, float W, bool Claro)[] SitioVol = { (382, 320, 104, false), (806, 158, 90, false), (252, 394, 52, false), (334, 470, 116, false), (640, 188, 112, false), (342, 70, 92, false), (388, 56, 88, false), (480, 364, 236, true), (690, 346, 86, true), (632, 168, 76, false), (676, 446, 124, false), (752, 442, 110, false), (428, 445, 128, false), (742, 315, 78, false) };
    /// El boton que dice donde suena la musica y despliega el menu: x, y del centro, a que lado se alinea (0, 1, 2), alto, y si va sobre algo claro.
    /// Largo: cabe escribir «Canciones» en el segundo boton, el del menu con lo escuchado, lo de Spotify para ti y tus listas.
    static readonly (float X, float Y, int Ali, float H, bool Claro, bool Largo)[] SitioFue = { (372, 133, 0, 26, false, true), (584, 157, 0, 26, false, false), (500, 96, 1, 22, false, true), (532, 470, 0, 26, false, true), (244, 188, 0, 26, false, true), (334, 104, 0, 26, false, true), (382, 272, 0, 26, false, false), (774, 268, 2, 24, true, true), (636, 170, 2, 20, false, false), (612, 168, 2, 22, false, false), (612, 206, 0, 26, false, true), (284, 442, 2, 26, false, false), (500, 230, 1, 26, false, false), (836, 242, 2, 24, false, false) };
    public (string Id, string Nombre) Fuente = ("", ""); public bool FuenteAbierta, MusicaAbierta; float flecha, flecha2;
    void BotonFuente(int dis)
    {
        var z = SitioFue[dis]; string no = Fuente.Nombre != "" ? Fuente.Nombre : string.IsNullOrEmpty(c.App) ? Di("Elegir dónde suena") : c.App; bool lar = z.Largo; float tw = Math.Min(dis is 1 or 6 or 8 or 9 or 12 ? 92 : 136, d.Ancho(no, 12.5f, 600)), w1 = tw + z.H + 27, w2 = lar ? d.Ancho(Di("Canciones"), 12.5f, 600) + z.H + 27 : z.H + 22, w = w1 + 6 + w2, y = z.Y, ali = z.Ali, cx = z.X; if (dis == 3 && Volumen < 0) { ali = 1; cx = 500; } float x = ali == 0 ? cx : ali == 1 ? cx - w / 2 : cx - w; Color t = z.Claro ? Color.FromArgb(52, 34, 24) : B; flecha += ((FuenteAbierta ? 1 : 0) - flecha) * 0.3f; flecha2 += ((MusicaAbierta ? 1 : 0) - flecha2) * 0.3f;
        bool Pildora(float px, float pw, bool abierta, float fl, string q) { bool en = Dentro(px, y - z.H / 2, pw, z.H) || abierta; if (z.Claro) d.Caja(px, y - z.H / 2, pw, z.H, z.H / 2, t, en ? 0.20f : 0.11f); else { d.Caja(px, y - z.H / 2, pw, z.H, z.H / 2, Color.FromArgb(16, 13, 22), en ? 0.72f : 0.50f); d.Marco(px + .5f, y - z.H / 2 + .5f, pw - 1, z.H - 1, z.H / 2, B, en ? 0.42f : 0.18f, 1); } float fx = px + pw - 13, k = 1 - 2 * fl; d.Trazo(new Vector2[] { new(fx - 4, y - 2 * k), new(fx, y + 2 * k), new(fx + 4, y - 2 * k) }, false, t, 0.9f, 1.8f); nuevas.Insert(0, (new RectangleF(px, y - z.H / 2, pw, z.H), q)); return en; }
        bool e1 = Pildora(x, w1, FuenteAbierta, flecha, "fuente"); Logos.Pinta(d, Fuente.Id, x + z.H / 2 + 1, y, z.H * 0.33f); d.Texto(no, x + z.H + 3, y - z.H / 2, tw + 3, z.H - 1, 12.5f, 600, 0, t, e1 ? 1 : 0.92f);
        float x2 = x + w1 + 6; bool e2 = Pildora(x2, w2, MusicaAbierta, flecha2, "musica"); float ix = x2 + z.H / 2 + 1, al2 = e2 ? 1 : 0.92f; for (int i = 0; i < 3; i++) d.Caja(ix - 6, y - 5 + i * 4, i == 2 ? 5 : 8, 1.6f, 0.8f, t, al2); d.Punto(ix + 3.4f, y + 4, 2.2f, t, al2); d.Caja(ix + 4.3f, y - 4.5f, 1.4f, 8.5f, 0.7f, t, al2); if (lar) d.Texto(Di("Canciones"), x2 + z.H + 3, y - z.H / 2, w2 - z.H - 20, z.H - 1, 12.5f, 600, 0, t, al2);
    }
    float vumetro, volVe = -1, sobre;
    /// La barra dice dos cosas: hasta donde esta el volumen (lo claro) y cuanto esta sonando ahora mismo (lo que se mueve).
    void Medidor(int dis, double dt)
    {
        var z = SitioVol[dis]; float x = z.X, y = z.Y, w = z.W, bx = x + 20, meta = Tirando >= 0 ? Tirando : Volumen; volVe = volVe < 0 ? meta : volVe + (meta - volVe) * (float)(1 - Math.Exp(-dt * 18)); float suena = c.Sonando ? Math.Clamp(MathF.Pow(Math.Max(0, o.Nivel), 0.55f) * 1.25f, 0, 1) : 0; vumetro += (suena - vumetro) * (float)(1 - Math.Exp(-dt * (suena > vumetro ? 22 : 7)));
        bool en = Dentro(bx - 8, y - 13, w + 16, 26) || Tirando >= 0, alt = Dentro(x - 12, y - 13, 24, 26); sobre += ((en ? 1 : 0) - sobre) * (float)(1 - Math.Exp(-dt * 14)); Color t = z.Claro ? Color.FromArgb(52, 38, 34) : B, viva = z.Claro ? Mezcla(c1, Color.Black, 0.22f) : Mezcla(Mezcla(c1, c2, 0.35f), B, 0.22f); float g = 5 + 2.5f * sobre, so = z.Claro ? 0 : 0.35f, v = volVe;
        void Altavoz(Color co, float a, float dy) { d.Caja(x - 8, y - 3 + dy, 5, 6, 1, co, a); d.Poligono(co, a, new(x - 5, y - 2.5f + dy), new(x + 1, y - 7 + dy), new(x + 1, y + 7 + dy), new(x - 5, y + 2.5f + dy)); if (v <= 0) d.Trazo(new Vector2[] { new(x + 4, y - 4 + dy), new(x + 11, y + 4 + dy) }, false, co, a, 1.8f); else { d.Arco(x + 1, y + dy, 5, 0.9f, 2.24f, co, a, 1.7f); if (v > 0.5f) d.Arco(x + 1, y + dy, 9, 0.8f, 2.34f, co, a, 1.7f); } }
        if (so > 0) { Altavoz(Color.Black, so, 1.5f); d.Caja(bx, y - g / 2 + 1.5f, w, g, g / 2, Color.Black, so * 0.6f); } Altavoz(t, alt ? 1 : 0.85f, 0);
        d.Caja(bx, y - g / 2, w, g, g / 2, t, 0.24f); if (v > 0) { float l = Math.Max(g, w * v); d.Caja(bx, y - g / 2, l, g, g / 2, t, z.Claro ? 0.42f : 0.55f); if (vumetro > 0.01f) d.Caja(bx, y - g / 2, Math.Max(g, l * vumetro), g, g / 2, viva); } if (sobre > 0.02f) { d.Punto(bx + w * v, y, 2 + 5 * sobre, t); if (en) d.Texto(MathF.Round(v * 100) + " %", bx + w + 9, y - 8, 44, 16, 11.5f, 700, 0, t, sobre, z.Claro ? 0 : 0.8f); }
        Zona(bx - 8, y - 13, w + 16, 26, "volumen"); Zona(x - 12, y - 13, 24, 26, "callar");
    }

    // ---- disenos ----
    void Horizonte()
    {   // La barra de avance es el espectro: lo sonado va en color.
        const float X = 124, Y = 128, T = 214; float k = 1 + 0.018f * o.Bombo, t = T * k; Halo(X + T / 2, Y + T / 2 + 8, T * 1.05f); Portada(X + (T - t) / 2, Y + (T - t) / 2, t, 20); Zona(X, Y, T, T, "mover");
        float x = X + T + 34, w = An - x - 124, by = Y + 124, pa = w / 72; Rotulo(c.Titulo, UI, 34, 650, x, Y + 41, w, 0, B, 1, 0.9f); Rotulo(c.Artista, UI, 18, 450, x, Y + 76, w, 0, B, 0.8f, 0.9f); bool e = Dentro(x, by - 26, w, 52);
        for (int i = 0; i < 72; i++) { float a = 4 + 44 * barras[i], u = (i + .5f) / 72; bool ido = u <= va; d.Caja(x + i * pa, by - a / 2, pa - 2.6f, a, (pa - 2.6f) / 2, ido ? Mezcla(c1, c2, u) : B, ido ? 1 : e ? 0.45f : 0.30f); }
        if (c.Duracion > 0) { d.Texto(Hora(Voy), x, by + 26, 80, 18, 12.5f, 500, 0, B, 0.75f, 0.8f); d.Texto(Hora(c.Duracion), x + w - 80, by + 26, 80, 18, 12.5f, 500, 2, B, 0.75f, 0.8f); Zona(x, by - 26, w, 52, "ir"); }
        Mandos(x + w / 2, Y + 192, Mezcla(c1, B, 0.25f), Tinta, B); Extras(x + w - 77, Y + 192, B);
    }
    void Vinilo()
    {
        const float CX = 300, CY = 250, R = 176; Halo(CX, CY, R * 1.45f); for (int i = 5; i > 0; i--) d.Punto(CX, CY + 6, R + i * 2, Color.Black, 0.06f); d.Punto(CX, CY, R, Color.FromArgb(17, 16, 20));
        for (int i = 0; i < 26; i++) { float r = 78 + i * 3.7f; d.Aro(CX, CY, r, B, 0.028f + 0.055f * Banda(i * 2.4f), 1); }
        for (int i = 0; i < 2; i++) { d.Girar(CX, CY, 1, 1, 0.65f + i * MathF.PI); for (int q = 0; q < 7; q++) d.Mancha(B, 0.014f, new Vector2[] { new(74, 0), new(R - 3, -34 + q * 4.5f), new(R - 3, 34 - q * 4.5f) }); } // el brillo se queda quieto mientras el disco gira
        d.Girar(CX, CY, 1, 1, giro); if (foto != null) d.Foto(foto, -70, -70, 140, 140, 70); else { d.Punto(0, 0, 70, Mezcla(c1, Color.Black, 0.2f)); d.Caja(-4, -62, 8, 30, 4, c2); } d.Recto(); d.Aro(CX, CY, 70, Color.Black, 0.5f, 2); d.Punto(CX, CY, 6, Color.FromArgb(200, 200, 206)); d.Punto(CX, CY, 2.5f, Color.FromArgb(30, 28, 34)); Zona(CX - 120, CY - 120, 240, 240, "mover");
        float an = 0.06f + brazo * (0.27f + 0.33f * va); var p0 = new Vector2(CX + R + 34, CY - 150); d.Punto(p0.X, p0.Y, 19, Color.FromArgb(58, 56, 64)); d.Punto(p0.X, p0.Y, 11, Color.FromArgb(214, 214, 220)); var di = new Vector2(-MathF.Sin(an), MathF.Cos(an)); var co = p0 + di * 176; var pu = co + new Vector2(-MathF.Sin(an + 0.4f), MathF.Cos(an + 0.4f)) * 44; d.Trazo(new[] { p0, co, pu }, false, Color.FromArgb(222, 222, 228), 1, 5); d.Trazo(new[] { pu - (pu - co) * 0.35f, pu }, false, Color.FromArgb(70, 68, 78), 1, 13);
        float x = 584, w = 330; Rotulo(c.Titulo, UI, 36, 650, x, 194, w, 0, B, 1, 0.9f); Rotulo(c.Artista, UI, 19, 450, x, 232, w, 0, B, 0.8f, 0.9f); Avance(x, 276, w, Mezcla(c1, B, 0.15f), B); d.Texto(Hora(Voy), x, 288, 80, 18, 12.5f, 500, 0, B, 0.75f, 0.8f); d.Texto(Hora(c.Duracion), x + w - 80, 288, 80, 18, 12.5f, 500, 2, B, 0.75f, 0.8f); Mandos(x + 82, 340, Mezcla(c1, B, 0.25f), Tinta, B); Extras(x + w - 77, 340, B);
    }
    void Casete()
    {
        const float X = 230, Y = 82, W = 540, H = 336; Halo(500, 250, 330); for (int i = 6; i > 0; i--) d.Caja(X - i, Y - i + 6, W + 2 * i, H + 2 * i, 22 + i, Color.Black, 0.05f); var cu = Mezcla(c3, Color.FromArgb(30, 28, 36), 0.62f); d.Caja(X, Y, W, H, 20, cu); d.Marco(X + 1, Y + 1, W - 2, H - 2, 20, B, 0.16f, 1.5f); foreach (var (x, y) in new[] { (X + 18, Y + 18), (X + W - 18, Y + 18), (X + 18, Y + H - 18), (X + W - 18, Y + H - 18) }) { d.Punto(x, y, 6, Color.Black, 0.4f); d.Caja(x - 4, y - 0.8f, 8, 1.6f, 0.8f, B, 0.5f); }
        d.Caja(X + 38, Y + 28, W - 76, 214, 12, Color.FromArgb(243, 236, 222)); d.Caja(X + 38, Y + 100, W - 76, 13, 0, c1); d.Caja(X + 38, Y + 113, W - 76, 9, 0, Mezcla(c1, c2, 0.5f)); d.Caja(X + 38, Y + 122, W - 76, 6, 0, c2); Rotulo(c.Titulo, "Caveat Brush", 36, 400, X + 58, Y + 54, W - 200, 0, Color.FromArgb(38, 32, 50)); Rotulo(c.Artista, "Caveat Brush", 22, 400, X + 58, Y + 84, W - 200, 0, Color.FromArgb(38, 32, 50), 0.75f); d.Texto(Hora(Voy) + (c.Duracion > 0 ? " / " + Hora(c.Duracion) : ""), X + W - 170, Y + 44, 112, 22, 14, 600, 2, Color.FromArgb(38, 32, 50), 0.8f); Zona(X + 38, Y + 28, W - 76, 70, "mover");
        float wy = Y + 180; d.Caja(X + 118, Y + 138, W - 236, 84, 42, Color.FromArgb(24, 22, 30)); foreach (int s in new[] { -1, 1 }) { float cx = 500 + s * 96, r = 26 + 20 * MathF.Sqrt(s < 0 ? 1 - va : va); d.Recorta(X + 122, Y + 140, W - 244, 80); d.Punto(cx, wy, r, Color.FromArgb(74, 52, 46)); for (int q = 0; q < 4; q++) d.Aro(cx, wy, r - 3 - q * 4, Color.Black, 0.2f, 1); d.FinRecorte(); d.Punto(cx, wy, 21, Color.FromArgb(240, 238, 232)); d.Punto(cx, wy, 12, Color.FromArgb(24, 22, 30)); d.Girar(cx, wy, 1, 1, -giro * 0.8f); for (int q = 0; q < 6; q++) { float a = q * MathF.Tau / 6; d.Trazo(new[] { new Vector2(MathF.Cos(a) * 11, MathF.Sin(a) * 11), new Vector2(MathF.Cos(a) * 17, MathF.Sin(a) * 17) }, false, Color.FromArgb(240, 238, 232), 1, 4); d.Trazo(new[] { new Vector2(MathF.Cos(a) * 14, MathF.Sin(a) * 14), new Vector2(MathF.Cos(a) * 20, MathF.Sin(a) * 20) }, false, Color.FromArgb(120, 116, 118), 1, 1.5f); } d.Recto(); }
        for (int i = 0; i < 17; i++) { float a = 4 + 40 * Banda(i * 3.6f); d.Caja(500 - 34 + i * 4.1f, wy - a / 2, 2.6f, a, 1.3f, Mezcla(c1, c2, i / 16f)); } d.Mancha(Mezcla(cu, Color.Black, 0.22f), 1, new Vector2[] { new(X + 96, Y + H), new(X + 116, Y + H - 74), new(X + W - 116, Y + H - 74), new(X + W - 96, Y + H) }); Avance(X + 58, Y + 232, W - 116, Mezcla(c1, Color.Black, 0.12f), Color.FromArgb(38, 32, 50)); Mandos(500, Y + H - 38, Mezcla(c1, B, 0.25f), Tinta, B, 0.9f); Corazon(X + 30, Y + H - 62, B); Lista(X + 58, Y + H - 62, B); Mandas(X + W - 32, Y + H - 62, B);
    }
    void Orbita()
    {
        const float CX = 500, CY = 206, R = 116; Halo(CX, CY, R * 2.1f); for (int i = 0; i < 96; i++) { float a = i / 96f * MathF.Tau, v = barras[Math.Abs(i * 2 - 96) * 71 / 96], h = 5 + 38 * v; bool ido = i / 96f <= va; d.Girar(CX, CY, 1, 1, a); d.Caja(-2, -R - 18 - h, 4, h, 2, ido ? Mezcla(c1, c2, i / 96f) : B, ido ? 1 : 0.30f); }
        d.Girar(CX, CY, 1 + 0.02f * o.Bombo, 1 + 0.02f * o.Bombo, 0); for (int i = 5; i > 0; i--) d.Punto(0, 5, R + i * 2, Color.Black, 0.06f); if (foto != null) d.Foto(foto, -R, -R, R * 2, R * 2, R); else { d.Punto(0, 0, R, Mezcla(c1, Color.Black, 0.55f)); for (int i = 0; i < 13; i++) { float t = 10 + 96 * Banda(i * 5) * (1 - 0.07f * Math.Abs(i - 6)); d.Caja((i - 6) * 13 - 3.5f, -t / 2, 7, t, 3.5f, Mezcla(c1, c2, i / 12f), 0.95f); } } d.Recto();
        bool aro = c.Duracion > 0 && (Arrastra >= 0 || EnAro(new RectangleF(CX - Aro, CY - Aro, Aro * 2, Aro * 2), Raton)); d.Aro(CX, CY, R + 9, B, aro ? 0.36f : 0.22f, aro ? 5 : 3); d.Arco(CX, CY, R + 9, 0, va * MathF.Tau, Mezcla(c1, B, 0.2f), 1, aro ? 6 : 4); float az = va * MathF.Tau; d.Punto(CX + MathF.Sin(az) * (R + 9), CY - MathF.Cos(az) * (R + 9), aro ? 8 : 6, B);
        Rotulo(c.Titulo, UI, 30, 650, 220, 408, 560, 1, B, 1, 0.9f); Rotulo(c.Artista, UI, 17, 450, 220, 438, 560, 1, B, 0.8f, 0.9f);
        float cerca = Vector2.Distance(new Vector2(Raton.X, Raton.Y), new Vector2(CX, CY)); orb += ((cerca < Aro ? 1 : 0) - orb) * 0.22f; if (orb > 0.02f) { d.Punto(CX, CY, R, Color.Black, 0.5f * orb); if (orb > 0.4f) { if (c.Duracion > 0) d.Texto(Hora(Voy) + "  /  " + Hora(c.Duracion), CX - 80, CY - 78, 160, 20, 13.5f, 600, 1, B, 0.85f); Mandos(CX, CY - 6, B, Tinta, B, 1.05f); Corazon(CX - 40, CY + 58, B); Lista(CX, CY + 58, B); Mandas(CX + 40, CY + 58, B); } }
        if (c.Duracion > 0) Zona(CX - Aro, CY - Aro, Aro * 2, Aro * 2, "aro"); Zona(CX - 100, CY - 100, 200, 200, "mover");
    }
    void Capsula()
    {
        const float X = 230, Y = 208, W = 540, H = 84; Fingir(4); Avance(X + 90, Y + H - 9, 190, Mezcla(c1, B, 0.35f), B, 3);
        d.Girar(X + 42, Y + 42, 1, 1, giro * 0.3f); if (foto != null) d.Foto(foto, -32, -32, 64, 64, 32); else d.Punto(0, 0, 32, c1); d.Recto(); Zona(X + 8, Y + 8, 68, 68, "mover"); Rotulo(c.Titulo, UI, 20, 650, X + 90, Y + 32, 190, 0, B); Rotulo(c.Artista, UI, 14, 450, X + 90, Y + 56, 190, 0, B, 0.7f);
        for (int i = 0; i < 14; i++) { float a = 4 + 34 * Banda(i * 4.4f); d.Caja(X + 296 + i * 5.4f, Y + 42 - a / 2, 3.2f, a, 1.6f, Mezcla(c1, c2, i / 13f)); } Salto(X + 398, Y + 42, "ant", B, 0.85f); Play(X + 440, Y + 42, 21, Mezcla(c1, B, 0.25f), Tinta); Salto(X + 482, Y + 42, "sig", B, 0.85f); Mandas(X + W - 24, Y + 42, B);
    }
    void Cartel()
    {
        const float X = 300, Y = 26, W = 400, H = 448; Halo(500, 250, 330); for (int i = 6; i > 0; i--) d.Caja(X - i, Y - i + 6, W + 2 * i, H + 2 * i, 4 + i, Color.Black, 0.05f); d.Caja(X, Y, W, H, 4, Mezcla(c1, B, 0.12f)); if (foto != null) d.Foto(foto, X + 26, Y + 26, W - 52, W - 52, 0); else Portada(X + 26, Y + 26, W - 52, 0, 0); d.Caja(X + 26, Y + 26, W - 52, W - 52, 0, c1, 0.18f); Zona(X + 26, Y + 26, W - 52, 250, "mover");
        var palabras = c.Titulo.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries); int fil = palabras.Length > 1 && c.Titulo.Length > 11 ? 2 : 1; string l1 = c.Titulo.ToUpperInvariant(), l2 = ""; if (fil == 2) { int m = 1, mej = 999; for (int i = 1; i < palabras.Length; i++) { int dif = Math.Abs(string.Join(" ", palabras[..i]).Length - string.Join(" ", palabras[i..]).Length); if (dif < mej) { mej = dif; m = i; } } l1 = string.Join(" ", palabras[..m]); l2 = string.Join(" ", palabras[m..]); }
        void Gordo(string s, float y, float alto) { if (s == "") return; float w = d.Capa(s, "Anton", 100, 400, false, 0).Metrics.WidthIncludingTrailingWhitespace, k = Math.Min((W - 40) / w, alto / 100); d.Girar(500, y, k, k, 0); d.Letras(-w / 2 + 2, -75 + 4, d.Capa(s, "Anton", 100, 400, false, 0), Color.Black, 0.35f); d.Letras(-w / 2, -75, d.Capa(s, "Anton", 100, 400, false, 0), B); d.Recto(); }
        if (fil == 2) { Gordo(l1, Y + 238, 92); Gordo(l2, Y + 330, 92); } else Gordo(l1, Y + 306, 128); Rotulo(c.Artista.ToUpperInvariant(), "Bebas Neue", 26, 400, X + 26, Y + H - 50, 180, 0, Tinta); Avance(X + 26, Y + H - 24, 180, Tinta, Tinta, 5); Mandos(X + W - 108, Y + H - 40, Tinta, B, Tinta, 0.86f); Corazon(X + W - 44, Y + 44, B); Lista(X + W - 78, Y + 44, B); Mandas(X + W - 112, Y + 44, B);
    }
    void Tarjeta()
    {
        const float X = 354, Y = 20, W = 292, H = 460; Fingir(6); Portada(X + 18, Y + 18, W - 36, 16, 0); Zona(X + 18, Y + 18, W - 36, W - 36, "mover");
        Rotulo(c.Titulo, UI, 24, 650, X + 22, Y + 298, W - 44, 0, B); Rotulo(c.Artista, UI, 15.5f, 450, X + 22, Y + 324, W - 44, 0, B, 0.72f); var p = new Vector2[90]; float w = W - 44, y = Y + 360; for (int i = 0; i < 90; i++) { float u = i / 89f, am = barras[(int)(u * 71)] * 15 + 1.5f; p[i] = new(X + 22 + u * w, y + MathF.Sin(u * 46 - giro * 3) * am * MathF.Sin(u * MathF.PI)); }
        d.Trazo(p, false, B, 0.25f, 3); int n = Math.Clamp((int)(va * 89), 1, 89); d.Trazo(p[..(n + 1)], false, Mezcla(c1, B, 0.15f), 1, 3.5f); d.Punto(p[n].X, p[n].Y, 6, B); if (c.Duracion > 0) Zona(X + 22, y - 16, w, 32, "ir"); Mandos(X + W / 2, Y + 414, Mezcla(c1, B, 0.25f), Tinta, B); Corazon(X + 32, Y + 414, B); Mandas(X + W - 32, Y + 414, B); Lista(X + W - 36, Y + 36, B);
    }
    void Radio()
    {
        const float X = 190, Y = 100, W = 620, H = 300; var mad = Mezcla(c3, Color.FromArgb(120, 74, 46), 0.55f); for (int i = 6; i > 0; i--) d.Caja(X - i, Y - i + 7, W + 2 * i, H + 2 * i, 40 + i, Color.Black, 0.05f); d.Trazo(new Vector2[] { new(X + 120, Y + 6), new(X + 150, Y - 46), new(X + W - 150, Y - 46), new(X + W - 120, Y + 6) }, false, Mezcla(mad, Color.Black, 0.4f), 1, 13); d.Caja(X, Y, W, H, 38, mad); d.Caja(X + 12, Y + 12, W - 24, H - 24, 28, Color.FromArgb(242, 232, 212)); Zona(X + 120, Y - 56, W - 240, 50, "mover");
        float gx = X + 144, gy = Y + 150; d.Punto(gx, gy, 108, Mezcla(mad, Color.Black, 0.25f)); d.Punto(gx, gy, 101, Color.FromArgb(38, 32, 34)); for (int r = 0; r < 8; r++) { int n = Math.Max(1, r * 6); for (int i = 0; i < n; i++) { float a = i / (float)n * MathF.Tau + r * 0.3f, v = Banda(r * 6 + 1); d.Punto(gx + MathF.Cos(a) * r * 12.6f, gy + MathF.Sin(a) * r * 12.6f, 2.6f + 2.6f * v, Mezcla(Color.FromArgb(150, 126, 96), c1, v), 0.9f); } }
        float x = X + 276, w = W - 312; d.Caja(x, Y + 34, w, 118, 12, Color.FromArgb(46, 32, 24)); d.Caja(x + 4, Y + 38, w - 8, 110, 9, Mezcla(Color.FromArgb(255, 214, 140), c1, 0.22f), 0.90f + 0.10f * o.Bombo); var ti = Color.FromArgb(58, 34, 22); for (int i = 0; i <= 30; i++) d.Caja(x + 18 + i * (w - 36) / 30, Y + 112, 1.6f, i % 5 == 0 ? 18 : 10, 0, ti, 0.8f); if (c.Duracion > 0) for (int i = 0; i <= 3; i++) d.Texto(Hora(c.Duracion * i / 3), x + 18 + i * (w - 36) / 3 - 30, Y + 128, 60, 16, 10.5f, 600, 1, ti, 0.85f);
        Rotulo(c.Titulo, "Limelight", 25, 400, x + 16, Y + 62, w - 32, 0, ti); Rotulo(c.Artista, UI, 15, 600, x + 16, Y + 90, w - 32, 0, ti, 0.8f); d.Caja(x + 17 + va * (w - 36), Y + 42, 3, 100, 1.5f, Color.FromArgb(214, 44, 36)); if (c.Duracion > 0) Zona(x + 18, Y + 104, w - 36, 42, "ir");
        void Perilla(float cx, float cy, float r, float g) { d.Punto(cx, cy + 3, r + 2, Color.Black, 0.2f); d.Punto(cx, cy, r, Mezcla(mad, Color.Black, 0.35f)); d.Punto(cx, cy, r - 5, Color.FromArgb(214, 190, 150)); d.Girar(cx, cy, 1, 1, g); d.Caja(-1.5f, -r + 8, 3, 10, 1.5f, ti); d.Recto(); }
        Perilla(x + 30, Y + 212, 27, va * 4.6f - 2.3f); Salto(x + 98, Y + 212, "ant", ti); Play(x + 152, Y + 212, 25, ti, Color.FromArgb(242, 232, 212)); Salto(x + 206, Y + 212, "sig", ti); Corazon(x + w - 72, Y + 212, ti); Lista(x + w - 42, Y + 212, ti); Mandas(x + w - 12, Y + 212, ti);
    }
    void Boleto()
    {
        const float X = 170, Y = 140, W = 660, H = 220; Halo(X + 110, 250, 230); var pa = Color.FromArgb(247, 240, 226); for (int i = 5; i > 0; i--) d.Caja(X - i, Y - i + 6, W + 2 * i, H + 2 * i, 14 + i, Color.Black, 0.05f); float cx = X + 484; d.Caja(X, Y, 484, H, 14, pa); d.Caja(cx + 4, Y, W - 488, H, 14, pa); for (int i = 0; i < 15; i++) d.Caja(cx + 1, Y + 8 + i * 14.2f, 2.4f, 7, 1, pa, 0.75f);
        if (foto != null) d.Foto(foto, X + 14, Y + 14, H - 28, H - 28, 6); else Portada(X + 14, Y + 14, H - 28, 6, 0); Zona(X + 14, Y + 14, H - 28, H - 28, "mover"); float x = X + H + 6, w = cx - x - 16; var ti = Color.FromArgb(34, 28, 44); d.Caja(x, Y + 18, w, 24, 4, Mezcla(c1, Color.Black, 0.12f));  Rotulo(c.Titulo.ToUpperInvariant(), "Bebas Neue", 42, 400, x, Y + 74, w, 0, ti); Rotulo(c.Artista, UI, 17, 600, x, Y + 106, w, 0, ti, 0.8f);
        void Dato(float dx, string a, string b) { d.Texto(a, x + dx, Y + 128, 90, 14, 9.5f, 700, 0, ti, 0.55f); d.Texto(b, x + dx, Y + 142, 90, 22, 17, 700, 0, ti); } Dato(0, Di("MINUTO"), Hora(Voy)); Dato(84, Di("DURA"), c.Duracion > 0 ? Hora(c.Duracion) : "—"); Dato(168, Di("FECHA"), DateTime.Now.ToString("d MMM", CultureInfo.CurrentUICulture).ToUpperInvariant()); Avance(x, Y + H - 28, w, Mezcla(c1, Color.Black, 0.1f), ti, 5);
        float bx = cx + 20, bw = W - 520; for (int i = 0; i < 38; i++) { float h = 28 + 56 * Banda(i * 1.65f), g = 1.2f + (i * 7 % 5) * 0.55f; d.Caja(bx + i * bw / 38, Y + 128 - h, g, h, 0, ti); } d.Texto("Nº " + Math.Abs(c.Clave.GetHashCode() % 1000000).ToString("000000"), bx, Y + 130, bw, 16, 11, 600, 1, ti, 0.7f); Mandos(bx + bw / 2, Y + 176, ti, pa, ti, 0.78f); Corazon(cx + 26, Y + 20, ti); Lista(cx + 56, Y + 20, ti); Mandas(X + W - 24, Y + 20, ti);
    }
    void Consola()
    {
        const float X = 210, Y = 96, W = 580, H = 308; for (int i = 6; i > 0; i--) d.Caja(X - i, Y - i + 7, W + 2 * i, H + 2 * i, 18 + i, Color.Black, 0.05f); d.Caja(X, Y, W, H, 16, Color.FromArgb(206, 204, 198)); d.Caja(X, Y + H - 6, W, 6, 3, Color.Black, 0.18f); d.Caja(X + 20, Y + 20, W - 40, 176, 8, Color.FromArgb(14, 14, 18)); Zona(X + 20, Y + 20, W - 40, 40, "mover"); const int CO = 60, FI = 12; float px = (W - 60) / CO; var apag = Color.FromArgb(34, 34, 42);
        for (int i = 0; i < CO; i++) { float v = barras[i * 71 / (CO - 1)]; int n = (int)MathF.Round(v * FI); for (int j = 0; j < FI; j++) { bool si = j < n; d.Caja(X + 30 + i * px, Y + 184 - j * 8.6f - 6.6f, px - 2, 6.6f, 1.2f, si ? Mezcla(c1, c2, j / (float)FI) : apag, si ? 1 : 0.7f); } } Rotulo(c.Titulo.ToUpperInvariant(), "VT323", 34, 400, X + 32, Y + 42, W - 190, 0, Mezcla(c1, B, 0.45f)); Rotulo(c.Artista.ToUpperInvariant(), "VT323", 21, 400, X + 32, Y + 66, 180, 0, c2); Rotulo(Hora(Voy), "VT323", 38, 400, X + W - 150, Y + 46, 118, 2, Mezcla(c1, B, 0.45f));
        void Tecla(float x, float w, string q, Color co) { bool e = Dentro(x, Y + 236, w, 50); float b = pulsado == q && pulso > 0 ? 3 : 0; d.Caja(x, Y + 239, w, 50, 9, Color.Black, 0.35f); d.Caja(x, Y + 234 + b, w, 50, 9, e ? Mezcla(co, B, 0.2f) : co); d.Caja(x + 4, Y + 237 + b, w - 8, 18, 6, B, 0.10f); Zona(x, Y + 232, w, 56, q); }
        var os = Color.FromArgb(66, 64, 74); d.Caja(X + 20, Y + 210, W - 40, 10, 5, Color.FromArgb(160, 158, 154)); d.Caja(X + 20, Y + 210, (W - 40) * va, 10, 5, c1); d.Caja(X + 14 + (W - 40) * va, Y + 204, 12, 22, 3, os); if (c.Duracion > 0) Zona(X + 20, Y + 200, W - 40, 28, "ir"); Tecla(X + 20, 86, "ant", os); Tecla(X + 114, 130, "pausa", Mezcla(c1, Color.Black, 0.1f)); Tecla(X + 252, 86, "sig", os); Tecla(X + 346, 66, "gusta", os); Tecla(X + 420, 66, "biblioteca", os); Tecla(X + 494, 66, "ajustes", os);
        int nz = nuevas.Count; Salto(X + 63, Y + 259, "ant", B); Play(X + 179, Y + 259, 20, B, B, false); Salto(X + 295, Y + 259, "sig", B); Corazon(X + 379, Y + 259, B); Lista(X + 453, Y + 259, B); Mandas(X + 527, Y + 259, B); nuevas.RemoveRange(nz, nuevas.Count - nz);
    }
    void Polaroid()
    {
        Halo(430, 240, 300); d.Girar(400, 246, 1, 1, -0.055f); for (int i = 7; i > 0; i--) d.Caja(-160 - i, -206 - i + 7, 320 + 2 * i, 396 + 2 * i, 4 + i, Color.Black, 0.045f); d.Caja(-160, -206, 320, 396, 4, Color.FromArgb(250, 247, 240)); if (foto != null) d.Foto(foto, -138, -184, 276, 276, 2); else { d.Caja(-138, -184, 276, 276, 2, Mezcla(c1, Color.Black, 0.4f)); for (int i = 0; i < 9; i++) { float a = 24 + 120 * Banda(i * 7); d.Caja(-92 + i * 22, -46 - a / 2, 12, a, 6, Mezcla(c1, c2, i / 8f)); } } d.Mancha(B, 0.05f, new Vector2[] { new(-138, -184), new(40, -184), new(-138, 20) });
        var ti = Color.FromArgb(40, 36, 60); Rotulo(c.Titulo, "Caveat Brush", 33, 400, -138, 124, 276, 1, ti); Rotulo(c.Artista, "Caveat Brush", 22, 400, -138, 156, 276, 1, ti, 0.7f); d.Girar(400, 38, 1, 1, 0.05f); d.Mancha(Mezcla(c2, B, 0.35f), 0.72f, new Vector2[] { new(-58, -14), new(56, -15), new(60, -5), new(55, 4), new(59, 14), new(-56, 15), new(-60, 5), new(-56, -4) }); d.Recto(); Zona(262, 62, 276, 276, "mover");
        float x = 612, w = 260; var p = new Vector2[60]; for (int i = 0; i < 60; i++) { float u = i / 59f; p[i] = new(x + u * w, 262 + MathF.Sin(u * 21) * 1.6f + MathF.Sin(u * 7 + 1) * 2.4f - barras[(int)(u * 71)] * 22); } d.Trazo(p, false, B, 0.30f, 4); int n = Math.Clamp((int)(va * 59), 1, 59); d.Trazo(p[..(n + 1)], false, Mezcla(c1, B, 0.2f), 1, 5); if (c.Duracion > 0) Zona(x, 236, w, 44, "ir"); Rotulo(Hora(Voy), "Caveat Brush", 24, 400, x, 296, 100, 0, B, 0.85f, 0.8f); Rotulo(Hora(c.Duracion), "Caveat Brush", 24, 400, x + w - 100, 296, 100, 2, B, 0.85f, 0.8f); Mandos(x + w / 2, 350, Mezcla(c1, B, 0.25f), Tinta, B); Extras(x + w / 2 - 34, 402, B);
    }
    void CintaOnda()
    {   // Una cinta de sonido que atraviesa el escritorio, con la portada en el punto por donde va la cancion.
        const int N = 120; const float Y = 236, X = 40, W = 920; float px = X + 60 + (W - 120) * va; Halo(px, Y, 210); for (int k = 2; k >= 0; k--) { var p = new Vector2[N * 2]; for (int i = 0; i < N; i++) { float u = i / (N - 1f), cer = 1 - MathF.Abs(u - va), v = barras[(int)(MathF.Abs(u - va) * 71)], a = (3 + 74 * v * (0.35f + 0.65f * cer)) * MathF.Sin(MathF.Min(1, MathF.Min(u, 1 - u) * 9) * MathF.PI / 2) * (1 + k * 0.42f), on = MathF.Sin(u * 15 + giro * 2 + k) * 7 * (k + 1) * (0.2f + v); p[i] = new(X + u * W, Y - a + on); p[2 * N - 1 - i] = new(X + u * W, Y + a + on); } d.Mancha(k == 0 ? Mezcla(c1, B, 0.15f) : k == 1 ? c2 : c3, k == 0 ? 0.92f : 0.36f, p); }
        Portada(px - 52, Y - 52, 104, 52); Zona(px - 52, Y - 52, 104, 104, "mover"); if (c.Duracion > 0) { Zona(X + 60, Y - 50, Math.Max(1, px - 56 - X - 60), 100, "ir1"); Zona(px + 56, Y - 50, Math.Max(1, X + W - 60 - px - 56), 100, "ir2"); }
        Rotulo(c.Titulo, UI, 34, 650, 120, 362, 760, 1, B, 1, 0.9f); Rotulo(c.Artista, UI, 18, 450, 120, 394, 760, 1, B, 0.8f, 0.9f); Mandos(500, 442, Mezcla(c1, B, 0.25f), Tinta, B, 0.9f); Extras(620, 442, B); d.Texto(Hora(Voy) + (c.Duracion > 0 ? "  /  " + Hora(c.Duracion) : ""), 210, 432, 170, 20, 13, 500, 2, B, 0.75f, 0.8f);
    }

    void TresCristales()
    {   // Tres piezas de cristal: lo que sigue, lo que suena y tus listas.
        Fingir(12); const float X = 294, W = 412, T = 204; float k = 1 + 0.016f * o.Bombo, t = T * k, u0 = Volumen >= 0 ? 10 : 0, px = X + W / 2 - t / 2, py = 58 - u0 + (T - t) / 2; Portada(px, py, t, 20, 0.8f); Zona(X + W / 2 - T / 2, 58 - u0, T, T, "mover"); Rotulo(c.Titulo, UI, 28, 700, X + 28, 290 - u0, W - 56, 1, B, 1, 0.7f); Rotulo(c.Artista, UI, 16.5f, 500, X + 28, 318 - u0, W - 56, 1, B, 0.85f, 0.7f);
        float x = X + 34, w = W - 68, y = 356 - u0 * 1.3f, pa = w / 72; bool e = Dentro(x, y - 20, w, 40); for (int i = 0; i < 72; i++) { float a = 4 + 30 * barras[i], u = (i + .5f) / 72; bool ido = u <= va; d.Caja(x + i * pa, y - a / 2, pa - 1.9f, a, (pa - 1.9f) / 2, ido ? Mezcla(Mezcla(c1, c2, u), B, 0.25f) : B, ido ? 1 : e ? 0.55f : 0.36f); }
        if (c.Duracion > 0) { d.Texto(Hora(Voy), x, y + 17, 70, 16, 12, 600, 0, B, 0.85f, 0.6f); d.Texto(Hora(c.Duracion), x + w - 70, y + 17, 70, 16, 12, 600, 2, B, 0.85f, 0.6f); Zona(x, y - 20, w, 40, "ir"); } float my = Volumen >= 0 ? 401 : 418; Mandos(X + W / 2, my, B, Tinta, B, 1.05f); Corazon(x + 12, my, B); Lista(x + w - 46, my, B); Mandas(x + w - 12, my, B);
        void Rengl(Pista p, float fy, string q) { bool en = Dentro(36, fy, 228, 46); if (en) d.Caja(36, fy, 228, 46, 12, B, 0.16f); Mini(p.Foto, 44, fy + 5, 36, 8); d.Texto(p.Titulo, 90, fy + 4, 166, 20, 13.5f, 650, 0, B, 1, 0.5f); d.Texto(p.Artista, 90, fy + 23, 166, 18, 12, 500, 0, B, 0.72f, 0.5f); Zona(36, fy, 228, 46, q); }
        int nS = Math.Min(Lados.Antes != null ? 4 : 6, Lados.Sigue.Count), nA = Math.Min(nS == 0 ? 6 : Math.Max(0, 5 - nS), Lados.Atras.Count); float ly0 = 130; if (nS > 0) { d.Texto(Lados.Segura ? Di("A continuación") : Di("Quizá siga"), 46, 82, 208, 24, 16.5f, 700, 0, B, 1, 0.6f); d.Texto(Lados.De, 46, 104, 208, 18, 12, 500, 0, B, 0.72f, 0.6f); for (int i = 0; i < nS; i++, ly0 += 49) Rengl(Lados.Sigue[i], ly0, "fila:" + i); if (nA > 0) { d.Texto(Di("Antes"), 46, ly0 + 8, 208, 22, 14, 700, 0, B, 0.95f, 0.6f); ly0 += 34; } }
        else if (nA > 0) { d.Texto(Di("Antes"), 46, 82, 208, 24, 16.5f, 700, 0, B, 1, 0.6f); d.Texto(Lados.Espera ? Di("Mirando cuál sigue…") : Di("Escuchado hace poco"), 46, 104, 208, 18, 12, 500, 0, B, 0.72f, 0.6f); } for (int i = 0; i < nA; i++, ly0 += 49) Rengl(Lados.Atras[i], ly0, "oida:" + i);
        if (nS + nA == 0) d.Texto(Di("Aquí verás lo que sigue"), 46, 236, 208, 24, 13.5f, 500, 1, B, 0.75f, 0.5f);
        if (Lados.Listas.Count > 0) { d.Texto(Di("Tus listas"), 746, 82, 160, 24, 16.5f, 700, 0, B, 1, 0.6f); d.Texto(Lados.DeListas, 746, 104, 160, 18, 12, 500, 0, B, 0.72f, 0.6f); for (int i = 0; i < Math.Min(4, Lados.Listas.Count); i++) { var l = Lados.Listas[i]; float lx = 746 + i % 2 * 108, ly = 134 + i / 2 * 146; bool en = Dentro(lx, ly, 100, 128); float g = en ? 3 : 0; Mini(l.Foto, lx - g, ly - g, 100 + 2 * g, 13); d.Marco(lx - g + .5f, ly - g + .5f, 99 + 2 * g, 99 + 2 * g, 13, B, en ? 0.6f : 0.2f, 1); d.Texto(l.Titulo, lx, ly + 105, 100, 20, 12.5f, 650, 0, B, 1, 0.5f); Zona(lx, ly, 100, 128, "lista:" + i); } }
        else { d.Texto(Di("Escuchado"), 746, 82, 160, 24, 16.5f, 700, 0, B, 1, 0.6f); d.Texto(Lados.Oidas.Count > 0 ? Di("Tus últimas canciones") : Di("Todavía nada"), 746, 104, 208, 18, 12, 500, 0, B, 0.72f, 0.6f); for (int i = 0; i < Math.Min(6, Lados.Oidas.Count); i++) { var p = Lados.Oidas[i]; d.Texto(p.Titulo, 746, 134 + i * 47, 208, 20, 13.5f, 650, 0, B, 1, 0.5f); d.Texto(p.Artista, 746, 153 + i * 47, 208, 18, 12, 500, 0, B, 0.72f, 0.5f); } Zona(736, 76, 228, 350, "biblioteca"); }
    }
    void Mini(string f, float x, float y, float t, float r, float a = 1) { var b = est.Dame(d, f); if (b != null) d.Foto(b, x, y, t, t, r, a); else { d.Caja(x, y, t, t, r, B, 0.14f); d.Punto(x + t * 0.42f, y + t * 0.66f, t * 0.10f, B, 0.6f); d.Caja(x + t * 0.48f, y + t * 0.28f, t * 0.05f, t * 0.39f, 1, B, 0.6f); d.Caja(x + t * 0.48f, y + t * 0.28f, t * 0.17f, t * 0.07f, 1, B, 0.6f); } }
    void Vitrina()
    {   // Una sola pieza alargada, con la portada asomando por arriba.
        Fingir(13); const float X = 130, Y = 176, T = 208; float k = 1 + 0.018f * o.Bombo, t = T * k; Portada(X + 30 + (T - t) / 2, Y - 62 + (T - t) / 2, t, 24, 1.2f); Zona(X + 30, Y - 62, T, T, "mover"); float x = X + 30 + T + 30, w = 740 - T - 60 - 34; Rotulo(c.Titulo, UI, 30, 700, x, Y + 34, w - 110, 0, B, 1, 0.7f); Rotulo(c.Artista, UI, 16.5f, 500, x, Y + 64, w - 210, 0, B, 0.85f, 0.7f); Extras(x + w - 78, Y + 36, B);
        var p = new Vector2[120]; float y = Y + 98; for (int i = 0; i < 120; i++) { float u = i / 119f, am = barras[(int)(u * 71)] * 15 + 1; p[i] = new(x + u * w, y + MathF.Sin(u * 62 - giro * 3) * am * MathF.Sin(u * MathF.PI)); } d.Trazo(p, false, B, 0.36f, 3); int n = Math.Clamp((int)(va * 119), 1, 119); d.Trazo(p[..(n + 1)], false, Mezcla(c1, B, 0.35f), 1, 4); d.Punto(p[n].X, p[n].Y, 7, B); if (c.Duracion > 0) Zona(x, y - 16, w, 32, "ir"); d.Texto(Hora(Voy) + (c.Duracion > 0 ? " / " + Hora(c.Duracion) : ""), x, Y + 128, 130, 22, 13, 600, 0, B, 0.85f, 0.6f); Mandos(x + w / 2, Y + 139, B, Tinta, B, 0.95f);
    }

    // ---- relojes ----
    public void Reloj(Dibujo d, DateTime h, Vector3[] pal, int cual, bool cristal = false)
    {
        Color c = Mezcla(Paleta.Rgb(pal[2]), B, 0.72f), v = Mezcla(Paleta.Rgb(pal[1]), B, 0.2f); var es = Cult; string f = es.TwoLetterISOLanguageName == "es" ? h.ToString("dddd d 'de' MMMM", es) : h.ToString("dddd, " + es.DateTimeFormat.MonthDayPattern, es); f = char.ToUpper(f[0]) + f[1..]; float X = RelojAn / 2f; this.d = d;
        switch (cual)
        {
            case 6: if (!cristal) { Rotulo(h.ToString("H:mm"), "Bebas Neue", 236, 400, 0, 112, RelojAn, 1, B, 0.55f, 0.6f, 6); } d.Texto(f, 0, 216, RelojAn, 32, 21, 600, 1, B, 0.95f, 0.9f); break;
            case 1: Rotulo(h.ToString("HH"), "Anton", 190, 400, 60, 112, 310, 2, B, 1, 0.8f); Rotulo(h.ToString("mm"), "Anton", 190, 400, 392, 112, 310, 0, v, 1, 0.8f); Rotulo(f.ToUpperInvariant(), "Bebas Neue", 28, 400, 60, 236, 640, 1, B, 0.9f, 0.9f, 3); break;
            case 2:
                {
                    const float CY = 106, R = 98; d.Punto(X, CY, R, Color.Black, 0.22f); d.Aro(X, CY, R, B, 0.85f, 2.5f); for (int i = 0; i < 60; i++) { d.Girar(X, CY, 1, 1, i * MathF.Tau / 60); d.Caja(i % 5 == 0 ? -1.5f : -0.6f, -R + 7, i % 5 == 0 ? 3 : 1.2f, i % 5 == 0 ? 13 : 6, 0.6f, B, i % 5 == 0 ? 0.95f : 0.45f); }
                    float m = h.Minute + h.Second / 60f, ho = h.Hour % 12 + m / 60; d.Girar(X, CY, 1, 1, ho / 12 * MathF.Tau); d.Caja(-3.5f, -54, 7, 62, 3.5f, B); d.Girar(X, CY, 1, 1, m / 60 * MathF.Tau); d.Caja(-2.4f, -80, 4.8f, 90, 2.4f, c); d.Girar(X, CY, 1, 1, h.Second / 60f * MathF.Tau); d.Caja(-0.9f, -84, 1.8f, 104, 0.9f, v); d.Recto(); d.Punto(X, CY, 5, v); d.Texto(f, 0, 214, RelojAn, 32, 21, 500, 1, B, 0.88f, 0.9f); break;
                }
            case 3: { string s = h.ToString("HH:mm"); d.Caja(X - 220, 10, 440, 172, 18, Color.FromArgb(12, 12, 16), 0.72f); Rotulo("88:88", "VT323", 210, 400, X - 220, 98, 440, 1, v, 0.10f); Rotulo(s, "VT323", 210, 400, X - 220, 98, 440, 1, v); Rotulo(f.ToUpperInvariant(), "VT323", 30, 400, 60, 214, 640, 1, B, 0.9f, 0.9f); break; }
            case 4: { var (a, b) = EnPalabras(h); d.Texto(a, 0, 14, RelojAn, 74, 34, 350, 1, B, 0.85f, 0.8f); Rotulo(b, "Gloock", 82, 400, 30, 126, 700, 1, c, 1, 0.8f); d.Texto(f, 0, 196, RelojAn, 32, 21, 500, 1, B, 0.88f, 0.9f); break; }
            case 5: { float u = (h.Hour * 60 + h.Minute) / 1440f, R = 190, cy = 206; d.Arco(X, cy, R, -MathF.PI / 2, MathF.PI / 2, B, 0.25f, 5); d.Arco(X, cy, R, -MathF.PI / 2, -MathF.PI / 2 + u * MathF.PI, v, 1, 5); float a = -MathF.PI / 2 + u * MathF.PI; var p = new Vector2(X + MathF.Sin(a) * R, cy - MathF.Cos(a) * R); d.Punto(p.X, p.Y, 15, v, 0.25f); d.Punto(p.X, p.Y, 8, B); Rotulo(h.ToString("H:mm"), UI, 104, 300, X - 180, 142, 360, 1, B, 1, 0.7f); d.Texto(f, 0, 206, RelojAn, 32, 19, 500, 1, B, 0.88f, 0.9f); break; }
            default: d.Texto(h.ToString("H:mm", es), 0, 6, RelojAn, 176, 158, 250, 1, c, 0.96f, 0.55f); d.Texto(f, 0, 178, RelojAn, 32, 21, 500, 1, B, 0.88f, 0.9f); break;
        }
        d.Recto();
    }
    static readonly string[] Num = { "doce", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once" };
    static readonly string[] NumEn = { "twelve", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven" };
    /// La hora como se dice: "son las / diez y cuarto"; en ingles, "it's / quarter past ten".
    public static (string, string) EnPalabras(DateTime t)
    {
        int m = (int)Math.Round(t.Minute / 5.0) * 5, h = t.Hour; if (m == 60) { m = 0; h++; } bool menos = m > 30; if (menos) { m = 60 - m; h++; } if (En) { string e = NumEn[h % 12]; return ("it's", m == 0 ? e + " o'clock" : (m switch { 5 => "five", 10 => "ten", 15 => "quarter", 20 => "twenty", 25 => "twenty-five", _ => "half" }) + (menos ? " to " : " past ") + e); } string n = Num[h % 12], r = m switch { 0 => " en punto", 5 => "cinco", 10 => "diez", 15 => "cuarto", 20 => "veinte", 25 => "veinticinco", _ => "media" };
        return (n == "una" ? "es la" : "son las", n + (m == 0 ? r : (menos ? " menos " : " y ") + r));
    }
    public void Dispose() { foto?.Dispose(); halo?.Dispose(); est.Dispose(); }
}
