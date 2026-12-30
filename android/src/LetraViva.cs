using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Android.Graphics;
using Matrix4x4 = System.Numerics.Matrix4x4;

namespace Aureola;

/// Lo que llena la pantalla: las escenas de letra (Guion.cs y Escenas.cs, de la version de Windows) y, con las mismas piezas, el karaoke, los reproductores y los relojes.
/// Todo se calcula a partir del segundo de la cancion: se puede saltar, pausar o volver atras y siempre sale lo mismo.
public sealed partial class LetraViva : IDisposable
{
    public static readonly string[] Escenas = { "Cartel", "Papel", "Torre", "Una a una", "Dos caras", "Muro", "Cintas", "Disco", "Neón", "Caída", "Horizonte", "Recortes", "Cuarto", "Zoom", "Cortes", "Mensajes", "Cómic", "Polvo", "Túnel", "Olas" }; public const int Dueto_ = 20;
    const string Gruesa = "Archivo Black", Serif = "Abril Fatface", Cursiva = "Great Vibes"; const int Tope = 9000;
    [StructLayout(LayoutKind.Sequential)] struct Pieza { public Vector4 O, Ex, Ey, Uv, A, B, M; }
    sealed class Pal { public string S = "", Cruda = ""; public string? Dib; public double A, B; public int N, L, Li = -1; /* linea de la letra; -1, si es el titulo */ public bool Fuerte; }
    sealed class Tramo { public int Esc, Sem; public double A, B; public List<Pal> P = new(), Antes = new(); public bool Rotulo; }

    readonly Taller ta_; readonly Tipos tipos; readonly uint vaoF, vaoP, lote; readonly float[] c = new float[32]; readonly Pieza[] pz = new Pieza[Tope]; int n; List<Tramo> guion = new(); object? deQue; string deClave = "", deFuera = "?"; Cancion? can;
    float asp960 = 960, alto540 = 540, encoge = 1; float La => asp960 + 290; Matrix4x4 M = Matrix4x4.Identity, Mv = Matrix4x4.Identity; double t; float bom, niv; public string Que = ""; public int Piezas;
    /// En vertical el lienzo mide ~1200 x 2600 puntos en vez de 1920 x 1080. Kw y Kh dicen cuanto cambia el ancho y el alto disponibles; tumbado valen 1.
    float Kw = 1, Kh = 1; bool vert; int Fi(int f) => vert ? f + 2 : f;
    static string? comun;

    public LetraViva(Taller t, bool chica = false)
    {
        ta_ = t; tipos = new Tipos(chica); vaoF = G.Vao(); vaoP = G.Vao(); lote = G.Bufer(); G.glBindVertexArray(vaoP); G.glBindBuffer(G.ARRAY_BUFFER, lote); int z = Marshal.SizeOf<Pieza>(); for (uint i = 0; i < 7; i++) { G.glEnableVertexAttribArray(i); G.glVertexAttribPointer(i, 4, G.FLOAT, 0, z, (nint)(i * 16)); G.glVertexAttribDivisor(i, 1); } G.glBindVertexArray(0);
        dibT = G.Textura(); G.glBindTexture(G.TEXTURE_2D, dibT); G.glTexStorage2D(G.TEXTURE_2D, 1, G.RGBA8, 2048, 1024); Filtra(G.LINEAR, G.CLAMP); comun ??= G.Cabeza + G.Lee("viva.glsl"); Fondo(0); Fondo(21); Fondo(22); PiezaP();
    }
    static void Filtra(uint min, uint wrap) { G.glTexParameteri(G.TEXTURE_2D, G.MIN_FILTER, (int)min); G.glTexParameteri(G.TEXTURE_2D, G.MAG_FILTER, (int)G.LINEAR); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_S, (int)wrap); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_T, (int)wrap); }
    uint Fondo(int m) => ta_.Dame("viva" + m, () => G.Cabeza + $"#define MODO {m}\n" + G.Lee("viva.glsl") + G.Lee("fondos.glsl") + G.Lee("fondo_main.glsl"));
    uint pieza; uint PiezaP() { if (pieza != 0) return pieza; return pieza = ta_.Dame("pieza", () => "@" + G.Cabeza + G.Lee("pieza_vs.glsl") + "@" + G.Cabeza + $"#define BORDE2 {2 * Tipos.Borde:0.0}\n".Replace(',', '.') + G.Lee("viva.glsl") + G.Lee("pieza_fs.glsl")); }
    /// Si ya se puede pintar sin huecos: sombreadores hechos y letras puestas.
    public bool Lista => PiezaP() != 0 && ta_.Listo("viva0") && tipos.Faltan == 0; public int Glifos => tipos.Van; public int EnCamino => tipos.Faltan;

    // ---- dibujos (emojis) ----
    readonly uint dibT; readonly Dictionary<string, int> huecos = new(); readonly List<string> porPintar = new();
    int Hueco(string e) { if (huecos.TryGetValue(e, out int i)) return i; if (huecos.Count >= 32) { huecos.Clear(); porPintar.Clear(); } huecos[e] = huecos.Count; porPintar.Add(e); return -1; }
    void PintarDibujos()
    {
        if (porPintar.Count == 0) return; foreach (var e in porPintar.ToArray()) { if (!huecos.TryGetValue(e, out int i)) continue; using var b = Bitmap.CreateBitmap(256, 256, Bitmap.Config.Argb8888!)!; using (var cv = new Canvas(b)) using (var p = new Paint(PaintFlags.AntiAlias | PaintFlags.SubpixelText) { TextSize = 196, TextAlign = Paint.Align.Center }) { var m = p.GetFontMetrics()!; cv.DrawText(e, 128, 128 - (m.Ascent + m.Descent) / 2, p); } G.glBindTexture(G.TEXTURE_2D, dibT); Pixeles(b, q => G.glTexSubImage2D(G.TEXTURE_2D, 0, i % 8 * 256, i / 8 * 256, 256, 256, G.RGBA, G.UNSIGNED_BYTE, q)); } porPintar.Clear();
    }
    static void Pixeles(Bitmap b, Action<nint> f) { nint env = Android.Runtime.JNIEnv.Handle; if (Tipos.AndroidBitmap_lockPixels(env, b.Handle, out nint p) != 0) return; try { f(p); } finally { Tipos.AndroidBitmap_unlockPixels(env, b.Handle); } }

    // ---- la portada: la de ahora y la de antes, que se funden al cambiar de cancion ----
    uint foto, fotoAntes; int serie = int.MinValue; float cambia = 1; bool hayFoto; double relojFoto, esperaDesde; string esperaDe = "";
    void Portada(Cancion? k, Vector3[] pal, double reloj)
    {
        int s = k?.Serie ?? -1; if (s != serie && k != null && k.Portada == null && foto != 0) { if (esperaDe != k.Clave) { esperaDe = k.Clave; esperaDesde = reloj; } if (reloj - esperaDesde < 1.6) s = serie; } if (s != serie) { serie = s; G.Quita(ref fotoAntes); fotoAntes = foto; foto = 0; var m = k?.Portada; hayFoto = m != null; foto = m != null ? Subir(m) : Falsa(pal); cambia = fotoAntes == 0 ? 1 : 0; relojFoto = reloj; }
        if (cambia < 1) { cambia = Sua((float)((reloj - relojFoto) / 0.9)); if (cambia >= 0.999f) { cambia = 1; G.Quita(ref fotoAntes); } }
    }
    static uint Subir(Bitmap m) { lock (m) { uint x = G.Textura(); G.glBindTexture(G.TEXTURE_2D, x); int ni = 1 + (int)Math.Log2(Math.Max(m.Width, m.Height)); G.glTexStorage2D(G.TEXTURE_2D, ni, G.RGBA8, m.Width, m.Height); Pixeles(m, p => G.glTexSubImage2D(G.TEXTURE_2D, 0, 0, 0, m.Width, m.Height, G.RGBA, G.UNSIGNED_BYTE, p)); G.glGenerateMipmap(G.TEXTURE_2D); Filtra(G.LINEAR_MIPMAP_LINEAR, G.MIRROR); return x; } }
    /// Sin portada: un degradado con los colores que haya y una onda, para que nunca quede un cuadro vacio.
    static uint Falsa(Vector3[] pal) { using var b = Bitmap.CreateBitmap(512, 512, Bitmap.Config.Argb8888!)!; using (var cv = new Canvas(b)) using (var p = new Paint(PaintFlags.AntiAlias)) { int Co(int i, float l) { var v = pal[i]; var q = Paleta.Rgb(new(l, v.Y, v.Z)); return q.ToArgb(); } using var g = new LinearGradient(0, 0, 512, 512, new[] { Co(4, 0.42f), Co(0, 0.62f), Co(2, 0.74f) }, null, Shader.TileMode.Clamp!); p.SetShader(g); cv.DrawRect(0, 0, 512, 512, p); p.SetShader(null); p.StrokeWidth = 14; p.StrokeCap = Paint.Cap.Round; for (int i = 0; i < 11; i++) { float h = 40 + 150 * MathF.Abs(MathF.Sin(i * 1.27f + 0.5f)); p.Color = new Color(255, 255, 255, 225); cv.DrawLine(256 + (i - 5) * 30, 256 - h / 2, 256 + (i - 5) * 30, 256 + h / 2, p); } } return Subir(b); }

    // ---- medidas ----
    void Medidas(int W, int H) { float a = W / (float)H, r = a / (16 / 9f); vert = a < 1.15f; encoge = r >= 1 ? 1 : MathF.Max(MathF.Pow(r, 0.658f), 0.3f); alto540 = 540 / encoge; asp960 = alto540 * a; Kw = MathF.Min(1, asp960 / 960); Kh = Math.Clamp(alto540 / 540, 1, 2.6f); }
    public void Muestra(int W, int H, int ox, int oy, int esc, double seg, Vector3[] pal, Oido o, Cancion? k, double reloj, float alfa = 1)
    {
        niv = Nivelado(o); can = k; Medidas(W, H); t = seg; bom = o.Bombo; Tonos(pal); Portada(k, pal, reloj); var s = muestras[esc]; if (s == null) { s = muestras[esc] = new Tramo { Esc = esc, Sem = 7 + esc * 131, A = 0, B = MuestraDura }; s.P.AddRange(Palabras(Di("Baila conmigo"), 0.35, 1.2, 0)); s.P.AddRange(Palabras(Di("bajo la luna"), 1.75, 1.3, 1)); s.P.AddRange(Palabras(Di("toda la noche"), 3.3, 1.3, 2)); foreach (var p in s.P) p.Li = p.L; Pide(s); } Escena(W, H, ox, oy, s, alfa, alfa);
    }
    readonly Tramo?[] muestras = new Tramo?[Escenas.Length]; public const double MuestraDura = 5.4; static float Nivelado(Oido o) => Math.Clamp(MathF.Pow(Math.Max(0, o.Nivel), 0.55f) * 1.25f, 0, 1);
    /// Una vez por cuadro, antes de pintar nada.
    public void Prepara(int letras = 14) { tipos.Subir(letras); PintarDibujos(); }

    // ---- pintar las escenas de letra ----
    public bool Letra(int W, int H, int ox, int oy, Cancion? k, Letra? l, double seg, Vector3[] pal, Oido o, List<int> van, float alfa, double reloj)
    {
        if (k == null) return false; can = k; Medidas(W, H); t = seg; bom = o.Bombo; niv = Nivelado(o); Tonos(pal); Portada(k, pal, reloj);
        string fu = string.Join(",", van) + vert; if (!ReferenceEquals(deQue, l) || deClave != k.Clave || deFuera != fu) { deQue = l; deClave = k.Clave; deFuera = fu; var q = van.Where(x => x >= 0 && x < Escenas.Length).ToList(); if (l != null && l.Lineas.Any(z => Tipos.AlReves(z.S))) { var r = q.Intersect(new[] { 2, 3, 8, 9, 12, 13, 17, 18 }).ToList(); q = r.Count > 0 ? r : new() { 8, 3, 13 }; } /* arabe y hebreo: solo escenas que ponen bien el orden de las palabras */ if (q.Count == 0) q.Add(0); guion = Hacer(l, k, q, false); foreach (var g in guion.OrderBy(g => g.B < t)) Pide(g); /* primero las que aun van a salir */ }
        if (guion.Count == 0) return false; int i = Math.Max(0, guion.FindLastIndex(x => x.A <= t)); var s = guion[i]; float m = i == 0 ? 1 : U(t, s.A, 0.36); Que = Escenas[s.Esc]; Piezas = 0; Fondo(s.Esc); if (i + 1 < guion.Count) Fondo(guion[i + 1].Esc); if (i + 2 < guion.Count) Fondo(guion[i + 2].Esc);
        if (m < 1 && alfa >= 1) { Escena(W, H, ox, oy, guion[i - 1], 1, 1 - Sua(m * 1.7f)); Escena(W, H, ox, oy, s, Sua(m), Sua(m * 1.3f)); } else Escena(W, H, ox, oy, s, alfa, alfa); return true;
    }
    /// Cuanta luz hay arriba, donde va la hora: 0 oscuro, 1 claro.
    float claro; void Escena(int W, int H, int ox, int oy, Tramo s, float fondo, float letras) { Empieza(); Coreografia(s); if (letras >= 0.5f) claro += ((s.Esc != 0 && c[12] * 0.3f + c[13] * 0.59f + c[14] * 0.11f > 0.62f && !(s.Esc == 1 && c[31] > 0.5f) ? 1 : 0) - claro) * 0.12f; Pinta(W, H, ox, oy, s.Esc, fondo, letras); }
    void Empieza() { n = 0; Que = ""; Array.Clear(c); pl = default; M = Mv = Matrix4x4.Identity; }
    /// modo: el fondo (numero de escena, 21 = portada fluida, 23 = casi negro, 22 = negro, -1 = sin fondo). Encima van las piezas que haya.
    unsafe void Pinta(int W, int H, int ox, int oy, int modo, float fondo, float letras)
    {
        var q = stackalloc float[40]; void Datos(float al) { q[0] = W; q[1] = H; q[2] = (float)((tf >= 0 ? tf : t) % 3600); q[3] = al; q[4] = modo; q[5] = bom; q[6] = niv; q[7] = encoge; for (int j = 0; j < 16; j++) q[8 + j] = c[12 + j]; q[24] = pl.X; q[25] = pl.Y; q[26] = pl.Z; q[27] = pl.W; q[28] = c[28]; q[29] = c[29]; q[30] = c[30]; q[31] = c[31]; q[32] = fotoAntes == 0 ? 1 : cambia; }
        void Pon(uint p, float al) { G.glUseProgram(p); Datos(al); G.glUniform4fv(Un(p, "C"), 10, q); G.glUniform2f(Un(p, "ori"), ox, oy); G.glUniform1i(Un(p, "P"), 0); G.glUniform1i(Un(p, "Q"), 1); G.glUniform1i(Un(p, "T"), 2); G.glUniform1i(Un(p, "E"), 3); int lm = Un(p, "lamina"); if (lm >= 0) G.glUniform2f(lm, Tipos.AW, tipos.AH); }
        G.glViewport(ox, oy, W, H); Ata(0, foto); Ata(1, fotoAntes == 0 ? foto : fotoAntes); Ata(2, tipos.Vista); Ata(3, dibT); G.glEnable(G.BLEND); G.glBlendFunc(G.ONE, G.ONE_MINUS_SRC_ALPHA);
        if (modo >= 0 && fondo > 0.002f) { uint p = Fondo(modo); if (p == 0) p = Fondo(22); if (p != 0) { Pon(p, fondo); G.glBindVertexArray(vaoF); G.glDrawArrays(G.TRIANGLES, 0, 3); } }
        uint pp = PiezaP(); if (n > 0 && letras > 0.004f && pp != 0) { G.glBindBuffer(G.ARRAY_BUFFER, lote); int z = Marshal.SizeOf<Pieza>(); fixed (Pieza* d = pz) G.glBufferData(G.ARRAY_BUFFER, z * n, (nint)d, G.STREAM_DRAW); Pon(pp, letras); G.glBindVertexArray(vaoP); G.glDrawArraysInstanced(G.TRIANGLES, 0, 6, n); Piezas += n; } G.glBindVertexArray(0);
    }
    static void Ata(uint i, uint x) { G.glActiveTexture(G.TEXTURE0 + i); G.glBindTexture(G.TEXTURE_2D, x); if (i != 0) G.glActiveTexture(G.TEXTURE0); } readonly Dictionary<(uint, string), int> unis = new(); int Un(uint p, string s) => unis.TryGetValue((p, s), out int l) ? l : unis[(p, s)] = G.glGetUniformLocation(p, s);
    public void Dispose() { G.Quita(ref foto); G.Quita(ref fotoAntes); uint d = dibT; G.Quita(ref d); tipos.Dispose(); G.QuitaVao(vaoF); G.QuitaVao(vaoP); G.QuitaBufer(lote); }
}
