using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.Win32;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// Lo que una hoja necesita saber en cada cuadro.
public sealed class Momento { public Dibujo D; public Luz Luz; public ID3D11RenderTargetView Rtv; public ID2D1Bitmap1 Destino; public Oido O; public Vector3[] Pal; public Cancion C; public Letra L; public float Esc; public double Dt; public System.Func<LetraViva> Viva; public int Diseno; public Action<string, Action> Vidrio; /* pinta cristal de verdad con esa forma */ }

/// Base de las ventanas propias: controles dibujados a mano. La ventana mete clics, rueda y teclas; el hilo de dibujo los gasta.
public abstract class Hoja
{
    public abstract string Titulo { get; } public abstract int An { get; } public abstract int Al { get; }
    public Vector2 Vivo = new(-1, -1); /* la mueve la ventana */ protected Vector2 Raton; /* la de este cuadro, quieta mientras se dibuja */ public volatile bool Abajo; public readonly ConcurrentQueue<Vector2> Clics = new(); public readonly ConcurrentQueue<char> Teclas = new(); public int Rueda; public virtual bool Vitrina => false; /* esta llena de muestras que se mueven solas */ public virtual int Apartado => 0; public bool Tocada => Abajo || Rueda != 0 || !Clics.IsEmpty || !Teclas.IsEmpty; public volatile string Pide; // Pide: algo que solo puede hacer el hilo de ventanas (elegir archivo...)
    protected Dibujo d; protected bool Clic; protected Color tono; protected static readonly Color Fondo = Color.FromArgb(22, 21, 28); /* en los menus cambian con el traje del reproductor */ protected Color B = Color.White, Osc = Color.FromArgb(22, 17, 28), Placa = Color.FromArgb(44, 41, 54); protected Traje traje; string trajeDe = ""; double relojT; int agarrado = -1, id; protected float dy;
    protected void Antes(Momento m) { d = m.D; Clic = Clics.TryDequeue(out var q); Raton = Clic ? q : Vivo; id = 0; tono = Escritorio.Mezcla(Paleta.Rgb(m.Pal[1]), B, 0.10f); if (!Abajo && !Clic) agarrado = -1; if (Menu) Vestirse(m); m.Luz.Ctx.ClearRenderTargetView(m.Rtv, Vacio); } Vortice.Mathematics.Color4 Vacio => Menu ? new(0, 0, 0, 0) : new(Fondo.R / 255f, Fondo.G / 255f, Fondo.B / 255f, 1);

    // ---- los menus del reproductor: se despliegan desde su boton y se recogen ----
    public const float Mg = 14; public virtual bool Menu => false; public virtual bool Fija => false; /* no se recoge al pulsar fuera */ protected float abre; protected volatile bool cierra; volatile bool arriba; public bool Recogiendo => cierra; public void Recoge() => cierra = true; public virtual float Alto => Al - Mg * 2; public float Techo => arriba ? Al - Mg - Alto : Mg; protected virtual float Aw => An; protected virtual float Ah => Al;
    /// haciaArriba: debajo no cabe.
    public virtual void Desplegar(bool haciaArriba) { arriba = haciaArriba; abre = 0; cierra = false; while (Clics.TryDequeue(out _)) { } while (Teclas.TryDequeue(out _)) { } }
    void Vestirse(Momento m) { relojT += m.Dt; string k = m.Diseno + "|" + m.Pal[1] + m.Pal[3] + m.Pal[4]; if (k != trajeDe) { trajeDe = k; traje = Traje.De(m.Diseno, m.Pal); B = traje.Tinta; Osc = traje.SobreAcento; Placa = traje.Placa; } tono = traje.Acento; }
    /// Las esquinas del traje: rectas, redondas o de pastilla. l = el lado corto.
    protected float Esq(float r, float l) => traje == null || traje.Esquina == 1 ? r : traje.Esquina == 0 ? Math.Min(r, 2.5f) : l / 2; protected float EsqFoto(float r, float l) => traje == null ? r : traje.Redonda ? l / 2 : traje.Esquina == 0 ? 1.5f : r;
    /// Dibuja la caja a medio abrir y pone el origen en su esquina, tambien para el raton. Falso: todavia no hay nada que ver. cabeza = alto de la cabecera, para el detalle de cada traje.
    protected bool Hueco(Momento m, float cabeza)
    {
        abre += ((cierra ? 0 : 1) - abre) * (float)(1 - Math.Exp(-m.Dt * (cierra ? 20 : 15))); if (cierra && abre < 0.02f) Pide ??= "cerrar"; if (abre < 0.02f) { d.Empezar(m.Destino, m.Esc, false); return false; } if (!cierra && abre > 0.998f) abre = 1; float al = Alto, w = An - Mg * 2, h = MathF.Round(Math.Max(24, al * abre)), y0 = arriba ? Al - Mg - al : Mg, vy = arriba ? y0 + al - h : y0, cy = y0 - (arriba ? 0 : (al - h) * 0.35f), R = Math.Min(traje.R, h / 2); bool vi = traje.Vidrio && m.Vidrio != null; if (vi) m.Vidrio($"{w}|{h}|{vy}|{R}", () => m.D.Caja(Mg, vy, w, h, R, Color.White)); d.Empezar(m.Destino, m.Esc, false);
        for (int i = 5; i > 0; i--) if (!vi) d.Caja(Mg - i * 1.8f, vy - i * 1.8f + 3, w + i * 3.6f, h + i * 3.6f, R + i * 1.8f, Color.Black, 0.07f * abre);
        if (vi) d.Caja(Mg, vy, w, h, R, Color.FromArgb(18, 16, 26), 0.40f); else if (traje.Vidrio) { d.Caja(Mg, vy, w, h, R, Color.FromArgb(70, 68, 84), 0.97f); d.Marco(Mg + 1, vy + 1, w - 2, h - 2, R, Color.White, 0.45f, 1.5f); } else { d.Caja(Mg, vy, w, h, R, traje.Fondo); if (traje.Marco_) { float g = traje.Borde; d.Caja(Mg + g, vy + g, w - 2 * g, h - 2 * g, Math.Max(3, R - g * 0.8f), traje.Dentro); } d.Marco(Mg + .5f, vy + .5f, w - 1, h - 1, R, traje.Claro || traje.Marco_ ? Color.Black : Color.White, 0.14f, 1); } if (!arriba) traje.Encima?.Invoke(d, w);
        if (traje.Muesca > 0 && vy + h > cy + cabeza + 6) { d.Dc.PrimitiveBlend = PrimitiveBlend.Copy; foreach (float mx in new[] { Mg, Mg + w }) d.Punto(mx, cy + cabeza - 1, 8, Color.Transparent, 0); d.Dc.PrimitiveBlend = PrimitiveBlend.SourceOver; } d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(Mg + 1, vy + 1, Mg + w - 1, vy + h - 1), AntialiasMode.PerPrimitive); d.Correr(Mg, cy); Raton -= new Vector2(Mg, cy); traje.Adorno?.Invoke(d, w, cabeza, al, m.O, relojT); d.Vestir(traje.Letra, traje.K, traje.Todo, traje.Mayus); return true;
    }
    protected void Tapa() { d.Vestir(); d.Dc.PopAxisAlignedClip(); d.Correr(0, 0); }
    protected void Despues() { d.Acabar(); Clic = false; }
    protected bool Dentro(float x, float y, float w, float h) => new RectangleF(x, y, w, h).Contains(Raton.X, Raton.Y); protected bool Toca(float x, float y, float w, float h) => Clic && Dentro(x, y, w, h);
    protected void Cabeza(string s, float x, float y) => d.Texto(s, x, y, 400, 28, 19, 650, 0, B);
    protected bool Interruptor(float x, float y, bool v, bool fila = false) { bool en = fila || Dentro(x - 4, y - 4, 50, 30); d.Caja(x, y, 42, 22, 11, v ? tono : B, v ? 1 : en ? 0.24f : 0.16f); d.Punto(x + (v ? 31 : 11), y + 11, 8, v ? Osc : B, v ? 1 : 0.85f); return en && Clic ? !v : v; }
    protected bool Fila(string s, string sub, float x, float y, float w, bool v) { float h = sub == null ? 34 : 46; bool en = Dentro(x - 8, y - 2, w + 16, h); if (en) d.Caja(x - 8, y - 2, w + 16, h, 9, B, 0.045f); d.Texto(s, x, y + 3, w - 60, 22, 14, 500, 0, B, 0.92f); if (sub != null) d.Texto(sub, x, y + 23, w - 56, 18, 11.5f, 400, 0, B, 0.55f); return Interruptor(x + w - 42, y + (sub == null ? 4 : 10), v, en); }
    protected float Desliza(string s, float x, float y, float w, float v, float eti = 150, string valor = null, bool centro = false)
    {
        int yo = id++; float X = x + eti, W = w - eti - (valor != null ? 52 : 6); if (Toca(X - 8, y - 2, W + 16, 28)) agarrado = yo; if (agarrado == yo) v = Math.Clamp((Raton.X - X) / W, 0, 1); if (centro && MathF.Abs(v - 0.5f) < 0.03f) v = 0.5f;
        d.Texto(s, x, y, eti - 8, 24, 14, 500, 0, B, 0.85f); d.Caja(X, y + 10, W, 4, 2, B, 0.16f); if (centro) d.Caja(X + W * Math.Min(v, 0.5f), y + 10, W * MathF.Abs(v - 0.5f), 4, 2, tono); else d.Caja(X, y + 10, Math.Max(4, W * v), 4, 2, tono); d.Punto(X + W * v, y + 12, agarrado == yo ? 9 : 7.5f, B); if (valor != null) d.Texto(valor, X + W + 8, y, 46, 24, 12.5f, 500, 2, B, 0.7f); return v;
    }
    protected bool Pastilla(string s, float x, float y, float w, bool on, float h = 28) { bool en = Dentro(x, y, w, h); d.Caja(x, y, w, h, Esq(h / 2, h), on ? tono : B, on ? 1 : en ? 0.18f : 0.09f); d.Texto(s, x + 6, y, w - 12, h, 13, on ? 650 : traje?.Letra != null ? 600 : 500, 1, on ? Osc : B, on ? 1 : 0.85f); return en && Clic; }
    public static bool EnEnsayo; /* algo se abre fuera de Aureola */ public static Action Sale; protected static void Abrir(string url) { Sale?.Invoke(); if (EnEnsayo) { Diario.Apuntar("abriria " + url); return; } try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { Diario.Apuntar("abrir", e); } }
    public static void AbrirFuera(string url) => Abrir(url);
    public abstract void Pintar(Momento m); public virtual void Soltar() { }
}

/// Ajustes por pestanas. Luces, reproductores y letras se eligen viendolos en vivo.
public sealed partial class Panel : Hoja
{
    const int Lat = 168, Sube = 44, Ac = 620, Fc = 800; /* a la izquierda van los apartados; lo demas se dibuja corrido */ public override string Titulo => "Aureola"; public override int An => Lat + Ac; public override int Al => Fc - Sube; readonly Ajustes aj; readonly Biblioteca bib; public Voces Voces; readonly System.Collections.Generic.Dictionary<string, ID2D1Bitmap1> retratos = new(); float sube = -1, subeV; public Func<string> Estado = () => ""; public Func<string> Video = () => "", Sigue = () => ""; int pes; double guardar = -1; bool arranca = Arranca(); string antes; Sonidos sonAntes;
    static readonly string[] Pes = { "Luz", "Fondo", "Reproductor", "Letra", "Sonido", "Sistema", "Escenas", "", "", "Guía", "", "Karaoke", "Clips", "Luces reales", "Estilos", "Teléfono" }; static readonly int[] Fila_ = { 14, 0, 1, 6, 2, 3, 4, 11, 12, 13, 15, 5, 9 }; /* 7, 8 y 10 se abren desde otras */ // en que orden se ven
    public static readonly Vector3[][] Fijas = { null, Paleta.Propia, Paleta.Hex("#2ec4ff", "#5b6cff", "#9a6bff", "#38e0c8", "#4f9dff"), Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#ff3d6e"), Paleta.Hex("#7dff9b", "#2fd6a3", "#c8ff6b", "#3fc1ff", "#5affd8"), Paleta.Hex("#f2f4ff", "#c9d2ea", "#e9e2d8", "#b8c4dc", "#ffffff"), Paleta.Hex("#ff5fd2", "#b36bff", "#ff8ad8", "#7a5cff", "#ff4fa0") };
    sealed class Mini { public ID3D11Texture2D T; public ID3D11RenderTargetView R; public ID2D1Bitmap1 Dibuja, Lee; public ID3D11Texture2D C; } Mini[] mr, ml, mk, mv; Escritorio em; Letrero lm; int turno; double reloj; Cancion muestra; readonly Letra frase = Letra.Leer("[00:00.40]" + Di("tu letra suena así") + "\n[00:03.60]");
    public Panel(Ajustes a, Biblioteca b) { aj = a; bib = b; }
    public Oreja Ore; public void Ver(int p) => pes = p; public override bool Vitrina => pes is 0 or 2 or 3 or 6 or 14; public override int Apartado => pes;

    Mini Nueva(Momento m, int w, int h)
    {
        var x = new Mini(); var de = m.Luz.Dev; x.T = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget)); x.R = de.CreateRenderTargetView(x.T); using var s = x.T.QueryInterface<IDXGISurface>(); x.Dibuja = m.D.Destino(s);
        x.C = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.ShaderResource)); using var s2 = x.C.QueryInterface<IDXGISurface>(); x.Lee = m.D.Leible(s2); m.Luz.Ctx.ClearRenderTargetView(x.R, new Vortice.Mathematics.Color4(0, 0, 0, 0)); m.Luz.Ctx.CopyResource(x.C, x.T); return x;
    }
    public override void Pintar(Momento m)
    {
        Antes(m); var crudo = Raton; Raton.X -= Lat; Raton.Y += Sube; if (idAbre && pes != 3) idAbre = false; float e = m.Esc; reloj += m.Dt; turno++; string q0 = Todo(); if (pes is not (13 or 14)) while (Teclas.TryDequeue(out _)) { }
        if (pes == 0)
        {   // Las 28 luces, vivas.
            var a = new AjusteLuz { Grosor = 0.75f, Brillo = 0.75f, Chispas = 1 }; float pr = m.Luz.Presencia; m.Luz.Presencia = 1; for (int i = 0; i < Luz.Estilos.Length; i++) { if (!m.Luz.Preparar(i)) continue; var (x, y) = Celda(i, 6, 90, 52, 74); a.Estilo = i; int w = (int)(90 * e), h = (int)(52 * e); m.Luz.Pintar(m.Rtv, w, h, 0, 0, w, h, 0.085f * e, a, m.O, (int)((x + Lat) * e), (int)((y - Sube) * e), true); } m.Luz.Presencia = pr; m.Luz.Ctx.OMSetBlendState(null);
        }
        else if (pes == 2) { mr ??= Enumerable.Range(0, Escritorio.Disenos.Length).Select(_ => Nueva(m, (int)(132 * e), (int)(66 * e))).ToArray(); mk ??= Enumerable.Range(0, Escritorio.Relojes.Length).Select(_ => Nueva(m, (int)(132 * e), (int)(45 * e))).ToArray(); em ??= new Escritorio(); int i = turno % mr.Length; muestra ??= new Cancion { App = "Aureola", Titulo = Di("Tu canción"), Artista = Di("Tu artista"), Duracion = 200, Pos = 70, Sonando = true, Serie = 1 }; m.D.Empezar(mr[i].Dibuja, 0.132f * e); em.Reproductor(m.D, m.C ?? muestra, m.O, m.Pal, i, m.Dt); m.D.Acabar(); m.Luz.Ctx.CopyResource(mr[i].C, mr[i].T); int j = turno / 5 % mk.Length; m.D.Empezar(mk[j].Dibuja, 0.1737f * e); em.Reloj(m.D, DateTime.Now, m.Pal, j); m.D.Acabar(); m.Luz.Ctx.CopyResource(mk[j].C, mk[j].T); }
        else if (pes == 3) { ml ??= Enumerable.Range(0, Letrero.Looks.Length).Select(_ => Nueva(m, (int)(110 * e), (int)(39 * e))).ToArray(); lm ??= new Letrero(m.Luz, m.D); int enc = -1; for (int i = 0; i < ml.Length; i++) { var (x, y) = Celda(i, 5, 110, 39, 57); if (Dentro(x, y, 110, 52)) enc = i; } void Una(int i, double t) { lm.Olvidar(); lm.Mini(ml[i].R, (int)(110 * e), (int)(39 * e), 0.0917f * e, frase, t, i, m.Pal, m.O); m.Luz.Ctx.CopyResource(ml[i].C, ml[i].T); } Una(turno % ml.Length, 2.6); if (enc >= 0) Una(enc, 0.4 + reloj % 2.6); }
        else if (pes == 6)
        {   // Todas, moviendose. Cuatro por cuadro, y la que tiene el raton encima, siempre.
            mv ??= Enumerable.Range(0, LetraViva.Escenas.Length).Select(_ => Nueva(m, (int)(135 * e), (int)(76 * e))).ToArray(); var lv = m.Viva(); void Una(int i) { lv.Muestra(mv[i].R, (int)(135 * e), (int)(76 * e), i, 0.3 + (reloj + i * 0.77) % (LetraViva.MuestraDura - 0.5), m.Pal, m.O, m.C); m.Luz.Ctx.CopyResource(mv[i].C, mv[i].T); } for (int q = 0; q < 4; q++) Una((turno * 4 + q) % mv.Length); for (int i = 0; i < mv.Length; i++) { var (x, y) = Celda(i, 4, 135, 76, 97, 92); if (Dentro(x, y, 135, 94)) Una(i); }
        }

        else if (pes == 11) AntesKaraoke(m); else if (pes == 12) AntesClips(m); else if (pes == 14) AntesEstilos(m);

        d.Empezar(m.Destino, e, false); var corrido = Raton; Raton = crudo; d.Caja(0, 0, Lat - 10, Al, 0, B, 0.03f); for (int f = 0; f < Fila_.Length; f++) { int i = Fila_[f]; bool on = pes == i || (pes is 7 or 8) && i == 6 || pes == 10 && i == 5, en = Dentro(12, 18 + f * 40, Lat - 34, 36); if (on || en) d.Caja(12, 18 + f * 40, Lat - 34, 36, 10, on ? tono : B, on ? 1 : 0.06f); d.Texto(Di(Pes[i]), 26, 18 + f * 40, Lat - 56, 36, 14.5f, on ? 650 : 500, 0, on ? Osc : B, on ? 1 : 0.85f); if (en && Clic) { pes = i; Clic = false; } } AvisoVersion(); d.Correr(Lat, -Sube); Raton = corrido;
        switch (pes) { case 0: PLuz(); break; case 1: PFondo(m); break; case 2: PRepro(); break; case 3: PLetra(m); break; case 4: PSonido(); break; case 6: PEscenas(); break; case 7: PQuien(m); break; case 8: PComo(); break; case 9: PGuia(); break; case 10: PApps(); break; case 11: PKaraoke(); break; case 12: PClips(m); break; case 13: PLuces(m); break; case 14: PEstilos(m); break; case 15: PTelefono(); break; default: PSistema(); break; }
        Despues(); if (Todo() != q0) guardar = 0.5; if (guardar > 0 && (guardar -= m.Dt) <= 0) aj.Guardar();
    }
    string Todo() => System.Text.Json.JsonSerializer.Serialize(aj);
    static (int, int) Celda(int i, int col, int w, int h, int alto, int y0 = 66) => (22 + i % col * ((576 - col * w) / (col - 1) + w), y0 + i / col * alto);
    void Marcar(int x, int y, int w, int h, bool s, bool en, string nom, float r = 9) { d.Marco(x, y, w, h, r, s ? tono : B, s ? 1 : en ? 0.45f : 0.12f, s ? 2 : 1); if (nom != null) d.Texto(Di(nom), x - 6, y + h + 1, w + 12, 18, 11.5f, s ? 700 : 450, 1, B, s ? 1 : 0.7f); }

    void PLuz()
    {
        for (int i = 0; i < Luz.Estilos.Length; i++) { var (x, y) = Celda(i, 6, 90, 52, 74); d.Marco(x - 4, y - 4, 98, 60, 13, Fondo, 1, 8); } // esquinas redondas para las muestras
        for (int i = 0; i < Luz.Estilos.Length; i++) { var (x, y) = Celda(i, 6, 90, 52, 74); bool en = Dentro(x, y, 90, 70); Marcar(x, y, 90, 52, aj.Estilo == i && aj.LuzOn, en, Luz.Estilos[i]); if (en && Clic) { aj.Estilo = i; aj.LuzOn = true; } }
        float y0 = 446; aj.LuzOn = Fila(Di("Luz encendida"), null, 22, y0, 576, aj.LuzOn); aj.Grosor = Desliza(Di("Grosor"), 22, y0 + 40, 576, aj.Grosor); aj.Brillo = Desliza(Di("Brillo"), 22, y0 + 72, 576, aj.Brillo); aj.Chispas = Desliza(Di("Cantidad de formas"), 22, y0 + 104, 576, aj.Chispas);
        d.Texto(Di("Dónde"), 22, y0 + 142, 100, 28, 14, 500, 0, B, 0.85f); string[] z = { Di("Todo"), Di("Abajo"), Di("Arriba"), Di("Esquinas"), Di("Lados") }; for (int i = 0; i < 5; i++) if (Pastilla(z[i], 172 + i * 86, y0 + 142, 80, aj.Zona == i)) aj.Zona = i;
        d.Texto(Di("Colores"), 22, y0 + 184, 100, 28, 14, 500, 0, B, 0.85f); if (Pastilla(Di("De la portada"), 172, y0 + 184, 122, aj.Colores == 0)) aj.Colores = 0; for (int i = 1; i < Fijas.Length; i++) { float x = 306 + (i - 1) * 44; for (int k = 0; k < 5; k++) { float a = k * MathF.Tau / 5; d.Punto(x + 14 + MathF.Cos(a) * 6.5f, y0 + 198 + MathF.Sin(a) * 6.5f, 5, Paleta.Rgb(Fijas[i][k])); } bool en = Dentro(x - 4, y0 + 180, 36, 36); if (aj.Colores == i || en) d.Marco(x - 2, y0 + 182, 32, 32, 16, aj.Colores == i ? tono : B, aj.Colores == i ? 1 : 0.35f, 2); if (en && Clic) aj.Colores = i; }
        aj.SoloMusica = Fila(Di("Oír solo la música"), Di("Ignora llamadas, juegos y avisos"), 22, y0 + 226, 576, aj.SoloMusica); aj.ApagarEnJuegos = Fila(Di("Apagar a pantalla completa"), null, 22, y0 + 276, 576, aj.ApagarEnJuegos);
    }
    void PFondo(Momento m)
    {
        Cabeza(Di("Detrás de los iconos"), 22, 66); if (Pastilla(Di("Traer al frente   Ctrl + Alt + F"), 382, 66, 216, false)) Pide = "frente"; string[] n = { Di("Tu fondo de Windows"), Di("Videoclip de la canción"), Di("Portada en movimiento"), Di("Un video tuyo"), Di("Letra en movimiento") }, s = { Di("Aureola no toca el fondo"), Di("El avance oficial de 30 s; si no hay ninguno, la portada en movimiento"), Di("Los colores de la portada fluyen con la música"), aj.FondoVideo == "" ? Di("Elige un archivo de video") : System.IO.Path.GetFileName(aj.FondoVideo), Di("La letra llena la pantalla, con los colores de cada portada") };
        const float M4 = 62; for (int i = 0; i < 5; i++) { float y = 106 + i * 62; bool en = Dentro(22, y, 576, 54), on = aj.Fondo == i; d.Caja(22, y, 576, 54, 12, B, on ? 0.11f : en ? 0.075f : 0.04f); d.Aro(48, y + 27, 9, on ? tono : B, on ? 1 : 0.35f, 2); if (on) d.Punto(48, y + 27, 5, tono); d.Texto(n[i], 74, y + 7, 420, 22, 15, 600, 0, B); d.Texto(s[i], 74, y + 28, 440, 18, 12, 400, 0, B, 0.6f); if (i == 3 && Pastilla(Di("Elegir…"), 506, y + 13, 80, false)) Pide = "video"; else if (en && Clic) { if (i == 3 && aj.FondoVideo == "") Pide = "video"; else aj.Fondo = i; } }
        if (aj.Fondo == 4) { int van = LetraViva.Escenas.Length - aj.EscenasFuera.Count; d.Texto(van == LetraViva.Escenas.Length ? Dif($"Se turnan las {van} escenas.") : van == 1 ? Di("Sale siempre la misma escena.") : Dif($"Se turnan {van} de {LetraViva.Escenas.Length} escenas."), 22, 432, 300, 28, 14, 500, 0, B, 0.92f); if (Pastilla(Di("Elegir las escenas…"), 438, 432, 160, true)) pes = 6; aj.LetraSola = Fila(Di("Solo la letra"), Di("El reproductor y el reloj se esconden, y salen al mover el ratón en el escritorio"), 22, 472, 576, aj.LetraSola); d.Texto(Di("Cada palabra se calcula por sílabas: las letras solo traen el tiempo de cada línea."), 22, 524, 576, 18, 12, 400, 0, B, 0.5f); }
        else { aj.FondoOscuro = Desliza(Di("Oscurecer"), 22, 370 + M4, 576, aj.FondoOscuro); aj.VideoArtista = Fila(Di("Si no tiene video, poner otro del mismo artista"), null, 22, 402 + M4, 576, aj.VideoArtista); } string vq = Video(); if (m.C != null && aj.Fondo == 1) { d.Caja(22, 442 + M4, 576, 74, 12, B, 0.045f); d.Texto(vq == "" ? Di("Buscando video…") : vq, 36, 449 + M4, 548, 22, 13.5f, 600, 0, B, 0.92f); if (Pastilla(Di("Otro video"), 36, 478 + M4, 100, false)) Pide = "otro-video"; if (Pastilla(Di("Poner un video mío a esta canción…"), 144, 478 + M4, 250, false)) Pide = "video-cancion"; if (Clip.Elegido(m.C) && Pastilla(Di("Quitar elección"), 402, 478 + M4, 130, false)) Pide = "video-quitar"; }
        d.Texto(Di("Para buscar videos se mandan los nombres de los artistas al buscador público de Apple."), 22, 526 + M4, 576, 18, 12, 400, 0, B, 0.5f); Cabeza("Stickers", 22, 566 + M4); d.Texto(Di("Cualquier imagen: se le quita el fondo en esta PC, sin subirla a ningún lado."), 22, 594 + M4, 576, 20, 12.5f, 400, 0, B, 0.6f); if (Pastilla(Di("Agregar imagen…"), 22, 624 + M4, 150, true, 32)) Pide = "sticker"; if (aj.Stickers.Count > 0 && Pastilla(Dif($"Quitar todos ({aj.Stickers.Count})"), 184, 624 + M4, 150, false, 32)) aj.Stickers = new(); string es = Estado(); if (es != "") d.Texto(es, 350, 624 + M4, 248, 32, 12.5f, 500, 0, tono); d.Texto(Di("Arrástralo para moverlo. La rueda cambia el tamaño, y con Mayús lo gira. Clic derecho para más."), 22, 666 + M4, 576, 20, 12, 400, 0, B, 0.5f);
    }
    void PEscenas()
    {
        int N = LetraViva.Escenas.Length, van = N - aj.EscenasFuera.Count; d.Texto(van == N ? Di("Salen todas, barajadas en cada canción. Pulsa una para quitarla.") : van == 1 ? Di("Solo sale una. Pulsa otras para sumarlas.") : Dif($"Salen {van} de {N}, barajadas en cada canción."), 22, 58, 470, 28, 13, 450, 0, B, 0.75f); if (Pastilla(Di("Todas"), 518, 52, 80, van == N)) aj.EscenasFuera = new();
        for (int i = 0; i < N; i++)
        {
            var (x, y) = Celda(i, 4, 135, 76, 97, 92); bool en = Dentro(x, y, 135, 94), on = !aj.EscenasFuera.Contains(i); d.Caja(x, y, 135, 76, 9, B, 0.05f); if (mv != null) d.Dc.DrawBitmap(mv[i].Lee, new Vortice.RawRectF(x, y, x + 135, y + 76), on || en ? 1 : 0.28f, BitmapInterpolationMode.Linear, null); d.Marco(x - 4, y - 4, 143, 84, 13, Fondo, 1, 8);
        }
        for (int i = 0; i < N; i++)
        {   // los nombres, encima de los marcos que redondean
            var (x, y) = Celda(i, 4, 135, 76, 97, 92); bool en = Dentro(x, y, 135, 94), on = !aj.EscenasFuera.Contains(i), solo = en && Dentro(x + 63, y + 50, 68, 22); Marcar(x, y, 135, 76, on, en, LetraViva.Escenas[i], 9);
            if (en) { d.Caja(x + 63, y + 50, 68, 22, 11, Osc, 0.78f); d.Texto(Di("Solo esta"), x + 63, y + 50, 68, 22, 11.5f, solo ? 700 : 500, 1, B); } if (en && Clic) { if (solo) aj.EscenasFuera = LetraViva.Solo(i); else if (!on) aj.EscenasFuera = aj.EscenasFuera.Where(k => k != i).ToList(); else if (van > 1) aj.EscenasFuera = aj.EscenasFuera.Append(i).OrderBy(k => k).ToList(); }
        }
        d.Texto(Di("Dueto: cada cantante de su lado, con su foto y su parte."), 176, 576, 424, 20, 12.5f, 500, 0, B, 0.85f); d.Texto(Voces?.Estado ?? "", 176, 597, 424, 20, 12, 400, 0, tono, 0.95f); if (Pastilla(Di("Quién canta…"), 176, 624, 120, false)) { pes = 7; sube = -1; } if (Pastilla("How Duet works", 304, 624, 128, false)) pes = 8; if (Voz.Falta && Pastilla(Di("Bajar Visual C++"), 440, 624, 140, true)) Abrir(Voz.Bajar);
        if (aj.Fondo != 4) { d.Texto(Di("Para verlas detrás de los iconos:"), 22, 694, 300, 32, 14, 500, 0, B, 0.92f); if (Pastilla(Di("Usar la letra en movimiento"), 378, 694, 220, true, 32)) aj.Fondo = 4; } else aj.LetraSola = Fila(Di("Solo la letra"), Di("El reproductor y el reloj se esconden, y salen al mover el ratón en el escritorio"), 22, 684, 576, aj.LetraSola); if (aj.Fondo == 4) aj.Acomodar = Fila(Di("Poner el reproductor en la esquina"), null, 22, 734, 576, aj.Acomodar);
    }
    // El aviso de como funciona Dueto, en ingles. # titulo, - punto. Si cambia lo que hace Dueto, cambia esto.
    const string Como = @"Duet is an automatic estimate, so some lines may show up under the wrong singer.
# How it works
- Finding the singers: for songs credited to two or more artists, Aureola looks up the song in Deezer's public catalog to get each singer's name and photo.
- Learning each voice: it downloads up to five 30-second previews of each artist's solo songs from Deezer (or Apple, if Deezer has too few), turns them into a voice profile, which is a list of numbers, and deletes the clips.
- Matching each line: the lyrics and their timing come from LRCLIB. While the song plays, Aureola separates the vocals from the music and compares each line with those profiles. In automatic mode, a line can change sides once while it is being sung, if the match is clear.
# What to expect
- The first play is the least accurate. Lines it has already heard are remembered for next time.
- Similar voices, two people singing at once, backing vocals, very short lines and badly timed lyrics can all confuse it.
- Songs without timed lyrics can't be matched, and a group credited under one name counts as one voice.
- To fix a line, open “Who sings…”. In “Manual” mode, nothing moves on its own.
# Privacy
Audio is analyzed on this PC. It is never uploaded or saved. Aureola listens to your music app, not the microphone; if Windows can't isolate that app, it uses all of the PC's sound output. Only song details (artist, title and length) are sent to LRCLIB, Deezer and Apple. Voice profiles, photos and results stay in the app's data folder.
# Credits
Names, photos, previews and lyrics belong to their owners. Aureola is not affiliated with or endorsed by the artists, Deezer, Apple, LRCLIB or Spotify.";
    void PComo() { if (Pastilla(Di("‹  Escenas"), 22, 60, 100, false)) { pes = 6; return; } Cabeza("How Duet works", 136, 60); Escrito(Como, 100, Fc - 16); }

    // La guia, en los dos idiomas. Los nombres de los botones van como salen en la app en cada uno.
    const string GuiaEs = @"# Empezar
- Aureola vive junto al reloj de Windows. Un clic en su icono abre estos ajustes; con clic derecho sale el menú.
- Pon música en cualquier app: la luz del borde se mueve con ella y aparece el reproductor.
- Para elegir dónde suena la música, pulsa en el reproductor el botón con el nombre de la app: se despliega un menú con las plataformas. Los menús toman el aspecto del reproductor que tengas puesto. Si falta iniciar sesión, se abre sola su página; Aureola no ve tu contraseña.
- Al cambiar a YouTube Music o a Spotify desde otra plataforma, la canción que sonaba se busca allí y empieza de nuevo.
# Atajos
- Ctrl + Alt + A: ajustes. Ctrl + Alt + B: biblioteca.
- Ctrl + Alt + L: encender o apagar la luz. Ctrl + Alt + K: la letra.
- Ctrl + Alt + F: traer el fondo al frente, y quitarlo.
# Karaoke
- En Karaoke enciéndelo y pon una canción: Aureola quita la voz mientras suena, en tu PC. Lo que oyes va 1,2 segundos por detrás de la app, y la letra se ajusta sola.
- «Voz que queda» deja un poco de voz como guía. «Tono» sube o baja la canción para que te quede cómoda.
- «Cantar a pantalla completa» pone la letra en grande y avisa con una cuenta atrás antes de entrar. Se quita con Esc.
- Según la mezcla, puede quedar algún resto de voz o de coros.
# Clips
- En Clips eliges el trozo: pulsa la primera línea de la letra y la última. Escoge forma y escena, y «Guardar video».
- El video lleva la canción dentro, listo para subir. Con una plataforma, ese trozo suena una vez mientras se graba; no toques la canción hasta que termine. Luego vuelve a donde ibas.
- Si apagas «Con la canción» sale mudo, para ponerle el sonido desde TikTok o Instagram.
# Lo que sigue
- En el reproductor, «Canciones» y luego «Sigue» enseña la cola. Arrastra las tres rayas para cambiar el orden, quita con la × y pulsa una para saltar a ella.
- Con la cola de Spotify, al cambiar el orden es Aureola quien lleva la lista desde ahí.
# Tus listas
- Lo que escuchas en cualquier app aparece solo en la biblioteca, en «Escuchado», a los 20 segundos.
- El + de una canción la agrega a la lista que quieras, o a una nueva. En el reproductor, el botón «Canciones» abre lo que sigue, lo escuchado, lo que Spotify tiene para ti y tus listas. Ahí las abres y las pones, y con «+ Lista» guardas la que suena.
- «Para ti» sale de tu cuenta de Spotify y del lugar donde estés: tus mezclas, novedades y lo más oído de tu zona. Hace falta tener Spotify elegido.
- Para que suenen en Spotify sin entrar en él, elige Spotify en el menú del reproductor e inicia sesión en su ventana una vez. Aureola pone cada canción cuando acaba la anterior.
- Para copiar una lista de Spotify igual, pulsa «Copiar» en la sección Spotify, o el + junto a «Listas» y pega su enlace. «Poner al día» la vuelve a copiar tal como esté allí, y quita los cambios que le hiciste.
- Si una canción no está en Spotify, se salta. Con cuenta gratis, los anuncios suenan como siempre.
# Todo con un clic
- El botón de los mandos, en el reproductor, abre lo de cada momento: karaoke, efectos, traducción y clip.
- En Estilos, un clic cambia la luz, el reproductor, el reloj, la letra y los colores a la vez. «Volver al de antes» lo deshace.
- «Copiar el código del mío» lo copia para mandárselo a alguien; quien lo reciba usa «Pegar un código». Lleva solo el aspecto, nada tuyo.
# Desde el teléfono
- En Teléfono, enciende el control. En Android, abre la app de Aureola, entra en «Tu PC» y toca esta PC: aquí sale un número para aceptarla. Desde entonces se conectan solas, y aquí también ves y pausas lo que suena en el teléfono.
- Sin la app, o en iPhone, apunta la cámara al código: se abre una página con los mismos mandos.
- El teléfono y la PC tienen que estar en el mismo Wi-Fi. Si Windows pregunta, permite Aureola en redes privadas.
# Letra de oído
- En Letra, «Sacar de oído la que no encuentre» escribe la letra de las canciones que no la tienen publicada. Baja 190 MB la primera vez.
- Con tus archivos tarda más o menos la mitad de lo que dura la canción, o más si la PC está ocupada. Con una plataforma tiene que oírla casi entera, y la letra sale desde la segunda vez.
- Puede equivocarse en palabras. Todo pasa en esta PC: el sonido no se guarda ni se envía.
# Tu resumen
- En la biblioteca, «Tu resumen» cuenta lo que más escuchaste en la semana, el mes o el año, y guarda una imagen para compartir. Esos datos no salen de tu PC.
# Qué hay en cada apartado
- Luz: el estilo del borde, su grosor, brillo y colores, y en qué lados sale.
- Fondo: videoclip, portada, un video tuyo o la letra en movimiento, detrás de los iconos. También los stickers.
- Escenas: las formas de mostrar la letra en movimiento. Un clic quita o pone una, y «Solo esta» la deja fija. El reproductor se va solo a la esquina; si lo arrastras, se queda donde lo sueltes.
- Reproductor: el diseño, el reloj, el cristal, el volumen y la canción que sigue.
- Letra: el estilo y el tamaño. Si llega antes o después, ajústala con «−0,2 s» y «+0,2 s».
- Sonido: ecualizador y efectos para la app que esté sonando.
- Luces reales: teclado, ratón, placa y tiras LED con los colores de la canción. Usa OpenRGB, un programa gratis, y tiras con WLED. Al apagarlas, cada aparato vuelve a su modo.
- Sistema: idioma, iniciar con Windows y no salir en capturas ni grabaciones.
# Letra traducida
- En Letra, enciende «Traducir la letra» y elige el idioma. Sale debajo de cada línea, también en las escenas y en el karaoke.
- La primera vez baja ese idioma, unos 25 MB. Después traduce en tu PC, sin enviar la letra a ningún lado. Es una traducción automática: con jergas y juegos de palabras se equivoca.
# Fondo al frente
- Ctrl + Alt + F lo pone por delante de todo. Se quita con el mismo atajo, con Esc, con doble clic o al cambiar de app.
- Espacio pausa. Las flechas a los lados cambian de canción; arriba y abajo mueven el volumen. M silencia.
# Dueto
- En Fondo elige «Letra en movimiento», en Escenas marca «Dueto» y pon una canción de dos o más artistas.
- Si una línea sale del lado equivocado, entra en «Quién canta…» y pulsa el nombre. En «A mano» nada se mueve solo.
# Mover las cosas
- Reproductor: arrastra la portada. En «Órbita», los botones salen al poner el ratón encima y el anillo sirve para saltar a otra parte. Letra: arrástrala con los ajustes abiertos.
- Stickers: arrástralos. La rueda cambia el tamaño, Mayús + rueda los gira y el clic derecho da más opciones.
# Si algo no sale
- Sale algo que no es música, o falta tu app: en Sistema, «Qué cuenta como música» eliges qué apps pueden salir. Del navegador solo entran las canciones que traen su disco; «Canciones en el navegador» acepta también las que estén en los catálogos de Apple o Deezer.
- No hay letra: no todas las canciones tienen letra con tiempos.
- La luz no se mueve: en Luz, apaga «Oír solo la música» para que oiga todo el PC.
- Desaparece a pantalla completa: es por «Apagar a pantalla completa», en Luz.
- Para quitar Aureola: apaga «Iniciar con Windows», sal desde el menú y borra su carpeta.";
    const string GuiaEn = @"# Getting started
- Aureola lives next to the Windows clock. Click its icon to open these settings, or right-click it for the menu.
- Play music in any app: the light around the screen moves with it and the player shows up.
- To choose where music plays, click the button with the app's name on the player: a menu opens with every service, styled like the player you are using. If you are not signed in, its page opens by itself; Aureola never sees your password.
- When you switch to YouTube Music or Spotify from another service, Aureola looks for the current song there and starts it again.
# Shortcuts
- Ctrl + Alt + A: settings. Ctrl + Alt + B: library.
- Ctrl + Alt + L: light on or off. Ctrl + Alt + K: lyrics on or off.
- Ctrl + Alt + F: bring the background to the front, or put it back.
# Karaoke
- Turn it on in Karaoke and play a song: Aureola removes the vocals as it plays, on your PC. You hear it 1.2 seconds behind the app, and the lyrics adjust by themselves.
- “Vocals left in” keeps a little voice as a guide. “Pitch” raises or lowers the song to fit your range.
- “Sing in full screen” shows big lyrics and counts you in. Leave with Esc.
- Depending on the mix, some traces of the voice or backing vocals may remain.
# Clips
- In Clips, pick the part you want: click the first line of the lyrics and the last one. Choose a shape and a scene, then “Save video”.
- The video has the song inside, ready to post. With a streaming service, that part plays once while it is recorded; don't touch the song until it ends. Then it goes back to where you were.
- Turn off “With the song” to save it silent and add the sound from TikTok or Instagram.
# What's next
- On the player, “Songs” and then “Queue” shows what's coming. Drag the three lines to reorder, remove with ×, or click a song to jump to it.
- With Spotify's queue, once you change the order Aureola runs the list from there.
# Your playlists
- Whatever you listen to, in any app, shows up by itself in the library under “Played” after 20 seconds.
- The + next to a song adds it to any playlist, or to a new one. On the player, the “Songs” button opens the queue, what you played, what Spotify has for you and your playlists. Open and start them there, or use “+ Playlist” to save the current song.
- “For you” comes from your Spotify account and the place you are in: your mixes, new releases and what is popular near you. It needs Spotify as the chosen service.
- To hear them on Spotify without opening it, choose Spotify in the player's menu and sign in once in its window. Aureola starts each song when the previous one ends.
- To copy a Spotify playlist exactly, press “Copy” in the Spotify section, or press the + next to “Playlists” and paste its link. “Update” copies it again as it is on Spotify now, dropping any changes you made.
- Songs that are not on Spotify are skipped. With a free account, ads play as usual.
# One click for everything
- The sliders button on the player opens what you need right now: karaoke, effects, translation and clips.
- In Looks, one click changes the light, player, clock, lyrics and colors together. “Back to the last one” undoes it.
- “Copy my look's code” copies it so you can send it to someone; they use “Paste a code”. It only holds the look, nothing about you.
# From your phone
- In Phone, turn the control on. On Android, open the Aureola app, go to “Your PC” and tap this PC: a number appears here so you can accept it. From then on they connect by themselves, and you can also see and pause what the phone is playing.
- Without the app, or on iPhone, point the camera at the code: a page opens with the same controls.
- Your phone and PC must be on the same Wi-Fi. If Windows asks, allow Aureola on private networks.
# Lyrics by ear
- In Lyrics, “Write the ones it can't find by ear” writes the lyrics of songs that have none published. It downloads 190 MB the first time.
- With your own files it takes about half the length of the song, or longer if your PC is busy. With a streaming service it has to hear almost the whole song, and the lyrics show up from the second time.
- It can get words wrong. Everything happens on this PC: the sound is never saved or sent.
# Your recap
- In the library, “Your recap” shows what you played most this week, month or year, and saves an image to share. That data stays on your PC.
# What each section does
- Light: style, thickness, brightness, colors and which edges light up.
- Background: music video, cover art, your own video or moving lyrics, behind the desktop icons. Stickers too.
- Scenes: the ways to show moving lyrics. Click one to add or remove it, or use “Only this” to keep just that one. The player moves to the corner by itself; if you drag it, it stays where you drop it.
- Player: design, clock, glass effect, volume and next song.
- Lyrics: style and size. If lyrics come early or late, adjust them with “−0.2 s” and “+0.2 s”.
- Sound: equalizer and effects for whichever app is playing.
- Real lights: keyboard, mouse, motherboard and LED strips in the song's colors. It uses OpenRGB, a free program, and strips running WLED. When you turn them off, each device goes back to its own mode.
- System: language, start with Windows, and hide Aureola from screenshots and recordings.
# Translated lyrics
- In Lyrics, turn on “Translate lyrics” and choose the language. It shows under each line, in the scenes and in karaoke too.
- The first time, it downloads that language, about 25 MB. After that it translates on your PC and the lyrics are never sent anywhere. It is an automatic translation: slang and wordplay often come out wrong.
# Background in front
- Ctrl + Alt + F puts it over everything. Leave with the same shortcut, Esc, a double click, or by switching apps.
- Space pauses. Left and right change the song; up and down change the volume. M mutes.
# Duet
- In Background choose “Moving lyrics”, in Scenes turn on “Duet”, and play a song by two or more artists.
- If a line is on the wrong side, open “Who sings…” and click the name. In “Manual” mode, nothing moves on its own.
# Moving things
- Player: drag the cover. In “Orbit”, the buttons appear when you hover, and the ring jumps to another part of the song. Lyrics: drag them while the settings are open.
- Stickers: drag them. The wheel resizes, Shift + wheel rotates, and right-click shows more options.
# If something is missing
- Something that is not music shows up, or your app does not: in System, “What counts as music” lets you choose which apps count. From a browser, only songs that name their album are accepted; “Songs in the browser” also accepts songs found in the Apple or Deezer catalogs.
- No lyrics: not every song has timed lyrics.
- The light doesn't move: in Light, turn off “Listen to the music only” so it hears the whole PC.
- It disappears in full screen: that is “Turn off in full screen”, in Light.
- To remove Aureola: turn off “Start with Windows”, exit from the menu and delete its folder.";
    bool ingles = En;
    void PGuia() { Cabeza(ingles ? "How to use Aureola" : "Cómo usar Aureola", 22, 58); if (Pastilla("Español", 440, 58, 76, !ingles)) { ingles = false; subeT = 0; } if (Pastilla("English", 522, 58, 76, ingles)) { ingles = true; subeT = 0; } Escrito(ingles ? GuiaEn : GuiaEs, 100, Fc - 14); }

    /// Un texto largo con titulos (#) y puntos (-), partido en renglones una sola vez. Si no cabe, se baja con la rueda o arrastrando la barra.
    readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(string S, int Que)>> escritos = new(); string leyendo; float subeT, subeTV; bool tiraT; // Que: 0 texto, 1 titulo, 2 primer renglon de un punto, 3 los demas
    void Escrito(string tx, float top, float fin)
    {
        if (!escritos.TryGetValue(tx, out var l)) { l = escritos[tx] = new(); foreach (var li in tx.Split('\n')) { string s = li.Trim(); int q = s.StartsWith("# ") ? 1 : s.StartsWith("- ") ? 2 : 0; if (q > 0) s = s[2..]; float an = q == 2 ? 548 : 564; string r = ""; foreach (var p in s.Split(' ')) { string x = r == "" ? p : r + " " + p; if (d.Ancho(x, 13, q == 1 ? 650 : 400) > an) { l.Add((r, q)); if (q == 2) q = 3; r = p; } else r = x; } l.Add((r, q)); } }
        static float Paso(int q, bool primero) => (q == 1 ? primero ? 21 : 30 : q == 2 ? 20 : 17.5f); if (leyendo != tx) { leyendo = tx; subeT = subeTV = 0; } float tot = 0, alto = fin - top; for (int i = 0; i < l.Count; i++) tot += Paso(l[i].Que, i == 0); float max = Math.Max(0, tot - alto + 6); int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); subeT = Math.Clamp(subeT - ru * 0.75f, 0, max);
        if (max > 0) { float bh = Math.Max(40, alto * alto / tot), by = top + (alto - bh) * subeTV / max; if (Toca(596, top, 20, alto)) tiraT = true; if (!Abajo && !Clic) tiraT = false; if (tiraT) subeT = Math.Clamp((Raton.Y - top - bh / 2) / (alto - bh), 0, 1) * max; d.Caja(604, by, 4, bh, 2, B, tiraT ? 0.5f : 0.25f); } subeTV += (subeT - subeTV) * (float)Math.Min(1, 1 - Math.Exp(-0.016 * 16));
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top, Ac, fin), AntialiasMode.Aliased); float y = top - subeTV; for (int i = 0; i < l.Count; i++) { var (s, q) = l[i]; y += q == 1 && i > 0 ? 9 : q == 2 ? 2.5f : 0; if (y > top - 24 && y < fin) { if (q == 2) d.Punto(27, y + 9, 2, tono); d.Texto(s, q >= 2 ? 38 : 22, y, 576, 18, 13, q == 1 ? 650 : 400, 0, B, q == 1 ? 1 : i == 0 ? 0.95f : 0.76f); } y += q == 1 ? 21 : 17.5f; } d.Dc.PopAxisAlignedClip();
    }

    /// Quien canta cada linea, por si alguna quedo del lado equivocado.
    void PQuien(Momento m)
    {
        if (Pastilla(Di("‹  Escenas"), 22, 60, 100, false)) { pes = 6; return; } var du = Voces?.Ahora; var l = m.L; if (du == null || l == null || m.C?.Clave != du.Clave || du.Quien.Length < 2 || du.De.Length != l.Lineas.Count) { d.Texto(Voces?.Estado ?? "", 22, 110, 576, 24, 14, 500, 0, B, 0.85f); d.Texto(Di("Pon una canción cantada por dos o más artistas, con «Letra en movimiento» de fondo."), 22, 138, 576, 40, 13, 400, 0, B, 0.6f); return; }
        d.Texto(Voces.Estado, 136, 60, 462, 28, 13, 450, 0, B, 0.75f); int n = du.Quien.Length; float an = Math.Min(280, 576f / n - 8); Color De(int a) => (a & 1) == 0 ? tono : Escritorio.Mezcla(Paleta.Rgb(m.Pal[^1]), B, 0.35f); for (int a = 0; a < n; a++) { var q = du.Quien[a]; float x = 22 + a * (an + 8); d.Caja(x, 104, an, 64, 14, B, 0.05f); if (q.Foto != "" && !retratos.ContainsKey(q.Foto)) try { using var b = new Bitmap(q.Foto); using var c = new Bitmap(b, 112, 112); retratos[q.Foto] = d.Subir(c); } catch (Exception e) { Diario.Apuntar("retrato", e); retratos[q.Foto] = null; } if (q.Foto != "" && retratos[q.Foto] is { } f) d.Foto(f, x + 8, 112, 48, 48, 24); else d.Punto(x + 32, 136, 24, De(a), 0.5f); d.Aro(x + 32, 136, 25, De(a), 1, 2); d.Texto(q.Nombre, x + 68, 112, an - 76, 24, 15, 650, 0, B); d.Texto((a & 1) == 0 ? Di("a la izquierda") : Di("a la derecha"), x + 68, 135, an - 76, 20, 12, 400, 0, B, 0.55f); }
        if (Pastilla(Di("Automático"), 22, 176, 100, !du.AMano) && du.AMano) { Voces.AMano(false); Clic = false; } if (Pastilla(Di("A mano"), 128, 176, 84, du.AMano) && !du.AMano) { Voces.AMano(true); Clic = false; } d.Texto(du.AMano ? Di("Pulsa la línea donde entra el otro. Nada se mueve solo.") : Di("Reconoce las voces. Pulsa una línea para corregir solo esa."), 224, 176, 374, 28, 11.5f, 400, 0, B, 0.6f); const float top = 212, fila = 34; float alto = Fc - top - 54; var vi = Enumerable.Range(0, l.Lineas.Count).Where(i => l.Lineas[i].S.Trim() != "").ToList(); double t = m.C.Ahora + aj.Desfase; int va = vi.FindLastIndex(i => l.Lineas[i].T <= t); float max = Math.Max(0, vi.Count * fila - alto); int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (ru != 0) sube = Math.Clamp((sube < 0 ? subeV : sube) - ru * 0.75f, 0, max); float quiere = sube >= 0 ? sube : Math.Clamp(va * fila - alto * 0.4f, 0, max); subeV += (quiere - subeV) * (float)(1 - Math.Exp(-m.Dt * 10));
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top, Ac, top + alto), AntialiasMode.Aliased); for (int k = 0; k < vi.Count; k++) { int i = vi[k]; float y = top + k * fila - subeV; if (y < top - fila || y > top + alto) continue; int a = Math.Min(du.De[i], n - 1); bool ahora = k == va, sabe = du.AMano || du.H[i] != null || du.Fijo[i] >= 0, entra = k == 0 || du.De[vi[k - 1]] != du.De[i]; if (ahora) d.Caja(16, y + 1, 588, fila - 2, 9, B, 0.08f); d.Texto($"{(int)l.Lineas[i].T / 60}:{(int)l.Lineas[i].T % 60:00}", 22, y, 40, fila, 12, 450, 0, B, 0.4f); d.Texto(l.Lineas[i].S, 66, y, 372, fila, 13.5f, ahora ? 650 : 450, 0, B, ahora ? 1 : 0.8f); bool en = Raton.Y > top && Raton.Y < top + alto && Dentro(446, y + 4, 152, fila - 8); d.Caja(446, y + 4, 152, fila - 8, 13, De(a), sabe ? en ? 1 : 0.85f : en ? 0.5f : 0.22f); d.Texto(du.Quien[a].Nombre + (du.AMano ? entra ? Di("  ·  entra") : "" : du.Fijo[i] >= 0 ? Di("  ·  tuya") : ""), 452, y + 4, 140, fila - 8, 12.5f, 600, 1, sabe ? Osc : B, sabe ? 1 : 0.7f); if (en && Clic) { Voces.Corregir(i, (a + 1) % n); Clic = false; } }
        d.Dc.PopAxisAlignedClip(); if (Pastilla(Di("Olvidar y volver a escucharla"), 22, Fc - 44, 220, false)) Voces.Olvidar(); if (sube >= 0 && Pastilla(Di("Seguir la canción"), 458, Fc - 44, 140, false)) sube = -1; if (!du.AMano) d.Texto(Di("Apagado: aún sin oír"), 256, Fc - 44, 190, 28, 12, 400, 0, B, 0.45f);
    }
    void PRepro()
    {
        for (int i = 0; i < Escritorio.Disenos.Length; i++) { var (x, y) = Celda(i, 4, 132, 66, 92); bool en = Dentro(x, y, 132, 84), on = aj.Diseno == i && aj.Reproductor; d.Caja(x, y, 132, 66, 10, B, 0.05f); if (mr != null) d.Dc.DrawBitmap(mr[i].Lee, new Vortice.RawRectF(x, y, x + 132, y + 66), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 132, 66, on, en, Escritorio.Disenos[i], 10); if (en && Clic) { aj.Diseno = i; aj.Reproductor = true; } }
        aj.Reproductor = Fila(Di("Reproductor en el escritorio"), null, 22, 438, 330, aj.Reproductor); aj.Reloj = Fila(Di("Reloj"), null, 384, 438, 214, aj.Reloj); string no = Sigue(); aj.Vecinas = Fila(Di("La canción de antes y la que sigue"), no != "" ? no : Di("Junto al reproductor; púlsalas para ir a ellas"), 22, 472, 576, aj.Vecinas); for (int i = 0; i < Escritorio.Relojes.Length; i++) { int x = 22 + i * 83, y = 524; bool en = Dentro(x, y, 78, 62), on = aj.RelojEstilo == i && aj.Reloj; d.Caja(x, y, 78, 42, 8, B, 0.05f); if (mk != null) d.Dc.DrawBitmap(mk[i].Lee, new Vortice.RawRectF(x + 2, y + 8, x + 76, y + 33), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 78, 42, on, en, Escritorio.Relojes[i], 8); if (en && Clic) { aj.RelojEstilo = i; aj.Reloj = true; } }
        Cabeza(Di("Cristal"), 22, 600); d.Texto(Di("En Cristal, Vitrina, Tarjeta y Cápsula, en el reloj Cristal y en la letra Cristal liso."), 22, 626, 576, 20, 12, 400, 0, B, 0.5f); aj.Esmerilado = Desliza(Di("Esmerilado"), 22, 652, 576, aj.Esmerilado); aj.CristalClaro = Desliza(Di("Claridad"), 22, 684, 576, aj.CristalClaro);
        if (Pastilla(Di("Volver a su sitio"), 22, 730, 150, false)) { aj.ReproX = aj.ReproY = aj.LetraX = aj.LetraY = -1; Pide = "sitio"; } d.Texto(Di("Se mueve arrastrando la portada."), 186, 730, 190, 28, 12, 400, 0, B, 0.5f); aj.VolumenEnRepro = Fila(Di("Medidor de volumen"), null, 392, 728, 206, aj.VolumenEnRepro);
    }
    void PLetra(Momento m)
    {
        for (int i = 0; i < Letrero.Looks.Length; i++) { var (x, y) = Celda(i, 5, 110, 39, 57); bool en = Dentro(x, y, 110, 54); d.Caja(x, y, 110, 39, 8, B, 0.05f); if (ml != null) d.Dc.DrawBitmap(ml[i].Lee, new Vortice.RawRectF(x, y, x + 110, y + 39), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 110, 39, aj.LetraEstilo == i && aj.Letra, en, Letrero.Looks[i].Nombre, 8); if (en && Clic) { aj.LetraEstilo = i; aj.Letra = true; } }
        float y0 = 520; aj.Letra = Fila(Di("Letra sincronizada"), Di("Pide la letra a lrclib.net con el artista y el título"), 22, y0, 576, aj.Letra); aj.LetraEncima = Fila(Di("Letra por encima de las ventanas"), null, 22, y0 + 47, 576, aj.LetraEncima); aj.LetraNavegador = Fila(Di("También para videos del navegador"), Di("Envía el título del video que ves a lrclib.net y al buscador de Apple"), 22, y0 + 82, 576, aj.LetraNavegador); aj.Escuchar = Fila(Di("Sacar de oído la que no encuentre"), aj.Escuchar && Ore?.Estado is { Length: > 0 } oe ? oe : Di("La escucha en esta PC y la escribe. La primera vez baja 190 MB, y puede equivocarse en palabras"), 22, y0 + 130, 576, aj.Escuchar);
        d.Texto(Di("¿La letra llega antes o después? Ajústala para esta canción:"), 22, y0 + 182, 380, 28, 13, 450, 0, B, 0.8f); if (Pastilla(En ? "−0.2 s" : "−0,2 s", 400, y0 + 182, 62, false)) Pide = "letra-"; if (Pastilla(En ? "+0.2 s" : "+0,2 s", 468, y0 + 182, 62, false)) Pide = "letra+"; d.Texto($"{aj.Desfase:+0.0;-0.0;0} s", 536, y0 + 182, 62, 28, 13, 600, 2, B, 0.8f); aj.LetraTam = Desliza(Di("Tamaño"), 22, y0 + 215, 576, aj.LetraTam); Traduccion(22, y0 + 246, m); ListaDeIdiomas(292, y0 + 250);
    }
    void PSonido()
    {
        var s = aj.Sonido; aj.SonidoOn = Fila(Di("Efectos de sonido"), Di("Sobre la app que suena, sea cual sea. Al apagarlos, su volumen vuelve a como estaba"), 22, 62, 576, aj.SonidoOn); float x = 22, y = 120; foreach (var (n0, p) in Sonidos.Ajustados) { string n = Di(n0); float w = d.Ancho(n, 13, 600) + 26; if (x + w > 598) { x = 22; y += 34; } bool on = Igual(p, s); if (Pastilla(n, x, y, w, on && aj.SonidoOn)) { aj.Sonido = s = p.Copia(); aj.SonidoOn = !p.Plano; } x += w + 6; }
        y += 66; string[] f = { "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" }; for (int i = 0; i < 10; i++) { float cx = 48 + i * 58, h = 130; float v = 1 - (s.Eq[i] + 12) / 24; int yo = 100 + i; if (Toca(cx - 24, y - 6, 48, h + 12)) asa = yo; if (!Abajo && !Clic) asa = -1; if (asa == yo) { v = Math.Clamp((Raton.Y - y) / h, 0, 1); s.Eq[i] = MathF.Round((1 - v) * 24 - 12); aj.SonidoOn = true; } d.Caja(cx - 2, y, 4, h, 2, B, 0.14f); float cy = y + h * v, m = y + h / 2; d.Caja(cx - 2, Math.Min(cy, m), 4, MathF.Abs(cy - m), 2, tono); d.Punto(cx, cy, asa == yo ? 9 : 7.5f, B); d.Texto(f[i], cx - 24, y + h + 8, 48, 16, 11.5f, 500, 1, B, 0.6f); d.Texto($"{s.Eq[i]:+0;-0;0}", cx - 24, y - 24, 48, 16, 11, 500, 1, B, asa == yo ? 1 : 0.45f); }
        y += 168; string P(float v) => $"{v * 100:0}%"; float w2 = 280; s.Graves = Desliza(Di("Graves"), 22, y, w2, s.Graves, 92, P(s.Graves)); s.Sala = Desliza(Di("Sala"), 318, y, w2, s.Sala, 92, P(s.Sala)); s.Ancho = Desliza(Di("Amplitud"), 22, y + 34, w2, s.Ancho, 92, P(s.Ancho)); s.Tamano = Desliza(Di("Tamaño"), 318, y + 34, w2, s.Tamano, 92, P(s.Tamano)); s.Gira = Desliza(Di("Giro 8D"), 22, y + 68, w2, s.Gira, 92, P(s.Gira)); s.Eco = Desliza(Di("Eco"), 318, y + 68, w2, s.Eco, 92, P(s.Eco)); s.SinVoz = Desliza(Di("Quitar voz"), 22, y + 102, w2, s.SinVoz, 92, P(s.SinVoz)); s.Lofi = Desliza("Lo-fi", 318, y + 102, w2, s.Lofi, 92, P(s.Lofi)); s.Pared = Desliza(Di("Al lado"), 22, y + 136, w2, s.Pared, 92, P(s.Pared)); s.Nocturno = Desliza(Di("De noche"), 318, y + 136, w2, s.Nocturno, 92, P(s.Nocturno));
        float t = Desliza(Di("Tono"), 22, y + 176, 576, (s.Tono + 6) / 12, 92, $"{s.Tono:+0;-0;0}", true); s.Tono = MathF.Round(t * 12 - 6); float ve = Desliza(Di("Velocidad"), 22, y + 210, 576, (aj.Velocidad - 0.6f) / 0.8f, 92, $"{aj.Velocidad:0.00}×", true); aj.Velocidad = MathF.Round((0.6f + ve * 0.8f) * 100) / 100; d.Texto(Di("La velocidad solo cambia en la música que tocas desde Aureola. ") + Estado(), 22, y + 240, 576, 20, 12, 400, 0, B, 0.5f);
        if (sonAntes == null || !Igual(sonAntes, s)) { if (sonAntes != null && !s.Plano) aj.SonidoOn = true; sonAntes = s.Copia(); }
    }
    int asa = -1; static bool Igual(Sonidos a, Sonidos b) => a.Eq.AsSpan().SequenceEqual(b.Eq) && a.Graves == b.Graves && a.Sala == b.Sala && a.Tono == b.Tono && a.Ancho == b.Ancho && a.Gira == b.Gira && a.SinVoz == b.SinVoz && a.Pared == b.Pared && a.Radio == b.Radio && a.Lofi == b.Lofi && a.Eco == b.Eco && a.Nocturno == b.Nocturno && (a.Sala == 0 || a.Tamano == b.Tamano);
    void PSistema()
    {
        aj.TodasPantallas = Fila(Di("Luz en todas las pantallas"), null, 22, 66, 576, aj.TodasPantallas); aj.OcultaAlGrabar = Fila(Di("No salir en capturas ni grabaciones"), Di("Tú lo ves; en OBS, Medal o al compartir pantalla no aparece"), 22, 106, 576, aj.OcultaAlGrabar); aj.IconoPortada = Fila(Di("Portada en el icono junto al reloj"), null, 22, 158, 576, aj.IconoPortada); bool deP = Novedades.Mia.Contains("prueba"), q = Fila(deP ? Di("Iniciar con Windows (se cambia en la versión normal)") : Di("Iniciar con Windows"), null, 22, 198, 576, arranca); if (q != arranca && !deP) { arranca = q; Arrancar(q); }
        Cabeza(Di("Atajos"), 22, 256); string[,] a = { { "Ctrl + Alt + A", Di("Abrir este panel") }, { "Ctrl + Alt + B", Di("Abrir la biblioteca") }, { "Ctrl + Alt + L", Di("Encender o apagar la luz") }, { "Ctrl + Alt + K", Di("Encender o apagar la letra") }, { "Ctrl + Alt + F", Di("Traer el fondo al frente, y quitarlo") } }; for (int i = 0; i < 5; i++) { d.Caja(22, 292 + i * 36, 130, 28, 7, B, 0.08f); d.Texto(a[i, 0], 22, 292 + i * 36, 130, 28, 12.5f, 600, 1, B, 0.9f); d.Texto(a[i, 1], 168, 292 + i * 36, 400, 28, 14, 450, 0, B, 0.8f); }
        if (Pastilla(Di("Abrir la biblioteca"), 22, 492, 170, true, 32)) Pide = "biblioteca"; if (Pastilla(Di("Abrir la carpeta de datos"), 204, 492, 200, false, 32)) Abrir(Ajustes.Carpeta); if (Pastilla(Di("Qué cuenta como música"), 416, 492, 182, false, 32)) { pes = 10; Clic = false; }
        d.Texto(Di("Idioma"), 22, 548, 140, 30, 14, 500, 0, B, 0.85f); (string, string)[] le = { ("", Di("El de Windows")), ("es", "Español"), ("en", "English") }; for (int i = 0; i < 3; i++) if (Pastilla(le[i].Item2, 168 + i * 132, 548, 126, aj.Lengua == le[i].Item1, 30)) { aj.Lengua = le[i].Item1; Idioma.Poner(aj.Lengua); escritos.Clear(); ingles = En; }
        aj.AvisaVersion = Fila(Di("Avisar cuando haya una versión nueva"), Di("Pregunta a GitHub una vez al día. No manda nada tuyo"), 22, 598, 576, aj.AvisaVersion); d.Texto(Dif($"Tienes la {Novedades.Mia}"), 22, 656, 180, 30, 14, 600, 0, B, 0.92f); if (Pastilla(Di("Buscar una nueva"), 206, 657, 160, false, 28) && Nov != null) _ = Nov.Mirar(true); if (Nov?.Estado is { Length: > 0 } ne && !Nov.Trabaja) d.Texto(ne, 378, 657, 220, 28, 12.5f, 500, 0, tono);
    }
    /// Que apps pueden salir en el reproductor y en lo escuchado.
    void PApps()
    {
        if (Pastilla(Di("‹ Sistema"), 22, 62, 96, false)) { pes = 5; Clic = false; return; } Cabeza(Di("Qué cuenta como música"), 134, 62); d.Texto(Di("Solo lo que marques aquí sale en el reproductor y en «Escuchado»."), 22, 100, 576, 22, 13, 450, 0, B, 0.65f); aj.MusicaNavegador = Fila(Di("Canciones en el navegador"), Di("Mira en Apple y Deezer si es una canción publicada. Les envía el título y el artista"), 22, 134, 576, aj.MusicaNavegador); d.Caja(22, 190, 576, 1, 0, B, 0.12f);
        var l = aj.AppsVistas.OrderBy(x => x.Value == "musica" ? 0 : x.Value == "navegador" ? 1 : 2).ThenBy(x => x.Key).ToList(); if (l.Count == 0) d.Texto(Di("Las apps salen aquí cuando suenan por primera vez."), 22, 206, 576, 24, 14, 450, 0, B, 0.6f); float y = 202; foreach (var (no, que) in l.Take(10)) { bool ha = que == "musica", va = aj.Apps.TryGetValue(no, out bool x) ? x : ha; string sub = que == "navegador" ? va ? Di("Navegador: sale todo lo que suene en él, también videos") : Di("Navegador: solo canciones que traen su disco, como en las webs de música") : ha ? Di("App de música") : va ? Di("Sale aunque no sea una app de música") : Di("No parece una app de música"); bool n = Fila(no, sub, 22, y, 576, va); if (n != va) { var c = new System.Collections.Generic.Dictionary<string, bool>(aj.Apps); if (n == ha) c.Remove(no); else c[no] = n; aj.Apps = c; } y += 54; }
    }
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run"; static bool Arranca() { try { using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue("Aureola") != null; } catch { return false; } }
    static void Arrancar(bool si) { try { using var k = Registry.CurrentUser.CreateSubKey(Run); if (si) k.SetValue("Aureola", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("Aureola", false); } catch (Exception e) { Diario.Apuntar("arranque", e); } }
    public override void Soltar() { SoltarPaginas(); fotoC?.Dispose(); fotoC = null; fotoCs = -1; foreach (var f in retratos.Values) f?.Dispose(); retratos.Clear(); foreach (var g in new[] { mr, ml, mk, mv }) if (g != null) foreach (var x in g) { x.Dibuja.Dispose(); x.Lee.Dispose(); x.R.Dispose(); x.T.Dispose(); x.C.Dispose(); } mr = ml = mk = mv = null; em?.Dispose(); em = null; lm?.Dispose(); lm = null; }
}

/// La biblioteca: buscar, mi musica, listas, me gusta y lo escuchado.
/// Lo que comparten la biblioteca y la ventana de listas del reproductor: portadas, poner musica y elegir a que lista va una cancion.
public abstract class HojaMusica : Hoja
{
    protected readonly Biblioteca b; protected readonly Propio pr; protected readonly Servicio yt; protected double reloj; protected HojaMusica(Biblioteca b, Propio p, Servicio u) { this.b = b; pr = p; yt = u; }
    protected readonly Dictionary<string, (ID2D1Bitmap1 B, long Uso)> fotos = new(); readonly ConcurrentDictionary<string, Bitmap> llegan = new(); readonly HashSet<string> pedidas = new(); static readonly System.Threading.SemaphoreSlim cola = new(4); long uso;
    protected void Foto(string f, float x, float y, float l, float r)
    {
        if (fotos.TryGetValue(f ?? "", out var g) && g.B != null) { fotos[f] = (g.B, ++uso); d.Foto(g.B, x, y, l, l, r); return; } d.Caja(x, y, l, l, r, B, 0.08f); d.Punto(x + l * 0.42f, y + l * 0.64f, l * 0.10f, B, 0.3f); d.Caja(x + l * 0.48f, y + l * 0.28f, l * 0.05f, l * 0.37f, 1, B, 0.3f); d.Caja(x + l * 0.48f, y + l * 0.28f, l * 0.16f, l * 0.06f, 1, B, 0.3f); if (string.IsNullOrEmpty(f) || !pedidas.Add(f)) return;
        Task.Run(async () => { await cola.WaitAsync(); try { var i = await Biblioteca.Portada(f, 160); if (i != null) llegan[f] = i; } finally { cola.Release(); } });
    }
    protected void Reciben(Momento m) { foreach (var k in llegan.Keys.Take(3).ToArray()) if (llegan.TryRemove(k, out var bm)) { fotos[k] = (m.D.Subir(bm), ++uso); bm.Dispose(); } if (fotos.Count > 140) { var v = fotos.OrderBy(f => f.Value.Uso).First(); v.Value.B?.Dispose(); fotos.Remove(v.Key); pedidas.Remove(v.Key); } }
    public override void Soltar() { foreach (var f in fotos.Values) f.B?.Dispose(); fotos.Clear(); pedidas.Clear(); }
    protected static string Cara(Lista l) { if (l.Foto != "") return l.Foto; foreach (var p in l.P) if (p.Foto != "") return p.Foto; return ""; }
    protected static string Cuantas(int n) => n == 1 ? Di("1 canción") : Dif($"{n} canciones");
    protected void Mas(float x, float y, float r, bool en, float a = 1) { if (en) d.Punto(x, y, r + 6, B, 0.14f); d.Caja(x - r, y - 1, r * 2, 2, 1, B, a); d.Caja(x - 1, y - r, 2, r * 2, 1, B, a); }

    /// Pone una lista desde una cancion, o desde el principio. de = la lista de Spotify de la que es copia exacta: esa se pone tal cual y la lleva Spotify.
    protected void Poner(IEnumerable<Pista> l, Pista p, string nombre, bool azar = false, string de = "")
    {
        var c = l.Where(x => !x.Id.StartsWith("falta:")).ToList(); if (c.Count == 0) return; bool todas = p == null; p ??= c[0];
        if (!yt.EnSpotify || p.EsLocal && !azar || c.All(x => x.EsLocal)) { yt.Turno?.Soltar(); if (p.Suena || todas && c.Any(x => x.Suena)) { if (yt.Sonando) yt.Pausar(); pr.Azar = azar; pr.Tocar(yt.EnSpotify ? c.Where(x => x.EsLocal) : c, p.Suena ? p : c.First(x => x.Suena)); } else { pr.Seguir(false); yt.TocarPista(p); } return; }
        pr.Seguir(false); var q = todas && azar ? null : p; if (de == "") { yt.Turno.Poner(c, q, nombre, azar); return; } int i = l.ToList().IndexOf(p); string id = todas ? null : p.Sp != "" ? p.Sp : p.Id.StartsWith("sp:") ? p.Id[3..] : null; yt.Turno.Soltar();
        Task.Run(async () => { try { if (await yt.Pagina.PonerLista(de, id, i, azar) == false && yt.Pagina.Sesion != false) yt.Turno.Poner(c, q, nombre, azar); } catch (Exception e) { Diario.Apuntar("poner lista", e); } }); // si no se deja, cancion a cancion
    }
    protected void Poner(Lista l, Pista p, bool azar = false) { List<Pista> c; lock (b.K) c = l.P.ToList(); Poner(c, p, l.Nombre, azar, l.Tocada ? "" : l.De); }
    /// Es la que suena ahora mismo?
    protected bool Suena(Pista p) => yt.Turno?.Ahora is { } t ? t == p && yt.Sonando : p.EsYt ? yt.Sonando && p.Id[3..] == yt.SuenaV : p.Sp != "" && yt.EnSpotify ? yt.Sonando && p.Sp == yt.SuenaV : pr.Sonando && pr.Ahora?.Id == p.Id;

    // ---- elegir lista ----
    protected Pista eleg; string elegN; float elegS; Vector2 elegEn; protected bool Eligiendo => eleg != null; protected void Elegir(Pista p, float x, float y) { eleg = p; elegN = null; elegS = 0; elegEn = new(x, y); Clic = false; }
    /// Se queda con la tecla si se esta escribiendo el nombre de una lista nueva.
    protected bool ElegirTecla(char ch) { if (eleg == null) return false; if (elegN == null) { if (ch == 27) eleg = null; return ch == 27; } if (ch == 8) { if (elegN.Length > 0) elegN = elegN[..^1]; } else if (ch == 27) elegN = null; else if (ch == 13) { if (elegN.Trim() != "") { b.Agregar(b.Nueva(elegN), eleg); eleg = null; } elegN = null; } else if (!char.IsControl(ch) && elegN.Length < 40) elegN += ch; return true; }
    protected void ElegirDibuja()
    {
        if (eleg == null) return; List<(Lista L, bool Ya)> ls; lock (b.K) ls = b.T.Listas.Select(l => (l, Biblioteca.Esta(l, eleg))).ToList(); float w = Math.Min(270, Aw - 24), fila = 34, ve = Math.Min(7, ls.Count), h = 78 + ve * fila + 8, x = Math.Clamp(elegEn.X - w, 12, Aw - w - 12), y = Math.Clamp(elegEn.Y, 12, Math.Max(12, Ah - h - 12));
        int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); elegS = Math.Clamp(elegS - ru * 0.5f, 0, Math.Max(0, (ls.Count - ve) * fila)); d.Caja(x - 2, y + 2, w + 4, h + 6, 14, Color.Black, 0.4f); d.Caja(x, y, w, h, Esq(12, 24), Placa); d.Marco(x, y, w, h, Esq(12, 24), B, 0.16f, 1); d.Texto(Dif($"Agregar «{eleg.Titulo}» a"), x + 16, y + 8, w - 28, 24, 12.5f, 600, 0, B, 0.6f);
        bool nu = Dentro(x + 5, y + 36, w - 10, 32); d.Caja(x + 5, y + 36, w - 10, 32, Esq(8, 32), elegN != null || nu ? tono : B, elegN != null ? 0.22f : nu ? 0.18f : 0.06f); if (elegN == null) { Mas(x + 24, y + 52, 6, false, 0.9f); d.Texto(Di("Lista nueva…"), x + 42, y + 36, w - 60, 32, 13.5f, 600, 0, B); if (nu && Clic) { elegN = ""; Clic = false; } } else { d.Texto(elegN == "" ? Di("Nombre y Enter") : elegN, x + 18, y + 36, w - 40, 32, 13.5f, 550, 0, B, elegN == "" ? 0.45f : 1); if (reloj % 1 < 0.55) d.Caja(x + 19 + (elegN == "" ? -3 : Math.Min(w - 44, d.Ancho(elegN, 13.5f, 550))), y + 44, 1.6f, 16, 0.8f, tono); }
        float t = y + 74; d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(x, t, x + w, t + ve * fila), AntialiasMode.PerPrimitive); Lista a = null; for (int i = 0; i < ls.Count; i++) { float oy = t + i * fila - elegS; if (oy < t - fila || oy > t + ve * fila) continue; bool en = Dentro(x, oy, w, fila) && Raton.Y > t && Raton.Y < t + ve * fila; if (en) d.Caja(x + 5, oy + 1, w - 10, fila - 2, Esq(8, fila - 2), B, 0.10f); Foto(Cara(ls[i].L), x + 12, oy + 4, 26, EsqFoto(5, 26)); d.Texto(ls[i].L.Nombre, x + 48, oy, w - 92, fila, 13.5f, 500, 0, B, ls[i].Ya ? 0.55f : 0.95f); if (ls[i].Ya) d.Trazo(new Vector2[] { new(x + w - 30, oy + 17), new(x + w - 25, oy + 22), new(x + w - 16, oy + 12) }, false, tono, 1, 2.2f); if (en && Clic) a = ls[i].L; } d.Dc.PopAxisAlignedClip();
        if (a != null) { b.Agregar(a, eleg); eleg = null; } else if (Clic && !Dentro(x, y, w, h)) eleg = null; Clic = false;
    }

    // ---- copiar listas de Spotify ----
    protected static volatile string copia = ""; static int copiando; static double copiaHasta; protected static bool Copiando => copiando != 0; static readonly Stopwatch marcha = Stopwatch.StartNew(); protected static string Copia => copia != "" && (Copiando || marcha.Elapsed.TotalSeconds < copiaHasta) ? copia : "";
    protected static bool DeCuenta(string a) => a.Contains("tu cuenta") || a.Contains("your account"); /* ese aviso lleva el boton de abrir la ventana */
    protected static void Decir(string s) { copia = s; copiaHasta = marcha.Elapsed.TotalSeconds + 7; }
    /// Copia listas de Spotify una detras de otra: mismas canciones, mismo orden, mismo nombre y misma portada.
    protected void CopiarListas(List<ListaYt> l, Action<Lista> fin = null)
    {
        if (l.Count == 0 || System.Threading.Interlocked.Exchange(ref copiando, 1) == 1) return; Task.Run(async () =>
        {
            int bien = 0, mal = 0; string porque = ""; Lista ult = null; try { for (int i = 0; i < l.Count; i++) { var q = l[i]; string pre = l.Count > 1 ? Dif($"Copiando {i + 1} de {l.Count}: ") : Di("Copiando "); copia = pre + "«" + q.Titulo + "»…"; try { var x = await yt.Pagina.Leer(q.Id, null, v => copia = pre + "«" + q.Titulo + "», " + v); if (x.Entera) { ult = b.Copiar(q.Id, x); bien++; } else { mal++; porque = SpotifyWeb.Porque("a medias"); } } catch (Exception e) { mal++; porque = e.Message; Diario.Apuntar("copiar lista: " + e.Message); } } }
            finally { copia = mal == 0 ? bien == 1 ? Dif($"Copiada: {Cuantas(ult.P.Count)}, en el mismo orden.") : Dif($"{bien} listas copiadas.") : bien == 0 ? porque : Dif($"{bien} copiadas y {mal} no: {porque}"); Diario.Apuntar("copia de Spotify: " + copia); copiaHasta = marcha.Elapsed.TotalSeconds + 9; copiando = 0; } if (ult != null) fin?.Invoke(ult);
        });
    }
}

public sealed partial class HojaBiblioteca : HojaMusica
{
    public override string Titulo => Di("Aureola · Biblioteca"); public override int An => 940; public override int Al => 660; int sec; string q = "", hecha = null, nueva; Lista abierta; List<Pista> res = new(), vista = new(); float sube, subeV; double quieto, parp; int ver = -1; string claveVista = ""; volatile bool buscando; string cab = ""; Pista menu; Vector2 menuEn; float listasS; double borrar, dia;
    ListaYt ytL, ytHecha; volatile List<Pista> ytP = new(); volatile bool ytLee, ytFalta; volatile string ytMal = ""; string yf = "";
    public HojaBiblioteca(Biblioteca bi, Propio p, Servicio u, Ajustes a) : base(bi, p, u) { aj = a; } readonly Ajustes aj; public Volumen Vol; bool tirando; public void Ver(int s) { sec = s; abierta = null; sube = 0; } public void Ver(Lista l) { abierta = l; ytL = null; sube = subeV = 0; menu = null; }

    public bool Listo => ytL != null && ytHecha == ytL && !ytLee; public int DeYt => vista.Count(p => p.EsYt); public int Seccion => sec;
    public string Resumen() { var v = vista; return $"{v.Count} a la vista, {v.Count(p => p.EsYt)} de YouTube Music, {v.Count(p => p.Foto != "" && fotos.ContainsKey(p.Foto))} con portada cargada, primera «{v.FirstOrDefault()?.Titulo}» de {v.FirstOrDefault()?.Artista}, falta={ytFalta} mal={ytMal}"; }
    public void Escribir(string s) { foreach (char c in s) Teclas.Enqueue(c); }
    void Buscar(string t, bool artista = false) { string yo = t; hecha = t; buscando = true; cab = artista ? Dif($"Más de {t}") : Dif($"Resultados para «{t}»"); if (!artista && SpotifyWeb.Enlace(t) is { } en) { DeEnlace(en, yo); return; } Task.Run(async () =>
        {   // primero lo tuyo y el catalogo; las canciones completas de YouTube Music se suman en cuanto llegan
            if (yt.EnSpotify && !artista) { res = b.Locales(t); ver = -1; sube = subeV = 0; var sp = await yt.Buscar(t); if (hecha != yo) return; if (sp.Count > 0) { res = b.Locales(t).Concat(sp).ToList(); buscando = false; ver = -1; return; } } // en Spotify salen las suyas; el catalogo de Apple, solo si no contesta
            var y = artista ? Task.FromResult(new List<Pista>()) : yt.Buscar(t); var r = await b.Buscar(t, artista); if (hecha == yo) { res = r; buscando = false; ver = -1; sube = subeV = 0; }
            var z = await y; if (hecha == yo && z.Count > 0) { res = r.Where(p => p.EsLocal).Concat(z.Take(12)).Concat(r.Where(p => !p.EsLocal)).ToList(); ver = -1; }
        });
    }
    /// Un enlace pegado: una lista se abre para verla y copiarla; una cancion sale como resultado.
    void DeEnlace(string en, string yo)
    {
        if (en.StartsWith("track/")) { Task.Run(async () => { var p = await Rustify.Traer(en[6..]); if (hecha != yo) return; res = p == null ? new() : new() { p }; cab = Di("La canción de ese enlace"); buscando = false; ver = -1; }); return; } buscando = false; q = ""; hecha = null; if (!yt.EnSpotify) { copia = Di("Para abrir ese enlace, elige Spotify en Plataformas."); sec = 6; return; } sec = 5; abierta = null; AbrirYt(new ListaYt { Id = en, Titulo = en.StartsWith("album") ? Di("Disco de Spotify") : Di("Lista de Spotify") });
    }
    void TocarYt(Pista p, bool azar = false) { pr.Seguir(false); yt.TocarPista(p, sec == 5 ? ytL?.Id : null, azar); }
    /// Una fila pulsada: lo de una plataforma suena alli, lo tuyo aqui, y las listas propias siguen con la siguiente.
    void Pulsada(List<Pista> v, Pista p, bool azar = false) { if (sec == 5 && abierta == null && ytL != null) TocarYt(p, azar); else if (abierta != null) Poner(abierta, p, azar); else if (yt.EnSpotify && sec is 2 or 3 or 4) Poner(v, p, new[] { "", "", Di("Me gusta"), Di("Escuchado"), Di("Lo más oído") }[sec], azar); else if (p.EsLocal || p.Suena && !yt.EnSpotify) { yt.Turno?.Soltar(); if (yt.Sonando) yt.Pausar(); pr.Tocar(v, p); } else TocarYt(p, azar); }
    void AbrirYt(ListaYt l) { ytL = l; ytP = new(); yf = ""; ytMal = ""; ytFalta = false; sube = subeV = 0; ver = -1; if (!yt.Conectada) return; ytHecha = l; ytLee = true; Task.Run(async () => { try { bool todo = await yt.Abrir(l.Id, x => { if (ytL == l) { ytP = ytP.Concat(x).ToList(); ver = -1; } }); if (ytL == l) ytFalta = !todo; } catch (Exception e) { if (ytL == l) ytMal = e.Message; } finally { if (ytL == l) { ytLee = false; ver = -1; } } }); }
    static string Navegador() { try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"); string p = k?.GetValue("ProgId") as string ?? ""; return p.StartsWith("Brave") ? "brave" : p.StartsWith("MSEdge") ? "edge" : p.StartsWith("Opera") ? "opera" : p.StartsWith("Vivaldi") ? "vivaldi" : "chrome"; } catch { return "chrome"; } }
    string copiado = ""; double copiadoEn;

    /// Tus listas de YouTube Music, o como conectarlas la primera vez.
    void Rejilla(Momento m)
    {
        const float X = 234, W = 682; var l = yt.Listas; bool co = yt.Conectada; d.Texto(yt.Nombre, X, 24, 300, 32, 21, 650, 0, B); float fx = X + d.Ancho(yt.Nombre, 21, 650) - 146;
        if (!yt.Hondo) { var a = yt.Web.Ahora; d.Texto(yt.Web.Estado != "" ? yt.Web.Estado : Di("En esta plataforma la música se elige en su propia ventana. Al cerrarla sigue sonando."), X, 66, W, 26, 15, 450, 0, B, 0.8f); if (Pastilla(Di("Abrir la ventana"), X, 106, 160, true, 34)) yt.Web.Ensenar(); if (a != null) { Foto(a.Foto, X, 170, 220, 16); d.Texto(a.Titulo, X + 244, 214, W - 244, 34, 24, 700, 0, B); d.Texto(a.Artista, X + 244, 250, W - 244, 26, 16, 450, 0, B, 0.7f); } return; }
        bool sinC = yt.EnSpotify && yt.Sesion == false; d.Punto(fx + 168, 41, 4.5f, co && !sinC ? Color.FromArgb(84, 214, 164) : Color.FromArgb(255, 176, 87)); d.Texto(co ? sinC ? Di("Sin cuenta") : yt.Leyendo ? Di("Leyendo tus listas…") : yt.Anuncio && yt.Sonando ? Di("Suena un anuncio") : Di("Conectado") : yt.Dentro ? Di("Conectando…") : Di("Sin conexión con el navegador"), fx + 180, 28, 240, 26, 12.5f, 500, 0, B, 0.65f); if (co && !sinC && !yt.Leyendo && Pastilla(Di("Actualizar"), X + W - 100, 26, 100, false)) Task.Run(yt.Actualizar); if (yt.EnSpotify && l.Count > 0 && !Copiando && Pastilla(Di("Copiar todas"), X + W - 222, 26, 114, true)) { HashSet<string> mias; lock (b.K) mias = b.T.Listas.Where(z => z.Tocada).Select(z => z.De).ToHashSet(); CopiarListas(l.Where(z => !mias.Contains(z.Id)).ToList()); } // las que cambiaste no se pisan
        if (yt.Dentro && (yt.Web.Puesto?.Id == "sdk" ? yt.Sesion != true : l.Count == 0 && (!co || yt.Sesion == false))) { bool sdk = yt.Web.Puesto?.Id == "sdk"; d.Texto(yt.Web.Estado != "" ? yt.Web.Estado : !co && !sdk ? Dif($"Abriendo {yt.Nombre}…") : yt.EnSpotify ? Di("Entra con tu cuenta en la ventana de Spotify: hace falta para oír y para ver tus listas.") : sdk ? Di("Entra con tu cuenta de Spotify para ver tus listas.") : Di("Entra con tu cuenta para ver tus listas. Sin cuenta también puedes buscar y tocar."), X, 74, W, 26, 15, 450, 0, B, 0.85f); if ((co || sdk) && Pastilla(Di("Entrar con mi cuenta"), X, 112, 186, true, 34)) Entrar(); return; }
        if (l.Count == 0 && !co)
        {
            if (Pastilla(Di("Mejor tocar desde Aureola, sin navegador"), X + W - 300, 26, 300, true)) { yt.Web.Usar("ytm"); return; }
            string na = Navegador(), dir = na + "://extensions", car = System.IO.Path.Combine(AppContext.BaseDirectory, "extension"); d.Texto(Di("Para ver aquí tus listas, agrega la extensión a tu navegador. Es una sola vez."), X, 74, W, 26, 15, 450, 0, B, 0.85f); (string, string, string, string)[] p = { ("1", Di("Abre la página de extensiones"), dir, Di("Copiar dirección")), ("2", Di("Activa el modo de desarrollador"), Di("El interruptor está arriba a la derecha de esa página"), null), ("3", Di("Pulsa «Cargar descomprimida» y elige esta carpeta"), car, Di("Copiar ruta")) };
            for (int i = 0; i < 3; i++) { float y = 118 + i * 84; d.Caja(X, y, W, 72, 13, B, 0.05f); d.Punto(X + 36, y + 36, 17, tono); d.Texto(p[i].Item1, X + 19, y + 19, 34, 34, 16, 700, 1, Osc); d.Texto(p[i].Item2, X + 70, y + 13, 440, 24, 15, 600, 0, B); d.Texto(p[i].Item3, X + 70, y + 37, p[i].Item4 == null ? 580 : 440, 20, 12.5f, 450, 0, B, 0.6f); if (p[i].Item4 != null && Pastilla(copiado == p[i].Item3 && reloj - copiadoEn < 2 ? Di("Copiada") : p[i].Item4, X + W - 146, y + 22, 132, false)) { copiado = p[i].Item3; copiadoEn = reloj; Pide = "copiar:" + p[i].Item3; } }
            d.Texto(Di("La extensión solo entra en music.youtube.com y solo habla con esta PC."), X, 384, W, 22, 13, 450, 0, B, 0.6f); d.Texto(Di("Lee tus listas y toca canciones. No ve tu contraseña ni cambia nada de tu cuenta."), X, 406, W, 22, 13, 450, 0, B, 0.6f); return;
        }
        if (co && yt.Sesion == false) { d.Texto(yt.Dentro ? Di("Entra con tu cuenta para tener tus listas al día.") : Di("Inicia sesión en music.youtube.com en tu navegador y tus listas aparecen aquí."), X, 74, W, 26, 15, 450, 0, B, 0.85f); if (yt.Dentro) { if (Pastilla(Di("Entrar con mi cuenta"), X, 112, 186, true, 32)) Entrar(); } else if (Pastilla(Di("Abrir YouTube Music"), X, 112, 176, true, 32)) Abrir("https://music.youtube.com"); if (l.Count == 0) return; }
        else if (l.Count == 0) { d.Texto(yt.Leyendo ? Di("Leyendo tus listas…") : yt.Aviso != "" ? yt.Aviso : yt.Falta ? Di("Abre una pestaña de YouTube Music para que pueda leerlas.") : yt.EnSpotify ? Di("No veo listas en tu cuenta. Pulsa «Actualizar», o pega el enlace de una con el + de la izquierda.") : Di("No hay listas en esta cuenta."), X, 74, W, 26, 15, 450, 0, B, 0.75f); if (yt.Falta && !yt.Leyendo && Pastilla(Di("Abrir pestaña y leer"), X, 112, 180, true, 32)) Task.Run(async () => { await yt.AbrirPestana(); await yt.Actualizar(); }); return; }
        const float CW = 160, CH = 218, top = 74; float g = (W - 4 * CW) / 3, dy0 = co && yt.Sesion == false ? 84 : 0, t = top + dy0, alto = Al - t - 8, tot = (l.Count + 3) / 4 * CH; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); sube = Math.Clamp(sube - ru * 0.9f, 0, Math.Max(0, tot - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16)); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(X - 10, t - 6, X + W + 10, Al - 8), AntialiasMode.PerPrimitive); ListaYt abre = null;
        for (int i = Math.Max(0, (int)(subeV / CH)) * 4; i < l.Count; i++) { float x = X + i % 4 * (CW + g), y = t + i / 4 * CH - subeV; if (y > Al) break; var q = l[i]; bool en = Raton.Y > t && Dentro(x, y, CW, CH - 10), su = yt.SuenaLista == q.Id && yt.Sonando; if (en) d.Caja(x - 6, y - 6, CW + 12, CH - 2, 16, B, 0.07f); Foto(q.Foto, x, y, CW, 12); if (su) d.Marco(x, y, CW, CW, 12, tono, 1, 3); d.Texto(q.Titulo, x, y + CW + 5, CW, 22, 14, 600, 0, su ? Escritorio.Mezcla(tono, B, 0.3f) : B); bool cop = false, cam = false; if (yt.EnSpotify) lock (b.K) { var z0 = b.T.Listas.Find(z => z.De == q.Id); cop = z0 != null; cam = z0?.Tocada == true; } d.Texto(cam ? Di("Copiada, con cambios tuyos") : cop ? Di("Copiada en tus listas") : q.Sub, x, y + CW + 25, CW, 18, 12, 400, 0, cop ? tono : B, cop ? 0.9f : 0.55f); if (en && yt.EnSpotify && !Copiando && !cam) { d.Caja(x + CW - 96, y + CW - 38, 88, 30, 15, Color.Black, 0.55f); if (Pastilla(cop ? Di("Al día") : Di("Copiar"), x + CW - 94, y + CW - 36, 84, true, 26)) { CopiarListas(new() { q }); Clic = false; } } if (en && Clic) abre = q; }
        d.Dc.PopAxisAlignedClip(); if (tot > alto) { float h = Math.Max(30, alto * alto / tot); d.Caja(X + W + 13, t + (alto - h) * subeV / (tot - alto), 4, h, 2, B, 0.25f); } if (abre != null) AbrirYt(abre);
    }
    void Entrar() { if (yt.Web.Puesto?.Id == "sdk") yt.Spotify.Entrar(); else yt.Web.Entrar(); }
    float Parrafo(string s, float x, float y, float w, float tam, float a) { string l = ""; foreach (var p in s.Split(' ')) { string q = l == "" ? p : l + " " + p; if (l != "" && d.Ancho(q, tam, 450) > w) { d.Texto(l, x, y, w + 20, tam + 6, tam, 450, 0, B, a); y += tam + 5; l = p; } else l = q; } d.Texto(l, x, y, w + 20, tam + 6, tam, 450, 0, B, a); return y + tam + 5; }

    /// De donde sale la musica. Al elegir una, Aureola la toca ella misma.
    void Plataformas()
    {
        const float X = 234, W = 682, CW = 334, CH = 70; var we = yt.Web; d.Texto(Di("Plataformas"), X, 24, 400, 32, 21, 650, 0, B); d.Texto(Di("Elige de dónde sale la música. Aureola la toca ella misma, sin abrir otra app."), X, 56, W, 22, 13.5f, 450, 0, B, 0.65f);
        for (int i = 0; i < Web.Sitios.Length; i++) { var s = Web.Sitios[i]; float x = X + i % 2 * (CW + 14), y = 88 + i / 2 * (CH + 9); bool on = we.Puesto == s, en = Dentro(x, y, CW, CH); d.Caja(x, y, CW, CH, 14, on ? s.Tinte : B, on ? 0.16f : en ? 0.09f : 0.05f); if (on) d.Marco(x + 1, y + 1, CW - 2, CH - 2, 14, s.Tinte, 0.9f, 2); Logos.Pinta(d, s.Id, x + 40, y + CH / 2, 21); d.Texto(s.Nombre, x + 76, y + 7, 200, 24, 15.5f, 650, 0, B); Parrafo(s.Id == "ytm" && we.PuedeBrave && aj.ConBrave ? Di("Tus listas y la búsqueda salen aquí mismo. Sin anuncios, con Brave.") : Di(s.Nota), x + 76, y + 30, CW - 90, 11.5f, 0.65f); if (on) d.Texto(Di("En uso"), x + CW - 80, y + 8, 66, 20, 12, 700, 2, s.Tinte); if (en && Clic && !on) { we.Usar(s.Id); Clic = false; } }
        float Y = 412; var p = we.Puesto; if (p == null) { d.Texto(Di("Ahora mismo ninguna: Aureola acompaña a la app que tengas abierta, como Rustify o tu navegador."), X, Y, W, 24, 13.5f, 450, 0, B, 0.65f); return; } var sp = yt.Spotify; bool sdk = p.Id == "sdk", dentro = yt.Sesion == true; string av = we.Estado != "" ? we.Estado : sdk && sp.Aviso != "" ? sp.Aviso : "";
        if (sdk && !dentro)
        {
            string id = aj.SpotifyId; bool ok = id.Length == 32; (string, string, string)[] ps = { ("1", Di("Crea una app en el panel de Spotify, con una cuenta Premium"), Di("Abrir panel")), ("2", Dif($"En Redirect URIs pega {SpotifyApi.Vuelta} y marca Web API y Web Playback SDK"), copiado == SpotifyApi.Vuelta && reloj - copiadoEn < 2 ? Di("Copiada") : Di("Copiar")), ("3", Di("Escribe o pega aquí su Client ID"), null) };
            for (int i = 0; i < 3; i++) { float y = Y + i * 38; d.Punto(X + 14, y + 14, 12, tono); d.Texto(ps[i].Item1, X, y + 1, 28, 26, 13, 700, 1, Osc); d.Texto(ps[i].Item2, X + 38, y, i == 2 ? 230 : 540, 28, 13, 500, 0, B, 0.9f); if (ps[i].Item3 != null && Pastilla(ps[i].Item3, X + W - 104, y, 104, false)) { if (i == 0) Abrir("https://developer.spotify.com/dashboard"); else { copiado = SpotifyApi.Vuelta; copiadoEn = reloj; Pide = "copiar:" + SpotifyApi.Vuelta; } } }
            float cy = Y + 76; d.Caja(X + 268, cy, 300, 28, 8, B, 0.09f); if (ok) d.Marco(X + 268, cy, 300, 28, 8, tono, 0.8f, 1.5f); d.Texto(id == "" ? Di("32 letras y números") : id, X + 278, cy, 284, 28, 13, 500, 0, B, id == "" ? 0.4f : 1); if (parp % 1 < 0.55 && !ok) d.Caja(X + 279 + (id == "" ? -3 : d.Ancho(id, 13, 500)), cy + 6, 1.5f, 16, 0.7f, tono); if (id != "" && Pastilla(Di("Borrar"), X + W - 104, cy, 104, false)) { aj.SpotifyId = ""; aj.Guardar(); }
            if (Pastilla(sp.Entrando ? Di("Esperando permiso…") : Di("Entrar con Spotify"), X, Y + 124, 176, ok, 34) && ok) { aj.Guardar(); sp.Entrar(); } if (av != "") d.Texto(av, X + 192, Y + 124, W - 192, 34, 13, 500, 0, tono); d.Texto(Di("La contraseña la escribes en la página de Spotify, no aquí. Con esta vía Spotify no permite letra ni videoclip de fondo."), X, Y + 172, W, 20, 12, 400, 0, B, 0.55f); d.Texto(Di("Si tu cuenta es gratis, usa la tarjeta «Spotify»: ahí sí salen la letra y el videoclip."), X, Y + 192, W, 20, 12, 400, 0, B, 0.55f); return;
        }
        d.Texto(sdk ? Dif($"Dentro como {(sp.Quien == "" ? Di("tu cuenta") : sp.Quien)}") : p.Id == "ytm" && dentro ? Di("Con tu cuenta") : Dif($"{p.Nombre} está en uso"), X, Y, W, 28, 17, 650, 0, B); d.Texto(av != "" ? av : p.Id == "ytm" ? dentro ? Di("Tus listas están en el menú de la izquierda.") : Di("Puedes buscar y tocar sin cuenta. Para tus listas, entra con ella.") : sdk ? Di("Tus listas están en el menú de la izquierda.") : Di("Entra con tu cuenta en su ventana y elige qué escuchar. Al cerrarla sigue sonando."), X, Y + 28, W, 22, 13.5f, 450, 0, av != "" ? tono : B, av != "" ? 1 : 0.65f);
        float bx = X; bool Bo(string s, float w, bool on) { bool r = Pastilla(s, bx, Y + 66, w, on, 34); bx += w + 10; return r; } if (!sdk && Bo(p.Id == "ytm" && !dentro ? Di("Entrar con mi cuenta") : Di("Abrir su ventana"), 176, true)) { if (p.Id == "ytm" && !dentro) Entrar(); else we.Ensenar(); } if (p.Id == "ytm" && !dentro && Bo(Di("Abrir su ventana"), 146, false)) we.Ensenar(); if (Bo(Di("Cerrar sesión"), 122, false)) { if (sdk) sp.Salir(); else we.Olvidar(); } if (Bo(Di("Dejar de usarla"), 136, false)) we.Usar("");
        d.Texto(sdk ? Di("«Cerrar sesión» borra de esta PC el permiso que diste. También puedes quitarlo en tu cuenta de Spotify.") : p.Id == "ytm" && we.EnBrave ? Di("El bloqueo es el que trae Brave. YouTube cambia a menudo, así que alguna vez puede colarse un anuncio.") : Di("Es la página oficial, con sus anuncios si tu cuenta es gratis. Aureola no ve tu contraseña."), X, Y + 116, W, 20, 12, 400, 0, B, 0.5f); d.Texto(we.EnBrave ? Di("Mientras está en uso ocupa cerca de 1 GB de memoria, como un navegador abierto.") : Di("Mientras está en uso ocupa entre 500 y 800 MB de memoria, como una pestaña del navegador."), X, Y + 136, W, 20, 12, 400, 0, B, 0.5f);
        if (p.Id == "ytm" && we.PuedeBrave) { bool cb = Fila(Di("Sin anuncios, con Brave"), Di("Usa un Brave aparte, solo para Aureola. No toca el tuyo: ni tus pestañas ni tu sesión"), X, Y + 172, W, aj.ConBrave); if (cb != aj.ConBrave) we.CambiarBrave(cb); }
    }
    public override void Pintar(Momento m)
    {
        Antes(m); reloj += m.Dt; parp += m.Dt; quieto += m.Dt; while (Teclas.TryDequeue(out char ch)) { if (ElegirTecla(ch)) continue; if (nueva != null) { if (ch == 8) { if (nueva.Length > 0) nueva = nueva[..^1]; } else if (ch == 13) { string no = nueva; nueva = null; if (SpotifyWeb.Enlace(no) is { } li && !li.StartsWith("track/")) { if (yt.EnSpotify) CopiarListas(new() { new ListaYt { Id = li, Titulo = Di("la lista del enlace") } }, Ver); else DeEnlace(li, no); } else if (no.Trim() != "") Ver(b.Nueva(no.Length > 60 ? no[..60] : no)); listasS = 1e6f; } else if (ch == 27) nueva = null; else if (!char.IsControl(ch) && nueva.Length < 200) nueva += ch; continue; } if (sec == 6 && abierta == null) { if (yt.Web.Puesto?.Id == "sdk" && yt.Sesion != true) { if (ch == 8) { if (aj.SpotifyId.Length > 0) aj.SpotifyId = aj.SpotifyId[..^1]; } else if (Uri.IsHexDigit(ch) && aj.SpotifyId.Length < 32) aj.SpotifyId += char.ToLowerInvariant(ch); } continue; } if (sec == 7 && abierta == null) continue; if (sec == 5 && abierta == null) { if (ytL == null) continue; if (ch == 8) { if (yf.Length > 0) yf = yf[..^1]; } else if (ch == 27) { if (yf != "") yf = ""; else { ytL = null; sube = subeV = 0; } } else if (!char.IsControl(ch) && yf.Length < 60) yf += ch; sube = 0; continue; } if (ch == 8) { if (q.Length > 0) q = q[..^1]; } else if (ch == 27) q = ""; else if (ch == 13) quieto = 9; else if (!char.IsControl(ch) && q.Length < 80) { q += ch; sec = 0; abierta = null; menu = null; } if (ch != 13) quieto = 0; }
        Reciben(m); bool tapa = Eligiendo; var clicDe = (Clic, Raton); if (tapa) { Clic = false; Raton = new(-9, -9); } // con el cuadro de elegir lista abierto, lo de abajo no se pulsa
        if (q.Trim().Length > 1 && hecha != q && quieto > 0.45) Buscar(q); else if (q == "" && sec == 0 && hecha != (m.C?.Artista ?? "") && m.C?.Artista is { Length: > 0 } ar && !m.C.ArtistaDeducido) Buscar(ar, true);
        d.Empezar(m.Destino, m.Esc, false); d.Caja(0, 0, 210, Al, 0, B, 0.03f); string[] n = { Di("Buscar"), Di("Mi música"), Di("Me gusta"), Di("Escuchado"), Di("Lo más oído"), yt.Nombre, Di("Plataformas"), Di("Tu resumen") }; int[] ord = { 0, 5, 1, 2, 3, 4, 7, 6 }; for (int f = 0; f < 8; f++) { int i = ord[f]; bool on = sec == i && abierta == null, en = Dentro(12, 14 + f * 34.5f, 186, 32); if (on || en) d.Caja(12, 14 + f * 34.5f, 186, 32, 9, on ? tono : B, on ? 1 : 0.06f); d.Texto(n[i], 26, 14 + f * 34.5f, 160, 32, 14.5f, on ? 650 : 500, 0, on ? Osc : B, on ? 1 : 0.85f); if (en && Clic) { sec = i; abierta = null; ytL = null; sube = subeV = 0; menu = null; Clic = false; } }
        d.Texto(Di("Listas"), 26, 298, 120, 24, 13, 650, 0, B, 0.55f); if (Pastilla("+", 166, 296, 30, false, 26)) nueva = nueva == null ? "" : null; List<Lista> ls; lock (b.K) ls = b.T.Listas.ToList(); float ly = 328, lf = Al - 164; if (nueva != null) { d.Caja(12, ly, 186, 30, 8, tono, 0.22f); string ve = nueva; while (ve.Length > 3 && d.Ancho(ve, 13.5f, 500) > 160) ve = ve[1..]; d.Texto(nueva == "" ? Di("Nombre, o pega un enlace") : ve, 22, ly, 172, 30, nueva == "" ? 12.5f : 13.5f, 500, 0, B, nueva == "" ? 0.5f : 1); ly += 35; }
        {   // caben unas cinco; con la rueda encima salen las demas
            float al = lf - ly, tl = ls.Count * 33; if (Dentro(0, ly, 210, al)) listasS -= System.Threading.Interlocked.Exchange(ref Rueda, 0) * 0.4f; listasS = Math.Clamp(listasS, 0, Math.Max(0, tl - al)); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, ly, 210, lf), AntialiasMode.PerPrimitive);
            for (int i = 0; i < ls.Count; i++) { var l = ls[i]; float y = ly + i * 33 - listasS; if (y < ly - 33 || y > lf) continue; bool on = abierta == l, en = Dentro(12, y, 186, 30) && Raton.Y > ly && Raton.Y < lf, su = yt.Turno?.Viva == true && yt.Turno.Nombre == l.Nombre || l.De != "" && yt.SuenaLista == l.De && yt.Sonando; if (on || en) d.Caja(12, y, 186, 30, 8, on ? tono : B, on ? 1 : 0.06f); d.Texto(l.Nombre, 26, y, 128, 30, 14, on || su ? 650 : 450, 0, on ? Osc : su ? tono : B, on ? 1 : 0.85f); d.Texto(l.P.Count.ToString(), 150, y, 38, 30, 12, 450, 2, on ? Osc : B, 0.6f); if (en && Clic) { Ver(l); Clic = false; } } d.Dc.PopAxisAlignedClip(); if (tl > al) { float h = Math.Max(20, al * al / tl); d.Caja(202, ly + (al - h) * listasS / (tl - al), 3, h, 1.5f, B, 0.25f); }
        }
        if (Vol is { Ahora: >= 0 } vo && m.C != null)
        {   // el volumen de lo que suena, y cuanto esta sonando
            float y = Al - 146, vx = 40, w = 154, v = vo.Ahora, su = m.C.Sonando ? Math.Clamp(MathF.Pow(Math.Max(0, m.O.Nivel), 0.55f) * 1.25f, 0, 1) : 0; bool al = Dentro(12, y - 12, 24, 24), ba = Dentro(vx - 6, y - 12, w + 12, 24); if (al && Clic) { vo.Callar(); Clic = false; } if (ba && Clic) tirando = true; if (!Abajo && !Clic) tirando = false; if (tirando) { v = Math.Clamp((Raton.X - vx) / w, 0, 1); vo.Poner(v); } if (ba || al) { int ru0 = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (ru0 != 0) vo.Mover(ru0 > 0 ? 0.05f : -0.05f); }
            float a0 = al ? 1 : 0.8f, x = 24; d.Caja(x - 8, y - 3, 5, 6, 1, B, a0); d.Poligono(B, a0, new(x - 5, y - 2.5f), new(x + 1, y - 7), new(x + 1, y + 7), new(x - 5, y + 2.5f)); if (v <= 0) d.Trazo(new Vector2[] { new(x + 4, y - 4), new(x + 11, y + 4) }, false, B, a0, 1.8f); else { d.Arco(x + 1, y, 5, 0.9f, 2.24f, B, a0, 1.7f); if (v > 0.5f) d.Arco(x + 1, y, 9, 0.8f, 2.34f, B, a0, 1.7f); }
            float g = ba || tirando ? 7 : 5; d.Caja(vx, y - g / 2, w, g, g / 2, B, 0.18f); if (v > 0) { float l = Math.Max(g, w * v); d.Caja(vx, y - g / 2, l, g, g / 2, B, 0.45f); if (su > 0.01f) d.Caja(vx, y - g / 2, Math.Max(g, l * su), g, g / 2, tono); } if (ba || tirando) { d.Punto(vx + w * v, y, 6.5f, B); d.Texto(MathF.Round(v * 100) + " %", vx + w - 60, y - 27, 60, 16, 11.5f, 650, 2, B, 0.9f); }
        }
        var sv = pr.Ahora; var wv = yt.Web.Ahora; if (wv != null && (wv.Toca || !pr.Sonando))
        {   // lo que toca la plataforma, con sus botones
            float du = (float)wv.Dur, po = (float)(wv.Pos + (wv.Toca ? (DateTime.UtcNow - wv.En).TotalSeconds : 0)); Foto(wv.Foto, 16, Al - 126, 44, 7); d.Texto(wv.Titulo, 70, Al - 128, 130, 22, 13.5f, 650, 0, B); d.Texto(wv.Artista, 70, Al - 108, 130, 20, 12, 450, 0, B, 0.65f); if (Pastilla("‹‹", 16, Al - 70, 40, false)) yt.Web.Mandar("ant"); if (Pastilla(wv.Toca ? Di("Pausa") : Di("Tocar"), 60, Al - 70, 80, true)) yt.Web.Mandar("pausa"); if (Pastilla("››", 144, Al - 70, 40, false)) yt.Web.Mandar("sig");
            if (yt.Web.Puesto?.Id == "sdk") { if (Pastilla(Di("Ver en Spotify"), 16, Al - 36, 168, false, 24)) Abrir("https://open.spotify.com/track/" + yt.SuenaV); } else if (Pastilla(Di("Ver su ventana"), 16, Al - 36, 168, false, 24)) yt.Web.Ensenar(); d.Caja(16, Al - 80, 178, 3, 1.5f, B, 0.18f); if (du > 0) { d.Caja(16, Al - 80, 178 * Math.Clamp(po / du, 0, 1), 3, 1.5f, tono); if (Toca(16, Al - 88, 178, 16)) yt.Web.Mandar("ir", (Raton.X - 16) / 178); }
        }
        else if (sv != null) { Foto(sv.Foto, 16, Al - 126, 44, 7); d.Texto(sv.Titulo, 70, Al - 128, 130, 22, 13.5f, 650, 0, B); d.Texto(sv.Artista, 70, Al - 108, 130, 20, 12, 450, 0, B, 0.65f); if (Pastilla("‹‹", 16, Al - 70, 40, false)) pr.Mover(-1); if (Pastilla(pr.Sonando ? Di("Pausa") : Di("Tocar"), 60, Al - 70, 80, true)) pr.Seguir(!pr.Sonando); if (Pastilla("››", 144, Al - 70, 40, false)) pr.Mover(1); if (Pastilla(Di("Azar"), 16, Al - 36, 66, pr.Azar, 24)) pr.Azar = !pr.Azar; if (Pastilla(pr.Repite == 2 ? Di("Repite 1") : Di("Repite"), 88, Al - 36, 96, pr.Repite > 0, 24)) pr.Repite = (pr.Repite + 1) % 3; float av = pr.Dur > 0 ? (float)(pr.Pos / pr.Dur) : 0; d.Caja(16, Al - 80, 178, 3, 1.5f, B, 0.18f); d.Caja(16, Al - 80, 178 * av, 3, 1.5f, tono); if (Toca(16, Al - 88, 178, 16)) pr.Ir(pr.Dur * (Raton.X - 16) / 178); }

        const float X = 234, W = 682; float y0 = 24; string ti; if (sec == 6 && abierta == null) { Plataformas(); Despues(); return; } if (sec == 7 && abierta == null) { PResumen(m); Despues(); return; } if (sec == 5 && abierta == null && ytL == null) { Rejilla(m); Despues(); return; } bool enYt = sec == 5 && abierta == null; if (enYt && yt.Conectada && ytHecha != ytL) AbrirYt(ytL); // se abrio antes de que el navegador conectara
        if (enYt) { if (Pastilla(Di("‹ Volver"), X, 18, 88, false)) { ytL = null; sube = subeV = 0; Despues(); return; } d.Texto(yf == "" ? Di("Escribe para filtrar") : Dif($"Filtro: {yf}"), X + 102, 18, 380, 28, 13, 500, 0, yf == "" ? B : tono, yf == "" ? 0.45f : 1); y0 = 54; ti = ytL.Titulo; }
        else if (abierta != null) ti = ""; else if (sec == 0) { d.Caja(X, 18, W, 42, 21, B, 0.09f); d.Aro(X + 23, 37, 6.5f, B, 0.6f, 2); d.Trazo(new Vector2[] { new(X + 28, 42), new(X + 33, 47) }, false, B, 0.6f, 2); d.Texto(q == "" ? Di("Busca canciones, artistas o discos") : q, X + 44, 18, W - 70, 42, 15.5f, 450, 0, B, q == "" ? 0.45f : 1); if (parp % 1 < 0.55 && nueva == null) d.Caja(X + 45 + (q == "" ? -3 : Math.Min(W - 74, d.Ancho(q, 15.5f, 450))), 30, 1.6f, 18, 0.8f, tono); y0 = 74; ti = cab; } else ti = n[sec];
        d.Texto(ti, X, y0, enYt && yt.EnSpotify ? 326 : 420, 32, 21, 650, 0, B); float bx = X + W; if (sec == 1 && abierta == null) { if (Pastilla(Di("Agregar carpeta…"), bx - 140, y0 + 2, 140, true)) Pide = "carpeta"; bx -= 150; } if (abierta != null)
        {   // portada, nombre y botones; una copia dice de donde vino y se puede poner al dia
            var l = abierta; bool co = l.De != ""; Foto(Cara(l), X, 18, 84, 10); d.Texto(l.Nombre, X + 100, 16, W - 100, 32, 22, 700, 0, B); d.Texto(Cuantas(l.P.Count) + (co ? (l.Tocada ? Di("  ·  copiada de Spotify y cambiada por ti") : Di("  ·  igual que en Spotify")) + (l.Autor != "" ? Dif($"  ·  de {l.Autor}") : "") : ""), X + 100, 46, W - 100, 20, 13, 450, 0, B, 0.6f); float px = X + 100; bool Bo(string s, float w, bool on) { bool r = Pastilla(s, px, 74, w, on); px += w + 8; return r; }
            if (l.P.Count > 0) { if (Bo(Di("Tocar"), 78, true)) Poner(l, null); if (Bo(Di("Al azar"), 82, false)) Poner(l, null, true); } if (co && yt.EnSpotify && !Copiando) { bool pre = l.Tocada && dia > reloj; if (Bo(pre ? Di("¿Perder tus cambios? Sí") : Di("Poner al día"), pre ? 180 : 112, pre)) { if (l.Tocada && !pre) dia = reloj + 3.5; else { dia = 0; CopiarListas(new() { new ListaYt { Id = l.De, Titulo = l.Nombre } }); } } } if (Bo(borrar > reloj ? Di("¿Borrarla? Sí") : Di("Borrar lista"), 116, borrar > reloj)) { if (borrar > reloj) { lock (b.K) b.T.Listas.Remove(l); b.Cambio(); abierta = null; borrar = 0; } else borrar = reloj + 3.5; } y0 = 76; bx = -999;
        }
        string cv = $"{sec}|{abierta?.Nombre}|{hecha}|{b.Version}|{(sec == 1 ? q : "")}{(enYt ? ytL.Id + ytP.Count + yf : "")}"; if (cv != claveVista || ver < 0) { claveVista = cv; ver = 1; lock (b.K) vista = abierta != null ? abierta.P.ToList() : sec switch { 5 => yf == "" ? ytP : ytP.Where(p => Clip.Llano(p.Titulo + p.Artista + p.Album).Contains(Clip.Llano(yf))).ToList(), 0 => res, 1 => b.T.Local.ToList(), 2 => b.T.Gustan.ToList(), 3 => b.T.Oidas.ToList(), _ => b.T.Oidas.Where(p => p.Veces > 0).OrderByDescending(p => p.Veces).ToList() }; } var v2 = vista; if (enYt && v2.FirstOrDefault(p => p.EsYt) is { } pri) { if (Pastilla(Di("Tocar todo"), bx - 100, y0 + 2, 100, true)) TocarYt(pri); if (Pastilla(Di("Al azar"), bx - 188, y0 + 2, 82, false)) TocarYt(pri, true); if (yt.EnSpotify && !Copiando && Pastilla(Di("Copiar a mis listas"), bx - 346, y0 + 2, 150, false)) CopiarListas(new() { ytL }, Ver); } else if (abierta == null && sec != 0 && (yt.EnSpotify ? v2.Count > 0 : v2.Any(p => p.Suena)) && Pastilla(Di("Tocar todo"), bx - 100, y0 + 2, 100, false)) Pulsada(v2, yt.EnSpotify ? v2[0] : v2.First(p => p.Suena)); if (enYt) { string pi = yt.Anuncio && yt.Sonando ? Di("Suena un anuncio. Tu canción sigue después") : ytMal != "" ? ytMal : ytLee ? Dif($"{ytP.Count} canciones, leyendo…") : ytFalta ? Dif($"{ytP.Count} canciones. Faltan más") : ytP.Count > 0 ? Dif($"{v2.Count} canciones") : ""; d.Texto(pi, X, y0 + 30, 400, 20, 12.5f, 450, 0, B, 0.6f); if (!(yt.Anuncio && yt.Sonando) && ytFalta && !ytLee && Pastilla(Di("Abrir pestaña y leer el resto"), X + 170, y0 + 28, 210, false, 24)) { var l0 = ytL; Task.Run(async () => { await yt.AbrirPestana(); if (ytL == l0) AbrirYt(l0); }); } y0 += 16; }
        float top = y0 + 44, alto = Al - top - 12, fila = 54; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (menu == null) sube -= ru * 0.75f; sube = Math.Clamp(sube, 0, Math.Max(0, v2.Count * fila - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16));
        string vac = enYt ? v2.Count > 0 ? null : ytLee ? Di("Leyendo la lista…") : ytMal != "" ? Di("No se pudo leer esta lista.") : !yt.Conectada ? yt.Dentro ? Di("Conectando…") : Di("Abre tu navegador para ver las canciones de esta lista.") : yf != "" ? Di("Ninguna canción coincide con ese filtro.") : Di("Esta lista está vacía.") : b.Estado != "" ? b.Estado : buscando && sec == 0 ? Di("Buscando…") : v2.Count > 0 ? null : abierta != null ? Di("Esta lista está vacía. En cualquier canción, el + la agrega aquí.") : sec switch { 0 => q == "" ? yt.EnSpotify ? Di("Escribe para buscar en Spotify, o pega el enlace de una lista.") : Di("Escribe para buscar en tu música y en el catálogo de Apple.") : Di("No se encontró nada con ese nombre."), 1 => Di("Agrega una carpeta con tus canciones. Los archivos se quedan donde están."), 2 => Di("Marca el corazón en el reproductor y la canción aparece aquí."), _ => Di("Lo que escuches en cualquier app aparece aquí después de 20 segundos.") }; if (vac != null) d.Texto(vac, X, top + 8, W, 26, 14, 450, 0, B, 0.6f);
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(X - 10, top + (vac != null && v2.Count > 0 ? 34 : 0), X + W + 10, Al - 8), AntialiasMode.PerPrimitive); for (int i = Math.Max(0, (int)(subeV / fila) - 1); i < v2.Count; i++)
        {
            float y = top + i * fila - subeV; if (y > Al) break; var p = v2[i]; bool en = Raton.Y > top && Dentro(X - 8, y, W + 16, fila - 4) && menu == null, su = Suena(p), fal = p.Id.StartsWith("falta:"); if (en || su) d.Caja(X - 8, y, W + 16, fila - 4, 10, su ? tono : B, su ? 0.16f : 0.055f); Foto(p.Foto, X, y + 4, 42, 7); d.Texto(p.Titulo, X + 56, y + 4, 400, 22, 14.5f, 600, 0, su ? Escritorio.Mezcla(tono, B, 0.3f) : B, fal ? 0.35f : 1); d.Texto(p.Artista + (p.Album != "" ? "  ·  " + p.Album : ""), X + 56, y + 25, 400, 19, 12.5f, 400, 0, B, 0.6f);
            string der = sec == 4 && abierta == null ? (p.Veces == 1 ? Di("1 vez") : Dif($"{p.Veces} veces")) : fal ? Di("no disponible") : p.Id.StartsWith("http") && !yt.EnSpotify ? Di("avance 30 s") : p.EsYt && p.Dur <= 0 ? "completa" : p.Dur > 0 ? $"{(int)p.Dur / 60}:{(int)p.Dur % 60:00}" : ""; d.Texto(der, X + W - 188, y + 4, 110, 42, 12.5f, 450, 2, B, 0.55f); bool pu = Dentro(X + W - 38, y + 8, 34, 34), ma = !fal && Dentro(X + W - 72, y + 8, 32, 34); if (!fal) Mas(X + W - 55, y + 25, 6, ma, ma ? 1 : en ? 0.8f : 0.35f); for (int k = 0; k < 3; k++) d.Punto(X + W - 28 + k * 7, y + 25, 1.8f, B, pu ? 1 : en ? 0.8f : 0.35f); if (en && Clic) { if (ma) Elegir(p, X + W - 40, y + 40); else if (pu) { menu = p; menuEn = new(X + W - 236, Math.Min(y + 40, Al - 300)); Clic = false; } else if (!fal) Pulsada(v2, p); }
        }
        d.Dc.PopAxisAlignedClip(); if (v2.Count * fila > alto) { float h = Math.Max(30, alto * alto / (v2.Count * fila)); d.Caja(X + W + 13, top + (alto - h) * subeV / (v2.Count * fila - alto), 4, h, 2, B, 0.25f); } if (menu != null) Menu(ls); if (tapa) { (Clic, Raton) = clicDe; ElegirDibuja(); } Avisos(X, W); Despues();
    }
    /// Una linea abajo con lo que esta pasando en Spotify: copiando, buscando, o por que no suena.
    void Avisos(float X, float W) { string a = Copia != "" ? Copia : yt.EnSpotify ? yt.Turno.Aviso != "" ? yt.Turno.Aviso : yt.Pagina.Aviso : ""; if (a == "") return; bool cu = DeCuenta(a); float w = Math.Min(W, d.Ancho(a, 13.5f, 550) + 40 + (cu ? 130 : 0)), x = X + (W - w) / 2; d.Caja(x, Al - 52, w, 38, 19, Color.FromArgb(58, 54, 72)); d.Marco(x, Al - 52, w, 38, 19, tono, 0.6f, 1.2f); d.Texto(a, x + 20, Al - 52, w - 36 - (cu ? 130 : 0), 38, 13.5f, 550, 0, B); if (cu && Pastilla(Di("Abrir ventana"), x + w - 128, Al - 47, 118, true)) yt.Web.Ensenar(); }
    static string Fuera(Pista p, bool yt) { string s = Uri.EscapeDataString(p.Artista + " " + p.Titulo); return yt ? "https://music.youtube.com/search?q=" + s : "https://open.spotify.com/search/" + s; }
    void Menu(List<Lista> ls)
    {
        var op = new List<(string, Action)>(); var p = menu; if (yt.Turno?.Viva == true) op.Add((Di("Poner después"), () => yt.Turno.Luego(p))); else if (p.Suena && !yt.EnSpotify || p.EsLocal) op.Add((Di("Poner después"), () => pr.Luego(p))); op.Add((Di("Agregar a una lista…"), () => Elegir(p, menuEn.X + 240, menuEn.Y))); op.Add((Di("Me gusta / ya no"), () => b.Gustar(p))); if (abierta != null) { var a = abierta; op.Add((Di("Quitar de esta lista"), () => b.Quitar(a, p))); } else if (sec is 3 or 4) op.Add((Di("Quitar de lo escuchado"), () => b.Olvidar(p))); if (!p.Id.StartsWith("falta:")) op.Add((p.EsYt ? Dif($"Tocar en {yt.Nombre}") : Dif($"Oír completa en {yt.Nombre}"), () => TocarYt(p))); if (!yt.EnSpotify) op.Add((Di("Buscar en Spotify"), () => Abrir(Fuera(p, false))));
        float w = 240, h = op.Count * 32 + 12, x = menuEn.X, y = Math.Min(menuEn.Y, Al - h - 8); d.Caja(x - 2, y + 2, w + 4, h + 6, 14, Color.Black, 0.4f); d.Caja(x, y, w, h, 12, Color.FromArgb(44, 41, 54)); d.Marco(x, y, w, h, 12, B, 0.12f, 1); for (int i = 0; i < op.Count; i++) { float oy = y + 6 + i * 32; bool en = Dentro(x, oy, w, 32); if (en) d.Caja(x + 5, oy + 1, w - 10, 30, 8, B, 0.10f); d.Texto(op[i].Item1, x + 16, oy, w - 28, 32, 13.5f, 500, 0, B, 0.92f); if (en && Clic) { op[i].Item2(); menu = null; return; } } if (Clic) menu = null;
    }
}
