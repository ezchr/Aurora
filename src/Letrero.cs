using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;

namespace Aureola;

public enum Comp { Karaoke, Linea, Pila, Escalera, Sueltas, Una, Arco, Cinta, Columna }
public enum Entra { Sube, Golpe, Barre, Niebla, Teclea, Cae, Gira, Rebota, Zoom, Estira }
/// Tinta: 0 blanco, 1 un color por palabra, 2 la palabra de ahora en color, 3 todo del color de la cancion. Etiqueta: 1 color, 2 papel, 3 negra.
public sealed record Look(string Nombre, string Fuente, float Tam, Comp C, Entra E, int Post = 0, int Tinta = 0, int Etiqueta = 0, bool Mayus = false, int Peso = 400, bool Curs = false, float Aire = 0);

/// La letra animada: coloca las palabras, las hace entrar a su tiempo y les da el acabado con un sombreador.
public sealed class Letrero : IDisposable
{
    public const int An = 1200, Al = 420; const string UI = "Segoe UI Variable Display";
    public static readonly Look[] Looks = {
        new("Karaoke", UI, 40, Comp.Karaoke, Entra.Sube, 0, 2, Peso: 700), new("Columna", UI, 36, Comp.Columna, Entra.Sube, 0, 0, Peso: 700), new("Susurro", UI, 54, Comp.Linea, Entra.Niebla, 0, 0, Peso: 250, Aire: 2), new("Novela", "Gloock", 58, Comp.Linea, Entra.Niebla, 0, 2),
        new("Cartel", "Anton", 90, Comp.Pila, Entra.Golpe, 0, 2, Mayus: true), new("Escalera", "Archivo", 62, Comp.Escalera, Entra.Barre, 0, 0, Curs: true, Peso: 900), new("Una a una", "Anton", 190, Comp.Una, Entra.Zoom, 12, 0, Mayus: true), new("Latido", "Bebas Neue", 210, Comp.Una, Entra.Golpe, 0, 3, Mayus: true),
        new("Neón", "Righteous", 74, Comp.Linea, Entra.Niebla, 1), new("Marquesina", "Limelight", 80, Comp.Pila, Entra.Niebla, 1), new("Tubo", "Monoton", 70, Comp.Pila, Entra.Barre, 1, Mayus: true), new("Contorno", "Archivo", 84, Comp.Pila, Entra.Zoom, 14, Mayus: true, Peso: 900),
        new("Terminal", "VT323", 78, Comp.Linea, Entra.Teclea, 2, 3), new("Videocinta", "Bebas Neue", 96, Comp.Linea, Entra.Teclea, 3, Mayus: true), new("Fallo", "Anton", 100, Comp.Pila, Entra.Barre, 4, Mayus: true), new("Píxel", "Press Start 2P", 40, Comp.Linea, Entra.Teclea, 8, 1),
        new("Marcador", "Permanent Marker", 66, Comp.Sueltas, Entra.Golpe, 0, 1), new("Cuaderno", "Caveat Brush", 76, Comp.Linea, Entra.Teclea), new("Recortes", "Special Elite", 50, Comp.Sueltas, Entra.Cae, 0, 0, 2), new("Etiquetas", "Archivo", 50, Comp.Escalera, Entra.Estira, 0, 0, 1, Peso: 900),
        new("Prisma", "Archivo", 82, Comp.Pila, Entra.Zoom, 10, Mayus: true, Peso: 900), new("Cristal", UI, 82, Comp.Linea, Entra.Niebla, 5, Peso: 700), new("Eco", "Bebas Neue", 120, Comp.Linea, Entra.Barre, 6, Mayus: true), new("Olas", "Shrikhand", 76, Comp.Linea, Entra.Sube, 7, 1),
        new("Arco", "Righteous", 62, Comp.Arco, Entra.Gira, 0, 2), new("Portada", "Abril Fatface", 82, Comp.Linea, Entra.Sube), new("Dedicatoria", "Pacifico", 70, Comp.Linea, Entra.Barre, 0, 3), new("Oeste", "Alfa Slab One", 76, Comp.Pila, Entra.Cae, 15, 0, Mayus: true),
        new("Bloques", "Bungee", 70, Comp.Pila, Entra.Rebota, 0, 1, Mayus: true), new("Rótulo", "Bungee Shade", 60, Comp.Pila, Entra.Rebota, 0, 3, Mayus: true), new("Cine", "Cinzel Decorative", 52, Comp.Linea, Entra.Niebla, 12, 0, Peso: 700, Aire: 8), new("Deco", "Poiret One", 76, Comp.Linea, Entra.Estira, 1, Mayus: true, Aire: 4),
        new("Veloz", "Faster One", 78, Comp.Linea, Entra.Barre, 6, Mayus: true), new("Goteo", "Rubik Wet Paint", 86, Comp.Pila, Entra.Cae, 13, 3, Mayus: true), new("Quemada", "Ultra", 66, Comp.Pila, Entra.Zoom, 11), new("Imprenta", "Ultra", 66, Comp.Linea, Entra.Golpe, 9),
        new("Cinta", "Bebas Neue", 84, Comp.Cinta, Entra.Niebla, 0, 2, Mayus: true), new("Cristal liso", "Archivo", 92, Comp.Linea, Entra.Niebla, 16, 0, Peso: 900),
    };

    struct Pieza { public string S; public float X, Y, K, Rot, W, H; public double A, B; public int N; }
    sealed class Escena { public List<Pieza> P = new(); public double Fin = -1; public Look L; public int I; }
    readonly Luz luz; readonly Dibujo d; readonly ID3D11VertexShader vs; readonly ID3D11PixelShader ps; readonly ID3D11Buffer cb; readonly ID3D11SamplerState smp;
    ID3D11Texture2D plana, tex; ID3D11ShaderResourceView vista; ID2D1Bitmap1 des; int tw, th; Vector2 centro; readonly float[] c = new float[16]; Escena es, vieja; Letra de; int lookAnt = -1; float fila, abajo = Al; /* hasta donde llega la linea de ahora: debajo va su traduccion */

    public Letrero(Luz l, Dibujo d)
    {
        luz = l; this.d = d; using var r = new StreamReader(typeof(Letrero).Assembly.GetManifestResourceStream("letra.hlsl")); string f = r.ReadToEnd();
        vs = l.Dev.CreateVertexShader(Luz.Compilar(f, "VS", "vs_5_0")); ps = l.Dev.CreatePixelShader(Luz.Compilar(f, "PS", "ps_5_0")); cb = l.Dev.CreateBuffer(new BufferDescription(64, BindFlags.ConstantBuffer, ResourceUsage.Default));
        smp = l.Dev.CreateSamplerState(new SamplerDescription(Vortice.Direct3D11.Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
    }

    // Cuanto dura cada palabra: por silabas, con un respiro en las comas. Es una estimacion: la letra solo trae el tiempo de cada linea.
    const string Vocales = "aeiouyáéíóúüàèìòùâêîôûãõäö";
    internal static double Peso(string s)
    {
        int v = 0; bool en = false; foreach (char ch in s.ToLowerInvariant()) { bool e = Vocales.Contains(ch); if (e && !en) v++; en = e; }
        if (v == 0) v = Math.Max(1, s.Length > 3 && s[0] > 0x2E80 ? s.Length / 2 : 1); return v + 0.25 + (s[^1] is ',' or '.' or ';' or '?' or '!' ? 0.6 : 0);
    }
    static float Az(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

    Escena Montar(Letra l, int i, Look k)
    {
        var e = new Escena { L = k, I = i }; string s = l.Lineas[i].S; if (k.Mayus) s = s.ToUpperInvariant(); var w = s.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return e;
        double t0 = l.Lineas[i].T, dur = l.Canta(i), tot = w.Sum(Peso), ac = 0; var q = new Pieza[w.Length]; float esp = k.Tam * 0.26f + k.Aire;
        for (int n = 0; n < w.Length; n++) { var m = Medir(w[n], k); double a = t0 + dur * ac / tot; ac += Peso(w[n]); q[n] = new Pieza { S = w[n], W = m.X, H = m.Y, K = 1, N = n, A = a, B = t0 + dur * ac / tot }; }
        float alto = k.Tam * 1.16f; int[] fl = new int[q.Length]; int nf = 1;
        void Filas(float max) { float x = 0; nf = 0; for (int n = 0; n < q.Length; n++) { if (n > 0 && x + q[n].W > max) { nf++; x = 0; } fl[n] = nf; x += q[n].W + esp; } nf++; }
        void Poner(Func<int, float> corre, Func<float, float> escala)
        {
            float y = 0;
            for (int f = 0; f < nf; f++)
            {
                float an = -esp; for (int n = 0; n < q.Length; n++) if (fl[n] == f) an += q[n].W + esp;
                float z = escala(an), x = -an * z / 2 + corre(f); y += alto * z / 2;
                for (int n = 0; n < q.Length; n++) if (fl[n] == f) { q[n].K = z; q[n].X = x + q[n].W * z / 2; q[n].Y = y; x += (q[n].W + esp) * z; }
                y += alto * z / 2;
            }
        }
        float Reparto(int max) => Math.Max(q.Sum(p => p.W + esp) / Math.Clamp((q.Length + 1) / 2, 1, max), q.Max(p => p.W));
        switch (k.C)
        {
            case Comp.Pila: Filas(Reparto(3)); Poner(_ => 0, an => Math.Clamp(900 / an, 0.5f, 1.9f)); break;
            case Comp.Escalera: Filas(Reparto(4)); if (k.Etiqueta > 0) alto *= 1.22f; Poner(f => (f - (nf - 1) / 2f) * 96 * (i % 2 == 0 ? 1 : -1), _ => 1); break;
            case Comp.Sueltas:
                int col = Math.Max(2, (int)MathF.Ceiling(MathF.Sqrt(q.Length * 2f))); float cw = q.Max(p => p.W) + 46, ch = k.Tam * 1.75f;
                for (int n = 0; n < q.Length; n++) { int f = n / col, en = Math.Min(col, q.Length - f * col); q[n].X = (n % col - (en - 1) / 2f) * cw + (Az(n, i) - 0.5f) * 44; q[n].Y = f * ch + (Az(n, i + 50) - 0.5f) * k.Tam * 0.55f; q[n].Rot = (Az(n, i + 90) - 0.5f) * 0.30f; }
                break;
            case Comp.Una: for (int n = 0; n < q.Length; n++) { q[n].K = Math.Min(1, 1040 / q[n].W); q[n].B = n + 1 < q.Length ? q[n + 1].A : 1e9; } break;
            case Comp.Arco: { float an = q.Sum(p => p.W + esp) - esp, R = Math.Max(620, an / 2.1f), a = -an / 2; for (int n = 0; n < q.Length; n++) { float g = (a + q[n].W / 2) / R; q[n].X = MathF.Sin(g) * R; q[n].Y = R - MathF.Cos(g) * R; q[n].Rot = g; a += q[n].W + esp; } break; }
            case Comp.Cinta: { float x = 0; for (int n = 0; n < q.Length; n++) { q[n].X = x + q[n].W / 2; x += q[n].W + esp; } break; }
            default: Filas(960); Poner(_ => 0, _ => 1); break;
        }
        if (k.C != Comp.Una && k.C != Comp.Cinta)
        {   // Al centro y dentro del lienzo, mida lo que mida la linea.
            float x0 = q.Min(p => p.X - p.W * p.K / 2), x1 = q.Max(p => p.X + p.W * p.K / 2), y0 = q.Min(p => p.Y - alto * p.K / 2), y1 = q.Max(p => p.Y + alto * p.K / 2), z = Math.Min(1.12f, Math.Min((An - 130) / (x1 - x0), (Al - 76) / (y1 - y0)));
            for (int n = 0; n < q.Length; n++) { q[n].X = (q[n].X - (x0 + x1) / 2) * z; q[n].Y = (q[n].Y - (y0 + y1) / 2) * z; q[n].K *= z; }
        }
        e.P.AddRange(q); return e;
    }
    Vector2 Medir(string s, Look k) { var m = d.Capa(s, k.Fuente, k.Tam, k.Peso, k.Curs, k.Aire).Metrics; return new(m.WidthIncludingTrailingWhitespace, m.Height); }

    static float Fuera(float x) => 1 - MathF.Pow(1 - x, 3);
    static float Rebote(float x) { float y = x - 1; return 1 + 2.7f * y * y * y + 1.7f * y * y; }

    void Pinta(Escena e, double t, Vector3[] pal, Oido o, float sale)
    {
        var k = e.L; if (e.P.Count == 0) return; Color B = Color.White; float mx = 0;
        if (k.C == Comp.Cinta) { var P = e.P; int n = Math.Max(0, P.FindLastIndex(p => p.A <= t)); float f = (float)Math.Clamp((t - P[n].A) / Math.Max(0.05, P[n].B - P[n].A), 0, 1); f = f * f * (3 - 2 * f); mx = P[n].X + (n + 1 < P.Count ? (P[n + 1].X - P[n].X) * f : 0); }
        foreach (var p in e.P)
        {
            float x = (float)((t - p.A) / (k.E == Entra.Teclea ? Math.Min(0.35, p.S.Length * 0.045) : 0.34)); if (k.C == Comp.Cinta) x = 1;
            if (x <= 0 || k.C == Comp.Una && (t >= p.B || sale > 0 && p.N < e.P.Count - 1)) continue;
            x = Math.Min(x, 1); bool ahora = t >= p.A && t < p.B; string s = p.S; float f = Fuera(x), dx = 0, dy = 0, sx = 1, sy = 1, g = p.Rot, a = Math.Min(1, x * 2.2f);
            switch (k.E)
            {
                case Entra.Sube: dy = (1 - f) * 42; break;
                case Entra.Golpe: sx = sy = 1 + (1 - f) * 0.9f; break;
                case Entra.Barre: dx = (f - 1) * 150; break;
                case Entra.Niebla: sx = sy = 1.10f - 0.10f * f; a = x; break;
                case Entra.Teclea: s = p.S[..Math.Clamp((int)MathF.Ceiling(x * p.S.Length), 1, p.S.Length)]; a = 1; break;
                case Entra.Cae: dy = (Rebote(x) - 1) * 130; g += (1 - f) * 0.35f * (p.N % 2 * 2 - 1); break;
                case Entra.Gira: g += (f - 1) * 1.1f; sx = sy = 0.5f + 0.5f * f; break;
                case Entra.Rebota: sx = sy = Math.Max(0.01f, Rebote(x)); break;
                case Entra.Zoom: sx = sy = 0.35f + 0.65f * Rebote(x); break;
                case Entra.Estira: sy = 1 + (1 - f) * 1.7f; sx = 0.5f + 0.5f * f; break;
            }
            float lat = k.C == Comp.Una ? 1 + 0.09f * o.Bombo : ahora ? 1 + 0.055f * o.Bombo : 1; if (sale > 0) { a *= 1 - sale; dy -= sale * 24; }
            if (k.C == Comp.Cinta) { dx = -mx; a *= ahora ? 1 : 0.5f; }
            Color pc = Escritorio.Mezcla(Paleta.Rgb(pal[(p.N + e.I) % 5]), B, 0.18f), pr = Escritorio.Mezcla(Paleta.Rgb(pal[1]), B, 0.28f), col = k.Tinta == 1 ? pc : k.Tinta == 3 ? pr : k.Tinta == 2 && ahora ? pr : B;
            var ca = d.Capa(s, k.Fuente, k.Tam, k.Peso, k.Curs, k.Aire); var me = Medir(s, k); float corr = s.Length < p.S.Length ? (me.X - p.W) / 2 * p.K : 0;
            d.Girar(An / 2 + p.X + dx + corr, Al / 2 + p.Y + dy, p.K * sx * lat, p.K * sy * lat, g);
            if (k.Etiqueta > 0)
            {
                float w = p.W + 30, h = k.Tam * 1.22f; var fo = k.Etiqueta == 1 ? pc : k.Etiqueta == 2 ? Color.FromArgb(238, 232, 218) : Color.FromArgb(14, 13, 18);
                if (k.Etiqueta == 2) { var pt = new Vector2[14]; for (int n = 0; n < 7; n++) { pt[n] = new(-w / 2 + w * n / 6, -h / 2 + (Az(n, p.N) - 0.5f) * 7); pt[13 - n] = new(-w / 2 + w * n / 6, h / 2 + (Az(n, p.N + 40) - 0.5f) * 7); } d.Mancha(fo, a, pt); }
                else d.Caja(-w / 2, -h / 2, w, h, k.Etiqueta == 1 ? 6 : 3, fo, a);
                if (k.Etiqueta < 3) col = Color.FromArgb(24, 18, 28);
            }
            d.Dc.DrawTextLayout(new Vector2(-me.X / 2, -me.Y / 2), ca, d.Tinta(col, a));
        }
        d.Recto();
    }

    public void Olvidar() { es = vieja = null; de = null; lookAnt = -1; }
    /// Una muestra pequena, sin depender del cuadro anterior.
    public void Mini(ID3D11RenderTargetView destino, int W, int H, float esc, Letra l, double t, int look, Vector3[] pal, Oido o) => Pintar(destino, W, H, esc, l, t, look, pal, o, 0.016);

    void Preparar(int W, int H)
    {
        if (tw == W && th == H) return; des?.Dispose(); plana?.Dispose(); vista?.Dispose(); tex?.Dispose(); tw = W; th = H;
        plana = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)W, (uint)H, 1, 1, BindFlags.RenderTarget)); using var s = plana.QueryInterface<IDXGISurface>(); des = d.Destino(s); // el texto se dibuja aqui y se copia a la que tiene versiones borrosas
        tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)W, (uint)H, 1, 0, BindFlags.RenderTarget | BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, 1, 0, ResourceOptionFlags.GenerateMips)); vista = luz.Dev.CreateShaderResourceView(tex);
    }

    /// Dibuja en el destino. Devuelve false si no hay nada que ensenar.
    public unsafe bool Pintar(ID3D11RenderTargetView destino, int W, int H, float esc, Letra l, double t, int look, Vector3[] pal, Oido o, double dt, Cristal cris = null, Ajustes aj = null, RectangleF sitio = default)
    {
        if (l == null) { es = vieja = null; de = null; return false; }
        look = Math.Clamp(look, 0, Looks.Length - 1); var k = Looks[look]; int i = l.Indice(t); if (l != de || look != lookAnt) { es = vieja = null; de = l; lookAnt = look; fila = Math.Max(i, 0); }
        bool porPalabra = k.C is not (Comp.Karaoke or Comp.Columna);
        if (porPalabra) { if (i >= 0 && es?.I != i) { if (es != null) { vieja = es; vieja.Fin = t; } es = Montar(l, i, k); } else if (i < 0) es = null; }
        Preparar(W, H); d.Empezar(des, esc); centro = new Vector2(W / esc / 2, H / esc / 2); d.Correr(centro.X - An / 2f, centro.Y - Al / 2f);
        abajo = k.C == Comp.Karaoke ? Al / 2 - 12 : k.C is Comp.Columna or Comp.Cinta || es == null || es.P.Count == 0 ? Al : Al / 2 + es.P.Max(p => p.Y + (p.H == 0 ? k.Tam : p.H) * 0.5f * p.K) + 10; con = aj?.Traducir == true && l.Trad != null && i >= 0 && i < l.Trad.Length && l.Trad[i] != "";
        if (k.C == Comp.Karaoke) Karaoke(l, t, k, pal);
        else if (k.C == Comp.Columna) Columna(l, i, k, pal, dt);
        else { if (vieja != null) { float q = (float)((t - vieja.Fin) / 0.26); if (q >= 1 || q < 0) vieja = null; else Pinta(vieja, t, pal, o, Math.Max(q, 0.001f)); } if (es != null) Pinta(es, t, pal, o, 0); }
        d.Acabar();
        var ctx = luz.Ctx; ctx.CopySubresourceRegion(tex, 0, 0, 0, 0, plana, 0); ctx.GenerateMips(vista); if (k.Post == 16 && cris != null) { cris.Pintar(destino, W, H, sitio.X, sitio.Y, (int)sitio.Width, (int)sitio.Height, vista, esc, aj, o, pal[1], true); return true; } Color c1 = Paleta.Rgb(pal[1]), c2 = Paleta.Rgb(pal[3]);
        c[0] = W; c[1] = H; c[2] = (float)(t % 3600); c[3] = k.Post; c[4] = o.Bombo; c[5] = o.Platos; c[6] = o.Nivel; c[7] = esc; c[8] = c1.R / 255f; c[9] = c1.G / 255f; c[10] = c1.B / 255f; c[12] = c2.R / 255f; c[13] = c2.G / 255f; c[14] = c2.B / 255f; fixed (float* p = c) ctx.UpdateSubresource(cb, 0, null, (nint)p, 0, 0);
        ctx.OMSetRenderTargets(destino); ctx.OMSetBlendState(null); ctx.RSSetViewport(0, 0, W, H); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.PSSetConstantBuffer(0, cb); ctx.PSSetShaderResource(0, vista); ctx.PSSetSampler(0, smp); ctx.Draw(3, 0); ctx.PSSetShaderResource(0, null); return true;
    }

    /// La traduccion de la linea, debajo y en pequeno. Va aparte para que el acabado del estilo no la deforme.
    public void Traduccion(ID2D1Bitmap1 destino, int W, int H, float esc, Letra l, double t)
    {
        int i = l.Indice(t); if (i < 0 || l.Trad == null || i >= l.Trad.Length || l.Trad[i] == "") return; float a = (float)Math.Clamp((t - l.Lineas[i].T + 0.08) / 0.3, 0, 1), tam = 25; string s = l.Trad[i]; d.Empezar(destino, esc, false); d.Correr(W / esc / 2 - An / 2f, H / esc / 2 - Al / 2f); float an = d.Ancho(s, tam, 550); if (an > An - 120) tam *= (An - 120) / an; d.Texto(s, 0, Math.Min(Al - 46, abajo), An, 40, tam, 550, 1, Color.White, 0.92f * a, 0.9f); d.Acabar();
    }
    bool con; void Karaoke(Letra l, double t, Look k, Vector3[] pal)
    {
        var (ahora, luego, va, en) = l.En(t); float s = Fuera(en), y = Al / 2 - 40 + (1 - s) * 26, tam = k.Tam; Color c = Escritorio.Mezcla(Paleta.Rgb(pal[1]), Color.White, 0.45f);
        if (ahora == "") { if (luego != "") for (int n = 0; n < 3; n++) d.Punto(An / 2 - 24 + n * 24, y + 10, 5 + 3 * MathF.Max(0, MathF.Sin((float)t * 3 - n * 0.7f)), Color.White, 0.75f); }
        else
        {
            float an = d.Ancho(ahora, tam, 700); if (an > An - 80) { tam *= (An - 80) / an; an = An - 80; } float x = (An - an) / 2; d.Texto(ahora, 0, y - 30, An, 60, tam, 700, 1, Color.White, 0.40f * s);
            d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, y - 40, x + an * va, y + 44), AntialiasMode.PerPrimitive); d.Texto(ahora, 0, y - 30, An, 60, tam, 700, 1, c, s); d.Dc.PopAxisAlignedClip();
        }
        d.Texto(luego, 40, y + (con ? 72 : 34), An - 80, 36, 22, 500, 1, Color.White, 0.55f * s);
    }
    void Columna(Letra l, int i, Look k, Vector3[] pal, double dt)
    {
        fila += (Math.Max(i, 0) - fila) * (float)(1 - Math.Exp(-dt * 9));
        for (int n = Math.Max(0, i - 3); n < Math.Min(l.Lineas.Count, i + 5); n++)
        {
            float r = n - fila, a = MathF.Abs(r); if (a > 3.4f) continue; bool es1 = n == i; string s = l.Lineas[n].S == "" ? "· · ·" : l.Lineas[n].S; float tam = k.Tam * (es1 ? 1 : 0.86f), an = d.Ancho(s, tam, 700); if (an > An - 80) tam *= (An - 80) / an;
            d.Texto(s, 0, Al / 2 + r * 62 - 30, An, 60, tam, 700, 1, es1 ? Escritorio.Mezcla(Paleta.Rgb(pal[1]), Color.White, 0.7f) : Color.White, es1 ? 1 : MathF.Max(0, 0.50f - 0.13f * a));
        }
    }
    public void Dispose() { des?.Dispose(); plana?.Dispose(); vista?.Dispose(); tex?.Dispose(); vs.Dispose(); ps.Dispose(); cb.Dispose(); smp.Dispose(); }
}
