using System;
using System.Numerics;

namespace Aureola;

public sealed class AjusteLuz { public int Estilo; public float Grosor = 0.45f, Brillo = 0.75f, Chispas = 0.6f; }

/// La luz del borde. Los estilos son los de la version de Windows; aqui sigue las esquinas redondas del telefono y rodea la camara.
public sealed unsafe class Luz : IDisposable
{
    public static readonly string[] Estilos = { "Marea", "Eco", "Aurora", "Filamento", "Brasas", "Vitral", "Neón", "Focos", "Barras", "Humo", "Fuego", "Tinta", "Cuerdas", "Galaxia", "Respiro", "Cometa", "Relámpago", "Lluvia", "Burbujas", "Luciérnagas", "Pétalos", "Corazones", "Notas", "Confeti", "Estrellas", "Mariposas", "Nieve", "Pirotecnia" };
    readonly Taller ta; uint hist; readonly uint vao; readonly float[] c = new float[44]; int fila; long subidas; double t; public Vector3[] Colores = (Vector3[])Paleta.Propia.Clone(); readonly Vector3[] vistos = (Vector3[])Paleta.Propia.Clone(); public float Presencia = 1; int visto = -1; public Vector3[] Vistos => vistos;
    public Luz(Taller t)
    {
        ta = t; vao = G.Vao(); hist = G.Textura(); G.glBindTexture(G.TEXTURE_2D, hist); G.glTexStorage2D(G.TEXTURE_2D, 1, G.R16F, 128, 256); G.glTexParameteri(G.TEXTURE_2D, G.MIN_FILTER, (int)G.LINEAR); G.glTexParameteri(G.TEXTURE_2D, G.MAG_FILTER, (int)G.LINEAR); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_S, (int)G.CLAMP); G.glTexParameteri(G.TEXTURE_2D, G.WRAP_T, (int)G.REPEAT); var cero = new Half[128 * 256]; G.glPixelStorei(G.UNPACK_ALIGNMENT, 2); fixed (Half* p = cero) G.glTexSubImage2D(G.TEXTURE_2D, 0, 0, 0, 128, 256, G.RED, G.HALF_FLOAT, (nint)p); G.glPixelStorei(G.UNPACK_ALIGNMENT, 4);
    }
    /// Prepara un estilo en segundo plano. Devuelve su programa, o 0 si aun se esta haciendo.
    public uint Preparar(int e) => ta.Dame("luz" + e, () => G.Cabeza + $"#define ESTILO {e}\n" + G.Lee("luz_cab.glsl") + G.Lee("luces.glsl").Replace("//BORDE", G.Lee("luz_borde.glsl")) + G.Lee("luz_main.glsl"));

    /// Avanza el tiempo y apunta en la historia lo que se ha oido. Una vez por cuadro.
    public void Avanzar(Oido o, double dt)
    {
        t += dt; long hay = o.AlDia(); if (hay > subidas) { subidas = Math.Max(subidas, hay - 255); G.glBindTexture(G.TEXTURE_2D, hist); G.glPixelStorei(G.UNPACK_ALIGNMENT, 2); lock (o.Historia) fixed (Half* p = o.Historia) for (; subidas < hay; subidas++) { int f = (int)(subidas % 256); G.glTexSubImage2D(G.TEXTURE_2D, 0, 0, f, 128, 1, G.RED, G.HALF_FLOAT, (nint)(p + f * 128)); } fila = (int)((hay - 1) % 256); G.glPixelStorei(G.UNPACK_ALIGNMENT, 4); }
        float k = (float)(1 - Math.Exp(-dt / 0.35)); for (int i = 0; i < 5; i++) vistos[i] = Vector3.Lerp(vistos[i], Colores[i], k); // los colores cambian de cancion fundiendose
    }
    public void Fijar(Vector3[] v) { Colores = v; v.CopyTo(vistos, 0); }
    public static float Alcance(AjusteLuz a, float esc) => MathF.Min(290, 70 + 300 * a.Grosor) * esc;

    /// W, H: la pantalla entera donde va la luz. esq: radio de las esquinas (0 = rectas). cam: hueco de la camara, centro y medio tamano; Z = 0, no hay.
    public void Pintar(int W, int H, int ox, int oy, float esc, float esq, Vector4 cam, AjusteLuz a, Oido o, float presencia, int estilo = -1)
    {
        presencia *= Presencia; if (presencia < 0.003f) return; int es = estilo >= 0 ? estilo : a.Estilo; uint p = Preparar(es); if (p == 0) { if (visto < 0 || estilo >= 0 || (p = Preparar(visto)) == 0) return; } else if (estilo < 0) visto = es; // mientras se prepara el nuevo, sigue el de antes
        float al = Alcance(a, esc); c[0] = W; c[1] = H; c[2] = (float)(t % 3600); c[3] = presencia; c[4] = (18 + 105 * a.Grosor) * esc; c[5] = 0.35f + 1.5f * a.Brillo; c[6] = o.Bombo; c[7] = o.Platos; c[8] = o.Nivel; c[9] = fila; c[10] = 2.1f * esc; c[11] = a.Chispas; c[12] = esc; float R = Math.Min(Math.Max(esq, al * 1.06f), Math.Min(W, H) * 0.48f), q0 = Math.Min(0.2929f * Math.Min(esq, R) / R, 0.2929f); c[13] = R; c[14] = q0 < 0.03f ? 9 : Math.Clamp(-1 / MathF.Log2(1 - q0), 2, 9); c[15] = al; for (int i = 0; i < 5; i++) { c[16 + i * 4] = vistos[i].X; c[17 + i * 4] = vistos[i].Y; c[18 + i * 4] = vistos[i].Z; } c[36] = cam.X; c[37] = cam.Y; c[38] = cam.Z; c[39] = cam.W;
        G.glUseProgram(p); fixed (float* q = c) G.glUniform4fv(Un(p, "C"), 11, q); G.glUniform2f(Un(p, "ori"), ox, oy); G.glUniform1i(Un(p, "H"), 0); G.glActiveTexture(G.TEXTURE0); G.glBindTexture(G.TEXTURE_2D, hist); G.glViewport(ox, oy, W, H); G.glEnable(G.BLEND); G.glBlendFunc(G.ONE, G.ONE_MINUS_SRC_ALPHA); G.glBindVertexArray(vao); G.glEnable(G.SCISSOR_TEST);
        int g = (int)MathF.Ceiling(al) + 1, arr = g, ab = g, iz = g, de = g; if (cam.Z > 0) { float dA = cam.Y, dB = H - cam.Y, dI = cam.X, dD = W - cam.X, m = Math.Min(Math.Min(dA, dB), Math.Min(dI, dD)); if (m == dA) arr = Math.Max(g, (int)(dA + cam.W + al) + 1); else if (m == dB) ab = Math.Max(g, (int)(dB + cam.W + al) + 1); else if (m == dI) iz = Math.Max(g, (int)(dI + cam.Z + al) + 1); else de = Math.Max(g, (int)(dD + cam.Z + al) + 1); } arr = Math.Min(arr, H / 2); ab = Math.Min(ab, H / 2); iz = Math.Min(iz, W / 2); de = Math.Min(de, W / 2); void Tira(int x, int y, int w, int h) { if (w <= 0 || h <= 0) return; G.glScissor(ox + x, oy + y, w, h); G.glDrawArrays(G.TRIANGLES, 0, 3); } // solo las tiras del borde: el centro no se toca
        Tira(0, 0, W, ab); Tira(0, H - arr, W, arr); Tira(0, ab, iz, H - ab - arr); Tira(W - de, ab, de, H - ab - arr); G.glDisable(G.SCISSOR_TEST); G.glBindVertexArray(0);
    }
    readonly System.Collections.Generic.Dictionary<(uint, string), int> unis = new(); int Un(uint p, string s) => unis.TryGetValue((p, s), out int l) ? l : unis[(p, s)] = G.glGetUniformLocation(p, s);
    public void Dispose() { G.Quita(ref hist); G.QuitaVao(vao); }
}
