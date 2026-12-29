using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using Vortice.Direct2D1;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace Aureola;

/// De donde sale el sonido: solo la app de musica, o todo el PC. Sigue a la salida si se cambia de altavoces a cascos.
sealed class Escucha : IDisposable
{
    sealed class Bucle : WasapiCapture { public Bucle(MMDevice d) : base(d, false, 20) { } protected override AudioClientStreamFlags GetAudioClientStreamFlags() => AudioClientStreamFlags.Loopback | base.GetAudioClientStreamFlags(); }
    readonly MMDeviceEnumerator en = new(); Bucle cap; string salida, appAnt; int pid; Process vigilado; Oido oCap = new(48000), oSolo = new(48000); long ultimo = Stopwatch.GetTimestamp(); int hzCap = 48000; bool todo;
    public SoloApp Solo; public string Oyendo = "nada"; public Oido Oido => todo ? oCap : oSolo; /* para reconocer voces: la app de musica sola, si se puede */ public Oido Limpio => Solo is { Lista: true, Fallo: null } ? oSolo : Oido; public int Hz => todo ? hzCap : 48000; public double SinDatos => Stopwatch.GetElapsedTime(Interlocked.Read(ref ultimo)).TotalSeconds;
    void Llego() => Interlocked.Exchange(ref ultimo, Stopwatch.GetTimestamp());

    /// app = la que tiene la musica (null = ninguna). Sin musica anunciada no se oye nada: asi una llamada no mueve la luz.
    public void Revisar(string app, bool oirTodo, bool haceFalta)
    {
        if (!oirTodo || haceFalta)
        {
            bool vivo = false; try { vivo = vigilado is { HasExited: false }; } catch { } if (app != appAnt || (app != null && !vivo)) { appAnt = app; int n = SoloApp.Buscar(app); vigilado?.Dispose(); vigilado = null; try { if (n != 0) vigilado = Process.GetProcessById(n); } catch { n = 0; } if (n != pid || Solo == null) { pid = n; Solo?.Dispose(); Solo = null; oSolo = new Oido(48000); if (n != 0) Solo = new SoloApp(n, oSolo, Llego); } }
            if (Solo?.Fallo != null) oirTodo = true; // Windows sin escucha por app: se oye todo
        }
        else { Solo?.Dispose(); Solo = null; pid = 0; appAnt = null; }
        todo = oirTodo; Oyendo = todo ? "todo el PC" : pid == 0 ? "nada" : app; if (!todo) { cap?.Dispose(); cap = null; return; }
        try
        {
            using var d = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); if (d.ID == salida && cap != null) return; cap?.Dispose(); cap = null; salida = d.ID; var c = new Bucle(en.GetDevice(d.ID)); hzCap = c.WaveFormat.SampleRate; int ch = c.WaveFormat.Channels; if (c.WaveFormat.BitsPerSample != 32) { Diario.Apuntar("sonido: formato " + c.WaveFormat); c.Dispose(); return; }
            var o = oCap = new Oido(hzCap); c.DataAvailable += (_, a) => { o.Meter(MemoryMarshal.Cast<byte, float>(a.Buffer.AsSpan(0, a.BytesRecorded)), ch); if (a.BytesRecorded > 0) Llego(); }; c.RecordingStopped += (_, a) => { if (a.Exception != null) { Diario.Apuntar("sonido", a.Exception); salida = null; } }; c.StartRecording(); cap = c;
        }
        catch (Exception e) { if (salida != "?") Diario.Apuntar("sonido", e); salida = "?"; }
    }
    public void Dispose() { Solo?.Dispose(); vigilado?.Dispose(); try { cap?.Dispose(); } catch { } en.Dispose(); }
}

/// El hilo que dibuja. Cuando no suena nada ni hay nada que ver, casi no trabaja.
public sealed class Motor : IDisposable
{
    public sealed class Pantalla { public Rectangle R; public nint H; public float E; internal Lienzo L; internal IDCompositionTarget T; internal bool Ve; internal Rectangle[] Tiras; internal int D; }
    sealed class Capita { public nint H; public Lienzo L; public IDCompositionTarget T; public bool Ve; }
    sealed class Pega { public Capita C; public ID2D1Bitmap1 Foto; public string Cual; public float Tam = -1, Giro = -9; public double Fase; }
    public sealed class Ventanas { public List<Pantalla> Luces = new(); public nint Repro, Reloj, Letra, LetraEncima, Fondo, Telon; public VentanaHoja[] Hojas; public Rectangle Principal; public float E; public Size FondoTam; }

    readonly Ajustes aj; readonly Musica mus; readonly Biblioteca bib; readonly Propio pro; readonly Servicio yt; readonly Vecinas vec; (bool, bool) fueAnt; string repAnt = ""; readonly Cancion reposo = new() { Titulo = Di("¿Qué quieres escuchar?"), Artista = Di("Pulsa aquí para abrir tu biblioteca"), Serie = -7 }; readonly Ventanas v; readonly Thread hilo; volatile bool fin; public readonly Escritorio Esc = new(); public readonly ConcurrentDictionary<Sticker, nint> Stickers = new();
    public long Cuadros, Mesas, Letras, Fondos, Telones; public readonly double[] Ms = new double[6]; /* oido, luz, reproductor, espera, letra, fondo */ public float[] Sintetica; public volatile bool EnEscena; Oido grabaDe; bool dichoVoz; public double SintDe = -1; /* pruebas: la cinta empieza en ese segundo de la cancion */ public Voces Voces; public bool Destapado = Environment.GetEnvironmentVariable("AUREOLA_DESTAPADO") == "1"; /* solo pruebas */ bool enMesa; public volatile Oido OidoAhora; public volatile Vector3[] PalAhora; /* para las luces de verdad */ public readonly Memoria Memo = new(); public Historial Historial; public string KarQue = "", EscenaKar = ""; public float KarTarde; SinVoz sinv; double sinvFuera; readonly Oido oKar = new(48000); string karClave = ""; double karPos, karDur; public LetraViva Viva; public float Mezclado, Tope; /* solo pruebas */ public string Oyendo = "", Fallo, FondoQue = "", EfectoQue = "", VideoQue = "", VideoUrl; public volatile bool OtraVez, Frente; /* el fondo por delante de todo */ public volatile bool Jugando, Tapado; public float Presencia, Nivel;

    public Motor(Ajustes aj, Musica mus, Biblioteca bib, Propio pro, Servicio yt, Vecinas vec, Ventanas v) { this.yt = yt; this.vec = vec; this.aj = aj; this.mus = mus; this.bib = bib; this.pro = pro; this.v = v; hilo = new Thread(Vivir) { IsBackground = true, Name = "dibujo" }; hilo.SetApartmentState(ApartmentState.MTA); }
    public Vecinas Vec => vec; public Volumen Vol; float volAnt = -2; public void Empezar() => hilo.Start();
    public string EnZona(Vector2 p, out float x) { lock (Esc.Zonas) foreach (var (z, o) in Esc.Zonas) if (z.Contains(p.X, p.Y)) { if (o == "aro") { if (!Escritorio.EnAro(z, p)) continue; x = Escritorio.Vuelta(z, p); return "ir"; } x = (p.X - z.X) / z.Width; return o; } x = 0; return null; }
    /// Si el dibujo se cae (p. ej. la tarjeta se reinicia) se levanta entero, y rapido. Si ni asi, la app pide empezar de cero.
    public int Caidas; public volatile bool Atascado; public volatile bool Tropieza; /* pruebas */ void Vivir()
    {
        var ult = new Queue<long>(); while (!fin) try { Bucle(); } catch (Exception x) { Fallo = x.ToString(); Caidas++; Diario.Apuntar("dibujo", x); long ya = Environment.TickCount64; ult.Enqueue(ya); while (ya - ult.Peek() > 25_000) ult.Dequeue(); if (ult.Count >= 6) { Diario.Apuntar("dibujo: seis caidas seguidas, se reinicia la app"); Atascado = true; ult.Clear(); } if (!fin) Thread.Sleep(ult.Count <= 3 ? 100 : 700); }
    }

    sealed class Pausa : IDisposable
    {   // despertador de precision: esperar 10 ms sin dar vueltas
        [DllImport("kernel32.dll")] static extern nint CreateWaitableTimerExW(nint a, nint n, uint f, uint acc); [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(nint h, ref long t, int p, nint c, nint d, bool r); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h, uint ms); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
        readonly nint h = CreateWaitableTimerExW(0, 0, 2, 0x1F0003); public void Dormir(double s) { long t = -(long)(s * 1e7); if (h != 0 && SetWaitableTimer(h, ref t, 0, 0, 0, false)) WaitForSingleObject(h, 100); else Thread.Sleep(1); } public void Dispose() => CloseHandle(h);
    }

    void Bucle()
    {
        using var oye = new Escucha(); using var luz = new Luz { Paciente = true }; using var dib = new Dibujo(luz.Dev); using var fondo = new Fondo(luz); using var letrero = new Letrero(luz, dib); using var cris = new Cristal(luz); using var mRep = new Cristal.Molde(); using var mRel = new Cristal.Molde(); bool detras = false; using var inter = new Intermedio { Sale = null }; using var tabla = new Tablado(dib); var ajK = new Ajustes(); using var dx = luz.Dev.QueryInterface<IDXGIDevice>(); using var ad = dx.GetAdapter(); using var fab = ad.GetParent<IDXGIFactory2>(); using var dc = DComp.DCompositionCreateDevice<IDCompositionDevice>(dx); using var pausa = new Pausa();
        float e = v.E; var al = new AjusteLuz(); var soltar = new List<IDisposable>(); var pegas = new Dictionary<Sticker, Pega>();
        Capita Una(nint h, int w, int alto) { var l = new Lienzo(luz.Dev, fab, dc, w, alto); dc.CreateTargetForHwnd(h, true, out var t).CheckError(); t.SetRoot(l.Vis).CheckError(); return new Capita { H = h, L = l, T = t }; }
        void Fuera(Capita c) { c.T.Dispose(); c.L.Dispose(); }
        foreach (var p in v.Luces) { p.L = new Lienzo(luz.Dev, fab, dc, p.R.Width, p.R.Height); dc.CreateTargetForHwnd(p.H, true, out p.T).CheckError(); p.T.SetRoot(p.L.Vis).CheckError(); p.D = 0; p.Ve = false; }
        var rep = Una(v.Repro, (int)(Escritorio.An * e), (int)(Escritorio.Al * e)); var rel = Una(v.Reloj, (int)(Escritorio.RelojAn * e), (int)(Escritorio.RelojAl * e)); int lw = (int)(Letrero.An * e), lh = (int)(Letrero.Al * e); var let1 = Una(v.Letra, lw, lh); var let2 = Una(v.LetraEncima, lw, lh); var fon = Una(v.Fondo, v.FondoTam.Width, v.FondoTam.Height); double vt = 0, asomaT = -99; Point raton0 = default; string vClave = ""; var tel = Una(v.Telon, v.FondoTam.Width, v.FondoTam.Height); var hojas = v.Hojas.Select(h => Una(h.Asa, (int)(h.P.An * h.Esc), (int)(h.P.Al * h.Esc))).ToArray(); var veHoja = new bool[hojas.Length]; var moHoja = v.Hojas.Select(_ => new Cristal.Molde()).ToArray(); dc.Commit();
        var reloj = Stopwatch.StartNew(); double antes = 0, revisa = -9, oido = -9, movido = 0, fpaus = 0; bool oculta = false, tapAnt = false; string relAnt = "", sonAnt = "", vecAnt = ""; Par parAnt = null; long n = 0; Oido sint = null; int sintI = 0, serieAnt = -1; Vector2 ratonAnt = default;
        try
        {
            while (!fin)
            {
                bool hoja = v.Hojas.Any(h => h.Abierta), mesa = Frente || !Tapado && !Jugando, activo = v.Luces.Any(p => p.Ve) || hoja || let1.Ve || let2.Ve || (mesa && (rep.Ve || fon.Ve || pegas.Count > 0));
                long m0 = Stopwatch.GetTimestamp(); if (activo) { double falta = antes + 1 / 64.0 - reloj.Elapsed.TotalSeconds; if (falta > 0.002) pausa.Dormir(Math.Max(falta - 0.0056, 0.001)); Win.DwmFlush(); } else Thread.Sleep(50); void Fin(int i) { Ms[i] += Stopwatch.GetElapsedTime(m0).TotalMilliseconds; m0 = Stopwatch.GetTimestamp(); } Fin(3);
                double ya = reloj.Elapsed.TotalSeconds, dt = Math.Min(ya - antes, 0.25); antes = ya; n++; var c = mus.Actual; bool propia = c?.Proceso == "Aureola", kar = aj.Karaoke && c is { SinExtras: false }; double ret = Voz_(kar, propia, c, inter, ya, dt);
                if (inter.Puesto && oye.Solo is { } sg) sg.Ganancia = inter.Ganancia; Mezclado = inter.Puesto ? inter.Medida : -1; if (inter.Puesto) Tope = Math.Max(Tope, inter.Medida); if (ya - revisa > 1)
                {
                    double pasado = Math.Min(ya - revisa, 3); revisa = ya; bool efe = aj.SonidoOn && !aj.Sonido.Plano || kar; oye.Revisar(propia ? null : c is { Pid: > 0 } ? "pid:" + c.Pid : c?.Proceso, !aj.SoloMusica, (efe || Voces?.Escucha == true) && !propia); Mirar();
                    if (efe && !propia && c != null && oye.Solo is { Lista: true, Fallo: null } so) { if (inter.Entrar(c.Proceso)) { so.Oyente = inter.Suena; so.Ganancia = inter.Ganancia; } EfectoQue = inter.Puesto ? Dif($"Actuando sobre {c.App}.") : Dif($"No se pudo: {Di(inter.Fallo)}"); } else { if (oye.Solo != null) { oye.Solo.Oyente = null; oye.Solo.Ganancia = 1; } inter.Salir(); Intermedio.Reponer(); EfectoQue = efe && propia ? Di("Actuando sobre Aureola.") : ""; }
                    if (aj.OcultaAlGrabar != oculta) { oculta = aj.OcultaAlGrabar; foreach (var h in v.Luces.Select(p => p.H).Concat(new[] { v.Repro, v.Reloj, v.Letra, v.LetraEncima, v.Telon }).Concat(Stickers.Values)) Win.SetWindowDisplayAffinity(h, oculta ? 0x11u : 0); }
                    Esc.Gusta = bib.Gusta(c); bib.Oir(c, 1); if (pasado > 0 && revisa > 1.5) Historial?.Oir(c, pasado);
                }
                var par = vec.Ahora; if (!ReferenceEquals(par, parAnt) || c?.Serie != serieAnt) { parAnt = par; var l = Surtido.De_(c, yt, par, bib, aj.Vecinas && aj.Diseno != 12); string k = l.Junto + l.Antes?.Clave + "|" + l.Luego?.Clave + l.Segura + l.Espera; if (k != vecAnt) { vecAnt = k; movido = ya; } Esc.Lados = l; }
                string sq = aj.SonidoOn ? string.Join(",", aj.Sonido.Eq) + aj.Sonido.Graves + aj.Sonido.Sala + aj.Sonido.Tamano + aj.Sonido.Tono + aj.Sonido.Ancho + aj.Sonido.Gira + aj.Sonido.SinVoz + aj.Sonido.Pared + aj.Sonido.Radio + aj.Sonido.Lofi + aj.Sonido.Eco + aj.Sonido.Nocturno : ""; if (kar) sq += "|k" + aj.KarTono; if (sq != sonAnt) { sonAnt = sq; var s = aj.SonidoOn ? aj.Sonido : new Sonidos(); if (kar) { s = s.Copia(); s.SinVoz = 0; s.Tono = Math.Clamp(s.Tono + aj.KarTono, -12, 12); } inter.Mesa.Poner(s); pro.Mesa.Poner(s); } pro.Velocidad = aj.Velocidad;

                bool porKar = kar && !propia && inter.Puesto && sinv != null; inter.Sale = porKar ? oKar : null; var o = propia ? pro.Oido : porKar ? oKar : oye.Oido; Oyendo = propia ? "Aureola" : oye.Oyendo; if (Sintetica != null && SintDe >= 0) { o = sint ??= new Oido(48000); if (c != null) { int me = (int)((c.Ahora - SintDe) * 48000), sl = Sintetica.Length / 2; if (me < sintI || me - sintI > 14400) sintI = me; if (sintI >= 0 && me <= sl && me > sintI) o.Meter(Sintetica.AsSpan(sintI * 2, (me - sintI) * 2), 2); else if (me > sintI) o.Meter(new float[(me - sintI) * 2], 2); sintI = me; } } else if (Sintetica != null) { o = sint ??= new Oido(48000); for (int q = (int)(Math.Min(dt, 0.1) * 48000); q > 0;) { int k = Math.Min(q, 96000 - sintI); o.Meter(Sintetica.AsSpan(sintI * 2, k * 2), 2); sintI = (sintI + k) % 96000; q -= k; } } else if (propia ? !pro.Sonando : oye.SinDatos > 0.07 || porKar && !c.Sonando) o.Callar((int)(Math.Min(dt, 0.1) * (propia ? 48000 : oye.Hz)));
                var pal = luz.Colores = aj.Colores > 0 && aj.Colores < Panel.Fijas.Length ? Panel.Fijas[aj.Colores] : c?.Paleta ?? Paleta.Propia; luz.Avanzar(o, dt); Nivel = o.Nivel; OidoAhora = o; PalAhora = pal; if (c is { Sonando: true }) Memo.Apuntar(c.Clave, c.Ahora - ret, o); if (o.Nivel > 0.012f) oido = ya; Fin(0);

                float meta = aj.LuzOn && ya - oido < 2.5 && (Frente || !(Jugando && aj.ApagarEnJuegos)) ? 1 : 0; Presencia += (meta - Presencia) * (float)(1 - Math.Exp(-dt / (meta > Presencia ? 0.25 : 0.6))); luz.Presencia = Presencia; al.Estilo = Math.Clamp(aj.Estilo, 0, Luz.Estilos.Length - 1); al.Grosor = aj.Grosor; al.Brillo = aj.Brillo; al.Chispas = aj.Chispas; al.Zona = aj.Zona;
                for (int i = 0; i < v.Luces.Count; i++)
                {
                    var p = v.Luces[i]; if (!Ver(p.H, ref p.Ve, Presencia > 0.004f && (i == 0 || aj.TodasPantallas))) continue; int W = p.R.Width, H = p.R.Height, D = Math.Min((int)MathF.Ceiling(Luz.Alcance(al, p.E)), H / 2 - 1); if (D != p.D) { p.D = D; p.Tiras = new[] { new Rectangle(0, 0, W, D), new Rectangle(0, H - D, W, D), new Rectangle(0, D, D, H - 2 * D), new Rectangle(W - D, D, D, H - 2 * D) }; }
                    luz.Ctx.ClearRenderTargetView(p.L.Rtv, new Vortice.Mathematics.Color4(0, 0, 0, 0)); foreach (var t in p.Tiras) luz.Pintar(p.L.Rtv, t.Width, t.Height, t.X, t.Y, W, H, p.E, al, o, t.X, t.Y); p.L.Sc.Present(0).CheckError(); if (i == 0) Cuadros++;
                }
                Fin(1);

                // Fondo vivo: 30 cuadros por segundo, y en pausa si algo lo tapa.
                if (Tropieza) { Tropieza = false; throw new InvalidOperationException("tropiezo de prueba"); }
                bool enK = kar && aj.KarPantalla, enV = aj.Fondo == 4 && c != null && !enK, hayF = false; if (enK) { ajK.Fondo = aj.Fondo is 1 or 2 or 3 ? aj.Fondo : 2; ajK.FondoVideo = aj.FondoVideo; ajK.VideoArtista = aj.VideoArtista; ajK.LetraNavegador = aj.LetraNavegador; } if (enV) { Viva ??= new LetraViva(luz, dib); double lz = c.Ahora + aj.Desfase - ret; vt += c.Sonando ? dt : 0; double er = lz - vt; if (Math.Abs(er) > 0.35 || vClave != c.Clave || !c.Sonando) vt = lz; else vt += er * Math.Min(1, dt * 1.8); vClave = c.Clave; if (Voces?.Quiere == true) { var li = propia || Sintetica != null ? o : oye.Limpio; if (!ReferenceEquals(li, grabaDe)) { if (grabaDe != null) grabaDe.Graba = null; grabaDe = li; if (Sintetica == null && !dichoVoz && !ReferenceEquals(li, oye.Oido)) { dichoVoz = true; Diario.Apuntar("voces: se oye solo a la app de música"); } } li.Graba = Voces.Grabar(li.Hz); Voces.Marcar(c.Clave, lz, c.Sonando); Viva.Duo = Voces.Ahora; Viva.Duo?.Mira(vt); } else { if (grabaDe != null) { grabaDe.Graba = null; grabaDe = null; } Viva.Duo = null; } } /* el reloj de la app avanza a saltitos: se sigue suave */
                void Cantar(Lienzo l) { cris.Papel(l.Rtv, l.W, l.H, ya); if (hayF) fondo.Pintar(l.Rtv, l.W, l.H, Math.Max(aj.FondoOscuro, 0.70f), o, true); tabla.Pintar(l.Des(dib), l.W, l.H, c, mus.Letra, c.Ahora + aj.Desfase - ret, pal, o, Voces?.Ahora, aj, KarQue); EscenaKar = tabla.Que; } void Sub(Lienzo l) { if (!aj.Traducir || mus.Letra?.Trad == null) return; dib.Empezar(l.Des(dib), 1, false); Clipes.Subtitulo(dib, mus.Letra, vt, l.W, l.H); dib.Acabar(); }
                void PintaV(Vortice.Direct3D11.ID3D11RenderTargetView de, int w, int h) => Viva.Pintar(de, w, h, c, mus.Letra, vt, pal, o, aj.EscenasFuera);
                if (Win.GetCursorPos(out var ra) && ra != raton0) { raton0 = ra; if (enMesa) asomaT = ya; } if (Esc.Encima || Esc.Tirando >= 0) asomaT = ya; bool asoma = !(enV && aj.LetraSola || enK) || ya - asomaT < 4; EnEscena = enV || enK;
                if (enK) hayF = mesa && fondo.Avanzar(dt, c, ajK); else if (aj.Fondo == 4) { fondo.Avanzar(dt, null, aj); hayF = enV && mesa; } else if (aj.Fondo > 0 && mesa) hayF = fondo.Avanzar(dt, c is { Sonando: true } || aj.Fondo == 3 ? c : ya - fpaus < 8 ? c : null, aj); else if (aj.Fondo == 0) hayF = fondo.Avanzar(dt, null, aj); if (c is { Sonando: true }) fpaus = ya; if (mesa == tapAnt) { tapAnt = !mesa; fondo.Pausa(!mesa); } VideoQue = fondo.Detalle; VideoUrl = fondo.Clip_; if (OtraVez) { OtraVez = false; fondo.Olvidar(); } FondoQue = enK ? "karaoke: " + tabla.Que : enV ? "letra: " + Viva.Que : fondo.Que + (fondo.Fallo != null ? " (" + fondo.Fallo + ")" : "");
                if (Ver(tel.H, ref tel.Ve, Frente) && (enV || enK || (n & 1) == 0)) { if (!enV && !enK) cris.Papel(tel.L.Rtv, tel.L.W, tel.L.H, ya); if (enK) Cantar(tel.L); else if (enV) { PintaV(tel.L.Rtv, tel.L.W, tel.L.H); Sub(tel.L); } else if (hayF) fondo.Pintar(tel.L.Rtv, tel.L.W, tel.L.H, aj.FondoOscuro, o, true); tel.L.Sc.Present(0).CheckError(); Telones++; }
                if (Ver(fon.H, ref fon.Ve, hayF || enK && mesa || !mesa && fon.Ve) && mesa && !Frente && (enV || enK || (n & 1) == 0)) { if (enK) Cantar(fon.L); else if (enV) { PintaV(fon.L.Rtv, fon.L.W, fon.L.H); Sub(fon.L); } else fondo.Pintar(fon.L.Rtv, fon.L.W, fon.L.H, aj.FondoOscuro, o); fon.L.Sc.Present(0).CheckError(); Fondos++; }
                // Lo que ve el cristal se compone en el mismo cuadro que el fondo, para que encajen al milimetro.
                var cr = c; var pu = yt.Web.Puesto; if (cr == null) { reposo.App = pu?.Nombre ?? ""; bool fa = pu != null && yt.Cuenta == false && !aj.SinCuenta.Contains(pu.Id); reposo.Titulo = fa ? Di("Falta iniciar sesión") : Di("¿Qué quieres escuchar?"); reposo.Artista = pu == null ? Di("Pon música en tu app, o elige dónde suena") : yt.Web.Estado != "" ? yt.Web.Estado : fa ? Dif($"Pulsa aquí para entrar en {pu.Nombre}") : Di("Pulsa aquí para elegir una canción"); cr = reposo; }
                var fu = c == null || c.Proceso == "web" ? (pu?.Id ?? "", pu?.Nombre ?? "") : c.Proceso == "Aureola" ? ("mia", Di("Tus archivos")) : ("", c.App); if (fu != Esc.Fuente || (Esc.FuenteAbierta, Esc.MusicaAbierta) != fueAnt || cr == reposo && reposo.Artista != repAnt) { Esc.Fuente = fu; fueAnt = (Esc.FuenteAbierta, Esc.MusicaAbierta); repAnt = cr == reposo ? reposo.Artista : repAnt; movido = ya; } bool cRep = Escritorio.EsCristal(aj.Diseno) && aj.Reproductor && cr != null && asoma, cRel = aj.RelojEstilo == 6 && aj.Reloj && asoma, cLet = aj.Letra && aj.LetraEstilo < Letrero.Looks.Length && Letrero.Looks[aj.LetraEstilo].Post == 16; if (mesa && (n & 1) == 0) detras = (cRep || cRel || cLet) && cris.Componer(fondo, hayF, aj.FondoOscuro, o, ya, enV ? PintaV : null); Fin(5);
                Point En(nint h) { Win.GetWindowRect(h, out var r); return new(r.L - v.Principal.X, r.T - v.Principal.Y); }

                float vo = aj.VolumenEnRepro && c != null && Vol != null ? Vol.Ahora : -1; Esc.Volumen = vo; if (vo != volAnt || Esc.Tirando >= 0) { volAnt = vo; movido = ya; }
                if (cr != null && (cr.Sonando || cr.Serie != serieAnt || Esc.Raton != ratonAnt && Esc.Raton.X > 0 && Esc.Raton.Y > 0 && Esc.Raton.X < Escritorio.An && Esc.Raton.Y < Escritorio.Al)) { movido = ya; serieAnt = cr.Serie; ratonAnt = Esc.Raton; }
                if (Ver(rep.H, ref rep.Ve, aj.Reproductor && cr != null && asoma) && mesa && (ya - movido < 1.2 || cRep && detras) && (n & 1) == 0) { if (cRep) { var q = En(rep.H); var mo = cris.Moldear(mRep, dib, rep.L.W, rep.L.H, e, "r" + aj.Diseno + Esc.Lados.HayAntes + Esc.Lados.HayLuego, () => Escritorio.Molde(dib, aj.Diseno, Esc.Lados)); cris.Pintar(rep.L.Rtv, rep.L.W, rep.L.H, q.X, q.Y, v.FondoTam.Width, v.FondoTam.Height, mo, e, aj, o, pal[1], false, Esc.Raton); } dib.Empezar(rep.L.Des(dib), e, !cRep); Esc.Reproductor(dib, cr, o, pal, aj.Diseno, dt * 2, cRep); dib.Acabar(); rep.L.Sc.Present(0).CheckError(); Mesas++; } Fin(2);

                var le = mus.Letra; double lt = c == null ? 0 : c.Ahora + aj.Desfase - ret; bool hayL = aj.Letra && !enV && !enK && le != null && c != null && lt < le.Lineas[^1].T + 9, enc = aj.LetraEncima && (Frente || !Jugando); Ver(let1.H, ref let1.Ve, hayL && !enc); Ver(let2.H, ref let2.Ve, hayL && enc); var lc = enc ? let2 : let1;
                if (hayL && (enc || mesa) && c.Sonando | ya - movido < 1.2 && (n & 1) == 0) { if (letrero.Pintar(lc.L.Rtv, lw, lh, e * (0.6f + 0.8f * aj.LetraTam), le, lt, aj.LetraEstilo, pal, o, dt * 2, enc ? null : cris, aj, new RectangleF(En(lc.H), v.FondoTam))) { if (aj.Traducir && le.Trad != null) letrero.Traduccion(lc.L.Des(dib), lw, lh, e * (0.6f + 0.8f * aj.LetraTam), le, lt); lc.L.Sc.Present(0).CheckError(); Letras++; } } Fin(4);

                if (Ver(rel.H, ref rel.Ve, aj.Reloj && asoma) && mesa) { string k = DateTime.Now.ToString(aj.RelojEstilo == 2 ? "HHmmss" : "yyyyMMddHHmm") + pal[2] + aj.RelojEstilo; if (cRel ? (n & 1) == 0 && (detras || k != relAnt) : k != relAnt) { relAnt = k; var ho = DateTime.Now; if (cRel) { var q = En(rel.H); var mo = cris.Moldear(mRel, dib, rel.L.W, rel.L.H, e, ho.ToString("HHmm"), () => Escritorio.MoldeReloj(dib, ho)); cris.Pintar(rel.L.Rtv, rel.L.W, rel.L.H, q.X, q.Y, v.FondoTam.Width, v.FondoTam.Height, mo, e, aj, o, pal[2], true); } dib.Empezar(rel.L.Des(dib), e, !cRel); Esc.Reloj(dib, ho, pal, aj.RelojEstilo, cRel); dib.Acabar(); rel.L.Sc.Present(0).CheckError(); } }

                foreach (var q in pegas.Keys.Where(k => !Stickers.ContainsKey(k)).ToArray()) { Fuera(pegas[q].C); pegas[q].Foto?.Dispose(); pegas.Remove(q); }
                foreach (var (s, h) in Stickers)
                {
                    int lado = Lado(s, e); if (!pegas.TryGetValue(s, out var g)) { pegas[s] = g = new Pega { C = Una(h, lado, lado) }; dc.Commit(); if (oculta) Win.SetWindowDisplayAffinity(h, 0x11); } if (!Ver(h, ref g.C.Ve, true) || !mesa) continue; if (g.Cual != s.Archivo) { g.Cual = s.Archivo; g.Foto?.Dispose(); g.Foto = null; try { using var b = new Bitmap(s.Archivo); g.Foto = dib.Subir(b); } catch (Exception x) { Diario.Apuntar("sticker", x); } } if (g.Foto == null) continue;
                    bool baila = s.Baila && ya - oido < 1 && (n & 1) == 0; if (!baila && g.Tam == s.Tam && g.Giro == s.Giro) continue; g.Tam = s.Tam; g.Giro = baila ? -99 : s.Giro; if (g.C.L.W != lado) g.C.L.Tam(lado, lado); g.Fase += dt * 2 * (2.2 + 3 * o.Nivel); float w = g.Foto.PixelSize.Width, al2 = g.Foto.PixelSize.Height, k = s.Tam / Math.Max(w, al2), z = baila ? 1 + 0.08f * o.Bombo : 1, gi = s.Giro + (baila ? 0.075f * MathF.Sin((float)g.Fase) : 0), ce = lado / e / 2;
                    dib.Empezar(g.C.L.Des(dib), e); dib.Girar(ce, ce + 4, k * z, k * z, gi); dib.Silueta(g.Foto, w, al2, 6 / k); dib.Girar(ce, ce, k * z, k * z, gi); dib.Foto(g.Foto, -w / 2, -al2 / 2, w, al2, 0); dib.Acabar(); g.C.L.Sc.Present(0).CheckError();
                }

                for (int i = 0; i < hojas.Length; i++) { var h = v.Hojas[i]; if (!h.Abierta) { if (veHoja[i]) { veHoja[i] = false; h.P.Soltar(); } continue; } veHoja[i] = true; h.P.Pintar(new Momento { D = dib, Luz = luz, Rtv = hojas[i].L.Rtv, Destino = hojas[i].L.Des(dib), O = o, Pal = pal, C = c, L = le, Esc = h.Esc, Dt = dt, Viva = () => Viva ??= new LetraViva(luz, dib), Diseno = aj.Diseno, Vidrio = !h.P.Menu ? null : (k, forma) => { int j = i; var l = hojas[j].L; var q = En(v.Hojas[j].Asa); cris.Pintar(l.Rtv, l.W, l.H, q.X, q.Y, v.FondoTam.Width, v.FondoTam.Height, cris.Moldear(moHoja[j], dib, l.W, l.H, h.Esc, k, forma), h.Esc, aj, o, pal[1], false); } }); hojas[i].L.Sc.Present(0).CheckError(); }
            }
        }
        finally { inter.Voz = null; pro.Voz = null; sinv?.Dispose(); sinv = null; foreach (var x in moHoja) x.Dispose(); Viva?.Dispose(); Viva = null; foreach (var h in v.Hojas) h.P.Soltar(); foreach (var p in v.Luces) { p.T?.Dispose(); p.L?.Dispose(); } foreach (var g in pegas.Values) { Fuera(g.C); g.Foto?.Dispose(); } foreach (var x in new[] { rep, rel, let1, let2, fon, tel }.Concat(hojas)) Fuera(x); }
    }
    /// Karaoke: pone y quita el separador de voz, y dice cuanto va por detras lo que se oye. Al saltar de cancion o de sitio, lo que estaba esperando dentro se tira.
    double Voz_(bool kar, bool propia, Cancion c, Intermedio inter, double ya, double dt)
    {
        if (!kar) { if (sinv != null) { inter.Voz = null; pro.Voz = null; if (sinvFuera == 0) sinvFuera = ya; if (ya - sinvFuera > 25 || !aj.Karaoke && ya - sinvFuera > 3) { sinv.Dispose(); sinv = null; } } KarQue = !aj.Karaoke ? "" : c == null ? Di("Pon una canción.") : Di("Spotify no deja tocar su sonido en este modo."); return 0; }
        if (sinv == null) { sinv = new SinVoz(); karClave = ""; } sinvFuera = 0; sinv.Cuanto = 1 - Math.Clamp(aj.KarVoz, 0, 1); inter.Quieta = !c.Sonando; if (propia) { inter.Voz = null; pro.Voz = sinv; } else { pro.Voz = null; inter.Voz = sinv; }
        double pos = c.Ahora; bool otra = c.Clave != karClave, sola = otra && karClave != "" && karDur > 0 && karDur - karPos < 5; if (otra ? !sola : Math.Abs(pos - karPos - (c.Sonando ? dt : 0)) > 1.6) sinv.Vaciar(); karClave = c.Clave; karPos = pos; karDur = c.Duracion; if (sinv.Tarde > 0) KarTarde = Math.Min(3, KarTarde + sinv.Tarde / 48000f); sinv.Tarde = 0; KarTarde = Math.Max(0, KarTarde - (float)dt * 0.08f); bool puesta = propia || inter.Puesto;
        KarQue = sinv.Fallo != null ? Di("No se pudo quitar la voz.") : !puesta ? inter.Fallo != null ? Dif($"No se pudo: {Di(inter.Fallo)}") : Di("Preparando…") : !sinv.Lista ? Di("Preparando…") : KarTarde > 1.2f ? Di("Tu PC va justo: se cuela algo de voz.") : aj.KarVoz < 0.01f ? Di("Sin voz") : Dif($"Voz al {aj.KarVoz * 100:0} %"); return puesta ? SinVoz.Retraso : 0;
    }
    public static int Lado(Sticker s, float e) => (int)(s.Tam * 1.62f * e) + 24;
    static bool Ver(nint h, ref bool ve, bool quiere) { if (ve != quiere) { ve = quiere; Win.ShowWindow(h, quiere ? 8 : 0); } return quiere; }

    /// Hay algo a pantalla completa (juego, pelicula)? Tapa una ventana maximizada el escritorio?
    int llenas; void Mirar()
    {
        nint h = Win.GetForegroundWindow(); var s = new char[64]; int n = h == 0 ? 0 : Win.GetClassName(h, s, 64); string c = new(s, 0, n); Win.GetWindowThreadProcessId(h, out uint pid); bool propia = h == 0 || pid == Environment.ProcessId || c is "Progman" or "WorkerW" or "Shell_TrayWnd"; var pan = v.Principal;
        bool paso = c is "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "ForegroundStaging" or "Windows.UI.Core.CoreWindow" or "SnipOverlayRootWindow" || !propia && (Win.GetLong(h, -20) & 0x20) != 0; /* cambiar de ventana, recortar la pantalla o un aviso no es un juego */ bool llena = !propia && !paso && Win.GetWindowRect(h, out var r) && r.L <= pan.Left && r.T <= pan.Top && r.R >= pan.Right && r.B >= pan.Bottom, max = !propia && Win.IsZoomed(h); enMesa = propia; llenas = llena && !max ? llenas + 1 : 0; Jugando = llenas > 2; /* que dure algo: si no, la luz parpadea */ Tapado = llena || max; if (Destapado) Jugando = Tapado = false;
    }
    public void Dispose() { fin = true; if (hilo.IsAlive) hilo.Join(4000); Esc.Dispose(); }
}
