using System;
using System.Diagnostics;
using System.Threading;
using Android.Media.Audiofx;

namespace Aureola;

/// La historia de lo oido, comun a todo lo que se este pintando (pantalla de musica, fondo, luz encima): se analiza una sola vez.
public sealed partial class Oido
{
    public readonly Half[] Historia = new Half[128 * 256]; long filas = 1; double hecho = -1; public Action<Oido, double>? Pulso; /* si esta puesto, no se oye de verdad: el pulso suave escribe las bandas */ static readonly Stopwatch reloj = Stopwatch.StartNew(); public static double Reloj => reloj.Elapsed.TotalSeconds;
    /// Pone la historia al dia y devuelve cuantas filas van. La fila n esta en n % 256.
    public long AlDia()
    {
        lock (Historia) { double a = Reloj; if (hecho < 0 || a - hecho > 0.1) hecho = a - Paso; while (hecho + Paso <= a) { hecho += Paso; if (Pulso is { } p) p(this, hecho); else Analizar(); int f = (int)(filas % 256) * 128; for (int i = 0; i < 64; i++) { Historia[f + i] = (Half)Izq[i]; Historia[f + 64 + i] = (Half)Der[i]; } filas++; } return filas; }
    }
    public void Frecuencia(int h) => hz = h; public void Bandas_(Func<int, float> izq, Func<int, float> der, float bombo, float platos, float nivel) { for (int i = 0; i < Bandas; i++) { float a = izq(i), b = der(i); Izq[i] += (a - Izq[i]) * (a > Izq[i] ? 0.25f : 0.06f); Der[i] += (b - Der[i]) * (b > Der[i] ? 0.25f : 0.06f); } Bombo = bombo; Platos = platos; Nivel += (nivel - Nivel) * 0.05f; }
}

/// De donde sale el movimiento. Con permiso de sonido y si el telefono deja, se oye la mezcla (Visualizer de la sesion 0). Si no, un pulso suave que no escucha nada.
static class Escucha
{
    public enum Como { Apagada, Pulso, Oye, Muda /* hay permiso, pero el telefono no deja oir nada */ }
    public static readonly Oido Oido = new(44100); public static volatile Como Estado = Como.Apagada; static Visualizer? vis; static Thread? hilo; static volatile bool sigue; static readonly object k = new(); static int quieren; static double mudoDesde, reintento;
    /// Alguien esta pintando: mientras haya alguien y suene algo, se escucha. Con la pantalla apagada no hay nadie y se suelta.
    public static void Quiere(bool si) { lock (k) { quieren += si ? 1 : -1; if (quieren < 0) quieren = 0; } Revisa(); }
    public static bool HayPermiso => global::Android.App.Application.Context.CheckSelfPermission(global::Android.Manifest.Permission.RecordAudio) == global::Android.Content.PM.Permission.Granted;
    public static void Revisa()
    {
        lock (k)
        {
            bool suena = Musica.Actual?.Sonando == true && !Musica.EsMuestra; if (quieren == 0) { Suelta(); Estado = Como.Apagada; return; } if (suena && Ajustes.Oir && HayPermiso && vis == null && Oido.Reloj > reintento) Abre(); if (!suena || !Ajustes.Oir) Suelta(); if (vis == null) { Oido.Pulso = Suave; if (Estado != Como.Muda || !suena) Estado = Como.Pulso; }
        }
    }
    static void Abre()
    {
        try
        {
            reintento = Oido.Reloj + 20; var v = new Visualizer(0); v.SetEnabled(false); int n = Math.Min(1024, Visualizer.GetCaptureSizeRange()![1]); v.SetCaptureSize(n); v.SetScalingMode((VisualizerScalingMode)0); int hz = v.SamplingRate / 1000; if (hz < 8000) hz = 44100; Oido.Frecuencia(hz); if (v.SetEnabled(true) != 0) { v.Release(); throw new Exception("no se deja encender"); }
            vis = v; mudoDesde = Oido.Reloj; sigue = true; hilo = new Thread(() => Bucle(v, n, hz)) { IsBackground = true, Name = "oido", Priority = ThreadPriority.AboveNormal }; hilo.Start();
        }
        catch (Exception e) { Diario.Apuntar("oir", e); Estado = Como.Muda; vis = null; }
    }
    /// Cada foto trae los ultimos 21 ms. Se piden seguidas y se pegan por donde encajan, para tener el sonido casi continuo.
    static void Bucle(Visualizer v, int n, int hz)
    {
        var b = new byte[n]; var f = new float[n]; var cola = new float[256]; double antes = Oido.Reloj; try
        {
            while (sigue)
            {
                Thread.Sleep(9); if (!sigue || v.GetWaveForm(b) != 0) continue; double a = Oido.Reloj; int van = Math.Clamp((int)((a - antes) * hz), 1, n); antes = a; float pico = 0; for (int i = 0; i < n; i++) { f[i] = ((b[i] & 255) - 128) / 128f; pico = Math.Max(pico, MathF.Abs(f[i])); }
                if (pico > 0.012f) { mudoDesde = a; if (Estado != Como.Oye) { Estado = Como.Oye; Oido.Pulso = null; } } else if (a - mudoDesde > 3 && Estado != Como.Muda) { Estado = Como.Muda; Oido.Pulso = Suave; } // el telefono calla: no se finge que oye
                int mej = 0; float md = 1e9f; for (int d = -160; d <= 160; d += 2) { int de = n - van - 256 + d; if (de < 0 || de + 256 > n) continue; float s = 0; for (int i = 0; i < 256; i += 3) s += MathF.Abs(f[de + i] - cola[i]); if (s < md) { md = s; mej = d; } } int ini = Math.Clamp(n - van + mej, 0, n - 1); Oido.Meter(f.AsSpan(ini), 1); Array.Copy(f, n - 256, cola, 0, 256);
            }
        }
        catch (Exception e) { if (sigue) Diario.Apuntar("oido", e); }
    }
    static void Suelta() { sigue = false; var v = vis; vis = null; if (v == null) return; try { hilo?.Join(120); v.SetEnabled(false); v.Release(); } catch (Exception e) { Diario.Apuntar("soltar oido", e); } }
    /// El pulso suave: respira despacio y se anima con cada palabra de la letra, si la hay. No escucha nada y la app lo dice asi.
    static void Suave(Oido o, double r)
    {
        var c = Musica.Actual ?? (Musica.EsMuestra ? Muestra.Cancion : null); bool suena = c?.Sonando == true; double t = c?.Ahora ?? r; float golpe = 0, vida = suena ? 1 : 0.25f; if (suena) golpe = Musica.Golpe(t); float resp = 0.5f + 0.5f * MathF.Sin((float)(r * 1.15)); float B(int i, float lado) { float x = i / 63f, w = 0.5f + 0.5f * MathF.Sin((float)(r * (0.9 + 0.5 * lado) + x * 7 + lado * 2)), z = 0.5f + 0.5f * MathF.Sin((float)(r * 0.37 - x * 13 + lado)); return vida * (0.16f + 0.30f * w * z + 0.16f * resp * (1 - x) + 0.40f * golpe * MathF.Exp(-x * 2.2f)); }
        o.Bandas_(i => B(i, 0), i => B(i, 1), golpe * 0.75f, suena ? golpe * 0.35f : 0, vida * (0.22f + 0.10f * resp + 0.12f * golpe));
    }
}
