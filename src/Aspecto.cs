using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Vortice.Direct2D1;

namespace Aureola;

public sealed class EstiloGuardado { public string Nombre { get; set; } = ""; public string Codigo { get; set; } = ""; }

/// Todo el aspecto de Aureola en un codigo corto, para guardarlo o pasarselo a alguien. Solo lleva numeros de estilo: nada de la persona, ni archivos, ni cuentas.
public static class Aspecto
{
    const byte Version = 1; const string Pre = "AUREOLA-"; static byte B(float v) => (byte)Math.Clamp(MathF.Round(v * 200), 0, 255); static float F(byte b) => b / 200f;
    static byte Suma(byte[] b, int n) { uint h = 2166136261; for (int i = 0; i < n; i++) h = (h ^ b[i]) * 16777619; return (byte)(h ^ h >> 8 ^ h >> 16 ^ h >> 24); }

    public static string De(Ajustes a)
    {
        int si = 0; void S(int i, bool v) { if (v) si |= 1 << i; } S(0, a.LuzOn); S(1, a.Reproductor); S(2, a.Reloj); S(3, a.Letra); S(4, a.LetraEncima); S(5, a.Acomodar); S(6, a.LetraSola); S(7, a.VideoArtista); uint es = 0; foreach (int i in a.EscenasFuera) if (i is >= 0 and < 32) es |= 1u << i;
        var b = new byte[] { Version, (byte)si, (byte)a.Estilo, (byte)a.Colores, (byte)a.Zona, B(a.Grosor), B(a.Brillo), B(a.Chispas), B(a.FondoOscuro), B(a.Esmerilado), B(a.CristalClaro), B(a.LetraTam), (byte)(a.Fondo == 3 ? 2 : a.Fondo), (byte)a.Diseno, (byte)a.RelojEstilo, (byte)a.LetraEstilo, (byte)es, (byte)(es >> 8), (byte)(es >> 16), (byte)(es >> 24), 0 }; b[^1] = Suma(b, b.Length - 1);
        return Pre + Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }
    /// El codigo que haya dentro de cualquier texto pegado, o null.
    public static string Busca(string s) => s != null && Regex.Match(s, @"AUREOLA-[A-Za-z0-9_-]{28}(?![A-Za-z0-9_-])") is { Success: true } m && Lee(m.Value) != null ? m.Value : null;
    static byte[] Lee(string c)
    {
        try { string s = c[Pre.Length..].Replace('-', '+').Replace('_', '/'); var b = Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '=')); return b.Length == 21 && Suma(b, 20) == b[20] && b[0] == Version && b[2] < Luz.Estilos.Length && b[3] < Panel.Fijas.Length && b[4] < 5 && b[12] < 5 && b[13] < Escritorio.Disenos.Length && b[14] < Escritorio.Relojes.Length && b[15] < Letrero.Looks.Length ? b : null; } catch (FormatException) { return null; }
    }
    public static bool Pon(Ajustes a, string codigo)
    {
        if (Lee(codigo) is not { } b) return false; bool S(int i) => (b[1] >> i & 1) == 1; a.LuzOn = S(0); a.Reproductor = S(1); a.Reloj = S(2); a.Letra = S(3); a.LetraEncima = S(4); a.Acomodar = S(5); a.LetraSola = S(6); a.VideoArtista = S(7); a.Estilo = b[2]; a.Colores = b[3]; a.Zona = b[4]; a.Grosor = F(b[5]); a.Brillo = F(b[6]); a.Chispas = F(b[7]); a.FondoOscuro = F(b[8]); a.Esmerilado = F(b[9]); a.CristalClaro = F(b[10]); a.LetraTam = F(b[11]); a.Fondo = b[12]; a.Diseno = b[13]; a.RelojEstilo = b[14]; a.LetraEstilo = b[15];
        uint es = BitConverter.ToUInt32(b, 16); var fu = Enumerable.Range(0, LetraViva.Escenas.Length).Where(i => (es >> i & 1) == 1).ToList(); if (fu.Count >= LetraViva.Escenas.Length) fu.Clear(); a.EscenasFuera = fu; return true;
    }
    /// Una copia con ese aspecto puesto, para las muestras.
    public static Ajustes Muestra(string codigo) { var a = new Ajustes(); return Pon(a, codigo) ? a : null; }

    static string H(int luz, int col, int dis, int rel, int fondo, float grosor = 0.45f, float brillo = 0.75f, float chispas = 0.6f, int zona = 0, int letra = 0, bool conLetra = true, bool reloj = true, params int[] escenas) => De(new Ajustes { Estilo = luz, Colores = col, Diseno = dis, RelojEstilo = rel, Fondo = fondo, Grosor = grosor, Brillo = brillo, Chispas = chispas, Zona = zona, LetraEstilo = letra, Letra = conLetra, Reloj = reloj, EscenasFuera = escenas.Length == 0 ? new() : Enumerable.Range(0, LetraViva.Escenas.Length).Except(escenas).ToList() });
    /// Los que trae Aureola.
    public static readonly (string Nombre, string Codigo)[] Hechos = {
        ("Cristal", H(0, 0, 12, 6, 2)), ("Noche de neón", H(6, 6, 4, 3, 2, 0.4f, 0.9f)), ("Tornamesa", H(14, 3, 1, 2, 2, 0.35f, 0.6f)), ("Fiesta", H(8, 1, 0, 1, 4, 0.6f, 1f, 1f, 0, 0, true, false, 0, 5, 6, 14, 16, 18)), ("Fogata", H(10, 3, 10, 5, 2, 0.5f, 0.85f)), ("Galaxia", H(13, 6, 3, 0, 2, 0.7f, 0.9f, 0.9f)),
        ("Cinta de los 80", H(9, 6, 2, 3, 4, 0.4f, 0.8f, 0.6f, 0, 0, true, true, 8, 10, 6)), ("Cómic", H(23, 1, 5, 1, 4, 0.5f, 0.9f, 1f, 0, 0, true, false, 16, 11, 0)), ("Lluvia", H(17, 2, 7, 4, 2, 0.5f, 0.7f, 0.8f)), ("Hielo", H(26, 5, 13, 5, 2, 0.4f, 0.8f, 0.7f)), ("Casi nada", H(3, 5, 4, 0, 0, 0.2f, 0.5f, 0.3f, 1, 0, false)), ("Solo la letra", H(0, 0, 4, 0, 4, 0.2f, 0.4f, 0.4f, 0, 0, true, false)),
    };
}

/// La pagina de estilos: los que trae Aureola, los tuyos, y el codigo para compartirlos.
public sealed partial class Panel
{
    Mini[] mEst; string[] mEstDe; string avisoE = ""; double avisoT; float esS, esSV; string nomE; public volatile string Pegado; /* lo que habia en el portapapeles, traido por el hilo de ventanas */
    List<(string N, string C, bool Mio)> EstilosV() => aj.Estilos.Select(x => (x.Nombre, x.Codigo, true)).Concat(Aspecto.Hechos.Select(x => (Di(x.Nombre), x.Codigo, false))).ToList();
    (float X, float Y) SitioE(int i) => (22 + i % 3 * 196, 206 + i / 3 * 140 - esSV); void AvisarE(string s) { avisoE = s; avisoT = 4; }
    void AntesEstilos(Momento m)
    {
        var v = EstilosV(); float e = m.Esc; int w = (int)(184 * e), h = (int)(104 * e); if (mEst == null) { mEst = Enumerable.Range(0, 24).Select(_ => Nueva(m, w, h)).ToArray(); mEstDe = new string[24]; } em ??= new Escritorio(); muestra ??= new Cancion { App = "Aureola", Titulo = Di("Tu canción"), Artista = Di("Tu artista"), Duracion = 200, Pos = 70, Sonando = true, Serie = 1 };
        for (int q = 0; q < v.Count && q < 24; q++)
        {   // cada uno por turnos: la luz con sus colores, y encima su reproductor y su reloj
            var (_, y) = SitioE(q); if (y < 40 || y > Fc || (turno + q) % 4 != 0 && mEstDe[q] == v[q].C) continue; var a = Aspecto.Muestra(v[q].C); if (a == null) continue; var mi = mEst[q]; var pal = a.Colores > 0 ? Fijas[a.Colores] : m.Pal; var c1 = Paleta.Rgb(pal[1]); var c2 = Paleta.Rgb(pal[3]);
            m.Luz.Ctx.ClearRenderTargetView(mi.R, new Vortice.Mathematics.Color4(0.045f, 0.04f, 0.065f, 1)); m.D.Empezar(mi.Dibuja, e, false); for (int k = 9; k > 0; k--) { m.D.Punto(50, 118, k * 13, c1, 0.035f); m.D.Punto(150, -12, k * 13, c2, 0.035f); } m.D.Acabar();
            if (a.LuzOn && m.Luz.Preparar(a.Estilo)) { float pr = m.Luz.Presencia; m.Luz.Presencia = 1; var al = new AjusteLuz { Estilo = a.Estilo, Grosor = Math.Max(a.Grosor, 0.3f), Brillo = a.Brillo, Chispas = a.Chispas, Zona = a.Zona }; m.Luz.Con(pal, () => m.Luz.Pintar(mi.R, w, h, 0, 0, w, h, 0.115f * e, al, m.O, 0, 0, true)); m.Luz.Presencia = pr; m.Luz.Ctx.OMSetBlendState(null); }
            if (a.Fondo == 4) { m.D.Empezar(mi.Dibuja, e, false); m.D.Texto(Di("tu letra"), 0, 30, 184, 44, 30, 850, 1, Color.White, 1, 0.6f); m.D.Acabar(); } else { if (a.Reproductor) { m.D.Empezar(mi.Dibuja, 0.150f * e, false); m.D.Correr((184 / 0.150f - Escritorio.An) / 2, 118 + (a.Reloj ? 74 : 0)); em.Reproductor(m.D, m.C ?? muestra, m.O, pal, a.Diseno, m.Dt); m.D.Correr(0, 0); m.D.Acabar(); } if (a.Reloj) { m.D.Empezar(mi.Dibuja, 0.135f * e, false); m.D.Correr((184 / 0.135f - Escritorio.RelojAn) / 2, 42); em.Reloj(m.D, DateTime.Now, pal, a.RelojEstilo); m.D.Correr(0, 0); m.D.Acabar(); } }
            m.Luz.Ctx.CopyResource(mi.C, mi.T); mEstDe[q] = v[q].C;
        }
    }
    void PEstilos(Momento m)
    {
        if (Pegado is { } pe) { Pegado = null; if (Aspecto.Busca(pe) is { } co) { aj.EstiloAntes = Aspecto.De(aj); Aspecto.Pon(aj, co); AvisarE(Di("Puesto. Si no te gusta, vuelve al de antes.")); } else AvisarE(pe.Contains("AUREOLA-") ? Di("Ese código está incompleto o es de una versión más nueva.") : Di("No hay ningún código de Aureola copiado.")); }
        while (Teclas.TryDequeue(out char ch)) if (nomE != null) { if (ch == 8) { if (nomE.Length > 0) nomE = nomE[..^1]; } else if (ch == 27) nomE = null; else if (ch == 13) Guardar_(); else if (!char.IsControl(ch) && nomE.Length < 24) nomE += ch; }
        void Guardar_() { string no = nomE.Trim(); if (no == "") return; aj.Estilos = aj.Estilos.Where(x => x.Nombre != no).Prepend(new EstiloGuardado { Nombre = no, Codigo = Aspecto.De(aj) }).Take(12).ToList(); nomE = null; AvisarE(Dif($"Guardado como «{no}».")); }
        Cabeza(Di("Estilos"), 22, 62); d.Texto(Di("Un clic y cambia todo: la luz, el reproductor, el reloj, la letra y los colores."), 22, 92, 576, 20, 13, 400, 0, B, 0.65f);
        if (nomE != null) { d.Caja(22, 122, 330, 34, Esq(17, 34), tono, 0.22f); d.Texto(nomE == "" ? Di("Ponle un nombre") : nomE, 38, 122, 300, 34, 14, 550, 0, B, nomE == "" ? 0.5f : 1); if (reloj % 1 < 0.55) d.Caja(39 + (nomE == "" ? -3 : d.Ancho(nomE, 14, 550)), 131, 1.6f, 16, 0.8f, tono); if (Pastilla(Di("Guardar"), 362, 123, 100, nomE.Trim() != "", 32)) Guardar_(); if (Pastilla(Di("Cancelar"), 470, 123, 100, false, 32)) nomE = null; }
        else { if (Pastilla(Di("Copiar el código del mío"), 22, 123, 190, true, 32)) { Pide = "copiar:" + Dif($"Mi estilo de Aureola: {Aspecto.De(aj)}"); AvisarE(Di("Copiado. Pégalo donde quieras; quien lo reciba lo pega aquí.")); } if (Pastilla(Di("Pegar un código"), 220, 123, 140, false, 32)) Pide = "pegar-estilo"; if (Pastilla(Di("Guardar el mío"), 368, 123, 130, false, 32)) nomE = ""; }
        if (avisoT > 0) { avisoT -= m.Dt; d.Texto(avisoE, 22, 164, 400, 26, 13, 550, 0, tono, (float)Math.Min(1, avisoT * 2)); } if (aj.EstiloAntes != "" && aj.EstiloAntes != Aspecto.De(aj) && Pastilla(Di("Volver al de antes"), 438, 163, 160, false, 28)) { string ya = Aspecto.De(aj); Aspecto.Pon(aj, aj.EstiloAntes); aj.EstiloAntes = ya; AvisarE(Di("Listo, como estaba.")); }
        var v = EstilosV(); const float T0 = 200; float alto = Fc - T0, tot = (v.Count + 2) / 3 * 140 + 10; int ru = Interlocked.Exchange(ref Rueda, 0); esS = Math.Clamp(esS - ru * 0.8f, 0, Math.Max(0, tot - alto)); esSV += (esS - esSV) * (float)(1 - Math.Exp(-m.Dt * 14)); string yo = Aspecto.De(aj);
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, T0, Ac, Fc), AntialiasMode.Aliased); for (int i = 0; i < v.Count && i < 24; i++)
        {
            var (x, y) = SitioE(i); if (y < T0 - 140 || y > Fc) continue; bool on = v[i].C == yo, en = Raton.Y > T0 && Dentro(x, y, 184, 126); if (mEst != null && mEstDe[i] != null) d.Dc.DrawBitmap(mEst[i].Lee, new Vortice.RawRectF(x, y, x + 184, y + 104), 1, BitmapInterpolationMode.Linear, null); d.Marco(x - 4, y - 4, 192, 112, 15, Fondo, 1, 8); Marcar((int)x, (int)y, 184, 104, on, en, null, 11); d.Texto(v[i].N, x, y + 107, v[i].Mio ? 184 : 184, 20, 12.5f, on ? 700 : 550, 1, B, on ? 1 : 0.8f);
            if (v[i].Mio && en) { bool qu = Dentro(x + 156, y + 6, 22, 22), cp = Dentro(x + 128, y + 6, 22, 22); d.Punto(x + 167, y + 17, 11, Color.Black, qu ? 0.9f : 0.6f); d.Trazo(new System.Numerics.Vector2[] { new(x + 163, y + 13), new(x + 171, y + 21) }, false, B, 1, 1.8f); d.Trazo(new System.Numerics.Vector2[] { new(x + 171, y + 13), new(x + 163, y + 21) }, false, B, 1, 1.8f); d.Punto(x + 139, y + 17, 11, Color.Black, cp ? 0.9f : 0.6f); d.Marco(x + 134, y + 12, 7, 8, 2, B, 1, 1.4f); d.Marco(x + 137, y + 15, 7, 8, 2, B, 1, 1.4f); if (Clic && qu) { string no = v[i].N; aj.Estilos = aj.Estilos.Where(z => z.Nombre != no).ToList(); Clic = false; } else if (Clic && cp) { Pide = "copiar:" + Dif($"Mi estilo de Aureola: {v[i].C}"); AvisarE(Di("Copiado. Pégalo donde quieras; quien lo reciba lo pega aquí.")); Clic = false; } }
            if (en && Clic && !on) { aj.EstiloAntes = yo; Aspecto.Pon(aj, v[i].C); AvisarE(Dif($"Puesto «{v[i].N}».")); Clic = false; }
        }
        d.Dc.PopAxisAlignedClip(); if (tot > alto) { float h = Math.Max(30, alto * alto / tot); d.Caja(Ac - 9, T0 + (alto - h) * esSV / (tot - alto), 3, h, 1.5f, B, 0.25f); }
    }
}
