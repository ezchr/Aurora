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
    readonly string fuente; readonly float[] c = new float[40]; readonly Half[] filaDatos = new Half[128]; int fila; double resto, t;
    public Vector3[] Colores = (Vector3[])Paleta.Propia.Clone(); readonly Vector3[] vistos = (Vector3[])Paleta.Propia.Clone();
    public static bool BuscaInvalidos; public float Presencia = 1; ID3D11BlendState suma;

    public Luz()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport | DeviceCreationFlags.PreventInternalThreadingOptimizations, null, out Dev, out Ctx).CheckError();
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
            for (int i = 0; i < 64; i++) { filaDatos[i] = (Half)o.Izq[i]; filaDatos[64 + i] = (Half)o.Der[i]; }
            fixed (Half* p = filaDatos) Ctx.UpdateSubresource(hist, 0, new Vortice.Mathematics.Box(0, fila, 0, 128, fila + 1, 1), (IntPtr)p, 256, 0);
        }
        float k = (float)(1 - Math.Exp(-dt / 0.35)); // los colores cambian de cancion fundiendose
        for (int i = 0; i < 5; i++) vistos[i] = Vector3.Lerp(vistos[i], Colores[i], k);
    }

    public void Fijar(Vector3[] v) { Colores = v; v.CopyTo(vistos, 0); }

    public static float Alcance(AjusteLuz a, float esc) => MathF.Min(290, 70 + 300 * a.Grosor) * esc;

    public void Pintar(ID3D11RenderTargetView destino, int ancho, int alto, int x, int y, int resX, int resY, float esc, AjusteLuz a, Oido o, int vx = 0, int vy = 0, bool mezcla = false)
    {
        int es = a.Estilo; if (!Preparar(es)) { if (Paciente && visto >= 0) es = visto; else { tareas[es].Wait(); Preparar(es); } } if (!mezcla) visto = es; // mientras se prepara el nuevo, sigue el de antes
        c[0] = resX; c[1] = resY; c[2] = x - vx; c[3] = y - vy; c[4] = (float)(t % 3600); c[5] = Presencia; c[6] = (18 + 105 * a.Grosor) * esc; c[7] = 0.35f + 1.5f * a.Brillo;
        c[8] = o.Bombo; c[9] = 0; c[10] = o.Platos; c[11] = o.Nivel; c[12] = fila; c[13] = 2.1f * esc; c[14] = a.Chispas; c[15] = esc; c[36] = Alcance(a, esc); c[37] = a.Zona;
        for (int i = 0; i < 5; i++) { c[16 + i * 4] = vistos[i].X; c[17 + i * 4] = vistos[i].Y; c[18 + i * 4] = vistos[i].Z; }
        fixed (float* p = c) Ctx.UpdateSubresource(cb, 0, null, (IntPtr)p, 0, 0);
        Ctx.OMSetRenderTargets(destino); Ctx.RSSetViewport(vx, vy, ancho, alto); Ctx.OMSetBlendState(mezcla ? (suma ??= Dev.CreateBlendState(BlendDescription.AlphaBlend)) : null);
        Ctx.IASetInputLayout(null); Ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        Ctx.VSSetShader(vs); Ctx.PSSetShader(ps[es]); Ctx.PSSetConstantBuffer(0, cb); Ctx.PSSetShaderResource(0, histV); Ctx.PSSetSampler(0, smp);
        Ctx.Draw(3, 0);
    }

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

    public void Dispose() { foreach (var p in ps) p?.Dispose(); vs.Dispose(); cb.Dispose(); histV.Dispose(); hist.Dispose(); smp.Dispose(); Ctx.Dispose(); Dev.Dispose(); }
}
