using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Aureola;

/// Lo que hace falta para pintar un cuadro. Medidas de la pantalla en pixeles; lo demas se calcula en puntos.
public struct Toma { public int W, H, Ox, Oy, Diseno; public Cancion? K; public Letra? L; public double Seg, Reloj, Dt; public Vector3[] Pal; public Oido O; public float Alfa, Arr, Aba, Mover /* hueco de arriba para el reloj, en puntos */; public DateTime Hora; public bool Botones, Transparente; }

/// Los otros modos, hechos con las mismas piezas que las escenas: karaoke, reproductores, relojes, siempre encendida y los mandos que salen al tocar.
public sealed partial class LetraViva
{
    public static readonly string[] Reproductores = { "Cristal", "Vinilo", "Casete", "Órbita", "Cartel", "Polaroid", "Horizonte" }, Relojes = { "Fino", "Cartel", "Agujas", "En palabras", "Arco del día", "Neón" };
    const string Fina = "Fina", Ligera = "Ligera", Firme = "Firme"; public readonly List<(float X, float Y, float W, float H, string Q)> Zonas = new(); readonly List<(float, float, float, float, string)> zn = new(); double tf = -1, rl; float giro, brazo; readonly float[] barras = new float[96]; Toma tm; float va; string pulsado = ""; double pulsoEn = -9; float sArr, sAba; Vector4 cA, cB, cC;
    public void Pulsar(string q, double reloj) { pulsado = q; pulsoEn = reloj; }

    void Abre(in Toma x)
    {
        tm = x; can = x.K; Medidas(x.W, x.H); t = x.Seg; tf = rl = x.Reloj; bom = x.O.Bombo; niv = Nivelado(x.O); Tonos(x.Pal); Portada(x.K, x.Pal, x.Reloj); Empieza(); zn.Clear(); float e = 2 * alto540 / x.H; sArr = x.Arr * e + x.Mover; sAba = x.Aba * e; bool su = x.K?.Sonando == true; float dt = (float)Math.Clamp(x.Dt, 0, 0.1); if (su) giro = (giro + dt * 2.6f) % (MathF.Tau * 40); brazo += ((su ? 1 : 0) - brazo) * (1 - MathF.Exp(-dt * 6)); va = x.K is { Duracion: > 0 } k ? (float)Math.Clamp(x.Seg / k.Duracion, 0, 1) : 0;
        for (int i = 0; i < barras.Length; i++) { float q = su ? Banda(i * 63f / (barras.Length - 1)) : 0; barras[i] += (q - barras[i]) * (1 - MathF.Exp(-dt * 26)); } cA = Vivo(cV); cB = mono ? T(cO, 0.84f, 0.10f) : T(cO, 0.84f, 0.16f); cC = Hn(cV, 0.17f, 0.05f);
    }
    void Cierra(int modo) { Pinta(tm.W, tm.H, tm.Ox, tm.Oy, modo, tm.Alfa, tm.Alfa); tf = -1; if (tm.Botones) lock (Zonas) { Zonas.Clear(); Zonas.AddRange(zn); } }
    float Banda(float b) { int i = Math.Clamp((int)b, 0, 62); float f = b - i; return (tm.O.Izq[i] + tm.O.Der[i]) / 2 * (1 - f) + (tm.O.Izq[i + 1] + tm.O.Der[i + 1]) / 2 * f; } static string Min(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
    void Zona(float x, float y, float w, float h, string q) => zn.Add((x, y, w, h, q)); float Toque(string q) { double d = rl - pulsoEn; return pulsado == q && d < 0.24 ? 1 - 0.16f * MathF.Sin((float)(d / 0.24) * MathF.PI) : 1; }

    // ---- piezas de mas ----
    void Foto(Vector3 ce, float w, float h, Vector3 ux, Vector3 uy, float red, float alfa, float tinte = 1, float gris = 0, float suave = 0, Vector4? trozo = null) { if (alfa <= 0.004f || n >= Tope) return; var p = Vector3.Transform(ce - ux * (w / 2) - uy * (h / 2), M); pz[n++] = new Pieza { O = new(p, 4), Ex = new(Vector3.TransformNormal(ux * w, M), alfa), Ey = new(Vector3.TransformNormal(uy * h, M), suave), Uv = trozo ?? new(0, 0, 1, 1), A = new(tinte, tinte, tinte, 0), B = new(gris, 0, 0, 0), M = new(0, 0, 0, Math.Min(red, Math.Min(w, h) / 2)) }; }
    void Vidrio(Vector3 ce, float w, float h, float red, float alfa, float por = 0.95f, float mas = 0.07f) { if (alfa <= 0.004f || n >= Tope) return; const float m = 2; var p = ce - new Vector3(w / 2 + m, h / 2 + m, 0); pz[n++] = new Pieza { O = new(Vector3.Transform(p, M), 5), Ex = new(Vector3.TransformNormal(Ux * (w + 2 * m), M), alfa), Ey = new(Vector3.TransformNormal(Uy * (h + 2 * m), M), 0), Uv = new(m, 0, 0, 0), A = new(por, mas, 0, 0), M = new(0, 0, 0, Math.Min(red, Math.Min(w, h) / 2)) }; }
    /// Un arco: desde y hasta en vueltas, empezando arriba y como las agujas del reloj.
    void Arco(Vector2 ce, float r, float g, float a0, float a1, Vector4 co, float alfa, float suave = 0, float suma = 0) { if (alfa <= 0.004f || n >= Tope || a1 <= a0) return; float l = 2 * (r + g + suave + 3); co.W = 0; var b = co; b.W = suma; var p = new Vector3(ce.X - l / 2, ce.Y - l / 2, 0); pz[n++] = new Pieza { O = new(Vector3.Transform(p, M), 6), Ex = new(Vector3.TransformNormal(Ux * l, M), alfa), Ey = new(Vector3.TransformNormal(Uy * l, M), suave), Uv = new(g, a0, a1, 0), A = co, B = b, M = new(0, 0, 0, r) }; }
    /// Un velo que va de nada a todo: 1 hacia abajo, -1 hacia arriba, 2 hacia la derecha, -2 hacia la izquierda.
    void Velo(Vector3 ce, float w, float h, Vector4 co, float alfa, float hacia) { int n0 = n; Caja(ce, w, h, Ux, Uy, 0, co, co, alfa); if (n > n0) pz[n0].Uv.W = hacia; }
    void Icono(char c, float x, float y, float tam, Vector4 co, float alfa, float sombra = 0) { if (sombra > 0) Letra_("Iconos", c, new(x, y + tam * 0.05f, 0), tam, Ux, Uy, Negro, Negro, alfa * sombra, 0.22f); Letra_("Iconos", c, new(x, y, 0), tam, Ux, Uy, co, co, alfa); }
    void Sombra(Vector3 ce, float w, float h, float red, float alfa, float baja = 26, float suave = 60) => Caja(ce + new Vector3(0, baja, 0), w * 0.97f, h * 0.97f, Ux, Uy, red, Negro, Negro, alfa, suave);
    /// Un renglon de texto. x es el borde izquierdo, el centro o el derecho segun ali (0, 1, 2). Si no cabe encoge un poco; si ni asi, corre despacio con los bordes desvanecidos.
    float Rotulo(string f, string s, float x, float y, float tam, float max, int ali, Vector4 co, float alfa, float sombra = 0, float min = 0.80f, float aire = 0, float borde = 0)
    {
        if (s == "" || alfa <= 0.004f) return 0; var me = tipos.Medir(f, s); float an = me.Ancho * tam + aire * (s.Length - 1); if (an > max) { float k = Math.Max(min, max / an); tam *= k; aire *= k; an *= k; } bool corre = an > max + 1; float x0 = ali == 0 || corre && ali == 0 ? x : ali == 1 ? x - (corre ? max : an) / 2 : x - (corre ? max : an), iz = x0, fuera = 0, vuelta = an + tam * 1.6f; if (corre) { double q = rl % (vuelta / 80 + 3); fuera = (float)Math.Max(0, q - 3) * 80; }
        for (int v = 0; v < (corre ? 2 : 1); v++) for (int i = 0; i < s.Length; i++) { float px = x0 + me.X[i] * tam + aire * i - fuera + v * vuelta, al = alfa; if (corre) { float w = tam * 0.6f; if (px < iz - w || px > iz + max) continue; al *= Math.Clamp((px + w * 0.4f - iz) / (tam * 0.7f), 0, 1) * Math.Clamp((iz + max - px - w * 0.5f) / (tam * 0.9f), 0, 1); if (fuera == 0 && v == 0 && px < iz + tam) al = alfa; } if (sombra > 0) Letra_(f, s[i], new(px, y + tam * 0.05f, 0), tam, Ux, Uy, Negro, Negro, al * sombra, 0.26f); Letra_(f, s[i], new(px, y, 0), tam, Ux, Uy, co, co, al, 0, 0, 0, 0, 0, 0, false, borde); } return Math.Min(an, max);
    }
    void Avance(float x, float y, float w, Vector4 lleno, Vector4 vacio, float g, float alfa, bool tiempos = true, float tam = 34) { Caja(new(x + w / 2, y, 0), w, g, Ux, Uy, g, vacio, vacio, 0.26f * alfa); if (can is { Duracion: > 0 }) { float l = Math.Max(g, w * va); Caja(new(x + l / 2, y, 0), l, g, Ux, Uy, g, lleno, lleno, alfa); Punto(new(x + l, y, 0), g * 1.15f, lleno, alfa); if (tiempos) { Rotulo(Chat, Min(t), x, y + tam * 1.75f, tam, 300, 0, vacio, 0.72f * alfa); Rotulo(Chat, "-" + Min(Math.Max(0, can.Duracion - t)), x + w, y + tam * 1.75f, tam, 300, 2, vacio, 0.72f * alfa); } if (can.PuedeIr) Zona(x, y - 50, w, 100, "ir"); } }
    void Mandos(float cx, float cy, float k, Vector4 fondo, Vector4 tinta, Vector4 sueltos, float alfa, float sep = 230)
    {
        float r = 92 * k * Toque("pausa"); Caja(new(cx, cy + 12 * k, 0), r * 2, r * 2, Ux, Uy, 999, Negro, Negro, 0.28f * alfa, 34 * k); Punto(new(cx, cy, 0), r, fondo, alfa); Icono(can?.Sonando == true ? Iconos.Pausa : Iconos.Toca, cx, cy, 104 * k * Toque("pausa"), tinta, alfa); Zona(cx - 110 * k, cy - 110 * k, 220 * k, 220 * k, "pausa");
        foreach (int s in new[] { -1, 1 }) { string q = s < 0 ? "ant" : "sig"; Icono(s < 0 ? Iconos.Ant : Iconos.Sig, cx + s * sep * k, cy, 92 * k * Toque(q), sueltos, 0.95f * alfa, 0.3f); Zona(cx + s * sep * k - 95 * k, cy - 95 * k, 190 * k, 190 * k, q); }
    }

    // ---- mandos que salen al tocar, la hora pequena y el nombre del modo ----
    /// hud: 0..1 los mandos; nombre: 0..1 el nombre del modo; hora: 0..1 la hora de arriba.
    public void Encima(in Toma x, float hud, float nombre, float hora, int modo, bool bloqueado, string aviso, float sube)
    {
        Abre(x); tf = rl; var B = Blanco; float X = asp960, Y = alto540, ar = -Y + sArr + (vert ? 26 : 30), ab = Y - sAba - (vert ? 60 : 34); if (hora > 0.01f) { float k = vert ? 1 : 0.8f; float cl = modo == Modo.Letra ? claro : 0; var ti = Me(B, Hn(cV, 0.24f, 0.07f), cl); float so = 0.5f * (1 - cl); bool rep = modo == Modo.Reproductor; float hx = vert ? 0 : rep ? X * 0.53f - 65 : X - 190; Rotulo(Firme, Reloj_(x.Hora), hx, ar + 92 * k, 108 * k, 700, 1, ti, 0.96f * hora, so); if (vert || rep) Rotulo(Chat, Fecha(x.Hora), hx, ar + 150 * k, 38 * k, 900, 1, ti, 0.86f * hora, so); }
        if (nombre > 0.01f) { float y = vert ? ab - (hud > 0.3f ? 620 : 70) : -Y + 150; string s = Di(Modo.Nombres[modo]); float w = tipos.Medir(Firme, s).Ancho * 46 + 100; Vidrio(new(0, y, 0), w, 100, 50, nombre, 0.75f, 0.03f); Rotulo(Firme, s, 0, y + 16, 46, w, 1, B, nombre); for (int i = 0; i < Modo.Nombres.Length; i++) Punto(new((i - (Modo.Nombres.Length - 1) / 2f) * 34, y + 88, 0), i == modo ? 9 : 6, B, nombre * (i == modo ? 1 : 0.45f)); }
        if (hud > 0.01f && can != null && modo == Modo.Reproductor)
        {
            float e = 1 - (1 - hud) * (1 - hud), cx = vert ? 0 : X * 0.53f - 65, y = ab - 62 + (1 - e) * 90; string s = Di(Reproductores[Ajustes.Reproductor]); float w = tipos.Medir(Chat, s).Ancho * 42 + 330; Sombra(new(cx, y, 0), w, 124, 62, 0.3f * e); Vidrio(new(cx, y, 0), w, 124, 62, e, 0.62f, 0.02f); Icono(Iconos.Forma, cx - w / 2 + 78, y, 62 * Toque("diseno"), B, 0.95f * e); Rotulo(Chat, s, cx, y + 15, 42, w, 1, B, e); Icono(Iconos.Luna, cx + w / 2 - 78, y, 62 * Toque("noche"), B, 0.95f * e); Zona(cx - w / 2, y - 80, w - 160, 160, "diseno"); Zona(cx + w / 2 - 160, y - 80, 170, 160, "noche");
        }
        else if (hud > 0.01f && can != null)
        {
            float e = 1 - (1 - hud) * (1 - hud), w = vert ? 2 * X - 110 : 1100, h = vert ? 500 : 390, cy = ab - h / 2 + (1 - e) * 120, l = -w / 2 + 62, an = w - 124, y0 = cy - h / 2; Sombra(new(0, cy, 0), w, h, 70, 0.35f * e); Vidrio(new(0, cy, 0), w, h, 78, e, 0.62f, 0.02f); Foto(new(l + 62, y0 + 118, 0), 124, 124, Ux, Uy, 26, e); Rotulo(Firme, can.TituloP, l + 158, y0 + 108, 50, an - 160, 0, B, e); Rotulo(Chat, can.ArtistaP == "" ? can.App : can.ArtistaP, l + 158, y0 + 162, 38, an - 160, 0, B, 0.74f * e); Avance(l, y0 + 232, an, B, B, 10, e, true, 30); float my = y0 + (vert ? 392 : 325); Mandos(0, my, vert ? 0.86f : 0.7f, B, cC, B, e, 215); bool dis = modo is Modo.Reproductor or Modo.Reloj or Modo.Luz or Modo.Letra; if (dis) { Icono(Iconos.Forma, l + 34, my, 66 * Toque("diseno"), B, 0.85f * e); Zona(l - 40, my - 80, 160, 160, "diseno"); } Icono(Iconos.Luna, l + an - 34, my, 66 * Toque("noche"), modo == Modo.Siempre ? cA : B, 0.85f * e); Zona(l + an - 120, my - 80, 160, 160, "noche");
        }
        if (aviso != "" && sube < 0.05f) { float w = Math.Min(2 * X - 120, tipos.Medir(Chat, aviso).Ancho * 38 + 90); Vidrio(new(0, ab - 40, 0), w, 92, 46, 1, 0.6f, 0.02f); Rotulo(Chat, aviso, 0, ab - 27, 38, w - 70, 1, B, 0.95f); }
        if (sube > 0.01f) { Icono(Iconos.Mano, 0, ab + 6 - 30 * sube, 74, B, sube); Rotulo(Chat, bloqueado ? Di("Suelta para ver el bloqueo") : Di("Suelta para cerrar"), 0, ab - 60 - 30 * sube, 40, 1000, 1, B, sube, 0.4f); }
        Pinta(x.W, x.H, x.Ox, x.Oy, -1, 0, x.Alfa); tf = -1; lock (Zonas) { if (hud > 0.4f) { if (modo != Modo.Reproductor) Zonas.Clear(); else Zonas.RemoveAll(z => z.Q is "diseno" or "noche"); Zonas.AddRange(zn); } else Zonas.RemoveAll(z => z.Q is "diseno" or "noche"); }
    }
    static string Reloj_(DateTime h) => Android.Text.Format.DateFormat.Is24HourFormat(global::Android.App.Application.Context) ? h.ToString("H:mm") : h.ToString("h:mm"); static string Fecha(DateTime h) { var es = Cult; string f = es.TwoLetterISOLanguageName == "es" ? h.ToString("dddd d 'de' MMMM", es) : h.ToString("dddd, " + es.DateTimeFormat.MonthDayPattern, es); return char.ToUpper(f[0]) + f[1..]; }
    /// De pixeles de la pantalla a un boton. Devuelve la orden y, para la barra, en que punto (0..1).
    public (string Q, float U) En(float px, float py, int W, int H) { float e = 2 * alto540 / H, x = (px - W / 2f) * e, y = (py - H / 2f) * e; lock (Zonas) foreach (var z in Enumerable.Reverse(Zonas)) if (x >= z.X && x <= z.X + z.W && y >= z.Y && y <= z.Y + z.H) return (z.Q, (x - z.X) / z.W); return ("", 0); }

    // ---- karaoke ----
    sealed class Verso { public double T, Fin, Entra; public int I; public (Pal P, float X)[][] F = Array.Empty<(Pal, float)[]>(); public float[] An = Array.Empty<float>(); public float Tam; } List<Verso> versos = new(); Letra? versoDe; float versoAn; const string Canto = "Firme"; const float Ren = 1.16f, Chico = 0.62f;
    void Montar(Letra? l, float an)
    {
        if (ReferenceEquals(l, versoDe) && an == versoAn) return; versoDe = l; versoAn = an; versos = new(); if (l == null) return; float tb = vert ? 124 : 108; for (int i = 0; i < l.Lineas.Count; i++)
        {   // cuando pasa a ser la de ahora: algo antes de cantarse, para poder leerla, pero nunca antes de que acabe la anterior
            var w = Palabras(l.Lineas[i].S, l.Lineas[i].T, l.Canta(i), i); if (w.Count == 0) continue; tipos.Pedir(Canto, string.Concat(w.Select(p => p.Cruda))); var x = new Verso { I = i, T = l.Lineas[i].T, Fin = l.Lineas[i].T + l.Canta(i), Tam = tb }; x.Entra = versos.Count == 0 ? x.T - 4 : Math.Min(x.T - 0.05, Math.Max(versos[^1].Fin, x.T - 0.9)); float esp = 0.27f; var wi = w.Select(p => tipos.Medir(Canto, p.Cruda).Ancho).ToArray(); float todo = wi.Sum() + esp * (w.Count - 1), cab = an / tb; int nf = Math.Clamp((int)MathF.Ceiling(todo / cab), 1, 4); float meta = Math.Max(todo / nf * 1.10f, wi.Max()); if (nf < 4) meta = Math.Min(meta, Math.Max(cab, wi.Max())); List<List<int>> fs; while (true) { fs = new() { new() }; float a = 0; for (int j = 0; j < w.Count; j++) { if (fs[^1].Count > 0 && a + esp + wi[j] > meta + 0.001f) { fs.Add(new()); a = 0; } a += (fs[^1].Count > 0 ? esp : 0) + wi[j]; fs[^1].Add(j); } if (fs.Count <= nf || nf < 4 && meta >= Math.Max(cab, wi.Max())) break; meta *= 1.08f; if (nf < 4) meta = Math.Min(meta, Math.Max(cab, wi.Max())); }
            bool rev = Tipos.AlReves(string.Concat(w.Select(p => p.Cruda))); x.F = fs.Select(f => { float px = 0; var q = rev ? Enumerable.Reverse(f).ToList() : f; return q.Select(j => { var r = (w[j], px); px += wi[j] + esp; return r; }).ToArray(); }).ToArray(); x.An = fs.Select(f => f.Sum(j => wi[j]) + esp * (f.Count - 1)).ToArray(); x.Tam = Math.Min(tb, an / Math.Max(0.1f, x.An.Max())); versos.Add(x);
        }
    }
    float AltoV(Verso x, bool g) => x.F.Length * x.Tam * Ren * (g ? 1 : Chico);
    (float Y, float S, float A) SitioV(int j, int k, float y0)
    {
        if (j == k) return (y0, 1, 1); float y = y0, h = vert ? 78 : 50; if (j > k) { y += AltoV(versos[k], true) / 2 + h; for (int i = k + 1; i < j; i++) y += AltoV(versos[i], false) + h * 0.7f; int d = j - k; return (y + AltoV(versos[j], false) / 2, Chico, d == 1 ? 0.60f : d == 2 ? 0.40f : d == 3 ? 0.24f : d == 4 && vert ? 0.12f : 0); } y -= AltoV(versos[k], true) / 2 + h; for (int i = k - 1; i > j; i--) y -= AltoV(versos[i], false) + h * 0.7f; return (y - AltoV(versos[j], false) / 2, Chico, j == k - 1 ? 0.30f : j == k - 2 && vert ? 0.13f : 0);
    }
    public void Karaoke(in Toma x)
    {
        Abre(x); c[28] = 0.30f; c[29] = 0.35f; c[30] = 0.35f; float X = asp960, Y = alto540, y0 = vert ? 10 : 20, an = 2 * X - (vert ? 150 : 420); Montar(x.L, an); var c1 = T(cV, 0.90f, 0.13f); double seg = x.Seg; if (can == null) { Cierra(21); return; }
        if (versos.Count == 0) { SinLetra(y0); Cierra(21); return; }
        int cur = Math.Max(0, versos.FindLastIndex(v => v.Entra <= seg)); float u = cur == 0 ? 1 : Sua((float)((seg - versos[cur].Entra) / 0.42)); bool espera = seg < versos[cur].T - 0.05; double hueco = versos[cur].T - (cur > 0 ? versos[cur - 1].Fin : 0); float cansa = seg > versos[cur].Fin + 1.5 && (cur + 1 >= versos.Count || versos[cur + 1].Entra > seg + 0.5) ? 1 - 0.55f * Sua((float)((seg - versos[cur].Fin - 1.5) / 1.2)) : 1; // si ya acabo y falta mucho para la siguiente, se va apagando
        for (int j = Math.Max(0, cur - 3); j <= Math.Min(versos.Count - 1, cur + 5); j++)
        {
            var a = SitioV(j, cur, y0); if (u < 1) { var z = SitioV(j, cur - 1, y0); a = (z.Y + (a.Y - z.Y) * u, z.S + (a.S - z.S) * u, z.A + (a.A - z.A) * u); } if (a.A < 0.01f || Math.Abs(a.Y) > Y + 200) continue; var v = versos[j]; float ce = Math.Clamp((a.S - Chico) / (1 - Chico), 0, 1), al = a.A * (j == cur ? cansa : 1), ta = v.Tam * a.S, bl = (1 - ce) * 0.030f * Math.Min(3, Math.Abs(j - cur)), y = a.Y - v.F.Length * ta * Ren / 2 + ta * 0.92f; bool pas = j < cur;
            for (int f = 0; f < v.F.Length; f++, y += ta * Ren) { float px = -v.An[f] * ta / 2; foreach (var (p, wx) in v.F[f]) { var me = tipos.Medir(Canto, p.Cruda); int L = p.Cruda.Length; for (int i = 0; i < L; i++) { double t0 = p.A + (p.B - p.A) * i / L; float q = pas ? 0 : U(seg, t0, Math.Max(0.07, (p.B - p.A) / L)) * ce, salto = pas ? 0 : MathF.Sin(U(seg, t0 - 0.04, 0.42) * MathF.PI) * ce; var co = Me(Blanco, c1, q); float fa = al * (1 - 0.62f * ce * (1 - q)); var o = new Vector3(px + (wx + me.X[i]) * ta, y - salto * ta * 0.055f, 0); if (q > 0.02f && ce > 0.5f) Letra_(Canto, p.Cruda[i], o, ta, Ux, Uy, cA, cA, 0.26f * q * al * (0.6f + 0.5f * bom), 0.40f, 0, 0, 1); Letra_(Canto, p.Cruda[i], o, ta, Ux, Uy, co, co, fa, bl); } } }
        }
        if (espera && hueco > 4) { double fa = versos[cur].T - seg; float yy = y0 - AltoV(versos[cur], true) / 2 - 84, ap = Sua(u); for (int i = 0; i < 3; i++) { float q = (float)Math.Clamp(fa - i, 0, 1), r = 13 + 8 * Sua(q); Punto(new((i - 1) * 66, yy, 0), r, Blanco, (0.18f + 0.76f * Sua(q)) * ap); } } // cuenta atras: tres puntos que se apagan uno por segundo
        Cierra(21);
    }
    /// Sin letra: el titulo en grande y la onda.
    void SinLetra(float y0)
    {
        var z = Poner(Palabras(can!.Titulo, 0, 1, 0) is { Count: > 0 } w ? w : new() { new Pal { S = "♪", Cruda = "♪" } }, _ => Canto, p => p.Cruda, 2 * asp960 - 160, vert ? 620 : 400, 210, Fi(3), 0.27f, 1.08f, out _, out float al); foreach (var q in z) { Letra_(Canto, q.C, new(q.X, q.Y + y0 - 90 + q.Tam * 0.06f, 0), q.Tam, Ux, Uy, Negro, Negro, 0.35f, 0.25f); Letra_(Canto, q.C, new(q.X, q.Y + y0 - 90, 0), q.Tam, Ux, Uy, Blanco, Blanco, 1); }
        Rotulo(Chat, can.ArtistaP, 0, y0 - 90 + al / 2 + 90, 56, 2 * asp960 - 200, 1, Blanco, 0.75f); for (int i = 0; i < 48; i++) { float h = 10 + 150 * barras[Math.Abs(i - 24) * 3 + 2]; Caja(new((i - 23.5f) * 20, y0 - 90 + al / 2 + 250, 0), 10, h, Ux, Uy, 5, Me(cA, cB, i / 47f), Me(cA, cB, i / 47f), 0.95f); } Rotulo(Chat, Aureola.Musica.Buscando ? Di("Buscando la letra…") : Di("Esta canción no tiene letra con tiempos"), 0, y0 - 90 + al / 2 + 420, 36, 2 * asp960 - 140, 1, Blanco, 0.55f);
    }

    // ---- reproductores ----
    public void Reproductor(in Toma x)
    {
        Abre(x); c[28] = 0.10f; c[29] = 0.45f; c[30] = 0.25f; if (can == null) { Cierra(21); return; } switch (x.Diseno) { case 1: Vinilo_(); break; case 2: Casete_(); break; case 3: Orbita_(); break; case 4: Poster_(); break; case 5: Polaroid_(); break; case 6: Horizonte_(); break; default: Cristal_(); break; } Cierra(21);
    }
    /// Donde va el dibujo grande y donde el texto, de pie y tumbado.
    (float X, float Y, float S, float Tx, float Ty, float Tw) Plan(float parte = 1, float texto = 560) { float X = asp960, Y = alto540; if (!vert) { float s = Math.Min(2 * Y - 230, X * 0.84f); return (-X * 0.48f, 24, s, X * 0.06f, -120, X * 0.94f - 130); } float ar = -Y + sArr + 60, ab = Y - sAba - 90, S = Math.Min(2 * X - 210, (ab - ar - texto) * 0.98f), al = S * parte + 120 + texto, y = (ar + ab) / 2 - al / 2 + S * parte / 2; return (0, y, S, -X + 105, y + S * parte / 2 + 130, 2 * X - 210); }
    void Ficha(float x, float y, float w, Vector4 fondo, Vector4 tinta, Vector4 co, int ali = 0, bool avance = true, float so = 0.35f, string tipo = Firme, string tipo2 = Chat) { float ax = ali == 1 ? x + w / 2 : x; Rotulo(tipo, can!.TituloP, ax, y, 84, w, ali, co, 1, so); Rotulo(tipo2, can.ArtistaP == "" ? can.App : can.ArtistaP, ax, y + 72, 50, w, ali, co, 0.76f, so); if (avance) Avance(x, y + 168, w, co, co, 12, 1); Mandos(x + w / 2, y + (avance ? 370 : 300), 1, fondo, tinta, co, 1); }

    void Cristal_()
    {
        var (X, Y, S, tx, ty, tw) = Plan(1, 540); if (vert) { float a0 = Y - S / 2 - 58, a1 = ty + 500; Sombra(new(0, (a0 + a1) / 2, 0), 2 * asp960 - 90, a1 - a0, 96, 0.40f, 34, 90); Vidrio(new(0, (a0 + a1) / 2, 0), 2 * asp960 - 90, a1 - a0, 104, 1); } else { Sombra(new(0, 24, 0), 2 * asp960 - 90, S + 110, 84, 0.4f, 24, 80); Vidrio(new(0, 24, 0), 2 * asp960 - 90, S + 110, 84, 1); }
        float k = 1 + 0.012f * bom; Sombra(new(X, Y, 0), S, S, 60, 0.42f, 30, 60); Foto(new(X, Y, 0), S * k, S * k, Ux, Uy, 58, 1); Ficha(tx, ty - 10, tw, Blanco, cC, Blanco);
    }
    void Vinilo_()
    {
        var (X, Y, S, tx, ty, tw) = Plan(1.04f, 560); float R = S * 0.52f; Caja(new(X, Y, 0), R * 1.7f, R * 1.7f, Ux, Uy, 9999, cA, cA, 0.30f + 0.18f * bom, R * 0.55f, 1); Sombra(new(X, Y, 0), R * 2, R * 2, 9999, 0.55f, 40, 80); var ne = new Vector4(0.055f, 0.052f, 0.065f, 0); Punto(new(X, Y, 0), R, ne, 1); for (int i = 0; i < 22; i++) { float r = R * (0.44f + i * 0.0245f); Arco(new(X, Y), r, 1.6f, 0, 1, Blanco, 0.030f + 0.10f * Banda(i * 2.8f)); } Arco(new(X, Y), R - 5, 4, 0, 1, Me(cA, Blanco, 0.3f), 0.28f);
        foreach (var (a, w, q) in new[] { (0.72f, 0.10f, 0.075f), (0.86f, 0.05f, 0.09f), (0.56f, 0.05f, 0.05f) }) { var (gx, gy) = Giro(-a); foreach (int s in new[] { -1, 1 }) Caja(new Vector3(X, Y, 0) + gx * (s * R * 0.70f), R * 0.46f, R * w, gx, gy, 20, Blanco, Blanco, q, R * 0.09f, 1); } // el brillo se queda quieto mientras el disco gira
        var (ux, uy) = Giro(giro); Foto(new(X, Y, 0), R * 0.80f, R * 0.80f, ux, uy, 9999, 1); Arco(new(X, Y), R * 0.40f, 4, 0, 1, Negro, 0.5f); Punto(new(X, Y, 0), 17, new(0.80f, 0.80f, 0.83f, 0), 1); Punto(new(X, Y, 0), 7, ne, 1);
        var p0 = new Vector2(X + R * 0.96f, Y - R * 0.93f); float an = -0.20f + brazo * (0.20f + 0.30f * va); var d = new Vector2(-MathF.Sin(an), MathF.Cos(an)); var co = p0 + d * R * 1.02f; var d2 = new Vector2(-MathF.Sin(an + 0.42f), MathF.Cos(an + 0.42f)); var pu = co + d2 * R * 0.26f; var me = new Vector4(0.87f, 0.87f, 0.90f, 0); for (int z = 0; z < 2; z++) { var o = z == 0 ? new Vector2(10, 20) : default; var k = z == 0 ? Negro : me; float al = z == 0 ? 0.30f : 1; Punto(new(p0 + o, 0), 50, z == 0 ? Negro : new(0.20f, 0.20f, 0.24f, 0), al); Raya(p0 + o, co + o, 16, k, al); Raya(co + o, pu + o, 16, k, al); Raya(pu - d2 * 44 + o, pu + o, 36, z == 0 ? Negro : cA, al, 0, 9); Punto(new(p0 + o, 0), 26, k, al); } Ficha(tx, ty, tw, Blanco, cC, Blanco);
    }
    void Casete_()
    {
        var (X, Y, S, tx, ty, tw) = Plan(0.80f, 420); float W = vert ? 2 * asp960 - 120 : S * 1.08f, H = W * 0.635f, k = W / 540; float Px(float v) => X + (v - 270) * k; float Py(float v) => Y + (v - 171) * k; void Cj(float x, float y, float w, float h, float r, Vector4 co, float al = 1) => Caja(new(Px(x + w / 2), Py(y + h / 2), 0), w * k, h * k, Ux, Uy, r * k, co, co, al); var cu = Hn(cV, 0.30f, 0.07f); var hu = new Vector4(0.953f, 0.925f, 0.870f, 0); var ti = new Vector4(0.15f, 0.125f, 0.20f, 0); var os = new Vector4(0.094f, 0.086f, 0.118f, 0); Caja(new(X, Y, 0), W * 0.9f, H * 0.9f, Ux, Uy, 60, cA, cA, 0.30f + 0.2f * bom, W * 0.16f, 1); Sombra(new(X, Y, 0), W, H, 22 * k, 0.5f, 34, 60);
        Caja(new(X, Y, 0), W, H, Ux, Uy, 22 * k, Me(cu, Blanco, 0.10f), Me(cu, Negro, 0.22f), 1); int n0 = n; Caja(new(X, Y, 0), W - 4, H - 4, Ux, Uy, 21 * k, Blanco, Blanco, 0.18f); if (n > n0) pz[n0].Uv.Y = 2.5f; foreach (var (a, b) in new[] { (18f, 18f), (522f, 18f), (18f, 325f), (522f, 325f) }) { Punto(new(Px(a), Py(b), 0), 6.5f * k, Negro, 0.45f); Cj(a - 4, b - 0.8f, 8, 1.6f, 0.8f, Blanco, 0.5f); }
        Cj(38, 26, 464, 216, 12, hu); Cj(38, 100, 464, 13, 0, cA); Cj(38, 113, 464, 9, 0, Me(cA, cB, 0.5f)); Cj(38, 122, 464, 6, 0, cB); Rotulo(Nota, can!.TituloP, Px(58), Py(68), 44 * k, 420 * k, 0, ti, 1); Rotulo(Nota, can.ArtistaP, Px(58), Py(92), 23 * k, 300 * k, 0, ti, 0.75f); Rotulo(Nota, Min(t), Px(484), Py(92), 23 * k, 100 * k, 2, ti, 0.75f);
        Cj(118, 138, 304, 84, 42, os); foreach (int s in new[] { -1, 1 }) { float cx = 270 + s * 96, r = 26 + 13 * MathF.Sqrt(s < 0 ? 1 - va : va); Punto(new(Px(cx), Py(180), 0), r * k, new(0.29f, 0.20f, 0.18f, 0), 1); for (int q = 0; q < 4; q++) Arco(new(Px(cx), Py(180)), (r - 2 - q * 3) * k, 1.5f, 0, 1, Negro, 0.22f); Punto(new(Px(cx), Py(180), 0), 21 * k, new(0.94f, 0.93f, 0.91f, 0), 1); Punto(new(Px(cx), Py(180), 0), 12 * k, os, 1); for (int q = 0; q < 6; q++) { float a = q * MathF.Tau / 6 - giro * 0.8f; var v = new Vector2(MathF.Cos(a), MathF.Sin(a)); var ce = new Vector2(Px(cx), Py(180)); Raya(ce + v * 11 * k, ce + v * 16 * k, 4 * k, new(0.94f, 0.93f, 0.91f, 0), 1, 0, 1.5f); } }
        for (int i = 0; i < 17; i++) { float a = 4 + 44 * Banda(i * 3.6f); Cj(270 - 34 + i * 4.1f, 180 - a / 2, 2.6f, a, 1.3f, Me(cA, cB, i / 16f)); } Cj(106, 270, 328, 73, 8, Me(cu, Negro, 0.30f)); foreach (var a in new[] { 150f, 205f, 335f, 390f }) Punto(new(Px(a), Py(310), 0), 8 * k, os, 0.9f); Avance(tx, ty + 20, tw, Blanco, Blanco, 12, 1); Mandos(tx + tw / 2, ty + 240, 1.06f, Blanco, cC, Blanco, 1);
    }
    void Orbita_()
    {
        var (X, Y, S, tx, ty, tw) = Plan(1.06f, 540); float R = S * 0.315f; Caja(new(X, Y, 0), R * 2, R * 2, Ux, Uy, 9999, cA, cA, 0.34f + 0.25f * bom, R * 0.8f, 1); for (int i = 0; i < 96; i++) { float a = i / 96f * MathF.Tau, v = barras[Math.Abs(i * 2 - 96) * 95 / 96], h = 12 + S * 0.135f * v; bool ido = i / 96f <= va; var (ux, uy) = Giro(a); Caja(new Vector3(X, Y, 0) - uy * (R + 54 + h / 2), 9, h, ux, uy, 5, ido ? Me(cA, cB, i / 96f) : Blanco, ido ? Me(cA, cB, i / 96f) : Blanco, ido ? 1 : 0.34f); }
        float k = 1 + 0.018f * bom; Sombra(new(X, Y, 0), R * 2, R * 2, 9999, 0.5f, 26, 60); Foto(new(X, Y, 0), R * 2 * k, R * 2 * k, Ux, Uy, 9999, 1); Arco(new(X, Y), R + 26, 7, 0, 1, Blanco, 0.22f); if (can!.Duracion > 0) { Arco(new(X, Y), R + 26, 11, 0, Math.Max(0.002f, va), Blanco, 1); float az = va * MathF.Tau; Punto(new(X + MathF.Sin(az) * (R + 26), Y - MathF.Cos(az) * (R + 26), 0), 17, Blanco, 1); } Ficha(tx, ty, tw, Blanco, cC, Blanco, 1);
    }
    void Poster_()
    {   // un cartel de concierto: la foto a sangre y el titulo enorme
        float X = asp960, Y = alto540; var fo = Hn(cV, 0.20f, 0.09f); var ti = mono ? T(cV, 0.96f, 0.05f) : T(cV, 0.92f, 0.09f); if (vert)
        {
            Caja(Vector3.Zero, 2 * X + 8, 2 * Y + 8, Ux, Uy, 0, fo, Me(fo, Negro, 0.35f), 1); float L = 2 * X, Al = Math.Min(L * 1.34f, 2 * Y * 0.66f), z0 = 1 + 0.012f * bom, re = (1 - L / Al) / 2; Foto(new(0, -Y + Al / 2, 0), L * z0, Al * z0, Ux, Uy, 0, 1, 1, 0, 0, new Vector4(re, 0, 1 - re, 1)); Velo(new(0, -Y + Al * 0.70f, 0), L + 8, Al * 0.60f + 4, fo, 1, 1); Velo(new(0, -Y + 210, 0), L + 8, 420, Negro, 0.42f, -1);
            float ab = Y - sAba - 90, y1 = ab - 470, y0 = -Y + Al - 420; var z = Poner(Palabras(can!.Titulo, 0, 1, 0) is { Count: > 0 } w ? w : new() { new Pal { S = "♪", Cruda = "♪" } }, _ => Alta, p => p.Cruda.ToUpperInvariant(), L - 130, y1 - y0, 460, 4, 0.20f, Cap(Alta) * 1.20f, out _, out float al); float cy = y1 - al / 2; foreach (var q in z) { Letra_(Alta, q.C, new(q.X - 0, q.Y + cy + 14, 0), q.Tam, Ux, Uy, Negro, Negro, 0.45f, 0.20f); Letra_(Alta, q.C, new(q.X, q.Y + cy, 0), q.Tam, Ux, Uy, ti, Me(ti, cA, 0.55f), 1); }
            Rotulo(Gruesa, can.ArtistaP == "" ? can.App : can.ArtistaP, 0, y1 + 84, 54, L - 160, 1, Blanco, 0.95f); Avance(-X + 80, y1 + 160, L - 160, cA, Blanco, 10, 1); Mandos(0, y1 + 350, 0.95f, cA, cC, Blanco, 1);
        }
        else { Caja(Vector3.Zero, 2 * X + 8, 2 * Y + 8, Ux, Uy, 0, fo, Me(fo, Negro, 0.35f), 1); float L = 2 * Y; Foto(new(-X + L / 2, 0, 0), L, L, Ux, Uy, 0, 1); Velo(new(-X + L * 0.72f, 0, 0), L * 0.56f + 4, L + 8, fo, 1, 2); float x0 = -X + L - 150, w = X - 90 - x0, cx = x0 + w / 2; var z = Poner(Palabras(can!.Titulo, 0, 1, 0) is { Count: > 0 } q0 ? q0 : new() { new Pal { S = "♪", Cruda = "♪" } }, _ => Alta, p => p.Cruda.ToUpperInvariant(), w, 470, 330, 3, 0.2f, Cap(Alta) * 1.2f, out _, out float al); foreach (var q in z) Letra_(Alta, q.C, new(q.X + cx, q.Y - 175, 0), q.Tam, Ux, Uy, ti, Me(ti, cA, 0.55f), 1); Rotulo(Gruesa, can.ArtistaP, cx, -175 + al / 2 + 76, 46, w, 1, Blanco, 0.95f); Avance(x0, 218, w, cA, Blanco, 10, 1, true, 30); Mandos(cx, 390, 0.8f, cA, cC, Blanco, 1); }
    }
    void Polaroid_()
    {
        var (X, Y, S, tx, ty, tw) = Plan(1.10f, 520); float W = S * 0.86f, H = W * 1.20f; float gi = -0.055f + 0.006f * MathF.Sin((float)rl * 0.7f) - 0.010f * bom; var (ux, uy) = Giro(gi); var ce = new Vector3(X, Y, 0); var pa = new Vector4(0.968f, 0.955f, 0.925f, 0); Caja(ce + new Vector3(0, 40, 0), W, H, ux, uy, 8, Negro, Negro, 0.50f, 70); { var (a, b) = Giro(gi + 0.085f); Caja(ce + new Vector3(10, 6, 0), W, H, a, b, 8, Me(pa, Negro, 0.16f), Me(pa, Negro, 0.20f), 1); } Caja(ce, W, H, ux, uy, 8, pa, Me(pa, Negro, 0.05f), 1); float F = W * 0.875f; Caja(ce - uy * (H / 2 - W * 0.0625f - F / 2), F + 6, F + 6, ux, uy, 4, Negro, Negro, 0.22f); Foto(ce - uy * (H / 2 - W * 0.0625f - F / 2), F, F, ux, uy, 3, 1);
        { var (a, b) = Giro(gi + 0.05f); var o = ce - uy * (H / 2); Caja(o + new Vector3(0, 6, 0), W * 0.30f, 62, a, b, 0, Negro, Negro, 0.20f, 10); var ci = Me(cA, Blanco, 0.55f); Caja(o, W * 0.30f, 62, a, b, 0, ci, ci, 0.72f); } string s = can!.TituloP; var me = tipos.Medir(Nota, s); float ta = Math.Min(W * 0.115f, F / me.Ancho), min = W * 0.066f; bool corta = ta < min; if (corta) { ta = min; while (s.Length > 4 && tipos.Medir(Nota, s + "…").Ancho * ta > F) s = s[..^1].TrimEnd(); s += "…"; } var ti = new Vector4(0.14f, 0.12f, 0.19f, 0); Palabra(Nota, s, ce + uy * (H / 2 - W * 0.115f + ta * 0.18f), ta, ux, uy, ti, ti, 0.95f);
        float y = ty - 20; Rotulo(Chat, can.ArtistaP == "" ? can.App : can.ArtistaP, tx + tw / 2, y, 54, tw, 1, Blanco, 0.92f, 0.4f); Avance(tx, y + 80, tw, Blanco, Blanco, 12, 1); Mandos(tx + tw / 2, y + 290, 1, Blanco, cC, Blanco, 1);
    }
    void Horizonte_()
    {   // la barra de avance es el espectro: lo sonado va en color
        var (X, Y, S, tx, ty, tw) = Plan(1, 640); float k = 1 + 0.018f * bom; S *= 0.92f; Caja(new(X, Y, 0), S * 0.96f, S * 0.96f, Ux, Uy, 80, cA, cA, 0.40f + 0.25f * bom, S * 0.20f, 1); Sombra(new(X, Y, 0), S, S, 50, 0.45f, 30, 60); Foto(new(X, Y, 0), S * k, S * k, Ux, Uy, 48, 1); int N = vert ? 56 : 72; float pa = tw / N, by = ty + 210; Rotulo(Firme, can!.TituloP, tx, ty - 10, 84, tw, 0, Blanco, 1, 0.35f); Rotulo(Chat, can.ArtistaP == "" ? can.App : can.ArtistaP, tx, ty + 62, 50, tw, 0, Blanco, 0.78f, 0.35f);
        for (int i = 0; i < N; i++) { float a = 10 + 120 * barras[i * 95 / (N - 1)], u = (i + .5f) / N; bool ido = u <= va; var co = ido ? Me(cA, cB, u) : Blanco; Caja(new(tx + (i + .5f) * pa, by, 0), pa * 0.56f, a, Ux, Uy, 9, co, co, ido ? 1 : 0.32f); } if (can.Duracion > 0) { Rotulo(Chat, Min(t), tx, by + 116, 34, 300, 0, Blanco, 0.75f, 0.3f); Rotulo(Chat, "-" + Min(Math.Max(0, can.Duracion - t)), tx + tw, by + 116, 34, 300, 2, Blanco, 0.75f, 0.3f); if (can.PuedeIr) Zona(tx, by - 80, tw, 160, "ir"); } Mandos(tx + tw / 2, by + 250, 1, Blanco, cC, Blanco, 1);
    }

    // ---- relojes ----
    static readonly string[] Num = { "doce", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once" }, NumEn = { "twelve", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven" };
    /// La hora como se dice: "son las / diez y cuarto"; en ingles, "it's / quarter past ten".
    public static (string, string) EnPalabras(DateTime q)
    {
        int m = (int)Math.Round(q.Minute / 5.0) * 5, h = q.Hour; if (m == 60) { m = 0; h++; } bool menos = m > 30; if (menos) { m = 60 - m; h++; } if (En_) { string e = NumEn[h % 12]; return ("it's", m == 0 ? e + " o'clock" : (m switch { 5 => "five", 10 => "ten", 15 => "quarter", 20 => "twenty", 25 => "twenty-five", _ => "half" }) + (menos ? " to " : " past ") + e); } string nu = Num[h % 12], r = m switch { 0 => " en punto", 5 => "cinco", 10 => "diez", 15 => "cuarto", 20 => "veinte", 25 => "veinticinco", _ => "media" }; return (nu == "una" ? "es la" : "son las", nu + (m == 0 ? r : (menos ? " menos " : " y ") + r));
    }
    static bool En_ => Idioma.En;
    public void Reloj(in Toma x)
    {
        Abre(x); Color4(12, Hn(cV, 0.20f, 0.09f)); Color4(16, Hn(mono ? cV : cQ, 0.24f, 0.11f)); c[28] = 0.10f; var h = x.Hora; float X = asp960, Y = alto540, k = vert ? 1 : 0.86f, cy = vert ? -190 : x.Diseno == 2 ? -110 : -40; var cl = T(cQ, 0.94f, 0.05f); string f = Fecha(h), hh = Reloj_(h); int dos = hh.IndexOf(':'); string ho = hh[..dos], mi = hh[(dos + 1)..];
        switch (x.Diseno)
        {
            case 1: { const string Alta = "Anton@"; float ta = vert ? Math.Min(760, (2 * X - 260) / 0.98f) : 620, cap = Cap(Alta) * ta; string h2 = h.ToString(Android.Text.Format.DateFormat.Is24HourFormat(global::Android.App.Application.Context) ? "HH" : "hh"); if (vert) { Palabra(Alta, h2, new(0, cy - 34, 0), ta, Ux, Uy, cl, cl, 1); Palabra(Alta, mi, new(0, cy + cap + 34, 0), ta, Ux, Uy, cA, cB, 1); Rotulo(Gruesa, f.ToUpperInvariant(), 0, cy + cap + 150, 46, 2 * X - 160, 1, Blanco, 0.85f, 0, 0.6f, 3); } else { float an = tipos.Medir(Alta, "00").Ancho * ta; Palabra(Alta, h2, new(-an * 0.56f, cy + cap / 2, 0), ta, Ux, Uy, cl, cl, 1); Palabra(Alta, mi, new(an * 0.56f, cy + cap / 2, 0), ta, Ux, Uy, cA, cB, 1); Rotulo(Gruesa, f.ToUpperInvariant(), 0, cy + cap / 2 + 100, 44, 1200, 1, Blanco, 0.85f, 0, 0.6f, 3); } break; }
            case 2: { float R = vert ? 440 : 310; Arco(new(0, cy), R, 4, 0, 1, Blanco, 0.35f); for (int i = 0; i < 60; i++) { var (ux, uy) = Giro(i * MathF.Tau / 60); bool g = i % 5 == 0; Caja(new Vector3(0, cy, 0) - uy * (R - (g ? 48 : 36)), g ? 7 : 3, g ? 50 : 22, ux, uy, 4, Blanco, Blanco, g ? 0.95f : 0.42f); } float sg = h.Second + h.Millisecond / 1000f, m = h.Minute + sg / 60f, hr = h.Hour % 12 + m / 60; void Ag(float v, float lar, float gr, Vector4 co, float at) { var (ux, uy) = Giro(v * MathF.Tau); Caja(new Vector3(0, cy + 10, 0) - uy * ((lar - at) / 2), gr, lar + at, ux, uy, gr, Negro, Negro, 0.35f, 14); Caja(new Vector3(0, cy, 0) - uy * ((lar - at) / 2), gr, lar + at, ux, uy, gr, co, co, 1); } Ag(hr / 12, R * 0.55f, 22, Blanco, 44); Ag(m / 60, R * 0.82f, 14, cl, 50); Ag(sg / 60, R * 0.86f, 5, cA, 90); Punto(new(0, cy, 0), 17, cA, 1); Rotulo(Chat, f, 0, cy + R + (vert ? 130 : 78), 48, 2 * X - 200, 1, Blanco, 0.85f); break; }
            case 3: { var (a, b) = EnPalabras(h); var z = Poner(Palabras(b, 0, 1, 0), _ => "Gloock", p => p.Cruda, 2 * X - (vert ? 170 : 520), vert ? 720 : 420, 290, vert ? 3 : 2, 0.22f, 1.08f, out _, out float al); Rotulo(Ligera, a, 0, cy + 20 - al / 2 - 100, 84 * k, 900, 1, Blanco, 0.85f); foreach (var q in z) Letra_("Gloock", q.C, new(q.X, q.Y + cy + 20, 0), q.Tam, Ux, Uy, cl, Me(cl, cA, 0.6f), 1); Rotulo(Chat, f, 0, cy + 20 + al / 2 + 150, 46, 2 * X - 200, 1, Blanco, 0.8f); break; }
            case 4: { float u = (h.Hour * 60 + h.Minute) / 1440f, R = vert ? 500 : 480, y = cy + 190; Arco(new(0, y), R, 13, -0.25f, 0.25f, Blanco, 0.20f); Arco(new(0, y), R, 13, -0.25f, -0.25f + Math.Max(0.003f, u * 0.5f), cA, 1); float an = -MathF.PI / 2 + u * MathF.PI; var p = new Vector3(MathF.Sin(an) * R, y - MathF.Cos(an) * R, 0); Punto(p, 60, cA, 0.35f, 1); Punto(p, 24, Blanco, 1); for (int i = 0; i <= 24; i += 6) { float a = -MathF.PI / 2 + i / 24f * MathF.PI; Rotulo(Chat, i.ToString(), MathF.Sin(a) * (R - 58), y - MathF.Cos(a) * (R - 58) + 10, 30, 100, 1, Blanco, 0.45f); } Rotulo("Ligera@", hh, 0, y - 60, 300, 2 * R - 160, 1, cl, 1); Rotulo(Chat, f, 0, y + 30, 44, 2 * R - 180, 1, Blanco, 0.82f); break; }
            case 5: { float ta = vert ? 560 : 430; for (int z = 0; z < (vert ? 2 : 1); z++) { string s = vert ? z == 0 ? ho : mi : hh; var co = z == 0 ? T(cV, 0.74f, 0.24f) : mono ? T(cO, 0.88f, 0.10f) : T(cO, 0.80f, 0.17f); float y = vert ? cy + (z == 0 ? -10 : ta * 0.86f) : cy + 150, i = 0.94f + 0.06f * MathF.Sin((float)rl * 31) * (Az((int)(rl * 11), z + 3) < 0.02f ? 6 : 1); Palabra(Tubo, s, new(0, y, 0), ta, Ux, Uy, co, co, 0.70f * i, 0.42f, 0, 1); Palabra(Tubo, s, new(0, y, 0), ta, Ux, Uy, co, co, i, 0, 0.205f); Palabra(Tubo, s, new(0, y, 0), ta, Ux, Uy, Me(co, Blanco, 0.93f), Me(co, Blanco, 0.93f), i, 0.01f, 1.205f); } Rotulo(Pincel, f, 0, cy + (vert ? ta * 0.86f + 170 : 290), 62, 2 * X - 200, 1, Me(cB, Blanco, 0.6f), 0.95f); break; }
            default: { if (vert) { float ta = 640; Rotulo("Fina@", ho, 0, cy, ta, 2 * X - 100, 1, cl, 1, 0, 0.5f); Rotulo("Fina@", mi, 0, cy + ta * 0.80f, ta, 2 * X - 100, 1, cl, 0.80f, 0, 0.5f); Rotulo(Chat, f, 0, cy + ta * 0.80f + 150, 48, 2 * X - 200, 1, Blanco, 0.82f); } else { Rotulo("Fina@", hh, 0, cy + 170, 520, 2 * X - 200, 1, cl, 1); Rotulo(Chat, f, 0, cy + 290, 48, 1200, 1, Blanco, 0.82f); } break; }
        }
        if (can != null) { float y = vert ? Y - sAba - 330 : Y - 120; Cancioncita(y, 1); } Cierra(23);
    }
    /// Abajo, pequena: la cancion y por donde va.
    void Cancioncita(float y, float al) { float an = Math.Min(2 * asp960 - 260, 900), wt = Math.Min(an - 130, Math.Max(tipos.Medir(Firme, can!.TituloP).Ancho * 44, tipos.Medir(Chat, can.ArtistaP).Ancho * 36)), x = -(wt + 130) / 2; Foto(new(x + 50, y, 0), 100, 100, Ux, Uy, 22, al); Rotulo(Firme, can.TituloP, x + 130, y - 6, 44, an - 130, 0, Blanco, 0.95f * al, 0, 0.9f); Rotulo(Chat, can.ArtistaP == "" ? can.App : can.ArtistaP, x + 130, y + 42, 36, an - 130, 0, Blanco, 0.65f * al, 0, 0.9f); }

    /// Solo la portada en movimiento: para el inicio, o mientras llega la letra.
    public void Fluido(in Toma x, float osc, float aba, float arr) { Abre(x); c[28] = osc; c[29] = aba; c[30] = arr; Cierra(21); }

    // ---- solo luz ----
    public void SoloLuz(in Toma x) { Abre(x); Cierra(x.Transparente ? -1 : 22); }

    // ---- siempre encendida ----
    /// Casi negro: trazos finos, poca superficie encendida y todo se corre un poco cada minuto. aparece: 0..1 al entrar.
    public void Siempre(in Toma x, float aparece)
    {
        Abre(x); int mi = (int)(x.Hora.Ticks / TimeSpan.TicksPerMinute); float X = asp960, Y = alto540, f = Sua(x.Hora.Second / 3f + x.Hora.Millisecond / 3000f); Vector2 De(int m) => new((Az(m, 3) - 0.5f) * (vert ? 130 : 260), (Az(m, 7) - 0.5f) * (vert ? 420 : 120)); var d = Vector2.Lerp(De(mi - 1), De(mi), f); M = Mv = Matrix4x4.CreateTranslation(d.X, d.Y, 0); var g = T(cV, 0.80f, 0.045f); float al = aparece, cy = vert ? -260 : -90; Rotulo(Ligera, Reloj_(x.Hora), 0, cy, vert ? 340 : 300, 2 * X - 260, 1, g, 0.62f * al, 0, 0.5f, 0, vert ? 0.055f : 0.055f); Rotulo(Chat, Fecha(x.Hora), 0, cy + 92, 42, 2 * X - 260, 1, g, 0.50f * al);
        if (can != null)
        {
            float y = cy + 330; if (vert) { Foto(new(0, y, 0), 190, 190, Ux, Uy, 95, 0.55f * al, 0.60f, 0.45f); Arco(new(0, y), 112, 4, 0, 1, g, 0.16f * al); if (can.Duracion > 0) Arco(new(0, y), 112, 4, 0, Math.Max(0.002f, va), g, 0.60f * al); y += 215; } else y = cy + 190; Rotulo(Chat, can.TituloP, 0, y, 46, 2 * X - 260, 1, g, 0.66f * al, 0, 0.9f); Rotulo(Chat, can.ArtistaP, 0, y + 56, 36, 2 * X - 260, 1, g, 0.42f * al, 0, 0.9f);
            if (x.L is { } l && l.Indice(x.Seg + 0.25) is >= 0 and var i && l.Lineas[i].S.Trim() != "" && x.Seg < l.Lineas[i].T + l.Canta(i) + 2.5) { var w = Palabras(l.Lineas[i].S, 0, 1, 0); if (w.Count > 0) { float en = Sua((float)((x.Seg + 0.25 - l.Lineas[i].T) / 0.5)); var z = Poner(w, _ => Chat, p => p.Cruda, 2 * X - 280, 260, 66, 3, 0.27f, 1.2f, out _, out _); foreach (var q in z) Letra_(Chat, q.C, new(q.X, q.Y + y + 250, 0), q.Tam, Ux, Uy, g, g, 0.62f * en * al); } }
        }
        else if (Estado.Cargando) Icono(Iconos.Rayo, 0, cy + 250, 60, g, 0.5f * al); Cierra(22);
    }
}
