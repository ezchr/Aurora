using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Aureola;

/// «Tu resumen»: lo mas escuchado de la semana, el mes, el ano o siempre, y una imagen para compartir.
public sealed partial class HojaBiblioteca
{
    public Historial Historia; int resCual = 0, resVer = -1; Historial.Resumen res_; DateTime resEn; bool resPide; string resAviso = ""; double resAvisoEn = -99; public string ResumenDice => res_ == null ? "" : $"{res_.Seg / 60:0} min, {res_.Canciones} canciones, {res_.Artistas} artistas, primera «{res_.Top.FirstOrDefault()?.Titulo}», barras {res_.Barras.Count}"; public string ResumenFoto = ""; public void VerResumen(int c) { resCual = c; resVer = -1; }
    static string Rato(double s) { int m = (int)Math.Round(s / 60); return m < 60 ? Dif($"{m} min") : m % 60 == 0 || m >= 6000 ? Dif($"{m / 60:#,0} h") : Dif($"{m / 60} h {m % 60} min"); } static string Veces(int n) => n == 1 ? Di("1 vez") : Dif($"{n} veces");
    public static string Cuando(int cual, Historial.Resumen r) { var cu = Cult; string f = En ? "MMMM d" : "d 'de' MMMM"; bool un = r.De.Month == r.A.Month; return cual switch { 0 or 1 => En ? r.De.ToString(f, cu) + (un ? "–" + r.A.Day : " – " + r.A.ToString(f, cu)) : "Del " + (un ? r.De.Day.ToString() : r.De.ToString(f, cu)) + " al " + r.A.ToString(f, cu), 2 => r.A.Year.ToString(), _ => Dif($"Desde el {r.Primero.ToString(f + (En ? ", yyyy" : " 'de' yyyy"), cu)}") }; }

    void PResumen(Momento m)
    {
        const float X = 234, W = 682; d.Texto(Di("Tu resumen"), X, 24, 300, 32, 21, 650, 0, B); string[] n = { "Semana", "Mes", "Año", "Siempre" }; float px = X + W; for (int i = 3; i >= 0; i--) { float w = d.Ancho(Di(n[i]), 13, 650) + 30; px -= w; if (Pastilla(Di(n[i]), px, 26, w, resCual == i)) { resCual = i; resVer = -1; } px -= 6; }
        if (Historia == null) return; if (resVer != Historia.Version || (DateTime.UtcNow - resEn).TotalSeconds > 20) { resVer = Historia.Version; resEn = DateTime.UtcNow; res_ = Historia.Hacer(resCual); } var r = res_; if (r.Veces == 0) { d.Texto(Di("Todavía no hay nada que contar. Escucha música y esto se va llenando solo."), X, 84, W, 26, 14.5f, 450, 0, B, 0.65f); return; }
        d.Texto(Cuando(resCual, r), X, 56, 400, 20, 13, 450, 0, B, 0.6f); (string, string)[] nu = { (Rato(r.Seg), Di("de música")), ($"{r.Canciones:#,0}", Di(r.Canciones == 1 ? "canción" : "canciones distintas")), ($"{r.Artistas:#,0}", Di(r.Artistas == 1 ? "artista" : "artistas")), (r.Hora < 0 ? "–" : HoraDe(r.Hora), Di("tu hora de más música")) }; for (int i = 0; i < 4; i++) { float x = X + i * (W + 10) / 4; d.Caja(x, 90, W / 4 - 7.5f, 72, 13, B, 0.05f); d.Texto(nu[i].Item1, x + 14, 97, W / 4 - 34, 34, 23, 700, 0, B); d.Texto(nu[i].Item2, x + 14, 132, W / 4 - 30, 20, 12, 450, 0, B, 0.6f); }
        Barras(r, X, 176, W, 104); float y = 312, cw = (W - 26) / 2; d.Texto(Di("Canciones"), X, y - 6, cw, 26, 14, 650, 0, B, 0.85f); d.Texto(Di("Artistas"), X + cw + 26, y - 6, cw, 26, 14, 650, 0, B, 0.85f); y += 26; for (int i = 0; i < 5; i++) { if (i < r.Top.Count) Puesto_(r.Top[i], i, X, y + i * 50, cw, true); if (i < r.Quien.Count) Puesto_(r.Quien[i], i, X + cw + 26, y + i * 50, cw, false); }
        if (Pastilla(Di("Guardar imagen para compartir"), X, 602, 240, true, 36)) resPide = true; if (Pastilla(Di("Abrir la carpeta"), X + 250, 602, 140, false, 36)) Abrir(Clipes.Carpeta); if (reloj - resAvisoEn < 8) d.Texto(resAviso, X + 402, 602, W - 402, 36, 12.5f, 500, 0, tono); if (resPide) { resPide = false; Guardar(m, r); }
    }
    static string HoraDe(int h) => En ? $"{(h + 11) % 12 + 1} {(h < 12 ? "AM" : "PM")}" : $"{h}:00";
    void Puesto_(Historial.Puesto p, int i, float x, float y, float w, bool cancion)
    {
        bool en = Dentro(x - 6, y, w + 12, 46); if (en) d.Caja(x - 6, y, w + 12, 46, 9, B, 0.05f); d.Texto((i + 1).ToString(), x, y, 18, 46, 15, 700, 1, B, 0.5f); Foto(p.Foto, x + 26, y + 3, 40, cancion ? 7 : 20); d.Texto(p.Titulo, x + 78, y + 3, w - 160, 22, 14, 600, 0, B); d.Texto(cancion ? p.Artista : Veces(p.Veces), x + 78, y + 23, w - 160, 18, 12, 400, 0, B, 0.6f); d.Texto(cancion ? Veces(p.Veces) : Rato(p.Seg), x + w - 84, y, 80, 46, 12.5f, 500, 2, B, 0.7f); if (en && Clic && cancion) { yt.TocarPista(new Pista { Id = "oida:" + Clip.Llano(p.Artista + "\n" + p.Titulo), Titulo = p.Titulo, Artista = p.Artista, Foto = p.Foto }); Clic = false; }
    }
    /// Cuanto se escucho en cada dia o mes. Una sola serie: un color, sin leyenda. Al pasar el raton sale el dato.
    void Barras(Historial.Resumen r, float x, float y, float w, float h)
    {
        int n = r.Barras.Count; double max = r.Barras.Max(b => b.Seg); if (max <= 0) return; float paso = w / n, an = Math.Min(26, paso * 0.56f), ba = y + h; Color co = Escritorio.Mezcla(tono, Color.White, 0.18f); d.Caja(x, ba, w, 1, 0, B, 0.16f); int enc = Raton.Y > y - 6 && Raton.Y < ba + 24 && Raton.X >= x && Raton.X < x + w ? (int)((Raton.X - x) / paso) : -1, top = r.Barras.FindIndex(b => b.Seg == max); for (int i = 0; i < n; i++) Barra(d, x + paso * (i + 0.5f), ba, an, (float)(r.Barras[i].Seg / max) * (h - 22), co, enc < 0 || enc == i ? 1 : 0.45f);
        for (int i = 0; i < n; i++) if (r.Barras[i].Eti != "") d.Texto(r.Barras[i].Eti, x + paso * (i + 0.5f) - 30, ba + 5, 60, 18, 11.5f, 450, 1, B, 0.6f); int di = enc >= 0 ? enc : top; float hx = x + paso * (di + 0.5f), hy = ba - (float)(r.Barras[di].Seg / max) * (h - 22) - 21; string tx = Rato(r.Barras[di].Seg); if (n == 30 && enc >= 0) tx = r.De.AddDays(di).ToString(En ? "MMM d" : "d MMM", Cult) + "  ·  " + tx; float tw = d.Ancho(tx, 12, 600); d.Texto(tx, Math.Clamp(hx - tw / 2 - 4, x, x + w - tw - 8), hy, tw + 8, 18, 12, 600, 1, B, 0.9f);
    }
    /// Una barra: pegada abajo y con la punta redonda.
    static void Barra(Dibujo d, float cx, float ba, float an, float al, Color co, float a) { if (al < 1) { if (al > 0) d.Caja(cx - an / 2, ba - 2, an, 2, 0, co, a); return; } float r = Math.Min(Math.Min(an / 2, al), an > 40 ? 10 : 4); d.Dc.PushAxisAlignedClip(new Vortice.RawRectF(cx - an / 2 - 1, ba - al - 1, cx + an / 2 + 1, ba), AntialiasMode.Aliased); d.Caja(cx - an / 2, ba - al, an, al + r + 1, r, co, a); d.Dc.PopAxisAlignedClip(); }

    /// La imagen para compartir, de 1080 x 1920: una historia de Instagram o un estado.
    unsafe void Guardar(Momento m, Historial.Resumen r)
    {
        const int W = 1080, H = 1920; var de = m.Luz.Dev; using var t = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget)); using var c = de.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); using var s = t.QueryInterface<IDXGISurface>(); using var des = d.Destino(s); d.Acabar(); try
        {
            var fo = new Dictionary<string, ID2D1Bitmap1>(); ID2D1Bitmap1 Cara_(string f) { if (string.IsNullOrEmpty(f)) return null; if (fo.TryGetValue(f, out var b)) return b; using var i = Biblioteca.Portada(f, 480).GetAwaiter().GetResult(); return fo[f] = i == null ? null : d.Subir(i); } var caras = r.Top.Take(5).Concat(r.Quien.Take(5)).Select(p => p.Foto).Distinct().ToDictionary(f => f ?? "", f => Cara_(f)); var pal = m.Pal; if (r.Top.Count > 0 && Biblioteca.Portada(r.Top[0].Foto, 200).GetAwaiter().GetResult() is { } po) using (po) pal = Paleta.De(po);
            d.Empezar(des, 1); Lamina(d, r, Cuando(resCual, r), Di(new[] { "Mi semana en música", "Mi mes en música", "Mi año en música", "Mi música" }[resCual]), pal, f => caras.GetValueOrDefault(f ?? "")); d.Acabar(); foreach (var b in fo.Values) b?.Dispose();
            m.Luz.Ctx.CopyResource(c, t); var q = m.Luz.Ctx.Map(c, 0, MapMode.Read); string sal = Clipes.Nombre(null, "Aureola " + r.A.ToString("yyyy-MM-dd"), ".png"); using (var bm = new Bitmap(W, H, (int)q.RowPitch, System.Drawing.Imaging.PixelFormat.Format32bppRgb, q.DataPointer)) bm.Save(sal, System.Drawing.Imaging.ImageFormat.Png); m.Luz.Ctx.Unmap(c, 0); ResumenFoto = sal; resAviso = Dif($"Guardada: {Path.GetFileName(sal)}");
        }
        catch (Exception e) when (e is IOException or System.Runtime.InteropServices.ExternalException or UnauthorizedAccessException) { Diario.Apuntar("imagen del resumen", e); resAviso = Di("No se pudo guardar la imagen."); }
        resAvisoEn = reloj; d.Empezar(m.Destino, m.Esc, false);
    }
    public static void Lamina(Dibujo d, Historial.Resumen r, string cuando, string titulo, Vector3[] pal, Func<string, ID2D1Bitmap1> foto)
    {
        const float W = 1080, H = 1920, M = 84; Color B = Color.White; Color T(Vector3 l, float luz, float cr) { float k = MathF.Sqrt(l.Y * l.Y + l.Z * l.Z); float q = k < 0.01f ? 0 : Math.Min(cr / k, 1.6f); return Paleta.Rgb(new(luz, l.Y * q, l.Z * q)); } var a = T(pal[0], 0.30f, 0.11f); var b = T(pal[2], 0.20f, 0.09f); var z = T(pal[4], 0.13f, 0.05f); Color co = T(pal[1], 0.82f, 0.13f);
        for (int i = 0; i < 480; i++) { float q = i / 479f; var c = q < 0.5f ? Escritorio.Mezcla(a, b, q * 2) : Escritorio.Mezcla(b, z, q * 2 - 1); d.Dc.FillRectangle(new Vortice.RawRectF(0, i * 4, W, i * 4 + 4), d.Tinta(c)); } if (foto(r.Top.FirstOrDefault()?.Foto) is { } f0) { using var h0 = d.Dc.CreateBitmapBrush(f0); d.Caja(W - M - 300 - 6, 118, 312, 322, 40, Color.Black, 0.25f); d.Foto(f0, W - M - 300, 112, 300, 300, 34); }
        d.Texto(titulo.Contains(' ') ? titulo[..titulo.LastIndexOf(' ')] : titulo, M, 128, 620, 84, 60, 800, 0, B); if (titulo.Contains(' ')) d.Texto(titulo[(titulo.LastIndexOf(' ') + 1)..], M, 202, 620, 84, 60, 800, 0, B); d.Texto(cuando, M, 296, 600, 44, 28, 500, 0, B, 0.72f); d.Texto(Rato(r.Seg), M, 470, W - 2 * M, 150, 124, 800, 0, co); d.Texto(Dif($"{r.Canciones:#,0} canciones y {r.Artistas:#,0} artistas"), M, 616, W - 2 * M, 50, 34, 550, 0, B, 0.85f);
        int n = r.Barras.Count; double max = Math.Max(1, r.Barras.Max(x => x.Seg)); float bx = M, bw = W - 2 * M, paso = bw / n, an = Math.Min(64, paso * 0.56f), ba = 880; d.Caja(bx, ba, bw, 2, 0, B, 0.25f); for (int i = 0; i < n; i++) { Barra(d, bx + paso * (i + 0.5f), ba, an, (float)(r.Barras[i].Seg / max) * 150, co, 1); if (r.Barras[i].Eti != "") d.Texto(r.Barras[i].Eti, bx + paso * (i + 0.5f) - 50, ba + 12, 100, 34, 23, 550, 1, B, 0.7f); }
        void Lista_(string ti, List<Historial.Puesto> l, float y, bool can) { d.Texto(ti, M, y, 600, 50, 34, 750, 0, B); y += 62; for (int i = 0; i < Math.Min(can ? 5 : 3, l.Count); i++, y += 94) { var p = l[i]; d.Texto((i + 1).ToString(), M - 6, y, 40, 76, 32, 750, 1, B, 0.55f); if (foto(p.Foto) is { } f) d.Foto(f, M + 52, y, 76, 76, can ? 14 : 38); else d.Caja(M + 52, y, 76, 76, can ? 14 : 38, B, 0.12f); d.Texto(p.Titulo, M + 156, y + 1, 560, 42, 32, 700, 0, B); d.Texto(can ? p.Artista : Veces(p.Veces), M + 156, y + 40, 560, 34, 24, 500, 0, B, 0.7f); d.Texto(can ? Veces(p.Veces) : Rato(p.Seg), W - M - 230, y, 230, 76, 27, 600, 2, B, 0.85f); } }
        Lista_(Di("Lo que más escuché"), r.Top, 972, true); Lista_(Di("Mis artistas"), r.Quien, 1524, false); 
    }
}
