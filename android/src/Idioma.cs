global using static Aureola.Idioma;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Aureola;

/// Los textos se escriben en espanol en el codigo y se traducen al ensenarlos, con ingles.txt, igual que en Windows. Lo que viene de fuera (titulos, artistas) no pasa por aqui.
public static class Idioma
{
    static readonly Dictionary<string, string> ingles = Cargar(); public static volatile bool En; public static readonly HashSet<string> Faltan = new();
    static Dictionary<string, string> Cargar() { var r = new Dictionary<string, string>(StringComparer.Ordinal); using var s = new StreamReader(typeof(Idioma).Assembly.GetManifestResourceStream("ingles.txt")!); while (s.ReadLine() is { } l) { int i = l.IndexOf(" => ", StringComparison.Ordinal); if (i > 0 && l[0] != '#') r[l[..i]] = l[(i + 4)..]; } return r; }
    /// Espanol si el telefono esta en espanol; ingles en los demas.
    public static void Mirar() { string l = Java.Util.Locale.Default!.Language!; En = l != "es"; try { Cult = CultureInfo.GetCultureInfo(Java.Util.Locale.Default.ToLanguageTag()); if (Cult.TwoLetterISOLanguageName != (En ? "en" : "es")) Cult = CultureInfo.GetCultureInfo(En ? "en-US" : "es-MX"); } catch (CultureNotFoundException) { Cult = CultureInfo.GetCultureInfo(En ? "en-US" : "es-MX"); } }
    public static CultureInfo Cult { get; private set; } = CultureInfo.InvariantCulture;
    public static string Di(string s) { if (!En || s == "") return s; if (ingles.TryGetValue(s, out var r)) return r; lock (Faltan) if (Faltan.Add(s)) Android.Util.Log.Warn("Aureola", "sin traducir: " + s); return s; }
}
