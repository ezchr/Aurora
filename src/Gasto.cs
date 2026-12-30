using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// Cuanto cuesta dibujar cada cosa, en la grafica y en el procesador, y como queda: guarda cada imagen para comparar una version con otra punto por punto.
/// --prueba-gasto CARPETA luz|viva|repro|letrero|otros|sonido     --prueba-compara CARPETA ANTES (la carpeta de la otra version)
static class Gasto
{
    const int W = 1920, H = 1080, HZ = 48000;
    public static unsafe string Hacer(string dir, string que)
    {
        var s = new StringWriter(); if (que == "piezas") return Piezas_(); if (que == "escala") return Escala_(dir); if (que == "sonido") { Sonido_(dir, s); return s.ToString(); }
        using var luz = new Luz(); using var dib = new Dibujo(luz.Dev); var dev = luz.Dev; var ctx = luz.Ctx; using var mt = ctx.QueryInterfaceOrNull<ID3D11Multithread>(); mt?.SetMultithreadProtected(true); /* como en la app: el decodificador de video usa la misma grafica */ using var tex = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var rtv = dev.CreateRenderTargetView(tex); using var lee = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); using var sup = tex.QueryInterface<IDXGISurface>(); using var des = dib.Destino(sup);
        using var dis = dev.CreateQuery(new QueryDescription(QueryType.TimestampDisjoint)); using var q0 = dev.CreateQuery(new QueryDescription(QueryType.Timestamp)); using var q1 = dev.CreateQuery(new QueryDescription(QueryType.Timestamp)); T Dato<T>(ID3D11Query q) where T : unmanaged { T v = default; while (ctx.GetData(q, (nint)(&v), (uint)sizeof(T), AsyncGetDataFlags.None).Code != 0) Thread.Yield(); return v; }
        (double G, double C) Una(int n, Action pinta) { ctx.Begin(dis); ctx.End(q0); long a = Stopwatch.GetTimestamp(); for (int i = 0; i < n; i++) pinta(); double c = Stopwatch.GetElapsedTime(a).TotalMilliseconds / n; ctx.End(q1); ctx.End(dis); ctx.Flush(); var d = Dato<QueryDataTimestampDisjoint>(dis); ulong x = Dato<ulong>(q0), y = Dato<ulong>(q1); return (d.Disjoint ? double.NaN : (y - x) * 1000.0 / d.Frequency / n, c); }
        void Foto(string n) { ctx.CopyResource(lee, tex); var m = ctx.Map(lee, 0, MapMode.Read); var b = new byte[W * H * 4]; fixed (byte* p = b) for (int y = 0; y < H; y++) Buffer.MemoryCopy((byte*)m.DataPointer + y * (int)m.RowPitch, p + y * W * 4, W * 4, W * 4); ctx.Unmap(lee, 0); using var f = File.Create(Path.Combine(dir, n + ".bgra")); using var z = new System.IO.Compression.DeflateStream(f, System.IO.Compression.CompressionLevel.Fastest); z.Write(b); if (n.Contains("viva") || n.Contains("repro_") || n.Contains("cristal")) fixed (byte* p = b) { using var bi = new Bitmap(W, H, W * 4, System.Drawing.Imaging.PixelFormat.Format32bppRgb, (nint)p); using var ch = new Bitmap(bi, 640, 360); ch.Save(Path.Combine(dir, n + ".jpg"), System.Drawing.Imaging.ImageFormat.Jpeg); } }
        void Mide(string n, Action pinta, int veces = 24, Action foto = null) { pinta(); double g = 1e9, c = 1e9; for (int i = 0; i < 6; i++) { var (a, b) = Una(veces, pinta); if (a > 0 && a < g) g = a; c = Math.Min(c, b); } ctx.ClearRenderTargetView(rtv, new Vortice.Mathematics.Color4(0, 0, 0, 0)); (foto ?? pinta)(); Foto(n); s.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{n,-28} grafica {g,7:0.000} ms  procesador {c,7:0.000} ms")); }
        var can = Fotos.Cancion(0, HZ * 5, HZ); var o = new Oido(HZ); for (int f = 0; f < 280; f++) { o.Meter(can.AsSpan(f * 800 * 2, 1600), 2); luz.Avanzar(o, 1 / 60.0); } var pal = Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#c03bff"); luz.Fijar(pal); using var por = Fotos.PortadaPrueba(1); Cancion Tema() => new() { App = "Prueba", Titulo = "Luz de medianoche", Artista = "Los Inventados", ArtistaDeducido = true, Duracion = 200, Pos = 71, PosEn = DateTime.UtcNow, Sonando = true, Portada = por, Paleta = pal, Serie = 3 };
        { var ca = new AjusteLuz { Estilo = 0 }; var sw = Stopwatch.StartNew(); while (sw.Elapsed.TotalSeconds < 0.8) { for (int i = 0; i < 20; i++) luz.Pintar(rtv, W, H, 0, 0, W, H, 1, ca, o); Una(1, () => { }); } } // que la grafica suba de marcha
        if (que == "luz") for (int e = 0; e < Luz.Estilos.Length; e++)
        {
            var a = new AjusteLuz { Estilo = e, Grosor = 0.45f, Brillo = 0.7f, Chispas = 0.6f }; int D = Math.Min((int)MathF.Ceiling(Luz.Alcance(a, 1)), H / 2 - 1); var ti = new[] { new Rectangle(0, 0, W, D), new Rectangle(0, H - D, W, D), new Rectangle(0, D, D, H - 2 * D), new Rectangle(W - D, D, D, H - 2 * D) };
#if ANTES
            Mide($"luz_{e:00}_{Luz.Estilos[e]}", () => { foreach (var t in ti) luz.Pintar(rtv, t.Width, t.Height, t.X, t.Y, W, H, 1, a, o, t.X, t.Y); });
#else
            Mide($"luz_{e:00}_{Luz.Estilos[e]}", () => luz.Tiras(rtv, D, W, H, 1, a, o));
#endif
        }
        if (que == "viva")
        {
            using var lv = new LetraViva(luz, dib); var c = Tema(); for (int e = 0; e < LetraViva.Escenas.Length; e++) for (int i = 0; i < 6; i++) { lv.Muestra(rtv, 640, 360, e, 0.9 + i * 0.8, pal, o, c); Thread.Sleep(6); } for (int i = 0; i < 60; i++) { lv.Muestra(rtv, 640, 360, i % LetraViva.Escenas.Length, 2.7, pal, o, c); Thread.Sleep(20); }
            for (int e = 0; e < LetraViva.Escenas.Length; e++) { int q = e; Mide($"viva_{e:00}_{LetraViva.Escenas[e]}", () => lv.Muestra(rtv, W, H, q, 2.7, pal, o, c), 12); }
        }
        if (que == "repro")
        {
            using var es = new Escritorio(); es.Volumen = 0.7f; es.Fuente = ("spotify", "Spotify"); Pista P(string t, string a) => new() { Id = "oida:" + t, Titulo = t, Artista = a, Foto = "" }; es.Lados = new Surtido { Antes = P("La de antes", "Banda uno"), Luego = P("La que sigue", "Banda dos"), Segura = true, De = "En tu cola", Junto = true, Sigue = Enumerable.Range(1, 4).Select(i => P("Tema " + i, "Banda " + i)).ToList(), Oidas = Enumerable.Range(1, 6).Select(i => P("Oída " + i, "Banda " + i)).ToList() };
            for (int d = 0; d < Escritorio.Disenos.Length; d++) { int q = d; 
#if ANTES
                void Va(double dt) { dib.Empezar(des, 1); es.Reproductor(dib, Tema(), o, pal, q, dt); dib.Acabar(); } for (int i = 0; i < 40; i++) Va(0.016); Mide($"repro_{d:00}_{Escritorio.Disenos[d]}", () => Va(0), 16); }
#else
                // Se mide con la musica en marcha (las barras cambian en cada cuadro) y se fotografia con los mismos cuadros que la otra version.
                using var gu = new Guardado(); var quieto = o; var vivo = new Oido(HZ); int f = 0; void Va(double dt, Oido oi) { dib.Empezar(des, 1, true, gu); es.Reproductor(dib, Tema(), oi, pal, q, dt); dib.Acabar(); } for (int i = 0; i < 40; i++) Va(0.016, quieto); using var e2 = new Escritorio { Volumen = 0.7f, Fuente = es.Fuente, Lados = es.Lados }; var es1 = es; string pega = ""; void Vivo() { vivo.Meter(can.AsSpan(f++ % 290 * 1600, 1600), 2); vivo.Analizar(); dib.Empezar(des, 1, true, gu); e2.Reproductor(dib, Tema(), vivo, pal, q, 0.031); dib.Acabar(); pega = $"{gu.Pegadas} pegadas, {gu.Sueltas} sueltas"; } for (int i = 0; i < 90; i++) Vivo();
                Mide($"repro_{d:00}_{Escritorio.Disenos[d]}", Vivo, 16, () => { for (int i = 0; i < 60; i++) Va(0, quieto); }); s.WriteLine("        " + pega); }
#endif
            for (int r = 0; r < Escritorio.Relojes.Length; r++) { int q = r; Mide($"reloj_{r}_{Escritorio.Relojes[r]}", () => { dib.Empezar(des, 1); es.Reloj(dib, new DateTime(2026, 12, 30, 21, 47, 13), pal, q); dib.Acabar(); }, 16); }
        }
        if (que == "letrero")
        {
            using var le = new Letrero(luz, dib); var l = Letra.Leer("[00:01.00]Baila conmigo bajo la luna\n[00:04.00]toda la noche hasta que amanezca\n[00:08.00]y si el mundo se detiene"); for (int k = 0; k < Letrero.Looks.Length; k++) { int q = k; le.Olvidar(); for (int i = 0; i < 30; i++) le.Mini(rtv, Letrero.An, Letrero.Al, 1, l, 5.0 + i * 0.03, q, pal, o); Mide($"letrero_{k:00}_{Letrero.Looks[k].Nombre}", () => le.Pintar(rtv, Letrero.An, Letrero.Al, 1, l, 5.9, q, pal, o, 0), 12); }
        }
        if (que == "otros")
        {
            using var fo = new Fondo(luz); using var cr = new Cristal(luz); using var mo = new Cristal.Molde(); var aj = new Ajustes { Fondo = 2 }; string papel = Path.Combine(dir, "papel.png"); por.Save(papel); cr.PapelRuta = papel; var c = Tema(); for (int i = 0; i < 120; i++) fo.Avanzar(1 / 60.0, c, aj); Mide("fondo_portada", () => fo.Pintar(rtv, W, H, 0.35f, o)); Mide("cristal_compone", () => cr.Componer(fo, true, 0.35f, o, 1));
            var m = cr.Moldear(mo, dib, Escritorio.An, Escritorio.Al, 1, "x", () => Escritorio.Molde(dib, 12)); Mide("cristal_tres", () => cr.Pintar(rtv, Escritorio.An, Escritorio.Al, 460, 257, W, H, m, 1, aj, o, pal[1], false)); Mide("papel", () => cr.Papel(rtv, W, H, 1));
        }
        return s.ToString();
    }
    /// Que archivos de los que acompanan a la app no usa nadie (siguiendo las referencias desde Aureola.dll).
    static string Piezas_()
    {
        string d = AppContext.BaseDirectory; var ya = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var pend = new Queue<string>(new[] { "Aureola", "System.Private.CoreLib", "System.Runtime" }); while (pend.Count > 0) { string n = pend.Dequeue(), f = Path.Combine(d, n + ".dll"); if (!ya.Add(n) || !File.Exists(f)) continue; using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(f)); if (!pe.HasMetadata) continue; var m = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe); foreach (var h in m.AssemblyReferences) pend.Enqueue(m.GetString(m.GetAssemblyReference(h).Name)); }
        return string.Join("\n", Directory.GetFiles(d, "*.dll").Where(f => !ya.Contains(Path.GetFileNameWithoutExtension(f))).OrderByDescending(f => new FileInfo(f).Length).Select(f => $"{new FileInfo(f).Length / 1024,7} KB {Path.GetFileName(f)}")) + "\n";
    }
    /// Con la pantalla al 125 y al 150 %: lo guardado y lo dibujado de nuevo tienen que salir iguales.
    static unsafe string Escala_(string dir)
    {
        var s = new StringWriter(); using var luz = new Luz(); using var dib = new Dibujo(luz.Dev); var ctx = luz.Ctx; using var tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, 1500, 750, 1, 1, BindFlags.RenderTarget)); using var lee = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, 1500, 750, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); using var sup = tex.QueryInterface<IDXGISurface>(); using var des = dib.Destino(sup); byte[] Lee() { ctx.CopyResource(lee, tex); var m = ctx.Map(lee, 0, MapMode.Read); var b = new byte[1500 * 750 * 4]; for (int y = 0; y < 750; y++) Marshal.Copy((nint)m.DataPointer + y * (int)m.RowPitch, b, y * 6000, 6000); ctx.Unmap(lee, 0); return b; }
        var can = Fotos.Cancion(0, HZ * 3, HZ); var o = new Oido(HZ); for (int f = 0; f < 280; f++) { o.Meter(can.AsSpan(f % 170 * 1600, 1600), 2); o.Analizar(); } var pal = Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#c03bff"); using var por = Fotos.PortadaPrueba(1); foreach (float e in new[] { 1.25f, 1.5f }) for (int d = 0; d < Escritorio.Disenos.Length; d++)
        {
            using var es = new Escritorio { Volumen = 0.7f, Fuente = ("spotify", "Spotify") }; using var gu = new Guardado(); var c = new Cancion { App = "Prueba", Titulo = "Luz de medianoche", Artista = "Los Inventados", Duracion = 200, Pos = 71, Sonando = false, Portada = por, Paleta = pal, Serie = 3 }; for (int i = 0; i < 160; i++) { dib.Empezar(des, e, true, gu); es.Reproductor(dib, c, o, pal, d, 0.03); dib.Acabar(); } var a = Lee(); int peg = gu.Pegadas; dib.Empezar(des, e); es.Reproductor(dib, c, o, pal, d, 0); dib.Acabar(); var b = Lee(); int mx = 0, n = 0; for (int i = 0; i < a.Length; i++) { int q = Math.Abs(a[i] - b[i]); mx = Math.Max(mx, q); if (q > 3) n++; } s.WriteLine($"{e} {Escritorio.Disenos[d]}: mayor {mx}, puntos con mas de 3: {n}, pegadas {peg}");
        }
        return s.ToString();
    }
    static void Sonido_(string dir, StringWriter s)
    {
        var can = Fotos.Cancion(0, HZ * 6, HZ); { var o9 = new Oido(HZ); var m9 = Sonidos.Ajustados.Skip(1).Select(x => { var m = new Mesa(); m.Poner(x.S); return m; }).ToArray(); for (int v = 0; v < 5; v++) { for (int i = 0; i < 300; i++) { o9.Meter(can.AsSpan(i * 800, 800), 2); o9.Analizar(); var t = can.AsSpan(i * 960, 960).ToArray(); foreach (var m in m9) m.Pasar(t, 960); } Thread.Sleep(160); } } /* que el compilador ya haya acabado de afinar, como en la app abierta */ var o = new Oido(HZ); using (var f = new BinaryWriter(File.Create(Path.Combine(dir, "oido.f32")))) { double ms = 1e9; int va = 0; for (int v = 0; v < 6; v++) { var sw = Stopwatch.StartNew(); for (int i = 0; i < 100; i++) { o.Meter(can.AsSpan(va * 800, 800), 2); va++; o.Analizar(); if (i % 5 == 0) { foreach (float x in o.Izq) f.Write(x); foreach (float x in o.Der) f.Write(x); f.Write(o.Bombo); f.Write(o.Platos); f.Write(o.Nivel); } } ms = Math.Min(ms, sw.Elapsed.TotalMilliseconds / 100); } s.WriteLine(string.Create(CultureInfo.InvariantCulture, $"oido: {ms * 1000:0.0} us por fila, {ms * 120:0.00} ms por segundo")); }
        foreach (var (no, a) in Sonidos.Ajustados.Skip(1)) { var m = new Mesa(); m.Poner(a); double ms = 1e9; using var f = new BinaryWriter(File.Create(Path.Combine(dir, "mesa_" + no.Replace(' ', '_') + ".f32"))); for (int v = 0; v < 6; v++) { var b = can.AsSpan(v * HZ * 2, HZ * 2).ToArray(); var sw = Stopwatch.StartNew(); for (int i = 0; i < b.Length; i += 960) { var t = b.AsSpan(i, 960).ToArray(); m.Pasar(t, 960); t.CopyTo(b, i); } ms = Math.Min(ms, sw.Elapsed.TotalMilliseconds); for (int i = 0; i < b.Length; i += 3) f.Write(b[i]); } s.WriteLine(string.Create(CultureInfo.InvariantCulture, $"mesa {no,-15} {ms,6:0.00} ms por segundo de musica")); }
    }
    /// Lo que cambia entre dos versiones: la mayor diferencia de un punto (0-255), la media, y cuantos puntos cambian de forma que se pueda llegar a ver.
    public static string Compara(string dir, string otra)
    {
        var s = new StringWriter(); foreach (var f in Directory.GetFiles(dir).Where(x => x.EndsWith(".bgra") || x.EndsWith(".f32")).OrderBy(x => x))
        {
            string g = Path.Combine(otra, Path.GetFileName(f)), n = Path.GetFileNameWithoutExtension(f); if (!File.Exists(g)) { s.WriteLine(n + ": no esta en la otra"); continue; } if (f.EndsWith(".f32")) { var a = MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(f)); var b = MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(g)); double mx = 0, su = 0; int k = Math.Min(a.Length, b.Length); for (int i = 0; i < k; i++) { double d = Math.Abs(a[i] - b[i]); mx = Math.Max(mx, d); su += d; } s.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{n,-28} mayor {mx:0.0000000} media {su / k:0.0000000}{(a.Length != b.Length ? " DISTINTO LARGO" : "")}")); continue; }
            byte[] L(string x) { using var z = new System.IO.Compression.DeflateStream(File.OpenRead(x), System.IO.Compression.CompressionMode.Decompress); var r = new byte[W * H * 4]; z.ReadExactly(r); return r; } var p = L(f); var q = L(g); int max = 0; long sum = 0, n2 = 0, n8 = 0; for (int i = 0; i < p.Length; i += 4) { int d = 0; for (int c = 0; c < 4; c++) d = Math.Max(d, Math.Abs(p[i + c] - q[i + c])); max = Math.Max(max, d); sum += d; if (d > 2) n2++; if (d > 8) n8++; } s.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{n,-28} mayor {max,3} media {sum / (W * (double)H):0.0000} | puntos con mas de 2: {n2}, con mas de 8: {n8}"));
        }
        return s.ToString();
    }
}
