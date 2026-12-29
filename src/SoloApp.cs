using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Aureola;

/// Oye una sola aplicacion y sus procesos hijos (Windows 10 2004 o posterior): ni llamadas, ni juegos, ni avisos.
sealed unsafe class SoloApp : IDisposable
{
    public readonly int Pid; readonly Oido oido; readonly Action hayDatos; public delegate void Muestras(ReadOnlySpan<float> s); public volatile Muestras Oyente; public volatile float Ganancia = 1; float[] tmp = new float[9600]; readonly Thread hilo; volatile bool fin; public volatile string Fallo; public volatile bool Lista;
    public SoloApp(int pid, Oido o, Action datos) { Pid = pid; oido = o; hayDatos = datos; hilo = new Thread(() => { try { Vivir(); } catch (Exception e) { Fallo = e.Message; Diario.Apuntar("solo-app", e); } }) { IsBackground = true, Name = "oir app" }; hilo.SetApartmentState(ApartmentState.MTA); hilo.Start(); }

    /// El proceso raiz de la app que dice tener la musica: el mas antiguo con ese nombre.
    public static int Buscar(string app)
    {
        if (string.IsNullOrEmpty(app)) return 0; if (app.StartsWith("pid:")) return int.Parse(app[4..]); var ps = Process.GetProcessesByName(app);
        try { return ps.Select(p => { try { return (p.Id, p.StartTime); } catch { return (p.Id, DateTime.MaxValue); } }).OrderBy(x => x.Item2).Select(x => x.Id).FirstOrDefault(); } finally { foreach (var p in ps) p.Dispose(); }
    }

    void Vivir()
    {
        var par = stackalloc int[3] { 1, Pid, 0 }; var pv = stackalloc long[3]; *(ushort*)pv = 65; *(uint*)(pv + 1) = 12; *(int**)(pv + 2) = par;
        var fin1 = new Aviso(); var iid = typeof(IAudioClient).GUID; Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, (nint)pv, fin1, out var op));
        if (!fin1.Listo.WaitOne(4000)) throw new TimeoutException("Windows no respondio"); Marshal.ThrowExceptionForHR(op.GetActivateResult(out int hr, out var obj)); Marshal.ThrowExceptionForHR(hr);
        var cli = (IAudioClient)obj; var f = new Formato { Tag = 3, Canales = 2, Hz = 48000, PorSegundo = 384000, Bloque = 8, Bits = 32 };
        Marshal.ThrowExceptionForHR(cli.Initialize(0, unchecked((int)0x80060000), 200000, 0, ref f, 0)); using var ev = new AutoResetEvent(false); Marshal.ThrowExceptionForHR(cli.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle()));
        var ic = typeof(IAudioCaptureClient).GUID; Marshal.ThrowExceptionForHR(cli.GetService(ref ic, out var so)); var cap = (IAudioCaptureClient)so; Marshal.ThrowExceptionForHR(cli.Start()); Lista = true;
        while (!fin)
        {
            ev.WaitOne(200);
            while (!fin && cap.GetNextPacketSize(out uint n) == 0 && n > 0)
            {
                if (cap.GetBuffer(out var p, out uint k, out uint flags, out _, out _) != 0) break;
                int m = (int)k * 2; if (tmp.Length < m) tmp = new float[m]; var s = tmp.AsSpan(0, m); if ((flags & 2) != 0) s.Clear(); else { new ReadOnlySpan<float>((void*)p, m).CopyTo(s); float g = Ganancia; if (g != 1) for (int i = 0; i < m; i++) s[i] *= g; }
                oido.Meter(s, 2); Oyente?.Invoke(s); hayDatos(); cap.ReleaseBuffer(k);
            }
        }
        cli.Stop(); Marshal.ReleaseComObject(cap); Marshal.ReleaseComObject(cli);
    }
    public void Dispose() { fin = true; hilo.Join(600); }

    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Formato { public ushort Tag, Canales; public uint Hz, PorSegundo; public ushort Bloque, Bits, Extra; }
    [DllImport("mmdevapi.dll", CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string ruta, ref Guid iid, nint par, IAvisoFin fin, out IOperacion op);
    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAvisoFin { void ActivateCompleted(IOperacion op); }
    [ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgil { }
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IOperacion { [PreserveSig] int GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    sealed class Aviso : IAvisoFin, IAgil { public readonly ManualResetEvent Listo = new(false); public void ActivateCompleted(IOperacion op) => Listo.Set(); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int modo, int flags, long dur, long per, ref Formato f, nint ses); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n);
        [PreserveSig] int IsFormatSupported(int m, nint f, nint c); [PreserveSig] int GetMixFormat(out nint f); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(nint h); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out nint p, out uint n, out uint flags, out ulong a, out ulong b); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }
}
