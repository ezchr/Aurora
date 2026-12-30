using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// Piezas de cristal sobre el fondo: sabe que hay detras (el video, la portada o el fondo de Windows) y lo dobla y desenfoca.
public sealed class Cristal : IDisposable
{
    /// La forma de unas piezas, dibujada una vez y guardada hasta que cambie.
    public sealed class Molde : IDisposable { internal ID3D11Texture2D Plana, Tex; internal ID3D11ShaderResourceView V; internal ID2D1Bitmap1 Des; internal string Clave; internal int W, H; public void Dispose() { Des?.Dispose(); V?.Dispose(); Plana?.Dispose(); Tex?.Dispose(); Des = null; V = null; Plana = Tex = null; W = H = 0; Clave = null; } }
    const int FW = 1024, FH = 576; readonly Luz luz; readonly ID3D11VertexShader vs; readonly ID3D11PixelShader ps, pp; readonly ID3D11Buffer cb; readonly ID3D11SamplerState smp; readonly ID3D11Texture2D fon; readonly ID3D11RenderTargetView fonR; readonly ID3D11ShaderResourceView fonV; readonly float[] c = new float[24];
    ID3D11ShaderResourceView papel; float pw = 1, ph = 1; string papelDe = ""; double revisa = -99; bool sucio = true; public string PapelRuta; public int Repintadas;

    public Cristal(Luz l)
    {
        luz = l; var dev = l.Dev; using var r = new StreamReader(typeof(Cristal).Assembly.GetManifestResourceStream("cristal.hlsl")); string f = r.ReadToEnd(); vs = dev.CreateVertexShader(Luz.Compilar(f, "VS", "vs_5_0")); ps = dev.CreatePixelShader(Luz.Compilar(f, "PS", "ps_5_0")); pp = dev.CreatePixelShader(Luz.Compilar(f, "PP", "ps_5_0")); cb = dev.CreateBuffer(new BufferDescription(96, BindFlags.ConstantBuffer, ResourceUsage.Default)); smp = dev.CreateSamplerState(new SamplerDescription(Vortice.Direct3D11.Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
        fon = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, FW, FH, 1, 0, BindFlags.RenderTarget | BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, 1, 0, ResourceOptionFlags.GenerateMips)); fonR = dev.CreateRenderTargetView(fon); fonV = dev.CreateShaderResourceView(fon);
    }

    /// El fondo de Windows de ahora mismo. Si el archivo original ya no esta, Windows guarda una copia.
    static string Papel() { string p = null; try { using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"); p = k?.GetValue("WallPaper") as string; } catch { } if (string.IsNullOrEmpty(p)) return null; if (File.Exists(p)) return p; p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"); return File.Exists(p) ? p : null; }
    static Task<(string, Bitmap)> pronto; public static void Adelantar() => pronto = Task.Run(() => { string p = Papel(); try { return (p, Leer(p)); } catch (Exception) { return ((string)null, (Bitmap)null); } });
    static Bitmap Leer(string p) { using var ms = p == null ? null : new MemoryStream(File.ReadAllBytes(p)); using var i = ms == null ? null : new Bitmap(ms); var b = new Bitmap(i == null ? 8 : Math.Min(1600, i.Width), i == null ? 8 : Math.Max(1, (int)(i.Height * Math.Min(1.0, 1600.0 / i.Width)))); using (var g = Graphics.FromImage(b)) { if (i == null) g.Clear(SystemColors.Desktop); else g.DrawImage(i, 0, 0, b.Width, b.Height); } return b; }
    void Mirar(double ya)
    {
        if (ya - revisa < 4) return; revisa = ya; string p = PapelRuta ?? Papel(), k = p == null ? "" : p + File.GetLastWriteTimeUtc(p).Ticks; if (k == papelDe && papel != null) return; papelDe = k; sucio = true; papel?.Dispose(); papel = null; var t = Interlocked.Exchange(ref pronto, null);
        try { Bitmap ya0 = null; if (t != null) { var (de, m) = t.GetAwaiter().GetResult(); if (de == p) ya0 = m; else m?.Dispose(); } using var b = ya0 ?? Leer(p); pw = b.Width; ph = b.Height; papel = Subir(b); }
        catch (Exception e) { Diario.Apuntar("fondo de Windows", e); using var b = new Bitmap(8, 8); using (var g = Graphics.FromImage(b)) g.Clear(SystemColors.Desktop); pw = ph = 8; papel = Subir(b); }
    }
    ID3D11ShaderResourceView Subir(Bitmap m) { lock (m) return Subir_(m); }
    unsafe ID3D11ShaderResourceView Subir_(Bitmap m) { var d = m.LockBits(new Rectangle(0, 0, m.Width, m.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); try { using var x = luz.Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)m.Width, (uint)m.Height, 1, 1, BindFlags.ShaderResource)); luz.Ctx.UpdateSubresource(x, 0, null, d.Scan0, (uint)d.Stride, 0); return luz.Dev.CreateShaderResourceView(x); } finally { m.UnlockBits(d); } }

    void Preparar(ID3D11RenderTargetView destino, int w, int h, ID3D11PixelShader p, ID3D11ShaderResourceView a, ID3D11ShaderResourceView b)
    {
        var x = luz.Ctx; unsafe { fixed (float* q = c) x.UpdateSubresource(cb, 0, null, (nint)q, 0, 0); } x.OMSetRenderTargets(destino); x.OMSetBlendState(null); x.RSSetViewport(0, 0, w, h); x.IASetInputLayout(null); x.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); x.VSSetShader(vs); x.PSSetShader(p); x.PSSetConstantBuffer(0, cb); x.PSSetSampler(0, smp); x.PSSetShaderResource(0, a); x.PSSetShaderResource(1, b); x.Draw(3, 0); x.PSSetShaderResource(0, null); x.PSSetShaderResource(1, null);
    }
    /// Junta lo que hay detras del cristal. Devuelve si cambio (y por tanto hay que repintar las piezas).
    public bool Componer(Fondo f, bool hayF, float oscuro, Oido o, double ya, Action<ID3D11RenderTargetView, int, int> otro = null)
    {
        Mirar(ya); if (!hayF && !sucio) return false; sucio = hayF; c[0] = FW; c[1] = FH; c[4] = pw; c[5] = ph; Preparar(fonR, FW, FH, pp, papel, null); if (hayF && otro != null) otro(fonR, FW, FH); else if (hayF) f.Pintar(fonR, FW, FH, oscuro, o, true); luz.Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); luz.Ctx.GenerateMips(fonV); Repintadas++; return true;
    }
    /// El fondo de Windows a tamano completo, para cuando va al frente y no puede verse nada detras.
    public void Papel(ID3D11RenderTargetView destino, int w, int h, double ya) { Mirar(ya); c[0] = w; c[1] = h; c[4] = pw; c[5] = ph; Preparar(destino, w, h, pp, papel, null); }
    public ID3D11ShaderResourceView Moldear(Molde m, Dibujo d, int w, int h, float esc, string clave, Action pinta)
    {
        if (m.W != w || m.H != h) { m.Dispose(); m.W = w; m.H = h; var dev = luz.Dev; m.Plana = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget)); using var s = m.Plana.QueryInterface<IDXGISurface>(); m.Des = d.Destino(s); m.Tex = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 0, BindFlags.RenderTarget | BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, 1, 0, ResourceOptionFlags.GenerateMips)); m.V = dev.CreateShaderResourceView(m.Tex); }
        if (m.Clave != clave) { m.Clave = clave; d.Empezar(m.Des, esc); pinta(); d.Acabar(); luz.Ctx.CopySubresourceRegion(m.Tex, 0, 0, 0, 0, m.Plana, 0); luz.Ctx.GenerateMips(m.V); } return m.V;
    }
    /// Pinta el cristal. x, y = donde esta la ventana dentro de la pantalla.
    public void Pintar(ID3D11RenderTargetView destino, int w, int h, float x, float y, int pantW, int pantH, ID3D11ShaderResourceView forma, float esc, Ajustes aj, Oido o, Vector3 color, bool texto, Vector2 raton = default)
    {
        var t = Paleta.Rgb(color); c[0] = w; c[1] = h; c[2] = x; c[3] = y; c[4] = pantW; c[5] = pantH; c[6] = 0; c[7] = esc; c[8] = aj.Esmerilado; c[9] = aj.CristalClaro; c[10] = o.Bombo; c[11] = texto ? 1 : 0; c[12] = t.R / 255f; c[13] = t.G / 255f; c[14] = t.B / 255f; bool cerca = raton.X > 0 && raton.Y > 0 && raton.X * esc < w && raton.Y * esc < h; if (cerca) { c[16] = raton.X * esc; c[17] = raton.Y * esc; } c[18] += ((cerca ? 1 : 0) - c[18]) * 0.12f; Preparar(destino, w, h, ps, fonV, forma);
    }
    public void Dispose() { papel?.Dispose(); fonV.Dispose(); fonR.Dispose(); fon.Dispose(); vs.Dispose(); ps.Dispose(); pp.Dispose(); cb.Dispose(); smp.Dispose(); }
}

/// Portadas pequenas que se van cargando solas, para el escritorio.
public sealed class Estampas : IDisposable
{
    readonly Dictionary<string, ID2D1Bitmap1> hechas = new(); readonly HashSet<string> pedidas = new(); readonly ConcurrentQueue<(string, Bitmap)> listas = new(); static readonly SemaphoreSlim turno = new(3); public int Van;
    public ID2D1Bitmap1 Dame(Dibujo d, string f) { while (listas.TryDequeue(out var x)) { hechas[x.Item1] = d.Subir(x.Item2); x.Item2.Dispose(); Van++; } if (string.IsNullOrEmpty(f)) return null; if (hechas.TryGetValue(f, out var b)) return b; if (hechas.Count > 80) { foreach (var v in hechas.Values) d.Luego(v); hechas.Clear(); pedidas.Clear(); } if (pedidas.Add(f)) Task.Run(async () => { await turno.WaitAsync(); try { var i = await Biblioteca.Portada(f, 200); if (i != null) listas.Enqueue((f, i)); } finally { turno.Release(); } }); return null; }
    public void Dispose() => Soltar(); public void Soltar() { foreach (var v in hechas.Values) v.Dispose(); hechas.Clear(); pedidas.Clear(); }
}

/// Lo que ensenan los paneles de los lados: lo que sigue y tus listas.
public sealed class Surtido
{
    public List<Pista> Sigue = new(); public string De = ""; public string ListaYt; public List<ListaYt> Listas = new(); public List<Pista> Oidas = new();
    public readonly List<Pista> Atras = new(); /* la de antes y lo escuchado */ public Pista Antes, Luego; public bool Segura, Espera, Junto; /* Junto: se ensenan al lado del reproductor */ public bool HayAntes => Junto && Antes != null; public bool HayLuego => Junto && (Luego != null || Espera);
    public string DeListas = "YouTube Music"; public static Surtido De_(Cancion c, Servicio yt, Par v, Biblioteca b, bool junto)
    {
        var s = new Surtido { DeListas = yt.Nombre, Listas = yt.Listas.Take(4).ToList() }; lock (b.K) s.Oidas = b.T.Oidas.Take(12).ToList(); bool viejo = Vecinas.Misma(v.Luego, c); /* acaba de cambiar y aun no se ha mirado */ s.Antes = Vecinas.Misma(v.Antes, c) ? null : v.Antes; s.Luego = viejo ? null : v.Luego; s.Segura = v.Segura; s.Espera = v.Espera || viejo; if (viejo) v = new Par { Antes = s.Antes, Espera = true }; s.Junto = junto; s.ListaYt = v.ListaYt;
        s.Sigue = v.Mas.Count > 0 ? v.Mas.Take(6).ToList() : v.Luego != null ? new() { v.Luego } : new(); s.De = v.Mas.Count > 0 ? v.De : Di("Por lo que sonó otras veces"); if (v.Antes != null) s.Atras.Add(v.Antes);
        if (s.Listas.Count > 0 || s.Atras.Count == 0) { var ya = new HashSet<string>(s.Atras.Select(p => Clip.Llano(p.Clave))) { c == null ? "" : Clip.Llano(c.Clave) }; s.Atras.AddRange(s.Oidas.Where(p => ya.Add(Clip.Llano(p.Clave)))); } return s;
    }
}
