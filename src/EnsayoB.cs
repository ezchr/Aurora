using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Aureola;

/// Ensayo de lo que llego con la 1.4: karaoke, clips, cola, resumen, luces, traduccion y los dos idiomas. Pulsa en sus propias ventanas y espera a ver lo que necesita.
/// --vida SEGUNDOS CARPETA nuevas   con AUREOLA_BLOQUE = paginas, karaoke, cola, clip, resumen, luces, traduce
sealed class EnsayoB : IDisposable
{
    readonly Timer t = new() { Interval = 80 }; readonly Stopwatch sw = Stopwatch.StartNew(); readonly StringWriter s = new(); readonly Queue<(string Que, Func<bool> Ya, double Tope, Action Hacer)> pas = new(); double ini = -1; bool acabo;
    public EnsayoB(string[] a, int vida, Ajustes aj, Musica mus, Biblioteca bib, Propio pro, Motor m, Motor.Ventanas v, Panel panel, VentanaHoja vPan, HojaBiblioteca hb, VentanaHoja vBib, HojaListas hl, VentanaHoja vLis, Clipes clips, Luces luces, Traductor trad, Historial hist, Action<string, float> orden)
    {
        string dir = a[2], blo = Environment.GetEnvironmentVariable("AUREOLA_BLOQUE") ?? "paginas"; Directory.CreateDirectory(dir); void Foto(nint h, string n) { try { Win.Foto(h, Path.Combine(dir, n + ".png")); } catch (Exception x) { s.WriteLine("foto " + n + ": " + x.Message); } } void P(string q, Func<bool> ya, double tope, Action hacer = null) => pas.Enqueue((q, ya, tope, hacer ?? (() => { }))); bool Pasan(double x) => sw.Elapsed.TotalSeconds > ini + x; void Di_(string x) => s.WriteLine("   " + x);
        void Raton(VentanaHoja w, uint que, float x, float y) { nint l = ((nint)(int)(y * w.Esc) << 16) | (nint)(int)(x * w.Esc); Win.PostMessageW(w.Handle, que, que == 0x202 ? 0 : 1, l); } void Pulsa(VentanaHoja w, float x, float y) { Raton(w, 0x200, x, y); Raton(w, 0x201, x, y); var u = new Timer { Interval = 90 }; u.Tick += (_, _) => { u.Dispose(); Raton(w, 0x202, x, y); }; u.Start(); }
        void Acaba() { if (acabo) return; acabo = true; s.WriteLine("fallo: " + (m.Fallo ?? "ninguno")); lock (Idioma.Faltan) if (Idioma.Faltan.Count > 0) s.WriteLine("sin traducir: " + string.Join(" | ", Idioma.Faltan)); lock (Dibujo.Cortados) if (Dibujo.Cortados.Count > 0) s.WriteLine("no caben: " + string.Join(" | ", Dibujo.Cortados)); File.WriteAllText(Path.Combine(dir, "ensayo.txt"), s.ToString()); Application.Exit(); }
        var por = Fotos.PortadaPrueba(1); var pal = Paleta.De(por); mus.Prestada = () => pro.Ahora is { } p ? new Cancion { App = "Aureola", Proceso = "Aureola", Titulo = p.Titulo, Artista = p.Artista, Sonando = pro.Sonando, Duracion = pro.Dur, Pos = pro.Pos, Portada = por, Paleta = pal } : null;
        Dibujo.Vigila = true; var toque = Environment.GetEnvironmentVariable("AUREOLA_CANCION"); var como = (Environment.GetEnvironmentVariable("AUREOLA_COMO") ?? "Artista|Tema").Split('|'); if (toque != null) P("empieza", () => sw.Elapsed.TotalSeconds > 0.6, 3, () => { var l = Enumerable.Range(0, 7).Select(i => { var p = Biblioteca.LeerPista(toque); p.Artista = i == 0 ? como[0] : "Banda " + i; p.Titulo = i == 0 ? como[1] : "Tema " + (char)('A' + i - 1); p.Foto = ""; return p; }).ToList(); pro.Tocar(l, l[0]); }); if (toque != null) P("suena", () => mus.Actual?.Sonando == true && mus.Actual.Titulo == como[1], 8);
        Func<string> Orden_() => () => string.Join(" ", hl.ColaVista.Select(x => x.Titulo.Split(' ')[^1]));

        if (blo == "paginas")
        {
            P("letra", () => mus.Letra != null, 6); int[] pg = (Environment.GetEnvironmentVariable("AUREOLA_PAGINAS") ?? "0,1,6,11,12,2,3,4,13,5,9,10,7,8").Split(',').Select(int.Parse).ToArray(); P("abre", () => true, 1, () => vPan.Abrir()); foreach (int i in pg) { int q = i; P("pagina " + q, () => Pasan(0.05), 1, () => panel.Ver(q)); P("  se ve", () => Pasan(q is 0 or 2 or 3 or 6 ? 2.4 : 1.1), 4, () => Foto(vPan.Handle, "p_" + q)); }
            P("biblioteca", () => true, 1, () => { vPan.Hide(); vBib.Abrir(); }); foreach (int i in new[] { 0, 1, 2, 3, 5, 6, 7 }) { int q = i; P("seccion " + q, () => Pasan(0.05), 1, () => hb.Ver(q)); P("  se ve", () => Pasan(0.9), 3, () => Foto(vBib.Handle, "b_" + q)); }
        }
        if (blo == "colaweb")
        {   // la cola de Spotify: se cambia el orden sin cortar lo que suena, y la siguiente es la que se puso
            mus.Prestada = null; var se = hl.Serv; var w = se.Web; string E() => w.Ahora is { } x ? $"«{x.Titulo}» toca={x.Toca} {x.Pos:0.0}/{x.Dur:0.0}" : "nada"; string pone = "", va = ""; double p0 = 0; const float X = 14, Y = 14 + 122 + 34, C = 46;
            P("conecta", () => se.Conectada && se.Listas.Count > 0, 40, () => se.Tocar(null, (se.Listas.Find(x => x.Titulo == "Mi lista de verdad") ?? se.Listas[0]).Id)); P("suena una lista", () => w.Ahora?.Toca == true && w.Cola?.Luego.Count > 4 && w.Ahora.Pos > 1, 30, () => { Di_(E()); orden("sigue-menu", 0); }); P("se ve la cola", () => hl.ColaVista.Count > 4 && Pasan(0.8), 8, () => { Di_(hl.ColaDe + ": " + string.Join(" | ", hl.ColaVista.Take(5).Select(x => x.Titulo))); pone = hl.ColaVista[2].Titulo; va = w.Ahora.Titulo; p0 = w.Ahora.Pos; Foto(vLis.Handle, "q_1"); Raton(vLis, 0x200, X + 342, Y + C * 2 + 20); Raton(vLis, 0x201, X + 342, Y + C * 2 + 20); });
            P("sube la tercera", () => Pasan(0.2), 1, () => Raton(vLis, 0x200, X + 342, Y + 10)); P("  suelta", () => Pasan(0.3), 1, () => Raton(vLis, 0x202, X + 342, Y + 10)); P("la lleva Aureola", () => hl.ColaDe == "Turno" && hl.ColaVista.FirstOrDefault()?.Titulo == pone, 5, () => { Di_(hl.ColaDe + ": " + string.Join(" | ", hl.ColaVista.Take(5).Select(x => x.Titulo))); Di_("sin cortar: " + (w.Ahora?.Titulo == va && w.Ahora.Pos >= p0) + ", " + E()); Foto(vLis.Handle, "q_2"); }); P("entra la que puse", () => w.Ahora?.Titulo == pone && w.Ahora.Toca, 45, () => Di_(E() + " | en la cola: " + string.Join(" | ", hl.ColaVista.Take(4).Select(x => x.Titulo))));
        }
        if (blo == "tropiezo")
        {   // se cae el dibujo con cada cosa nueva a la vista: tiene que volver entero y a la primera
            P("letra", () => mus.Letra != null, 6); int c0 = 0; void Cae(string n, Action pon) { P(n, () => Pasan(0.2), 1, pon); P("  a la vista", () => Pasan(1.3), 3, () => { c0 = m.Caidas; m.Tropieza = true; }); P("  vuelve", () => Pasan(1.6), 3, () => Di_(m.Caidas - c0 == 1 ? "una caida, bien" : $"MAL: {m.Caidas - c0} caidas")); }
            Cae("karaoke puesto", () => { aj.Karaoke = true; panel.Ver(11); vPan.Abrir(); }); Cae("clips", () => { aj.Karaoke = false; panel.Ver(12); }); Cae("luces", () => { aj.LucesOn = true; panel.Ver(13); }); Cae("resumen", () => { vPan.Hide(); hb.Ver(7); vBib.Abrir(); }); Cae("cola", () => { vBib.Hide(); orden("sigue-menu", 0); });
        }
        if (blo == "karapp")
        {   // karaoke sobre otra app (sonda2, un tono que no se oye): se separa, y al apagarlo su volumen vuelve
            bool toca = true; mus.Prestada = () => new Cancion { App = "sonda2", Proceso = "sonda2", Titulo = "Tono", Artista = "Prueba", Sonando = toca, Duracion = 200, Pos = sw.Elapsed.TotalSeconds }; string V() => $"volumen de la app {Intermedio.Volumen("sonda2"):0.000}"; aj.Fondo = 0;
            P("antes", () => Pasan(1), 2, () => { Di_(V()); aj.Karaoke = true; }); P("quita la voz", () => m.KarQue == Di("Sin voz"), 15, () => Di_(m.KarQue + ", " + V())); P("sigue", () => Pasan(3), 4, () => { Di_($"{m.EfectoQue} nivel {m.Nivel:0.000}, retraso ok, va justo {m.KarTarde:0.00}, {V()}"); toca = false; }); P("en pausa", () => Pasan(1.5), 3, () => { Di_("nivel " + m.Nivel.ToString("0.000")); toca = true; }); P("vuelve", () => Pasan(1.5), 3, () => { Di_("nivel " + m.Nivel.ToString("0.000")); aj.Karaoke = false; }); P("apagado", () => Pasan(1.8), 3, () => Di_("«" + m.EfectoQue + "» " + V()));
        }
        if (blo == "menus")
        {
            var fu = v.Hojas[3]; var ini0 = v.Hojas[4]; var hi = (HojaInicio)ini0.P; void Abre(VentanaHoja w) { foreach (var x in v.Hojas) if (x != w) x.Hide(); w.P.Desplegar(false); w.Abrir(); }
            P("donde suena", () => true, 1, () => Abre(fu)); P("  se ve", () => Pasan(1), 2, () => Foto(fu.Handle, "m_fuentes")); foreach (int i in new[] { 0, 1, 2, 3 }) { int q = i; P("canciones " + q, () => true, 1, () => { hl.Inicio(q); Abre(vLis); }); P("  se ve", () => Pasan(0.9), 2, () => Foto(vLis.Handle, "m_canciones" + q)); } foreach (int i in new[] { 0, 1, 3, 2 }) { int q = i; P("inicio " + q, () => true, 1, () => { hi.Poner(q, q == 0 ? "" : "soundcloud"); Abre(ini0); }); P("  se ve", () => Pasan(q == 2 ? 3 : 1), 4, () => Foto(ini0.Handle, "m_inicio" + q)); }
            P("disenos", () => true, 1, () => ini0.Hide()); for (int i = 0; i < Escritorio.Disenos.Length; i++) { int q = i; P("diseno " + q, () => true, 1, () => { aj.Diseno = q; aj.RelojEstilo = q % Escritorio.Relojes.Length; }); P("  se ve", () => Pasan(0.45), 1, () => { if (q is 0 or 3 or 8 or 12) Foto(v.Repro, "m_diseno" + q); }); }
        }
        if (blo == "karaoke")
        {
            P("letra", () => mus.Letra != null, 6); P("se enciende", () => true, 1, () => { aj.Karaoke = true; orden("frente", 0); }); P("quita la voz", () => m.KarQue == Di("Sin voz"), 12, () => Di_(m.KarQue)); P("canta un rato", () => Pasan(6), 8, () => { Foto(v.Telon, "k_fondo"); Di_($"{m.EscenaKar} | {m.FondoQue} | va justo {m.KarTarde:0.00} | nivel {m.Nivel:0.00}"); aj.KarVoz = 0.3f; aj.KarTono = 2; }); P("con guia y otro tono", () => Pasan(3), 5, () => { Di_(m.KarQue); Foto(v.Telon, "k_fondo2"); panel.Ver(11); vPan.Abrir(); }); P("pagina", () => Pasan(1), 3, () => { Foto(vPan.Handle, "k_pagina"); pro.Seguir(false); }); P("en pausa", () => Pasan(1.6), 3, () => { Di_("nivel en pausa " + m.Nivel.ToString("0.000")); pro.Seguir(true); }); P("sigue", () => Pasan(2), 4, () => { Di_("nivel al seguir " + m.Nivel.ToString("0.000")); aj.Karaoke = false; }); P("se apaga", () => m.KarQue == "", 3, () => Di_("fondo: " + m.FondoQue));
        }
        if (blo == "cola")
        {
            var o = Orden_(); P("abre el menu", () => true, 1, () => orden("sigue-menu", 0)); P("se ve la cola", () => hl.ColaVista.Count == 6 && Pasan(1), 6, () => { Di_(o() + " de " + hl.ColaDe); Foto(vLis.Handle, "c_1"); }); const float X = 14, Y = 14 + 122 + 34, C = 46; // esquina de la primera fila, dentro de la ventana
            P("lleva la quinta a la segunda", () => Pasan(0.2), 1, () => { Raton(vLis, 0x200, X + 342, Y + C * 4 + 20); Raton(vLis, 0x201, X + 342, Y + C * 4 + 20); }); for (int i = 1; i <= 6; i++) { int q = i; P("  arrastra", () => Pasan(0.05), 1, () => Raton(vLis, 0x200, X + 342, Y + C * (4 - q * 0.5f) + 20)); } P("  a medias", () => Pasan(0.3), 1, () => { Foto(vLis.Handle, "c_2"); Raton(vLis, 0x202, X + 342, Y + C + 20); }); P("queda A E B C D F", () => o() == "A E B C D F", 3, () => { Di_(o() + " | de verdad: " + string.Join(" ", pro.Siguientes().Select(x => x.Titulo.Split(' ')[^1]))); Raton(vLis, 0x200, X + 320, Y + 20); });
            P("quita la primera", () => Pasan(0.3), 1, () => { Foto(vLis.Handle, "c_3"); Pulsa(vLis, X + 306, Y + 20); }); P("queda E B C D F", () => o() == "E B C D F" && pro.Siguientes().Count == 5, 3, () => { Di_(o()); Pulsa(vLis, X + 150, Y + C * 2 + 20); }); P("salta a C", () => pro.Ahora?.Titulo == "Tema C", 4, () => Di_("suena " + pro.Ahora?.Titulo)); P("quedan D F", () => o() == "D F", 4, () => { Di_(o()); pro.Azar = true; }); P("al azar", () => Pasan(1), 2, () => { Foto(vLis.Handle, "c_4"); pro.FijarAzar(); }); P("orden fijado", () => !pro.Azar && Pasan(0.8), 3, () => Di_(o()));
        }
        if (blo == "clip")
        {
            P("letra", () => mus.Letra != null, 6); P("pagina de clips", () => true, 1, () => { panel.Ver(12); vPan.Abrir(); }); P("se ve", () => Pasan(1.5), 3, () => { Foto(vPan.Handle, "l_1"); aj.ClipEscena = int.Parse(Environment.GetEnvironmentVariable("AUREOLA_ESCENA") ?? "-1"); aj.ClipForma = int.Parse(Environment.GetEnvironmentVariable("AUREOLA_FORMA") ?? "0"); }); P("otra vez", () => Pasan(0.6), 2, () => { var p = panel.PedirClip(mus.Actual, mus.Letra); if (Environment.GetEnvironmentVariable("AUREOLA_MUDO") == "1") p.Audio = null; if (Environment.GetEnvironmentVariable("AUREOLA_CORTO") is { } co) p.A = p.De + double.Parse(co, System.Globalization.CultureInfo.InvariantCulture); p.Sal = Path.Combine(dir, "clip.mp4"); if (File.Exists(p.Sal)) File.Delete(p.Sal); ini = sw.Elapsed.TotalSeconds; Di_($"de {p.De:0.0} a {p.A:0.0}, sonido {(p.Audio != null ? "si" : "no")}"); clips.Hacer(p); }); double e0 = 0; P("empieza", () => clips.Va > 0, 15, () => { e0 = sw.Elapsed.TotalSeconds; Foto(vPan.Handle, "l_2"); }); P("acaba", () => !clips.Haciendo, 200, () => { Di_($"{clips.Estado} en {sw.Elapsed.TotalSeconds - e0:0.0} s"); Foto(vPan.Handle, "l_3"); });
        }
        if (blo == "resumen")
        {
            P("abre", () => true, 1, () => { vBib.Abrir(); hb.Ver(7); }); int i = 0; foreach (var (n, x) in new[] { ("semana", 700f), ("mes", 760f), ("ano", 812f), ("siempre", 880f) }) { int q = i++; P(n, () => Pasan(1.2), 3, () => { }); P("  se ve", () => true, 1, () => { Di_(hb.ResumenDice); Foto(vBib.Handle, "r_" + n); if (q < 3) hb.VerResumen(q + 1); }); } P("imagen", () => true, 1, () => { hb.VerResumen(0); Pulsa(vBib, 234 + 120, 620); }); P("guardada", () => hb.ResumenFoto != "", 6, () => { Di_(Path.GetFileName(hb.ResumenFoto)); File.Move(hb.ResumenFoto, Path.Combine(dir, "lamina.png"), true); Foto(vBib.Handle, "r_guardada"); });
        }
        if (blo == "luces")
        {
            P("pagina", () => true, 1, () => { panel.Ver(13); vPan.Abrir(); }); P("apagadas", () => Pasan(1), 2, () => { Foto(vPan.Handle, "z_0"); aj.LucesOn = true; }); P("conectan", () => luces.Aparatos.Count > 0, 12, () => Di_(string.Join(", ", luces.Aparatos.Select(x => $"{x.Nombre} ({x.Clase}, {x.N})")))); foreach (int i in new[] { 0, 1, 2 }) { int q = i; P("modo " + q, () => true, 1, () => aj.LucesModo = q); P("  se ve", () => Pasan(2.5), 4, () => { Di_($"envios {luces.Envios}, vueltas {luces.Vueltas}"); Foto(vPan.Handle, "z_" + (q + 1)); }); } P("para la musica", () => true, 1, () => pro.Seguir(false)); P("vuelven solas", () => Pasan(8), 9, () => { Di_(luces.Estado); pro.Seguir(true); }); P("y otra vez", () => Pasan(1.5), 3, () => { Di_($"envios {luces.Envios}"); aj.LucesOn = false; }); P("apagadas", () => Pasan(0.8), 2, () => Di_($"aparatos {luces.Aparatos.Count}"));
        }
        if (blo == "traduce")
        {
            P("letra", () => mus.Letra != null, 6, () => { aj.TraducirA = Environment.GetEnvironmentVariable("AUREOLA_A") ?? "es"; aj.Traducir = true; aj.Letra = true; panel.Ver(3); vPan.Abrir(); }); string ant = ""; P("traduce", () => { if (trad.Estado != ant) { ant = trad.Estado; if (!ant.Contains('%')) Di_(ant); } return mus.Letra?.Trad != null && trad.Estado is "" or "Esta letra ya está en ese idioma."; }, 110, () => { var l = mus.Letra; for (int i = 0; i < l.Lineas.Count; i++) Di_(l.Lineas[i].S + "  =>  " + l.Trad?[i]); }); P("se ve", () => Pasan(2.5), 4, () => { Foto(v.Letra, "t_letra"); Foto(vPan.Handle, "t_pagina"); aj.Fondo = 4; orden("frente", 0); }); P("en las escenas", () => Pasan(2.5), 4, () => { Foto(v.Telon, "t_escena"); aj.Karaoke = true; }); P("en el karaoke", () => Pasan(4), 6, () => { Foto(v.Telon, "t_karaoke"); aj.Karaoke = false; });
        }
        t.Tick += (_, _) => { double y = sw.Elapsed.TotalSeconds; if (y > vida || pas.Count == 0) { if (y > vida) s.WriteLine("se acabo el tiempo en: " + (pas.Count > 0 ? pas.Peek().Que : "-")); Acaba(); return; } var p = pas.Peek(); if (ini < 0) ini = y; bool ya; try { ya = p.Ya(); } catch (Exception x) { s.WriteLine(p.Que + ": " + x.Message); ya = false; } if (!ya && y - ini < p.Tope) return; pas.Dequeue(); s.WriteLine($"{(ya ? "ok" : "NO")} {p.Que} ({y - ini:0.0} s)"); ini = y; try { p.Hacer(); } catch (Exception x) { s.WriteLine($"   {p.Que}: {x.GetType().Name} {x.Message}"); } }; t.Start();
    }
    public void Dispose() => t.Dispose();
}
