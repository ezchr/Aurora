using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Aureola;

/// Una cancion de la biblioteca. Id = ruta en el disco, o direccion del avance de 30 s, o "oida:" si solo se escucho en otra app.
public sealed class Pista
{
    public string Id { get; set; } = ""; public string Titulo { get; set; } = ""; public string Artista { get; set; } = ""; public string Album { get; set; } = ""; public double Dur { get; set; } public string Foto { get; set; } = ""; public DateTime Cuando { get; set; } public int Veces { get; set; } public string App { get; set; } = ""; public string Sp { get; set; } = ""; /* su identificador en Spotify, si ya se sabe */
    public bool EsLocal => Id.Length > 2 && Id[1] == ':'; public bool EsYt => Id.StartsWith("yt:") || Id.StartsWith("sp:"); /* de una plataforma */ public bool Suena => EsLocal || Id.StartsWith("http"); public string Clave => Artista + "\n" + Titulo;
}
/// De = la lista de Spotify de la que se copio (playlist/ID). Tocada = despues de copiarla se le cambio algo, y ya no es igual.
public sealed class Lista { public string Nombre { get; set; } = ""; public List<Pista> P { get; set; } = new(); public string De { get; set; } = ""; public string Foto { get; set; } = ""; public string Autor { get; set; } = ""; public DateTime Copiada { get; set; } public bool Tocada { get; set; } }

/// Tu musica: carpetas, listas, me gusta, lo escuchado, y la busqueda. Todo queda en datos\biblioteca.json.
public sealed class Biblioteca
{
    public sealed class Todo { public List<string> Carpetas { get; set; } = new(); public List<Pista> Local { get; set; } = new(); public List<Pista> Gustan { get; set; } = new(); public List<Pista> Oidas { get; set; } = new(); public List<Lista> Listas { get; set; } = new(); public List<Pista> Apartadas { get; set; } = new(); /* lo que se colo sin ser musica */ public int Repaso { get; set; } }
    public readonly object K = new(); public Todo T = new(); readonly Timer guarda; static string Ruta => Path.Combine(Ajustes.Carpeta, "biblioteca.json"); public volatile string Estado = ""; public volatile int Version; string oyendo; double cuenta;
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(9) }; static readonly string[] Ext = { ".mp3", ".m4a", ".flac", ".wav", ".wma", ".aac" };
    public Biblioteca() { try { T = JsonSerializer.Deserialize(File.ReadAllText(Ruta), Hecho.Default.BibliotecaTodo) ?? new(); } catch (FileNotFoundException) { } catch (DirectoryNotFoundException) { } catch (Exception e) { Diario.Apuntar("biblioteca", e); try { File.Copy(Ruta, Ruta + ".danada", true); } catch { } } guarda = new Timer(_ => Guardar()); T.Apartadas ??= new(); if (T.Repaso < 1) { T.Repaso = 1; var fu = T.Oidas.Where(p => Filtro.EsNavegador(p.App) && p.Sp == "" && string.IsNullOrEmpty(p.Album)).ToList(); if (fu.Count > 0) { T.Apartadas.AddRange(fu); T.Oidas.RemoveAll(fu.Contains); Diario.Apuntar($"escuchado: {fu.Count} apartadas, no eran de una app de música"); } Cambio(); } }
    /// Lo apartado vuelve a su sitio.
    public void Devolver() { lock (K) { T.Oidas = T.Oidas.Concat(T.Apartadas).OrderByDescending(p => p.Cuando).ToList(); T.Apartadas.Clear(); } Cambio(); }
    public void Olvidar(Pista p) { lock (K) { T.Oidas.Remove(p); } Cambio(); }
    public void Cambio() { Version++; guarda.Change(700, Timeout.Infinite); }
    public void Guardar() { try { string s; lock (K) s = JsonSerializer.Serialize(T, Hecho.Default.BibliotecaTodo); Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta + ".nueva", s); File.Move(Ruta + ".nueva", Ruta, true); } catch (Exception e) { Diario.Apuntar("biblioteca", e); } }

    public void Carpeta(string dir) { lock (K) if (!T.Carpetas.Contains(dir, StringComparer.OrdinalIgnoreCase)) T.Carpetas.Add(dir); Cambio(); Task.Run(Explorar); }
    public void Explorar()
    {
        string[] cs; Dictionary<string, Pista> ya; lock (K) { cs = T.Carpetas.ToArray(); ya = T.Local.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase); }
        var res = new List<Pista>(); int n = 0; var op = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var f in cs.Where(Directory.Exists).SelectMany(c => Directory.EnumerateFiles(c, "*", op)).Where(f => Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Distinct(StringComparer.OrdinalIgnoreCase))
        { if (++n % 25 == 0) Estado = Dif($"Leyendo canciones… {n}"); res.Add(ya.TryGetValue(f, out var p) ? p : LeerPista(f)); }
        lock (K) T.Local = res.OrderBy(p => p.Artista, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Album).ThenBy(p => p.Titulo).ToList(); Estado = ""; Cambio();
    }
    public static Pista LeerPista(string f)
    {
        var (t, a, _) = Musica.Limpiar(Path.GetFileNameWithoutExtension(f), ""); var p = new Pista { Id = f, Titulo = t, Artista = a, Foto = f, Cuando = DateTime.Now };
        try { using var g = TagLib.File.Create(f); if (!string.IsNullOrWhiteSpace(g.Tag.Title)) p.Titulo = g.Tag.Title; if (!string.IsNullOrWhiteSpace(g.Tag.FirstPerformer)) p.Artista = g.Tag.JoinedPerformers; p.Album = g.Tag.Album ?? ""; p.Dur = g.Properties.Duration.TotalSeconds; if (g.Tag.Pictures.Length == 0) p.Foto = ""; } catch { p.Foto = ""; } return p; // sin etiquetas: vale el nombre del archivo
    }
    /// Portada de una pista: la de dentro del archivo o la del catalogo.
    public static async Task<Bitmap> Portada(string foto, int lado)
    {
        if (string.IsNullOrEmpty(foto)) return null; try { byte[] b; if (foto.StartsWith("http")) b = await web.GetByteArrayAsync(foto); else if (foto.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) b = await File.ReadAllBytesAsync(foto); else { using var g = TagLib.File.Create(foto); if (g.Tag.Pictures.Length == 0) return null; b = g.Tag.Pictures[0].Data.Data; } using var ms = new MemoryStream(b); using var i = new Bitmap(ms); int m = Math.Min(i.Width, i.Height); var r = new Bitmap(lado, lado); using (var g = Graphics.FromImage(r)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, new Rectangle(0, 0, lado, lado), new Rectangle((i.Width - m) / 2, (i.Height - m) / 2, m, m), GraphicsUnit.Pixel); } return r; } /* las de video vienen apaisadas: se toma el centro */ catch { return null; }
    }

    public List<Pista> Locales(string q) { string k = Clip.Llano(q); if (k == "") return new(); lock (K) return T.Local.Where(p => Clip.Llano(p.Titulo + p.Artista + p.Album).Contains(k)).Take(40).ToList(); }
    public async Task<List<Pista>> Buscar(string q, bool artista = false)
    {
        var r = Locales(q); try { r.AddRange(await EnApple(q, artista)); } catch (Exception e) { Diario.Apuntar("buscar", e); if (r.Count == 0) Estado = Di("No se pudo buscar en internet. Revisa la conexión."); } return r;
    }
    /// El catalogo publico de Apple, en el pais que tenga puesto cada Windows.
    public static async Task<List<Pista>> EnApple(string q, bool artista = false)
    {
            string dir = $"https://itunes.apple.com/search?entity=song&limit=40{(artista ? "&attribute=artistTerm" : "")}&term={Uri.EscapeDataString(q)}"; using var re = await web.GetAsync(dir + "&country=" + Clip.Pais); var j = JsonDocument.Parse(re.IsSuccessStatusCode ? await re.Content.ReadAsStringAsync() : await web.GetStringAsync(dir)).RootElement.GetProperty("results"); string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
            return j.EnumerateArray().Where(e => S(e, "previewUrl") != "").Select(e => new Pista { Id = S(e, "previewUrl"), Titulo = S(e, "trackName"), Artista = S(e, "artistName"), Album = S(e, "collectionName"), Dur = e.TryGetProperty("trackTimeMillis", out var ms) ? ms.GetDouble() / 1000 : 0, Foto = S(e, "artworkUrl100").Replace("100x100", "300x300") }).DistinctBy(p => Clip.Llano(p.Clave)).ToList();
    }

    public bool Gusta(Cancion c) { if (c == null) return false; string k = Clip.Llano(c.Clave); lock (K) return T.Gustan.Any(p => Clip.Llano(p.Clave) == k); }
    public void Gustar(Pista p) { string k = Clip.Llano(p.Clave); lock (K) { int i = T.Gustan.FindIndex(x => Clip.Llano(x.Clave) == k); if (i >= 0) T.Gustan.RemoveAt(i); else T.Gustan.Insert(0, Copia(p)); } Cambio(); }
    public Func<Cancion, string> EnSpotify = _ => ""; /* el identificador de la que suena, cuando suena en la pagina de Spotify */
    public Pista De(Cancion c) { string k = Clip.Llano(c.Clave); lock (K) return T.Local.Concat(T.Gustan).FirstOrDefault(p => p.EsLocal && Clip.Llano(p.Clave) == k) ?? new Pista { Id = "oida:" + k, Sp = EnSpotify(c), Titulo = c.Titulo, Artista = c.Artista, Dur = c.Duracion, App = c.App, Foto = c.Foto ?? "", Cuando = DateTime.Now }; }
    static Pista Copia(Pista p) => new() { Id = p.Id, Titulo = p.Titulo, Artista = p.Artista, Album = p.Album, Dur = p.Dur, Foto = p.Foto, App = p.App, Sp = p.Sp, Cuando = DateTime.Now };
    public static bool Esta(Lista l, Pista p) { string k = Clip.Llano(p.Clave); return l.P.Any(x => x.Id == p.Id || k != "" && Clip.Llano(x.Clave) == k); }
    /// Falso si ya estaba.
    public bool Agregar(Lista l, Pista p) { lock (K) { if (Esta(l, p)) return false; l.P.Add(Copia(p)); l.Tocada = l.De != ""; } Cambio(); return true; }
    public void Quitar(Lista l, Pista p) { lock (K) { int i = l.P.IndexOf(p); if (i < 0) i = l.P.FindIndex(x => x.Id == p.Id); if (i < 0) return; l.P.RemoveAt(i); l.Tocada = l.De != ""; } Cambio(); }
    /// Una lista con ese nombre, o la que ya habia.
    public Lista Nueva(string nombre) { nombre = nombre.Trim(); Lista l; lock (K) { l = T.Listas.FirstOrDefault(x => string.Equals(x.Nombre, nombre, StringComparison.CurrentCultureIgnoreCase)); if (l == null) T.Listas.Add(l = new Lista { Nombre = nombre }); } Cambio(); return l; }
    /// La copia de una lista de Spotify: mismo nombre, misma portada, mismas canciones y en el mismo orden. Si ya se habia copiado, se pone al dia.
    public Lista Copiar(string de, SpotifyWeb.Leida x)
    {
        Lista l; lock (K)
        {
            l = T.Listas.FirstOrDefault(q => q.De == de); if (l == null) { string n = x.Nombre == "" ? Di("Lista de Spotify") : x.Nombre, m = n; for (int i = 2; T.Listas.Any(q => q.Nombre == m); i++) m = n + " (" + i + ")"; T.Listas.Add(l = new Lista { Nombre = m, De = de }); }
            l.P = x.P.ToList(); l.Foto = x.Foto; l.Autor = x.De; l.Copiada = DateTime.Now; l.Tocada = false;
        }
        Cambio(); return l;
    }

    /// Cuenta como escuchada tras 20 s de sonar de verdad.
    public void Oir(Cancion c, double dt)
    {
        if (c == null || !c.Sonando || c.Artista == "") return; if (oyendo != c.Clave) { oyendo = c.Clave; cuenta = 0; } if (cuenta < 0) return; cuenta += dt; if (cuenta < 20) return; cuenta = -1; var p = De(c); string k = Clip.Llano(p.Clave);
        lock (K) { var x = T.Oidas.FirstOrDefault(o => Clip.Llano(o.Clave) == k); if (x != null) { T.Oidas.Remove(x); if (string.IsNullOrEmpty(x.Foto)) x.Foto = p.Foto; if (x.Sp == "") x.Sp = p.Sp; } else x = Copia(p); x.Veces++; x.Cuando = DateTime.Now; T.Oidas.Insert(0, x); if (T.Oidas.Count > 500) T.Oidas.RemoveRange(500, T.Oidas.Count - 500); } Cambio();
    }
}

/// El reproductor propio: archivos y avances, con la mesa de efectos dentro y velocidad de verdad. Windows lo ve como a cualquier otro.
public sealed class Propio : IDisposable
{
    sealed class Hilo : ISampleProvider
    {
        public readonly Propio P; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2); public Hilo(Propio p) => P = p; float[] mio = new float[9600];
        public int Read(float[] b, int o, int n) { if (mio.Length < n) mio = new float[n]; bool toca = P.Sonando; int k = P.Leer(mio, n); Array.Clear(mio, k, n - k); if (P.Voz is { } vo) { if (toca || P.Sonando) vo.Pasar(mio, n); } P.Mesa.Pasar(mio, n); float v = P.vol * P.Volumen; for (int i = 0; i < n; i++) { b[o + i] = mio[i] * v; } P.Oido.Meter(mio.AsSpan(0, n), 2); return n; }
    }
    static readonly bool Callada = Environment.GetEnvironmentVariable("AUREOLA_CALLADA") == "1"; public volatile float Volumen = 1; public volatile SinVoz Voz; public readonly Mesa Mesa = new(); public readonly Oido Oido = new(48000); readonly object k = new(); MediaFoundationReader arch; ISampleProvider ent; float[] buf = new float[8192]; int bn, ch; double bp, paso; WasapiOut sal; volatile bool acabo; float vol = 1; MediaPlayer mp; SystemMediaTransportControls st; /* crearlo tarda: se hace al tocar la primera cancion */ readonly Timer reloj; int quieto; readonly object ks = new();
    public List<Pista> Cola = new(); public int Va = -1; public bool Azar; public int Repite; public float Velocidad = 1; public bool Sonando { get; private set; } public string Fallo; int cargas; readonly bool muda; Pista alAzar; readonly List<Pista> pasadas = new(); /* con azar: la que tocara, ya elegida, y el camino de vuelta */
    public Pista Ahora { get { lock (k) return Va >= 0 && Va < Cola.Count ? Cola[Va] : null; } }

    public Propio(bool muda = false)
    {
        this.muda = muda; if (muda) vol = 0;
        reloj = new Timer(_ => { if (acabo) { acabo = false; if (Repite == 2) Cargar(Va); else Mover(1, true); } else if (Sonando) { Tiempo(); quieto = 0; } else if (++quieto == 32) lock (ks) { if (!Sonando && sal is { PlaybackState: PlaybackState.Playing }) sal.Stop(); } /* ocho segundos en pausa: la salida de sonido descansa, y el PC puede dormirse */ }, null, 250, 250);
    }

    void Presentarse()
    {
        if (st != null) return; var m = new MediaPlayer(); m.CommandManager.IsEnabled = false; var s = m.SystemMediaTransportControls; s.IsPlayEnabled = s.IsPauseEnabled = s.IsNextEnabled = s.IsPreviousEnabled = true; s.IsEnabled = false;
        s.ButtonPressed += (_, a) => { switch (a.Button) { case SystemMediaTransportControlsButton.Play: Seguir(true); break; case SystemMediaTransportControlsButton.Pause: Seguir(false); break; case SystemMediaTransportControlsButton.Next: Mover(1); break; case SystemMediaTransportControlsButton.Previous: Mover(-1); break; } };
        s.PlaybackPositionChangeRequested += (_, a) => Ir(a.RequestedPlaybackPosition.TotalSeconds); mp = m; st = s;
    }

    int Leer(float[] d, int n)
    {
        lock (k)
        {
            if (ent == null || !Sonando) return 0; int i = 0; double pa = paso * Velocidad;
            while (i + 1 < n)
            {
                while (bp + 2 >= bn) { int que = bn - (int)bp; if (que < 0) que = 0; if (que > 0) Array.Copy(buf, (int)bp * ch, buf, 0, que * ch); bp -= (int)bp; bn = que; int r = ent.Read(buf, bn * ch, buf.Length - bn * ch) / ch; if (r <= 0) { acabo = true; Sonando = false; return i; } bn += r; }
                int p = (int)bp; float f = (float)(bp - p); for (int c = 0; c < 2; c++) { int q = Math.Min(c, ch - 1); float a = buf[p * ch + q], b = buf[(p + 1) * ch + q]; d[i++] = a + (b - a) * f; } bp += pa;
            }
            return i;
        }
    }
    public void Tocar(IEnumerable<Pista> cola, Pista cual) { lock (k) { Cola = cola.Where(p => p.Suena).ToList(); } int i = Cola.FindIndex(p => p.Id == cual.Id); alAzar = null; pasadas.Clear(); if (i >= 0) Cargar(i); }
    public void Luego(Pista p) { lock (k) { Cola.Insert(Math.Clamp(Va + 1, 0, Cola.Count), p); alAzar = p; } if (Ahora == null) Cargar(0); }
    void Cargar(int i) { int yo = Interlocked.Increment(ref cargas); Task.Run(() => { try { Abrir(i, yo); } catch (Exception e) { Fallo = e.Message; Diario.Apuntar("tocar", e); if (yo == cargas && Cola.Count > 1 && i + 1 < Cola.Count) Cargar(i + 1); } }); }
    void Abrir(int i, int yo)
    {
        Pista p; lock (k) { if (i < 0 || i >= Cola.Count) return; p = Cola[i]; Va = i; } var a = new MediaFoundationReader(p.Id, new MediaFoundationReader.MediaFoundationReaderSettings { RequestFloatOutput = true });
        lock (k) { if (yo != cargas) { a.Dispose(); return; } arch?.Dispose(); arch = a; ent = a.ToSampleProvider(); ch = ent.WaveFormat.Channels; paso = ent.WaveFormat.SampleRate / 48000.0; bn = 0; bp = 0; acabo = false; Sonando = true; Fallo = null; }
        lock (ks) { if (sal == null) { sal = new WasapiOut(AudioClientShareMode.Shared, true, 60); sal.Init(new Hilo(this)); } sal.Play(); } lock (ks) Presentarse(); st.IsEnabled = !Callada; st.PlaybackStatus = MediaPlaybackStatus.Playing; var u = st.DisplayUpdater; u.ClearAll(); u.Type = MediaPlaybackType.Music; u.MusicProperties.Title = p.Titulo; u.MusicProperties.Artist = p.Artista; u.MusicProperties.AlbumTitle = p.Album ?? ""; u.Update(); Tiempo();
        var foto = Biblioteca.Portada(p.Foto, 512).GetAwaiter().GetResult(); if (foto != null && yo == cargas) using (foto) { using var ms = new MemoryStream(); foto.Save(ms, System.Drawing.Imaging.ImageFormat.Png); var ra = new InMemoryRandomAccessStream(); using (var w = ra.AsStreamForWrite()) { ms.Position = 0; ms.CopyTo(w); w.Flush(); ra.Seek(0); u.Thumbnail = RandomAccessStreamReference.CreateFromStream(ra); u.Update(); } }
    }
    public double Pos { get { lock (k) return arch == null ? 0 : Math.Max(0, arch.CurrentTime.TotalSeconds - (bn - bp) / (paso * 48000)); } } public double Dur { get { lock (k) return arch?.TotalTime.TotalSeconds ?? 0; } }
    void Tiempo() { if (st != null) try { st.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties { StartTime = TimeSpan.Zero, MinSeekTime = TimeSpan.Zero, EndTime = TimeSpan.FromSeconds(Dur), MaxSeekTime = TimeSpan.FromSeconds(Dur), Position = TimeSpan.FromSeconds(Math.Min(Pos, Dur)) }); } catch { } }
    public void Seguir(bool si) { lock (k) { if (arch == null) return; Sonando = si; } if (si) lock (ks) { quieto = 0; if (sal is { PlaybackState: not PlaybackState.Playing }) sal.Play(); } if (st != null) st.PlaybackStatus = si ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused; Tiempo(); }
    public void Ir(double s) { lock (k) { if (arch == null) return; arch.CurrentTime = TimeSpan.FromSeconds(Math.Clamp(s, 0, Math.Max(0, arch.TotalTime.TotalSeconds - 0.5))); bn = 0; bp = 0; } Tiempo(); }
    public void Mover(int d, bool solo = false, bool directo = false) { int n = Cola.Count; if (n == 0) return; if (d < 0 && Pos > 4 && !directo) { Ir(0); return; } var ya = Ahora; int i = Va + d; if (Azar && n > 1) lock (k) { if (d > 0) { i = Cola.IndexOf(Proxima()); alAzar = null; if (ya != null) pasadas.Add(ya); } else { i = -1; while (i < 0 && pasadas.Count > 0) { i = Cola.IndexOf(pasadas[^1]); pasadas.RemoveAt(pasadas.Count - 1); } if (i < 0) { Ir(0); return; } alAzar = ya; } } if (i >= n) { if (Repite == 1 || !solo) i = 0; else if (st != null) { st.PlaybackStatus = MediaPlaybackStatus.Stopped; st.IsEnabled = false; return; } } Cargar((i + n) % n); }
    /// Lo que viene, entero, y ponerlo en otro orden.
    public List<Pista> Siguientes() { lock (k) return Va < 0 ? new() : Cola.Skip(Va + 1).ToList(); }
    public void PonerSiguientes(List<Pista> l) { lock (k) { if (Va < 0) return; Cola = Cola.Take(Va + 1).Concat(l).ToList(); alAzar = null; } }
    public void Saltar(Pista p) { int i; lock (k) i = Cola.IndexOf(p); if (i >= 0) { alAzar = null; Cargar(i); } }
    /// Deja de elegir sobre la marcha: baraja lo que queda y ese es el orden.
    public void FijarAzar() { lock (k) { if (Va < 0) return; var ya = Cola[Va]; var r = Cola.Where(p => p != ya && !pasadas.Contains(p)).OrderBy(_ => Random.Shared.Next()).ToList(); if (alAzar != null && r.Remove(alAzar)) r.Insert(0, alAzar); Cola = pasadas.Where(Cola.Contains).Distinct().Append(ya).Concat(r).ToList(); Va = Cola.IndexOf(ya); Azar = false; alAzar = null; } }
    Pista Proxima() { if (alAzar == null || !Cola.Contains(alAzar) || alAzar == Ahora) alAzar = Cola.Count > 1 ? Cola[(Va + 1 + Random.Shared.Next(Cola.Count - 1)) % Cola.Count] : null; return alAzar; }
    /// La de antes y las que siguen en esta cola. Con azar solo se sabe una.
    public (Pista, List<Pista>) Vecinas(int cuantas)
    {
        lock (k) { int n = Cola.Count; if (n == 0 || Va < 0) return (null, new()); if (Azar && n > 1) return (pasadas.LastOrDefault(), new List<Pista> { Proxima() }); var l = Cola.Skip(Va + 1).Concat(Repite == 1 ? Cola.Take(Va) : Array.Empty<Pista>()).Take(cuantas).ToList(); return (Va > 0 ? Cola[Va - 1] : Repite == 1 && n > 1 ? Cola[^1] : null, l); }
    }
    public void Dispose() { reloj.Dispose(); try { sal?.Dispose(); } catch { } lock (k) { arch?.Dispose(); arch = null; ent = null; } if (st != null) st.IsEnabled = false; mp?.Dispose(); }
}
