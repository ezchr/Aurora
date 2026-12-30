#if PRUEBAS
using System;
using System.Diagnostics;
using System.Threading;
using Android.App;
using Android.Content;

namespace Aureola;

/// Solo en la compilacion de pruebas: ordenes por adb. No va en el APK de entrega.
[BroadcastReceiver(Name = "app.aureola.movil.Pruebas", Exported = true)]
public sealed class Pruebas : BroadcastReceiver
{
    static void L(string s) => Android.Util.Log.Info("AureolaMide", s);
    public override void OnReceive(Context? c, Intent? i)
    {
        string q = i?.GetStringExtra("q") ?? ""; int n = i?.GetIntExtra("n", 0) ?? 0; string s = i?.GetStringExtra("s") ?? ""; switch (q)
        {
            case "compila": new Thread(Compila).Start(); break; case "modo": Ajustes.ModoBloqueo = n; PantallaMusica.Yo?.PonModo(n); break; case "escena": Ajustes.SoloEscena(n); break; case "rep": Ajustes.Reproductor = n; break; case "reloj": Ajustes.Reloj = n; break; case "estilo": Ajustes.Estilo = n; break; case "cargando": Ajustes.ModoCargando = n; break; case "fondo": Ajustes.ModoFondo = n; break; case "bool": bool b = n != 0; if (s == "siempre") Ajustes.SiempreAlApagar = b; else if (s == "encima") { Ajustes.Encima = b; LuzEncima.Revisa(); } else if (s == "bloqueo") Ajustes.Bloqueo = b; else if (s == "letraInicio") Ajustes.LetraInicio = b; else if (s == "hora") Ajustes.Hora = b; else if (s == "luz") Ajustes.LuzEnModos = b; else if (s == "deslizar") Ajustes.AlDeslizar = n; else if (s == "despierta") Ajustes.Despierta = n; else if (s == "oir") Ajustes.Oir = b; break;
            case "di": var k = Musica.Actual; L($"suena={k?.Sonando} t={k?.Titulo} a={k?.Artista} app={k?.App} pos={k?.Ahora:0.00}/{k?.Duracion:0} portada={k?.Portada?.Width} letra={Musica.Letra?.Lineas.Count} oye={Escucha.Estado} golpes={Escucha.Oido.Golpes} nivel={Escucha.Oido.Nivel:0.00} bloqueado={Estado.Bloqueado} cargando={Estado.Cargando} poca={Estado.PocaBateria} pantalla={PantallaMusica.Visible} encima={LuzEncima.Puesta} faltan={string.Join(" | ", Idioma.Faltan)} mem={GC.GetTotalMemory(false) >> 20}MB"); break;
        }
    }
    static void Compila()
    {
        try
        {
            nint x = Egl.Contexto(0), s = Egl.Chica(); Egl.Usar(s, x); L("tarjeta: " + G.Tarjeta); int mal = 0; var w = new Stopwatch(); void Una(string n, string vs, string fs) { w.Restart(); try { uint p = G.Programa(vs, fs); G.glFinish(); L($"sombra {n} bien, {w.ElapsedMilliseconds} ms"); G.glDeleteProgram(p); } catch (Exception e) { mal++; L("sombra " + n + " MAL: " + e.Message); } }
            for (int m = 0; m < 24; m++) if (m != 20) Una("viva" + m, G.Entera, G.Cabeza + $"#define MODO {m}\n" + G.Lee("viva.glsl") + G.Lee("fondos.glsl") + G.Lee("fondo_main.glsl")); Una("pieza", G.Cabeza + G.Lee("pieza_vs.glsl"), G.Cabeza + "#define BORDE2 32.0\n" + G.Lee("viva.glsl") + G.Lee("pieza_fs.glsl")); for (int e = 0; e < Luz.Estilos.Length; e++) Una("luz" + e, G.Entera, G.Cabeza + $"#define ESTILO {e}\n" + G.Lee("luz_cab.glsl") + G.Lee("luces.glsl").Replace("//BORDE", G.Lee("luz_borde.glsl")) + G.Lee("luz_main.glsl")); L("COMPILADO, mal: " + mal); Egl.Dejar();
        }
        catch (Exception e) { L("compila: " + e); }
    }
}
#endif
