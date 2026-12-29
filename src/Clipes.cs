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
/// Con tus archivos lleva su sonido. Con una plataforma sale mudo, y el sonido oficial se le pone en la red social: asi no se copia musica de nadie.
public sealed class Clipes : IDisposable
{
    public sealed class Pedido { public Cancion C; public Letra L; public double De, A; public int W = 1080, H = 1920; public List<int> Fuera = new(); public bool Rotulo = true, Trad; public string Audio; public Dueto Duo; public float[][] Memo; public string Sal; public int Fps = 60; }
    public static readonly (string Nombre, int W, int H)[] Formas = { ("Vertical", 1080, 1920), ("Cuadrado", 1080, 1080), ("Horizontal", 1920, 1080) };
    public static string Carpeta { get { string c = Path.GetFullPath(Path.Combine(Ajustes.Carpeta, "..", "clips")); try { Directory.CreateDirectory(c); return c; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Aureola"); Directory.CreateDirectory(c); return c; } } }
    public volatile float Va = -1; public volatile string Estado = "", Ultimo = ""; volatile bool corta; Thread hilo; public bool Haciendo => Va >= 0;
    public static string Nombre(Cancion c, string que, string ext) { string s = string.Join("", (c == null ? que : c.Artista + " - " + c.Titulo).Split(Path.GetInvalidFileNameChars())).Trim(); if (s.Length > 80) s = s[..80].Trim(); string f = Path.Combine(Carpeta, s + ext); for (int i = 2; File.Exists(f); i++) f = Path.Combine(Carpeta, s + " (" + i + ")" + ext); return f; }

    public void Hacer(Pedido p) { if (Haciendo) return; Va = 0; corta = false; Estado = Di("Preparando el clip…"); hilo = new Thread(() => { try { Correr(p).GetAwaiter().GetResult(); Ultimo = p.Sal; Estado = Dif($"Guardado: {Path.GetFileName(p.Sal)}"); Diario.Apuntar($"clip: {p.W}x{p.H}, {p.A - p.De:0.0} s, {new FileInfo(p.Sal).Length >> 20} MB"); } catch (OperationCanceledException) { Estado = Di("Clip cancelado."); Borrar(p.Sal); } catch (Exception e) { Diario.Apuntar("clip", e); Estado = Di("No se pudo hacer el clip."); Borrar(p.Sal); } finally { Va = -1; } }) { IsBackground = true, Name = "clip", Priority = ThreadPriority.BelowNormal }; hilo.SetApartmentState(ApartmentState.MTA); hilo.Start(); }
    public void Cancelar() => corta = true; static void Borrar(string f) { try { File.Delete(f); } catch (IOException) { } }

    /// Dibuja los cuadros de un clip, uno detras de otro.
    public sealed class Pincel : IDisposable
    {
        readonly Luz luz; readonly Dibujo d; readonly LetraViva v; readonly ID3D11Texture2D tex, copia; readonly ID3D11RenderTargetView rtv; readonly ID2D1Bitmap1 des; readonly Pedido p; readonly Oido o = new(48000); ID2D1Bitmap1 foto; public readonly float[] Audio; int oido;
        public Pincel(Pedido p)
        {
            this.p = p; luz = new Luz(); d = new Dibujo(luz.Dev); v = new LetraViva(luz, d) { Duo = p.Duo }; tex = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1, BindFlags.RenderTarget)); rtv = luz.Dev.CreateRenderTargetView(tex); using (var s = tex.QueryInterface<IDXGISurface>()) des = d.Destino(s); copia = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); if (p.C.Portada != null) foto = d.Subir(p.C.Portada);
            if (p.Audio != null) Audio = Leer(p.Audio, p.De, p.A); for (int i = 0; i < 90; i++) { v.Pintar(rtv, p.W, p.H, p.C, p.L, p.De + (p.A - p.De) * (i % 30) / 30.0, p.C.Paleta ?? Paleta.Propia, o, p.Fuera); Thread.Sleep(i < 60 ? 15 : 25); } // las letras se preparan en segundo plano, y la portada grande llega por internet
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
        void Encima(double x, double t) { bool tr = p.Trad && p.L?.Trad != null; if (!p.Rotulo && !tr) return; d.Empezar(des, 1, false); if (p.Rotulo) Rotulo(d, foto, p.C, p.W, p.H, (float)Math.Min(1, x / 0.5)); if (tr) Subtitulo(d, p.L, t, p.W, p.H); d.Acabar(); }
        public void Dispose() { foto?.Dispose(); des.Dispose(); rtv.Dispose(); copia.Dispose(); tex.Dispose(); v.Dispose(); d.Dispose(); luz.Dispose(); }
    }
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
        using var pin = new Pincel(p); int n = (int)Math.Round((p.A - p.De) * p.Fps), va = 0; long son = 0; var k = new object(); Exception mal = null; var paso = TimeSpan.FromSeconds(1.0 / p.Fps);
        var vp = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)p.W, (uint)p.H); vp.FrameRate.Numerator = (uint)p.Fps; vp.FrameRate.Denominator = 1; vp.PixelAspectRatio.Numerator = vp.PixelAspectRatio.Denominator = 1; var dv = new VideoStreamDescriptor(vp); AudioStreamDescriptor da = pin.Audio == null ? null : new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(48000, 2, 16)); var mss = da == null ? new MediaStreamSource(dv) : new MediaStreamSource(dv, da); mss.BufferTime = TimeSpan.Zero; mss.Duration = TimeSpan.FromSeconds(n / (double)p.Fps); mss.CanSeek = false;
        mss.Starting += (_, a) => a.Request.SetActualStartPosition(TimeSpan.Zero); mss.SampleRequested += (_, a) =>
        {
            lock (k) try
            {
                if (corta || mal != null) { a.Request.Sample = null; return; } if (a.Request.StreamDescriptor is AudioStreamDescriptor)
                { int q = (int)Math.Min(4800, pin.Audio.Length / 2 - son); if (q <= 0) { a.Request.Sample = null; return; } var b = new byte[q * 4]; for (int i = 0; i < q * 2; i++) { short s = (short)Math.Clamp(pin.Audio[son * 2 + i] * 32767, -32768, 32767); b[i * 2] = (byte)s; b[i * 2 + 1] = (byte)(s >> 8); } var m = MediaStreamSample.CreateFromBuffer(b.AsBuffer(), TimeSpan.FromSeconds(son / 48000.0)); m.Duration = TimeSpan.FromSeconds(q / 48000.0); son += q; a.Request.Sample = m; return; }
                if (va >= n) { a.Request.Sample = null; return; } var f = new byte[p.W * 4 * p.H]; pin.Cuadro(va / (double)p.Fps, 1.0 / p.Fps, (de, fila) => { for (int y = 0; y < p.H; y++) System.Runtime.InteropServices.Marshal.Copy(de + y * fila, f, (AlReves ? p.H - 1 - y : y) * p.W * 4, p.W * 4); }); var z = MediaStreamSample.CreateFromBuffer(f.AsBuffer(), TimeSpan.FromSeconds(va / (double)p.Fps)); z.Duration = paso; z.KeyFrame = true; a.Request.Sample = z; va++; Va = va / (float)n; Estado = Dif($"Haciendo el clip: {va * 100 / n} %");
            }
            catch (Exception e) { mal = e; a.Request.Sample = null; }
        };
        var pr = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); pr.Video.Width = (uint)p.W; pr.Video.Height = (uint)p.H; pr.Video.Bitrate = (uint)(p.W * (long)p.H * p.Fps * 0.13); pr.Video.FrameRate.Numerator = (uint)p.Fps; pr.Video.FrameRate.Denominator = 1; pr.Video.PixelAspectRatio.Numerator = pr.Video.PixelAspectRatio.Denominator = 1; if (da == null) pr.Audio = null; else pr.Audio = AudioEncodingProperties.CreateAac(48000, 2, 192000);
        using (var fs = File.Create(p.Sal)) using (var ra = fs.AsRandomAccessStream()) { var tr = new MediaTranscoder { HardwareAccelerationEnabled = true }; var q = await tr.PrepareMediaStreamSourceTranscodeAsync(mss, ra, pr); if (!q.CanTranscode) throw new Exception("Windows no puede crear el video: " + q.FailureReason); await q.TranscodeAsync(); await ra.FlushAsync(); } if (mal != null) throw mal; if (corta) throw new OperationCanceledException(); if (va < n) throw new Exception($"solo salieron {va} de {n} cuadros");
    }
    const bool AlReves = true; /* Windows espera la fila de abajo primero */ public void Dispose() { corta = true; hilo?.Join(3000); }
}
