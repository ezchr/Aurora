using System;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

/// El volumen de lo que esta sonando, sea de quien sea: la plataforma de dentro, tu musica, o la app de fuera (el mismo control del mezclador de Windows).
public sealed class Volumen : IDisposable
{
    readonly Musica mus; readonly Web web; readonly Propio pro; readonly Ajustes aj; readonly CancellationTokenSource fin = new(); readonly SemaphoreSlim hay = new(0, 1); volatile float ahora = -1, pide = -1; float antes = 0.5f; DateTime tocado; double guardar;
    /// 0..1, o -1 si no hay nada que ajustar.
    public float Ahora => ahora; public bool Mudo => ahora == 0;
    public Volumen(Musica mus, Web web, Propio pro, Ajustes aj) { this.mus = mus; this.web = web; this.pro = pro; this.aj = aj; pro.Volumen = aj.VolumenPropio; Task.Run(Bucle); }
    string De { get { var c = mus.Actual; return c?.Proceso ?? (web.Puesto != null ? "web" : null); } }

    public void Poner(float v)
    {
        v = Math.Clamp(v, 0, 1); if (v < 0.015f) v = 0; if (De is not { } de || ahora < 0) return; if (v > 0) antes = v; ahora = v; tocado = DateTime.UtcNow; guardar = 1;
        if (de == "Aureola") pro.Volumen = aj.VolumenPropio = v; else if (de == "web") { aj.VolumenWeb = v; web.Volumen(v); } else { pide = v; try { hay.Release(); } catch (SemaphoreFullException) { } }
    }
    public void Mover(float d) { if (ahora >= 0) Poner(MathF.Round((ahora + d) * 20) / 20); }
    /// Callar y volver a como estaba.
    public void Callar() { if (ahora > 0) { float a = ahora; Poner(0); antes = a; } else if (ahora == 0) Poner(antes); }

    async Task Bucle()
    {
        while (!fin.IsCancellationRequested)
        {
            try
            {
                string de = De; if (pide >= 0) { float v = pide; pide = -1; if (de is not (null or "web" or "Aureola")) Intermedio.Ajustar(de, v); }
                else if ((DateTime.UtcNow - tocado).TotalSeconds > 1.2) { ahora = de switch { null => -1, "Aureola" => pro.Volumen, "web" => aj.VolumenWeb, _ => Intermedio.Real(de) }; if (guardar > 0) { guardar = 0; aj.Guardar(); } }
            }
            catch (Exception e) { Diario.Apuntar("volumen", e); }
            try { await hay.WaitAsync(700, fin.Token); } catch (OperationCanceledException) { }
        }
    }
    public void Dispose() => fin.Cancel();
}
