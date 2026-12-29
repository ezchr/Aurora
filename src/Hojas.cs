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
public sealed class Momento { public Dibujo D; public Luz Luz; public ID3D11RenderTargetView Rtv; public ID2D1Bitmap1 Destino; public Oido O; public Vector3[] Pal; public Cancion C; public Letra L; public float Esc; public double Dt; public System.Func<LetraViva> Viva; }

/// Base de las ventanas propias: controles dibujados a mano. La ventana mete clics, rueda y teclas; el hilo de dibujo los gasta.
public abstract class Hoja
{
    public abstract string Titulo { get; } public abstract int An { get; } public abstract int Al { get; }
    public Vector2 Vivo = new(-1, -1); /* la mueve la ventana */ protected Vector2 Raton; /* la de este cuadro, quieta mientras se dibuja */ public volatile bool Abajo; public readonly ConcurrentQueue<Vector2> Clics = new(); public readonly ConcurrentQueue<char> Teclas = new(); public int Rueda; public volatile string Pide; // Pide: algo que solo puede hacer el hilo de ventanas (elegir archivo...)
    protected Dibujo d; protected bool Clic; protected Color tono; protected static readonly Color Fondo = Color.FromArgb(22, 21, 28), B = Color.White, Osc = Color.FromArgb(22, 17, 28); int agarrado = -1, id; protected float dy;
    protected void Antes(Momento m) { d = m.D; Clic = Clics.TryDequeue(out var q); Raton = Clic ? q : Vivo; id = 0; tono = Escritorio.Mezcla(Paleta.Rgb(m.Pal[1]), B, 0.10f); if (!Abajo && !Clic) agarrado = -1; m.Luz.Ctx.ClearRenderTargetView(m.Rtv, new Vortice.Mathematics.Color4(Fondo.R / 255f, Fondo.G / 255f, Fondo.B / 255f, 1)); }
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
    protected bool Pastilla(string s, float x, float y, float w, bool on, float h = 28) { bool en = Dentro(x, y, w, h); d.Caja(x, y, w, h, h / 2, on ? tono : B, on ? 1 : en ? 0.18f : 0.09f); d.Texto(s, x + 6, y, w - 12, h, 13, on ? 650 : 500, 1, on ? Osc : B, on ? 1 : 0.85f); return en && Clic; }
    public static bool EnEnsayo; protected static void Abrir(string url) { if (EnEnsayo) { Diario.Apuntar("abriria " + url); return; } try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { Diario.Apuntar("abrir", e); } }
    public static void AbrirFuera(string url) => Abrir(url);
    public abstract void Pintar(Momento m); public virtual void Soltar() { }
}

/// Ajustes por pestanas. Luces, reproductores y letras se eligen viendolos en vivo.
public sealed class Panel : Hoja
{
    public override string Titulo => "Aureola"; public override int An => 620; public override int Al => 780; readonly Ajustes aj; readonly Biblioteca bib; public Voces Voces; readonly System.Collections.Generic.Dictionary<string, ID2D1Bitmap1> retratos = new(); float sube = -1, subeV; public Func<string> Estado = () => ""; public Func<string> Video = () => "", Sigue = () => ""; int pes; double guardar = -1; bool arranca = Arranca(); string antes; Sonidos sonAntes;
    static readonly string[] Pes = { "Luz", "Fondo", "Reproductor", "Letra", "Sonido", "Sistema", "Escenas" }; static readonly int[] Fila_ = { 0, 1, 6, 2, 3, 4, 5, 9 }; static string Pes_(int i) => i == 9 ? "Guía" : Pes[i]; // en que orden se ven
    public static readonly Vector3[][] Fijas = { null, Paleta.Propia, Paleta.Hex("#2ec4ff", "#5b6cff", "#9a6bff", "#38e0c8", "#4f9dff"), Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#ff3d6e"), Paleta.Hex("#7dff9b", "#2fd6a3", "#c8ff6b", "#3fc1ff", "#5affd8"), Paleta.Hex("#f2f4ff", "#c9d2ea", "#e9e2d8", "#b8c4dc", "#ffffff"), Paleta.Hex("#ff5fd2", "#b36bff", "#ff8ad8", "#7a5cff", "#ff4fa0") };
    sealed class Mini { public ID3D11Texture2D T; public ID3D11RenderTargetView R; public ID2D1Bitmap1 Dibuja, Lee; public ID3D11Texture2D C; } Mini[] mr, ml, mk, mv; Escritorio em; Letrero lm; int turno; double reloj; Cancion muestra; readonly Letra frase = Letra.Leer("[00:00.40]tu letra suena así\n[00:03.60]");
    public Panel(Ajustes a, Biblioteca b) { aj = a; bib = b; }
    public void Ver(int p) => pes = p;

    Mini Nueva(Momento m, int w, int h)
    {
        var x = new Mini(); var de = m.Luz.Dev; x.T = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget)); x.R = de.CreateRenderTargetView(x.T); using var s = x.T.QueryInterface<IDXGISurface>(); x.Dibuja = m.D.Destino(s);
        x.C = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.ShaderResource)); using var s2 = x.C.QueryInterface<IDXGISurface>(); x.Lee = m.D.Leible(s2); m.Luz.Ctx.ClearRenderTargetView(x.R, new Vortice.Mathematics.Color4(0, 0, 0, 0)); m.Luz.Ctx.CopyResource(x.C, x.T); return x;
    }
    public override void Pintar(Momento m)
    {
        Antes(m); float e = m.Esc; reloj += m.Dt; turno++; string q0 = Todo();
        if (pes == 0)
        {   // Las 28 luces, vivas.
            var a = new AjusteLuz { Grosor = 0.75f, Brillo = 0.75f, Chispas = 1 }; float pr = m.Luz.Presencia; m.Luz.Presencia = 1; for (int i = 0; i < Luz.Estilos.Length; i++) { if (!m.Luz.Preparar(i)) continue; var (x, y) = Celda(i, 6, 90, 52, 74); a.Estilo = i; int w = (int)(90 * e), h = (int)(52 * e); m.Luz.Pintar(m.Rtv, w, h, 0, 0, w, h, 0.085f * e, a, m.O, (int)(x * e), (int)(y * e), true); } m.Luz.Presencia = pr; m.Luz.Ctx.OMSetBlendState(null);
        }
        else if (pes == 2) { mr ??= Enumerable.Range(0, Escritorio.Disenos.Length).Select(_ => Nueva(m, (int)(132 * e), (int)(66 * e))).ToArray(); mk ??= Enumerable.Range(0, Escritorio.Relojes.Length).Select(_ => Nueva(m, (int)(132 * e), (int)(45 * e))).ToArray(); em ??= new Escritorio(); int i = turno % mr.Length; muestra ??= new Cancion { App = "Aureola", Titulo = "Tu canción", Artista = "Tu artista", Duracion = 200, Pos = 70, Sonando = true, Serie = 1 }; m.D.Empezar(mr[i].Dibuja, 0.132f * e); em.Reproductor(m.D, m.C ?? muestra, m.O, m.Pal, i, m.Dt); m.D.Acabar(); m.Luz.Ctx.CopyResource(mr[i].C, mr[i].T); int j = turno / 5 % mk.Length; m.D.Empezar(mk[j].Dibuja, 0.1737f * e); em.Reloj(m.D, DateTime.Now, m.Pal, j); m.D.Acabar(); m.Luz.Ctx.CopyResource(mk[j].C, mk[j].T); }
        else if (pes == 3) { ml ??= Enumerable.Range(0, Letrero.Looks.Length).Select(_ => Nueva(m, (int)(110 * e), (int)(39 * e))).ToArray(); lm ??= new Letrero(m.Luz, m.D); int enc = -1; for (int i = 0; i < ml.Length; i++) { var (x, y) = Celda(i, 5, 110, 39, 57); if (Dentro(x, y, 110, 52)) enc = i; } void Una(int i, double t) { lm.Olvidar(); lm.Mini(ml[i].R, (int)(110 * e), (int)(39 * e), 0.0917f * e, frase, t, i, m.Pal, m.O); m.Luz.Ctx.CopyResource(ml[i].C, ml[i].T); } Una(turno % ml.Length, 2.6); if (enc >= 0) Una(enc, 0.4 + reloj % 2.6); }
        else if (pes == 6)
        {   // Todas, moviendose. Cuatro por cuadro, y la que tiene el raton encima, siempre.
            mv ??= Enumerable.Range(0, LetraViva.Escenas.Length).Select(_ => Nueva(m, (int)(135 * e), (int)(76 * e))).ToArray(); var lv = m.Viva(); void Una(int i) { lv.Muestra(mv[i].R, (int)(135 * e), (int)(76 * e), i, 0.3 + (reloj + i * 0.77) % (LetraViva.MuestraDura - 0.5), m.Pal, m.O, m.C); m.Luz.Ctx.CopyResource(mv[i].C, mv[i].T); } for (int q = 0; q < 4; q++) Una((turno * 4 + q) % mv.Length); for (int i = 0; i < mv.Length; i++) { var (x, y) = Celda(i, 4, 135, 76, 97, 92); if (Dentro(x, y, 135, 94)) Una(i); }
        }

        d.Empezar(m.Destino, e, false); float px = 22; foreach (int i in Fila_) { float w = d.Ancho(Pes_(i), 14, 600) + 22; if (Pastilla(Pes_(i), px, 16, w, pes == i || (pes is 7 or 8) && i == 6, 32)) pes = i; px += w + 6; }
        switch (pes) { case 0: PLuz(); break; case 1: PFondo(m); break; case 2: PRepro(); break; case 3: PLetra(); break; case 4: PSonido(); break; case 6: PEscenas(); break; case 7: PQuien(m); break; case 8: PComo(); break; case 9: PGuia(); break; default: PSistema(); break; }
        Despues(); if (Todo() != q0) guardar = 0.5; if (guardar > 0 && (guardar -= m.Dt) <= 0) aj.Guardar();
    }
    string Todo() => System.Text.Json.JsonSerializer.Serialize(aj);
    static (int, int) Celda(int i, int col, int w, int h, int alto, int y0 = 66) => (22 + i % col * ((576 - col * w) / (col - 1) + w), y0 + i / col * alto);
    void Marcar(int x, int y, int w, int h, bool s, bool en, string nom, float r = 9) { d.Marco(x, y, w, h, r, s ? tono : B, s ? 1 : en ? 0.45f : 0.12f, s ? 2 : 1); if (nom != null) d.Texto(nom, x - 6, y + h + 1, w + 12, 18, 11.5f, s ? 700 : 450, 1, B, s ? 1 : 0.7f); }

    void PLuz()
    {
        for (int i = 0; i < Luz.Estilos.Length; i++) { var (x, y) = Celda(i, 6, 90, 52, 74); d.Marco(x - 4, y - 4, 98, 60, 13, Fondo, 1, 8); } // esquinas redondas para las muestras
        for (int i = 0; i < Luz.Estilos.Length; i++) { var (x, y) = Celda(i, 6, 90, 52, 74); bool en = Dentro(x, y, 90, 70); Marcar(x, y, 90, 52, aj.Estilo == i && aj.LuzOn, en, Luz.Estilos[i]); if (en && Clic) { aj.Estilo = i; aj.LuzOn = true; } }
        float y0 = 446; aj.LuzOn = Fila("Luz encendida", null, 22, y0, 576, aj.LuzOn); aj.Grosor = Desliza("Grosor", 22, y0 + 40, 576, aj.Grosor); aj.Brillo = Desliza("Brillo", 22, y0 + 72, 576, aj.Brillo); aj.Chispas = Desliza("Cantidad de formas", 22, y0 + 104, 576, aj.Chispas);
        d.Texto("Dónde", 22, y0 + 142, 100, 28, 14, 500, 0, B, 0.85f); string[] z = { "Todo", "Abajo", "Arriba", "Esquinas", "Lados" }; for (int i = 0; i < 5; i++) if (Pastilla(z[i], 172 + i * 86, y0 + 142, 80, aj.Zona == i)) aj.Zona = i;
        d.Texto("Colores", 22, y0 + 184, 100, 28, 14, 500, 0, B, 0.85f); if (Pastilla("De la portada", 172, y0 + 184, 122, aj.Colores == 0)) aj.Colores = 0; for (int i = 1; i < Fijas.Length; i++) { float x = 306 + (i - 1) * 44; for (int k = 0; k < 5; k++) { float a = k * MathF.Tau / 5; d.Punto(x + 14 + MathF.Cos(a) * 6.5f, y0 + 198 + MathF.Sin(a) * 6.5f, 5, Paleta.Rgb(Fijas[i][k])); } bool en = Dentro(x - 4, y0 + 180, 36, 36); if (aj.Colores == i || en) d.Marco(x - 2, y0 + 182, 32, 32, 16, aj.Colores == i ? tono : B, aj.Colores == i ? 1 : 0.35f, 2); if (en && Clic) aj.Colores = i; }
        aj.SoloMusica = Fila("Oír solo la música", "Ignora llamadas, juegos y avisos", 22, y0 + 226, 576, aj.SoloMusica); aj.ApagarEnJuegos = Fila("Apagar a pantalla completa", null, 22, y0 + 276, 576, aj.ApagarEnJuegos);
    }
    void PFondo(Momento m)
    {
        Cabeza("Detrás de los iconos", 22, 66); if (Pastilla("Traer al frente   Ctrl + Alt + F", 382, 66, 216, false)) Pide = "frente"; string[] n = { "Tu fondo de Windows", "Videoclip de la canción", "Portada en movimiento", "Un video tuyo", "Letra en movimiento" }, s = { "Aureola no toca el fondo", "El avance oficial de 30 s; si no hay ninguno, la portada en movimiento", "Los colores de la portada fluyen con la música", aj.FondoVideo == "" ? "Elige un archivo de video" : System.IO.Path.GetFileName(aj.FondoVideo), "La letra llena la pantalla, con los colores de cada portada" };
        const float M4 = 62; for (int i = 0; i < 5; i++) { float y = 106 + i * 62; bool en = Dentro(22, y, 576, 54), on = aj.Fondo == i; d.Caja(22, y, 576, 54, 12, B, on ? 0.11f : en ? 0.075f : 0.04f); d.Aro(48, y + 27, 9, on ? tono : B, on ? 1 : 0.35f, 2); if (on) d.Punto(48, y + 27, 5, tono); d.Texto(n[i], 74, y + 7, 420, 22, 15, 600, 0, B); d.Texto(s[i], 74, y + 28, 440, 18, 12, 400, 0, B, 0.6f); if (i == 3 && Pastilla("Elegir…", 506, y + 13, 80, false)) Pide = "video"; else if (en && Clic) { if (i == 3 && aj.FondoVideo == "") Pide = "video"; else aj.Fondo = i; } }
        if (aj.Fondo == 4) { int van = LetraViva.Escenas.Length - aj.EscenasFuera.Count; d.Texto(van == LetraViva.Escenas.Length ? $"Se turnan las {van} escenas." : van == 1 ? "Sale siempre la misma escena." : $"Se turnan {van} de {LetraViva.Escenas.Length} escenas.", 22, 432, 300, 28, 14, 500, 0, B, 0.92f); if (Pastilla("Elegir las escenas…", 438, 432, 160, true)) pes = 6; aj.LetraSola = Fila("Solo la letra", "El reproductor y el reloj se esconden, y salen al mover el ratón en el escritorio", 22, 472, 576, aj.LetraSola); d.Texto("Cada palabra se calcula por sílabas: las letras solo traen el tiempo de cada línea.", 22, 524, 576, 18, 12, 400, 0, B, 0.5f); }
        else { aj.FondoOscuro = Desliza("Oscurecer", 22, 370 + M4, 576, aj.FondoOscuro); aj.VideoArtista = Fila("Si no tiene video, poner otro del mismo artista", null, 22, 402 + M4, 576, aj.VideoArtista); } string vq = Video(); if (m.C != null && aj.Fondo == 1) { d.Caja(22, 442 + M4, 576, 74, 12, B, 0.045f); d.Texto(vq == "" ? "Buscando video…" : vq, 36, 449 + M4, 548, 22, 13.5f, 600, 0, B, 0.92f); if (Pastilla("Otro video", 36, 478 + M4, 100, false)) Pide = "otro-video"; if (Pastilla("Poner un video mío a esta canción…", 144, 478 + M4, 250, false)) Pide = "video-cancion"; if (Clip.Elegido(m.C) && Pastilla("Quitar elección", 402, 478 + M4, 130, false)) Pide = "video-quitar"; }
        d.Texto("Para buscar videos se mandan los nombres de los artistas al buscador público de Apple.", 22, 526 + M4, 576, 18, 12, 400, 0, B, 0.5f); Cabeza("Stickers", 22, 566 + M4); d.Texto("Cualquier imagen: se le quita el fondo en esta PC, sin subirla a ningún lado.", 22, 594 + M4, 576, 20, 12.5f, 400, 0, B, 0.6f); if (Pastilla("Agregar imagen…", 22, 624 + M4, 150, true, 32)) Pide = "sticker"; if (aj.Stickers.Count > 0 && Pastilla($"Quitar todos ({aj.Stickers.Count})", 184, 624 + M4, 150, false, 32)) aj.Stickers = new(); string es = Estado(); if (es != "") d.Texto(es, 350, 624 + M4, 248, 32, 12.5f, 500, 0, tono); d.Texto("Arrástralo para moverlo. La rueda cambia el tamaño, y con Mayús lo gira. Clic derecho para más.", 22, 666 + M4, 576, 20, 12, 400, 0, B, 0.5f);
    }
    void PEscenas()
    {
        int N = LetraViva.Escenas.Length, van = N - aj.EscenasFuera.Count; d.Texto(van == N ? "Salen todas, barajadas en cada canción. Pulsa una para quitarla." : van == 1 ? "Solo sale una. Pulsa otras para sumarlas." : $"Salen {van} de {N}, barajadas en cada canción.", 22, 58, 470, 28, 13, 450, 0, B, 0.75f); if (Pastilla("Todas", 518, 58, 80, van == N)) aj.EscenasFuera = new();
        for (int i = 0; i < N; i++)
        {
            var (x, y) = Celda(i, 4, 135, 76, 97, 92); bool en = Dentro(x, y, 135, 94), on = !aj.EscenasFuera.Contains(i); d.Caja(x, y, 135, 76, 9, B, 0.05f); if (mv != null) d.Dc.DrawBitmap(mv[i].Lee, new Vortice.RawRectF(x, y, x + 135, y + 76), on || en ? 1 : 0.28f, BitmapInterpolationMode.Linear, null); d.Marco(x - 4, y - 4, 143, 84, 13, Fondo, 1, 8);
        }
        for (int i = 0; i < N; i++)
        {   // los nombres, encima de los marcos que redondean
            var (x, y) = Celda(i, 4, 135, 76, 97, 92); bool en = Dentro(x, y, 135, 94), on = !aj.EscenasFuera.Contains(i), solo = en && Dentro(x + 63, y + 50, 68, 22); Marcar(x, y, 135, 76, on, en, LetraViva.Escenas[i], 9);
            if (en) { d.Caja(x + 63, y + 50, 68, 22, 11, Osc, 0.78f); d.Texto("Solo esta", x + 63, y + 50, 68, 22, 11.5f, solo ? 700 : 500, 1, B); } if (en && Clic) { if (solo) aj.EscenasFuera = LetraViva.Solo(i); else if (!on) aj.EscenasFuera = aj.EscenasFuera.Where(k => k != i).ToList(); else if (van > 1) aj.EscenasFuera = aj.EscenasFuera.Append(i).OrderBy(k => k).ToList(); }
        }
        d.Texto("Dueto: cada cantante de su lado, con su foto y su parte.", 176, 576, 424, 20, 12.5f, 500, 0, B, 0.85f); d.Texto(Voces?.Estado ?? "", 176, 597, 424, 20, 12, 400, 0, tono, 0.95f); if (Pastilla("Quién canta…", 176, 624, 120, false)) { pes = 7; sube = -1; } if (Pastilla("How Duet works", 304, 624, 128, false)) pes = 8; if (Voz.Falta && Pastilla("Bajar Visual C++", 440, 624, 140, true)) Abrir(Voz.Bajar);
        if (aj.Fondo != 4) { d.Texto("Para verlas detrás de los iconos:", 22, 694, 300, 32, 14, 500, 0, B, 0.92f); if (Pastilla("Usar la letra en movimiento", 378, 694, 220, true, 32)) aj.Fondo = 4; } else aj.LetraSola = Fila("Solo la letra", "El reproductor y el reloj se esconden, y salen al mover el ratón en el escritorio", 22, 684, 576, aj.LetraSola); if (aj.Fondo == 4) aj.Acomodar = Fila("Poner el reproductor en la esquina", null, 22, 734, 576, aj.Acomodar);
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
- To fix a line, open “Quién canta…”. In “A mano” (manual) mode, nothing moves on its own.
# Privacy
Audio is analyzed on this PC. It is never uploaded or saved. Aureola listens to your music app, not the microphone; if Windows can't isolate that app, it uses all of the PC's sound output. Only song details (artist, title and length) are sent to LRCLIB, Deezer and Apple. Voice profiles, photos and results stay in the app's data folder.
# Credits
Names, photos, previews and lyrics belong to their owners. Aureola is not affiliated with or endorsed by the artists, Deezer, Apple, LRCLIB or Spotify.";
    void PComo() { if (Pastilla("‹  Escenas", 22, 60, 100, false)) { pes = 6; return; } Cabeza("How Duet works", 136, 60); Escrito(Como, 100, Al - 16); }

    // La guia, en los dos idiomas. Los nombres de los botones van como salen en la app.
    const string GuiaEs = @"# Empezar
- Aureola vive junto al reloj de Windows. Un clic en su icono abre estos ajustes; con clic derecho sale el menú.
- Pon música en cualquier app: la luz del borde se mueve con ella y aparece el reproductor.
- Para tocar música desde Aureola, abre la biblioteca (Ctrl + Alt + B), entra en «Plataformas», elige una e inicia sesión en su página. Aureola no ve tu contraseña.
# Atajos
- Ctrl + Alt + A: ajustes. Ctrl + Alt + B: biblioteca.
- Ctrl + Alt + L: encender o apagar la luz. Ctrl + Alt + K: la letra.
- Ctrl + Alt + F: traer el fondo al frente, y quitarlo.
# Qué hay en cada pestaña
- Luz: el estilo del borde, su grosor, brillo y colores, y en qué lados sale.
- Fondo: videoclip, portada, un video tuyo o la letra en movimiento, detrás de los iconos. También los stickers.
- Escenas: las formas de mostrar la letra en movimiento. Un clic quita o pone una, y «Solo esta» la deja fija. El reproductor se va solo a la esquina; si lo arrastras, se queda donde lo sueltes.
- Reproductor: el diseño, el reloj, el cristal, el volumen y la canción que sigue.
- Letra: el estilo y el tamaño. Si llega antes o después, ajústala con «−0,2 s» y «+0,2 s».
- Sonido: ecualizador y efectos para la app que esté sonando.
- Sistema: iniciar con Windows y no salir en capturas ni grabaciones.
# Fondo al frente
- Ctrl + Alt + F lo pone por delante de todo. Se quita con el mismo atajo, con Esc, con doble clic o al cambiar de app.
- Espacio pausa. Las flechas a los lados cambian de canción; arriba y abajo mueven el volumen. M silencia.
# Dueto
- En Fondo elige «Letra en movimiento», en Escenas marca «Dueto» y pon una canción de dos o más artistas.
- Si una línea sale del lado equivocado, entra en «Quién canta…» y pulsa el nombre. En «A mano» nada se mueve solo.
# Mover las cosas
- Reproductor: arrastra la portada. Letra: arrástrala con los ajustes abiertos.
- Stickers: arrástralos. La rueda cambia el tamaño, Mayús + rueda los gira y el clic derecho da más opciones.
# Si algo no sale
- No hay letra: no todas las canciones tienen letra con tiempos.
- La luz no se mueve: en Luz, apaga «Oír solo la música» para que oiga todo el PC.
- Desaparece a pantalla completa: es por «Apagar a pantalla completa», en Luz.
- Para quitar Aureola: apaga «Iniciar con Windows», sal desde el menú y borra su carpeta.";
    const string GuiaEn = @"# Getting started
- Aureola lives next to the Windows clock. Click its icon to open these settings, or right-click it for the menu. The buttons are in Spanish, so this guide quotes them as they appear.
- Play music in any app: the light around the screen moves with it and the player shows up.
- To play music from Aureola itself, open the library (Ctrl + Alt + B), go to “Plataformas”, pick a service and sign in on its page. Aureola never sees your password.
# Shortcuts
- Ctrl + Alt + A: settings. Ctrl + Alt + B: library.
- Ctrl + Alt + L: light on or off. Ctrl + Alt + K: lyrics on or off.
- Ctrl + Alt + F: bring the background to the front, or put it back.
# What each tab does
- Luz (light): style, thickness, brightness, colors and which edges light up.
- Fondo (background): music video, cover art, your own video or moving lyrics, behind the desktop icons. Stickers too.
- Escenas (scenes): the ways to show moving lyrics. Click one to add or remove it, or use “Solo esta” to keep only that one. The player moves to the corner by itself; if you drag it, it stays where you drop it.
- Reproductor (player): design, clock, glass effect, volume and next song.
- Letra (lyrics): style and size. If lyrics come early or late, adjust them with “−0,2 s” and “+0,2 s”.
- Sonido (sound): equalizer and effects for whichever app is playing.
- Sistema (system): start with Windows, and hide Aureola from screenshots and recordings.
# Background in front
- Ctrl + Alt + F puts it over everything. Leave with the same shortcut, Esc, a double click, or by switching apps.
- Space pauses. Left and right change the song; up and down change the volume. M mutes.
# Duet
- In Fondo choose “Letra en movimiento”, in Escenas turn on “Dueto”, and play a song by two or more artists.
- If a line is on the wrong side, open “Quién canta…” and click the name. In “A mano” (manual) mode, nothing moves on its own.
# Moving things
- Player: drag the cover. Lyrics: drag them while the settings are open.
- Stickers: drag them. The wheel resizes, Shift + wheel rotates, and right-click shows more options.
# If something is missing
- No lyrics: not every song has timed lyrics.
- The light doesn't move: in Luz, turn off “Oír solo la música” so it hears the whole PC.
- It disappears in full screen: that is “Apagar a pantalla completa”, in Luz.
- To remove Aureola: turn off “Iniciar con Windows”, exit from the menu and delete its folder.";
    bool ingles = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";
    void PGuia() { Cabeza(ingles ? "How to use Aureola" : "Cómo usar Aureola", 22, 58); if (Pastilla("Español", 440, 58, 76, !ingles)) { ingles = false; subeT = 0; } if (Pastilla("English", 522, 58, 76, ingles)) { ingles = true; subeT = 0; } Escrito(ingles ? GuiaEn : GuiaEs, 100, Al - 14); }

    /// Un texto largo con titulos (#) y puntos (-), partido en renglones una sola vez. Si no cabe, se baja con la rueda o arrastrando la barra.
    readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(string S, int Que)>> escritos = new(); string leyendo; float subeT, subeTV; bool tiraT; // Que: 0 texto, 1 titulo, 2 primer renglon de un punto, 3 los demas
    void Escrito(string tx, float top, float fin)
    {
        if (!escritos.TryGetValue(tx, out var l)) { l = escritos[tx] = new(); foreach (var li in tx.Split('\n')) { string s = li.Trim(); int q = s.StartsWith("# ") ? 1 : s.StartsWith("- ") ? 2 : 0; if (q > 0) s = s[2..]; float an = q == 2 ? 548 : 564; string r = ""; foreach (var p in s.Split(' ')) { string x = r == "" ? p : r + " " + p; if (d.Ancho(x, 13, q == 1 ? 650 : 400) > an) { l.Add((r, q)); if (q == 2) q = 3; r = p; } else r = x; } l.Add((r, q)); } }
        static float Paso(int q, bool primero) => (q == 1 ? primero ? 21 : 30 : q == 2 ? 20 : 17.5f); if (leyendo != tx) { leyendo = tx; subeT = subeTV = 0; } float tot = 0, alto = fin - top; for (int i = 0; i < l.Count; i++) tot += Paso(l[i].Que, i == 0); float max = Math.Max(0, tot - alto + 6); int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); subeT = Math.Clamp(subeT - ru * 0.75f, 0, max);
        if (max > 0) { float bh = Math.Max(40, alto * alto / tot), by = top + (alto - bh) * subeTV / max; if (Toca(596, top, 20, alto)) tiraT = true; if (!Abajo && !Clic) tiraT = false; if (tiraT) subeT = Math.Clamp((Raton.Y - top - bh / 2) / (alto - bh), 0, 1) * max; d.Caja(604, by, 4, bh, 2, B, tiraT ? 0.5f : 0.25f); } subeTV += (subeT - subeTV) * (float)Math.Min(1, 1 - Math.Exp(-0.016 * 16));
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top, An, fin), AntialiasMode.Aliased); float y = top - subeTV; for (int i = 0; i < l.Count; i++) { var (s, q) = l[i]; y += q == 1 && i > 0 ? 9 : q == 2 ? 2.5f : 0; if (y > top - 24 && y < fin) { if (q == 2) d.Punto(27, y + 9, 2, tono); d.Texto(s, q >= 2 ? 38 : 22, y, 576, 18, 13, q == 1 ? 650 : 400, 0, B, q == 1 ? 1 : i == 0 ? 0.95f : 0.76f); } y += q == 1 ? 21 : 17.5f; } d.Dc.PopAxisAlignedClip();
    }

    /// Quien canta cada linea, por si alguna quedo del lado equivocado.
    void PQuien(Momento m)
    {
        if (Pastilla("‹  Escenas", 22, 60, 100, false)) { pes = 6; return; } var du = Voces?.Ahora; var l = m.L; if (du == null || l == null || m.C?.Clave != du.Clave || du.Quien.Length < 2 || du.De.Length != l.Lineas.Count) { d.Texto(Voces?.Estado ?? "", 22, 110, 576, 24, 14, 500, 0, B, 0.85f); d.Texto("Pon una canción cantada por dos o más artistas, con «Letra en movimiento» de fondo.", 22, 138, 576, 40, 13, 400, 0, B, 0.6f); return; }
        d.Texto(Voces.Estado, 136, 60, 462, 28, 13, 450, 0, B, 0.75f); int n = du.Quien.Length; float an = Math.Min(280, 576f / n - 8); Color De(int a) => (a & 1) == 0 ? tono : Escritorio.Mezcla(Paleta.Rgb(m.Pal[^1]), B, 0.35f); for (int a = 0; a < n; a++) { var q = du.Quien[a]; float x = 22 + a * (an + 8); d.Caja(x, 104, an, 64, 14, B, 0.05f); if (q.Foto != "" && !retratos.ContainsKey(q.Foto)) try { using var b = new Bitmap(q.Foto); using var c = new Bitmap(b, 112, 112); retratos[q.Foto] = d.Subir(c); } catch (Exception e) { Diario.Apuntar("retrato", e); retratos[q.Foto] = null; } if (q.Foto != "" && retratos[q.Foto] is { } f) d.Foto(f, x + 8, 112, 48, 48, 24); else d.Punto(x + 32, 136, 24, De(a), 0.5f); d.Aro(x + 32, 136, 25, De(a), 1, 2); d.Texto(q.Nombre, x + 68, 112, an - 76, 24, 15, 650, 0, B); d.Texto((a & 1) == 0 ? "a la izquierda" : "a la derecha", x + 68, 135, an - 76, 20, 12, 400, 0, B, 0.55f); }
        if (Pastilla("Automático", 22, 176, 100, !du.AMano) && du.AMano) { Voces.AMano(false); Clic = false; } if (Pastilla("A mano", 128, 176, 84, du.AMano) && !du.AMano) { Voces.AMano(true); Clic = false; } d.Texto(du.AMano ? "Pulsa la línea donde entra el otro. Nada se mueve solo." : "Reconoce las voces. Pulsa una línea para corregir solo esa.", 224, 176, 374, 28, 11.5f, 400, 0, B, 0.6f); const float top = 212, fila = 34; float alto = Al - top - 54; var vi = Enumerable.Range(0, l.Lineas.Count).Where(i => l.Lineas[i].S.Trim() != "").ToList(); double t = m.C.Ahora + aj.Desfase; int va = vi.FindLastIndex(i => l.Lineas[i].T <= t); float max = Math.Max(0, vi.Count * fila - alto); int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (ru != 0) sube = Math.Clamp((sube < 0 ? subeV : sube) - ru * 0.75f, 0, max); float quiere = sube >= 0 ? sube : Math.Clamp(va * fila - alto * 0.4f, 0, max); subeV += (quiere - subeV) * (float)(1 - Math.Exp(-m.Dt * 10));
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top, An, top + alto), AntialiasMode.Aliased); for (int k = 0; k < vi.Count; k++) { int i = vi[k]; float y = top + k * fila - subeV; if (y < top - fila || y > top + alto) continue; int a = Math.Min(du.De[i], n - 1); bool ahora = k == va, sabe = du.AMano || du.H[i] != null || du.Fijo[i] >= 0, entra = k == 0 || du.De[vi[k - 1]] != du.De[i]; if (ahora) d.Caja(16, y + 1, 588, fila - 2, 9, B, 0.08f); d.Texto($"{(int)l.Lineas[i].T / 60}:{(int)l.Lineas[i].T % 60:00}", 22, y, 40, fila, 12, 450, 0, B, 0.4f); d.Texto(l.Lineas[i].S, 66, y, 372, fila, 13.5f, ahora ? 650 : 450, 0, B, ahora ? 1 : 0.8f); bool en = Raton.Y > top && Raton.Y < top + alto && Dentro(446, y + 4, 152, fila - 8); d.Caja(446, y + 4, 152, fila - 8, 13, De(a), sabe ? en ? 1 : 0.85f : en ? 0.5f : 0.22f); d.Texto(du.Quien[a].Nombre + (du.AMano ? entra ? "  ·  entra" : "" : du.Fijo[i] >= 0 ? "  ·  tuya" : ""), 452, y + 4, 140, fila - 8, 12.5f, 600, 1, sabe ? Osc : B, sabe ? 1 : 0.7f); if (en && Clic) { Voces.Corregir(i, (a + 1) % n); Clic = false; } }
        d.Dc.PopAxisAlignedClip(); if (Pastilla("Olvidar y volver a escucharla", 22, Al - 44, 220, false)) Voces.Olvidar(); if (sube >= 0 && Pastilla("Seguir la canción", 458, Al - 44, 140, false)) sube = -1; if (!du.AMano) d.Texto("Apagado: aún sin oír", 256, Al - 44, 190, 28, 12, 400, 0, B, 0.45f);
    }
    void PRepro()
    {
        for (int i = 0; i < Escritorio.Disenos.Length; i++) { var (x, y) = Celda(i, 4, 132, 66, 92); bool en = Dentro(x, y, 132, 84), on = aj.Diseno == i && aj.Reproductor; d.Caja(x, y, 132, 66, 10, B, 0.05f); if (mr != null) d.Dc.DrawBitmap(mr[i].Lee, new Vortice.RawRectF(x, y, x + 132, y + 66), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 132, 66, on, en, Escritorio.Disenos[i], 10); if (en && Clic) { aj.Diseno = i; aj.Reproductor = true; } }
        aj.Reproductor = Fila("Reproductor en el escritorio", null, 22, 438, 330, aj.Reproductor); aj.Reloj = Fila("Reloj", null, 384, 438, 214, aj.Reloj); string no = Sigue(); aj.Vecinas = Fila("La canción de antes y la que sigue", no != "" ? no : "Junto al reproductor; púlsalas para ir a ellas", 22, 472, 576, aj.Vecinas); for (int i = 0; i < Escritorio.Relojes.Length; i++) { int x = 22 + i * 83, y = 524; bool en = Dentro(x, y, 78, 62), on = aj.RelojEstilo == i && aj.Reloj; d.Caja(x, y, 78, 42, 8, B, 0.05f); if (mk != null) d.Dc.DrawBitmap(mk[i].Lee, new Vortice.RawRectF(x + 2, y + 8, x + 76, y + 33), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 78, 42, on, en, Escritorio.Relojes[i], 8); if (en && Clic) { aj.RelojEstilo = i; aj.Reloj = true; } }
        Cabeza("Cristal", 22, 600); d.Texto("En Cristal, Vitrina, Tarjeta y Cápsula, en el reloj Cristal y en la letra Cristal liso.", 22, 626, 576, 20, 12, 400, 0, B, 0.5f); aj.Esmerilado = Desliza("Esmerilado", 22, 652, 576, aj.Esmerilado); aj.CristalClaro = Desliza("Claridad", 22, 684, 576, aj.CristalClaro);
        if (Pastilla("Volver a su sitio", 22, 730, 150, false)) { aj.ReproX = aj.ReproY = aj.LetraX = aj.LetraY = -1; Pide = "sitio"; } d.Texto("Se mueve arrastrando la portada.", 186, 730, 190, 28, 12, 400, 0, B, 0.5f); aj.VolumenEnRepro = Fila("Medidor de volumen", null, 392, 728, 206, aj.VolumenEnRepro);
    }
    void PLetra()
    {
        for (int i = 0; i < Letrero.Looks.Length; i++) { var (x, y) = Celda(i, 5, 110, 39, 57); bool en = Dentro(x, y, 110, 54); d.Caja(x, y, 110, 39, 8, B, 0.05f); if (ml != null) d.Dc.DrawBitmap(ml[i].Lee, new Vortice.RawRectF(x, y, x + 110, y + 39), 1, BitmapInterpolationMode.Linear, null); Marcar(x, y, 110, 39, aj.LetraEstilo == i && aj.Letra, en, Letrero.Looks[i].Nombre, 8); if (en && Clic) { aj.LetraEstilo = i; aj.Letra = true; } }
        float y0 = 530; aj.Letra = Fila("Letra sincronizada", "Pide la letra a lrclib.net con el artista y el título", 22, y0, 576, aj.Letra); aj.LetraEncima = Fila("Letra por encima de las ventanas", "Para verla mientras haces otra cosa", 22, y0 + 48, 576, aj.LetraEncima); aj.LetraNavegador = Fila("También para videos del navegador", "Envía el título del video que ves a lrclib.net y al buscador de Apple", 22, y0 + 96, 576, aj.LetraNavegador);
        d.Texto("¿La letra llega antes o después? Ajústala para esta canción:", 22, y0 + 152, 380, 28, 13, 450, 0, B, 0.8f); if (Pastilla("−0,2 s", 400, y0 + 152, 62, false)) Pide = "letra-"; if (Pastilla("+0,2 s", 468, y0 + 152, 62, false)) Pide = "letra+"; d.Texto($"{aj.Desfase:+0.0;-0.0;0} s", 536, y0 + 152, 62, 28, 13, 600, 2, B, 0.8f); aj.LetraTam = Desliza("Tamaño", 22, y0 + 190, 576, aj.LetraTam);
    }
    void PSonido()
    {
        var s = aj.Sonido; aj.SonidoOn = Fila("Efectos de sonido", "Sobre la app que suena, sea cual sea. Al apagarlos, su volumen vuelve a como estaba", 22, 62, 576, aj.SonidoOn); float x = 22, y = 120; foreach (var (n, p) in Sonidos.Ajustados) { float w = d.Ancho(n, 13, 600) + 26; if (x + w > 598) { x = 22; y += 34; } bool on = Igual(p, s); if (Pastilla(n, x, y, w, on && aj.SonidoOn)) { aj.Sonido = s = p.Copia(); aj.SonidoOn = !p.Plano; } x += w + 6; }
        y += 66; string[] f = { "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" }; for (int i = 0; i < 10; i++) { float cx = 48 + i * 58, h = 130; float v = 1 - (s.Eq[i] + 12) / 24; int yo = 100 + i; if (Toca(cx - 24, y - 6, 48, h + 12)) asa = yo; if (!Abajo && !Clic) asa = -1; if (asa == yo) { v = Math.Clamp((Raton.Y - y) / h, 0, 1); s.Eq[i] = MathF.Round((1 - v) * 24 - 12); aj.SonidoOn = true; } d.Caja(cx - 2, y, 4, h, 2, B, 0.14f); float cy = y + h * v, m = y + h / 2; d.Caja(cx - 2, Math.Min(cy, m), 4, MathF.Abs(cy - m), 2, tono); d.Punto(cx, cy, asa == yo ? 9 : 7.5f, B); d.Texto(f[i], cx - 24, y + h + 8, 48, 16, 11.5f, 500, 1, B, 0.6f); d.Texto($"{s.Eq[i]:+0;-0;0}", cx - 24, y - 24, 48, 16, 11, 500, 1, B, asa == yo ? 1 : 0.45f); }
        y += 168; string P(float v) => $"{v * 100:0}%"; float w2 = 280; s.Graves = Desliza("Graves", 22, y, w2, s.Graves, 92, P(s.Graves)); s.Sala = Desliza("Sala", 318, y, w2, s.Sala, 92, P(s.Sala)); s.Ancho = Desliza("Amplitud", 22, y + 34, w2, s.Ancho, 92, P(s.Ancho)); s.Tamano = Desliza("Tamaño", 318, y + 34, w2, s.Tamano, 92, P(s.Tamano)); s.Gira = Desliza("Giro 8D", 22, y + 68, w2, s.Gira, 92, P(s.Gira)); s.Eco = Desliza("Eco", 318, y + 68, w2, s.Eco, 92, P(s.Eco)); s.SinVoz = Desliza("Quitar voz", 22, y + 102, w2, s.SinVoz, 92, P(s.SinVoz)); s.Lofi = Desliza("Lo-fi", 318, y + 102, w2, s.Lofi, 92, P(s.Lofi)); s.Pared = Desliza("Al lado", 22, y + 136, w2, s.Pared, 92, P(s.Pared)); s.Nocturno = Desliza("De noche", 318, y + 136, w2, s.Nocturno, 92, P(s.Nocturno));
        float t = Desliza("Tono", 22, y + 176, 576, (s.Tono + 6) / 12, 92, $"{s.Tono:+0;-0;0}", true); s.Tono = MathF.Round(t * 12 - 6); float ve = Desliza("Velocidad", 22, y + 210, 576, (aj.Velocidad - 0.6f) / 0.8f, 92, $"{aj.Velocidad:0.00}×", true); aj.Velocidad = MathF.Round((0.6f + ve * 0.8f) * 100) / 100; d.Texto("La velocidad solo cambia en la música que tocas desde Aureola. " + Estado(), 22, y + 240, 576, 20, 12, 400, 0, B, 0.5f);
        if (sonAntes == null || !Igual(sonAntes, s)) { if (sonAntes != null && !s.Plano) aj.SonidoOn = true; sonAntes = s.Copia(); }
    }
    int asa = -1; static bool Igual(Sonidos a, Sonidos b) => a.Eq.AsSpan().SequenceEqual(b.Eq) && a.Graves == b.Graves && a.Sala == b.Sala && a.Tono == b.Tono && a.Ancho == b.Ancho && a.Gira == b.Gira && a.SinVoz == b.SinVoz && a.Pared == b.Pared && a.Radio == b.Radio && a.Lofi == b.Lofi && a.Eco == b.Eco && a.Nocturno == b.Nocturno && (a.Sala == 0 || a.Tamano == b.Tamano);
    void PSistema()
    {
        aj.TodasPantallas = Fila("Luz en todas las pantallas", null, 22, 66, 576, aj.TodasPantallas); aj.OcultaAlGrabar = Fila("No salir en capturas ni grabaciones", "Tú lo ves; en OBS, Medal o al compartir pantalla no aparece", 22, 106, 576, aj.OcultaAlGrabar); aj.IconoPortada = Fila("Portada en el icono junto al reloj", null, 22, 158, 576, aj.IconoPortada); bool q = Fila("Iniciar con Windows", null, 22, 198, 576, arranca); if (q != arranca) { arranca = q; Arrancar(q); }
        Cabeza("Atajos", 22, 256); string[,] a = { { "Ctrl + Alt + A", "Abrir este panel" }, { "Ctrl + Alt + B", "Abrir la biblioteca" }, { "Ctrl + Alt + L", "Encender o apagar la luz" }, { "Ctrl + Alt + K", "Encender o apagar la letra" }, { "Ctrl + Alt + F", "Traer el fondo al frente, y quitarlo" } }; for (int i = 0; i < 5; i++) { d.Caja(22, 292 + i * 36, 130, 28, 7, B, 0.08f); d.Texto(a[i, 0], 22, 292 + i * 36, 130, 28, 12.5f, 600, 1, B, 0.9f); d.Texto(a[i, 1], 168, 292 + i * 36, 400, 28, 14, 450, 0, B, 0.8f); }
        if (Pastilla("Abrir la biblioteca", 22, 492, 170, true, 32)) Pide = "biblioteca"; if (Pastilla("Abrir la carpeta de datos", 204, 492, 200, false, 32)) Abrir(Ajustes.Carpeta);
    }
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run"; static bool Arranca() { try { using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue("Aureola") != null; } catch { return false; } }
    static void Arrancar(bool si) { try { using var k = Registry.CurrentUser.CreateSubKey(Run); if (si) k.SetValue("Aureola", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("Aureola", false); } catch (Exception e) { Diario.Apuntar("arranque", e); } }
    public override void Soltar() { foreach (var f in retratos.Values) f?.Dispose(); retratos.Clear(); foreach (var g in new[] { mr, ml, mk, mv }) if (g != null) foreach (var x in g) { x.Dibuja.Dispose(); x.Lee.Dispose(); x.R.Dispose(); x.T.Dispose(); x.C.Dispose(); } mr = ml = mk = mv = null; em?.Dispose(); em = null; lm?.Dispose(); lm = null; }
}

/// La biblioteca: buscar, mi musica, listas, me gusta y lo escuchado.
public sealed class HojaBiblioteca : Hoja
{
    public override string Titulo => "Aureola · Biblioteca"; public override int An => 940; public override int Al => 660; readonly Biblioteca b; readonly Propio pr; readonly Servicio yt; int sec; string q = "", hecha = null, nueva; Lista abierta; List<Pista> res = new(), vista = new(); float sube, subeV; double quieto, parp; int ver = -1; string claveVista = ""; volatile bool buscando; string cab = ""; double reloj; Pista menu; Vector2 menuEn;
    readonly Dictionary<string, (ID2D1Bitmap1 B, long Uso)> fotos = new(); readonly ConcurrentDictionary<string, Bitmap> listas = new(); readonly HashSet<string> pedidas = new(); static readonly System.Threading.SemaphoreSlim cola = new(4); long uso;
    ListaYt ytL, ytHecha; volatile List<Pista> ytP = new(); volatile bool ytLee, ytFalta; volatile string ytMal = ""; string yf = "";
    public HojaBiblioteca(Biblioteca bi, Propio p, Servicio u, Ajustes a) { b = bi; pr = p; yt = u; aj = a; } readonly Ajustes aj; public Volumen Vol; bool tirando; public void Ver(int s) { sec = s; abierta = null; sube = 0; }

    public bool Listo => ytL != null && ytHecha == ytL && !ytLee; public int DeYt => vista.Count(p => p.EsYt); public int Seccion => sec;
    public string Resumen() { var v = vista; return $"{v.Count} a la vista, {v.Count(p => p.EsYt)} de YouTube Music, {v.Count(p => p.Foto != "" && fotos.ContainsKey(p.Foto))} con portada cargada, primera «{v.FirstOrDefault()?.Titulo}» de {v.FirstOrDefault()?.Artista}, falta={ytFalta} mal={ytMal}"; }
    public void Escribir(string s) { foreach (char c in s) Teclas.Enqueue(c); }
    void Buscar(string t, bool artista = false) { string yo = t; hecha = t; buscando = true; cab = artista ? $"Más de {t}" : $"Resultados para «{t}»"; Task.Run(async () =>
        {   // primero lo tuyo y el catalogo; las canciones completas de YouTube Music se suman en cuanto llegan
            var y = artista ? Task.FromResult(new List<Pista>()) : yt.Buscar(t); var r = await b.Buscar(t, artista); if (hecha == yo) { res = r; buscando = false; ver = -1; sube = subeV = 0; }
            var z = await y; if (hecha == yo && z.Count > 0) { res = r.Where(p => p.EsLocal).Concat(z.Take(12)).Concat(r.Where(p => !p.EsLocal)).ToList(); ver = -1; }
        });
    }
    void TocarYt(Pista p, bool azar = false) { pr.Seguir(false); yt.TocarPista(p, sec == 5 ? ytL?.Id : null, azar); }
    void TocarMia(IEnumerable<Pista> l, Pista p) { if (yt.Sonando) yt.Pausar(); pr.Tocar(l, p); }
    void AbrirYt(ListaYt l) { ytL = l; ytP = new(); yf = ""; ytMal = ""; ytFalta = false; sube = subeV = 0; ver = -1; if (!yt.Conectada) return; ytHecha = l; ytLee = true; Task.Run(async () => { try { bool todo = await yt.Abrir(l.Id, x => { if (ytL == l) { ytP = ytP.Concat(x).ToList(); ver = -1; } }); if (ytL == l) ytFalta = !todo; } catch (Exception e) { if (ytL == l) ytMal = e.Message; } finally { if (ytL == l) { ytLee = false; ver = -1; } } }); }
    static string Navegador() { try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"); string p = k?.GetValue("ProgId") as string ?? ""; return p.StartsWith("Brave") ? "brave" : p.StartsWith("MSEdge") ? "edge" : p.StartsWith("Opera") ? "opera" : p.StartsWith("Vivaldi") ? "vivaldi" : "chrome"; } catch { return "chrome"; } }
    string copiado = ""; double copiadoEn;

    /// Tus listas de YouTube Music, o como conectarlas la primera vez.
    void Rejilla(Momento m)
    {
        const float X = 234, W = 682; var l = yt.Listas; bool co = yt.Conectada; d.Texto(yt.Nombre, X, 24, 300, 32, 21, 650, 0, B); float fx = X + d.Ancho(yt.Nombre, 21, 650) - 146;
        if (!yt.Hondo) { var a = yt.Web.Ahora; d.Texto(yt.Web.Estado != "" ? yt.Web.Estado : "En esta plataforma la música se elige en su propia ventana. Al cerrarla sigue sonando.", X, 66, W, 26, 15, 450, 0, B, 0.8f); if (Pastilla("Abrir la ventana", X, 106, 160, true, 34)) yt.Web.Ensenar(); if (a != null) { Foto(a.Foto, X, 170, 220, 16); d.Texto(a.Titulo, X + 244, 214, W - 244, 34, 24, 700, 0, B); d.Texto(a.Artista, X + 244, 250, W - 244, 26, 16, 450, 0, B, 0.7f); } return; }
        d.Punto(fx + 168, 41, 4.5f, co ? Color.FromArgb(84, 214, 164) : Color.FromArgb(255, 176, 87)); d.Texto(co ? yt.Leyendo ? "Leyendo tus listas…" : yt.Anuncio && yt.Sonando ? "Suena un anuncio" : "Conectado" : yt.Dentro ? "Conectando…" : "Sin conexión con el navegador", fx + 180, 28, 240, 26, 12.5f, 500, 0, B, 0.65f); if (co && !yt.Leyendo && Pastilla("Actualizar", X + W - 100, 26, 100, false)) Task.Run(yt.Actualizar);
        if (yt.Dentro && (yt.Web.Puesto?.Id == "sdk" ? yt.Sesion != true : l.Count == 0 && (!co || yt.Sesion == false))) { bool sdk = yt.Web.Puesto?.Id == "sdk"; d.Texto(yt.Web.Estado != "" ? yt.Web.Estado : !co && !sdk ? "Abriendo YouTube Music…" : sdk ? "Entra con tu cuenta de Spotify para ver tus listas." : "Entra con tu cuenta para ver tus listas. Sin cuenta también puedes buscar y tocar.", X, 74, W, 26, 15, 450, 0, B, 0.85f); if ((co || sdk) && Pastilla("Entrar con mi cuenta", X, 112, 186, true, 34)) Entrar(); return; }
        if (l.Count == 0 && !co)
        {
            if (Pastilla("Mejor tocar desde Aureola, sin navegador", X + W - 300, 26, 300, true)) { yt.Web.Usar("ytm"); return; }
            string na = Navegador(), dir = na + "://extensions", car = System.IO.Path.Combine(AppContext.BaseDirectory, "extension"); d.Texto("Para ver aquí tus listas, agrega la extensión a tu navegador. Es una sola vez.", X, 74, W, 26, 15, 450, 0, B, 0.85f); (string, string, string, string)[] p = { ("1", "Abre la página de extensiones", dir, "Copiar dirección"), ("2", "Activa el modo de desarrollador", "El interruptor está arriba a la derecha de esa página", null), ("3", "Pulsa «Cargar descomprimida» y elige esta carpeta", car, "Copiar ruta") };
            for (int i = 0; i < 3; i++) { float y = 118 + i * 84; d.Caja(X, y, W, 72, 13, B, 0.05f); d.Punto(X + 36, y + 36, 17, tono); d.Texto(p[i].Item1, X + 19, y + 19, 34, 34, 16, 700, 1, Osc); d.Texto(p[i].Item2, X + 70, y + 13, 440, 24, 15, 600, 0, B); d.Texto(p[i].Item3, X + 70, y + 37, p[i].Item4 == null ? 580 : 440, 20, 12.5f, 450, 0, B, 0.6f); if (p[i].Item4 != null && Pastilla(copiado == p[i].Item3 && reloj - copiadoEn < 2 ? "Copiada" : p[i].Item4, X + W - 146, y + 22, 132, false)) { copiado = p[i].Item3; copiadoEn = reloj; Pide = "copiar:" + p[i].Item3; } }
            d.Texto("La extensión solo entra en music.youtube.com y solo habla con esta PC.", X, 384, W, 22, 13, 450, 0, B, 0.6f); d.Texto("Lee tus listas y toca canciones. No ve tu contraseña ni cambia nada de tu cuenta.", X, 406, W, 22, 13, 450, 0, B, 0.6f); return;
        }
        if (co && yt.Sesion == false) { d.Texto(yt.Dentro ? "Entra con tu cuenta para tener tus listas al día." : "Inicia sesión en music.youtube.com en tu navegador y tus listas aparecen aquí.", X, 74, W, 26, 15, 450, 0, B, 0.85f); if (yt.Dentro) { if (Pastilla("Entrar con mi cuenta", X, 112, 186, true, 32)) Entrar(); } else if (Pastilla("Abrir YouTube Music", X, 112, 176, true, 32)) Abrir("https://music.youtube.com"); if (l.Count == 0) return; }
        else if (l.Count == 0) { d.Texto(yt.Leyendo ? "Leyendo tus listas…" : yt.Aviso != "" ? yt.Aviso : yt.Falta ? "Abre una pestaña de YouTube Music para que pueda leerlas." : "No hay listas en esta cuenta.", X, 74, W, 26, 15, 450, 0, B, 0.75f); if (yt.Falta && !yt.Leyendo && Pastilla("Abrir pestaña y leer", X, 112, 180, true, 32)) Task.Run(async () => { await yt.AbrirPestana(); await yt.Actualizar(); }); return; }
        const float CW = 160, CH = 218, top = 74; float g = (W - 4 * CW) / 3, dy0 = co && yt.Sesion == false ? 84 : 0, t = top + dy0, alto = Al - t - 8, tot = (l.Count + 3) / 4 * CH; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); sube = Math.Clamp(sube - ru * 0.9f, 0, Math.Max(0, tot - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16)); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(X - 10, t - 6, X + W + 10, Al - 8), AntialiasMode.PerPrimitive); ListaYt abre = null;
        for (int i = Math.Max(0, (int)(subeV / CH)) * 4; i < l.Count; i++) { float x = X + i % 4 * (CW + g), y = t + i / 4 * CH - subeV; if (y > Al) break; var q = l[i]; bool en = Raton.Y > t && Dentro(x, y, CW, CH - 10), su = yt.SuenaLista == q.Id && yt.Sonando; if (en) d.Caja(x - 6, y - 6, CW + 12, CH - 2, 16, B, 0.07f); Foto(q.Foto, x, y, CW, 12); if (su) d.Marco(x, y, CW, CW, 12, tono, 1, 3); d.Texto(q.Titulo, x, y + CW + 5, CW, 22, 14, 600, 0, su ? Escritorio.Mezcla(tono, B, 0.3f) : B); d.Texto(q.Sub, x, y + CW + 25, CW, 18, 12, 400, 0, B, 0.55f); if (en && Clic) abre = q; }
        d.Dc.PopAxisAlignedClip(); if (tot > alto) { float h = Math.Max(30, alto * alto / tot); d.Caja(X + W + 13, t + (alto - h) * subeV / (tot - alto), 4, h, 2, B, 0.25f); } if (abre != null) AbrirYt(abre);
    }
    void Entrar() { if (yt.Web.Puesto?.Id == "sdk") yt.Spotify.Entrar(); else yt.Web.Ensenar(yt.Web.Puesto?.Id == "ytm" ? "https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fmusic.youtube.com%2F" : null); }
    float Parrafo(string s, float x, float y, float w, float tam, float a) { string l = ""; foreach (var p in s.Split(' ')) { string q = l == "" ? p : l + " " + p; if (l != "" && d.Ancho(q, tam, 450) > w) { d.Texto(l, x, y, w + 20, tam + 6, tam, 450, 0, B, a); y += tam + 5; l = p; } else l = q; } d.Texto(l, x, y, w + 20, tam + 6, tam, 450, 0, B, a); return y + tam + 5; }

    /// De donde sale la musica. Al elegir una, Aureola la toca ella misma.
    void Plataformas()
    {
        const float X = 234, W = 682, CW = 334, CH = 88; var we = yt.Web; d.Texto("Plataformas", X, 24, 400, 32, 21, 650, 0, B); d.Texto("Elige de dónde sale la música. Aureola la toca ella misma, sin abrir otra app.", X, 56, W, 22, 13.5f, 450, 0, B, 0.65f);
        for (int i = 0; i < Web.Sitios.Length; i++) { var s = Web.Sitios[i]; float x = X + i % 2 * (CW + 14), y = 92 + i / 2 * (CH + 12); bool on = we.Puesto == s, en = Dentro(x, y, CW, CH); d.Caja(x, y, CW, CH, 14, on ? s.Tinte : B, on ? 0.16f : en ? 0.09f : 0.05f); if (on) d.Marco(x + 1, y + 1, CW - 2, CH - 2, 14, s.Tinte, 0.9f, 2); d.Punto(x + 40, y + CH / 2, 22, s.Tinte); d.Texto(s.Letra, x + 18, y + CH / 2 - 14, 44, 28, s.Letra.Length > 1 ? 14 : 17, 800, 1, Osc); d.Texto(s.Nombre, x + 76, y + 11, 200, 24, 15.5f, 650, 0, B); Parrafo(s.Id == "ytm" && we.PuedeBrave && aj.ConBrave ? "Tus listas y la búsqueda salen aquí mismo. Sin anuncios, con Brave." : s.Nota, x + 76, y + 36, CW - 96, 12, 0.65f); if (on) d.Texto("En uso", x + CW - 80, y + 12, 66, 20, 12, 700, 2, s.Tinte); if (en && Clic && !on) { we.Usar(s.Id); Clic = false; } }
        float Y = 404; var p = we.Puesto; if (p == null) { d.Texto("Ahora mismo ninguna: Aureola acompaña a la app que tengas abierta, como Rustify o tu navegador.", X, Y, W, 24, 13.5f, 450, 0, B, 0.65f); return; } var sp = yt.Spotify; bool sdk = p.Id == "sdk", dentro = yt.Sesion == true; string av = we.Estado != "" ? we.Estado : sdk && sp.Aviso != "" ? sp.Aviso : "";
        if (sdk && !dentro)
        {
            string id = aj.SpotifyId; bool ok = id.Length == 32; (string, string, string)[] ps = { ("1", "Crea una app en el panel de Spotify, con una cuenta Premium", "Abrir panel"), ("2", "En Redirect URIs pega " + SpotifyApi.Vuelta + " y marca Web API y Web Playback SDK", copiado == SpotifyApi.Vuelta && reloj - copiadoEn < 2 ? "Copiada" : "Copiar"), ("3", "Escribe o pega aquí su Client ID", null) };
            for (int i = 0; i < 3; i++) { float y = Y + i * 38; d.Punto(X + 14, y + 14, 12, tono); d.Texto(ps[i].Item1, X, y + 1, 28, 26, 13, 700, 1, Osc); d.Texto(ps[i].Item2, X + 38, y, i == 2 ? 230 : 540, 28, 13, 500, 0, B, 0.9f); if (ps[i].Item3 != null && Pastilla(ps[i].Item3, X + W - 104, y, 104, false)) { if (i == 0) Abrir("https://developer.spotify.com/dashboard"); else { copiado = SpotifyApi.Vuelta; copiadoEn = reloj; Pide = "copiar:" + SpotifyApi.Vuelta; } } }
            float cy = Y + 76; d.Caja(X + 268, cy, 300, 28, 8, B, 0.09f); if (ok) d.Marco(X + 268, cy, 300, 28, 8, tono, 0.8f, 1.5f); d.Texto(id == "" ? "32 letras y números" : id, X + 278, cy, 284, 28, 13, 500, 0, B, id == "" ? 0.4f : 1); if (parp % 1 < 0.55 && !ok) d.Caja(X + 279 + (id == "" ? -3 : d.Ancho(id, 13, 500)), cy + 6, 1.5f, 16, 0.7f, tono); if (id != "" && Pastilla("Borrar", X + W - 104, cy, 104, false)) { aj.SpotifyId = ""; aj.Guardar(); }
            if (Pastilla(sp.Entrando ? "Esperando permiso…" : "Entrar con Spotify", X, Y + 124, 176, ok, 34) && ok) { aj.Guardar(); sp.Entrar(); } if (av != "") d.Texto(av, X + 192, Y + 124, W - 192, 34, 13, 500, 0, tono); d.Texto("La contraseña la escribes en la página de Spotify, no aquí. Con esta vía Spotify no permite letra ni videoclip de fondo.", X, Y + 172, W, 20, 12, 400, 0, B, 0.55f); d.Texto("Si tu cuenta es gratis, usa la tarjeta «Spotify»: ahí sí salen la letra y el videoclip.", X, Y + 192, W, 20, 12, 400, 0, B, 0.55f); return;
        }
        d.Texto(sdk ? "Dentro como " + (sp.Quien == "" ? "tu cuenta" : sp.Quien) : p.Id == "ytm" && dentro ? "Con tu cuenta" : p.Nombre + " está en uso", X, Y, W, 28, 17, 650, 0, B); d.Texto(av != "" ? av : p.Id == "ytm" ? dentro ? "Tus listas están en el menú de la izquierda." : "Puedes buscar y tocar sin cuenta. Para tus listas, entra con ella." : sdk ? "Tus listas están en el menú de la izquierda." : "Entra con tu cuenta en su ventana y elige qué escuchar. Al cerrarla sigue sonando.", X, Y + 28, W, 22, 13.5f, 450, 0, av != "" ? tono : B, av != "" ? 1 : 0.65f);
        float bx = X; bool Bo(string s, float w, bool on) { bool r = Pastilla(s, bx, Y + 66, w, on, 34); bx += w + 10; return r; } if (!sdk && Bo(p.Id == "ytm" && !dentro ? "Entrar con mi cuenta" : "Abrir su ventana", 176, true)) { if (p.Id == "ytm" && !dentro) Entrar(); else we.Ensenar(); } if (p.Id == "ytm" && !dentro && Bo("Abrir su ventana", 146, false)) we.Ensenar(); if (Bo("Cerrar sesión", 122, false)) { if (sdk) sp.Salir(); else we.Olvidar(); } if (Bo("Dejar de usarla", 136, false)) we.Usar("");
        d.Texto(sdk ? "«Cerrar sesión» borra de esta PC el permiso que diste. También puedes quitarlo en tu cuenta de Spotify." : p.Id == "ytm" && we.EnBrave ? "El bloqueo es el que trae Brave. YouTube cambia a menudo, así que alguna vez puede colarse un anuncio." : "Es la página oficial, con sus anuncios si tu cuenta es gratis. Aureola no ve tu contraseña.", X, Y + 116, W, 20, 12, 400, 0, B, 0.5f); d.Texto(we.EnBrave ? "Mientras está en uso ocupa cerca de 1 GB de memoria, como un navegador abierto." : "Mientras está en uso ocupa entre 500 y 800 MB de memoria, como una pestaña del navegador.", X, Y + 136, W, 20, 12, 400, 0, B, 0.5f);
        if (p.Id == "ytm" && we.PuedeBrave) { bool cb = Fila("Sin anuncios, con Brave", "Usa un Brave aparte, solo para Aureola. No toca el tuyo: ni tus pestañas ni tu sesión", X, Y + 172, W, aj.ConBrave); if (cb != aj.ConBrave) we.CambiarBrave(cb); }
    }
    void Foto(string f, float x, float y, float l, float r)
    {
        if (fotos.TryGetValue(f ?? "", out var g) && g.B != null) { fotos[f] = (g.B, ++uso); d.Foto(g.B, x, y, l, l, r); return; } d.Caja(x, y, l, l, r, B, 0.08f); d.Punto(x + l * 0.42f, y + l * 0.64f, l * 0.10f, B, 0.3f); d.Caja(x + l * 0.48f, y + l * 0.28f, l * 0.05f, l * 0.37f, 1, B, 0.3f); d.Caja(x + l * 0.48f, y + l * 0.28f, l * 0.16f, l * 0.06f, 1, B, 0.3f); if (string.IsNullOrEmpty(f) || !pedidas.Add(f)) return;
        Task.Run(async () => { await cola.WaitAsync(); try { var i = await Biblioteca.Portada(f, 160); if (i != null) listas[f] = i; } finally { cola.Release(); } });
    }
    public override void Pintar(Momento m)
    {
        Antes(m); reloj += m.Dt; parp += m.Dt; quieto += m.Dt; while (Teclas.TryDequeue(out char ch)) { if (nueva != null) { if (ch == 8) { if (nueva.Length > 0) nueva = nueva[..^1]; } else if (ch == 13) { if (nueva.Trim() != "") { lock (b.K) if (!b.T.Listas.Any(l => l.Nombre == nueva.Trim())) b.T.Listas.Add(new Lista { Nombre = nueva.Trim() }); b.Cambio(); } nueva = null; } else if (ch == 27) nueva = null; else if (!char.IsControl(ch) && nueva.Length < 40) nueva += ch; continue; } if (sec == 6 && abierta == null) { if (yt.Web.Puesto?.Id == "sdk" && yt.Sesion != true) { if (ch == 8) { if (aj.SpotifyId.Length > 0) aj.SpotifyId = aj.SpotifyId[..^1]; } else if (Uri.IsHexDigit(ch) && aj.SpotifyId.Length < 32) aj.SpotifyId += char.ToLowerInvariant(ch); } continue; } if (sec == 5 && abierta == null) { if (ytL == null) continue; if (ch == 8) { if (yf.Length > 0) yf = yf[..^1]; } else if (ch == 27) { if (yf != "") yf = ""; else { ytL = null; sube = subeV = 0; } } else if (!char.IsControl(ch) && yf.Length < 60) yf += ch; sube = 0; continue; } if (ch == 8) { if (q.Length > 0) q = q[..^1]; } else if (ch == 27) q = ""; else if (ch == 13) quieto = 9; else if (!char.IsControl(ch) && q.Length < 80) { q += ch; sec = 0; } if (ch != 13) quieto = 0; }
        foreach (var k in listas.Keys.Take(3).ToArray()) if (listas.TryRemove(k, out var bm)) { fotos[k] = (m.D.Subir(bm), ++uso); bm.Dispose(); } if (fotos.Count > 140) { var v = fotos.OrderBy(f => f.Value.Uso).First(); v.Value.B?.Dispose(); fotos.Remove(v.Key); pedidas.Remove(v.Key); }
        if (q.Trim().Length > 1 && hecha != q && quieto > 0.45) Buscar(q); else if (q == "" && sec == 0 && hecha != (m.C?.Artista ?? "") && m.C?.Artista is { Length: > 0 } ar && !m.C.ArtistaDeducido) Buscar(ar, true);
        d.Empezar(m.Destino, m.Esc, false); d.Caja(0, 0, 210, Al, 0, B, 0.03f); string[] n = { "Buscar", "Mi música", "Me gusta", "Escuchado", "Lo más oído", yt.Nombre, "Plataformas" }; int[] ord = { 0, 5, 1, 2, 3, 4, 6 }; for (int f = 0; f < 7; f++) { int i = ord[f]; bool on = sec == i && abierta == null, en = Dentro(12, 18 + f * 38, 186, 34); if (on || en) d.Caja(12, 18 + f * 38, 186, 34, 9, on ? tono : B, on ? 1 : 0.06f); d.Texto(n[i], 26, 18 + f * 38, 160, 34, 14.5f, on ? 650 : 500, 0, on ? Osc : B, on ? 1 : 0.85f); if (en && Clic) { sec = i; abierta = null; ytL = null; sube = subeV = 0; menu = null; Clic = false; } }
        d.Texto("Listas", 26, 298, 120, 24, 13, 650, 0, B, 0.55f); if (Pastilla("+", 166, 296, 30, false, 26)) nueva = ""; List<Lista> ls; lock (b.K) ls = b.T.Listas.ToList(); float ly = 328; foreach (var l in ls.Take(5)) { bool on = abierta == l, en = Dentro(12, ly, 186, 30); if (on || en) d.Caja(12, ly, 186, 30, 8, on ? tono : B, on ? 1 : 0.06f); d.Texto(l.Nombre, 26, ly, 130, 30, 14, on ? 650 : 450, 0, on ? Osc : B, on ? 1 : 0.85f); d.Texto(l.P.Count.ToString(), 150, ly, 38, 30, 12, 450, 2, on ? Osc : B, 0.6f); if (en && Clic) { abierta = l; sube = subeV = 0; menu = null; } ly += 33; } if (nueva != null) { d.Caja(12, ly, 186, 30, 8, B, 0.12f); d.Texto(nueva == "" ? "Nombre y Enter" : nueva, 26, ly, 160, 30, 14, 500, 0, B, nueva == "" ? 0.4f : 1); }
        if (Vol is { Ahora: >= 0 } vo && m.C != null)
        {   // el volumen de lo que suena, y cuanto esta sonando
            float y = Al - 146, vx = 40, w = 154, v = vo.Ahora, su = m.C.Sonando ? Math.Clamp(MathF.Pow(Math.Max(0, m.O.Nivel), 0.55f) * 1.25f, 0, 1) : 0; bool al = Dentro(12, y - 12, 24, 24), ba = Dentro(vx - 6, y - 12, w + 12, 24); if (al && Clic) { vo.Callar(); Clic = false; } if (ba && Clic) tirando = true; if (!Abajo && !Clic) tirando = false; if (tirando) { v = Math.Clamp((Raton.X - vx) / w, 0, 1); vo.Poner(v); } if (ba || al) { int ru0 = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (ru0 != 0) vo.Mover(ru0 > 0 ? 0.05f : -0.05f); }
            float a0 = al ? 1 : 0.8f, x = 24; d.Caja(x - 8, y - 3, 5, 6, 1, B, a0); d.Poligono(B, a0, new(x - 5, y - 2.5f), new(x + 1, y - 7), new(x + 1, y + 7), new(x - 5, y + 2.5f)); if (v <= 0) d.Trazo(new Vector2[] { new(x + 4, y - 4), new(x + 11, y + 4) }, false, B, a0, 1.8f); else { d.Arco(x + 1, y, 5, 0.9f, 2.24f, B, a0, 1.7f); if (v > 0.5f) d.Arco(x + 1, y, 9, 0.8f, 2.34f, B, a0, 1.7f); }
            float g = ba || tirando ? 7 : 5; d.Caja(vx, y - g / 2, w, g, g / 2, B, 0.18f); if (v > 0) { float l = Math.Max(g, w * v); d.Caja(vx, y - g / 2, l, g, g / 2, B, 0.45f); if (su > 0.01f) d.Caja(vx, y - g / 2, Math.Max(g, l * su), g, g / 2, tono); } if (ba || tirando) { d.Punto(vx + w * v, y, 6.5f, B); d.Texto(MathF.Round(v * 100) + " %", vx + w - 60, y - 27, 60, 16, 11.5f, 650, 2, B, 0.9f); }
        }
        var sv = pr.Ahora; var wv = yt.Web.Ahora; if (wv != null && (wv.Toca || !pr.Sonando))
        {   // lo que toca la plataforma, con sus botones
            float du = (float)wv.Dur, po = (float)(wv.Pos + (wv.Toca ? (DateTime.UtcNow - wv.En).TotalSeconds : 0)); Foto(wv.Foto, 16, Al - 126, 44, 7); d.Texto(wv.Titulo, 70, Al - 128, 130, 22, 13.5f, 650, 0, B); d.Texto(wv.Artista, 70, Al - 108, 130, 20, 12, 450, 0, B, 0.65f); if (Pastilla("‹‹", 16, Al - 70, 40, false)) yt.Web.Mandar("ant"); if (Pastilla(wv.Toca ? "Pausa" : "Tocar", 60, Al - 70, 80, true)) yt.Web.Mandar("pausa"); if (Pastilla("››", 144, Al - 70, 40, false)) yt.Web.Mandar("sig");
            if (yt.Web.Puesto?.Id == "sdk") { if (Pastilla("Ver en Spotify", 16, Al - 36, 168, false, 24)) Abrir("https://open.spotify.com/track/" + yt.SuenaV); } else if (Pastilla("Ver su ventana", 16, Al - 36, 168, false, 24)) yt.Web.Ensenar(); d.Caja(16, Al - 80, 178, 3, 1.5f, B, 0.18f); if (du > 0) { d.Caja(16, Al - 80, 178 * Math.Clamp(po / du, 0, 1), 3, 1.5f, tono); if (Toca(16, Al - 88, 178, 16)) yt.Web.Mandar("ir", (Raton.X - 16) / 178); }
        }
        else if (sv != null) { Foto(sv.Foto, 16, Al - 126, 44, 7); d.Texto(sv.Titulo, 70, Al - 128, 130, 22, 13.5f, 650, 0, B); d.Texto(sv.Artista, 70, Al - 108, 130, 20, 12, 450, 0, B, 0.65f); if (Pastilla("‹‹", 16, Al - 70, 40, false)) pr.Mover(-1); if (Pastilla(pr.Sonando ? "Pausa" : "Tocar", 60, Al - 70, 80, true)) pr.Seguir(!pr.Sonando); if (Pastilla("››", 144, Al - 70, 40, false)) pr.Mover(1); if (Pastilla("Azar", 16, Al - 36, 66, pr.Azar, 24)) pr.Azar = !pr.Azar; if (Pastilla(pr.Repite == 2 ? "Repite 1" : "Repite", 88, Al - 36, 96, pr.Repite > 0, 24)) pr.Repite = (pr.Repite + 1) % 3; float av = pr.Dur > 0 ? (float)(pr.Pos / pr.Dur) : 0; d.Caja(16, Al - 80, 178, 3, 1.5f, B, 0.18f); d.Caja(16, Al - 80, 178 * av, 3, 1.5f, tono); if (Toca(16, Al - 88, 178, 16)) pr.Ir(pr.Dur * (Raton.X - 16) / 178); }

        const float X = 234, W = 682; float y0 = 24; string ti; if (sec == 6 && abierta == null) { Plataformas(); Despues(); return; } if (sec == 5 && abierta == null && ytL == null) { Rejilla(m); Despues(); return; } bool enYt = sec == 5 && abierta == null; if (enYt && yt.Conectada && ytHecha != ytL) AbrirYt(ytL); // se abrio antes de que el navegador conectara
        if (enYt) { if (Pastilla("‹ Volver", X, 18, 88, false)) { ytL = null; sube = subeV = 0; Despues(); return; } d.Texto(yf == "" ? "Escribe para filtrar" : "Filtro: " + yf, X + 102, 18, 380, 28, 13, 500, 0, yf == "" ? B : tono, yf == "" ? 0.45f : 1); y0 = 54; ti = ytL.Titulo; }
        else if (abierta != null) ti = abierta.Nombre; else if (sec == 0) { d.Caja(X, 18, W, 42, 21, B, 0.09f); d.Aro(X + 23, 37, 6.5f, B, 0.6f, 2); d.Trazo(new Vector2[] { new(X + 28, 42), new(X + 33, 47) }, false, B, 0.6f, 2); d.Texto(q == "" ? "Busca canciones, artistas o discos" : q, X + 44, 18, W - 70, 42, 15.5f, 450, 0, B, q == "" ? 0.45f : 1); if (parp % 1 < 0.55 && nueva == null) d.Caja(X + 45 + (q == "" ? -3 : Math.Min(W - 74, d.Ancho(q, 15.5f, 450))), 30, 1.6f, 18, 0.8f, tono); y0 = 74; ti = cab; } else ti = n[sec];
        d.Texto(ti, X, y0, 420, 32, 21, 650, 0, B); float bx = X + W; if (sec == 1 && abierta == null) { if (Pastilla("Agregar carpeta…", bx - 140, y0 + 2, 140, true)) Pide = "carpeta"; bx -= 150; } if (abierta != null && Pastilla("Borrar lista", bx - 110, y0 + 2, 110, false)) { lock (b.K) b.T.Listas.Remove(abierta); b.Cambio(); abierta = null; } else if (abierta != null) bx -= 120;
        string cv = $"{sec}|{abierta?.Nombre}|{hecha}|{b.Version}|{(sec == 1 ? q : "")}{(enYt ? ytL.Id + ytP.Count + yf : "")}"; if (cv != claveVista || ver < 0) { claveVista = cv; ver = 1; lock (b.K) vista = abierta != null ? abierta.P.ToList() : sec switch { 5 => yf == "" ? ytP : ytP.Where(p => Clip.Llano(p.Titulo + p.Artista + p.Album).Contains(Clip.Llano(yf))).ToList(), 0 => res, 1 => b.T.Local.ToList(), 2 => b.T.Gustan.ToList(), 3 => b.T.Oidas.ToList(), _ => b.T.Oidas.Where(p => p.Veces > 0).OrderByDescending(p => p.Veces).ToList() }; } var v2 = vista; if (enYt && v2.FirstOrDefault(p => p.EsYt) is { } pri) { if (Pastilla("Tocar todo", bx - 100, y0 + 2, 100, true)) TocarYt(pri); if (Pastilla("Al azar", bx - 188, y0 + 2, 82, false)) TocarYt(pri, true); } else if (v2.Any(p => p.Suena) && sec != 0 && Pastilla("Tocar todo", bx - 100, y0 + 2, 100, false)) TocarMia(v2, v2.First(p => p.Suena)); if (enYt) { string pi = yt.Anuncio && yt.Sonando ? "Suena un anuncio. Tu canción sigue después" : ytMal != "" ? ytMal : ytLee ? $"{ytP.Count} canciones, leyendo…" : ytFalta ? $"{ytP.Count} canciones. Faltan más" : ytP.Count > 0 ? $"{v2.Count} canciones" : ""; d.Texto(pi, X, y0 + 30, 400, 20, 12.5f, 450, 0, B, 0.6f); if (!(yt.Anuncio && yt.Sonando) && ytFalta && !ytLee && Pastilla("Abrir pestaña y leer el resto", X + 170, y0 + 28, 210, false, 24)) { var l0 = ytL; Task.Run(async () => { await yt.AbrirPestana(); if (ytL == l0) AbrirYt(l0); }); } y0 += 16; }
        float top = y0 + 44, alto = Al - top - 12, fila = 54; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (menu == null) sube -= ru * 0.75f; sube = Math.Clamp(sube, 0, Math.Max(0, v2.Count * fila - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16));
        string vac = enYt ? v2.Count > 0 ? null : ytLee ? "Leyendo la lista…" : ytMal != "" ? "No se pudo leer esta lista." : !yt.Conectada ? yt.Dentro ? "Conectando…" : "Abre tu navegador para ver las canciones de esta lista." : yf != "" ? "Ninguna canción coincide con ese filtro." : "Esta lista está vacía." : b.Estado != "" ? b.Estado : buscando && sec == 0 ? "Buscando…" : v2.Count > 0 ? null : abierta != null ? "Esta lista está vacía. En cualquier canción, los tres puntos la agregan aquí." : sec switch { 0 => q == "" ? "Escribe para buscar en tu música y en el catálogo de Apple." : "No se encontró nada con ese nombre.", 1 => "Agrega una carpeta con tus canciones. Los archivos se quedan donde están.", 2 => "Marca el corazón en el reproductor y la canción aparece aquí.", _ => "Lo que escuches en cualquier app aparece aquí después de 20 segundos." }; if (vac != null) d.Texto(vac, X, top + 8, W, 26, 14, 450, 0, B, 0.6f);
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(X - 10, top + (vac != null && v2.Count > 0 ? 34 : 0), X + W + 10, Al - 8), AntialiasMode.PerPrimitive); for (int i = Math.Max(0, (int)(subeV / fila) - 1); i < v2.Count; i++)
        {
            float y = top + i * fila - subeV; if (y > Al) break; var p = v2[i]; bool en = Raton.Y > top && Dentro(X - 8, y, W + 16, fila - 4) && menu == null, su = p.EsYt ? yt.Sonando && p.Id == "yt:" + yt.SuenaV : sv != null && pr.Sonando && sv.Id == p.Id, fal = p.Id.StartsWith("falta:"); if (en || su) d.Caja(X - 8, y, W + 16, fila - 4, 10, su ? tono : B, su ? 0.16f : 0.055f); Foto(p.Foto, X, y + 4, 42, 7); d.Texto(p.Titulo, X + 56, y + 4, 400, 22, 14.5f, 600, 0, su ? Escritorio.Mezcla(tono, B, 0.3f) : B, fal ? 0.35f : 1); d.Texto(p.Artista + (p.Album != "" ? "  ·  " + p.Album : ""), X + 56, y + 25, 400, 19, 12.5f, 400, 0, B, 0.6f);
            string der = sec == 4 && abierta == null ? $"{p.Veces} {(p.Veces == 1 ? "vez" : "veces")}" : fal ? "no disponible" : p.Id.StartsWith("http") ? "avance 30 s" : p.EsYt && p.Dur <= 0 ? "completa" : p.Dur > 0 ? $"{(int)p.Dur / 60}:{(int)p.Dur % 60:00}" : ""; d.Texto(der, X + W - 160, y + 4, 110, 42, 12.5f, 450, 2, B, 0.55f); bool pu = Dentro(X + W - 38, y + 8, 34, 34); for (int k = 0; k < 3; k++) d.Punto(X + W - 28 + k * 7, y + 25, 1.8f, B, pu ? 1 : en ? 0.8f : 0.35f); if (en && Clic) { if (pu) { menu = p; menuEn = new(X + W - 236, Math.Min(y + 40, Al - 300)); Clic = false; } else if (p.Suena) TocarMia(v2, p); else if (!fal) TocarYt(p); }
        }
        d.Dc.PopAxisAlignedClip(); if (v2.Count * fila > alto) { float h = Math.Max(30, alto * alto / (v2.Count * fila)); d.Caja(X + W + 13, top + (alto - h) * subeV / (v2.Count * fila - alto), 4, h, 2, B, 0.25f); } if (menu != null) Menu(ls); Despues();
    }
    static string Fuera(Pista p, bool yt) { string s = Uri.EscapeDataString(p.Artista + " " + p.Titulo); return yt ? "https://music.youtube.com/search?q=" + s : "https://open.spotify.com/search/" + s; }
    void Menu(List<Lista> ls)
    {
        var op = new List<(string, Action)>(); var p = menu; if (p.Suena) op.Add(("Poner después", () => pr.Luego(p))); op.Add(("Me gusta / ya no", () => b.Gustar(p))); foreach (var l in ls.Take(5)) op.Add(("Agregar a " + l.Nombre, () => b.Agregar(l.Nombre, p))); if (abierta != null) { var a = abierta; op.Add(("Quitar de esta lista", () => { lock (b.K) a.P.RemoveAll(x => x.Id == p.Id); b.Cambio(); })); } if (!p.Id.StartsWith("falta:")) op.Add((p.EsYt ? "Tocar en " + yt.Nombre : "Oír completa en " + yt.Nombre, () => TocarYt(p))); op.Add(("Buscar en Spotify", () => Abrir(Fuera(p, false))));
        float w = 240, h = op.Count * 32 + 12, x = menuEn.X, y = Math.Min(menuEn.Y, Al - h - 8); d.Caja(x - 2, y + 2, w + 4, h + 6, 14, Color.Black, 0.4f); d.Caja(x, y, w, h, 12, Color.FromArgb(44, 41, 54)); d.Marco(x, y, w, h, 12, B, 0.12f, 1); for (int i = 0; i < op.Count; i++) { float oy = y + 6 + i * 32; bool en = Dentro(x, oy, w, 32); if (en) d.Caja(x + 5, oy + 1, w - 10, 30, 8, B, 0.10f); d.Texto(op[i].Item1, x + 16, oy, w - 28, 32, 13.5f, 500, 0, B, 0.92f); if (en && Clic) { op[i].Item2(); menu = null; return; } } if (Clic) menu = null;
    }
    public override void Soltar() { foreach (var f in fotos.Values) f.B?.Dispose(); fotos.Clear(); pedidas.Clear(); }
}
