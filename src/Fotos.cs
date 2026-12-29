using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Numerics;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// Pruebas sin tocar la pantalla: una cancion sintetica, y la luz dibujada en imagenes.
public static class Fotos
{
    static readonly Random az = new(7);
    /// 120 pulsos: bombo en cada pulso, caja a la derecha en 2 y 4, platos a la izquierda, bajo y acorde abierto.
    public static float[] Cancion(double desde, int n, int hz)
    {
        var s = new float[n * 2];
        for (int i = 0; i < n; i++)
        {
            double t = desde + i / (double)hz, p = t % 0.5, c = (t + 0.5) % 1.0, h = (t + 0.25) % 0.5, r = az.NextDouble() * 2 - 1;
            double k = Math.Sin(2 * Math.PI * (48 * p + 9 * (1 - Math.Exp(-p * 28)))) * Math.Exp(-p * 9) * 0.6, sn = r * Math.Exp(-c * 17) * 0.24, pl = r * Math.Exp(-h * 45) * 0.12;
            double b = Math.Sin(2 * Math.PI * 62 * t) * 0.12, a1 = 0, a2 = 0;
            foreach (var f in new[] { 220.0, 277.2, 329.6 }) for (int q = 1; q < 7; q++) { a1 += Math.Sin(2 * Math.PI * f * q * t) / q; a2 += Math.Sin(2 * Math.PI * f * 2.003 * q * t) / q; }
            double res = 0.5 + 0.5 * Math.Sin(t * 1.7);
            s[2 * i] = (float)(k + b + sn * 0.35 + pl + a1 * 0.035 * res); s[2 * i + 1] = (float)(k + b + sn + pl * 0.25 + a2 * 0.03 * (1 - res));
        }
        return s;
    }

    /// Como lo hace Windows: color + fondo * (1 - alfa), con tope. GDI+ se desborda cuando la luz pasa del alfa.
    public static unsafe void Componer(Bitmap fondo, Bitmap luz)
    {
        var r = new Rectangle(0, 0, fondo.Width, fondo.Height); var a = fondo.LockBits(r, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); var b = luz.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < r.Height; y++) { byte* p = (byte*)a.Scan0 + y * a.Stride, q = (byte*)b.Scan0 + y * b.Stride; for (int x = 0; x < r.Width * 4; x += 4) { int k = 255 - q[x + 3]; for (int c = 0; c < 3; c++) p[x + c] = (byte)Math.Min(255, q[x + c] + p[x + c] * k / 255); p[x + 3] = 255; } }
        fondo.UnlockBits(a); luz.UnlockBits(b);
    }

    public static unsafe void Hacer(string carpeta)
    {
        Directory.CreateDirectory(carpeta); const int W = 1920, H = 1080, HZ = 48000;
        using var luz = new Luz(); var dev = luz.Dev; var ctx = luz.Ctx;
        using var tex = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = dev.CreateRenderTargetView(tex);
        using var lee = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        var pals = new[] { Paleta.Propia, Paleta.Hex("#2ec4ff", "#5b6cff", "#b36bff", "#ff5fd2", "#38e0c8"), Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#c03bff") };
        int ne = Luz.Estilos.Length, fil = (ne + 3) / 4; using var hoja = new Bitmap(1920, fil * 270); using var gh = Graphics.FromImage(hoja); gh.InterpolationMode = InterpolationMode.HighQualityBicubic; var log = new StringWriter();
        var o = new Oido(HZ); double t = 0; for (int f = 0; f < 252; f++) { o.Meter(Cancion(t, HZ / 60, HZ), 2); t += 1 / 60.0; luz.Avanzar(o, 1 / 60.0); }
        for (int e = 0; e < ne; e++)
        {
            luz.Fijar(pals[e % 3]); var a = new AjusteLuz { Estilo = e, Chispas = 0.8f }; var sc = Stopwatch.StartNew(); luz.Pintar(rtv, W, H, 0, 0, W, H, 1, a, o); double comp = sc.Elapsed.TotalMilliseconds; ctx.CopyResource(lee, tex);
            using var bmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb); var bd = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, bmp.PixelFormat); var m = ctx.Map(lee, 0, MapMode.Read); for (int y = 0; y < H; y++) Buffer.MemoryCopy((byte*)m.DataPointer + y * (int)m.RowPitch, (byte*)bd.Scan0 + y * bd.Stride, W * 4, W * 4); ctx.Unmap(lee, 0); bmp.UnlockBits(bd);
            using var foto = new Bitmap(W, H); using (var g = Graphics.FromImage(foto)) { using var fon = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(20, 24, 38), Color.FromArgb(44, 34, 52), 60f); g.FillRectangle(fon, 0, 0, W, H); } Componer(foto, bmp);
            gh.DrawImage(foto, e % 4 * 480, e / 4 * 270, 480, 270); using (var tr = foto.Clone(new Rectangle(560, 720, 640, 360), PixelFormat.Format32bppArgb)) tr.Save(Path.Combine(carpeta, $"luz_{e:00}.png"));
            var sw = Stopwatch.StartNew(); for (int i = 0; i < 100; i++) luz.Pintar(rtv, W, H, 0, 0, W, H, 1, a, o); ctx.CopyResource(lee, tex); ctx.Map(lee, 0, MapMode.Read); ctx.Unmap(lee, 0); log.WriteLine($"{e:00} {Luz.Estilos[e],-12} {sw.Elapsed.TotalMilliseconds / 100:0.00} ms/cuadro, compilar {comp:0} ms");
        }
        using (var cerca = new Bitmap(1920, 1080)) { using var g2 = Graphics.FromImage(cerca); int q = 0; foreach (int e in new[] { 10, 12, 15, 17, 18, 20, 21, 22, 23, 24, 25, 26, 27, 3, 8 }) { using var b = Image.FromFile(Path.Combine(carpeta, $"luz_{e:00}.png")); g2.DrawImage(b, new Rectangle(q % 4 * 480, q / 4 * 270, 480, 270), new Rectangle(160, 90, 480, 270), GraphicsUnit.Pixel); q++; } cerca.Save(Path.Combine(carpeta, "cerca_luz.jpg"), ImageFormat.Jpeg); }
        hoja.Save(Path.Combine(carpeta, "hoja_luz.jpg"), ImageFormat.Jpeg); File.WriteAllText(Path.Combine(carpeta, "luz.txt"), log.ToString());
    }

    /// El oido contra golpes que se sabe donde estan: normal, muy bajo y en silencio.
    public static string PruebaOido()
    {
        var s = new StringWriter();
        foreach (var (nombre, vol) in new[] { ("normal", 1f), ("bajo x0.05", 0.05f), ("silencio", 0f) })
        {
            var o = new Oido(48000); double t = 0; (int, int) g = default;
            for (int p = 0; p < 1200; p++) { if (p == 192) g = o.Golpes; var m = Cancion(t, 400, 48000); for (int k = 0; k < m.Length; k++) m[k] *= vol; o.Meter(m, 2); t += 400 / 48000.0; o.Analizar(); }
            s.WriteLine($"{nombre,-11} bombo {o.Golpes.Item1 - g.Item1} de 17 | platos+caja {o.Golpes.Item2 - g.Item2} de 25 | nivel {o.Nivel:0.00}");
        }
        return s.ToString();
    }

    static unsafe Bitmap Leer(Luz luz, ID3D11Texture2D tex, int w, int h)
    {
        using var lee = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); luz.Ctx.CopyResource(lee, tex); var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat); var mm = luz.Ctx.Map(lee, 0, MapMode.Read);
        for (int y = 0; y < h; y++) Buffer.MemoryCopy((byte*)mm.DataPointer + y * (int)mm.RowPitch, (byte*)bd.Scan0 + y * bd.Stride, w * 4, w * 4); luz.Ctx.Unmap(lee, 0); b.UnlockBits(bd); return b;
    }
    public static Bitmap PortadaPrueba(int cual = 0)
    {
        var port = new Bitmap(512, 512); using var g = Graphics.FromImage(port); g.SmoothingMode = SmoothingMode.AntiAlias; var c = new[] { (Color.FromArgb(255, 94, 98), Color.FromArgb(38, 24, 92), Color.FromArgb(255, 206, 120), Color.FromArgb(30, 160, 190)), (Color.FromArgb(16, 32, 60), Color.FromArgb(10, 120, 130), Color.FromArgb(240, 240, 220), Color.FromArgb(230, 90, 60)) }[cual];
        using var f = new LinearGradientBrush(new Rectangle(0, 0, 512, 512), c.Item1, c.Item2, 65f); g.FillRectangle(f, 0, 0, 512, 512); using var s = new SolidBrush(c.Item3); g.FillEllipse(s, 150, 120, 220, 220); using var m = new SolidBrush(c.Item4); g.FillPolygon(m, new[] { new Point(0, 380), new Point(170, 270), new Point(330, 400), new Point(512, 290), new Point(512, 512), new Point(0, 512) }); return port;
    }

    /// Fondo vivo: portada fluida, cambio de cancion, video local y clip por internet.
    public static void FondoVivo(string dir, string clipLocal)
    {
        using var luz = new Luz(); using var fo = new Fondo(luz); var o = new Oido(48000); const int W = 1280, H = 720; var s = new StringWriter(); using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = luz.Dev.CreateRenderTargetView(tex); var hoja = new Bitmap(1920, 720); using var g = Graphics.FromImage(hoja); g.Clear(Color.FromArgb(90, 110, 90));
        void Foto(int n) { using var b = Leer(luz, tex, W, H); g.DrawImage(b, n % 3 * 640, n / 3 * 360, 640, 360); }
        void Corre(double seg, Cancion c, Ajustes a) { var sw = Stopwatch.StartNew(); double ant = 0; while (ant < seg) { double y = sw.Elapsed.TotalSeconds; if (fo.Avanzar(y - ant, c, a)) fo.Pintar(rtv, W, H, a.FondoOscuro, o); ant = y; System.Threading.Thread.Sleep(12); } }
        var p1 = new Cancion { Titulo = "a", Artista = "b", Portada = PortadaPrueba(0), Serie = 1 }; var p2 = new Cancion { Titulo = "c", Artista = "d", Portada = PortadaPrueba(1), Serie = 2 }; var soloP = new Ajustes { Fondo = 2 };
        Corre(1.6, p1, soloP); Foto(0); Corre(0.65, p2, soloP); Foto(1); Corre(1.5, p2, soloP); Foto(2); s.WriteLine("portada: " + fo.Que);
        var mio = new Ajustes { Fondo = 3, FondoVideo = clipLocal }; Corre(3, p2, mio); Foto(3); s.WriteLine($"video propio: {fo.Que} fallo={fo.Fallo ?? "no"}");
        var clip = new Ajustes { Fondo = 1 }; Corre(7, new Cancion { Titulo = "De Música Ligera", Artista = "Soda Stereo", Portada = PortadaPrueba(0), Serie = 3 }, clip); Foto(4); s.WriteLine($"clip por internet: {fo.Que} fallo={fo.Fallo ?? "no"}");
        Corre(3, new Cancion { Titulo = "Esto no existe zzqx", Artista = "Nadie zzqx", Portada = PortadaPrueba(1), Serie = 4 }, clip); Foto(5); s.WriteLine($"cancion sin clip: {fo.Que}"); hoja.Save(Path.Combine(dir, "fondo.jpg"), ImageFormat.Jpeg); File.WriteAllText(Path.Combine(dir, "fondo.txt"), s.ToString());
    }

    public static void Letras(string dir)
    {
        using var luz = new Luz(); using var d = new Dibujo(luz.Dev); using var le = new Letrero(luz, d); var o = new Oido(48000); var son = Cancion(0, 96000, 48000); for (int k = 0; k < 117; k++) { o.Meter(son.AsSpan(k * 1600, 1600), 2); luz.Avanzar(o, 1 / 60.0); }
        const int W = Letrero.An, H = Letrero.Al; var l = Letra.Leer("[00:01.00]antes de empezar\n[00:03.00]Qué bonito es cantar así, corazón\n[00:06.00]y que nadie nos diga que no\n[00:09.00]jamás"); using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = luz.Dev.CreateRenderTargetView(tex);
        int n = Letrero.Looks.Length, fi = (n + 4) / 5; using var hoja = new Bitmap(1920, fi * 150); using var g = Graphics.FromImage(hoja); g.InterpolationMode = InterpolationMode.HighQualityBicubic; var pal = Paleta.De(PortadaPrueba(0)); var s = new StringWriter(); using var fuente = new Font("Segoe UI", 9);
        for (int e = 0; e < n; e++)
        {
            var sw = Stopwatch.StartNew(); int cu = 0; for (double t = 2.6; t < 5.35; t += 1 / 30.0, cu++) le.Pintar(rtv, W, H, 1, l, t, e, pal, o, 1 / 30.0); using var b = Leer(luz, tex, W, H); s.WriteLine($"{sw.Elapsed.TotalMilliseconds / cu:0.00} ms/cuadro {Letrero.Looks[e].Nombre}");
            using var f = new Bitmap(W, H); using (var q = Graphics.FromImage(f)) { using var fon = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(34, 40, 60), Color.FromArgb(70, 52, 74), 30f); q.FillRectangle(fon, 0, 0, W, H); } Componer(f, b); g.DrawImage(f, e % 5 * 384, e / 5 * 150, 384, 134); g.DrawString(Letrero.Looks[e].Nombre, fuente, Brushes.White, e % 5 * 384 + 4, e / 5 * 150 + 133);
        }
        hoja.Save(Path.Combine(dir, "letras.png")); File.WriteAllText(Path.Combine(dir, "letras.txt"), s.ToString());
    }

    static Surtido DePrueba(string dir, bool junto)
    {
        string F(int i) { string f = Path.Combine(dir, $"portada_{i}.jpg"); using var b = PortadaPrueba(i); b.Save(f, ImageFormat.Jpeg); return f; } string[] t = { "La primera que sigue", "Otra con nombre bastante largo para una ficha", "Noche de verano", "Hasta mañana", "Sin mirar atrás", "La última" };
        var s = new Surtido { Junto = junto, Segura = true, De = "Para manejar", Antes = new Pista { Titulo = "La que acaba de sonar", Artista = "Artista de antes", Foto = F(1) }, Sigue = t.Select((x, i) => new Pista { Titulo = x, Artista = "Artista de prueba", Foto = i == 0 ? F(0) : "" }).ToList(), Listas = new[] { "Para manejar", "Noche", "Me gusta", "Gimnasio" }.Select(x => new ListaYt { Id = "x", Titulo = x }).ToList() }; s.Luego = s.Sigue[0]; s.Atras.Add(s.Antes); s.Atras.Add(new Pista { Titulo = "Una de hace un rato", Artista = "Otra gente" }); return s;
    }

    /// Que canciones encuentran letra con tiempos: --prueba-buscaletra CARPETA lista (artista|titulo|segundos)
    public static void BuscaLetra(string dir, string f)
    {
        var s = new StringWriter(); foreach (var li in File.ReadAllLines(f)) { var p = li.Split('|'); var l = Letra.Buscar(p[0], p[1], p.Length > 2 ? double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) : 0).GetAwaiter().GetResult(); s.WriteLine($"{(l == null ? "SIN LETRA" : l.Lineas.Count + " lineas")}  {p[0]} - {p[1]}   {l?.Lineas.FirstOrDefault(x => x.S != "").S}"); } File.WriteAllText(Path.Combine(dir, "letras.txt"), s.ToString());
    }

    /// Quien canta: la huella contra la de la libreria original, y duetos de verdad linea por linea. --prueba-voces CARPETA duos.json
    public static void DeVoces(string dir, string f)
    {
        var log = new StringWriter(); var ci = System.Globalization.CultureInfo.InvariantCulture; var raiz = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f)).RootElement; string bas = Path.GetDirectoryName(f); using var v = new Voz();
        foreach (var r in raiz.GetProperty("ref").EnumerateArray()) { var (l, _) = Voces.Abrir(Path.Combine(bas, r[0].GetString())); var h = v.Huella(Voz.Ritmo(l, 44100, 16000)); log.WriteLine($"huella {r[0].GetString()}: parecido con la original {Voz.Parecido(h, r[1].EnumerateArray().Select(x => x.GetSingle()).ToArray()):0.0000}"); }
        int[] ok = new int[5]; int to = 0; foreach (var d in raiz.GetProperty("duos").EnumerateArray())
        {
            string a = d.GetProperty("a").GetString(), b = d.GetProperty("b").GetString(), ti = d.GetProperty("t").GetString(), ve = d.GetProperty("v").GetString(); var q = Voces.Quienes(a + ", " + b, ti, 0).GetAwaiter().GetResult(); log.WriteLine($"## {ti}: {(q == null ? "no encontrada" : string.Join(" + ", q.Select(x => x.Nombre)))}"); if (q == null || q.Count < 2) continue; Directory.CreateDirectory(Path.Combine(Ajustes.Carpeta, "voces")); var sw = Stopwatch.StartNew(); var fa = new System.Collections.Generic.List<(Cantante, System.Collections.Generic.List<string>)>(); foreach (var x in q) { string g = Path.Combine(Ajustes.Carpeta, "voces", $"a_{x.Id}.bin"); if (File.Exists(g)) { var by = File.ReadAllBytes(g); x.Huella = new float[by.Length / 4]; Buffer.BlockCopy(by, 0, x.Huella, 0, by.Length); } else { var u = Voces.Avances(x.Id, x.Nombre).GetAwaiter().GetResult(); log.WriteLine($"   {x.Nombre}: {u.Count} avances"); fa.Add((x, u)); } } if (fa.Count > 0) { Voces.Aprender(fa, () => false, () => { }); log.WriteLine($"   aprendidos en {sw.Elapsed.TotalSeconds:0.0} s"); } if (q.Any(x => x.Huella == null)) { log.WriteLine("   falta una voz"); continue; }
            var (L, R) = Voces.Abrir(Path.Combine(bas, d.GetProperty("wav").GetString())); var li = d.GetProperty("li").EnumerateArray().Select(x => (S: x[0].GetDouble(), E: x[1].GetDouble(), T: x[2].GetString())).ToArray(); var le = new Letra(); foreach (var x in li) le.Lineas.Add((x.S, x.T)); var du = new Dueto("", q.ToArray(), le); var no = new string[li.Length]; double ms = 0; int cu = 0; string So(int i, double pas, int j) { double s = Math.Max(0, li[i].S - 0.05), e = Math.Min(Math.Min(li[i].E, li[i].S + pas), L.Length / 44100.0); if (e - s < 0.55) return " --"; int c = (int)(e * 44100), p = Math.Max(0, Math.Max((int)(s * 44100), c - 8 * 44100)), o = Math.Max(0, c - 8 * 44100); sw.Restart(); var h = Voces.Quien(v, L[o..c], R[o..c], Math.Max(0, p - o)); ms += sw.Elapsed.TotalMilliseconds; cu++; if (h == null) return " .."; float di = Voz.Parecido(h, q[0].Huella) - Voz.Parecido(h, q[1].Huella); if (j == 2) du.H[i] = h; if (ve[i] != '.') if (di > 0 == (ve[i] == 'a')) ok[j]++; return $" {di:+0.00;-0.00}"; }
            for (int i = 0; i < li.Length; i++) { no[i] = So(i, 1.35, 0) + So(i, 2.5, 1) + So(i, 8, 2); if (ve[i] != '.') to++; } du.Decidir(-1); for (int i = 0; i < li.Length; i++) { bool bi = ve[i] == '.' || du.De[i] == ve[i] - 'a'; if (ve[i] != '.' && bi) ok[3]++; log.WriteLine($"   {ve[i]} {no[i]}  -> {q[du.De[i]].Nombre}{(bi ? "" : "   MAL")}   {li[i].T}"); } log.WriteLine($"   {ms / Math.Max(1, cu):0} ms por consulta");
        }
        if (raiz.TryGetProperty("tuyas", out var tu)) foreach (var x in tu.EnumerateArray())
        {   // canciones que ya oyo la app: quien canta, por tramos
            string cd = x[0].GetString(), id = x[1].GetString(); var h = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(cd, "voces", "c_" + id + ".json"))).RootElement; var le = Letra.Leer(File.ReadAllText(Path.Combine(cd, "letras", id + ".lrc"))); var q = h.GetProperty("Quien").EnumerateArray().Select(z => { var c = new Cantante { Id = z.GetProperty("Id").GetInt64(), Nombre = z.GetProperty("Nombre").GetString() }; var by = File.ReadAllBytes(Path.Combine(cd, "voces", $"a_{c.Id}.bin")); c.Huella = new float[by.Length / 4]; Buffer.BlockCopy(by, 0, c.Huella, 0, by.Length); return c; }).ToArray(); var du = new Dueto("", q, le); int i = 0; foreach (var s in h.GetProperty("H").EnumerateArray()) { if (s.GetString() is { Length: > 0 } t && i < du.H.Length) du.H[i] = Voces.Suelto(t); i++; } var sw = Stopwatch.StartNew(); du.Decidir(-1); log.WriteLine($"## {string.Join(" / ", q.Select(z => z.Nombre))}  ({sw.Elapsed.TotalMilliseconds:0} ms)  " + string.Concat(Enumerable.Range(0, du.De.Length).Where(z => du.H[z] != null).Select(z => (char)('A' + du.De[z]))));
        }
        log.WriteLine($"a 1.35 s {ok[0]}/{to}, a 2.5 s {ok[1]}/{to}, linea entera {ok[2]}/{to}, con coherencia {ok[3]}/{to}"); File.WriteAllText(Path.Combine(dir, "voces.txt"), log.ToString());
    }

    /// La letra en movimiento, cuadro a cuadro: --prueba-viva CARPETA portada escena desde hasta cuadros [lrc]
    public static void Viva(string dir, string[] a)
    {
        using var luz = new Luz(); using var d = new Dibujo(luz.Dev); using var v = new LetraViva(luz, d); int W = int.Parse(Environment.GetEnvironmentVariable("AUREOLA_ANCHO") ?? "1920"), H = 1080; var fija = a[1] == "0" ? new System.Collections.Generic.List<int>() : LetraViva.Solo(int.Parse(a[1]) - 1); var ci = System.Globalization.CultureInfo.InvariantCulture; double de = double.Parse(a[2], ci), ha = double.Parse(a[3], ci), fps = double.Parse(a[4], ci); var por = a[0].Length == 1 ? PortadaPrueba(int.Parse(a[0])) : new Bitmap(new Bitmap(a[0]), 640, 640); var c = new Cancion { App = "Spotify", Titulo = "Canción de prueba", Artista = "Aureola", ArtistaDeducido = true, Sonando = true, Duracion = 120, Portada = por, Serie = 1 }; c.Paleta = Paleta.De(por);
        var l = a.Length > 5 ? Letra.Leer(File.ReadAllText(a[5])) : Letra.Leer("[00:05.00]Qué bonito es cantar así, corazón\n[00:08.20]con la luna mirando la ciudad\n[00:11.00]Pero ella cree en tenis y en carros\n[00:14.00]y yo creo en las estrellas del mar\n[00:17.20]Dime si te vas o te quedas esta noche\n[00:20.40]que la calle no sabe esperar\n[00:23.60]Todo el mundo pregunta tu nombre\n[00:26.60]y mi guitarra lo vuelve a cantar\n[00:30.00]Bailando\n[00:32.60]Una vuelta, dos vueltas, que nadie nos vea\n[00:36.00]Hasta que salga el sol\n[00:39.00]");
        using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)W, (uint)H, 1, 1, BindFlags.RenderTarget)); using var rtv = luz.Dev.CreateRenderTargetView(tex); if (Environment.GetEnvironmentVariable("AUREOLA_DUO") is { } du) { var q = du.Split('|'); var dd = new Dueto(c.Clave, q[0].Split(';').Select(x => new Cantante { Nombre = x.Split('~')[0], Foto = x.Split('~')[1] }).ToArray(), l); int z = 0; for (int k = 0; k < l.Lineas.Count; k++) if (l.Lineas[k].S.Trim() != "") dd.Fijo[k] = q[1][z++ % q[1].Length] - 'a'; dd.Decidir(-9); if (q.Length > 2) { int k = int.Parse(q[2].Split(',')[0]); dd.Fijo[k] ^= 1; dd.Decidir(double.Parse(q[2].Split(',')[1], ci)); } v.Duo = dd; } var o = new Oido(48000); var son = Cancion(0, 96000, 48000); var lp = new Letra(); for (int k = 0; k < 60; k++) { v.Pintar(rtv, W, H, c, l, de, c.Paleta, o, fija); System.Threading.Thread.Sleep(25); } int n = 0; double ms = 0; var log = new StringWriter(); string ant = "";
        for (double t = de; t < ha - 1e-6; t += 1 / fps, n++) { int m = (int)(48000 / fps); for (int q = 0; q < m;) { int z = Math.Min(m - q, 800); int p = (int)((t * 48000 + q) % 96000); z = Math.Min(z, 96000 - p); o.Meter(son.AsSpan(p * 2, z * 2), 2); q += z; } var sw = Stopwatch.StartNew(); v.Pintar(rtv, W, H, c, l, t, c.Paleta, o, fija); ms += sw.Elapsed.TotalMilliseconds; if (v.Que != ant) { ant = v.Que; log.WriteLine($"{t:0.00} {ant}, {v.Piezas} piezas"); } using var b = Leer(luz, tex, W, H); b.Save(Path.Combine(dir, $"v{n:0000}.jpg"), ImageFormat.Jpeg); } log.WriteLine($"{n} cuadros, {ms / Math.Max(1, n):0.00} ms de procesador por cuadro"); File.WriteAllText(Path.Combine(dir, "viva.txt"), log.ToString());
    }

    /// El volumen de tu propia musica, medido a la salida de Aureola con un tono inaudible.
    public static string MiVolumen(string f)
    {
        var s = new StringWriter(); using var p = new Propio(); var a = new Pista { Id = f, Titulo = "tono", Artista = "x" }; p.Tocar(new[] { a }, a); float Pico() { System.Threading.Thread.Sleep(500); float m = 0; for (int i = 0; i < 12; i++) { using var en = new NAudio.CoreAudioApi.MMDeviceEnumerator(); using var d = en.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia); var ss = d.AudioSessionManager.Sessions; for (int k = 0; k < ss.Count; k++) if (ss[k].GetProcessID == Environment.ProcessId) m = Math.Max(m, ss[k].AudioMeterInformation.MasterPeakValue); System.Threading.Thread.Sleep(20); } return m; }
        foreach (float v in new[] { 1f, 0.4f, 0f, 0.8f }) { p.Volumen = v; s.WriteLine($"volumen {v:0.0}: sale a {Pico():0.00000}, la luz oye {p.Oido.Nivel:0.000}"); } return s.ToString();
    }

    /// La cola al azar: lo que dice que sigue tiene que ser lo que suena, y volver tiene que volver.
    public static string Azar(string carpeta)
    {
        var s = new StringWriter(); using var p = new Propio(muda: true); var l = Directory.GetFiles(carpeta, "*.m4a").Select((f, i) => new Pista { Id = f, Titulo = "T" + i, Artista = "x" }).ToList(); bool Llega(Pista q) { var sw = Stopwatch.StartNew(); while (p.Ahora != q && sw.ElapsedMilliseconds < 1500) System.Threading.Thread.Sleep(5); System.Threading.Thread.Sleep(30); return p.Ahora == q; }
        p.Tocar(l, l[0]); s.WriteLine($"arranca {Llega(p.Cola[0])}"); var (a0, m0) = p.Vecinas(6); s.WriteLine($"en orden: antes {a0?.Titulo ?? "nada"}, sigue {string.Join(" ", m0.Select(x => x.Titulo))}"); p.Azar = true; int bien = 0, mal = 0, rep = 0; var camino = new List<Pista> { p.Ahora };
        for (int i = 0; i < 25; i++) { var q = p.Vecinas(6).Item2[0]; if (q == p.Ahora) rep++; p.Mover(1); if (Llega(q) && p.Vecinas(6).Item1 == camino[^1]) bien++; else mal++; camino.Add(p.Ahora); } s.WriteLine($"azar adelante: bien {bien}, mal {mal}, repetidas {rep}, distintas {camino.Distinct().Count()} de {l.Count}");
        int vb = 0; for (int i = 0; i < 8; i++) { var deb = camino[^2]; p.Mover(-1); if (Llega(deb) && p.Vecinas(6).Item2[0] == camino[^1]) vb++; camino.RemoveAt(camino.Count - 1); } s.WriteLine($"azar hacia atras: {vb} de 8, y despues sigue la que se dejo"); p.Azar = false; p.Repite = 1; p.Tocar(l, l[^1]); Llega(p.Cola[^1]); var (a1, m1) = p.Vecinas(6); s.WriteLine($"ultima, repitiendo la lista: antes {a1?.Titulo}, sigue {m1.FirstOrDefault()?.Titulo}"); p.Repite = 0; s.WriteLine($"ultima, sin repetir: sigue {p.Vecinas(6).Item2.FirstOrDefault()?.Titulo ?? "nada"}"); return s.ToString();
    }

    public static void Repros(string dir)
    {
        using var luz = new Luz(); using var d = new Dibujo(luz.Dev); using var esc = new Escritorio(); var o = new Oido(48000); var son = Cancion(0, 96000, 48000); for (int k = 0; k < 117; k++) { o.Meter(son.AsSpan(k * 1600, 1600), 2); luz.Avanzar(o, 1 / 60.0); }
        Bitmap Uno(int w, int h, Action a) { using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget)); using var su = tex.QueryInterface<IDXGISurface>(); using var de = d.Destino(su); for (int k = 0; k < 30; k++) { d.Empezar(de); a(); d.Acabar(); } var b = Leer(luz, tex, w, h); var f = new Bitmap(w, h); using (var q = Graphics.FromImage(f)) { using var fon = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(66, 84, 116), Color.FromArgb(128, 102, 118), 40f); q.FillRectangle(fon, 0, 0, w, h); } Componer(f, b); b.Dispose(); return f; }
        var c = new Cancion { App = "Rustify", Titulo = "Canción de prueba larga", Artista = "Aureola y amigos", Sonando = true, Duracion = 214, Pos = 83, Portada = PortadaPrueba(0), Serie = 1 }; c.Paleta = Paleta.De(c.Portada); var s = new StringWriter(); int n = Escritorio.Disenos.Length; esc.Volumen = 0.72f; esc.Lados = DePrueba(dir, true); using var hoja = new Bitmap(1920, (n + 2) / 3 * 320); using var g = Graphics.FromImage(hoja); g.InterpolationMode = InterpolationMode.HighQualityBicubic; using var fu = new Font("Segoe UI", 10);
        for (int e = 0; e < n; e++) { var sw = Stopwatch.StartNew(); using var f = Uno(Escritorio.An, Escritorio.Al, () => esc.Reproductor(d, c, o, c.Paleta, e, 1 / 60.0)); double ms = sw.Elapsed.TotalMilliseconds / 30; g.DrawImage(f, e % 3 * 640, e / 3 * 320, 640, 320); g.DrawString(Escritorio.Disenos[e], fu, Brushes.White, e % 3 * 640 + 6, e / 3 * 320 + 4); f.Save(Path.Combine(dir, $"repro_{e:00}.png")); var falta = new[] { "pausa", "ant", "sig", "ajustes", "mover", "gusta", "biblioteca" }.Where(q => !esc.Zonas.Any(z => z.Orden == q)); s.WriteLine($"{Escritorio.Disenos[e],-10} {ms:0.0} ms, sin zona para: {string.Join(" ", falta)}");
            // con el raton encima: que cada boton responda en su centro, y no lo tape otra zona
            var mv = esc.Zonas.Find(z => z.Orden == "mover").Zona; esc.Raton = new(mv.X + mv.Width / 2, mv.Y + mv.Height / 2); esc.Fuente = ("ytm", "YouTube Music"); esc.FuenteAbierta = true; using var f2 = Uno(Escritorio.An, Escritorio.Al, () => esc.Reproductor(d, c, o, c.Paleta, e, 1 / 60.0)); esc.Fuente = ("", ""); esc.FuenteAbierta = false; f2.Save(Path.Combine(dir, $"repro_{e:00}_encima.png")); string Da(Vector2 p) { foreach (var (z, q) in esc.Zonas) if (z.Contains(p.X, p.Y)) { if (q == "aro") { if (Escritorio.EnAro(z, p)) return q; continue; } return q; } return "nada"; }
            var tap = esc.Zonas.Where(z => z.Orden != "aro").Select(z => (z.Orden, Da: Da(new(z.Zona.X + z.Zona.Width / 2, z.Zona.Y + z.Zona.Height / 2)))).Where(z => z.Da != z.Orden && !(z.Orden == "mover" && z.Da == "pausa")).ToList(); s.WriteLine($"           {esc.Zonas.Count} zonas, tapados: {(tap.Count == 0 ? "ninguno" : string.Join(", ", tap.Select(t => t.Orden + " por " + t.Da)))}"); if (esc.Zonas.Any(z => z.Orden == "aro")) { var z = esc.Zonas.Find(z => z.Orden == "aro").Zona; s.WriteLine("           anillo: " + string.Join(" ", new[] { 0.02f, 0.25f, 0.5f, 0.75f, 0.98f }.Select(t => { float a = t * MathF.Tau, r = z.Width / 2 - 14; var p = new Vector2(z.X + z.Width / 2 + MathF.Sin(a) * r, z.Y + z.Height / 2 - MathF.Cos(a) * r); return $"{t:0.00}->{Da(p)} {Escritorio.Vuelta(z, p):0.00}"; }))); } esc.Raton = new(-1, -1); }
        hoja.Save(Path.Combine(dir, "repros.jpg"), ImageFormat.Jpeg); int r = Escritorio.Relojes.Length; using var h2 = new Bitmap(1920, 438); using var g2 = Graphics.FromImage(h2); g2.InterpolationMode = InterpolationMode.HighQualityBicubic; for (int e = 0; e < r; e++) { using var f = Uno(Escritorio.RelojAn, Escritorio.RelojAl, () => esc.Reloj(d, new DateTime(2026, 12, 28, 21, 47, 12), c.Paleta, e)); g2.DrawImage(f, e % 3 * 640, e / 3 * 219, 640, 219); } h2.Save(Path.Combine(dir, "relojes.jpg"), ImageFormat.Jpeg);
        for (int m = 0; m < 1440; m++) { var (a, b) = Escritorio.EnPalabras(new DateTime(2026, 1, 1).AddMinutes(m)); if (b.Length < 5) s.WriteLine("hora rara " + m); } foreach (var hm in new[] { (0, 0), (1, 14), (12, 33), (12, 45), (23, 58), (6, 30) }) { var (a, b) = Escritorio.EnPalabras(new DateTime(2026, 1, 1, hm.Item1, hm.Item2, 0)); s.WriteLine($"{hm.Item1}:{hm.Item2:00} = {a} {b}"); }
        File.WriteAllText(Path.Combine(dir, "repros.txt"), s.ToString());
    }

    /// La mesa de sonido, medida: ganancias, tono, cola, limite, gasto; y el recorrido real con una app de prueba inaudible.
    public static void Efectos(string dir, string tono)
    {
        var s = new StringWriter(); const int N = 48000 * 2; float[] Seno(double f, float a) { var b = new float[N * 2]; for (int i = 0; i < N; i++) b[2 * i] = b[2 * i + 1] = (float)(Math.Sin(2 * Math.PI * f * i / 48000) * a); return b; }
        void Pasa(Mesa m, float[] b) { var t = new float[960]; for (int i = 0; i < b.Length; i += 960) { int n = Math.Min(960, b.Length - i); Array.Copy(b, i, t, 0, n); m.Pasar(t, n); Array.Copy(t, 0, b, i, n); } } double Rms(float[] b, int c, int de, int a) { double x = 0; for (int i = de; i < a; i++) x += b[2 * i + c] * b[2 * i + c]; return Math.Sqrt(x / (a - de)); } double Db(double a, double b) => 20 * Math.Log10(a / b);
        double Frec(float[] b) { int cr = 0, p = -1, u = -1; for (int i = N / 2; i < N - 1; i++) if (b[2 * i] <= 0 && b[2 * i + 2] > 0) { if (p < 0) p = i; u = i; cr++; } return cr < 2 ? 0 : (cr - 1) * 48000.0 / (u - p); }
        { var m = new Mesa(); var b = Seno(1000, 0.2f); var c = (float[])b.Clone(); Pasa(m, b); s.WriteLine($"sin efectos: identico = {b.AsSpan().SequenceEqual(c)}"); }
        foreach (var (f, k) in new[] { (62.0, 1), (1000.0, 5), (8000.0, 8) }) { var m = new Mesa(); var a = new Sonidos(); a.Eq[k] = -6; m.Poner(a); var b = Seno(f, 0.1f); double an = Rms(b, 0, N / 2, N); Pasa(m, b); s.WriteLine($"ecualizador {f} Hz a -6 dB: medido {Db(Rms(b, 0, N / 2, N), an):0.0} dB"); }
        foreach (float st in new[] { 3f, -3f }) { var m = new Mesa(); m.Poner(new Sonidos { Tono = st }); var b = Seno(440, 0.2f); Pasa(m, b); s.WriteLine($"tono {st:+0;-0}: 440 Hz sale a {Frec(b):0} Hz (debe {440 * Math.Pow(2, st / 12):0})"); }
        { var m = new Mesa(); m.Poner(new Sonidos { Sala = 0.75f, Tamano = 1 }); var b = Seno(440, 0.2f); Array.Clear(b, 9600, b.Length - 9600); Pasa(m, b); s.WriteLine($"catedral: cola a 1 s del corte {Db(Rms(b, 0, 52800, 57600), 0.14):0} dB, a 1.8 s {Db(Rms(b, 0, 88000, 92000), 0.14):0} dB"); }
        { var m = new Mesa(); m.Poner(new Sonidos { SinVoz = 1 }); var b = Seno(1000, 0.2f); double an = Rms(b, 0, N / 2, N); Pasa(m, b); s.WriteLine($"karaoke: lo del centro baja {Db(Rms(b, 0, N / 2, N), an):0} dB"); }
        { var m = new Mesa(); m.Poner(new Sonidos { Gira = 1 }); var b = Cancion(0, 48000 * 9, 48000); Pasa(m, b); double min = 99, max = -99; for (int q = 0; q < 17; q++) { double r = Db(Rms(b, 1, q * 24000, q * 24000 + 24000), Rms(b, 0, q * 24000, q * 24000 + 24000)); min = Math.Min(min, r); max = Math.Max(max, r); } s.WriteLine($"8D: derecha frente a izquierda va de {min:0} a {max:0} dB"); }
        var can = Cancion(0, 48000 * 4, 48000); for (int i = 0; i < can.Length; i++) can[i] *= 1.6f; foreach (var (no, a) in Sonidos.Ajustados) { var m = new Mesa(); m.Poner(a); var b = (float[])can.Clone(); var sw = Stopwatch.StartNew(); Pasa(m, b); double cpu = sw.Elapsed.TotalSeconds / 4 * 100; float pico = 0; bool mal = false; double salto = 0; for (int i = 0; i < b.Length; i++) { if (!float.IsFinite(b[i])) mal = true; pico = Math.Max(pico, Math.Abs(b[i])); } s.WriteLine($"  {no,-15} pico {pico:0.00} nivel {Db(Rms(b, 0, 48000, 48000 * 4), Rms(can, 0, 48000, 48000 * 4)),5:0.0} dB, gasto {cpu:0.0}% de un nucleo{(mal ? "  INVALIDO" : "")}"); }
        // Recorrido real: una app aparte emite un tono a -66 dB.
        using (var p = Process.Start(new ProcessStartInfo(tono, "tono") { UseShellExecute = false }))
        {
            System.Threading.Thread.Sleep(1200); using var x = new Intermedio(); var o = new Oido(48000); using var so = new SoloApp(p.Id, o, () => { }); so.Oyente = x.Suena; float V() { float v = -1; using var en = new NAudio.CoreAudioApi.MMDeviceEnumerator(); using var de = en.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia); var ss = de.AudioSessionManager.Sessions; for (int i = 0; i < ss.Count; i++) if (ss[i].GetProcessID == p.Id) v = ss[i].SimpleAudioVolume.Volume; return v; }
            float v0 = V(); bool ok = x.Entrar(p.ProcessName); so.Ganancia = x.Ganancia; x.Mesa.Poner(new Sonidos { Ancho = 0.01f }); System.Threading.Thread.Sleep(1200); s.WriteLine($"recorrido real: entra {ok} {x.Fallo}, volumen de la app {v0:0.00} -> {V():0.000}, recuperado {x.Medida:0.000000} (emitido 0.000500)"); x.Salir(); s.WriteLine($"al salir: volumen {V():0.00}");
            // Cierre de golpe: se baja, se 'muere' sin avisar, y se repone desde la nota.
            x.Entrar(p.ProcessName); float baj = V(); bool rep = Intermedio.Reponer(); s.WriteLine($"cierre de golpe: estaba en {baj:0.000}, el guardian repone {rep} -> {V():0.00}"); try { p.Kill(); } catch { }
        }
        File.WriteAllText(Path.Combine(dir, "efectos.txt"), s.ToString());
    }

    /// Cuenta pixeles con cuentas invalidas (salen negros) en cada estilo, en 24 momentos distintos.
    public static unsafe string Invalidos()
    {
        Luz.BuscaInvalidos = true; using var luz = new Luz(); const int W = 1920, H = 1080; var s = new StringWriter(); var son = Cancion(0, 96000, 48000);
        using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = luz.Dev.CreateRenderTargetView(tex); using var lee = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        for (int e = 0; e < Luz.Estilos.Length; e++)
        {
            var o = new Oido(48000); long malos = 0; int cuando = 0;
            for (int m = 0; m < 24; m++)
            {
                if (m % 3 == 0) luz.Colores = Panel.Fijas[1 + m / 3 % 5]; // siempre a mitad de un cambio de colores
                for (int k = 0; k < 8; k++) { o.Meter(son.AsSpan((m * 8 + k) % 120 * 1600, 1600), 2); luz.Avanzar(o, 1 / 60.0); }
                luz.Pintar(rtv, W, H, 0, 0, W, H, 1, new AjusteLuz { Estilo = e, Grosor = 0.2f + 0.8f * (m % 5) / 4 }, o); luz.Ctx.CopyResource(lee, tex); var p = luz.Ctx.Map(lee, 0, MapMode.Read); long antes = malos;
                for (int y = 0; y < H; y++) { uint* q = (uint*)((byte*)p.DataPointer + y * (int)p.RowPitch); for (int x = 0; x < W; x++) if (q[x] != 0) malos++; } luz.Ctx.Unmap(lee, 0); if (malos > antes) cuando++;
            }
            s.WriteLine($"{Luz.Estilos[e],-10} {malos} pixeles invalidos, en {cuando} de 24 momentos");
        }
        return s.ToString();
    }

    /// El escritorio entero con cristal, sobre un video real: reproductores, reloj y letra, a tamano de pantalla.
    public static void DeCristal(string dir, string video)
    {
        using var luz = new Luz(); using var d = new Dibujo(luz.Dev); using var fo = new Fondo(luz); using var cr = new Cristal(luz); using var esc = new Escritorio(); using var le = new Letrero(luz, d); var o = new Oido(48000); const int W = 1920, H = 1080; var son = Cancion(0, 96000, 48000); for (int k = 0; k < 117; k++) { o.Meter(son.AsSpan(k * 1600, 1600), 2); luz.Avanzar(o, 1 / 60.0); }
        var c = new Cancion { App = "Rustify", Titulo = "Canción de prueba", Artista = "Aureola y amigos", Sonando = true, Duracion = 214, Pos = 83, Portada = PortadaPrueba(0), Serie = 1 }; c.Paleta = Paleta.De(c.Portada); var pal = c.Paleta; luz.Fijar(pal); var log = new StringWriter(); esc.Volumen = 0.72f; esc.Lados = DePrueba(dir, true);
        var let = Letra.Leer("[01:20.00]Qué bonito es cantar así, corazón\n[01:26.00]y que nadie nos diga que no"); using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = luz.Dev.CreateRenderTargetView(tex); var h = new DateTime(2026, 12, 28, 21, 47, 0);
        Bitmap Pieza(int w, int al, Action<ID3D11RenderTargetView, Vortice.Direct2D1.ID2D1Bitmap1> pinta) { using var tx = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)al, 1, 1, BindFlags.RenderTarget)); using var rt = luz.Dev.CreateRenderTargetView(tx); using var su = tx.QueryInterface<IDXGISurface>(); using var de = d.Destino(su); pinta(rt, de); return Leer(luz, tx, w, al); }
        void Escena(string nombre, Ajustes aj, string papel, int diseno, bool fondo)
        {
            aj.Diseno = diseno; cr.PapelRuta = papel; var sw = Stopwatch.StartNew(); double ant = 0; bool hay = false; while (sw.Elapsed.TotalSeconds < (fondo ? 3.2 : 1.9)) { double y = sw.Elapsed.TotalSeconds; hay = fo.Avanzar(y - ant, c, aj); ant = y; System.Threading.Thread.Sleep(15); } reloj += 10; cr.Componer(fo, hay, aj.FondoOscuro, o, reloj); using var todo = new Bitmap(W, H); luz.Ctx.ClearRenderTargetView(rtv, new Vortice.Mathematics.Color4(0, 0, 0, 0)); if (hay) fo.Pintar(rtv, W, H, aj.FondoOscuro, o);
            using (var g = Graphics.FromImage(todo)) { if (papel != null) { using var im = Image.FromFile(papel); g.DrawImage(im, 0, 0, W, H); } else g.Clear(Color.Black); } using (var b = Leer(luz, tex, W, H)) Componer(todo, b); void Poner(Bitmap b, int x, int y) { using var tr = todo.Clone(new Rectangle(x, y, b.Width, b.Height), PixelFormat.Format32bppArgb); Componer(tr, b); using var g = Graphics.FromImage(todo); g.DrawImage(tr, x, y, b.Width, b.Height); b.Dispose(); }
            int rx = (W - Escritorio.An) / 2, ry = 258, kx = (W - Escritorio.RelojAn) / 2, ky = 32, lx = 359, ly = 619; /* donde la tiene puesta el usuario */ using var m1 = new Cristal.Molde(); using var m2 = new Cristal.Molde();
            Poner(Pieza(Escritorio.RelojAn, Escritorio.RelojAl, (r, z) => { cr.Pintar(r, Escritorio.RelojAn, Escritorio.RelojAl, kx, ky, W, H, cr.Moldear(m2, d, Escritorio.RelojAn, Escritorio.RelojAl, 1, "h", () => Escritorio.MoldeReloj(d, h)), 1, aj, o, pal[2], true); d.Empezar(z, 1, false); esc.Reloj(d, h, pal, 6, true); d.Acabar(); }), kx, ky);
            Poner(Pieza(Escritorio.An, Escritorio.Al, (r, z) => { var mo = cr.Moldear(m1, d, Escritorio.An, Escritorio.Al, 1, "r", () => Escritorio.Molde(d, diseno, esc.Lados)); var q = Stopwatch.StartNew(); for (int k = 0; k < 20; k++) { cr.Pintar(r, Escritorio.An, Escritorio.Al, rx, ry, W, H, mo, 1, aj, o, pal[1], false); d.Empezar(z, 1, false); esc.Reproductor(d, c, o, pal, diseno, 0.016, true); d.Acabar(); } log.WriteLine($"{nombre}: detras {fo.Que}, {q.Elapsed.TotalMilliseconds / 20:0.0} ms por cuadro"); }), rx, ry);
            Poner(Pieza(Letrero.An, Letrero.Al, (r, z) => { for (double t = 82; t < 85.6; t += 0.05) le.Pintar(r, Letrero.An, Letrero.Al, 1, let, t, Letrero.Looks.Length - 1, pal, o, 0.05, cr, aj, new RectangleF(lx, ly, W, H)); }), lx, ly); luz.Presencia = 1; luz.Ctx.ClearRenderTargetView(rtv, new Vortice.Mathematics.Color4(0, 0, 0, 0)); luz.Pintar(rtv, W, H, 0, 0, W, H, 1, new AjusteLuz(), o); using (var b = Leer(luz, tex, W, H)) Componer(todo, b); todo.Save(Path.Combine(dir, nombre + ".png")); using (var cerca = new Bitmap(1200, 700)) { using (var g = Graphics.FromImage(cerca)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(todo, new Rectangle(0, 0, 1200, 700), new Rectangle(470, 20, 600, 350), GraphicsUnit.Pixel); } cerca.Save(Path.Combine(dir, nombre + "_cerca.png")); }
        }
        using (var claro = new Bitmap(1600, 900)) { using (var g = Graphics.FromImage(claro)) { using var f = new LinearGradientBrush(new Rectangle(0, 0, 1600, 900), Color.FromArgb(250, 246, 236), Color.FromArgb(190, 220, 240), 60f); g.FillRectangle(f, 0, 0, 1600, 900); var az = new Random(3); for (int k = 0; k < 60; k++) { using var s = new SolidBrush(Color.FromArgb(150, az.Next(256), az.Next(256), az.Next(256))); int t = az.Next(30, 190); g.FillEllipse(s, az.Next(1600), az.Next(900), t, t); } } claro.Save(Path.Combine(dir, "papel_claro.png")); }
        Escena("cristal_1", new Ajustes { Fondo = 3, FondoVideo = video }, null, 12, true); Escena("cristal_2", new Ajustes { Fondo = 3, FondoVideo = video, Esmerilado = 0.12f }, null, 13, true); Escena("cristal_3", new Ajustes { Fondo = 0 }, Path.Combine(dir, "papel_claro.png"), 12, false); File.WriteAllText(Path.Combine(dir, "cristal.txt"), log.ToString());
    }
    static double reloj;
}
