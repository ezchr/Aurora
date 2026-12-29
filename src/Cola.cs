using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace Aureola;

/// Lo que viene despues, venga de donde venga, y como cambiarlo de orden. Cada sitio lo deja a su manera:
/// tu musica y las listas propias, aqui mismo; la cola de Spotify pasa a llevarla Aureola; la de YouTube Music se cambia en su pagina.
public sealed partial class HojaListas
{
    enum Fuente_ { Nada, Propia, Turno, Spotify, Ytm, Otra } public Func<Pista, Pista> Completa = p => p; public Func<Par> Par = () => null;
    int llevo = -1, hueco = -1; float cogeY; List<Pista> puesta; DateTime puestaEn; Pista puestaCon; public string ColaDe => fuente.ToString(); Fuente_ fuente; public List<Pista> ColaVista { get; private set; } = new();

    (Fuente_ F, List<Pista> L, string Titulo) Siguen(Cancion c)
    {
        if (c == null) return (Fuente_.Nada, new(), ""); if (c.Proceso == "Aureola") return (Fuente_.Propia, pr.Azar ? pr.Vecinas(1).Item2 : pr.Siguientes(), Di("Tu música")); if (c.Proceso == "web" && yt.Turno?.Viva == true) return (Fuente_.Turno, yt.Turno.Siguientes(), yt.Turno.Nombre == "" ? Di("Tu lista") : yt.Turno.Nombre);
        if (c.Proceso == "web" && yt.EnSpotify && yt.Web.Cola is { } f) { var l = f.Luego; if (!Vecinas.Misma(Completa(f.Ahora), c)) { int i = l.FindIndex(p => Vecinas.Misma(Completa(p), c)); if (i >= 0) l = l.Skip(i + 1).ToList(); } return (Fuente_.Spotify, l, Di("La cola de Spotify")); } if (yt.Conectada && yt.Viva is { } v && Vecinas.Misma(v.Ahora, c)) return (Fuente_.Ytm, v.Luego, Di("La cola de YouTube Music")); return (Fuente_.Otra, Par()?.Mas is { Count: > 0 } m ? m : Par()?.Luego is { } u ? new() { u } : new(), c.App);
    }
    /// Deja la cola en este orden. que = la que se movio o se quito; tras = detras de cual queda.
    void Ordenar(List<Pista> l, Pista que, Pista tras, bool quita)
    {
        puesta = l; puestaEn = DateTime.UtcNow; switch (fuente) { case Fuente_.Propia: pr.PonerSiguientes(l); break; case Fuente_.Turno: yt.Turno.PonerSiguientes(l); break; case Fuente_.Spotify: var a = Completa(yt.Web.Cola?.Ahora); if (a != null) yt.Turno.Adoptar(a, l.Select(p => Completa(p) ?? p).Where(p => p.Titulo != "").ToList(), Di("Tu orden")); break; case Fuente_.Ytm: _ = yt.Puente.CambiarCola(quita ? "quitar" : "mover", que.Id[3..], tras?.Id[3..] ?? ""); break; }
    }
    void Saltar(Pista p, List<Pista> l) { puesta = null; switch (fuente) { case Fuente_.Propia: pr.Saltar(p); break; case Fuente_.Turno: yt.Turno.Saltar(p); break; case Fuente_.Spotify: yt.Turno.Poner(l.SkipWhile(x => x != p).Select(x => Completa(x) ?? x).Where(x => x.Titulo != "").ToList(), null, Di("Tu orden")); break; case Fuente_.Ytm: _ = yt.Puente.CambiarCola("ir", p.Id[3..], ""); break; } }

    void Cola(Momento m)
    {
        var (f, l, ti) = Siguen(m.C); if (f != fuente) { puesta = null; llevo = -1; } fuente = f; if (puesta != null) { if ((DateTime.UtcNow - puestaEn).TotalSeconds > 4 || m.C?.Clave != puestaCon?.Clave || l.Count == puesta.Count && l.Zip(puesta).All(x => x.First.Id == x.Second.Id)) puesta = null; else l = puesta; } if (puesta == null) puestaCon = m.C == null ? null : new Pista { Artista = m.C.Artista, Titulo = m.C.Titulo }; if (llevo >= l.Count) llevo = -1; ColaVista = l; bool mueve = f is Fuente_.Propia or Fuente_.Turno or Fuente_.Spotify or Fuente_.Ytm && !(f == Fuente_.Propia && pr.Azar);
        if (f == Fuente_.Nada) { Nota(Di("No suena nada ahora mismo.")); return; } if (Se(34)) { d.Texto(ti, 16, y, W - 150, 30, 13, 650, 0, B, 0.75f); if (l.Count > 0 && f != Fuente_.Otra) d.Texto(Cuantas(l.Count), W - 130, y, 112, 30, 12, 450, 2, B, 0.5f); } y += 34;
        if (f == Fuente_.Propia && pr.Azar) { if (Se(46)) { d.Texto(Di("Al azar: se elige sobre la marcha."), 16, y, 210, 36, 12, 450, 0, B, 0.6f); if (Pastilla(Di("Fijar un orden"), W - 134, y + 4, 118, true, 28)) { pr.FijarAzar(); Clic = false; } } y += 46; } if (l.Count == 0) { Nota(f == Fuente_.Otra ? Dif($"{ti} no dice qué sigue.") : Di("No queda nada después de esta.")); if (f == Fuente_.Otra) Nota(Di("Con Spotify o YouTube Music dentro de Aureola, sí."), 0.45f); return; }

        float y1 = y, de = Raton.Y; if (llevo >= 0)
        {   // se lleva una fila: el hueco se abre donde caeria, y al soltar se queda ahi
            hueco = Math.Clamp((int)MathF.Floor((de - y1) / C), 0, l.Count - 1); if (de < t0 + 30) sube -= (t0 + 30 - de) * 0.25f; else if (de > H - 40) sube += (de - H + 40) * 0.25f; if (!Abajo) { int a = llevo, b0 = hueco; llevo = -1; if (b0 != a) { var n = l.ToList(); var p = n[a]; n.RemoveAt(a); n.Insert(b0, p); Ordenar(n, p, b0 > 0 ? n[b0 - 1] : null, false); l = n; ColaVista = l; } }
        }
        for (int i = 0; i < l.Count; i++)
        {
            float yy = y1 + i * C; if (llevo >= 0 && i != llevo) yy += i > llevo && i <= hueco ? -C : i < llevo && i >= hueco ? C : 0; if (i == llevo) continue; Fila_(l, i, yy, mueve, false);
        }
        if (llevo >= 0) Fila_(l, llevo, Math.Clamp(de - cogeY, y1 - 6, y1 + l.Count * C), mueve, true); y = y1 + l.Count * C; if (f == Fuente_.Otra) Nota(Par()?.Segura == true ? Di("Esta app solo deja ver la siguiente.") : Di("Es lo que sonó después otras veces."), 0.45f);
    }
    void Fila_(List<Pista> l, int i, float yy, bool mueve, bool enMano)
    {
        if (yy < t0 - C || yy > H) return; var p0 = l[i]; var p = p0.Titulo != "" ? p0 : Completa(p0) ?? p0; bool vis = Raton.Y > t0, en = vis && llevo < 0 && Dentro(8, yy, W - 20, C - 3), asa = en && mueve && Dentro(W - 48, yy, 36, C - 3), qui = en && mueve && Dentro(W - 82, yy, 32, C - 3); if (enMano) { d.Caja(8, yy + 2, W - 20, C - 1, Esq(10, C - 3), System.Drawing.Color.Black, 0.35f); d.Caja(10, yy, W - 24, C - 3, Esq(9, C - 3), Placa); d.Caja(10, yy, W - 24, C - 3, Esq(9, C - 3), tono, 0.25f); } else if (en) d.Caja(10, yy, W - 24, C - 3, Esq(9, C - 3), B, 0.055f);
        Foto(p.Foto, 15, yy + 4, 35, EsqFoto(6, 35)); float an = W - (mueve ? en ? 148 : 114 : 84); d.Texto(p.Titulo == "" ? "…" : p.Titulo, 58, yy + 2, an, 21, 13.5f, 600, 0, B); d.Texto(p.Artista, 58, yy + 22, an, 18, 12, 400, 0, B, 0.6f); if (mueve) for (int k = 0; k < 3; k++) d.Caja(W - 38, yy + 15 + k * 5.5f, 15, 1.8f, 0.9f, B, enMano || asa ? 1 : en ? 0.7f : 0.3f); if (en && mueve) { float a = qui ? 1 : 0.6f, cx = W - 66, cy = yy + 21.5f; if (qui) d.Punto(cx, cy, 11, B, 0.14f); d.Trazo(new Vector2[] { new(cx - 4.5f, cy - 4.5f), new(cx + 4.5f, cy + 4.5f) }, false, B, a, 1.8f); d.Trazo(new Vector2[] { new(cx + 4.5f, cy - 4.5f), new(cx - 4.5f, cy + 4.5f) }, false, B, a, 1.8f); }
        if (en && Clic) { Clic = false; if (asa) { llevo = hueco = i; cogeY = Raton.Y - yy; } else if (qui) { var n = l.ToList(); n.RemoveAt(i); Ordenar(n, p0, null, true); } else if (fuente != Fuente_.Otra) Saltar(p0, l); }
    }
}
