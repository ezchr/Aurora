using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

public sealed class AjusteLuz { public int Estilo, Zona; public float Grosor = 0.45f, Brillo = 0.75f, Chispas = 0.6f; }

/// Dibuja la luz del borde en cualquier destino: una tira de la pantalla o una foto entera.
public sealed unsafe class Luz : IDisposable
{
    readonly System.Threading.Tasks.Task<byte[]>[] tareas = new System.Threading.Tasks.Task<byte[]>[Estilos.Length]; int visto = -1; public bool Paciente;
    public byte[] Compila(int e) => Compilar($"#define ESTILO {e}\n{(BuscaInvalidos ? "#define PRUEBA_INVALIDOS\n" : "")}" + fuente, "PS", "ps_5_0");
    /// Prepara un estilo en segundo plano. Devuelve si ya se puede usar.
    public bool Preparar(int e) { if (ps[e] != null) return true; tareas[e] ??= System.Threading.Tasks.Task.Run(() => Compila(e)); if (!tareas[e].IsCompleted) return false; ps[e] = Dev.CreatePixelShader(tareas[e].GetAwaiter().GetResult()); return true; }
    public static readonly string[] Estilos = { "Marea", "Eco", "Aurora", "Filamento", "Brasas", "Vitral", "Neón", "Focos", "Barras", "Humo", "Fuego", "Tinta", "Cuerdas", "Galaxia", "Respiro", "Cometa", "Relámpago", "Lluvia", "Burbujas", "Luciérnagas", "Pétalos", "Corazones", "Notas", "Confeti", "Estrellas", "Mariposas", "Nieve", "Pirotecnia" };
    public readonly ID3D11Device Dev; public readonly ID3D11DeviceContext Ctx;
    readonly ID3D11VertexShader vs; readonly ID3D11PixelShader[] ps = new ID3D11PixelShader[Estilos.Length];
    readonly ID3D11Buffer cb; readonly ID3D11Texture2D hist; readonly ID3D11ShaderResourceView histV; readonly ID3D11SamplerState smp;
    readonly string fuente; readonly float[] c = new float[40]; readonly Half[] historia = new Half[128 * 256]; int fila, porSubir; double resto, t;
    public Vector3[] Colores = (Vector3[])Paleta.Propia.Clone(); readonly Vector3[] vistos = (Vector3[])Paleta.Propia.Clone();
    public static bool BuscaInvalidos; public float Presencia = 1; ID3D11BlendState suma;

    static System.Threading.Tasks.Task<(ID3D11Device, ID3D11DeviceContext)> pronto; static (ID3D11Device, ID3D11DeviceContext) Grafica() { D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport | DeviceCreationFlags.PreventInternalThreadingOptimizations, null, out ID3D11Device d, out ID3D11DeviceContext c).CheckError(); Hito.Paso("    (grafica creada)"); return (d, c); }
    /// Al abrir la app: la grafica tarda en despertar, asi que se le pide mientras se prepara lo demas.
    public static void Adelantar() => pronto = System.Threading.Tasks.Task.Run(Grafica);
    public Luz()
    {
        var t = System.Threading.Interlocked.Exchange(ref pronto, null); (Dev, Ctx) = t != null ? t.GetAwaiter().GetResult() : Grafica();
        using var r = new StreamReader(typeof(Luz).Assembly.GetManifestResourceStream("luz.hlsl")); fuente = r.ReadToEnd();
        vs = Dev.CreateVertexShader(Compilar("#define ESTILO 0\n" + fuente, "VS", "vs_5_0"));
        cb = Dev.CreateBuffer(new BufferDescription(160, BindFlags.ConstantBuffer, ResourceUsage.Default));
        hist = Dev.CreateTexture2D(new Texture2DDescription(Format.R16_Float, 128, 256, 1, 1, BindFlags.ShaderResource));
        histV = Dev.CreateShaderResourceView(hist);
        smp = Dev.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Wrap, TextureAddressMode.Clamp));
        var cero = new Half[128 * 256]; fixed (Half* p = cero) Ctx.UpdateSubresource(hist, 0, null, (IntPtr)p, 256, 0);
    }

    /// Avanza el tiempo y apunta en la historia lo que se ha oido. Una vez por cuadro.
    public void Avanzar(Oido o, double dt)
    {
        t += dt; resto += dt;
        if (resto > 0.1) resto = 0.1;
        while (resto >= Oido.Paso)
        {
            resto -= Oido.Paso; o.Analizar(); fila = (fila + 1) % 256;
            int g = fila * 128; for (int i = 0; i < 64; i++) { historia[g + i] = (Half)o.Izq[i]; historia[g + 64 + i] = (Half)o.Der[i]; } porSubir = Math.Min(256, porSubir + 1);
        }
        float k = (float)(1 - Math.Exp(-dt / 0.35)); // los colores cambian de cancion fundiendose
        for (int i = 0; i < 5; i++) vistos[i] = Vector3.Lerp(vistos[i], Colores[i], k);
    }

    /// Lo oido desde la ultima vez, a la grafica: uno o dos trozos seguidos.
    void SubirHistoria() { if (porSubir == 0) return; int de = (fila - porSubir + 1 + 256) % 256, n = porSubir; porSubir = 0; while (n > 0) { int k = Math.Min(n, 256 - de); fixed (Half* p = &historia[de * 128]) Ctx.UpdateSubresource(hist, 0, new Vortice.Mathematics.Box(0, de, 0, 128, de + k, 1), (IntPtr)p, 256, 0); n -= k; de = 0; } }
    /// Dibuja algo con otra paleta y deja la que habia.
    public void Con(Vector3[] p, Action que) { var ya = (Vector3[])vistos.Clone(); p.CopyTo(vistos, 0); try { que(); } finally { ya.CopyTo(vistos, 0); } }
    public void Fijar(Vector3[] v) { Colores = v; v.CopyTo(vistos, 0); }

    // ---- lo que solo depende del sitio del borde, una vez por cuadro ----
    const int NP = 8192, CP = 6; static bool ConPrevio(int e) => e is 0 or 2 or 3 or 8 or 12 or 16; static readonly int[] Capas = { 3, 0, 2, 4, 0, 0, 0, 0, 1, 0, 0, 0, 6, 0, 0, 0, 4 }; readonly ID3D11PixelShader[] pp = new ID3D11PixelShader[17]; readonly ID3D11Texture2D[] pt = new ID3D11Texture2D[2]; readonly ID3D11RenderTargetView[] pr = new ID3D11RenderTargetView[2]; readonly ID3D11ShaderResourceView[] pv = new ID3D11ShaderResourceView[2]; int previoDe = -1; readonly float[] previoC = new float[40]; static readonly int[] Importa = { 4, 6, 8, 11, 12, 15, 16, 17, 18, 20, 21, 22, 24, 25, 26, 28, 29, 30, 32, 33, 34 }; /* si nada de esto cambio, vale lo de antes: otra pantalla en el mismo cuadro */
    public byte[] CompilaPrevio(int e) => ConPrevio(e) ? Compilar($"#define ESTILO {e}\n" + fuente, "PREVIO", "ps_5_0") : null;
    void Previo(int e)
    {
        if (!ConPrevio(e)) return; bool igual = previoDe == e; foreach (int i in Importa) { if (previoC[i] != c[i]) igual = false; previoC[i] = c[i]; } if (igual) { Ctx.PSSetShaderResource(1, pv[0]); Ctx.PSSetShaderResource(2, pv[1]); return; } previoDe = e;
        for (int i = 0; i < 2; i++) if (pt[i] == null) { pt[i] = Dev.CreateTexture2D(new Texture2DDescription(Format.R32G32B32A32_Float, NP * 2, CP, 1, 1, BindFlags.RenderTarget | BindFlags.ShaderResource)); pr[i] = Dev.CreateRenderTargetView(pt[i]); pv[i] = Dev.CreateShaderResourceView(pt[i]); }
        pp[e] ??= Dev.CreatePixelShader(CompilaPrevio(e)); Ctx.PSSetShaderResource(1, null); Ctx.PSSetShaderResource(2, null); Ctx.OMSetRenderTargets(pr); Ctx.OMSetBlendState(null); Ctx.RSSetViewport(0, 0, NP * 2, Capas[e]); Ctx.PSSetShader(pp[e]); Ctx.Draw(3, 0); Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); Ctx.PSSetShaderResource(1, pv[0]); Ctx.PSSetShaderResource(2, pv[1]);
    }
    /// Las cuatro tiras del borde de una pantalla, de D puntos de hondo. Lo de dentro no se toca.
    public void Tiras(ID3D11RenderTargetView destino, int D, int W, int H, float esc, AjusteLuz a, Oido o)
    {
        int es = Elegir(a.Estilo, false); Datos(W, H, 0, 0, esc, a, o); Comun(); Previo(es); Ctx.OMSetRenderTargets(destino); Ctx.OMSetBlendState(null); Ctx.PSSetShader(ps[es]);
        Ctx.RSSetViewport(0, 0, W, D); Ctx.Draw(3, 0); Ctx.RSSetViewport(0, H - D, W, D); Ctx.Draw(3, 0); Ctx.RSSetViewport(0, D, D, H - 2 * D); Ctx.Draw(3, 0); Ctx.RSSetViewport(W - D, D, D, H - 2 * D); Ctx.Draw(3, 0);
    }

    public static float Alcance(AjusteLuz a, float esc) => MathF.Min(290, 70 + 300 * a.Grosor) * esc;

    public void Pintar(ID3D11RenderTargetView destino, int ancho, int alto, int x, int y, int resX, int resY, float esc, AjusteLuz a, Oido o, int vx = 0, int vy = 0, bool mezcla = false)
    {
        int es = Elegir(a.Estilo, mezcla); Datos(resX, resY, x - vx, y - vy, esc, a, o); Comun(); Previo(es);
        Ctx.OMSetRenderTargets(destino); Ctx.RSSetViewport(vx, vy, ancho, alto); Ctx.OMSetBlendState(mezcla ? (suma ??= Dev.CreateBlendState(BlendDescription.AlphaBlend)) : null); Ctx.PSSetShader(ps[es]); Ctx.Draw(3, 0);
    }
    int Elegir(int es, bool mezcla) { if (!Preparar(es)) { if (Paciente && visto >= 0) es = visto; else { tareas[es].Wait(); Preparar(es); } } if (!mezcla) visto = es; return es; } // mientras se prepara el nuevo, sigue el de antes
    void Datos(int resX, int resY, int ox, int oy, float esc, AjusteLuz a, Oido o)
    {
        c[0] = resX; c[1] = resY; c[2] = ox; c[3] = oy; c[4] = (float)(t % 3600); c[5] = Presencia; c[6] = (18 + 105 * a.Grosor) * esc; c[7] = 0.35f + 1.5f * a.Brillo;
        c[8] = o.Bombo; c[9] = 0; c[10] = o.Platos; c[11] = o.Nivel; c[12] = fila; c[13] = 2.1f * esc; c[14] = a.Chispas; c[15] = esc; c[36] = Alcance(a, esc); c[37] = a.Zona;
        for (int i = 0; i < 5; i++) { c[16 + i * 4] = vistos[i].X; c[17 + i * 4] = vistos[i].Y; c[18 + i * 4] = vistos[i].Z; }
        fixed (float* p = c) Ctx.UpdateSubresource(cb, 0, null, (IntPtr)p, 0, 0);
    }
    void Comun() { SubirHistoria(); Ctx.IASetInputLayout(null); Ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); Ctx.VSSetShader(vs); Ctx.PSSetConstantBuffer(0, cb); Ctx.PSSetShaderResource(0, histV); Ctx.PSSetSampler(0, smp); }

    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBlob { [PreserveSig] IntPtr Puntero(); [PreserveSig] nint Tam(); }
    [DllImport("d3dcompiler_47.dll")]
    static extern int D3DCompile(byte[] src, nint n, [MarshalAs(UnmanagedType.LPStr)] string nombre, IntPtr def, IntPtr inc, [MarshalAs(UnmanagedType.LPStr)] string entrada, [MarshalAs(UnmanagedType.LPStr)] string perfil, uint f1, uint f2, out IBlob codigo, out IBlob error);
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> Usados = new();
    public static byte[] Compilar(string src, string entrada, string perfil)
    {
        var b = Encoding.UTF8.GetBytes(src); string guardado = Path.Combine(Ajustes.Carpeta, "cache", Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(b))[..20] + "_" + entrada + "_" + perfil + ".cso"); string hecho = Path.Combine(AppContext.BaseDirectory, "sombras", Path.GetFileName(guardado)); Usados[Path.GetFileName(guardado)] = 1; if (!BuscaInvalidos && File.Exists(hecho)) return File.ReadAllBytes(hecho); if (!BuscaInvalidos && File.Exists(guardado)) return File.ReadAllBytes(guardado); // compilar un estilo tarda; se hace una vez
        int hr = D3DCompile(b, b.Length, "luz.hlsl", 0, 0, entrada, perfil, (1u << 15) | (BuscaInvalidos ? 1u << 13 : 0), 0, out var cod, out var err);
        if (hr < 0) throw new Exception("luz.hlsl: " + (err != null ? Marshal.PtrToStringAnsi(err.Puntero()) : hr.ToString("x")));
        var r = new byte[cod.Tam()]; Marshal.Copy(cod.Puntero(), r, 0, r.Length); if (!BuscaInvalidos) try { Directory.CreateDirectory(Path.GetDirectoryName(guardado)); File.WriteAllBytes(guardado, r); } catch (IOException) { } return r;
    }

    public void Dispose() { foreach (var p in ps) p?.Dispose(); foreach (var p in pp) p?.Dispose(); for (int i = 0; i < 2; i++) { pv[i]?.Dispose(); pr[i]?.Dispose(); pt[i]?.Dispose(); } suma?.Dispose(); vs.Dispose(); cb.Dispose(); histV.Dispose(); hist.Dispose(); smp.Dispose(); Ctx.Dispose(); Dev.Dispose(); }
}
