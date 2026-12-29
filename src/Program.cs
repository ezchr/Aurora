using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Aureola;

static class Program
{
    static string V(string n) => Environment.GetEnvironmentVariable(n);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--guardian") { Intermedio.Guardian(int.Parse(args[1])); return 0; }
        if (args.Length > 1 && args[0] == "--prueba-capa") { Directory.CreateDirectory(args[1]); File.WriteAllText(Path.Combine(args[1], "capa.txt"), Ensayo.Capa()); return 0; }
        if (args.Length > 1 && args[0].StartsWith("--prueba-")) { string que = args[0][9..], dir = args[1]; Directory.CreateDirectory(dir); int res = 0; var h = new Thread(() => res = Probar(args, que, dir)); h.SetApartmentState(ApartmentState.MTA); h.Start(); h.Join(); return res; }
        int vida = args.Length > 1 && args[0] == "--vida" ? int.Parse(args[1]) : 0; bool prueba = vida > 0; Win.SinFoco = prueba; using var uno = new Mutex(true, "Aureola.unica", out bool primera); if (!primera && args.Contains("--espera")) try { primera = uno.WaitOne(6000); } catch (AbandonedMutexException) { primera = true; }
        if (!primera && !prueba) { using var ab = new EventWaitHandle(false, EventResetMode.AutoReset, "Aureola.abrir"); ab.Set(); return 0; } // ya esta abierta: que ensene su panel
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (_, x) => Diario.Apuntar("ventana", x.Exception); if (!prueba) Intermedio.Reponer();

        var aj = Ajustes.Leer(); var bib = new Biblioteca(); using var pro = new Propio(muda: prueba); using var mus = new Musica(aj); int lejos = prueba ? 12000 : 0; float e; using (var g = Graphics.FromHwnd(0)) e = g.DpiX / 96f;
        var pr = Screen.PrimaryScreen; var pan = pr.Bounds; pan.X += lejos; Size S(int w, int h) => new((int)(w * e), (int)(h * e)); Point Sitio(float fx, float fy, Size s, float cx, float cy) => fx < 0 ? new(pan.X + (pan.Width - s.Width) / 2, pan.Y + (int)(pan.Height * cy) - s.Height / 2) : new(pan.X + (int)(fx * pan.Width), pan.Y + (int)(fy * pan.Height));
        Size sr = S(Escritorio.An, Escritorio.Al), sl = S(Letrero.An, Letrero.Al), sh = S(Escritorio.RelojAn, Escritorio.RelojAl); var todas = new List<Capa>(); Capa Nueva(bool encima, Rectangle r) { var c = new Capa(encima, r); todas.Add(c); return c; }
        var v = new Motor.Ventanas { Principal = pan, E = e, FondoTam = pan.Size }; foreach (var s in Screen.AllScreens.OrderByDescending(s => s.Primary)) { var r = s.Bounds; r.X += lejos; v.Luces.Add(new Motor.Pantalla { R = r, H = Nueva(true, r).Handle, E = e }); } if (V("AUREOLA_DOS_PANTALLAS") == "1") { var r = new Rectangle(pan.X + 3000, pan.Y, 1280, 720); v.Luces.Add(new Motor.Pantalla { R = r, H = Nueva(true, r).Handle, E = e }); }
        var cRep = Nueva(false, new Rectangle(Sitio(aj.ReproX, aj.ReproY, sr, .5f, .47f), sr)); var cRel = Nueva(false, new Rectangle(Sitio(-1, 0, sh, .5f, .15f), sh)); var cLet = Nueva(false, new Rectangle(Sitio(aj.LetraX, aj.LetraY, sl, .5f, .80f), sl)); var cLeE = Nueva(true, cLet.Bounds); using var cFon = new CapaFondo(pr.Bounds, prueba); using var cTel = new Telon(pan);
        using var ico = Icono(); var panel = new Panel(aj, bib); using var puente = new Puente(!prueba || V("AUREOLA_PUENTE") == "1"); using var web = new Web(aj, ico, lejos, V("AUREOLA_MUDA") == "1", cRep); using var spo = new SpotifyApi(aj, web); var serv = new Servicio(puente, spo, web); mus.PropioSuena = () => pro.Sonando; mus.Web = web; web.Puente = puente; Intermedio.DeWeb = web.Factor; Intermedio.WebDice = () => web.Confirmado; web.Cambio += () => { puente.Dentro = web.Puesto?.Id == "ytm"; if (web.Ahora?.Toca == true && pro.Sonando) pro.Seguir(false); mus.Despertar(); }; if (Web.De(aj.Plataforma) != null) web.Usar(aj.Plataforma); var hbib = new HojaBiblioteca(bib, pro, serv, aj); if (web.Puesto == null && !prueba) hbib.Ver(6); DateTime quieta = DateTime.UtcNow; bool dormida = false; using var vPan = new VentanaHoja(panel, ico, lejos); using var vBib = new VentanaHoja(hbib, ico, lejos); v.Repro = cRep.Handle; v.Reloj = cRel.Handle; v.Letra = cLet.Handle; v.LetraEncima = cLeE.Handle; v.Fondo = cFon.Handle; v.Telon = cTel.Handle; v.Hojas = new[] { vPan, vBib };
        using var vec = new Vecinas(mus, serv, pro, aj); panel.Sigue = () => vec.Ahora.Nota; using var vol = new Volumen(mus, web, pro, aj); hbib.Vol = vol; using var voces = new Voces(mus, aj); panel.Voces = voces; using var motor = new Motor(aj, mus, bib, pro, serv, vec, v) { Vol = vol, Voces = voces }; if (V("AUREOLA_SINTETICA") == "1") motor.Sintetica = Fotos.Cancion(0, 96000, 48000); if (V("AUREOLA_CINTA") is { } cin) { var q = cin.Split('|'); var (cl, cr) = Voces.Abrir(q[0]); cl = Voz.Ritmo(cl, 44100, 48000); cr = Voz.Ritmo(cr, 44100, 48000); var s2 = new float[cl.Length * 2]; for (int i = 0; i < cl.Length; i++) { s2[i * 2] = cl[i]; s2[i * 2 + 1] = cr[i]; } motor.Sintetica = s2; motor.SintDe = double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture); } motor.Empezar(); string aviso = ""; panel.Estado = () => aviso != "" ? aviso : motor.EfectoQue; panel.Video = () => motor.VideoQue;

        Vector2 L(Point p) => new(p.X / e, p.Y / e); Point agarre = default; Capa lleva = null; bool movio = false;
        void Orden(string o, float x)
        {
            if (o == null) return; if (o.Contains(':') && int.TryParse(o[(o.IndexOf(':') + 1)..], out int cual))
            {   // un panel de cristal: una cancion de lo que sigue, o una lista entera
                var su = motor.Esc.Lados; if (o[0] == 'l' && cual < su.Listas.Count) { pro.Seguir(false); if (serv.Conectada) serv.Tocar("", su.Listas[cual].Id); else Hoja.AbrirFuera("https://music.youtube.com/watch?list=" + su.Listas[cual].Id); }
                else if (cual < (o[0] == 'f' ? su.Sigue : o[0] == 'o' ? su.Atras : new()).Count) { var p = (o[0] == 'f' ? su.Sigue : su.Atras)[cual]; if (o[0] == 'f' && cual == 0 && p == su.Luego) mus.Mandar("sigue"); else if (o[0] == 'o' && cual == 0 && p == su.Antes) Orden("antes", 0); else if (p.Suena) { if (serv.Sonando) serv.Pausar(); pro.Tocar(pro.Cola.Any(x => x.Id == p.Id) ? pro.Cola.ToArray() : new[] { p }, p); } else { pro.Seguir(false); serv.TocarPista(p, p.EsYt ? su.ListaYt : null); } } return;
            }
            var c = mus.Actual; motor.Esc.Pulsar(o); if (c == null && o is not "ajustes") { vBib.Abrir(); return; } if (o == "antes" && c?.Proceso == "Aureola") { pro.Mover(-1, false, true); return; } float va = c is { Duracion: > 0 } ? (float)(c.Ahora / c.Duracion) : 0;
            switch (o) { case "ajustes": vPan.Abrir(); break; case "biblioteca": vBib.Abrir(); break; case "gusta": if (c != null) { bib.Gustar(bib.De(c)); motor.Esc.Gusta = bib.Gusta(c); } break; case "ir1": mus.Mandar("ir", x * va); break; case "ir2": mus.Mandar("ir", va + x * (1 - va)); break; default: mus.Mandar(o, x); break; }
        }
        RectangleF barra = default; bool tira = false; void Tirar(Point p) { float q = Math.Clamp((L(p).X - barra.X - 8) / (barra.Width - 16), 0, 1); motor.Esc.Tirando = q; vol.Poner(q); }
        cRep.Pulsa = p => { var o = motor.EnZona(L(p), out float x); if (o == "mover") { lleva = cRep; agarre = p; cRep.Capture = true; } else if (o == "volumen") { lock (motor.Esc.Zonas) foreach (var (z, q) in motor.Esc.Zonas) if (q == o) barra = z; tira = true; cRep.Capture = !prueba; /* en los ensayos el raton de verdad esta en otro sitio */ Tirar(p); } else if (o == "callar") vol.Callar(); else Orden(o, x); }; cRep.Gira = (d, _) => vol.Mover(d > 0 ? 0.05f : -0.05f); // la rueda, sobre cualquier boton del reproductor
        // En las escenas, el reproductor se va solo a la esquina de abajo a la izquierda; al salir de ellas, vuelve a su sitio.
        bool acomodado = false, viaja = false; void Acomodar()
        {
            bool si = motor.EnEscena && aj.Acomodar; if (si != acomodado) { acomodado = si; viaja = true; } if (!si && !viaja || lleva != null) return; var d = Sitio(aj.ReproX, aj.ReproY, sr, .5f, .47f); if (si) { var b = Escritorio.Cuerpo(aj.Diseno); d = new((int)(pan.Left + (6 - b.X) * e), (int)(pan.Bottom - (4 + b.Bottom) * e)); }
            int dx = d.X - cRep.Left, dy = d.Y - cRep.Top; if (!cRep.Visible || !viaja || Math.Abs(dx) + Math.Abs(dy) < 4) { if (dx != 0 || dy != 0) cRep.Location = d; viaja = false; } else cRep.Location = new(cRep.Left + (int)MathF.Round(dx * 0.24f + Math.Sign(dx) * 0.5f), cRep.Top + (int)MathF.Round(dy * 0.24f + Math.Sign(dy) * 0.5f));
        }
        void Llevar(Capa c, Point p) { if (lleva == c) { movio = true; c.Location = new Point(c.Left + p.X - agarre.X, c.Top + p.Y - agarre.Y); } }
        cRep.Mueve = p => { if (tira) Tirar(p); else Llevar(cRep, p); }; cRep.Suelta = _ => { if (tira) { tira = false; motor.Esc.Tirando = -1; return; } if (lleva != cRep) return; lleva = null; if (movio) { if (acomodado) aj.Acomodar = false; /* si lo mueves, se queda donde lo dejes */ aj.ReproX = (cRep.Left - pan.X) / (float)pan.Width; aj.ReproY = (cRep.Top - pan.Y) / (float)pan.Height; aj.Guardar(); } movio = false; };
        foreach (var c in new[] { cLet, cLeE }) { c.Pulsa = p => { lleva = c; agarre = p; c.Capture = true; }; c.Mueve = p => Llevar(c, p); c.Suelta = _ => { if (lleva != c) return; lleva = null; (c == cLet ? cLeE : cLet).Location = c.Location; aj.LetraX = (c.Left - pan.X) / (float)pan.Width; aj.LetraY = (c.Top - pan.Y) / (float)pan.Height; aj.Guardar(); }; }

        // Stickers: una ventana por cada uno, que solo existe donde esta la figura.
        var pegas = new Dictionary<Sticker, Capa>();
        void Pegar(Sticker s)
        {
            int l = Motor.Lado(s, e); var c = new Capa(false, new Rectangle(pan.X + (int)(s.X * pan.Width) - l / 2, pan.Y + (int)(s.Y * pan.Height) - l / 2, l, l)); pegas[s] = c; c.Atravesar(false); motor.Stickers[s] = c.Handle; c.Pulsa = p => { lleva = c; agarre = p; c.Capture = true; }; c.Mueve = p => Llevar(c, p); void Queda() { s.X = (c.Left + c.Width / 2f - pan.X) / pan.Width; s.Y = (c.Top + c.Height / 2f - pan.Y) / pan.Height; aj.Guardar(); } c.Suelta = _ => { if (lleva == c) { lleva = null; Queda(); } };
            void Tam(float t) { t = Math.Clamp(t, 60, 640); var m = new Point(c.Left + c.Width / 2, c.Top + c.Height / 2); s.Tam = t; int q = Motor.Lado(s, e); c.Bounds = new Rectangle(m.X - q / 2, m.Y - q / 2, q, q); Queda(); } c.Gira = (d, may) => { if (may) { s.Giro += Math.Sign(d) * 0.09f; aj.Guardar(); } else Tam(s.Tam * (d > 0 ? 1.08f : 1 / 1.08f)); };
            var me = new ContextMenuStrip(); void Op(string n, Action a) => me.Items.Add(new ToolStripMenuItem(n, null, (_, _) => { a(); aj.Guardar(); })); Op("Más grande", () => Tam(s.Tam * 1.25f)); Op("Más pequeño", () => Tam(s.Tam / 1.25f)); Op("Girar", () => s.Giro += MathF.PI / 12); Op("Enderezar", () => s.Giro = 0); Op("Baila con la música: sí o no", () => { s.Baila = !s.Baila; s.Giro += 0.0001f; }); me.Items.Add(new ToolStripSeparator()); Op("Quitar", () => aj.Stickers = aj.Stickers.Where(x => x != s).ToList()); c.Derecho = p => me.Show(p);
        }
        async void HacerSticker(string f, bool avisar = true) { aviso = "Quitando el fondo…"; try { string r = await Task.Run(() => Recorte.Hacer(f)); aj.Stickers = aj.Stickers.Append(new Sticker { Archivo = r, X = 0.18f + 0.1f * (aj.Stickers.Count % 4), Y = 0.3f + 0.12f * (aj.Stickers.Count % 3) }).ToList(); aj.Guardar(); aviso = ""; } catch (Exception x) { Diario.Apuntar("sticker", x); aviso = "Esa imagen no se pudo abrir"; } }

        void Pedido(string q, IWin32Window w)
        {
            if (q == null) return; if (q.StartsWith("copiar:")) { try { Clipboard.SetText(q[7..]); } catch (System.Runtime.InteropServices.ExternalException) { } } else if (q == "biblioteca") vBib.Abrir(); else if (q == "frente") Frente(true); else if (q is "letra-" or "letra+") { aj.Mover(mus.Actual, q == "letra+" ? 0.2f : -0.2f); aj.Guardar(); }
            else if (q == "otro-video") { var ca = mus.Actual; string ur = motor.VideoUrl; if (ca != null) Task.Run(async () => { if (await Clip.Otro(ca, ur)) motor.OtraVez = true; }); }
            else if (q == "video-quitar") { if (mus.Actual != null) { Clip.Elegir(mus.Actual, null); motor.OtraVez = true; } }
            else if (q == "video-cancion") { var ca = mus.Actual; using var f = new OpenFileDialog { Title = "Elige el video de esta canción", Filter = "Videos|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.wmv;*.avi" }; if (ca != null && f.ShowDialog(w) == DialogResult.OK) { Clip.Elegir(ca, f.FileName); motor.OtraVez = true; } }
            else if (q == "sitio") { cRep.Location = Sitio(-1, 0, sr, .5f, .47f); cLet.Location = cLeE.Location = Sitio(-1, 0, sl, .5f, .80f); }
            else if (q == "carpeta") { using var f = new FolderBrowserDialog { Description = "Elige una carpeta con canciones", UseDescriptionForTitle = true }; if (f.ShowDialog(w) == DialogResult.OK) bib.Carpeta(f.SelectedPath); }
            else { bool vi = q == "video"; using var f = new OpenFileDialog { Title = vi ? "Elige un video" : "Elige una imagen", Filter = vi ? "Videos|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.wmv;*.avi" : "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" }; if (f.ShowDialog(w) == DialogResult.OK) { if (vi) { aj.FondoVideo = f.FileName; aj.Fondo = 3; aj.Guardar(); } else HacerSticker(f.FileName); } }
        }

        // El fondo al frente: lo mismo que se ve en el escritorio, por delante de iconos, ventanas y barra de tareas.
        nint volver = 0, ajena = 0; DateTime alFrente = default, ajenaEn = default, teclaEn = default, reclamo = default; bool aProposito = false; int veces = 0;
        /// Al frente se queda aunque otro programa tome el foco un momento. Se quita si de verdad cambias de app en esta pantalla; en otra pantalla puedes trabajar con el puesto.
        void Aguantar()
        {
            var ya = DateTime.UtcNow; if ((ya - alFrente).TotalSeconds > 0.7 && Win.Cambiando()) teclaEn = ya; /* las del propio atajo no cuentan */ nint fw = Win.GetForegroundWindow(); if (fw == 0 || (ya - alFrente).TotalSeconds < 0.8) return; Win.GetWindowThreadProcessId(fw, out uint de); if (de == Environment.ProcessId) { ajena = 0; veces = 0; return; }
            if (fw != ajena) { ajena = fw; ajenaEn = ya; aProposito = (ya - teclaEn).TotalSeconds < 1.2; } else if (!aProposito && (ya - teclaEn).TotalSeconds < 0.1) { aProposito = true; ajenaEn = ya; } if (!Win.MismaPantalla(fw, cTel.Handle)) return;
            if (aProposito) { if ((ya - ajenaEn).TotalSeconds > 0.35) { volver = 0; ajena = 0; Frente(false); } } else if ((ya - reclamo).TotalSeconds > 0.5 && veces < 8) { reclamo = ya; veces++; Win.Reclamar(cTel.Handle); if (veces == 1) { string n = "?"; try { using var p = Process.GetProcessById((int)de); n = p.ProcessName; } catch (ArgumentException) { } Diario.Apuntar("al frente: " + n + " tomo el foco sin pedirlo; sigue puesto"); } }
        }
        void Frente(bool si)
        {
            if (si == motor.Frente) return; if (si) { volver = Win.GetForegroundWindow(); alFrente = DateTime.UtcNow; vPan.Hide(); vBib.Hide(); }
            motor.Frente = si; if (si) { cTel.Show(); cTel.TopMost = true; if (!prueba) cTel.Activate(); foreach (var c in new[] { cRel, cRep, cLet }.Concat(pegas.Values).Concat(todas.Where(t => t != cRel && t != cRep && t != cLet))) c.Delante(cTel.Handle); } else { cTel.Mirar(false, default); foreach (var c in todas.Concat(pegas.Values)) c.Delante(0); cTel.Hide(); if (!prueba && volver != 0 && Win.IsWindow(volver)) Win.SetForegroundWindow(volver); }
            vPan.TopMost = vBib.TopMost = si;
        }
        cTel.Salir = () => Frente(false); cTel.Tecla = k => { switch (k) { case Keys.Space: if (mus.Actual != null) Orden("pausa", 0); break; case Keys.Left: Orden("antes", 0); break; case Keys.Right: Orden("sigue", 0); break; case Keys.Up: vol.Mover(0.05f); break; case Keys.Down: vol.Mover(-0.05f); break; case Keys.M: vol.Callar(); break; } };

        bool otra = false; void Reiniciar() { if (otra || prueba) return; otra = true; Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--espera")); Application.Exit(); } // otra resolucion, o el Explorador que se reinicia y se lleva sus ventanas
        var pantallas = string.Join("|", Screen.AllScreens.Select(s => s.Bounds)); Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => { if (string.Join("|", Screen.AllScreens.Select(s => s.Bounds)) != pantallas) Reiniciar(); }; Microsoft.Win32.SystemEvents.SessionEnding += (_, _) => { aj.Guardar(); bib.Guardar(); motor.Dispose(); }; /* al apagar el PC se devuelven los volumenes */ nint hRep = cRep.Handle; string cancion = null; int serie = -1; Icon icoP = null;
        using var bandeja = new NotifyIcon { Icon = ico, Text = "Aureola", Visible = !prueba, ContextMenuStrip = new ContextMenuStrip() }; using var pulso = new System.Windows.Forms.Timer { Interval = 33 }; int tic = 0;
        pulso.Tick += (_, _) =>
        {
            if (!Win.IsWindow(hRep) || motor.Atascado) { motor.Atascado = false; Reiniciar(); return; } if (motor.Frente) { Win.GetCursorPos(out var pr0); cTel.Mirar(true, pr0); if (!prueba) Aguantar(); } if (lleva == null && !tira && Win.GetCursorPos(out var p)) { var q = L(new Point(p.X - cRep.Left, p.Y - cRep.Top)); motor.Esc.Raton = q; cRep.Atravesar(motor.EnZona(q, out _) == null); bool mueveL = vPan.Abierta; cLet.Atravesar(!mueveL); cLeE.Atravesar(!mueveL); }
            Acomodar(); foreach (var h in v.Hojas) { var q = h.P.Pide; if (q != null) { h.P.Pide = null; Pedido(q, h); } }
            if (tic++ % 8 != 0) return; if (web.Ahora?.Toca == true || vBib.Abierta || web.Puesto == null) quieta = DateTime.UtcNow; bool ds = (DateTime.UtcNow - quieta).TotalSeconds > 60; if (ds != dormida) { dormida = ds; web.Reposo(ds); } web.Vigilar(); cFon.Asentar(); foreach (var c in todas.Concat(pegas.Values)) c.Sostener(); var ls = aj.Stickers; foreach (var s in ls) if (!pegas.ContainsKey(s)) Pegar(s); foreach (var s in pegas.Keys.Where(s => !ls.Contains(s)).ToArray()) { motor.Stickers.TryRemove(s, out _); var c = pegas[s]; pegas.Remove(s); var esp = new System.Windows.Forms.Timer { Interval = 400 }; esp.Tick += (_, _) => { esp.Dispose(); c.Dispose(); }; c.Hide(); esp.Start(); }
            var a = mus.Actual; if (a?.Clave != cancion) { cancion = a?.Clave; aj.Cargar(a); bandeja.Text = a == null ? "Aureola" : Corta(a.Titulo + (a.Artista != "" ? " · " + a.Artista : ""), 60); } if ((a?.Serie ?? -1) != serie) { serie = a?.Serie ?? -1; var vie = icoP; icoP = aj.IconoPortada && a?.Portada != null ? DePortada(a.Portada) : null; bandeja.Icon = icoP ?? ico; if (vie != null) { Win.DestroyIcon(vie.Handle); vie.Dispose(); } }
        };
        pulso.Start(); var mi = bandeja.ContextMenuStrip; ToolStripMenuItem Marca(string n, Func<bool> lee, Action<bool> pon) { var m = new ToolStripMenuItem(n) { CheckOnClick = true }; m.Click += (_, _) => { pon(m.Checked); aj.Guardar(); }; mi.Opening += (_, _) => m.Checked = lee(); return m; }
        mi.Items.AddRange(new ToolStripItem[] { new ToolStripMenuItem("Ajustes", null, (_, _) => vPan.Abrir()), new ToolStripMenuItem("Biblioteca", null, (_, _) => vBib.Abrir()), new ToolStripMenuItem("Fondo al frente", null, (_, _) => Frente(true)) { ShortcutKeyDisplayString = "Ctrl+Alt+F" }, new ToolStripMenuItem("Elegir plataforma", null, (_, _) => { hbib.Ver(6); vBib.Abrir(); }), new ToolStripSeparator(), Marca("Luz del borde", () => aj.LuzOn, x => aj.LuzOn = x), Marca("Letra", () => aj.Letra, x => aj.Letra = x), Marca("Reproductor", () => aj.Reproductor, x => aj.Reproductor = x), Marca("Efectos de sonido", () => aj.SonidoOn, x => aj.SonidoOn = x), new ToolStripSeparator(), new ToolStripMenuItem("Salir", null, (_, _) => Application.Exit()) }); bandeja.MouseClick += (_, a) => { if (a.Button == MouseButtons.Left) vPan.Abrir(); };
        using var atajos = prueba ? null : new Atajos(n => { if (n == 0) vPan.Abrir(); else if (n == 1) vBib.Abrir(); else if (n == 4) Frente(!motor.Frente); else { if (n == 2) aj.LuzOn = !aj.LuzOn; else aj.Letra = !aj.Letra; aj.Guardar(); } }); if (!prueba) { var ab = new EventWaitHandle(false, EventResetMode.AutoReset, "Aureola.abrir"); new Thread(() => { while (ab.WaitOne()) try { vPan.BeginInvoke(vPan.Abrir); } catch { return; } }) { IsBackground = true }.Start(); var sa = new EventWaitHandle(false, EventResetMode.AutoReset, "Aureola.salir"); new Thread(() => { sa.WaitOne(); try { vPan.BeginInvoke(Application.Exit); } catch { } }) { IsBackground = true }.Start(); /* para actualizarla sin matarla */ if (!File.Exists(Path.Combine(Ajustes.Carpeta, "ajustes.json"))) { aj.Guardar(); vPan.Abrir(); } if (bib.T.Carpetas.Count > 0) Task.Run(bib.Explorar); }

        Hoja.EnEnsayo = prueba; using var guion = prueba ? new Ensayo(args, vida, aj, mus, bib, pro, motor, v, vPan, vBib, cRep, cLet, cFon, panel, hbib, (q, x) => { if (q == "frente") Frente(!motor.Frente); else Orden(q, x); }, f => HacerSticker(f), puente, serv) : null;
        Application.Run(); pulso.Stop(); aj.Guardar(); bib.Guardar(); motor.Dispose(); foreach (var c in pegas.Values.Concat(todas)) c.Dispose(); return 0;
    }
    static string Corta(string s, int n) => s.Length > n ? s[..(n - 1)] + "…" : s;

    static int Probar(string[] args, string que, string dir)
    {
        try
        {
            switch (que)
            {
                case "compilar": { using var lz = new Luz(); Parallel.For(0, Luz.Estilos.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => lz.Compila(i)); using var f1 = new Fondo(lz); using var d1 = new Dibujo(lz.Dev); using var l1 = new Letrero(lz, d1); using var c1 = new Cristal(lz); using var v1 = new LetraViva(lz, d1); string so = Path.Combine(AppContext.BaseDirectory, "sombras"); Directory.CreateDirectory(so); foreach (var u in Luz.Usados.Keys) { string de = Path.Combine(Ajustes.Carpeta, "cache", u), a = Path.Combine(so, u); if (!File.Exists(a) && File.Exists(de)) File.Copy(de, a); } foreach (var v in Directory.GetFiles(so, "*.cso")) if (!Luz.Usados.ContainsKey(Path.GetFileName(v))) File.Delete(v); break; /* quedan solo los que se usan */ }
                case "volumen": File.WriteAllText(Path.Combine(dir, "volumen.txt"), $"{Intermedio.Volumen(args[2]):0.000}"); break;
                case "mivolumen": File.WriteAllText(Path.Combine(dir, "mivolumen.txt"), Fotos.MiVolumen(args[2])); break; case "viva": Fotos.Viva(dir, args[2..]); break; case "voces": Fotos.DeVoces(dir, args[2]); break; case "buscaletra": Fotos.BuscaLetra(dir, args[2]); break; case "azar": File.WriteAllText(Path.Combine(dir, "azar.txt"), Fotos.Azar(args[2])); break; case "cristal": Fotos.DeCristal(dir, args[2]); break;
                case "videos": { var sb = new System.Text.StringBuilder(); int di = 0, ot = 0, no = 0; foreach (var li in File.ReadAllLines(args[2])) { var p = li.Split('|'); if (p.Length < 2) continue; var (u, qu) = Clip.Buscar(p[0], p[1], true).GetAwaiter().GetResult(); if (u == null) no++; else if (qu == "") di++; else ot++; sb.AppendLine($"{(u == null ? "SIN VIDEO" : qu == "" ? "EL SUYO  " : "ARTISTA  ")} {p[0]} - {p[1]}{(string.IsNullOrEmpty(qu) ? "" : "  =>  " + qu)}"); } sb.AppendLine($"el suyo {di}, otro del artista {ot}, sin video {no}"); File.WriteAllText(Path.Combine(dir, "videos.txt"), sb.ToString()); break; }
                case "oido": File.WriteAllText(Path.Combine(dir, "oido.txt"), Fotos.PruebaOido()); break; case "luz": Fotos.Hacer(dir); break; case "fondo": Fotos.FondoVivo(dir, args[2]); break; case "letras": Fotos.Letras(dir); break; case "repros": Fotos.Repros(dir); break; case "efectos": Fotos.Efectos(dir, args[2]); break; case "invalidos": File.WriteAllText(Path.Combine(dir, "invalidos.txt"), Fotos.Invalidos()); break;
                case "letra": var l = Letra.Buscar("Soda Stereo", "De Música Ligera", 0).GetAwaiter().GetResult(); File.WriteAllText(Path.Combine(dir, "letra.txt"), l == null ? "sin letra" : $"{l.Lineas.Count} lineas"); break;
                case "recorte": { var sw = Stopwatch.StartNew(); File.Copy(Recorte.Hacer(args[2]), Path.Combine(dir, "recorte.png"), true); File.WriteAllText(Path.Combine(dir, "recorte.txt"), $"{sw.ElapsedMilliseconds} ms"); break; }
                default: throw new ArgumentException("no conozco la prueba " + que);
            }
            return 0;
        }
        catch (Exception x) { File.WriteAllText(Path.Combine(dir, $"error_{que}.txt"), x.ToString()); return 1; }
    }

    static Icon Icono()
    {
        using var b = new Bitmap(32, 32); using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; for (int i = 0; i < 36; i++) { var v = Vector3.Lerp(Paleta.Propia[i * 5 / 36], Paleta.Propia[(i * 5 / 36 + 1) % 5], i * 5 / 36f % 1); using var p = new Pen(Paleta.Rgb(v), 5); g.DrawArc(p, 4.5f, 4.5f, 23, 23, i * 10, 12); } } return Icon.FromHandle(b.GetHicon());
    }
    static Icon DePortada(Bitmap m) { try { using var b = new Bitmap(32, 32); using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; Bitmap ch; lock (m) ch = new Bitmap(m, 32, 32); using var c = ch; using var t = new TextureBrush(c); using var p = new GraphicsPath(); p.AddArc(1, 1, 12, 12, 180, 90); p.AddArc(18, 1, 12, 12, 270, 90); p.AddArc(18, 18, 12, 12, 0, 90); p.AddArc(1, 18, 12, 12, 90, 90); p.CloseFigure(); g.FillPath(t, p); } return Icon.FromHandle(b.GetHicon()); } catch { return null; } }
}
