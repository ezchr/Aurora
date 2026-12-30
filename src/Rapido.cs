using System;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace Aureola;

/// El menu que sale del boton de los mandos, en el reproductor: karaoke, efectos y traduccion a un clic, sin entrar en los ajustes.
public sealed class HojaRapida : Hoja
{
    const float W = 324; public override string Titulo => Di("Aureola · Sonido"); public override int An => (int)(W + Mg * 2); public override int Al => (int)(540 + Mg * 2); public override bool Menu => true; readonly Ajustes aj; public Motor Mo; float kar, alto = 440; double guardar = -1; string antes;
    /// Los que mas cambian la cancion van primero; estan todos en los ajustes.
    static readonly string[] Suyos = { "Tal cual", "Graves hondos", "Voz clara", "Concierto", "Audio 8D", "Lo-fi", "Radio antigua", "Fiesta al lado", "Tono agudo", "Tono grave", "Catedral", "De noche" }; static readonly (string N, Sonidos S)[] Fx = Suyos.Select(n => Sonidos.Ajustados.First(x => x.Nombre == n)).ToArray();
    public HojaRapida(Ajustes a) { aj = a; } public override float Alto => alto; string Todo() => $"{aj.Karaoke}{aj.KarVoz}{aj.SonidoOn}{aj.Traducir}{System.Text.Json.JsonSerializer.Serialize(aj.Sonido)}";
    public static bool Igual(Sonidos a, Sonidos b) => a.Eq.AsSpan().SequenceEqual(b.Eq) && a.Graves == b.Graves && a.Sala == b.Sala && a.Tono == b.Tono && a.Ancho == b.Ancho && a.Gira == b.Gira && a.SinVoz == b.SinVoz && a.Pared == b.Pared && a.Radio == b.Radio && a.Lofi == b.Lofi && a.Eco == b.Eco && a.Nocturno == b.Nocturno;

    public override void Pintar(Momento m)
    {
        Antes(m); antes ??= Todo(); while (Teclas.TryDequeue(out char ch)) if (ch == 27) cierra = true; kar += ((aj.Karaoke ? 1 : 0) - kar) * (float)(1 - Math.Exp(-m.Dt * 14)); if (!Hueco(m, 38)) { Despues(); return; } if (cierra || abre < 0.6f) Clic = false; bool sin = m.C is { SinExtras: true };
        d.Texto(Di("Sonido"), 20, 5, W - 40, 26, 13, 650, 0, B, 0.6f); float y = 40; float hk = 54 + 78 * kar; d.Caja(10, y, W - 20, hk, Esq(14, hk), B, aj.Karaoke ? 0.12f : 0.06f); // karaoke
        d.Caja(27, y + 13, 9, 17, 4.5f, aj.Karaoke ? tono : B, aj.Karaoke ? 1 : 0.8f); d.Arco(31.5f, y + 24, 9, 0.2f, MathF.PI - 0.2f, aj.Karaoke ? tono : B, aj.Karaoke ? 1 : 0.8f, 1.8f); d.Caja(30.6f, y + 33, 1.8f, 6, 0.9f, aj.Karaoke ? tono : B, 0.9f);
        d.Texto("Karaoke", 52, y + 7, 180, 22, 15, 650, 0, B); d.Texto(sin ? Di("Spotify Premium no lo permite") : aj.Karaoke ? Mo?.KarQue is { Length: > 0 } q ? q : Di("Preparando…") : Di("Quita la voz y canta tú"), 52, y + 28, W - 130, 18, 12, 450, 0, aj.Karaoke && !sin ? tono : B, aj.Karaoke && !sin ? 1 : 0.6f); aj.Karaoke = Interruptor(W - 66, y + 16, aj.Karaoke);
        if (kar > 0.55f) { float a = (kar - 0.55f) / 0.45f; aj.KarVoz = Desliza(Di("Voz"), 26, y + 58, W - 52, aj.KarVoz, 54, $"{aj.KarVoz * 100:0}%"); if (Pastilla(Di("Cantar a pantalla completa"), 26, y + 92, W - 52, true, 30)) { Pide = "cantar"; cierra = true; } }
        y += hk + 12; d.Texto(Di("Efectos"), 20, y, 160, 24, 14, 650, 0, B, 0.92f); bool efe = aj.SonidoOn && !aj.Sonido.Plano; if (efe && Mo?.EfectoQue is { Length: > 0 } eq) d.Texto(eq, 90, y, W - 180, 24, 11, 450, 2, B, 0.5f); bool on2 = Interruptor(W - 66, y + 1, aj.SonidoOn); if (on2 != aj.SonidoOn) { aj.SonidoOn = on2; if (on2 && aj.Sonido.Plano) aj.Sonido = Fx[1].S.Copia(); } y += 32;
        float x = 14; foreach (var (n0, p) in Fx) { string n = Di(n0); float w = d.Ancho(n, 13, 650) + 24; if (x + w > W - 12) { x = 14; y += 34; } bool si = p.Plano ? !efe : aj.SonidoOn && Igual(p, aj.Sonido); if (Pastilla(n, x, y, w, si, 28)) { aj.Sonido = p.Copia(); aj.SonidoOn = !p.Plano; Clic = false; } x += w + 6; } y += 42;
        d.Caja(18, y, W - 36, 1, 0, B, 0.12f); y += 8; aj.Traducir = Fila(Di("Traducir la letra"), null, 20, y, W - 44, aj.Traducir); y += 38;
        float mw = (W - 34) / 2; if (Pastilla(Di("Hacer un clip"), 14, y, mw, false, 32)) { Pide = "ver:12"; cierra = true; } if (Pastilla(Di("Estilos"), 20 + mw, y, mw, false, 32)) { Pide = "ver:14"; cierra = true; } y += 38; bool mas = Dentro(6, y, W - 12, 34); if (mas) d.Caja(10, y + 1, W - 20, 32, Esq(11, 32), B, 0.08f); d.Texto(Di("Todos los ajustes"), 22, y, W - 44, 34, 13, 600, 0, B, 0.75f); if (mas && Clic) { Pide = "ver:-1"; cierra = true; } y += 40; alto = y;
        Tapa(); Despues(); string ya = Todo(); if (ya != antes) { antes = ya; guardar = 0.4; } if (guardar > 0 && (guardar -= m.Dt) <= 0) aj.Guardar();
    }
    /// El centro de cada control, para los ensayos.
    public (float X, float Y) Donde(string que) => que switch { "karaoke" => (W - 45, 67), "efectos" => (W - 45, 118 + 78 * kar + 1), _ => (22, alto - 23) };
}
