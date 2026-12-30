using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;

namespace Aureola;

/// El fondo vivo: detras del reloj del bloqueo y de los iconos. Con la pantalla apagada, tapado o sin musica, no gasta.
[Service(Name = "app.aureola.movil.FondoVivo", Label = "Aureola", Permission = "android.permission.BIND_WALLPAPER", Exported = true), IntentFilter(new[] { "android.service.wallpaper.WallpaperService" }), MetaData("android.service.wallpaper", Resource = "@xml/fondo")]
public sealed class FondoVivo : global::App.Aureola.Movil.FondoBase
{
    readonly Dictionary<int, Motor> m = new(); public override void AlCrear(int id, bool vista) => m[id] = new Motor(this, vista); public override void AlVer(int id, bool si) { if (m.TryGetValue(id, out var x)) x.Ver(si); } public override void AlCambiar(int id, ISurfaceHolder? h, int an, int al) { if (m.TryGetValue(id, out var x) && h?.Surface is { } s) x.Cambia(s, an, al); } public override void AlQuitar(int id) { if (m.TryGetValue(id, out var x)) x.Li.Quita(); } public override void AlMorir(int id) { if (m.Remove(id, out var x)) x.Muere(); }

    sealed class Motor
    {
        readonly FondoVivo s; readonly bool pre; public readonly Lienzo Li; readonly Handler h = new(Looper.MainLooper!); bool ve, cuenta, muerto; int W, H, turno;
        public Motor(FondoVivo s, bool pre) { this.s = s; this.pre = pre; Idioma.Mirar(); Li = new Lienzo(pre ? "fondo-vista" : "fondo", l => new Pintor(l, false) { Fondo = true, Demo = pre, Modo = Ajustes.ModoFondo, Calma = () => !pre && !Ajustes.LetraInicio && !Estado.BloqueadoR }); Musica.Cambio += Mira; Ajustes.Cambio += Mira; }
        public void Ver(bool v) { ve = v; Cuenta(v); Li.Activa(v); if (v) Mira(); } void Cuenta(bool si) { if (si == cuenta) return; cuenta = si; Escucha.Quiere(si); if (pre) Musica.UsaMuestra(si); }
        /// En el bloqueo, suave; en el inicio, a la mitad; en pausa, unos pocos cuadros para irse apagando y luego nada.
        void Mira() => h.Post(() => { if (muerto || !ve) return; int m = Ajustes.ModoFondo; float top = H > W ? 420 : 0; Li.Haz(p => { p.Modo = m; p.AltoReloj = top; }); int v = ++turno; bool suena = Musica.Actual?.Sonando == true || pre && Musica.Actual == null; if (suena && !Estado.Ahorrando) { Li.Fps = Estado.Bloqueado || Ajustes.LetraInicio || pre ? 60 : 30; h.PostDelayed(() => { if (v == turno) Mira(); }, 2000); /* por si se bloqueo o se abrio */ } else { Li.Fps = 30; h.PostDelayed(() => { if (v == turno && !muerto) Li.Fps = 0; }, 2600); } });
        public void Cambia(Surface x, int w, int al) { W = w; H = al; Li.Pon(x, w, al); var hu = new Hueco(); try { if (s.GetSystemService(DisplayService) is Android.Hardware.Display.DisplayManager dm && dm.GetDisplay(0) is { } d) hu = Hueco.De(d, null, s.Resources!, w, al); } catch (Exception e) { Diario.Apuntar("fondo hueco", e); } Li.Haz(p => p.Hu = hu); Mira(); }
        public void Muere() { muerto = true; Musica.Cambio -= Mira; Ajustes.Cambio -= Mira; Cuenta(false); Li.Cierra(); }
    }
}
