using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Android.Graphics;

namespace Aureola;

/// Letras como mapas de distancia: cada una se calcula una vez, aparte, y queda nitida a cualquier tamano, girada, en perspectiva o borrosa a proposito.
public sealed class Tipos : IDisposable
{
    public const float Em = 144, Borde = 16; public const int AW = 4096; public readonly int AH;
    /// Caja en unidades de letra (1 = tamano de la fuente) desde el origen en la linea base, y su sitio en la lamina.
    public sealed class Glifo { public float X0, Y0, X1, Y1, U0, V0, U1, V1; public bool Listo, Vacio; public int W, H; internal ushort[]? D; public Vector2[]? Pts; /* puntos de dentro de la letra, para hacerla de polvo */ public Vector2 Centro; public float Hondo; /* donde cabe el circulo mas grande, y su radio */ }
    public sealed class Medida { public float[] X = Array.Empty<float>(); public float Ancho; public string S = ""; }

    static readonly Dictionary<string, string> Archivos = new() { ["Archivo Black"] = "ArchivoBlack-Regular", ["Abril Fatface"] = "AbrilFatface-Regular", ["Great Vibes"] = "GreatVibes-Regular", ["Anton"] = "Anton-Regular", ["Righteous"] = "Righteous-Regular", ["Pacifico"] = "Pacifico-Regular", ["Bungee"] = "Bungee-Regular", ["Caveat Brush"] = "CaveatBrush-Regular", ["Shrikhand"] = "Shrikhand-Regular", ["Alfa Slab One"] = "AlfaSlabOne-Regular", ["Special Elite"] = "SpecialElite-Regular", ["Bebas Neue"] = "BebasNeue-Regular", ["Poiret One"] = "PoiretOne-Regular", ["Gloock"] = "Gloock-Regular" };
    static readonly ConcurrentDictionary<string, Typeface> caras = new();
    /// Las del telefono se piden por su peso: «Segoe UI Semibold» es, aqui, la seminegra del sistema.
    static Typeface Cara(string f, char c) => f[^1] == '@' ? Cara(f[..^1], c) : c > 0x24F && Archivos.ContainsKey(f) ? caras.GetOrAdd("otra", _ => Typeface.Create("sans-serif-black", TypefaceStyle.Normal) ?? Typeface.DefaultBold!) : caras.GetOrAdd(f, n => { if (Archivos.TryGetValue(n, out var a)) try { return Typeface.CreateFromAsset(global::Android.App.Application.Context.Assets, "fuentes/" + a + ".ttf")!; } catch (Exception e) { Diario.Apuntar("fuente " + n, e); } if (n == "Firme" && global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.P) return Typeface.Create(Typeface.Create("sans-serif", TypefaceStyle.Normal), 750, false)!; return Typeface.Create(n switch { "Fina" => "sans-serif-thin", "Ligera" => "sans-serif-light", "Normal" => "sans-serif", "Negra" => "sans-serif-black", _ => "sans-serif-medium" }, n is "Firme" ? TypefaceStyle.Bold : TypefaceStyle.Normal) ?? Typeface.Default!; });
    /// Con @ al final, el doble y pico de grande: para la hora a toda pantalla.
    static float EmDe(string f) => f[^1] == '@' ? Em * 2.4f : Em; static Paint Pluma(string f, char c) { var p = new Paint(PaintFlags.AntiAlias | PaintFlags.SubpixelText | PaintFlags.LinearText) { TextSize = EmDe(f), Color = Color.White }; p.SetTypeface(Cara(f, c)); return p; }

    // ---- grupos: lo que no se puede partir letra a letra (arabe, hindi, tailandes...) va entero en una sola «letra» inventada ----
    static readonly ConcurrentDictionary<string, char> grupos = new(); static readonly ConcurrentDictionary<char, string> deGrupo = new(); static int nGrupo = 0xE000;
    static bool Junta(char c) => c is >= '\u0590' and <= '\u08FF' or >= '\u0900' and <= '\u109F' or >= '\u1780' and <= '\u17FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFE';
    public static bool AlReves(string s) => s.Any(c => c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' || deGrupo.TryGetValue(c, out var g) && g.Any(x => x is >= '\u0590' and <= '\u08FF'));
    /// Deja un texto listo para dibujarlo letra a letra: junta acentos, quita lo que no es letra (dibujos) y agrupa las escrituras que enlazan.
    public static string Prepara(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return ""; s = s.Normalize(NormalizationForm.FormC); var r = new StringBuilder(); foreach (var ch in s) if (!char.IsSurrogate(ch) && !(ch is >= '\u200B' and <= '\u200F' or >= '\uFE00' and <= '\uFE0F' or >= '\u2600' and <= '\u27BF') && !char.IsControl(ch)) r.Append(ch); s = System.Text.RegularExpressions.Regex.Replace(r.ToString(), @"\s+", " ").Trim(); if (!s.Any(Junta)) return s;
        return string.Join(' ', s.Split(' ').Select(w => !w.Any(Junta) ? w : grupos.GetOrAdd(w, x => { char c = (char)Interlocked.Increment(ref nGrupo); if (c > 0xF8F0) { nGrupo = 0xE000; grupos.Clear(); } deGrupo[c] = x; return c; }).ToString()));
    }
    static string Texto(char c) => c >= 0xE000 && c <= 0xF8FF && deGrupo.TryGetValue(c, out var g) ? g : c.ToString(); public static int Largo(string s) => s.Sum(c => c >= 0xE000 && c <= 0xF8FF ? Texto(c).Length : 1);

    uint tex; public uint Vista => tex; readonly Dictionary<(string, char), Glifo> g = new(); readonly BlockingCollection<(string F, char C, Glifo G)> pide = new(new ConcurrentQueue<(string, char, Glifo)>()); readonly ConcurrentQueue<Glifo> hechos = new(); readonly Dictionary<(string, string), Medida> medidas = new(); int px = 2, py = 2, fila; public int Van, Faltan;
    public Tipos(bool chica = false)
    {
        AH = chica ? 2048 : 4096; tex = G.Textura(); G.glBindTexture(G.TEXTURE_2D, tex); G.glTexStorage2D(G.TEXTURE_2D, 1, G.R16F, AW, AH); G.glTexParameteri(G.TEXTURE_2D, G.MIN_FILTER, (int)G.LINEAR); G.glTexParameteri(G.TEXTURE_2D, G.MAG_FILTER, (int)G.LINEAR); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_S, (int)G.CLAMP); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_T, (int)G.CLAMP);
        for (int i = 0; i < 2; i++) new Thread(() => { foreach (var (f, c, q) in pide.GetConsumingEnumerable()) { try { Hacer(f, c, q); } catch (Exception e) { q.Vacio = true; Diario.Apuntar("letra " + (int)c, e); } hechos.Enqueue(q); } }) { IsBackground = true, Name = "letras", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
    }
    public Glifo Dame(string f, char c) { if (g.TryGetValue((f, c), out var q)) return q; q = new Glifo(); g[(f, c)] = q; if (char.IsWhiteSpace(c)) { q.Listo = q.Vacio = true; return q; } Faltan++; try { pide.Add((f, c, q)); } catch (InvalidOperationException) { } return q; }
    public void Pedir(string f, string s) { foreach (char c in s) Dame(f, c); }

    /// Pone en la lamina las que ya se calcularon. Unas pocas por cuadro, para no dar tirones.
    public unsafe void Subir(int max = 14)
    {
        if (hechos.IsEmpty) return; G.glBindTexture(G.TEXTURE_2D, tex); G.glPixelStorei(G.UNPACK_ALIGNMENT, 2);
        while (max-- > 0 && hechos.TryDequeue(out var q))
        {
            Faltan--; if (q.Vacio || q.D == null) { q.Vacio = q.Listo = true; continue; } if (px + q.W + 2 > AW) { px = 2; py += fila + 2; fila = 0; } if (py + q.H + 2 > AH) { px = py = 2; fila = 0; foreach (var x in g.Values) if (x.D == null) x.Listo = false; g.Clear(); medidas.Clear(); } // llena: se empieza otra vez
            var h = new Half[q.D.Length]; for (int i = 0; i < h.Length; i++) h[i] = (Half)(q.D[i] / 65535f); fixed (Half* p = h) G.glTexSubImage2D(G.TEXTURE_2D, 0, px, py, q.W, q.H, G.RED, G.HALF_FLOAT, (nint)p); q.U0 = px / (float)AW; q.V0 = py / (float)AH; q.U1 = (px + q.W) / (float)AW; q.V1 = (py + q.H) / (float)AH; px += q.W + 2; fila = Math.Max(fila, q.H); q.D = null; q.Listo = true; Van++;
        }
        G.glPixelStorei(G.UNPACK_ALIGNMENT, 4);
    }
    // Letra a letra y par a par: midiendo la palabra entera, las fuentes que enlazan letras las juntan en un solo dibujo y las posiciones no valen.
    static readonly ConcurrentDictionary<(string, char), float> pasos = new(); static readonly ConcurrentDictionary<(string, char, char), float> pares = new(); static float Mide(string f, string s, char c) { using var p = Pluma(f, c); return p.MeasureText(s) / EmDe(f); }
    static float Paso(string f, char c) => pasos.GetOrAdd((f, c), k => Mide(k.Item1, Texto(k.Item2), k.Item2)); static float Par(string f, char a, char b) => a > 0x24F || b > 0x24F ? 0 : pares.GetOrAdd((f, a, b), k => k.Item2 == 'f' && "fijlbhkt".Contains(k.Item3) ? 0.015f : Math.Clamp(Mide(k.Item1, k.Item2.ToString() + k.Item3, k.Item2) - Paso(k.Item1, k.Item2) - Paso(k.Item1, k.Item3), -0.14f, 0.04f));
    /// Donde empieza cada letra de una palabra, con el ajuste entre pares que trae la fuente.
    public Medida Medir(string f, string s)
    {
        if (medidas.TryGetValue((f, s), out var m)) return m; if (medidas.Count > 1500) medidas.Clear(); m = new Medida { S = s, X = new float[s.Length] }; float x = 0; for (int i = 0; i < s.Length; i++) { m.X[i] = x; x += Paso(f, s[i]); if (i + 1 < s.Length) x += Par(f, s[i], s[i + 1]); } m.Ancho = x; return medidas[(f, s)] = m;
    }

    [DllImport("libjnigraphics.so")] internal static extern int AndroidBitmap_lockPixels(nint env, nint b, out nint p); [DllImport("libjnigraphics.so")] internal static extern int AndroidBitmap_unlockPixels(nint env, nint b);
    static unsafe void Hacer(string f, char c, Glifo q)
    {
        float Em = EmDe(f); using var pl = Pluma(f, c); using var p = new Path(); string s = Texto(c); if (f == "Iconos") Iconos.Traza(c, p, Em); else pl.GetTextPath(s, 0, s.Length, 0, 0, p); using var r = new RectF(); p.ComputeBounds(r, true); if (r.Width() < 0.5f || r.Height() < 0.5f) { q.Vacio = true; return; }
        float an = r.Width(), al = r.Height(), esc = 1; if (an > 1300 || al > 700) { q.Vacio = true; return; } int x0 = (int)MathF.Floor(r.Left - Borde - 1), y0 = (int)MathF.Floor(r.Top - Borde - 1), W = (int)MathF.Ceiling(r.Right + Borde + 1) - x0, H = (int)MathF.Ceiling(r.Bottom + Borde + 1) - y0; _ = esc;
        using var b = Bitmap.CreateBitmap(W, H, Bitmap.Config.Argb8888!)!; using (var cv = new Canvas(b)) { cv.Translate(-x0, -y0); cv.DrawPath(p, pl); }
        var fu = new float[W * H]; var de = new float[W * H]; nint env = Android.Runtime.JNIEnv.Handle; if (AndroidBitmap_lockPixels(env, b.Handle, out nint px) != 0) { q.Vacio = true; return; } int paso = b.RowBytes; for (int y = 0; y < H; y++) { byte* z = (byte*)px + y * paso; for (int x = 0; x < W; x++) { float a = z[x * 4 + 3] / 255f; int i = y * W + x; float e1 = 0.5f - a, e2 = a - 0.5f; fu[i] = a >= 1 ? 0 : a <= 0 ? 1e12f : e1 > 0 ? e1 * e1 : 0; de[i] = a <= 0 ? 0 : a >= 1 ? 1e12f : e2 > 0 ? e2 * e2 : 0; } } AndroidBitmap_unlockPixels(env, b.Handle);
        Distancia(fu, W, H); Distancia(de, W, H); int ho = 0; for (int i = 1; i < de.Length; i++) if (de[i] > de[ho]) ho = i; q.Centro = new((x0 + ho % W + 0.5f) / Em, (y0 + ho / W + 0.5f) / Em); q.Hondo = MathF.Sqrt(de[ho]) / Em; var o = new ushort[W * H]; for (int i = 0; i < o.Length; i++) o[i] = (ushort)Math.Clamp(65535 * (0.5f - (MathF.Sqrt(fu[i]) - MathF.Sqrt(de[i])) / (2 * Borde)), 0, 65535);
        if (f == "Archivo Black") { var de0 = new Random(c * 31 + f.Length); var pu = new List<Vector2>(); for (int i = 0; i < 40000 && pu.Count < 420; i++) { int x = de0.Next(W), y = de0.Next(H); if (o[y * W + x] > 34900) pu.Add(new((x0 + x) / Em, (y0 + y) / Em)); } q.Pts = pu.ToArray(); } q.W = W; q.H = H; q.X0 = x0 / Em; q.Y0 = y0 / Em; q.X1 = (x0 + W) / Em; q.Y1 = (y0 + H) / Em; q.D = o;
    }
    /// Distancia al borde de cada punto, exacta, en dos pasadas (Felzenszwalb y Huttenlocher).
    static void Distancia(float[] m, int W, int H)
    {
        int n = Math.Max(W, H); var f = new float[n]; var v = new int[n]; var z = new float[n + 1];
        void Una(int k, int de, int pa) { for (int i = 0, a = de; i < k; i++, a += pa) f[i] = m[a]; int j = 0; v[0] = 0; z[0] = -1e20f; z[1] = 1e20f; for (int q = 1; q < k; q++) { float s; while (true) { int r = v[j]; s = (f[q] - f[r] + q * (float)q - r * (float)r) / (2 * (q - r)); if (s > z[j] || j == 0) break; j--; } if (s <= z[j]) { v[j] = q; z[j + 1] = 1e20f; } else { j++; v[j] = q; z[j] = s; z[j + 1] = 1e20f; } } j = 0; for (int q = 0, a = de; q < k; q++, a += pa) { while (z[j + 1] < q) j++; int r = v[j]; m[a] = (q - r) * (float)(q - r) + f[r]; } }
        for (int x = 0; x < W; x++) Una(H, x, W); for (int y = 0; y < H; y++) Una(W, y * W, 1);
    }
    public void Dispose() { pide.CompleteAdding(); G.Quita(ref tex); }
}

/// Los iconos se dibujan como letras: salen de los mismos mapas de distancia y quedan nitidos a cualquier tamano. Caja de 24 x 24, centrada en (12, 12).
static class Iconos
{
    public const char Toca = 'a', Pausa = 'b', Sig = 'c', Ant = 'd', Candado = 'e', Forma = 'f', Luna = 'g', Rayo = 'h', Nota = 'i', Mano = 'j', Bien = 'k', Bate = 'l', Flecha = 'm', Abajo = 'n', Casa = 'o', Reglas = 'p', Aro = 'q', Corazon = 'r', Pantalla = 's', Volumen = 't';
    public static void Traza(char c, Path p, float em)
    {
        void Pol(params float[] v) { p.MoveTo(v[0], v[1]); for (int i = 2; i < v.Length; i += 2) p.LineTo(v[i], v[i + 1]); p.Close(); } void Caja(float x, float y, float w, float h, float r) => p.AddRoundRect(new RectF(x, y, x + w, y + h), r, r, Path.Direction.Cw!); void Red(float x, float y, float r, bool hueco = false) => p.AddCircle(x, y, r, (hueco ? Path.Direction.Ccw : Path.Direction.Cw)!);
        void Grueso(float g, params float[] v) { using var l = new Path(); l.MoveTo(v[0], v[1]); for (int i = 2; i < v.Length; i += 2) l.LineTo(v[i], v[i + 1]); using var q = new Paint(PaintFlags.AntiAlias) { StrokeWidth = g, StrokeCap = Paint.Cap.Round, StrokeJoin = Paint.Join.Round }; q.SetStyle(Paint.Style.Stroke); using var o = new Path(); q.GetFillPath(l, o); p.AddPath(o); }
        void Redondea(float r) { using var q = new Paint(PaintFlags.AntiAlias) { StrokeWidth = r * 2, StrokeJoin = Paint.Join.Round, StrokeCap = Paint.Cap.Round }; q.SetStyle(Paint.Style.FillAndStroke); var o = new Path(); q.GetFillPath(p, o); p.Set(o); }
        switch (c)
        {
            case Toca: Pol(8, 5.5f, 19, 12, 8, 18.5f); Redondea(1.3f); break; case Pausa: Caja(6.2f, 4.6f, 4, 14.8f, 1.5f); Caja(13.8f, 4.6f, 4, 14.8f, 1.5f); break;
            case Sig: Pol(6, 6.4f, 14.8f, 12, 6, 17.6f); Redondea(1.0f); Caja(16.4f, 5.4f, 2.4f, 13.2f, 1.2f); break; case Ant: Pol(18, 6.4f, 9.2f, 12, 18, 17.6f); Redondea(1.0f); Caja(5.2f, 5.4f, 2.4f, 13.2f, 1.2f); break;
            case Candado: Caja(5, 10.5f, 14, 10, 2.6f); { using var b = new Path(); b.MoveTo(8.2f, 11.5f); b.LineTo(8.2f, 8); b.ArcTo(new RectF(8.2f, 4.2f, 15.8f, 11.8f), 180, 180, false); b.LineTo(15.8f, 11.5f); using var q = new Paint(PaintFlags.AntiAlias) { StrokeWidth = 2.1f, StrokeCap = Paint.Cap.Butt }; q.SetStyle(Paint.Style.Stroke); using var o = new Path(); q.GetFillPath(b, o); p.InvokeOp(o, Path.Op.Union!); } break;
            case Forma: Caja(4, 4, 7, 9.5f, 2); Caja(13, 4, 7, 5.5f, 2); Caja(4, 15.5f, 7, 4.5f, 2); Caja(13, 11.5f, 7, 8.5f, 2); break;
            case Luna: Red(11.5f, 12.5f, 8); { using var o = new Path(); o.AddCircle(15.2f, 9.2f, 6.6f, Path.Direction.Cw!); p.InvokeOp(o, Path.Op.Difference!); } break; case Rayo: Pol(13.5f, 2.5f, 5.5f, 13.5f, 11, 13.5f, 10, 21.5f, 18.5f, 10, 12.7f, 10); break;
            case Nota: Red(8, 17.5f, 3.2f); Caja(9.4f, 4.5f, 1.9f, 13, 0.6f); Red(17, 15.5f, 3.2f); Caja(18.4f, 3.2f, 1.9f, 12.6f, 0.6f); Pol(9.4f, 4.5f, 20.3f, 2.6f, 20.3f, 6.4f, 9.4f, 8.3f); break; case Mano: Grueso(2, 6, 14, 12, 8, 18, 14); break; case Bien: Grueso(2.4f, 5, 12.5f, 10, 17.5f, 19.5f, 7); break;
            case Bate: Caja(3, 7.5f, 16, 9, 2.4f); Caja(20, 10, 1.6f, 4, 0.8f); break; case Flecha: Grueso(2.2f, 9, 5.5f, 15.5f, 12, 9, 18.5f); break; case Casa: Pol(12, 3.6f, 20.4f, 10.8f, 18.4f, 10.8f, 18.4f, 19.6f, 5.6f, 19.6f, 5.6f, 10.8f, 3.6f, 10.8f); Redondea(0.9f); { using var o = new Path(); o.AddRoundRect(new RectF(9.8f, 13.4f, 14.2f, 21.5f), 1.2f, 1.2f, Path.Direction.Cw!); p.InvokeOp(o, Path.Op.Difference!); } break;
            case Reglas: for (int i = 0; i < 3; i++) { float y = 6 + i * 6, x = new[] { 15.5f, 8f, 13.5f }[i]; Caja(3.5f, y - 1, 17, 2, 1); using var o = new Path(); o.AddCircle(x, y, 2.9f, Path.Direction.Cw!); p.InvokeOp(o, Path.Op.Union!); using var d = new Path(); d.AddCircle(x, y, 1.1f, Path.Direction.Cw!); p.InvokeOp(d, Path.Op.Difference!); } break;
            case Aro: Red(12, 12, 9); { using var o = new Path(); o.AddCircle(12, 12, 5.6f, Path.Direction.Cw!); p.InvokeOp(o, Path.Op.Difference!); } break;
            case Abajo: Grueso(2, 6, 10, 12, 16, 18, 10); break;
            case Corazon: p.MoveTo(12, 20.4f); p.CubicTo(12, 20.4f, 3, 15, 3, 9.2f); p.CubicTo(3, 6.2f, 5.2f, 4.2f, 7.7f, 4.2f); p.CubicTo(9.6f, 4.2f, 11.1f, 5.2f, 12, 6.8f); p.CubicTo(12.9f, 5.2f, 14.4f, 4.2f, 16.3f, 4.2f); p.CubicTo(18.8f, 4.2f, 21, 6.2f, 21, 9.2f); p.CubicTo(21, 15, 12, 20.4f, 12, 20.4f); p.Close(); break;
            case Pantalla: Caja(2.6f, 4, 18.8f, 12.8f, 2.6f); { using var o = new Path(); o.AddRoundRect(new RectF(4.9f, 6.3f, 19.1f, 14.5f), 0.9f, 0.9f, Path.Direction.Cw!); p.InvokeOp(o, Path.Op.Difference!); } Caja(10.6f, 16.4f, 2.8f, 2.6f, 0.2f); Caja(7.6f, 18.4f, 8.8f, 2.2f, 1.1f); break;
            case Volumen: Pol(3.6f, 9.4f, 7, 9.4f, 11.4f, 5.6f, 11.4f, 18.4f, 7, 14.6f, 3.6f, 14.6f); Redondea(0.6f); Grueso(1.9f, 15, 9, 16.2f, 12, 15, 15); Grueso(1.9f, 18, 6.6f, 20, 12, 18, 17.4f); break;
        }
        using var m = new Matrix(); m.PostTranslate(-12, -12); m.PostScale(em / 24, em / 24); p.Transform(m);
    }
}
