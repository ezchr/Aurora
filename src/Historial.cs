using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Aureola;

/// Cuanto se escucha cada cancion cada dia. Con eso se hace el resumen. Todo queda en datos\historial.json; no sale de la PC.
public sealed class Historial : IDisposable
{
    public sealed class Cosa { public string T { get; set; } = ""; public string A { get; set; } = ""; public string F { get; set; } = ""; }
    /// D: dia -> cancion -> { segundos, veces }. H: dia -> segundos en cada una de las 24 horas.
    internal sealed class Todo { public Dictionary<string, Cosa> C { get; set; } = new(); public Dictionary<string, Dictionary<string, float[]>> D { get; set; } = new(); public Dictionary<string, float[]> H { get; set; } = new(); }
    static string Ruta => Path.Combine(Ajustes.Carpeta, "historial.json"); static string Dia(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); readonly object k = new(); Todo t = new(); readonly Timer guarda; bool sucio; string clave = ""; double cuenta; public volatile int Version;

    public Historial()
    {
        bool nuevo = false; try { t = JsonSerializer.Deserialize(File.ReadAllText(Ruta), Hecho.Default.HistorialTodo) ?? new(); } catch (IOException) { nuevo = !File.Exists(Ruta); } catch (JsonException e) { Diario.Apuntar("historial", e); try { File.Copy(Ruta, Ruta + ".danada", true); } catch (IOException) { } }
        if (nuevo) Traer(); guarda = new Timer(_ => Guardar(), null, 45000, 45000);
    }
    /// La primera vez se aprovecha lo que ya se sabia: que sono y a que hora. Lo que duro se saca de cuando empezo la siguiente.
    void Traer()
    {
        try
        {
            var v = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(Ajustes.Carpeta, "seguidas.json")), Hecho.Default.ListVez) ?? new(); v = v.Where(x => x.T != "" && x.A != "").OrderBy(x => x.Cuando).ToList();
            for (int i = 0; i < v.Count; i++) { double s = i + 1 < v.Count ? (v[i + 1].Cuando - v[i].Cuando).TotalSeconds : 150; if (s > 420) s = 180; if (s >= 20) Sumar(v[i].T, v[i].A, v[i].Foto, v[i].Cuando, Math.Min(s, 300), 1); } sucio = v.Count > 0; if (sucio) Diario.Apuntar($"historial: empieza con {v.Count} canciones que ya se sabían");
        }
        catch (IOException) { } catch (JsonException) { }
    }
    void Sumar(string ti, string ar, string fo, DateTime en, double seg, int veces)
    {
        string c = Clip.Llano(ar + "\n" + ti); if (c == "") c = ar + "\n" + ti; string dia = Dia(en); if (!t.C.TryGetValue(c, out var x)) t.C[c] = x = new Cosa { T = ti, A = ar }; if (!string.IsNullOrEmpty(fo)) x.F = fo;
        if (!t.D.TryGetValue(dia, out var d)) t.D[dia] = d = new(); if (!d.TryGetValue(c, out var n)) d[c] = n = new float[2]; n[0] += (float)seg; n[1] += veces; if (!t.H.TryGetValue(dia, out var h) || h.Length != 24) t.H[dia] = h = new float[24]; h[en.Hour] += (float)seg;
    }
    /// Una vez por segundo, con lo que suena.
    public void Oir(Cancion c, double dt)
    {
        if (c == null || !c.Sonando || c.Artista == "" || c.ArtistaDeducido) return; dt = Math.Clamp(dt, 0, 5); lock (k) { int veces = 0; if (clave != c.Clave) { clave = c.Clave; cuenta = 0; } if (cuenta >= 0 && (cuenta += dt) >= 20) { cuenta = -1; veces = 1; } Sumar(c.Titulo, c.Artista, c.Foto ?? "", DateTime.Now, dt, veces); sucio = true; if (veces > 0) Version++; }
    }

    public sealed record Puesto(string Titulo, string Artista, string Foto, double Seg, int Veces);
    public sealed class Resumen { public DateTime De, A; public double Seg; public int Canciones, Artistas, Veces, Dias; public List<Puesto> Top = new(), Quien = new(); public List<(string Eti, double Seg)> Barras = new(); public int Hora = -1; public DateTime Primero; }
    static readonly System.Text.RegularExpressions.Regex Junta = new(@"\s*(?:,|;|&|\bfeat\.?|\bft\.?|\sx\s)\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    /// 0 siete dias, 1 treinta dias, 2 este ano, 3 todo.
    public Resumen Hacer(int cual, DateTime? hoy_ = null)
    {
        var hoy = (hoy_ ?? DateTime.Now).Date; var r = new Resumen { A = hoy }; lock (k)
        {
            var dias = t.D.Keys.Select(x => DateTime.TryParseExact(x, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : hoy).OrderBy(x => x).ToList(); r.Primero = dias.Count > 0 ? dias[0] : hoy; r.De = cual switch { 0 => hoy.AddDays(-6), 1 => hoy.AddDays(-29), 2 => new DateTime(hoy.Year, 1, 1), _ => r.Primero };
            var can = new Dictionary<string, (double S, int V)>(); var art = new Dictionary<string, (string N, double S, int V, string F, double Fs)>(); var horas = new double[24]; foreach (var d in dias.Where(x => x >= r.De && x <= hoy))
            {
                r.Dias++; foreach (var (c, n) in t.D[Dia(d)]) { var y = can.GetValueOrDefault(c); can[c] = (y.S + n[0], y.V + (int)n[1]); r.Seg += n[0]; r.Veces += (int)n[1]; } if (t.H.TryGetValue(Dia(d), out var h)) for (int i = 0; i < 24 && i < h.Length; i++) horas[i] += h[i];
            }
            foreach (var (c, y) in can) { var x = t.C.GetValueOrDefault(c) ?? new(); foreach (var a in Junta.Split(x.A).Select(z => z.Trim()).Where(z => z != "").Distinct(StringComparer.OrdinalIgnoreCase)) { string ka = Clip.Llano(a) is { Length: > 0 } l ? l : a; var z = art.GetValueOrDefault(ka); art[ka] = (z.N ?? a, z.S + y.S, z.V + y.V, y.S > z.Fs && x.F != "" ? x.F : z.F ?? "", Math.Max(z.Fs, y.S)); } }
            r.Canciones = can.Count(x => x.Value.V > 0); r.Artistas = art.Count(x => x.Value.V > 0); r.Top = can.Where(x => x.Value.V > 0).OrderByDescending(x => x.Value.V).ThenByDescending(x => x.Value.S).Take(10).Select(x => { var c = t.C.GetValueOrDefault(x.Key) ?? new(); return new Puesto(c.T, c.A, c.F, x.Value.S, x.Value.V); }).ToList(); r.Quien = art.Values.Where(x => x.V > 0).OrderByDescending(x => x.S).Take(10).Select(x => new Puesto(x.N, "", x.F, x.S, x.V)).ToList(); if (horas.Max() > 0) r.Hora = Array.IndexOf(horas, horas.Max());
            double Suma(DateTime a, DateTime b) { double s = 0; for (var d = a; d <= b; d = d.AddDays(1)) if (t.H.TryGetValue(Dia(d), out var h)) s += h.Sum(); return s; } var cu = Cult; string Corto(string s) => s.TrimEnd('.') is var q && q.Length > 0 ? char.ToUpper(q[0], cu) + q[1..Math.Min(3, q.Length)] : q;
            if (cual == 0) for (int i = 0; i < 7; i++) { var d = r.De.AddDays(i); r.Barras.Add((Corto(cu.DateTimeFormat.GetAbbreviatedDayName(d.DayOfWeek)), Suma(d, d))); }
            else if (cual == 1) for (int i = 0; i < 30; i++) { var d = r.De.AddDays(i); r.Barras.Add((i % 7 == 1 ? d.Day.ToString() : "", Suma(d, d))); }
            else { var m0 = new DateTime(cual == 2 ? hoy.Year : r.Primero.Year, cual == 2 ? 1 : r.Primero.Month, 1); if ((hoy.Year - m0.Year) * 12 + hoy.Month - m0.Month > 11) m0 = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-11); int nm = cual == 2 ? 12 : Math.Max(6, (hoy.Year - m0.Year) * 12 + hoy.Month - m0.Month + 1); if (cual == 3 && nm == 6) m0 = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-5); for (int i = 0; i < nm; i++) { var d = m0.AddMonths(i); r.Barras.Add((Corto(cu.DateTimeFormat.GetAbbreviatedMonthName(d.Month)), Suma(d, d.AddMonths(1).AddDays(-1)))); } }
        }
        return r;
    }
    public void Guardar() { string s; lock (k) { if (!sucio) return; sucio = false; s = JsonSerializer.Serialize(t, Hecho.Default.HistorialTodo); } try { Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllText(Ruta + ".nueva", s); File.Move(Ruta + ".nueva", Ruta, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Diario.Apuntar("historial", e); sucio = true; } }
    public void Dispose() { guarda.Dispose(); Guardar(); }
}
