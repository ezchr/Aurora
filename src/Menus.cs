using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Vortice.Direct2D1;

namespace Aureola;

/// El menu que se despliega desde el reproductor para elegir donde suena la musica, y se recoge solo al elegir o al pulsar fuera.
public sealed class HojaFuentes : Hoja
{
    const float Fi = 46; public override string Titulo => Di("Aureola · Dónde suena"); public override int An => 292; public override int Al => (int)(Mg * 2 + 40 + 8 * Fi + 80); public override bool Menu => true; readonly Ajustes aj; readonly Servicio sv; double elegida;
    public HojaFuentes(Ajustes a, Servicio s) { aj = a; sv = s; }
    /// Spotify Premium pide una clave propia: solo sale si ya esta puesta. Lo demas se elige con un clic.
    List<(string Id, string Nombre)> Filas() { var l = new List<(string, string)> { ("", Di("Cualquier app")) }; foreach (var s in Web.Sitios) if (s.Id != "sdk" || aj.SpotifyId.Length == 32) l.Add((s.Id, s.Nombre)); return l; }
    public override float Alto => 40 + Filas().Count * Fi + 80; public override void Desplegar(bool arriba) { elegida = 0; base.Desplegar(arriba); }

    public override void Pintar(Momento m)
    {
        Antes(m); while (Teclas.TryDequeue(out char ch)) if (ch == 27) cierra = true; if (elegida > 0 && (elegida -= m.Dt) <= 0) cierra = true; if (!Hueco(m, 38)) { Despues(); return; }
        var fs = Filas(); float w = An - Mg * 2, y = 40; var act = sv.Web.Puesto?.Id ?? ""; d.Texto(Di("Dónde suena"), 20, 5, w - 40, 26, 13, 650, 0, B, 0.6f * abre); bool vale = !cierra && abre > 0.6f;
        for (int i = 0; i < fs.Count; i++, y += Fi)
        {
            var (id, no) = fs[i]; bool on = act == id, en = vale && Dentro(6, y, w - 12, Fi - 2); float a = Math.Clamp(abre * 1.6f - i * 0.05f, 0, 1); if (on || en) d.Caja(10, y + 1, w - 20, Fi - 4, Esq(13, Fi - 4), B, (on ? 0.17f : 0.08f) * a); Logos.Pinta(d, id, 33, y + Fi / 2 - 1, 14.5f, a);
            string sub = on ? id == "" ? Di("Acompaña a tu app de música") : sv.Web.Estado != "" ? sv.Web.Estado : sv.Cuenta == false && !aj.SinCuenta.Contains(id) ? Di("Pulsa para iniciar sesión") : Di("Pulsa para ver su ventana") : ""; d.Texto(no, 60, sub == "" ? y : y + 4, w - 100, sub == "" ? Fi - 2 : 22, 15, 600, 0, B, a); if (sub != "") d.Texto(sub, 60, y + 24, w - 96, 16, 11.5f, 450, 0, sv.Web.Estado != "" ? tono : B, 0.65f * a);
            if (on) d.Trazo(new Vector2[] { new(w - 36, y + 22), new(w - 30, y + 28), new(w - 19, y + 15) }, false, B, a, 2.4f); if (en && Clic) { Pide = "fuente:" + id; elegida = on ? 0.05 : 0.75; Clic = false; }
        }
        d.Caja(18, y + 3, w - 36, 1, 0, B, 0.12f); bool mas = vale && Dentro(6, y + 6, w - 12, 34); if (mas) d.Caja(10, y + 7, w - 20, 32, Esq(11, 32), B, 0.08f); d.Texto(Di("Más opciones y cuentas"), 22, y + 6, w - 44, 34, 13, 600, 0, B, 0.75f * abre); if (mas && Clic) { Pide = "plataformas"; cierra = true; } y += 34; mas = vale && Dentro(6, y + 6, w - 12, 34); if (mas) d.Caja(10, y + 7, w - 20, 32, Esq(11, 32), B, 0.08f); d.Texto(Di("Qué apps cuentan como música"), 22, y + 6, w - 44, 34, 13, 600, 0, B, 0.75f * abre); if (mas && Clic) { Pide = "apps"; cierra = true; } Tapa(); Despues();
    }
}

/// El otro menu del reproductor: lo que has escuchado, lo que Spotify tiene para ti y tus listas. Cada lista se despliega ahi mismo.
public sealed partial class HojaListas : HojaMusica
{
    const float W = 372, H = 560, F = 52, C = 46; public override string Titulo => Di("Aureola · Canciones"); public override int An => (int)(W + Mg * 2); public override int Al => (int)(H + Mg * 2); public override bool Menu => true; protected override float Aw => W; protected override float Ah => H;
    int pes; bool masOido; float sube, subeV, tot; string nueva; readonly Dictionary<string, float> abiertas = new(); readonly HashSet<string> cerrando = new(), plegadas = new(); bool visto;
    sealed class Traida { public volatile List<Pista> P = new(); public volatile bool Lee; public volatile string Mal = ""; public DateTime En; } readonly Dictionary<string, Traida> traidas = new();
    public HojaListas(Biblioteca b, Propio p, Servicio u) : base(b, p, u) { } public int Pestana => pes; public Servicio Serv => yt;
    /// 0 escuchado, 1 para ti, 2 tus listas, 3 la cola; -1 la ultima que se uso.
    public void Inicio(int cual) { if (cual >= 0 && cual != pes) { pes = cual; sube = subeV = 0; } eleg = null; nueva = null; llevo = -1; }

    public override void Pintar(Momento m)
    {
        Antes(m); reloj += m.Dt; Reciben(m); while (Teclas.TryDequeue(out char ch)) { if (ElegirTecla(ch)) continue; if (nueva != null) { if (ch == 8) { if (nueva.Length > 0) nueva = nueva[..^1]; } else if (ch == 27) nueva = null; else if (ch == 13) { string no = nueva; nueva = null; if (SpotifyWeb.Enlace(no) is { } li && !li.StartsWith("track/")) { if (yt.EnSpotify) CopiarListas(new() { new ListaYt { Id = li, Titulo = Di("la lista del enlace") } }); else Decir(Di("Para copiarla, elige Spotify como plataforma.")); } else if (no.Trim() != "") b.Nueva(no.Length > 60 ? no[..60] : no); } else if (!char.IsControl(ch) && nueva.Length < 200) nueva += ch; } else if (ch == 27) cierra = true; }
        if (!Hueco(m, 74)) { Despues(); return; } bool tapa = Eligiendo || cierra || abre < 0.6f; var de = (Clic, Raton); if (tapa) { Clic = false; Raton = new(-99, -99); } if (traje.Adorno == null) d.Caja(0, 0, W, 74, traje.R, B, 0.05f);
        if (m.C is { } c) { var yo = b.De(c); Foto(c.Foto, 16, 13, 44, EsqFoto(8, 44)); d.Texto(c.Titulo, 70, 13, W - 178, 24, 15, 650, 0, B); d.Texto(c.Artista, 70, 37, W - 178, 20, 12.5f, 450, 0, B, 0.65f); if (c.Artista != "" && Pastilla(Di("+ Lista"), W - 98, 22, 84, true)) Elegir(yo, W - 12, 56); } else d.Texto(Di("No suena nada ahora mismo"), 16, 14, W - 32, 44, 14, 500, 0, B, 0.6f);
        string[] no3 = { Di("Escuchado"), Di("Para ti"), Di("Tus listas"), Di("Sigue") }; float px3 = 12, so = W - 24 - 18; foreach (int i in new[] { 3, 0, 1, 2 }) so -= d.Ancho(no3[i], 13, 650); foreach (int i in new[] { 3, 0, 1, 2 }) { float pw = d.Ancho(no3[i], 13, 650) + so / 4; if (Pastilla(no3[i], px3, 82, pw, pes == i, 30) && pes != i) { pes = i; sube = subeV = 0; llevo = -1; Clic = false; } px3 += pw + 6; }
        float top = 122; if (pes == 0) { if (Pastilla(Di("Reciente"), 12, top, 78, !masOido, 26)) { masOido = false; sube = 0; } if (Pastilla(Di("Lo más oído"), 95, top, 96, masOido, 26)) { masOido = true; sube = 0; } var v = Oidas(); if (v.Count > 0) { if (Pastilla(Di("Tocar"), W - 144, top, 62, false, 26)) { Poner(v, null, masOido ? Di("Lo más oído") : Di("Escuchado")); Clic = false; } if (Pastilla(Di("Al azar"), W - 78, top, 66, false, 26)) { Poner(v, null, masOido ? Di("Lo más oído") : Di("Escuchado"), true); Clic = false; } } top += 36; } else if (pes == 2) { if (Pastilla(Di("+ Lista nueva"), 12, top, 112, false, 26)) nueva = nueva == null ? "" : null; if (Pastilla(Di("Biblioteca"), W - 104, top, 92, false, 26)) { Pide = "biblioteca"; cierra = true; } top += 36; if (nueva != null) { d.Caja(12, top, W - 24, 32, Esq(9, 32), tono, 0.22f); string ve = nueva; while (ve.Length > 3 && d.Ancho(ve, 13.5f, 500) > W - 60) ve = ve[1..]; d.Texto(nueva == "" ? Di("Nombre de la lista, o pega un enlace de Spotify") : ve, 24, top, W - 44, 32, 13, 500, 0, B, nueva == "" ? 0.5f : 1); top += 40; } }
        float alto = H - top - 6; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); if (!Eligiendo) sube -= ru * 0.7f; else Rueda = ru; sube = Math.Clamp(sube, 0, Math.Max(0, tot - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16)); foreach (var k in abiertas.Keys.ToArray()) { float v = abiertas[k]; v += ((cerrando.Contains(k) ? 0 : 1) - v) * (float)(1 - Math.Exp(-m.Dt * 14)); if (cerrando.Contains(k) && v < 0.02f) { abiertas.Remove(k); cerrando.Remove(k); } else abiertas[k] = v; }
        t0 = top; d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top, W, H - Math.Max(traje.Borde, traje.R > 22 ? traje.R * 0.24f : 0)), AntialiasMode.PerPrimitive); y = top - subeV; if (pes == 0) Escuchado(); else if (pes == 1) ParaTi(); else if (pes == 3) Cola(m); else Listas(); d.Dc.PopAxisAlignedClip(); tot = y + subeV - top; if (tot > alto) { float h = Math.Max(26, alto * alto / tot); d.Caja(W - 7 - traje.Borde, top + (alto - h) * subeV / (tot - alto), 3, h, 1.5f, B, 0.25f); }
        if (tapa) { (Clic, Raton) = de; if (Eligiendo && !cierra) ElegirDibuja(); } string a = Copia != "" ? Copia : yt.EnSpotify ? yt.Turno.Aviso != "" ? yt.Turno.Aviso : yt.Pagina.Aviso : ""; if (a != "") { bool cu = DeCuenta(a); d.Caja(12, H - 60, W - 24, 48, Esq(14, 48), Placa); d.Marco(12, H - 60, W - 24, 48, Esq(14, 48), tono, 0.6f, 1.2f); if (cu) { d.Texto(Di("Entra con tu cuenta de Spotify"), 24, H - 58, 210, 48, 13, 550, 0, B); if (Pastilla(Di("Abrir ventana"), W - 134, H - 48, 114, true)) yt.Web.Ensenar(); } else d.Texto(a, 24, H - 58, W - 48, 48, 12.5f, 550, 0, B); }
        Tapa(); Despues();
    }

    // ---- piezas: se van poniendo una debajo de otra ----
    float y, t0; bool Se(float h) => y > t0 - h && y < H; bool Sobre(float x, float w, float h) => Raton.Y > t0 && Dentro(x, y, w, h);
    void Flecha(float x, float yy, float k, float a) { float s = 1 - 2 * k; d.Trazo(new Vector2[] { new(x - 5, yy - 2.5f * s), new(x, yy + 2.5f * s), new(x + 5, yy - 2.5f * s) }, false, B, a, 1.9f); }
    void Triangulo(float x, float yy, bool en) { d.Punto(x, yy, en ? 15 : 14, tono); d.Poligono(Osc, 1, new(x - 4, yy - 6), new(x + 7, yy), new(x - 4, yy + 6)); }
    void Nota(string s, float a = 0.6f) { if (Se(40)) d.Texto(s, 16, y + 4, W - 32, 26, 13.5f, 450, 0, B, a); y += 36; }
    void Una(Pista p, float ind, Action pon)
    {
        if (Se(C)) { bool en = Sobre(8, W - 20, C - 3), su = Suena(p), fal = p.Id.StartsWith("falta:"), ma = en && !fal && Sobre(W - 50, 34, C - 3); if (en || su) d.Caja(10 + ind, y, W - 24 - ind, C - 3, Esq(9, C - 3), su ? tono : B, su ? 0.16f : 0.055f); Foto(p.Foto, 15 + ind, y + 4, 35, EsqFoto(6, 35)); d.Texto(p.Titulo, 58 + ind, y + 2, W - 118 - ind, 21, 13.5f, 600, 0, su ? Escritorio.Mezcla(tono, B, 0.3f) : B, fal ? 0.35f : 1); d.Texto(fal ? Di("No disponible") : p.Artista, 58 + ind, y + 22, W - 118 - ind, 18, 12, 400, 0, B, 0.6f); if (en && !fal) Mas(W - 33, y + 21, 6, ma, 0.9f); if (en && Clic && !fal) { if (ma) Elegir(p, W - 12, y + 40); else { pon(); Clic = false; } } }
        y += C;
    }
    /// Una lista cerrada; al pulsarla se despliega y ensena sus canciones ahi mismo, y al pulsarla otra vez se recoge.
    void Desplegable(string k, string foto, string no, string sub, bool suena, Func<(List<Pista> P, string Nota)> dentro, Action<Pista, bool> pon, Action copiar = null)
    {
        float ab = abiertas.GetValueOrDefault(k); if (Se(F)) { bool en = Sobre(8, W - 20, F - 4), pl = en && Sobre(W - 92, 34, F - 4); if (en || suena || ab > 0) d.Caja(10, y, W - 24, F - 4, Esq(10, F - 4), suena ? tono : B, suena ? 0.16f : en ? 0.07f : 0.045f); Foto(foto, 16, y + 4, 40, EsqFoto(7, 40)); float an = en ? W - 164 : W - 114; d.Texto(no, 66, y + 4, an, 22, 14, 600, 0, suena ? Escritorio.Mezcla(tono, B, 0.3f) : B); d.Texto(sub, 66, y + 25, an, 18, 12, 450, 0, B, 0.6f); if (en) Triangulo(W - 75, y + 24, pl); Flecha(W - 34, y + 24, cerrando.Contains(k) ? 0 : ab, en || ab > 0 ? 0.9f : 0.5f); if (en && Clic) { if (pl) pon(null, false); else if (ab > 0 && !cerrando.Contains(k)) cerrando.Add(k); else { cerrando.Remove(k); abiertas[k] = Math.Max(ab, 0.03f); } Clic = false; } }
        y += F; if (ab <= 0) return; var (v, nota) = dentro(); float lleno = (v.Count > 0 ? 38 + v.Count * C : 40) + 6, y1 = y, hv = lleno * ab, cl = Math.Min(y1 + hv, H); if (cl > t0 && y1 < H)
        {
            d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, Math.Max(y1, t0), W, cl), AntialiasMode.PerPrimitive); if (v.Count == 0) Nota(nota); else { if (Se(36)) { bool vis = Raton.Y > t0; float px = 22; bool Bo(string s, float w, bool on) { bool r = Pastilla(s, px, y + 4, w, on, 26) && vis; px += w + 6; if (r) Clic = false; return r; } if (Bo(Di("Tocar"), 72, true)) pon(null, false); if (Bo(Di("Al azar"), 74, false)) pon(null, true); if (copiar != null && !Copiando && Bo(Di("Copiar a mis listas"), 142, false)) copiar(); } y += 38; int i0 = Math.Clamp((int)((t0 - y) / C) - 1, 0, v.Count); y += i0 * C; for (int i = i0; i < v.Count && y < H; i++) { var p = v[i]; Una(p, 10, () => pon(p, false)); } } d.Dc.PopAxisAlignedClip();
        }
        y = y1 + hv;
    }
    /// El nombre de un grupo, que tambien se pliega.
    bool Grupo(string no, bool plegable = true) { bool pl = plegadas.Contains(no); if (Se(36)) { bool en = plegable && Sobre(8, W - 20, 32); if (en) d.Caja(10, y + 2, W - 24, 30, Esq(9, 30), B, 0.05f); d.Texto(no, 16, y + 4, W - 70, 26, 13.5f, 700, 0, B, 0.85f); if (plegable) Flecha(W - 34, y + 17, pl ? 0 : 1, en ? 0.9f : 0.45f); if (en && Clic) { if (!plegadas.Remove(no)) plegadas.Add(no); Clic = false; } } y += 36; return !pl; }
    void DeSpotify(ListaYt l) => Desplegable("s:" + l.Id, l.Foto, l.Titulo, l.Sub, yt.SuenaLista == l.Id && yt.Sonando && yt.Turno?.Viva != true, () => { var t = Traer(l.Id); return (t.P, t.Mal != "" ? t.Mal : t.Lee ? Di("Leyendo la lista…") : Di("Está vacía.")); }, (p, az) => { pr.Seguir(false); yt.Tocar(p != null && p.Id.StartsWith(yt.Prefijo) ? p.Id[3..] : null, l.Id, az); }, yt.EnSpotify ? () => CopiarListas(new() { l }) : null);
    Traida Traer(string id) { if (traidas.TryGetValue(id, out var t) && (t.Lee || (DateTime.UtcNow - t.En).TotalMinutes < (t.Mal == "" ? 10 : 0.2))) return t; t = traidas[id] = new Traida { Lee = true, En = DateTime.UtcNow }; Task.Run(async () => { try { await yt.Abrir(id, x => t.P = t.P.Concat(x).ToList()); } catch (Exception e) { t.Mal = e.Message; } finally { t.Lee = false; t.En = DateTime.UtcNow; } }); return t; }

    List<Pista> Oidas() { lock (b.K) return masOido ? b.T.Oidas.Where(p => p.Veces > 0).OrderByDescending(p => p.Veces).Take(200).ToList() : b.T.Oidas.ToList(); }
    void Escuchado()
    {
        var v = Oidas(); string no = masOido ? Di("Lo más oído") : Di("Escuchado"); if (v.Count == 0) { Nota(Di("Lo que escuches sale aquí a los 20 segundos.")); if (Se(40) && Pastilla(Di("Elegir canciones para empezar"), 16, y, 230, true, 32)) { Pide = "gustos"; cierra = true; Clic = false; } y += 44; }
        int i0 = Math.Clamp((int)((t0 - y) / C) - 1, 0, v.Count); y += i0 * C; int i = i0; for (; i < v.Count && y < H; i++) { var p = v[i]; Una(p, 0, () => Poner(v, p, no)); } y += (v.Count - i) * C; int ap = b.T.Apartadas.Count; if (ap > 0) { if (Se(44)) { d.Texto(ap == 1 ? Di("Aparté 1 que no era una canción") : Dif($"Aparté {ap} que no eran canciones"), 16, y + 6, 230, 30, 12, 450, 0, B, 0.55f); if (Pastilla(Di("Devolver"), W - 98, y + 8, 82, false, 26) && Raton.Y > t0) { b.Devolver(); Clic = false; } } y += 44; }
    }
    /// El inicio de Spotify de quien usa la app: su cuenta y el sitio donde este deciden que sale. Aqui no se elige ningun pais.
    void ParaTi()
    {
        if (!yt.EnSpotify) { Nota(Di("Aquí sale lo que Spotify prepara para ti.")); if (Se(40) && Pastilla(Di("Usar Spotify"), 16, y, 124, true, 30)) { Pide = "fuente:spotify"; Clic = false; } y += 40; return; } var g = yt.Pagina; g.PedirCasa(); var se = g.Casa; if (se.Count == 0) { Nota(!yt.Conectada || g.LeyendoCasa ? Di("Mirando lo que hay para ti…") : g.MalCasa != "" ? g.MalCasa : Di("Spotify no enseña nada todavía.")); return; }
        if (g.Sesion == false) { if (Se(40)) { d.Texto(Di("Sin tu cuenta sale lo popular donde estás."), 16, y + 2, 256, 34, 12, 450, 0, B, 0.6f); if (Pastilla(Di("Entrar"), W - 92, y + 5, 78, true, 28)) { yt.Web.Ensenar(); Clic = false; } } y += 42; }
        if (!visto) { visto = true; foreach (var s in se.Skip(3)) plegadas.Add(s.Titulo); } foreach (var s in se) { if (!Grupo(s.Titulo)) continue; foreach (var p in s.Canciones) { var q = p; Una(q, 0, () => Poner(s.Canciones, q, s.Titulo)); } foreach (var l in s.Listas) DeSpotify(l); y += 6; }
    }
    void Listas()
    {
        List<Lista> ls; List<Pista> gu; lock (b.K) { ls = b.T.Listas.ToList(); gu = b.T.Gustan.ToList(); } var su = yt.Hondo && yt.Conectada ? yt.Listas : new(); string va = yt.Turno?.Viva == true ? yt.Turno.Nombre : null;
        if (gu.Count > 0) Desplegable("g", gu.FirstOrDefault(p => p.Foto != "")?.Foto, Di("Me gusta"), Cuantas(gu.Count), va == Di("Me gusta"), () => (gu, ""), (p, az) => Poner(gu, p, Di("Me gusta"), az));
        foreach (var l in ls) Desplegable("m:" + l.Nombre, Cara(l), l.Nombre, Cuantas(l.P.Count) + (l.De != "" && !l.Tocada ? Di("  ·  de Spotify") : ""), va == l.Nombre || l.De != "" && yt.SuenaLista == l.De && yt.Sonando && va == null, () => { lock (b.K) return (l.P.ToList(), Di("Está vacía. El + de cualquier canción la agrega aquí.")); }, (p, az) => Poner(l, p, az));
        if (ls.Count + gu.Count == 0) Nota(Di("Todavía no tienes listas en Aureola.")); if (su.Count > 0) { y += 4; if (Grupo("En tu " + yt.Nombre)) foreach (var l in su) DeSpotify(l); }
    }
}
