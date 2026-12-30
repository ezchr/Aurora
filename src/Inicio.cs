using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Vortice.Direct2D1;

namespace Aureola;

/// La pantalla que aparece cuando falta algo para empezar: elegir plataforma, iniciar sesion, o unas canciones para arrancar.
public sealed class HojaInicio : HojaMusica
{
    const float W = 440, H = 560; public override string Titulo => Di("Aureola · Empezar"); public override int An => (int)(W + Mg * 2); public override int Al => (int)(H + Mg * 2); public override bool Menu => true; public override bool Fija => true; protected override float Aw => W; protected override float Ah => H; readonly Ajustes aj;
    /// 0 elegir plataforma, 1 iniciar sesion, 2 canciones para empezar, 3 abriendo la plataforma.
    public Demo Demo; /* pasos 4 (bienvenida) y 5 (la demostracion en marcha) */ public override float Alto => Paso == 5 ? 208 : H;
    public int Paso { get; private set; } public string Id { get; private set; } = ""; readonly HashSet<string> elegidas = new(); readonly List<Pista> marcadas = new(); static List<Pista> populares = new(); static bool pidiendo; volatile List<Pista> halladas; volatile string mal = ""; string q = "", hecha = ""; double quieto, giro; float sube, subeV; volatile bool busca;
    public HojaInicio(Ajustes a, Biblioteca b, Propio p, Servicio u) : base(b, p, u) { aj = a; }
    public void Poner(int paso, string id) { Paso = paso; Id = id; if (paso == 2) { elegidas.Clear(); marcadas.Clear(); q = hecha = ""; halladas = null; sube = subeV = 0; Pedir(); } }
    public int Populares => (halladas ?? populares).Count; public List<Pista> Vistas => halladas ?? populares; public int Marcadas => marcadas.Count;
    /// Pone la lista en la plataforma elegida.
    public void Sonar(Lista l) => Poner(l, null);
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(12) };
    /// Lo mas oido ahora en el pais que tenga puesto cada Windows. Es una lista publica de Apple, sin cuenta.
    void Pedir()
    {
        if (populares.Count > 0 || pidiendo) return; pidiendo = true; mal = ""; Task.Run(async () =>
        {
            try { foreach (string p in new[] { Clip.Pais.ToLowerInvariant(), "us" }) { using var r = await web.GetAsync($"https://rss.marketingtools.apple.com/api/v2/{p}/music/most-played/50/songs.json"); if (!r.IsSuccessStatusCode) continue; using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()); var l = j.RootElement.GetProperty("feed").GetProperty("results").EnumerateArray().Select(x => new Pista { Id = "oida:" + Clip.Llano(SpotifyWeb.S(x, "artistName") + SpotifyWeb.S(x, "name")), Titulo = SpotifyWeb.S(x, "name"), Artista = SpotifyWeb.S(x, "artistName").Replace(" & ", ", "), Foto = Web.Foto(SpotifyWeb.S(x, "artworkUrl100").Replace("100x100", "300x300")) }).Where(x => x.Titulo != "").ToList(); if (l.Count > 0) { populares = l; break; } } if (populares.Count == 0) mal = Di("No pude traer canciones. Busca alguna arriba."); }
            catch (Exception e) { mal = Di("Sin conexión: no pude traer canciones."); Diario.Apuntar("canciones para empezar", e); } finally { pidiendo = false; }
        });
    }
    float Parrafo(string s, float y, float tam, float a) { string l = ""; foreach (var p in s.Split(' ')) { string n = l == "" ? p : l + " " + p; if (l != "" && d.Ancho(n, tam, 450) > W - 80) { d.Texto(l, 30, y, W - 60, tam + 8, tam, 450, 1, B, a); y += tam + 7; l = p; } else l = n; } d.Texto(l, 30, y, W - 60, tam + 8, tam, 450, 1, B, a); return y + tam + 7; }
    bool Cruz() { bool en = Dentro(W - 46, 12, 32, 32); if (en) d.Punto(W - 30, 28, 15, B, 0.14f); d.Trazo(new Vector2[] { new(W - 35, 23), new(W - 25, 33) }, false, B, en ? 1 : 0.6f, 2); d.Trazo(new Vector2[] { new(W - 25, 23), new(W - 35, 33) }, false, B, en ? 1 : 0.6f, 2); return en && Clic; }

    public override void Pintar(Momento m)
    {
        Antes(m); reloj += m.Dt; quieto += m.Dt; giro += m.Dt; Reciben(m); while (Teclas.TryDequeue(out char ch)) { if (ch == 27) { cierra = true; continue; } if (Paso != 2) continue; quieto = 0; if (ch == 8) { if (q.Length > 0) q = q[..^1]; } else if (ch == 13) quieto = 9; else if (!char.IsControl(ch) && q.Length < 60) q += ch; } if (!Hueco(m, 74)) { Despues(); return; } if (cierra || abre < 0.6f) { Clic = false; }
        var s = Web.De(Id); if (Paso == 0) Plataformas(); else if (Paso == 3) Abriendo(s); else if (Paso == 1) Entrar(s); else if (Paso == 4) Bienvenida(); else if (Paso == 5) Guiada(); else Gustos(m, s); if (Paso != 5 && Cruz()) cierra = true; Tapa(); Despues();
    }
    void Aro(float x, float y, float r) { for (int i = 0; i < 40; i++) { var v = Vector3.Lerp(Paleta.Propia[i * 5 / 40], Paleta.Propia[(i * 5 / 40 + 1) % 5], i * 5 / 40f % 1); float a = (float)giro * 0.35f + i * MathF.Tau / 40; d.Arco(x, y, r, a - 0.02f, a + MathF.Tau / 40 + 0.02f, Paleta.Rgb(v), 1, r * 0.30f); } }
    void Bienvenida()
    {
        Aro(W / 2, 132, 44 + 1.5f * MathF.Sin((float)giro * 2)); d.Texto(Di("Esto es Aureola"), 20, 208, W - 40, 42, 29, 750, 1, B); float y = Parrafo(Di("Luces que siguen tu música, la letra en grande, karaoke y mucho más. Míralo con una canción que ya trae: son 45 segundos y no hace falta ninguna cuenta."), 262, 15, 0.78f); if (Pastilla(Di("Ver lo que hace"), W / 2 - 130, y + 24, 260, true, 46)) { Pide = "demo"; Clic = false; } if (Pastilla(Di("Elegir dónde escucho música"), W / 2 - 130, y + 82, 260, false, 38)) { Paso = 0; Clic = false; } d.Texto(Di("Suena una canción: revisa tu volumen."), 20, H - 40, W - 40, 22, 12, 450, 1, B, 0.5f);
    }
    void Guiada()
    {
        if (Demo is not { Puesta: true } de) { cierra = true; return; } var (t, su) = de.Texto; d.Texto(Dif($"{de.Paso + 1} de 4"), 24, 16, 100, 20, 12.5f, 650, 0, tono); d.Texto(t, 24, 36, W - 48, 32, 21, 750, 0, B); string l1 = su, l2 = ""; if (d.Ancho(su, 14, 450) > W - 48) { int c = su.Length / 2; int i = su.IndexOf(' ', c); if (i > 0) { l1 = su[..i]; l2 = su[(i + 1)..]; } } d.Texto(l1, 24, 72, W - 48, 22, 14, 450, 0, B, 0.8f); d.Texto(l2, 24, 92, W - 48, 22, 14, 450, 0, B, 0.8f); for (int i = 0; i < 4; i++) { float x = 24 + i * (W - 48 + 6) / 4, w = (W - 48 - 18) / 4; d.Caja(x, 124, w, 5, 2.5f, B, 0.18f); float v = Math.Clamp((float)de.Va * 4 - i, 0, 1); if (v > 0) d.Caja(x, 124, Math.Max(5, w * v), 5, 2.5f, tono); }
        if (Pastilla(Di("Saltar"), 24, 144, 96, false, 32)) Pide = "demo-fin"; if (Pastilla(de.Paso == 3 ? Di("Terminar") : Di("Siguiente"), W - 144, 144, 120, true, 32)) Pide = "demo-sigue"; d.Texto(de.Credito, 24, 183, W - 48, 14, 9.5f, 450, 1, B, 0.45f);
    }
    void Plataformas()
    {
        d.Texto(Di("¿Dónde escuchas música?"), 30, 20, W - 90, 36, 21, 700, 0, B); d.Texto(Di("Aureola la toca ella misma, con tu cuenta."), 30, 82, W - 60, 24, 13.5f, 450, 0, B, 0.7f); float y = 116; foreach (var s in Web.Sitios.Where(x => x.Id != "sdk").Select(x => (x.Id, x.Nombre)).Append(("", Di("Ya uso otra app de música")))) { bool en = Dentro(20, y, W - 40, 46); d.Caja(20, y, W - 40, 46, Esq(13, 46), B, en ? 0.15f : 0.06f); Logos.Pinta(d, s.Item1, 48, y + 23, 15); d.Texto(s.Item2, 78, y, W - 130, 46, 15, 600, 0, B); if (en && Clic) { Pide = "fuente:" + s.Item1; if (s.Item1 == "") cierra = true; else if (s.Item1 != yt.Web.Puesto?.Id) { Paso = 3; Id = s.Item1; } Clic = false; } y += 53; }
    }
    void Puntos(float y) { for (int i = 0; i < 3; i++) d.Punto(W / 2 - 18 + i * 18, y, 4, tono, 0.35f + 0.65f * MathF.Max(0, MathF.Sin((float)giro * 4 - i * 0.7f))); }
    void Abriendo(Sitio s) { if (s == null) { cierra = true; return; } Logos.Pinta(d, s.Id, W / 2, 208, 46); d.Texto(Dif($"Abriendo {s.Nombre}"), 20, 272, W - 40, 38, 24, 700, 1, B); float y = Parrafo(yt.Web.Estado != "" && !yt.Web.Estado.StartsWith(En ? Di("Opening") : Di("Abriendo")) ? yt.Web.Estado : Di("La primera vez tarda un poco más."), 318, 14.5f, 0.75f); Puntos(y + 26); }
    void Entrar(Sitio s)
    {
        if (s == null) { cierra = true; return; } Logos.Pinta(d, s.Id, W / 2, 158, 46); d.Texto(Dif($"Entra en {s.Nombre}"), 20, 220, W - 40, 38, 24, 700, 1, B); float y = Parrafo(Di("Inicia sesión en la ventana que se abrió. En cuanto entres, esta pantalla sigue sola."), 266, 14.5f, 0.8f); y = Parrafo(Di("Tu contraseña la escribes en su página: Aureola no la ve."), y + 6, 12.5f, 0.55f);
        Puntos(y + 26); if (Pastilla(Di("Abrir otra vez la ventana"), W / 2 - 110, 412, 220, true, 38)) Pide = "entrar"; if (s.Id is "ytm" or "soundcloud" && Pastilla(Di("Seguir sin cuenta"), W / 2 - 110, 458, 220, false, 34)) Pide = "sincuenta"; if (Pastilla(Di("Elegir otra plataforma"), W / 2 - 110, s.Id is "ytm" or "soundcloud" ? 500 : 458, 220, false, 34)) { Paso = 0; Clic = false; }
    }
    void Gustos(Momento m, Sitio s)
    {
        d.Texto(Di("Elige tres o más"), 30, 18, W - 90, 34, 21, 700, 0, B); d.Texto(Di("Con ellas empieza a sonar, y lo que oigas llena «Escuchado»."), 30, 48, W - 60, 20, 12.5f, 450, 0, B, 0.65f); d.Caja(20, 86, W - 40, 38, Esq(19, 38), B, 0.09f); d.Aro(42, 103, 6, B, 0.6f, 2); d.Trazo(new Vector2[] { new(46.5f, 107.5f), new(51, 112) }, false, B, 0.6f, 2); d.Texto(q == "" ? Di("Busca una canción o un artista") : q, 62, 86, W - 100, 38, 14, 450, 0, B, q == "" ? 0.45f : 1); if (reloj % 1 < 0.55) d.Caja(63 + (q == "" ? -3 : Math.Min(W - 104, d.Ancho(q, 14, 450))), 96, 1.6f, 17, 0.8f, tono);
        if (q.Trim().Length > 1 && q != hecha && quieto > 0.45) { string yo = hecha = q; busca = true; Task.Run(async () => { try { var l = await Biblioteca.EnApple(yo); if (hecha == yo) { halladas = l.DistinctBy(p => Clip.Llano(p.Clave)).ToList(); sube = 0; } } catch (Exception e) { Diario.Apuntar("canciones para empezar", e); if (hecha == yo) halladas = new(); } finally { if (hecha == yo) busca = false; } }); } else if (q.Trim().Length < 2 && halladas != null) { halladas = null; hecha = ""; sube = 0; }
        var v = halladas ?? populares; const float T = 122, G = 13, top = 136, F = T + 46; float alto = H - top - 66, tot = (v.Count + 2) / 3 * F; int ru = System.Threading.Interlocked.Exchange(ref Rueda, 0); sube = Math.Clamp(sube - ru * 0.8f, 0, Math.Max(0, tot - alto)); subeV += (sube - subeV) * (float)(1 - Math.Exp(-m.Dt * 16)); if (v.Count == 0) d.Texto(busca || pidiendo ? Di("Buscando…") : halladas != null ? Di("No encontré nada con ese nombre.") : mal != "" ? mal : Di("Buscando…"), 30, top + 6, W - 60, 30, 14, 450, 0, B, 0.6f);
        d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(0, top - 4, W, top + alto), AntialiasMode.PerPrimitive); for (int i = 0; i < v.Count; i++)
        {
            float x = 24 + i % 3 * (T + G), y = top + i / 3 * F - subeV; if (y < top - F || y > top + alto) continue; var p = v[i]; string k = Clip.Llano(p.Clave); bool si = elegidas.Contains(k), en = Dentro(x, y, T, F - 8) && Raton.Y > top && Raton.Y < top + alto; Foto(p.Foto, x, y, T, EsqFoto(12, T)); if (si || en) d.Caja(x, y, T, T, EsqFoto(12, T), Color.Black, si ? 0.42f : 0.18f); if (si) { d.Punto(x + T / 2, y + T / 2, 19, tono); d.Trazo(new Vector2[] { new(x + T / 2 - 8, y + T / 2), new(x + T / 2 - 2, y + T / 2 + 6), new(x + T / 2 + 9, y + T / 2 - 7) }, false, Osc, 1, 3); }
            d.Texto(p.Titulo, x, y + T + 3, T, 19, 13, 600, 0, B); d.Texto(p.Artista, x, y + T + 20, T, 17, 11.5f, 450, 0, B, 0.6f); if (en && Clic) { if (elegidas.Remove(k)) marcadas.RemoveAll(z => Clip.Llano(z.Clave) == k); else { elegidas.Add(k); marcadas.Add(p); } Clic = false; }
        }
        d.Dc.PopAxisAlignedClip(); int n = marcadas.Count; if (Pastilla(n < 3 ? Dif($"Faltan {3 - n}") : Dif($"Empezar con {n}"), W - 190, H - 52, 170, n >= 3, 36) && n >= 3) { var l = b.Nueva(Di("Para empezar")); foreach (var p in marcadas) b.Agregar(l, p); Pide = "empezar"; cierra = true; } if (Pastilla(Di("Ahora no"), 20, H - 52, 100, false, 36)) { Pide = "ahorano"; cierra = true; }
    }
}
