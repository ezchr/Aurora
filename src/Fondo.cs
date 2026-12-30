using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Aureola;

/// Un video decodificado por Windows (con la grafica) y entregado como textura.
public sealed class Video : IDisposable
{
    readonly MediaPlayer mp; readonly ID3D11Device dev; ID3D11Texture2D tex; public ID3D11ShaderResourceView Vista; IDirect3DSurface sup; int hay, abierto; public int W, H; public string Fallo; public long Cuadros; public readonly string Clave;
    public Video(ID3D11Device dev, string donde, string clave)
    {
        this.dev = dev; Clave = clave; mp = new MediaPlayer { IsMuted = true, IsLoopingEnabled = true, IsVideoFrameServerEnabled = true, AudioCategory = MediaPlayerAudioCategory.Other }; mp.CommandManager.IsEnabled = false; // no se anuncia como "lo que suena"
        mp.VideoFrameAvailable += (_, _) => Interlocked.Exchange(ref hay, 1); mp.MediaOpened += (_, _) => Interlocked.Exchange(ref abierto, 1); mp.MediaFailed += (_, a) => Fallo = a.Error + " " + a.ErrorMessage; mp.Source = MediaSource.CreateFromUri(new Uri(donde)); mp.Play();
    }
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11SurfaceFromDXGISurface(nint s, out nint r);
    /// Pasa el cuadro nuevo a la textura. Solo desde el hilo que dibuja.
    public bool Tomar()
    {
        if (Interlocked.Exchange(ref hay, 0) == 0 || Volatile.Read(ref abierto) == 0) return Vista != null && Cuadros > 0;
        if (tex == null)
        {
            W = (int)mp.PlaybackSession.NaturalVideoWidth; H = (int)mp.PlaybackSession.NaturalVideoHeight; if (W == 0 || H == 0) return false; float k = Math.Min(1, 1920f / W); int w = (int)(W * k) & ~1, h = (int)(H * k) & ~1;
            tex = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget | BindFlags.ShaderResource)); Vista = dev.CreateShaderResourceView(tex);
            using var s = tex.QueryInterface<IDXGISurface>(); Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(s.NativePointer, out nint p)); sup = WinRT.MarshalInterface<IDirect3DSurface>.FromAbi(p); Marshal.Release(p);
        }
        mp.CopyFrameToVideoSurface(sup); Cuadros++; return true;
    }
    public void Pausa(bool si) { if (si) mp.Pause(); else mp.Play(); }
    public float Aspecto => H == 0 ? 1 : W / (float)H;
    public void Dispose() { try { mp.Pause(); mp.Source = null; mp.Dispose(); } catch { } sup?.Dispose(); Vista?.Dispose(); tex?.Dispose(); }
}

/// Avances oficiales de videoclips (30 s), del buscador publico de Apple. Se reproducen desde su sitio: no se guardan.
/// Primero el de la cancion; si no existe, otro del mismo artista; y siempre manda el que haya elegido el usuario.
public static class Clip
{
    public sealed class Uno { public string T { get; set; } = ""; public string A { get; set; } = ""; public string U { get; set; } = ""; }
    public sealed class Lista { public DateTime Dia { get; set; } public List<Uno> V { get; set; } = new(); }
    sealed class Todo { public Dictionary<string, Lista> Artistas { get; set; } = new(); public Dictionary<string, string> Elegidos { get; set; } = new(); }
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(9) }; static readonly object k = new(); static Todo t; static string Ruta => Path.Combine(Ajustes.Carpeta, "videos.json"); static readonly SemaphoreSlim turno = new(1);
    static Todo T { get { lock (k) { if (t != null) return t; try { t = JsonSerializer.Deserialize<Todo>(File.ReadAllText(Ruta)); } catch (IOException) { } catch (JsonException) { } return t ??= new(); } } }
    static void Guardar() { lock (k) try { Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta, JsonSerializer.Serialize(t)); } catch (IOException) { } }
    static readonly ConcurrentDictionary<string, string> llanos = new(); /// Solo letras y numeros, sin acentos. Se guarda: se pregunta por los mismos nombres sin parar.
    public static string Llano(string s) { if (s == null) return ""; if (llanos.TryGetValue(s, out var l)) return l; if (llanos.Count > 6000) llanos.Clear(); return llanos[s] = Llano_(s); } static string Llano_(string s) => new(s.Normalize(NormalizationForm.FormD).Where(c => char.IsLetterOrDigit(c) && c < 128 || c > 591 && char.IsLetter(c)).Select(char.ToLowerInvariant).ToArray());
    static string[] Partes(string a) => Regex.Split(a, @"\s*(?:,|&|;|\bfeat\.?|\bft\.?|\sx\s)\s*", RegexOptions.IgnoreCase).Select(x => x.Trim()).Where(x => Llano(x) != "").Distinct().ToArray();
    static string Base(string s) { string b = Llano(Regex.Replace(s, @"[\(\[].*?[\)\]]|\s-\s.*$|\b(feat|ft)\b.*$", "", RegexOptions.IgnoreCase)); return b == "" ? Llano(s) : b; }
    static bool Vivo(string s) => Regex.IsMatch(s, @"\b(live|en vivo|en directo|lyric|letra|visuali[sz]er|behind|detr[aá]s)\b", RegexOptions.IgnoreCase);

    /// El pais que tiene puesto el Windows de quien usa la app.
    public static string Pais { get { try { string p = System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName; return p.Length == 2 && char.IsLetter(p[0]) ? p : "US"; } catch (ArgumentException) { return "US"; } } }
    /// Todos los videos de un artista: una sola pregunta por artista, que vale para todas sus canciones durante un mes.
    static async Task<List<Uno>> De(string artista)
    {
        string a = Llano(artista); lock (k) if (T.Artistas.TryGetValue(a, out var l) && (DateTime.UtcNow - l.Dia).TotalDays < (l.V.Count > 0 ? 30 : 5)) return l.V; await turno.WaitAsync();
        try
        {
            lock (k) if (T.Artistas.TryGetValue(a, out var l) && (DateTime.UtcNow - l.Dia).TotalMinutes < 5) return l.V; string pais = Pais;
            var v = new List<Uno>(); foreach (string p in pais == "US" ? new[] { "US" } : new[] { pais, "US" })
            {
                using var r = await web.GetAsync($"https://itunes.apple.com/search?entity=musicVideo&attribute=artistTerm&limit=200&country={p}&term={Uri.EscapeDataString(artista)}"); if (r.StatusCode == System.Net.HttpStatusCode.BadRequest) continue; r.EnsureSuccessStatusCode(); string S(JsonElement e, string n) => e.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : "";
                v = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("results").EnumerateArray().Select(e => new Uno { T = S(e, "trackName"), A = S(e, "artistName"), U = S(e, "previewUrl") }).Where(x => x.U.StartsWith("https://") && Partes(x.A).Any(y => Llano(y) == a)).DistinctBy(x => Base(x.T) + Vivo(x.T)).ToList(); if (v.Count > 0) break;
            }
            lock (k) T.Artistas[a] = new Lista { Dia = DateTime.UtcNow, V = v }; Guardar(); return v;
        }
        finally { turno.Release(); }
    }
    /// Donde esta el video y que es: "" = el de la cancion.
    public static async Task<(string Url, string Que)> Buscar(string artista, string titulo, bool otros)
    {
        string c = Llano(artista) + "|" + Llano(titulo); lock (k) if (T.Elegidos.TryGetValue(c, out var mio)) { if (!mio.StartsWith("http") && File.Exists(mio)) return (mio, Di("Tu video para esta canción")); if (mio.StartsWith("http")) { var u = T.Artistas.Values.SelectMany(x => x.V).FirstOrDefault(x => x.U == mio); return (mio, u == null ? Di("Elegido por ti") : Dif($"Otro de {u.A}: «{u.T}»")); } }
        try
        {
            string b = Base(titulo); var todos = new List<Uno>(); string quien = ""; foreach (string a in Partes(artista).Take(4)) { var v = await De(a); var x = v.Where(y => Base(y.T) == b || b.Length > 3 && Llano(y.T).StartsWith(b)).OrderBy(y => Vivo(y.T) ? 1 : 0).ThenBy(y => y.T.Length).FirstOrDefault(); if (x != null) return (x.U, ""); if (todos.Count == 0 && v.Count > 0) { todos.AddRange(v); quien = a; } }
            if (!otros || todos.Count == 0) return (null, null); var o = Orden(todos, c, quien)[0]; return (o.U, Dif($"Otro de {o.A}: «{o.T}»"));
        }
        catch (Exception e) { Diario.Apuntar("clip", e); return (null, null); }
    }
    /// Los del artista, en un orden que depende de la cancion: cada una estrena uno distinto y siempre el mismo.
    static List<Uno> Orden(List<Uno> l, string c, string quien) { uint h = 2166136261; foreach (char x in c) h = (h ^ x) * 16777619; int n = l.Count, d = (int)(h % (uint)n); return Enumerable.Range(0, n).Select(q => l[(q + d) % n]).OrderBy(x => (Vivo(x.T) ? 2 : 0) + (Llano(Partes(x.A).FirstOrDefault() ?? "") == Llano(quien) ? 0 : 1)).ToList(); } /* antes los suyos que los de otro donde sale de invitado */
    /// Pasa al siguiente video del artista y lo recuerda para esta cancion.
    public static async Task<bool> Otro(Cancion s, string ahora)
    {
        string c = Llano(s.Artista) + "|" + Llano(s.Titulo); try { foreach (string a in Partes(s.Artista).Take(4)) { var v = await De(a); if (v.Count < 2 && !(v.Count == 1 && v[0].U != ahora)) continue; var o = Orden(v, c, a); int q = o.FindIndex(x => x.U == ahora); lock (k) T.Elegidos[c] = o[(q + 1) % o.Count].U; Guardar(); return true; } } catch (Exception e) { Diario.Apuntar("clip", e); } return false;
    }
    public static void Elegir(Cancion s, string archivo) { string c = Llano(s.Artista) + "|" + Llano(s.Titulo); lock (k) { if (archivo == null) T.Elegidos.Remove(c); else T.Elegidos[c] = archivo; } Guardar(); }
    public static bool Elegido(Cancion s) { if (s == null) return false; string c = Llano(s.Artista) + "|" + Llano(s.Titulo); lock (k) return T.Elegidos.ContainsKey(c); }
}

/// Decide que se ve detras de los iconos y lo dibuja, fundiendo una cancion con la siguiente.
public sealed class Fondo : IDisposable
{
    sealed class Capa { public Video V; public ID3D11ShaderResourceView Foto; public int Modo; public string Clave; public void Soltar() { V?.Dispose(); Foto?.Dispose(); } }
    readonly ID3D11Device dev; readonly ID3D11DeviceContext ctx; readonly ID3D11VertexShader vs; readonly ID3D11PixelShader[] ps = new ID3D11PixelShader[9]; readonly string fuente; readonly ID3D11Buffer cb; readonly ID3D11SamplerState smp; Capa a, b, espera; float mezcla = 1, presencia; double t, esperando; string pedida; ID3D11BlendState suma; volatile string clip; readonly float[] c = new float[16];
    public string Que => a == null ? "nada" : a.Modo == 1 ? "video" : "portada"; public string Fallo;
    public Fondo(Luz l)
    {
        dev = l.Dev; ctx = l.Ctx; using var r = new StreamReader(typeof(Fondo).Assembly.GetManifestResourceStream("fondo.hlsl")); string f = fuente = r.ReadToEnd(); vs = dev.CreateVertexShader(Luz.Compilar(f, "VS", "vs_5_0"));
        cb = dev.CreateBuffer(new BufferDescription(64, BindFlags.ConstantBuffer, ResourceUsage.Default)); smp = dev.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Mirror, TextureAddressMode.Mirror, TextureAddressMode.Clamp)); using var mt = ctx.QueryInterfaceOrNull<ID3D11Multithread>(); mt?.SetMultithreadProtected(true); // el decodificador usa la misma grafica desde otro hilo
    }

    byte[] Compila(int i) => Luz.Compilar($"#define MA {i / 3}\n#define MB {i % 3}\n" + fuente, "PS", "ps_5_0"); public void PrepararModos() { for (int i = 1; i < 9; i++) Compila(i); }
    ID3D11ShaderResourceView Subir(System.Drawing.Bitmap m) { lock (m) return Subir_(m); }
    ID3D11ShaderResourceView Subir_(System.Drawing.Bitmap m)
    {
        var d = m.LockBits(new System.Drawing.Rectangle(0, 0, m.Width, m.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { using var x = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)m.Width, (uint)m.Height, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, ResourceUsage.Default, CpuAccessFlags.None, 1, 0, ResourceOptionFlags.GenerateMips)); ctx.UpdateSubresource(x, 0, null, d.Scan0, (uint)d.Stride, 0); var v = dev.CreateShaderResourceView(x); ctx.GenerateMips(v); return v; } finally { m.UnlockBits(d); }
    }

    /// modo: 0 nada, 1 videoclip (y si no hay, portada), 2 portada siempre, 3 video propio.
    volatile string clipQue; public string Clip_ => clip; public string Detalle => a == null ? "" : a.Modo == 2 ? Di("Portada en movimiento: esta canción no tiene video") : clip != null ? clipQue == "" ? Di("Video de la canción") : clipQue : Di("Tu video"); public void Olvidar() => pedida = null;
    void Decidir(Cancion s, int modo, string propio, bool navegador, bool otros)
    {
        string quiere; if (modo == 3) quiere = File.Exists(propio) ? "v:" + propio : null;
        else if (modo == 0 || s == null) quiere = null;
        else
        {
            if (modo == 1 && pedida != s.Clave + otros) { bool misma = pedida == null && a?.Clave?.StartsWith("v:") == true; pedida = s.Clave + otros; if (!misma) clip = null; if (s.Artista != "" && (!s.ArtistaDeducido || navegador)) { var k = s; Task.Run(async () => { string yo = pedida; var (u, q) = await Clip.Buscar(k.Artista, k.Titulo, otros); if (pedida == yo) { clipQue = q; clip = u; } }); } }
            quiere = modo == 1 && clip != null ? "v:" + clip : s.Portada != null ? "f:" + s.Serie : null;
        }
        if (espera != null && espera.Clave != quiere) { espera.Soltar(); espera = null; } if (quiere == (espera?.Clave ?? a?.Clave)) { }
        else if (quiere == null) Entra(null);
        else if (quiere[0] == 'v') { espera = new Capa { Modo = 1, Clave = quiere, V = new Video(dev, quiere[2..], quiere) }; esperando = t; }
        else Entra(new Capa { Modo = 2, Clave = quiere, Foto = Subir(s.Portada) });
        // El video entra cuando tiene su primer cuadro, nunca en negro. Si falla, se queda lo que habia.
        if (espera != null && espera.V.Tomar()) { var x = espera; espera = null; Entra(x); } else if (espera != null && (espera.V.Fallo != null || t - esperando > 15)) { Fallo = espera.V.Fallo ?? "sin respuesta"; Diario.Apuntar("fondo: " + Fallo); espera.Soltar(); espera = null; if (clip != null) clip = null; }
    }
    void Entra(Capa n) { if (n == null && a == null) return; b?.Soltar(); b = a; a = n; mezcla = 0; }

    /// Devuelve si hay algo que ensenar.
    public bool Avanzar(double dt, Cancion s, Ajustes aj) { t += dt; Decidir(s, s?.SinExtras == true && aj.Fondo == 1 ? 2 : aj.Fondo, aj.FondoVideo, aj.LetraNavegador, aj.VideoArtista); mezcla = Math.Min(1, mezcla + (float)dt / 1.3f); if (mezcla >= 1 && b != null) { b.Soltar(); b = null; } a?.V?.Tomar(); b?.V?.Tomar(); presencia = 1; return a != null || b != null; }
    public void Pausa(bool si) { a?.V?.Pausa(si); b?.V?.Pausa(si); }

    public unsafe void Pintar(ID3D11RenderTargetView destino, int W, int H, float oscuro, Oido o, bool encima = false)
    {
        int par = (a?.Modo ?? 0) * 3 + (b?.Modo ?? 0); ps[par] ??= dev.CreatePixelShader(Compila(par));
        c[0] = W; c[1] = H; c[2] = (float)(t % 7200); c[3] = presencia; c[4] = oscuro; c[5] = o.Bombo; c[6] = o.Nivel; c[7] = mezcla; c[8] = a?.Modo ?? 0; c[9] = b?.Modo ?? 0; c[10] = a?.V?.Aspecto ?? 1; c[11] = b?.V?.Aspecto ?? 1; fixed (float* p = c) ctx.UpdateSubresource(cb, 0, null, (nint)p, 0, 0);
        ctx.OMSetRenderTargets(destino); ctx.OMSetBlendState(encima ? (suma ??= dev.CreateBlendState(BlendDescription.AlphaBlend)) : null); ctx.RSSetViewport(0, 0, W, H); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(vs); ctx.PSSetShader(ps[par]); ctx.PSSetConstantBuffer(0, cb); ctx.PSSetSampler(0, smp);
        ctx.PSSetShaderResource(0, a?.V?.Vista ?? a?.Foto); ctx.PSSetShaderResource(1, b?.V?.Vista ?? b?.Foto); ctx.Draw(3, 0); ctx.PSSetShaderResource(0, null); ctx.PSSetShaderResource(1, null);
    }
    public void Dispose() { a?.Soltar(); b?.Soltar(); espera?.Soltar(); suma?.Dispose(); vs.Dispose(); foreach (var q in ps) q?.Dispose(); cb.Dispose(); smp.Dispose(); }
}
