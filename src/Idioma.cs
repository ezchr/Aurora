global using static Aureola.Idioma;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Aureola;

/// Los textos se escriben en espanol en el codigo y se traducen al ensenarlos, con ingles.txt. Di("texto") para uno fijo; Dif($"...{x}...") para uno con huecos.
/// Lo que viene de fuera (titulos, artistas, nombres de listas) no pasa por aqui: una cancion que se llame «Luz» sigue siendo «Luz».
public static class Idioma
{
    static readonly Dictionary<string, string> ingles = Cargar(); public static volatile bool En; public static readonly HashSet<string> Faltan = new(); /* pruebas: lo que se pidio y no esta */ public static int Cuantos => ingles.Count;
    static Dictionary<string, string> Cargar()
    {
        var r = new Dictionary<string, string>(StringComparer.Ordinal); using var s = new StreamReader(typeof(Idioma).Assembly.GetManifestResourceStream("ingles.txt")); while (s.ReadLine() is { } l) { int i = l.IndexOf(" => ", StringComparison.Ordinal); if (i > 0 && l[0] != '#') r[l[..i]] = l[(i + 4)..]; } return r;
    }
    /// "" = el de Windows: espanol si Windows esta en espanol, ingles en los demas.
    public static void Poner(string cual) { En = cual == "en" || cual != "es" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es"; }
    /// Para fechas y horas: la region de Windows si habla el mismo idioma; si no, la de ese idioma.
    public static CultureInfo Cult => CultureInfo.CurrentUICulture is var c && c.TwoLetterISOLanguageName == (En ? "en" : "es") ? c : CultureInfo.GetCultureInfo(En ? "en-US" : "es");
    static string Buscar(string s) { if (ingles.TryGetValue(s, out var r)) return r; lock (Faltan) if (Faltan.Count < 500) Faltan.Add(s); return null; }
    public static string Di(string s) => !En || string.IsNullOrEmpty(s) ? s : Buscar(s) ?? s;
    public static string Dif(FormattableString f) => !En ? f.ToString() : string.Format(CultureInfo.CurrentCulture, Buscar(f.Format) ?? f.Format, f.GetArguments());
}
