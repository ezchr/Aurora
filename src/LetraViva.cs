using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// La letra llena la pantalla. Veinte escenas que se turnan (las cinco primeras aqui; las demas, en Escenas.cs), todas con los colores de la portada.
/// Todo se calcula a partir del segundo de la cancion: se puede saltar, pausar o volver atras y siempre sale lo mismo.
public sealed partial class LetraViva : IDisposable
{
    public static readonly string[] Escenas = { "Cartel", "Papel", "Torre", "Una a una", "Dos caras", "Muro", "Cintas", "Disco", "Neón", "Caída", "Horizonte", "Recortes", "Cuarto", "Zoom", "Cortes", "Mensajes", "Cómic", "Polvo", "Túnel", "Olas", "Dueto" }; public const int Dueto_ = 20; public static List<int> Solo(int i) => Enumerable.Range(0, Escenas.Length).Where(x => x != i).ToList();
    const string Gruesa = "Archivo Black", Serif = "Abril Fatface", Cursiva = "Great Vibes"; const int Tope = 9000;
    [StructLayout(LayoutKind.Sequential)] struct Pieza { public Vector4 O, Ex, Ey, Uv, A, B, M; }
    sealed class Pal { public string S, Cruda, Dib; public double A, B; public int N, L, Li = -1; /* linea de la letra; -1, si es el titulo */ public bool Fuerte; }
    sealed class Tramo { public int Esc, Sem; public double A, B; public List<Pal> P = new(), Antes = new(); public bool Rotulo; }

    readonly Luz luz; readonly Dibujo d; readonly Tipos tipos; readonly ID3D11VertexShader vs, vi; readonly ID3D11PixelShader pi; readonly ID3D11PixelShader[] pf = new ID3D11PixelShader[Escenas.Length]; readonly string fuente; readonly ID3D11Buffer cb, lote; readonly ID3D11ShaderResourceView loteV; readonly ID3D11SamplerState smp; readonly ID3D11BlendState mezcla; readonly float[] c = new float[32];
    readonly Pieza[] pz = new Pieza[Tope]; int n; List<Tramo> guion = new(); object deQue; string deClave = "", deFuera = "?"; Cancion can; float asp960 = 960, alto540 = 540, encoge = 1; float La => asp960 + 290; Matrix4x4 M = Matrix4x4.Identity, Mv = Matrix4x4.Identity; double t; float bom; public string Que = ""; public int Piezas;

    public LetraViva(Luz l, Dibujo d)
    {
        luz = l; this.d = d; tipos = new Tipos(l, d); var dev = l.Dev; using var r = new StreamReader(typeof(LetraViva).Assembly.GetManifestResourceStream("viva.hlsl")); string f = fuente = r.ReadToEnd(); vs = dev.CreateVertexShader(Luz.Compilar(f, "VS", "vs_5_0")); vi = dev.CreateVertexShader(Luz.Compilar(f, "VI", "vs_5_0")); pi = dev.CreatePixelShader(Luz.Compilar(f, "PI", "ps_5_0"));
        cb = dev.CreateBuffer(new BufferDescription(128, BindFlags.ConstantBuffer, ResourceUsage.Default)); int z = Marshal.SizeOf<Pieza>(); lote = dev.CreateBuffer(new BufferDescription((uint)(z * Tope), BindFlags.ShaderResource, ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, (uint)z)); loteV = dev.CreateShaderResourceView(lote);
        smp = dev.CreateSamplerState(new SamplerDescription(Vortice.Direct3D11.Filter.MinMagMipLinear, TextureAddressMode.Mirror, TextureAddressMode.Mirror, TextureAddressMode.Clamp)); mezcla = dev.CreateBlendState(Vortice.Direct3D11.BlendDescription.AlphaBlend);
        dibT = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, 2048, 1024, 1, 1, BindFlags.RenderTarget | BindFlags.ShaderResource)); dibV = dev.CreateShaderResourceView(dibT); using (var s = dibT.QueryInterface<IDXGISurface>()) dibD = d.Destino(s); d.Empezar(dibD); d.Acabar();
    }

    /// El fondo de cada escena, preparado la primera vez que sale.
    ID3D11PixelShader Fondo_(int e) => pf[e] ??= luz.Dev.CreatePixelShader(CompilaFondo(e)); byte[] CompilaFondo(int e) => Luz.Compilar($"#define MODO {e}\n" + fuente, "PF", "ps_5_0"); public void PrepararFondos() => System.Threading.Tasks.Parallel.For(0, Escenas.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => CompilaFondo(i));

    // ---- el guion ----
    static readonly HashSet<string> Flojas = new("a al ante como con cuando de del desde donde e el ella ellas ellos en entre era es esa ese eso esta este esto fue ha han hasta hay he la las le les lo los mas me mi mis muy ni no nos o para pero por porque pues que quien se ser si sin sobre solo son soy su sus tan te tu tus un una uno unos y ya yo voy va eres the and but for from her him his i im in is it its me my of on or our she so that they this to us we were with you your youre all was are be at as if do dont can a an he got get just like".Split(' '));
    static string Plana(string s) => new(s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD).Where(char.IsLetterOrDigit).ToArray());
    static float Az(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    static int Semilla(string s) { unchecked { int h = 17; foreach (char x in s) h = h * 31 + x; return h; } }

    /// El japones y el chino no separan palabras: se parte cada pocas letras, donde acaba el hiragana si se puede.
    static IEnumerable<string> Troza(string s) { if (s.Length < 6 || !s.Any(x => x >= 0x3040 && x <= 0x30FF || x >= 0x4E00 && x <= 0x9FFF)) { yield return s; yield break; } static bool Hi(char x) => x >= 0x3040 && x <= 0x309F; int a = 0; for (int i = 1; i <= s.Length; i++) { int l = i - a; if (i == s.Length || l >= 3 && s.Length - i >= 2 && (Hi(s[i - 1]) && !Hi(s[i]) || l >= 5)) { yield return s[a..i]; a = i; } } }
    static List<Pal> Palabras(string linea, double t0, double dur, int nl)
    {
        var r = new List<Pal>(); var w = linea.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(Troza).Where(x => Plana(x) != "" || x.Any(ch => ch > 0x2E80)).ToArray(); if (w.Length == 0) return r; double tot = w.Sum(Letrero.Peso), ac = 0;
        for (int i = 0; i < w.Length; i++) { double a = t0 + dur * ac / tot; ac += Letrero.Peso(w[i]); string p = Plana(w[i]), s = w[i].Trim('"', '“', '”', '(', ')', '[', ']', '¿', '?', '¡', '!', ',', '.', ';', ':', '…', '*', '-'); r.Add(new Pal { S = s == "" ? w[i] : s, Cruda = w[i], A = a, B = t0 + dur * ac / tot, N = i, L = nl, Fuerte = !Flojas.Contains(p) && p.Length > 2, Dib = Dibujos.Dame(p) }); }
        if (!r.Any(x => x.Fuerte)) r.OrderByDescending(x => x.S.Length).First().Fuerte = true; return r;
    }
    static List<Tramo> Hacer(Letra l, Cancion k, List<int> van, bool duo)
    {
        var g = new List<Tramo>(); int sem = Semilla(k.Clave), nl = 0; var ro = new[] { 0, 7, 3, 8, 17, 10 }.Where(van.Contains).ToArray(); if (ro.Length == 0) ro = van.ToArray(); double dur = k.Duracion > 0 ? k.Duracion : 900;
        void Rotulo(double a, double b) { int q = 0; for (double x = a; x < b - 1.6; x += 7) { double fin = Math.Min(b, x + 7); if (b - fin < 2.5) fin = b; int e = (a < 1 ? 0 : (int)(Az((int)a, sem) * 5.9f)) + q; if (ro.Length > 1 && g.Count > 0 && ro[e % ro.Length] == g[^1].Esc) { e++; q++; } var tr = new Tramo { Rotulo = true, Esc = ro[e % ro.Length], Sem = sem + (int)(x * 7), A = x, B = fin }; tr.P.AddRange(Palabras(k.Titulo, x + 0.35, Math.Min(1.7, (fin - x) * 0.4), nl++)); if (k.Artista != "") tr.P.AddRange(Palabras(k.Artista.Split(',')[0], x + Math.Min(3.4, (fin - x) * 0.55), Math.Min(1.3, (fin - x) * 0.25), nl++)); if (tr.P.Count > 0) g.Add(tr); q++; if (fin >= b) break; } } // sin letra que cantar: el titulo y quien la canta
        var li = l?.Lineas.Select((x, i) => (x.T, x.S, D: l.Canta(i), I: i)).Where(x => x.S.Trim() != "").ToList(); if (li == null || li.Count == 0) { Rotulo(0, dur); return g; }
        if (li[0].T > 2.6) Rotulo(0, li[0].T - 0.35); int[] orden = van.Where(x => x != Dueto_ || van.Count == 1).ToArray(); int sec = 0, va = 0, vuelta = 0, antes = -1, N = orden.Length; var ya = new Dictionary<string, int>(); void Barajar() { for (int i = N - 1; i > 0; i--) { int j = (int)(Az(vuelta * 37 + i, sem) * (i + 0.999f)); (orden[i], orden[j]) = (orden[j], orden[i]); } vuelta++; } Barajar(); { int z = Array.IndexOf(orden, 0); if (z > 0) (orden[0], orden[z]) = (orden[z], orden[0]); }
        for (int i = 0; i < li.Count;)
        {
            if (g.Count > 0) antes = g[^1].Esc; string cl = Plana(li[i].S); int esc; if (duo && sec++ % 3 == 0) esc = Dueto_; /* a dos voces: una de cada tres, y la primera */ else if (ya.TryGetValue(cl, out int es) && es != antes) esc = es; /* el estribillo vuelve siempre con la misma */ else { if (N > 1 && orden[va] == antes) { int o = (va + 1) % N; (orden[va], orden[o]) = (orden[o], orden[va]); } esc = orden[va]; if (++va == N) { Barajar(); va = 0; } ya[cl] = esc; } antes = esc; int cu = CuantasLineas(esc, i, sem); var tr = new Tramo { Esc = esc, Sem = sem + i * 131, A = li[i].T - 0.14 }; double fin = 0; int j = i;
            for (; j < li.Count && j < i + cu; j++) { if (j > i && (li[j].T - (li[j - 1].T + li[j - 1].D) > 5 || li[j].T - tr.A > 17)) break; var pw = Palabras(li[j].S, li[j].T, li[j].D, nl++); foreach (var p in pw) p.Li = li[j].I; tr.P.AddRange(pw); fin = li[j].T + li[j].D; }
            double sig = j < li.Count ? li[j].T - 0.14 : dur + 5; tr.B = sig; if (sig - fin > 7) { tr.B = fin + 2.4; } if (esc == 2) tr.Antes = g.Where(x => !x.Rotulo).TakeLast(3).SelectMany(x => x.P).TakeLast(9).ToList(); if (tr.P.Count > 0) g.Add(tr); if (sig - fin > 7) Rotulo(tr.B, sig); i = Math.Max(j, i + 1);
        }
        return g;
    }

    // ---- colores ----
    Vector3 cV, cO, cQ; bool mono; Vector3[] palAnt;
    void Tonos(Vector3[] p) { if (p == palAnt) return; palAnt = p; float Cr(Vector3 x) => MathF.Sqrt(x.Y * x.Y + x.Z * x.Z); float Dis(Vector3 a, Vector3 b) => MathF.Sqrt((a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z)); cV = p.OrderByDescending(Cr).First(); cO = p.OrderByDescending(x => Dis(x, cV)).First(); cQ = p.OrderByDescending(x => Math.Min(Dis(x, cV), Dis(x, cO))).First(); mono = Dis(cO, cV) < 0.10f; }
    /// El mismo tono de la portada, con la luz y la viveza que pide cada sitio. Una portada gris se queda gris.
    static Vector4 T(Vector3 lab, float l, float cr) { float k = MathF.Sqrt(lab.Y * lab.Y + lab.Z * lab.Z); float q = k < 0.002f ? 0 : cr * Math.Min(1, k / 0.06f) / k; for (int i = 0; i < 12; i++) { float a = lab.Y * q, b = lab.Z * q, L = l + 0.39633778f * a + 0.21580376f * b, m = l - 0.10556135f * a - 0.06385417f * b, s = l - 0.08948418f * a - 1.29148555f * b; L = L * L * L; m = m * m * m; s = s * s * s; float r = 4.07674166f * L - 3.30771159f * m + 0.23096993f * s, g = -1.268438f * L + 2.6097574f * m - 0.3413194f * s, bl = -0.00419609f * L - 0.70341861f * m + 1.7076147f * s; if (Math.Min(r, Math.Min(g, bl)) >= -0.004f && Math.Max(r, Math.Max(g, bl)) <= 1.004f) break; q *= 0.88f; } var c = Paleta.Rgb(new Vector3(l, lab.Y * q, lab.Z * q)); return new(c.R / 255f, c.G / 255f, c.B / 255f, 0); }
    /// El color mas vivo que da ese tono, sin quedar oscuro: el amarillo sale claro y el rosa, mas hondo.
    static Vector4 Vivo(Vector3 lab) { float k = MathF.Sqrt(lab.Y * lab.Y + lab.Z * lab.Z), mej = -1, ml = 0.8f; if (k < 0.03f) return T(lab, 0.84f, 0.02f); for (float l = 0.90f; l > 0.655f; l -= 0.02f) { var c = T(lab, l, 0.30f); float ma = Math.Max(c.X, Math.Max(c.Y, c.Z)), mi = Math.Min(c.X, Math.Min(c.Y, c.Z)), v = (ma - mi) + 0.75f * l; if (v > mej) { mej = v; ml = l; } } return T(lab, ml, 0.30f); }
    static Vector4 Me(Vector4 a, Vector4 b, float k) => a + (b - a) * Math.Clamp(k, 0, 1);

    // ---- piezas ----
    static float Sal(float x) => 1 - MathF.Pow(1 - Math.Clamp(x, 0, 1), 3); static float Sal5(float x) => 1 - MathF.Pow(1 - Math.Clamp(x, 0, 1), 5); static float Reb(float x) { x = Math.Clamp(x, 0, 1); float y = x - 1; return 1 + 2.7f * y * y * y + 1.7f * y * y; } static float Sua(float x) { x = Math.Clamp(x, 0, 1); return x * x * x * (x * (x * 6 - 15) + 10); } static float U(double t, double a, double d) => (float)Math.Clamp((t - a) / d, 0, 1);
    void Letra_(string f, char ch, Vector3 o, float tam, Vector3 ux, Vector3 uy, Vector4 a, Vector4 b, float alfa, float borroso = 0, float vx = 0, float vy = 0, float suma = 0, float lado = 0, float cursi = 0, bool estela = false, float borde = 0, float y0 = -9, float y1 = 9)
    {
        if (alfa <= 0.004f || n >= Tope) return; var g = tipos.Dame(f, ch); if (!g.Listo || g.Vacio) return; float r0 = 0, r1 = 1; if (y0 > -9 || y1 < 9) { r0 = Math.Clamp((y0 - g.Y0) / (g.Y1 - g.Y0), 0, 1); r1 = Math.Clamp((y1 - g.Y0) / (g.Y1 - g.Y0), 0, 1); if (r1 - r0 < 0.002f) return; } /* solo una rebanada de la letra */ float w = (g.X1 - g.X0) * tam, h = (g.Y1 - g.Y0) * tam; var p = o + ux * (g.X0 * tam - g.Y0 * tam * cursi) + uy * (g.Y0 * tam); var ex = ux * w; var ey = uy * h - ux * (h * cursi); if (r1 - r0 < 1) { p += ey * r0; ey *= r1 - r0; }
        if (estela) { var a0 = Pan(p, M); var a1 = Pan(p, Mv); float lx = Math.Abs(Pan(p + ex, M).X - a0.X), ly = Math.Abs(Pan(p + ey, M).Y - a0.Y); vx += Math.Clamp((a0.X - a1.X) / Math.Max(lx, 6), -1.6f, 1.6f); vy += Math.Clamp((a0.Y - a1.Y) / Math.Max(ly, 6), -1.6f, 1.6f); if (MathF.Abs(vx) + MathF.Abs(vy) < 0.03f) vx = vy = 0; }
        p = Vector3.Transform(p, M); ex = Vector3.TransformNormal(ex, M); ey = Vector3.TransformNormal(ey, M); b.W = suma; pz[n++] = new Pieza { O = new(p, 0), Ex = new(ex, alfa), Ey = new(ey, borroso), Uv = new(g.U0, g.V0 + (g.V1 - g.V0) * r0, g.U1, g.V0 + (g.V1 - g.V0) * r1), A = a, B = b, M = new(vx, vy, lado, borde) };
    }
    /// Una letra con canto: la cara y, detras, las capas que le dan cuerpo, cada una corrida «paso».
    void Canto(string f, char ch, Vector3 o, float tam, Vector3 ux, Vector3 uy, Vector4 a, Vector4 b, Vector4 la, Vector3 paso, int cap, float alfa, float vy = 0) { if (n + 2 > Tope) return; int antes = n; Letra_(f, ch, o, tam, ux, uy, a, b, alfa, 0, 0, vy); if (n == antes) return; pz[n - 1].O.W = 4; pz[n++] = new Pieza { O = new(Vector3.TransformNormal(paso, M), 5), A = la, M = new(cap, 0, 0, 0) }; }
    static Vector2 Pan(Vector3 p, Matrix4x4 m) { p = Vector3.Transform(p, m); float h = Math.Max(0.06f, 1 + p.Z / 1500); return new(p.X / h, p.Y / h); }
    /// Un trazo de puntas redondas, o una caja si es ancho.
    void Raya(Vector2 a, Vector2 b, float g, Vector4 co, float alfa, float lado = 0, float red = -1, float z = 0) { if (alfa <= 0.004f || n >= Tope) return; var v = b - a; float l = v.Length(); var u = l < 0.01f ? new Vector2(1, 0) : v / l; var w = new Vector2(-u.Y, u.X); float m = 1.5f; var o = a - u * (g / 2 + m) - w * (g / 2 + m); var p = Vector3.Transform(new Vector3(o, z), M); co.W = 0; pz[n++] = new Pieza { O = new(p, 1), Ex = new(Vector3.TransformNormal(new Vector3(u * (l + g + 2 * m), 0), M), alfa), Ey = new(Vector3.TransformNormal(new Vector3(w * (g + 2 * m), 0), M), 0), Uv = new(m, 0, 0, 0), A = co, B = co, M = new(0, 0, lado, red < 0 ? g / 2 : red) }; }
    /// Una sombra ancha y muy suave, para que las letras se lean sobre cualquier portada.
    void Penumbra(Vector3 ce, float ancho, float alto, Vector3 ux, Vector3 uy, float suave, float alfa) { if (alfa <= 0.004f || n >= Tope) return; float w = ancho + 2 * suave, h = alto + 2 * suave; var p = Vector3.Transform(ce - ux * (w / 2) - uy * (h / 2), M); pz[n++] = new Pieza { O = new(p, 1), Ex = new(Vector3.TransformNormal(ux * w, M), alfa), Ey = new(Vector3.TransformNormal(uy * h, M), suave), Uv = new(suave, 0, 0, 0), M = new(0, 0, 0, Math.Min(ancho, alto) * 0.5f) }; }
    void Dib(string e, Vector2 ce, float tam, float giro, float alfa, float cuadros, Vector4 tinte, float cuanto) { if (alfa <= 0.004f || n >= Tope) return; int i = Hueco(e); if (i < 0) return; var u = new Vector2(MathF.Cos(giro), MathF.Sin(giro)); var w = new Vector2(-u.Y, u.X); var o = ce - (u + w) * tam / 2; float x = i % 8 / 8f, y = i / 8 / 4f; pz[n++] = new Pieza { O = new(Vector3.Transform(new Vector3(o, 0), M), 2), Ex = new(Vector3.TransformNormal(new Vector3(u * tam, 0), M), alfa), Ey = new(Vector3.TransformNormal(new Vector3(w * tam, 0), M), 0), Uv = new(x + 0.001f, y + 0.002f, x + 0.124f, y + 0.248f), A = tinte, B = new(cuanto, 0, 0, 0), M = new(0, 0, 0, cuadros) }; }

    readonly ID3D11Texture2D dibT; readonly ID3D11ShaderResourceView dibV; readonly ID2D1Bitmap1 dibD; readonly Dictionary<string, int> huecos = new(); readonly List<string> porPintar = new();
    int Hueco(string e) { if (huecos.TryGetValue(e, out int i)) return i; if (huecos.Count >= 32) { huecos.Clear(); porPintar.Clear(); } huecos[e] = huecos.Count; porPintar.Add(e); return -1; }
    void PintarDibujos()
    {
        if (porPintar.Count == 0) return; foreach (var e in porPintar.ToArray()) { if (!huecos.TryGetValue(e, out int i)) continue; float x = i % 8 * 256, y = i / 8 * 256; if (e[0] == '@') { Retrato(e, x, y); continue; } d.Empezar(dibD, 1, false); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(x, y, x + 256, y + 256), AntialiasMode.Aliased); d.Dc.Clear(new Vortice.Mathematics.Color4(0, 0, 0, 0)); var l = d.Capa(e, "Segoe UI Emoji", 176, 400, false, 0); d.Dc.DrawTextLayout(new Vector2(x + 128 - l.Metrics.Width / 2, y + 128 - l.Metrics.Height / 2), l, d.Tinta(Color.White), DrawTextOptions.EnableColorFont); d.Dc.PopAxisAlignedClip(); d.Acabar(); } porPintar.Clear();
    }

    /// La foto de un cantante, en redondo; sin foto, su inicial. Clave: @archivo|nombre.
    void Retrato(string e, float x, float y)
    {
        var q = e[1..].Split('|'); ID2D1Bitmap1 f = null; if (q[0] != "") try { using var b = new Bitmap(q[0]); int l = Math.Min(b.Width, b.Height); using var c2 = b.Clone(new Rectangle((b.Width - l) / 2, (b.Height - l) / 3, l, l), System.Drawing.Imaging.PixelFormat.Format32bppPArgb); f = d.Subir(c2); } catch (Exception z) { Diario.Apuntar("retrato", z); }
        d.Empezar(dibD, 1, false); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(x, y, x + 256, y + 256), AntialiasMode.Aliased); d.Dc.Clear(new Vortice.Mathematics.Color4(0, 0, 0, 0)); if (f != null) d.Foto(f, x + 4, y + 4, 248, 248, 124); else { int s = Semilla(q[1]); d.Punto(x + 128, y + 128, 124, Color.FromArgb(70 + (s & 63), 62 + (s >> 6 & 63), 96 + (s >> 12 & 63))); d.Texto(q[1] == "" ? "?" : q[1][..1].ToUpperInvariant(), x, y + 44, 256, 168, 132, 700, 1, Color.White, 0.92f); } d.Dc.PopAxisAlignedClip(); d.Acabar(); f?.Dispose();
    }

    // ---- la portada en grande ----
    ID3D11ShaderResourceView foto; string fotoDe = ""; volatile Bitmap llega; volatile string llegaDe = ""; int serie = -1; static readonly System.Net.Http.HttpClient web = new() { Timeout = TimeSpan.FromSeconds(12) };
    void Portada(Cancion k)
    {
        if (fotoDe != k.Clave || serie != k.Serie && k.Portada != null) { bool otra = fotoDe != k.Clave; fotoDe = k.Clave; serie = k.Serie; if (k.Portada != null && (otra || llegaDe != k.Clave)) { foto?.Dispose(); foto = Subir(k.Portada); } if (otra && k.Artista != "" && !k.ArtistaDeducido) { string cl = k.Clave, ar = k.Artista.Split(',')[0], ti = k.Titulo; Task.Run(async () => { var b = await Grande(ar, ti); if (b != null && fotoDe == cl) { llegaDe = cl; llega = b; } }); } }
        if (llega is { } g) { llega = null; if (llegaDe == k.Clave) { foto?.Dispose(); foto = Subir(g); } g.Dispose(); }
    }
    /// La portada que da el reproductor mide 640 puntos; en pantalla completa hace falta mas. El catalogo de Apple la tiene grande.
    static async Task<Bitmap> Grande(string artista, string titulo)
    {
        try { var j = JsonDocument.Parse(await web.GetStringAsync("https://itunes.apple.com/search?entity=song&limit=8&term=" + Uri.EscapeDataString(artista + " " + titulo))).RootElement.GetProperty("results"); string a = Clip.Llano(artista), s = Clip.Llano(titulo); foreach (var e in j.EnumerateArray()) { string G(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; if (!Clip.Llano(G("artistName")).Contains(a) || !Clip.Llano(G("trackName")).StartsWith(s) && !s.StartsWith(Clip.Llano(G("trackName"))) || G("artworkUrl100") == "") continue; using var ms = new MemoryStream(await web.GetByteArrayAsync(G("artworkUrl100").Replace("100x100bb", "1400x1400bb"))); using var b = new Bitmap(ms); return new Bitmap(b, 1400, 1400); } } catch (Exception e) { Diario.Apuntar("portada grande", e); } return null;
    }
    ID3D11ShaderResourceView Subir(Bitmap m) { lock (m) return Subir_(m); } unsafe ID3D11ShaderResourceView Subir_(Bitmap m) { var x = m.LockBits(new Rectangle(0, 0, m.Width, m.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); try { using var tx = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)m.Width, (uint)m.Height, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, ResourceUsage.Default, CpuAccessFlags.None, 1, 0, ResourceOptionFlags.GenerateMips)); luz.Ctx.UpdateSubresource(tx, 0, null, x.Scan0, (uint)x.Stride, 0); var v = luz.Dev.CreateShaderResourceView(tx); luz.Ctx.GenerateMips(v); return v; } finally { m.UnlockBits(x); } }

    // ---- 1. cartel ----
    void Cartel(Tramo s)
    {
        var a = T(cV, 0.30f, 0.17f); var b = T(cQ, 0.46f, 0.21f); Color4(12, a); Color4(16, b); Color4(20, a); Color4(24, a); { float hay = 0; foreach (var p in s.P) hay = Math.Max(hay, Sua(U(t, p.A - 0.05, 0.5))); c[29] = hay; } foreach (var g in s.P.GroupBy(p => p.L)) { var w = g.ToList(); double sig = s.P.FirstOrDefault(p => p.L > g.Key)?.A ?? s.B; if (t < w[0].A - 0.02 || t > sig + 0.22) continue; Linea(w, s, U(t, sig - 0.06, 0.17)); }
    }
    void Linea(List<Pal> w, Tramo s, float sale)
    {
        var fi = new List<(List<Pal> P, bool G)>(); var ac = new List<Pal>(); foreach (var p in w) { if (p.Fuerte && p.S.Length > 2) { if (ac.Count > 0) fi.Add((ac, false)); fi.Add((new() { p }, true)); ac = new(); } else ac.Add(p); } if (ac.Count > 0) fi.Add((ac, false));
        while (fi.Count > 5) { int m = -1; for (int i = 0; i < fi.Count; i++) if (fi[i].G && (m < 0 || fi[i].P[0].S.Length < fi[m].P[0].S.Length)) m = i; if (m < 0 || fi.Count(x => x.G) < 2) { fi[0] = (fi[0].P.Concat(fi[1].P).ToList(), false); fi.RemoveAt(1); continue; } var j = new List<Pal>(fi[m].P); int q0 = m, q1 = m; if (m > 0 && !fi[m - 1].G) { j.InsertRange(0, fi[m - 1].P); q0--; } if (m < fi.Count - 1 && !fi[m + 1].G) { j.AddRange(fi[m + 1].P); q1++; } fi.RemoveRange(q0, q1 - q0 + 1); fi.Insert(q0, (j, false)); if (q0 == q1 && fi.Count > 5) { int v = q0 > 0 ? q0 - 1 : 0; fi[v] = (fi[v].P.Concat(fi[v + 1].P).ToList(), false); fi.RemoveAt(v + 1); } }
        int sem = s.Sem + w[0].L * 17; string Tx(List<Pal> p) => string.Join(" ", p.Select(x => x.S)).ToUpperInvariant(); float An(string x) => tipos.Medir(Gruesa, x).Ancho; int gr = fi.Count(x => x.G); var tam = new float[fi.Count]; var an = new float[fi.Count]; float alto = 0; for (int i = 0; i < fi.Count; i++) { string x = Tx(fi[i].P); float e = An(x); tam[i] = fi[i].G ? Math.Clamp((960 + 240 * Az(i, sem)) / e, 130, gr == 1 ? 430 : 340) : Math.Clamp(980 / e, 70, 128); an[i] = e * tam[i]; alto += tam[i] * 0.86f; } float k = Math.Min(1.22f, 830 / alto); k = Math.Min(k, 1640 / an.Max()); float y = -alto * k / 2;
        double t0 = w[0].A; float vida = (float)(t - t0), ex = Sua(sale); float gir = (Az(3, sem) - 0.5f) * 0.30f + 0.03f * MathF.Sin((float)t * 0.5f), zoom = 1 + 0.012f * Math.Min(vida, 6) + ex * 0.30f; Mirada(gir, 0.05f, -0.055f + 0.03f * (Az(4, sem) - 0.5f), zoom, Vector3.Zero); float al = 1 - ex; int chicas = 0; float ref0 = 0;
        for (int pasa = 0; pasa < 2; pasa++) { float yy = y; chicas = 0; for (int i = 0; i < fi.Count; i++)
        {   // primero todas las sombras, luego las letras
            float ta = tam[i] * k, w0 = an[i] * k, x0 = fi[i].G ? -w0 / 2 + (Az(i, sem + 1) - 0.5f) * 170 : (Az(i, sem + 2) < 0.6f ? ref0 + 30 : ref0 + 420 - w0 * 0.2f); x0 = Math.Clamp(x0, -840, 840 - w0); if (fi[i].G) ref0 = x0; else if (i == 0 && fi.Count > 1 && fi[1].G) x0 = Math.Clamp(-an[1] * k / 2 + 60, -840, 840 - w0); yy += ta * 0.86f; float rg = (Az(i, sem + 5) - 0.5f) * (fi[i].G ? 0.10f : 0.13f); var ux = new Vector3(MathF.Cos(rg), MathF.Sin(rg), 0); var uy = new Vector3(-ux.Y, ux.X, 0); var o = new Vector3(x0 + w0 / 2, yy - ta * 0.10f, 0) - ux * (w0 / 2);
            Vector4 ca, cb2, la; if (fi[i].G) { ca = T(cV, mono ? 0.97f : 0.92f, 0.07f); cb2 = T(cV, 0.76f, 0.17f); la = T(cV, 0.34f, 0.17f); } else if (chicas++ % 2 == 0) { ca = mono ? T(cO, 0.90f, 0.12f) : T(cO, 0.91f, 0.14f); cb2 = T(cO, mono ? 0.74f : 0.83f, 0.17f); la = T(cO, 0.36f, 0.12f); } else { ca = T(cQ, 0.80f, 0.20f); cb2 = T(cQ, 0.66f, 0.25f); la = T(cQ, 0.30f, 0.15f); }
            if (pasa == 0) Penumbra(o + ux * (w0 / 2) - uy * (ta * 0.34f), w0 * 0.94f, ta * 0.42f, ux, uy, 105, 0.50f * al * U(t, fi[i].P[0].A, 0.35)); float x = 0; foreach (var p in fi[i].P) { string q = p.S.ToUpperInvariant(); var me = tipos.Medir(Gruesa, q); bool ahora = t >= p.A && t < p.B + 0.1; float lat = ahora ? 1 + 0.045f * bom : 1; for (int j = 0; j < q.Length; j++)
            {
                double a = p.A + j * Math.Min(0.028, (p.B - p.A) * 0.5 / q.Length); float u = U(t, a, 0.30); if (u <= 0) continue; float e = Sal(u), jr = fi[i].G ? (Az(j * 7 + i, sem) - 0.5f) * 0.10f : 0, jy = fi[i].G ? (Az(j * 5 + i, sem + 9) - 0.5f) * 0.045f * ta : 0; var vx = Vector3.Normalize(ux + uy * jr); var vy = new Vector3(-vx.Y, vx.X, 0); float esc = ta * (0.62f + 0.38f * Reb(u)) * lat; var ce = o + ux * ((x + me.X[j]) * ta) + uy * (jy + (1 - e) * 70) + new Vector3(0, 0, -(1 - e) * 520); float ap = Math.Min(1, u * 3.2f) * al, vyy = (1 - e) * 0.55f;
                if (pasa == 0) { Letra_(Gruesa, q[j], ce + new Vector3(0.050f * ta, 0.085f * ta, 0), esc, vx, vy, default, default, 0.42f * ap, 0.20f); continue; } int cap = fi[i].G ? 11 : 6; float pa = ta * (fi[i].G ? 0.0040f : 0.0050f); Canto(Gruesa, q[j], ce, esc, vx, vy, ca, cb2, la, new(pa * 0.55f, pa, 1.5f), cap, ap, vyy);
            } x += me.Ancho + 0.27f; }
        } }
    }
    void Mirada(float giro, float cabeceo, float ladeo, float zoom, Vector3 centro) => M = Mv = Matrix4x4.CreateTranslation(-centro) * Matrix4x4.CreateScale(zoom) * Matrix4x4.CreateRotationZ(ladeo) * Matrix4x4.CreateRotationY(giro) * Matrix4x4.CreateRotationX(cabeceo);
    void Color4(int i, Vector4 v) { c[i] = v.X; c[i + 1] = v.Y; c[i + 2] = v.Z; c[i + 3] = 1; }

    // ---- 2. papel ----
    void Papel(Tramo s)
    {
        M = Mv = Matrix4x4.Identity; int ln = s.P.LastOrDefault(p => p.A - 0.02 <= t)?.L ?? s.P[0].L; var w = s.P.Where(p => p.L == ln).ToList(); double t0 = w[0].A, sig = s.P.FirstOrDefault(p => p.L > ln)?.A ?? s.B; bool ult = ln == s.P[^1].L; double oscurece = ult && w.Count > 2 ? w.Last(p => p.Fuerte || p == w[^1]).A : 1e9; float noche = t >= oscurece ? 1 : 0;
        var acento = mono ? T(cO, 0.62f, 0.17f) : T(cO, 0.68f, 0.15f); var otro = T(cV, 0.72f, 0.15f); var tinta = T(cV, 0.24f, 0.07f); Vector4 viva = noche > 0 ? T(cO, 0.84f, 0.15f) : acento, base_ = noche > 0 ? viva : tinta, linea = noche > 0 ? T(cV, 0.80f, 0.06f) : T(cV, 0.30f, 0.05f); Color4(12, T(cV, 0.945f, 0.022f)); Color4(16, acento); Color4(20, otro); Color4(24, T(cV, 0.20f, 0.012f)); double tr0 = s.P[0].A; c[28] = 0.05f + 0.52f * Sua(U(t, tr0, 1.1)) + 0.035f * MathF.Sin((float)(t * 0.9)); c[29] = 0.60f; c[31] = noche;
        float tam = 96, esp = 0.27f; float An(IEnumerable<Pal> q) => q.Sum(p => tipos.Medir(Gruesa, p.Cruda).Ancho + esp) - esp; float tot = An(w); int corte = w.Count; if (tot * 76 <= 1610) tam = Math.Min(tam, 1610 / tot); else if (w.Count > 1) { corte = Enumerable.Range(1, w.Count - 1).OrderBy(i => Math.Max(An(w.Take(i)), An(w.Skip(i)))).First(); tot = Math.Max(An(w.Take(corte)), An(w.Skip(corte))); } tam = Math.Min(tam * (corte == w.Count && tot * tam < 700 ? 1.35f : 1), 1600 / tot); float X0 = Math.Max(-820, -tot * tam / 2 - 240 * Math.Min(1, 700 / (tot * tam))), Y0 = corte < w.Count ? -tam * 0.35f : tam * 0.33f; float fuera = 1 - U(t, sig - 0.13, 0.13); int np = 0; var act = w.LastOrDefault(p => p.A <= t); float cx = X0, cy = Y0; bool escribe = false;
        // rayitas que saltan con cada palabra
        if (act != null) for (int i = 0; i < 11; i++) { float u = U(t, act.A + 0.02 * (i % 3), 0.34); if (u <= 0 || u >= 1 || Az(i, act.N + s.Sem) < 0.25f) continue; float an = i / 11f * MathF.Tau + Az(i, act.N * 3 + 1) * 0.5f, r = 430 + 300 * Az(i, act.N * 5) + 60 * Sal(u), lg = 26 + 46 * Az(i, 7); var di = new Vector2(MathF.Cos(an) * 1.35f, MathF.Sin(an) * 0.72f); var p0 = di * r; var no = Vector2.Normalize(new Vector2(di.X, di.Y)); var pe = new Vector2(-no.Y, no.X) * (Az(i, 11) - 0.5f) * 16; var p1 = p0 + no * lg * Sal(u) + pe; var p2 = p0 + no * lg * 2 * Sal(u); float g = 3.4f * (1 - u); var co = i % 3 == 0 ? otro : linea; Raya(p0, p1, g, co, 0.8f * (1 - u * u)); Raya(p1, p2, g * 0.7f, co, 0.8f * (1 - u * u)); }
        for (int i = 0; i < w.Count; i++)
        {
            var p = w[i]; bool seg = i >= corte; if (i == corte) { cx = X0; cy += tam * 1.28f; } var me = tipos.Medir(Gruesa, p.Cruda); float wp = me.Ancho * tam, xm = cx + wp / 2; if (t >= p.A)
            {
                double du = Math.Clamp((p.B - p.A) * 0.72, 0.09, 0.42); float u = U(t, p.A, du); int van = Math.Clamp((int)MathF.Ceiling(u * p.Cruda.Length), 1, p.Cruda.Length); bool esAct = p == act; for (int j = 0; j < van; j++) { double ta = p.A + du * j / p.Cruda.Length; float ed = U(t, ta, 0.32); var co = noche > 0 ? esAct && ult ? T(cV, 0.82f, 0.15f) : base_ : Me(viva, base_, ed * ed); Letra_(Gruesa, p.Cruda[j], new Vector3(cx + me.X[j] * tam, cy, 0), tam, Vector3.UnitX, Vector3.UnitY, co, co, Math.Min(1, 0.25f + ed * 5) * fuera, 0, (1 - U(t, ta, 0.10)) * 0.5f); }
                float fx = cx + (van < p.Cruda.Length ? me.X[van] : me.Ancho) * tam; if (u < 1) { escribe = true; float bl = tam * (0.35f + 0.75f * (1 - u)); for (int q = 0; q < 4; q++) Raya(new(fx + bl * q / 4f + 3, cy - tam * 0.34f), new(fx + bl * (q + 1) / 4f - 1, cy - tam * 0.34f), tam * 0.74f, noche > 0 ? viva : tinta, (0.95f - 0.22f * q) * fuera, 0, 1); } else if (esAct && !escribe) Raya(new(fx + 13, cy - tam * 0.72f), new(fx + 13, cy + tam * 0.08f), 2.6f, base_, (MathF.Sin((float)t * 9) > -0.2f ? 0.85f : 0) * fuera);
                if (p.Fuerte)
                {
                    np++; bool arr = np % 2 == 1; float dentro = Math.Min(1, U(t, p.A, 0.10) * 1.0f) * (1 - U(t, i + 1 < w.Count && w[i + 1].Fuerte ? p.B - 0.09 : p.B + 0.10, i + 1 < w.Count && w[i + 1].Fuerte ? 0.10 : 0.22)) * fuera; if (p.Dib != null) { float e = Reb(U(t, p.A + 0.06, 0.36)); float px = 1 - fuera; Dib(p.Dib, new(xm + (arr ? 26 : 10), (corte < w.Count ? seg ? cy + tam * 1.45f : cy - tam * 2.0f : arr ? cy - tam * 2.15f : cy + tam * 1.45f)), 176 * e, (arr ? 0.22f : -0.12f) + 0.05f * MathF.Sin((float)t * 2 + np), U(t, p.A + 0.06, 0.08) * (1 - px * 0.6f), px > 0 ? 34 - 26 * px : 0, T(cV, 0.72f, 0.16f), 0.28f); }
                    else if (dentro > 0) { string q = p.S.ToLowerInvariant(); var mc = tipos.Medir(Cursiva, q); float t1 = Math.Min(330, 900 / mc.Ancho), t2 = t1 * 0.56f, f1 = cy - tam * (corte < w.Count && seg ? 2.35f : 1.45f), f2 = cy + tam * (corte < w.Count && !seg ? 2.9f : 1.75f); float mv = (float)(t - p.A) * 26; for (int j = 0; j < q.Length; j++) { Letra_(Cursiva, q[j], new Vector3(xm - mc.Ancho * t1 * 0.62f - mv + mc.X[j] * t1, f1, 0), t1, Vector3.UnitX, Vector3.UnitY, base_, base_, 0.26f * dentro, 0.13f); Letra_(Cursiva, q[j], new Vector3(xm - mc.Ancho * t2 / 2 + mv + mc.X[j] * t2, f2, 0), t2, Vector3.UnitX, Vector3.UnitY, base_, base_, 0.88f * dentro, 0.01f + 0.10f * (1 - U(t, p.A, 0.2))); } }
                    float ov = U(t, p.A + 0.08, 0.42), qa = (1 - U(t, p.B + 0.55, 0.25)) * fuera * (noche > 0 ? 0 : 1); if (ov > 0 && qa > 0) { float rx = wp / 2 + tam * 0.30f, ry = tam * 0.62f, tot2 = MathF.Tau * 1.94f; int sg = 64; Vector2 Pu(float a) { float vz = a / MathF.Tau, k = 1 + 0.10f * MathF.Sin(vz * 3.1f + np) - 0.05f * vz; return new(xm + MathF.Cos(a - 2.2f + 0.10f * vz) * rx * k + 8 * vz, cy - tam * 0.33f + MathF.Sin(a - 2.2f) * ry * (1.06f - 0.11f * vz)); } int hasta = (int)(sg * Sal(ov)); for (int j = 0; j < hasta; j++) Raya(Pu(tot2 * j / sg), Pu(tot2 * (j + 1) / sg), 1.9f, linea, 0.72f * qa); }
                }
            }
            cx += wp + esp * tam;
        }
    }

    // ---- 3. torre ----
    static List<Pal> Todas(Tramo s) => s.Antes.Count == 0 ? s.P : s.Antes.Concat(s.P).ToList(); const float Lejos = 1000; static float Mengua(float h) => MathF.Min(1.12f, MathF.Exp(-h / Lejos)); /* cuanto encoge lo que ya quedo arriba */
    (float Y, bool D, float Al, float An, float Ta)[] Alzar(Tramo s)
    {
        var P = Todas(s); var r = new (float, bool, float, float, float)[P.Count]; float yi = 0, yd = 0; bool der = true; int van = 0; for (int i = 0; i < r.Length; i++) { if (i > 0 && (van >= 2 || Az(i, s.Sem) < 0.45f)) { der = !der; van = 0; } van++; string q = P[i].S.ToUpperInvariant(); float ta = (q.Length <= 3 ? 380 : 330) * (0.90f + 0.25f * Az(i, s.Sem + 4)), an = tipos.Medir(Serif, q).Ancho * ta * 0.86f, al = ta * 0.76f, y = der ? Math.Max(yd, yi - al) : Math.Max(yi, yd - al); r[i] = (y, der, al, an, ta); if (der) yd = y + al; else yi = y + al; } return r;
    }
    Matrix4x4 Camara(List<Pal> P, (float Y, bool D, float Al, float An, float Ta)[] z, double x, out float nivel)
    {
        int k = Math.Max(0, P.FindLastIndex(p => p.A - 0.10 <= x)); (float G, Vector3 C, float Z) Pose(int i) { var q = z[i]; float m = Math.Min(q.An, 1100) * 0.46f, c45 = 0.7071f; return (q.D ? 0.27f : -0.27f, new Vector3((q.D ? m : -m) * c45 * 0.80f, q.Y + q.Al * 0.10f, m * c45), Math.Clamp(1200 / Math.Max(q.An, 600), 0.62f, 1.42f)); } var a = Pose(Math.Max(0, k - 5)); for (int i = Math.Max(1, k - 4); i <= k; i++) { var b = Pose(i); float u = Sua(U(x, P[i].A - 0.10, 0.44)); a = (a.G + (b.G - a.G) * u, Vector3.Lerp(a.C, b.C, u), a.Z + (b.Z - a.Z) * u); }
        nivel = a.C.Y; return Matrix4x4.CreateTranslation(-a.C) * Matrix4x4.CreateRotationY(a.G + 0.03f * MathF.Sin((float)x * 0.6f)) * Matrix4x4.CreateRotationX(-0.50f) * Matrix4x4.CreateScale(a.Z) * Matrix4x4.CreateRotationZ(0.05f * MathF.Sin((float)x * 0.35f)) * Matrix4x4.CreateTranslation(0, 215, 60);
    }
    void Torre(Tramo s)
    {
        Color4(12, T(cV, 0.17f, 0.10f)); Color4(16, T(cV, 0.40f, 0.21f)); Color4(20, T(mono ? cV : cQ, 0.60f, 0.25f)); Color4(24, default); var z = Alzar(s); var P = Todas(s); M = Camara(P, z, t, out float ni); Mv = Camara(P, z, t - 0.022, out _); int k = P.FindLastIndex(p => p.A - 0.10 <= t); var luzc = T(mono ? cO : cO, 0.88f, 0.12f); var cl = Me(luzc, new(1, 1, 1, 0), 0.10f + 0.55f * bom);
        for (int pasa = 0; pasa < 2; pasa++) for (int i = Math.Max(0, k - 17); i <= k; i++)
        {
            var p = P[i]; var q = z[i]; string x = p.S.ToUpperInvariant(); var me = tipos.Medir(Serif, x); float h0 = ni - (q.Y + q.Al), en = h0 > 0 ? Mengua(h0) : 1, yy = h0 > 0 ? ni - Lejos * (1 - MathF.Exp(-h0 / Lejos)) : q.Y + q.Al; if (en < 0.05f) continue; const float c45 = 0.7071f; var ux = q.D ? new Vector3(c45, 0, c45) : new Vector3(c45, 0, -c45); var o = (q.D ? Vector3.Zero : ux * (-q.An * en)) + new Vector3(0, yy - q.Al * 0.06f * en, 0); if (q.D) o += ux * 14 * en; else o -= ux * 14 * en; float ta = q.Ta * en;
            for (int j = 0; j < x.Length; j++) { float u = U(t, p.A - 0.05 + j * 0.018, 0.26); if (u <= 0) continue; float e = Sal(u); var at = o + ux * (me.X[j] * ta * 0.86f) + new Vector3(0, (1 - e) * 90, 0); if (pasa == 0) Letra_(Serif, x[j], at, ta, ux * 0.86f, Vector3.UnitY, luzc, luzc, 0.34f * u * (0.7f + 0.6f * bom), 0.46f, 0, 0, 1, 0, 0, true); else Letra_(Serif, x[j], at, ta, ux * 0.86f, Vector3.UnitY, cl, cl, Math.Min(1, u * 2), (1 - u) * 0.16f, 0, (1 - e) * 0.5f, 0, 0, 0, true); }
        }
    }

    // ---- 4. una a una ----
    void Una(Tramo s)
    {
        Color4(12, T(cV, 0.15f, 0.07f)); Color4(16, T(cV, 0.56f, 0.24f)); Color4(20, T(mono ? cV : cQ, 0.80f, 0.13f)); Color4(24, default); M = Mv = Matrix4x4.CreateRotationZ(-0.035f + 0.012f * MathF.Sin((float)t * 0.5f)); int k = s.P.FindLastIndex(p => p.A <= t); if (k < 0) return; var claro = T(mono ? cO : cO, 0.93f, 0.055f); var gris = Me(T(cV, 0.78f, 0.03f), T(cO, 0.74f, 0.06f), 0.5f);
        for (int i = Math.Max(0, k - 5); i <= k; i++)
        {
            float ra = 0; for (int j = i + 1; j <= k; j++) ra += Sal(U(t, s.P[j].A, 0.30)); if (ra > 4.6f) continue; var p = s.P[i]; var me = tipos.Medir(Gruesa, p.S); float ta0 = Math.Min(270, 1420 / me.Ancho), es = MathF.Pow(0.40f, MathF.Min(ra, 1)) * MathF.Pow(0.70f, Math.Max(0, ra - 1)), y = 75 - (ra <= 1 ? 262 * ra : 262 + 74 * (1 - MathF.Pow(0.66f, ra - 1)) / 0.34f), xx = (Az(i, s.Sem) - 0.5f) * 250 * Math.Min(1, ra) * (1.1f - 0.12f * ra), ta = ta0 * es * (ra < 0.05f ? 1 + 0.035f * bom : 1), u = U(t, p.A, 0.32), e = Sal5(u), al = Math.Min(1, u * 4) * Math.Clamp(1.12f - 0.24f * ra, 0, 1); var co = Me(claro, gris, ra); float gi = (Az(i, s.Sem + 2) - 0.5f) * 0.08f * Math.Min(1, ra); var ux = new Vector3(MathF.Cos(gi), MathF.Sin(gi), 0); var uy = new Vector3(-ux.Y, ux.X, 0); var o = new Vector3(xx, y, 0) - ux * (me.Ancho * ta / 2);
            for (int j = 0; j < p.S.Length; j++) { float lj = (Az(j, i) - 0.5f) * 0.5f, ej = Sal5(U(t, p.A + 0.03 * Az(j, i + 9), 0.32)), ba = MathF.Pow(1 - ej, 1.2f); var at = o + ux * (me.X[j] * ta) + uy * (ba * (430 + 200 * lj)); if (ra < 0.5f) Letra_(Gruesa, p.S[j], at + new Vector3(ta * 0.03f, ta * 0.05f, 0), ta, ux, uy, default, default, 0.22f * al * (1 - ba), 0.28f, 0, 0, 0, 0, 0.10f); Letra_(Gruesa, p.S[j], at, ta, ux, uy, co, co, al * (1 - 0.35f * ba), 0.10f * ba, 0, ba * (3.0f + 1.6f * lj), 0, 0, 0.10f); }
        }
    }

    // ---- 5. dos caras ----
    static List<List<Pal>> Cartas(Tramo s) { var r = new List<List<Pal>>(); foreach (var p in s.P) { var u = r.LastOrDefault(); if (u != null && u.Count < 3 && u[0].L == p.L && u.Sum(x => x.S.Length + 1) + p.S.Length <= 11 && p.B - u[0].A < 1.7) u.Add(p); else r.Add(new() { p }); } return r; }
    void Caras(Tramo s)
    {
        var plano = Vivo(cV); var tinta = mono ? T(cV, 0.27f, 0.14f) : T(cO, 0.33f, 0.24f); var paso = T(cQ, 0.62f, 0.20f); Color4(12, Me(T(cQ, 0.90f, 0.035f), new(0.9f, 0.88f, 0.86f, 0), 0.4f)); Color4(16, T(cO, 0.86f, 0.10f)); Color4(20, plano); Color4(24, default); M = Mv = Matrix4x4.Identity; var ca = Cartas(s); int k = Math.Max(0, ca.FindLastIndex(x => x[0].A - 0.12 <= t));
        (float A, float C) Pose(int i) { float inc = (Az(i, s.Sem) - 0.5f) * 0.22f; return (MathF.PI / 2 + MathF.PI * i + inc, i % 2 == 0 ? -150 + 90 * (Az(i, s.Sem + 1) - 0.5f) : 1180); } var a = Pose(Math.Max(0, k - 4)); for (int i = Math.Max(1, k - 3); i <= k; i++) { var b = Pose(i); float u = Sua(U(t, ca[i][0].A - 0.12, 0.50)); a = (a.A + (b.A - a.A) * u, a.C + (b.C - a.C) * u); } pl = new(MathF.Cos(a.A), MathF.Sin(a.A), a.C, 1);
        for (int i = Math.Max(0, k - 1); i <= k; i++)
        {
            var w = ca[i]; double sig = i + 1 < ca.Count ? ca[i + 1][0].A - 0.12 : s.B; float lado = i % 2 == 0 ? 1 : -1; string tx = string.Join(" ", w.Select(p => p.S)); var me = tipos.Medir(Serif, tx); float ta = Math.Min(330, 1380 / me.Ancho); float en = Sua(U(t, w[0].A - 0.12, 0.55)), an = (1 - en) * (i % 2 == 0 ? 0.42f : -0.5f) + (Az(i, s.Sem + 7) - 0.5f) * 0.11f; var ce = new Vector2(0, i % 2 == 0 ? 175 : 20); var ux = new Vector2(MathF.Cos(an), MathF.Sin(an)); var uy = new Vector2(-ux.Y, ux.X); double hecho = w[^1].B + 0.10; bool desarma = (i == ca.Count - 1 || ca[i + 1][0].L != w[0].L) && sig - hecho > 0.85 && tx.Count(char.IsLetter) is > 3 and < 13; float q = desarma ? Sua(U(t, hecho + 0.15, 0.62)) : 0; var pts = new List<Vector2>(); int nl = tx.Count(x => x != ' '), v = 0, pi0 = 0;
            for (int j = 0; j < tx.Length; j++)
            {
                if (tx[j] == ' ') { pi0++; continue; } var p = w[Math.Min(pi0, w.Count - 1)]; int enP = j - tx.LastIndexOf(' ', j) - 1; double at = p.A + (p.B - p.A) * 0.75 * enP / Math.Max(1, p.S.Length); float u = U(t, at, 0.24), e = Sal(u); var g = tipos.Dame(Serif, tx[j]); float anL = g.Listo && !g.Vacio ? (g.X0 + g.X1) / 2 : 0.3f; var po = ce + ux * ((me.X[j] + anL - me.Ancho / 2) * ta) + uy * (ta * 0.24f); float f0 = nl > 1 ? v / (nl - 1f) : 0.5f; var de = new Vector2(-690 + 1380 * f0 + 40 * (Az(j, 3) - 0.5f), i % 2 == 0 ? (v % 2 == 0 ? 95 : 400) + 50 * (Az(j, s.Sem) - 0.5f) : (v % 2 == 0 ? -170 : 235) + 90 * (Az(j, s.Sem) - 0.5f)); var pf0 = Vector2.Lerp(po, de, q); float gi = an + (1 - e) * -0.7f + q * (Az(j, 5) - 0.5f) * 0.6f, tl = ta * (1 + (Math.Min(1.15f, 260 / ta) - 1) * q); var lx = new Vector3(MathF.Cos(gi), MathF.Sin(gi), 0); var ly = new Vector3(-lx.Y, lx.X, 0); pts.Add(pf0 - new Vector2(0, tl * 0.25f)); v++; if (u <= 0) continue; var co = Me(paso, tinta, e * e); Letra_(Serif, tx[j], new Vector3(pf0, 0) - lx * (anL * tl), tl, lx, ly, co, co, Math.Min(1, u * 1.8f), (1 - e) * 0.22f, 0, 0, 0, lado, 0.17f);
            }
            if (q > 0.3f) { float h = Sal((q - 0.3f) / 0.7f); var fi = T(cV, 0.32f, 0.06f); for (int j = 0; j + 1 < pts.Count; j++) for (int z = 0; z < 2; z++) { Vector2 A = pts[j], B = pts[j + 1], me2 = (A + B) / 2 + new Vector2((z * 2 - 1) * 34, 0); Vector2 Cu(float x) => (1 - x) * (1 - x) * A + 2 * x * (1 - x) * me2 + x * x * B; for (int y = 1; y < 15 * h - 1; y++) if (z == 0 || y % 2 == 0) Raya(Cu(y / 15f), Cu((y + (z == 0 ? 1 : 0.6f)) / 15f), 1.6f, fi, 0.55f, lado); } for (int j = 0; j < pts.Count; j++) { string nu = $"x {Az(j, 1):0.00}  y {1 + Az(j, 2):0.00}"; var mn = tipos.Medir(Gruesa, nu); for (int y = 0; y < nu.Length; y++) Letra_(Gruesa, nu[y], new Vector3(pts[j].X - mn.Ancho * 7 + mn.X[y] * 14, pts[j].Y - ta * 0.52f, 0), 14, Vector3.UnitX, Vector3.UnitY, fi, fi, 0.6f * h, 0, 0, 0, 0, lado); } }
        }
    }
    Vector4 pl;

    /// Todo se mide en puntos de una pantalla de 1080 de alto; si es mas cuadrada que 16:9, encoge para que quepa a lo ancho.
    void Medidas(int W, int H) { encoge = Math.Clamp(W / (float)H / (16 / 9f), 0.3f, 1); alto540 = 540 / encoge; asp960 = alto540 * W / H; }
    public Dueto Duo; bool aDos; float niv; static readonly Dueto deMuestra = Ejemplo(); static Dueto Ejemplo() { var d = new Dueto("", new[] { new Cantante { Nombre = "Ana" }, new Cantante { Nombre = "Leo" } }, Letra.Leer("[00:00.35]Baila conmigo\n[00:01.75]bajo la luna\n[00:03.30]toda la noche")); d.Fijo[0] = d.Fijo[2] = 0; d.Fijo[1] = 1; d.Decidir(-9); return d; }
    readonly Tramo[] muestras = new Tramo[Escenas.Length]; public const double MuestraDura = 5.4;
    /// Una escena sola con una frase de ejemplo, para verla en chiquito.
    public void Muestra(ID3D11RenderTargetView destino, int W, int H, int esc, double seg, Vector3[] pal, Oido o, Cancion k)
    {
        var du = Duo; Duo = deMuestra; niv = Math.Clamp(MathF.Pow(Math.Max(0, o.Nivel), 0.55f) * 1.25f, 0, 1); can = k; Medidas(W, H); t = seg; bom = o.Bombo; tipos.Subir(30); PintarDibujos(); Tonos(pal); if (k?.Portada != null) Portada(k); if (foto == null) { using var b = new Bitmap(64, 64); using (var g = Graphics.FromImage(b)) using (var l = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 64, 64), Paleta.Rgb(pal[0]), Paleta.Rgb(pal[^1]), 50f)) g.FillRectangle(l, 0, 0, 64, 64); foto = Subir(b); }
        var s = muestras[esc]; if (s == null) { s = muestras[esc] = new Tramo { Esc = esc, Sem = 7 + esc * 131, A = 0, B = MuestraDura }; s.P.AddRange(Palabras(Di("Baila conmigo"), 0.35, 1.2, 0)); s.P.AddRange(Palabras(Di("bajo la luna"), 1.75, 1.3, 1)); s.P.AddRange(Palabras(Di("toda la noche"), 3.3, 1.3, 2)); foreach (var p in s.P) p.Li = p.L; Pide(s); } Escena(destino, W, H, s, 1, 1, true); Duo = du;
    }

    /// Falta por llegar algo que cambiaria la imagen aunque la cancion este en pausa: la portada grande, una letra o un dibujo.
    public bool Pendiente => llega != null || porPintar.Count > 0 || tipos.Faltan;

    // ---- pintar ----
    public unsafe bool Pintar(ID3D11RenderTargetView destino, int W, int H, Cancion k, Letra l, double seg, Vector3[] pal, Oido o, List<int> fuera)
    {
        if (k == null) return false; can = k; Medidas(W, H); t = seg; bom = o.Bombo; niv = Math.Clamp(MathF.Pow(Math.Max(0, o.Nivel), 0.55f) * 1.25f, 0, 1); aDos = Duo != null && Duo.Clave == k.Clave && Duo.Quien.Length > 1 && l != null; tipos.Subir(); PintarDibujos(); Tonos(pal); Portada(k);
        string fu = string.Join(",", fuera) + aDos; if (!ReferenceEquals(deQue, l) || deClave != k.Clave || deFuera != fu) { deQue = l; deClave = k.Clave; deFuera = fu; var van = Enumerable.Range(0, Escenas.Length).Where(x => !fuera.Contains(x)).ToList(); bool conD = aDos && van.Contains(Dueto_); if (conD) van.Remove(15); /* «Mensajes» alterna los lados sin saber quien canta: en un dueto estorba */ else { van.Remove(Dueto_); if (van.Count == 0 && !fuera.Contains(Dueto_)) van.Add(15); /* una sola voz: el chat de siempre */ } if (van.Count == 0) van.Add(0); guion = Hacer(l, k, van, conD && van.Count > 1); foreach (var g in guion.OrderBy(g => g.B < t)) Pide(g); /* primero las que aun van a salir */ }
        if (guion.Count == 0) return false; int i = Math.Max(0, guion.FindLastIndex(x => x.A <= t)); var s = guion[i]; float m = i == 0 ? 1 : U(t, s.A, 0.36); Que = Escenas[s.Esc]; Piezas = 0; if (m < 1) { Escena(destino, W, H, guion[i - 1], 1, 1 - Sua(m * 1.7f), true); Escena(destino, W, H, s, Sua(m), Sua(m * 1.3f), false); } else Escena(destino, W, H, s, 1, 1, true); return true;
    }
    unsafe void Escena(ID3D11RenderTargetView destino, int W, int H, Tramo s, float fondo, float letras, bool primera)
    {
        n = 0; Array.Clear(c); pl = default; Coreografia(s); Vector4 mas = new(c[28], c[29], c[30], c[31]);
        var x = luz.Ctx; void Datos(float al) { var q = stackalloc float[36]; q[0] = W; q[1] = H; q[2] = (float)(t % 3600); q[3] = al; q[4] = s.Esc; q[5] = bom; q[6] = 0; q[7] = encoge; for (int j = 0; j < 16; j++) q[8 + j] = c[12 + j]; q[24] = pl.X; q[25] = pl.Y; q[26] = pl.Z; q[27] = pl.W; q[28] = mas.X; q[29] = mas.Y; q[30] = mas.Z; q[31] = mas.W; x.UpdateSubresource(cb, 0, null, (nint)q, 0, 0); }
        x.OMSetRenderTargets(destino); x.OMSetBlendState(primera && fondo >= 1 ? null : mezcla); x.RSSetViewport(0, 0, W, H); x.IASetInputLayout(null); x.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); x.PSSetConstantBuffer(0, cb); x.VSSetConstantBuffer(0, cb); x.PSSetSampler(0, smp); x.PSSetShaderResource(0, foto); x.PSSetShaderResource(1, tipos.Vista); x.PSSetShaderResource(2, dibV); x.VSSetShaderResource(3, loteV); x.PSSetShaderResource(3, loteV);
        Datos(fondo); x.VSSetShader(vs); x.PSSetShader(Fondo_(s.Esc)); x.Draw(3, 0); if (n > 0 && letras > 0.004f) { var mp = x.Map(lote, 0, MapMode.WriteDiscard); fixed (Pieza* p = pz) Buffer.MemoryCopy(p, (void*)mp.DataPointer, Marshal.SizeOf<Pieza>() * (long)Tope, Marshal.SizeOf<Pieza>() * (long)n); x.Unmap(lote, 0); Datos(letras); x.OMSetBlendState(mezcla); x.VSSetShader(vi); x.PSSetShader(pi); x.RSSetState(sinCaras ??= luz.Dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, Vortice.Direct3D11.FillMode.Solid))); x.DrawInstanced(6, (uint)n, 0, 0); x.RSSetState(null); Piezas += n; }
        for (uint j = 0; j < 4; j++) x.PSSetShaderResource(j, null); x.VSSetShaderResource(3, null);
    }
    ID3D11RasterizerState sinCaras;
    public void Dispose() { foto?.Dispose(); tipos.Dispose(); dibD.Dispose(); dibV.Dispose(); dibT.Dispose(); sinCaras?.Dispose(); vs.Dispose(); vi.Dispose(); foreach (var q in pf) q?.Dispose(); pi.Dispose(); cb.Dispose(); loteV.Dispose(); lote.Dispose(); smp.Dispose(); mezcla.Dispose(); }
}

/// Que dibujo sale con cada palabra, en espanol y en ingles.
static class Dibujos
{
    const string Lista = "❤️ corazon corazones heart hearts|💘 amor amores love|🌙 luna moon|☀️ sol sun|⭐ estrella estrellas star stars|🔥 fuego fire lumbre|💧 agua water|🌧️ lluvia rain llover llueve|🌊 mar mares sea ocean playa beach olas|🌃 noche noches night nights|☁️ cielo cielos sky heaven nube nubes|🌹 flor flores flower flowers rosa rosas rose roses|🚗 carro carros car cars coche coches auto|🛻 troca trocas camioneta truck|🏍️ moto motos|✈️ avion jet plane vuelo volar fly|🛥️ barco yate boat|💵 dinero money cash billete billetes feria lana|🪙 oro gold|💎 diamante diamantes diamond diamonds|💍 anillo anillos ring|👑 corona crown rey king reina queen|👟 tenis shoes zapatos zapatillas shoe|👠 tacones heels|🤠 vaquero sombrero cowboy|⌚ reloj watch rolex|📱 telefono phone celular llamada llamadas call|📸 foto fotos photo picture camara|👀 ojos eyes mirada mirar|💋 beso besos kiss boca labios lips|👋 adios bye goodbye|😢 lagrima lagrimas llorar llora lloro cry tears llanto|😄 risa sonrisa smile|😇 angel angeles angels|😈 diablo devil infierno hell demonio|💀 muerte calavera skull muerto|👻 fantasma ghost|🐶 perro perros dog|🐱 gato cat|🐎 caballo caballos horse|🦁 leon lion|🐯 tigre tiger|🐺 lobo wolf|🐂 toro|🐓 gallo gallos|🦅 aguila eagle|🐍 serpiente snake|🦋 mariposa mariposas butterfly|🏠 casa home house hogar|🚪 puerta door|🛏️ cama bed|🛣️ calle calles road camino street|🌆 ciudad city|🏢 apartamento departamento apartment|🌎 mundo world tierra|🎉 fiesta party|💃 baile bailar dance baila bailando|🎵 musica music cancion canciones song canto|🎸 guitarra guitar|🎺 trompeta|🍷 vino wine copa copas|🍺 cerveza beer|🥃 tequila trago tragos botella botellas bottle whisky|🍾 champagne|☕ cafe coffee|🎂 cumpleanos birthday|🎁 regalo regalos gift|💌 carta cartas letter|💤 sueno suenos dream dreams dormir sleep|⏳ tiempo time|🔑 llave key|⚽ gol|🚆 tren train|❄️ nieve snow frio cold|🌳 arbol tree|⛰️ montana sierra mountain|🏝️ isla island|🪶 pluma|🕶️ lentes glasses|🧊 hielo ice|⚡ rayo luz luces light lights|🍀 suerte luck|🎯 disparo|🧨 polvora|🪞 espejo mirror|🚀 cohete rocket|🌵 desierto desert|🍒 cereza cherry|🍯 miel honey";
    static readonly Dictionary<string, string> todos = Lista.Split('|').SelectMany(x => { var p = x.Split(' '); return p.Skip(1).Select(w => (w, p[0])); }).GroupBy(x => x.w).ToDictionary(g => g.Key, g => g.First().Item2); public static string Dame(string p) => todos.TryGetValue(p, out var e) ? e : null;
}
