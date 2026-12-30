using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

namespace Aureola;

/// Como se movio el sonido de la cancion de ahora (golpes y fuerza, sesenta veces por segundo). No guarda sonido: con esto un clip se mueve igual que se movio en pantalla.
public sealed class Memoria
{
    const int Fps = 60, Tope = Fps * 1200; readonly object k = new(); string de = ""; float[] b = new float[0], p, n; bool[] hay;
    public void Apuntar(string clave, double t, Oido o) { if (t < 0) return; int i = (int)(t * Fps); if (i >= Tope) return; lock (k) { if (de != clave || b.Length == 0) { de = clave; b = new float[Tope]; p = new float[Tope]; n = new float[Tope]; hay = new bool[Tope]; } for (int j = i; j < Math.Min(Tope, i + 3); j++) { b[j] = o.Bombo; p[j] = o.Platos; n[j] = o.Nivel; hay[j] = true; } } }
    /// Cuanto de ese trozo se ha oido ya, de 0 a 1.
    public float Cuanto(string clave, double a, double z) { lock (k) { if (de != clave || b.Length == 0) return 0; int i0 = Math.Max(0, (int)(a * Fps)), i1 = Math.Min(Tope, (int)(z * Fps)), s = 0; for (int i = i0; i < i1; i++) if (hay[i]) s++; return s / (float)Math.Max(1, i1 - i0); } }
    public float[][] Trozo(string clave, double a, double z) { lock (k) { if (de != clave || b.Length == 0) return null; int i0 = Math.Max(0, (int)(a * Fps)), n0 = Math.Min(Tope, (int)(z * Fps) + 2) - i0; if (n0 < 1) return null; return new[] { b.AsSpan(i0, n0).ToArray(), p.AsSpan(i0, n0).ToArray(), n.AsSpan(i0, n0).ToArray() }; } }
}

/// Hace un video corto con la letra en movimiento, listo para subir. Se dibuja aparte, sin estorbar a lo que se ve.
/// Lleva la cancion dentro. Si es un archivo tuyo, sale de el; si suena en otra app, se graba ese trozo mientras suena, como al grabar la pantalla del telefono. Solo el trozo del clip, que nunca pasa de minuto y medio.
public sealed class Clipes : IDisposable
{
    public sealed class Pedido { public Cancion C; public Letra L; public double De, A; public int W = 1080, H = 1920; public List<int> Fuera = new(); public bool Rotulo = true, Trad, Marca; public string Audio; /* tu archivo */ public bool Graba; /* se graba de la app que la toca */ public float[] Sonido; public Dueto Duo; public float[][] Memo; public string Sal; public int Fps = 60; }
    public static readonly (string Nombre, int W, int H)[] Formas = { ("Vertical", 1080, 1920), ("Cuadrado", 1080, 1080), ("Horizontal", 1920, 1080) };
    public static string Carpeta { get { string c = Path.GetFullPath(Path.Combine(Ajustes.Carpeta, "..", "clips")); try { Directory.CreateDirectory(c); return c; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Aureola"); Directory.CreateDirectory(c); return c; } } }
    public Musica Mus; public volatile float Va = -1; public volatile string Estado = "", Ultimo = ""; volatile bool corta; Thread hilo; public bool Haciendo => Va >= 0;
    public static string Nombre(Cancion c, string que, string ext) { string s = string.Join("", (c == null ? que : c.Artista + " - " + c.Titulo).Split(Path.GetInvalidFileNameChars())).Trim(); if (s.Length > 80) s = s[..80].Trim(); string f = Path.Combine(Carpeta, s + ext); for (int i = 2; File.Exists(f); i++) f = Path.Combine(Carpeta, s + " (" + i + ")" + ext); return f; }

    public void Hacer(Pedido p) { if (Haciendo) return; Va = 0; corta = false; Estado = Di("Preparando el clip…"); hilo = new Thread(() => { try { Correr(p).GetAwaiter().GetResult(); Ultimo = p.Sal; Estado = Dif($"Guardado: {Path.GetFileName(p.Sal)}"); Diario.Apuntar($"clip: {p.W}x{p.H}, {p.A - p.De:0.0} s, {new FileInfo(p.Sal).Length >> 20} MB"); } catch (OperationCanceledException) { Estado = Di("Clip cancelado."); Borrar(p.Sal); } catch (NoSale e) { Estado = e.Message; Diario.Apuntar("clip: " + e.Message); Borrar(p.Sal); } catch (Exception e) { Diario.Apuntar("clip", e); Estado = Di("No se pudo hacer el clip."); Borrar(p.Sal); } finally { Va = -1; } }) { IsBackground = true, Name = "clip", Priority = ThreadPriority.BelowNormal }; hilo.SetApartmentState(ApartmentState.MTA); hilo.Start(); }
    public void Cancelar() => corta = true; static void Borrar(string f) { try { File.Delete(f); } catch (IOException) { } }

    sealed class NoSale : Exception { public NoSale(string s) : base(s) { } }
    /// El trozo de la cancion, oido solo de la app que la toca: salta al principio del trozo, lo graba y vuelve a donde ibas. Con cada pedazo se apunta por donde dice ir la app, para que la letra y el sonido encajen.
    float[] Grabar(Pedido p)
    {
        Cancion Ya() => Mus.Actual is { } x && x.Clave == p.C.Clave ? x : null; var c = Ya() ?? throw new NoSale(Di("La canción ya cambió. Ponla otra vez.")); if (c.Duracion <= 0) throw new NoSale(Di("Esta app no dice por dónde va la canción, y así no se puede grabar.")); int pid = c.Pid > 0 ? c.Pid : SoloApp.Buscar(c.Proceso); if (pid == 0) throw new NoSale(Di("No encuentro la app que la está tocando."));
        double du = p.A - p.De, volver = c.Ahora, desde = Math.Max(0, p.De - 1.6); bool sonaba = c.Sonando, movida = false; const int Hz = 48000; var b = new float[(int)(Hz * 2 * (du + 22))]; int n = 0; bool ya = false, firme = false; var reloj = new System.Diagnostics.Stopwatch(); var marcas = new List<double>(); var k = new object(); void Duerme() { if (corta) throw new OperationCanceledException(); Thread.Sleep(25); }
        using var so = new SoloApp(pid, new Oido(Hz), () => { }); so.Oyente = s =>
        {
            lock (k) { if (!ya) return; if (n == 0) reloj.Restart(); int va = (int)(reloj.Elapsed.TotalSeconds * Hz) * 2; if (va - n > Hz / 5) n = Math.Min(va, b.Length); /* en un silencio Windows no manda nada: el hueco cuenta igual */ int q = Math.Min(s.Length, b.Length - n); if (q <= 0) return; s[..q].CopyTo(b.AsSpan(n)); n += q; if (firme && Ya() is { Sonando: true } z) marcas.Add(z.Ahora - n / 2 / (double)Hz); }
        };
        try
        {
            for (int i = 0; !so.Lista && i < 160; i++) { if (so.Fallo != null) break; Duerme(); } if (!so.Lista) throw new NoSale(Di("Este Windows no deja oír una sola app: hace falta Windows 10 2004 o más nuevo."));
            Estado = Di("Buscando el trozo…"); movida = true; void Salta() { lock (k) { n = 0; ya = true; } Mus.Mandar("ir", desde / c.Duracion); } Salta(); if (!sonaba) { Thread.Sleep(250); Mus.Mandar("pausa"); }
            int bien = 0; for (int i = 1; bien < 8; i++) { if (i > 360) throw new NoSale(Di("Esta app no deja saltar a ese trozo. Ponla tú un poco antes, o apaga «Con la canción».")); if (i % 110 == 0) Salta(); Duerme(); bien = Ya() is { Sonando: true } z && z.Ahora > desde - 0.5 && z.Ahora < desde + 3.4 ? bien + 1 : 0; }
            lock (k) firme = true; int parada = 0; for (var t0 = System.Diagnostics.Stopwatch.StartNew(); ;) { Duerme(); var z = Ya() ?? throw new NoSale(Di("La canción cambió mientras se grababa. Prueba otra vez.")); parada = z.Sonando ? 0 : parada + 1; if (parada > 80 || t0.Elapsed.TotalSeconds > du + 14) throw new NoSale(Di("La canción se paró mientras se grababa. Prueba otra vez.")); double va = z.Ahora - p.De; if (va > du + 0.25 || z.Ahora >= c.Duracion - 0.05) break; Va = (float)(Reparto * Math.Clamp(va / du, 0, 1)); Estado = Dif($"Grabando la canción: {Math.Max(0, (int)va)} de {du:0} s. No la toques"); }
        }
        finally { lock (k) ya = false; so.Oyente = null; if (movida && Ya() != null) { Mus.Mandar("ir", volver / c.Duracion); if (!sonaba && Ya()?.Sonando == true) Mus.Mandar("pausa"); } }
        if (marcas.Count < 10) Diario.Apuntar($"clip: {marcas.Count} marcas, {n / 2} muestras"); if (marcas.Count < 10) throw new NoSale(Di("No se oyó nada. ¿Está el volumen de la canción a cero?")); var or = marcas.OrderBy(x => x).ToList(); double de = or[or.Count / 2]; if (or[(int)(or.Count * 0.95)] - or[(int)(or.Count * 0.05)] > 0.5) throw new NoSale(Di("Se movió la canción mientras se grababa. Prueba otra vez."));
        int i0 = (int)Math.Round((p.De - de) * Hz), m = (int)(du * Hz); var y = new float[m * 2]; float pico = 0; for (int i = 0; i < m; i++) { int j = i0 + i; if (j < 0 || j * 2 + 1 >= n) continue; y[i * 2] = b[j * 2]; y[i * 2 + 1] = b[j * 2 + 1]; pico = Math.Max(pico, Math.Max(Math.Abs(y[i * 2]), Math.Abs(y[i * 2 + 1]))); } if (pico < 1e-7f) Diario.Apuntar($"clip: pico {pico:0.0000000}, {n / 2} muestras, empieza en {i0}"); if (pico < 1e-7f) throw new NoSale(Di("No se oyó nada. ¿Está el volumen de la canción a cero?"));
        float g = 0.89f / pico; /* al nivel de una cancion normal, este como este el volumen */ for (int i = 0; i < m; i++) { float q = g * Math.Min(1, Math.Min(i / 1440f, (m - 1 - i) / 16800f)); y[i * 2] *= q; y[i * 2 + 1] *= q; } Diario.Apuntar($"clip: grabados {du:0.0} s, pico {pico:0.0000}, encaje {or[(int)(or.Count * 0.95)] - or[(int)(or.Count * 0.05)]:0.000} s"); return y;
    }
    const float Reparto = 0.4f; /* que parte de la barra es grabar */

    /// Dibuja los cuadros de un clip, uno detras de otro.
    public sealed class Pincel : IDisposable
    {
        readonly Luz luz; readonly Dibujo d; readonly LetraViva v; readonly ID3D11Texture2D tex, copia; readonly ID3D11RenderTargetView rtv; readonly ID2D1Bitmap1 des; readonly Pedido p; readonly Oido o = new(48000); ID2D1Bitmap1 foto; public readonly float[] Audio; int oido;
        public Pincel(Pedido p)
        {
            this.p = p; luz = new Luz(); d = new Dibujo(luz.Dev); v = new LetraViva(luz, d) { Duo = p.Duo }; tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1, BindFlags.RenderTarget)); rtv = luz.Dev.CreateRenderTargetView(tex); using (var s = tex.QueryInterface<IDXGISurface>()) des = d.Destino(s); copia = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); if (p.C.Portada != null) foto = d.Subir(p.C.Portada);
            Audio = p.Audio != null ? Leer(p.Audio, p.De, p.A) : p.Sonido; for (int i = 0; i < 90; i++) { v.Pintar(rtv, p.W, p.H, p.C, p.L, p.De + (p.A - p.De) * (i % 30) / 30.0, p.C.Paleta ?? Paleta.Propia, o, p.Fuera); Thread.Sleep(i < 60 ? 15 : 25); } // las letras se preparan en segundo plano, y la portada grande llega por internet
        }
        static float[] Leer(string f, double de, double a)
        {
            using var r = new MediaFoundationReader(f, new MediaFoundationReader.MediaFoundationReaderSettings { RequestFloatOutput = true }); r.CurrentTime = TimeSpan.FromSeconds(Math.Max(0, de)); var s = r.ToSampleProvider(); int hz = s.WaveFormat.SampleRate, ch = s.WaveFormat.Channels, n = (int)((a - de) * hz); var x = new float[n * ch]; int va = 0, k; while (va < x.Length && (k = s.Read(x, va, Math.Min(x.Length - va, hz * ch))) > 0) va += k; var iz = new float[n]; var de_ = new float[n]; for (int i = 0; i < n; i++) { iz[i] = x[i * ch]; de_[i] = x[i * ch + Math.Min(1, ch - 1)]; }
            iz = Voz.Ritmo(iz, hz, 48000); de_ = Voz.Ritmo(de_, hz, 48000); var y = new float[iz.Length * 2]; int m = Math.Max(1, (int)(48000 * 0.35)); for (int i = 0; i < iz.Length; i++) { float g = Math.Min(1, Math.Min(i / 2400f, (iz.Length - 1 - i) / (float)m)); y[i * 2] = iz[i] * g; y[i * 2 + 1] = de_[i] * g; } return y;
        }
        /// El sonido llega al dibujo por donde se pueda: el del archivo, lo que se oyo en directo, o el pulso de las palabras.
        void Oir(double x, double dt)
        {
            if (Audio != null) { int ha = Math.Min(Audio.Length / 2, (int)(x * 48000)); if (ha > oido) { o.Meter(Audio.AsSpan(oido * 2, (ha - oido) * 2), 2); oido = ha; } for (double q = 0; q < dt; q += Oido.Paso) o.Analizar(); return; }
            int i = (int)(x * 60); if (p.Memo != null && i < p.Memo[0].Length && (p.Memo[2][i] > 0 || p.Memo[0][i] > 0)) { o.Bombo = p.Memo[0][i]; o.Platos = p.Memo[1][i]; o.Nivel = p.Memo[2][i]; return; } double t = p.De + x, ant = p.L?.Lineas.Where(l => l.T <= t).Select(l => l.T).DefaultIfEmpty(p.De).Last() ?? p.De, fase = (t - ant) % 0.5; o.Bombo = (float)(0.75 * Math.Exp(-fase / 0.13)); o.Platos = 0.2f; o.Nivel = 0.32f;
        }
        public void Cuadro(double x, double dt, Action<nint, int> usa)
        {
            Oir(x, dt); double t = p.De + x; v.Pintar(rtv, p.W, p.H, p.C, p.L, t, p.C.Paleta ?? Paleta.Propia, o, p.Fuera); Encima(x, t); luz.Ctx.CopyResource(copia, tex); var m = luz.Ctx.Map(copia, 0, MapMode.Read); try { usa(m.DataPointer, (int)m.RowPitch); } finally { luz.Ctx.Unmap(copia, 0); }
        }
        void Encima(double x, double t) { bool tr = p.Trad && p.L?.Trad != null; if (!p.Rotulo && !tr && !p.Marca) return; d.Empezar(des, 1, false); if (p.Marca) Marca(d, p.W, p.H, (float)Math.Min(1, x / 0.8)); if (p.Rotulo) Rotulo(d, foto, p.C, p.W, p.H, (float)Math.Min(1, x / 0.5)); if (tr) Subtitulo(d, p.L, t, p.W, p.H); d.Acabar(); }
        public void Dispose() { foto?.Dispose(); des.Dispose(); rtv.Dispose(); copia.Dispose(); tex.Dispose(); v.Dispose(); d.Dispose(); luz.Dispose(); }
    }
    /// «Hecho con Aureola», pequeno y donde no estorba. Se quita con un clic.
    public static void Marca(Dibujo d, int W, int H, float a) { float k = Math.Min(W, H) / 1080f; bool ve = H > W * 1.3f; string s = Di("Hecho con Aureola"); float tam = 25 * k, an = d.Ancho(s, tam, 600), al = 46 * k, w = an + 72 * k, x = ve ? 60 * k : W - w - 44 * k, y = ve ? 322 * k : 44 * k; d.Caja(x, y, w, al, al / 2, Color.Black, 0.34f * a); for (int i = 0; i < 30; i++) { var v = System.Numerics.Vector3.Lerp(Paleta.Propia[i * 5 / 30], Paleta.Propia[(i * 5 / 30 + 1) % 5], i * 5 / 30f % 1); d.Arco(x + 27 * k, y + al / 2, 9.5f * k, i * MathF.Tau / 30 - 0.02f, (i + 1) * MathF.Tau / 30 + 0.02f, Paleta.Rgb(v), a, 3.6f * k); } d.Texto(s, x + 48 * k, y, an + 20 * k, al, tam, 600, 0, Color.White, 0.92f * a); }
    /// Portada, titulo y artista. En vertical va arriba: abajo y a la derecha las redes ponen sus botones.
    public static void Rotulo(Dibujo d, ID2D1Bitmap1 foto, Cancion c, int W, int H, float a) { float k = Math.Min(W, H) / 1080f, y = H > W * 1.3f ? 190 * k : H - 170 * k, x = 60 * k, l = 104 * k; a = a * a * (3 - 2 * a); x -= (1 - a) * 40 * k; if (foto != null) { d.Caja(x - 3 * k, y - 1 * k, l + 6 * k, l + 8 * k, 20 * k, Color.Black, 0.28f * a); d.Foto(foto, x, y, l, l, 18 * k, a); x += l + 24 * k; } float w = W - x - 60 * k; d.Texto(c.Titulo, x, y + 6 * k, w, 52 * k, 38 * k, 750, 0, Color.White, a, 0.75f); d.Texto(c.Artista, x, y + 54 * k, w, 40 * k, 27 * k, 550, 0, Color.White, 0.85f * a, 0.75f); }
    /// La traduccion de la linea que se canta, abajo y en pequeno. Vale para las escenas de la pantalla y para los clips.
    public static void Subtitulo(Dibujo d, Letra l, double t, int W, int H)
    {
        int i = l.Indice(t); if (i < 0 || l.Trad == null || i >= l.Trad.Length || l.Trad[i] == "") return; double fin = l.Lineas[i].T + l.Canta(i) + 1.6; float a = (float)Math.Clamp(Math.Min((t - l.Lineas[i].T + 0.1) / 0.25, (fin - t) / 0.4), 0, 1); if (a <= 0) return; float k = Math.Min(W, H) / 1080f, tam = (H > W ? 40 : 36) * k, max = W - 160 * k; string s = l.Trad[i]; float an = d.Ancho(s, tam, 600); var fs = new List<string> { s }; if (an > max) { var w = s.Split(' '); int c = Enumerable.Range(1, Math.Max(1, w.Length - 1)).OrderBy(q => Math.Abs(string.Join(" ", w.Take(q)).Length - s.Length / 2)).First(); fs = new() { string.Join(" ", w.Take(c)), string.Join(" ", w.Skip(c)) }; an = fs.Max(q => d.Ancho(q, tam, 600)); if (an > max) tam *= max / an; }
        float y = (H > W * 1.3f ? H * 0.74f : H * 0.905f) - fs.Count * tam * 1.3f / 2; an = fs.Max(q => d.Ancho(q, tam, 600)); d.Caja((W - an) / 2 - 26 * k, y - 10 * k, an + 52 * k, fs.Count * tam * 1.3f + 20 * k, 20 * k, Color.Black, 0.52f * a); foreach (var q in fs) { d.Texto(q, 0, y, W, tam * 1.3f, tam, 600, 1, Color.White, 0.95f * a, 1f); y += tam * 1.3f; }
    }

    async Task Correr(Pedido p)
    {
        float ini = 0; if (p.Audio == null && p.Graba) { p.Sonido = Grabar(p); ini = Reparto; Va = ini; Estado = Di("Preparando el clip…"); } using var pin = new Pincel(p); int n = (int)Math.Round((p.A - p.De) * p.Fps), va = 0; long son = 0; var k = new object(); Exception mal = null; var paso = TimeSpan.FromSeconds(1.0 / p.Fps);
        var vp = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)p.W, (uint)p.H); vp.FrameRate.Numerator = (uint)p.Fps; vp.FrameRate.Denominator = 1; vp.PixelAspectRatio.Numerator = vp.PixelAspectRatio.Denominator = 1; var dv = new VideoStreamDescriptor(vp); AudioStreamDescriptor da = pin.Audio == null ? null : new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(48000, 2, 16)); var mss = da == null ? new MediaStreamSource(dv) : new MediaStreamSource(dv, da); mss.BufferTime = TimeSpan.Zero; mss.Duration = TimeSpan.FromSeconds(n / (double)p.Fps); mss.CanSeek = false;
        mss.Starting += (_, a) => a.Request.SetActualStartPosition(TimeSpan.Zero); mss.SampleRequested += (_, a) =>
        {
            lock (k) try
            {
                if (corta || mal != null) { a.Request.Sample = null; return; } if (a.Request.StreamDescriptor is AudioStreamDescriptor)
                { int q = (int)Math.Min(4800, pin.Audio.Length / 2 - son); if (q <= 0) { a.Request.Sample = null; return; } var b = new byte[q * 4]; for (int i = 0; i < q * 2; i++) { short s = (short)Math.Clamp(pin.Audio[son * 2 + i] * 32767, -32768, 32767); b[i * 2] = (byte)s; b[i * 2 + 1] = (byte)(s >> 8); } var m = MediaStreamSample.CreateFromBuffer(b.AsBuffer(), TimeSpan.FromSeconds(son / 48000.0)); m.Duration = TimeSpan.FromSeconds(q / 48000.0); son += q; a.Request.Sample = m; return; }
                if (va >= n) { a.Request.Sample = null; return; } var f = new byte[p.W * 4 * p.H]; pin.Cuadro(va / (double)p.Fps, 1.0 / p.Fps, (de, fila) => { for (int y = 0; y < p.H; y++) System.Runtime.InteropServices.Marshal.Copy(de + y * fila, f, (AlReves ? p.H - 1 - y : y) * p.W * 4, p.W * 4); }); var z = MediaStreamSample.CreateFromBuffer(f.AsBuffer(), TimeSpan.FromSeconds(va / (double)p.Fps)); z.Duration = paso; z.KeyFrame = true; a.Request.Sample = z; va++; Va = ini + (1 - ini) * va / n; Estado = Dif($"Haciendo el clip: {va * 100 / n} %");
            }
            catch (Exception e) { mal = e; a.Request.Sample = null; }
        };
        var pr = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); pr.Video.Width = (uint)p.W; pr.Video.Height = (uint)p.H; pr.Video.Bitrate = (uint)(p.W * (long)p.H * p.Fps * 0.13); pr.Video.FrameRate.Numerator = (uint)p.Fps; pr.Video.FrameRate.Denominator = 1; pr.Video.PixelAspectRatio.Numerator = pr.Video.PixelAspectRatio.Denominator = 1; if (da == null) pr.Audio = null; else pr.Audio = AudioEncodingProperties.CreateAac(48000, 2, 192000);
        using (var fs = File.Create(p.Sal)) using (var ra = fs.AsRandomAccessStream()) { var tr = new MediaTranscoder { HardwareAccelerationEnabled = true }; var q = await tr.PrepareMediaStreamSourceTranscodeAsync(mss, ra, pr); if (!q.CanTranscode) throw new Exception("Windows no puede crear el video: " + q.FailureReason); await q.TranscodeAsync(); await ra.FlushAsync(); } if (mal != null) throw mal; if (corta) throw new OperationCanceledException(); if (va < n) throw new Exception($"solo salieron {va} de {n} cuadros");
    }
    const bool AlReves = true; /* Windows espera la fila de abajo primero */ public void Dispose() { corta = true; hilo?.Join(3000); }
}
