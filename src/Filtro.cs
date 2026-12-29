using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Aureola;

/// Que cuenta como musica. Windows avisa de todo lo que suena (un TikTok, un curso, una web que inventa canciones) y casi siempre lo llama «musica»:
/// aqui se decide por la app que lo pone y, en el navegador, por si trae los datos de una cancion publicada.
public sealed class Filtro
{
    static readonly Regex DeMusica = new(@"spotify|rustify|spotube|itunes|apple.?music|tidal|deezer|amazon.?music|amazonmobile|qobuz|soundcloud|youtube.?music|music\.youtube|ytm|pear.desktop|cider|foobar|musicbee|aimp|winamp|wacup|mediamonkey|dopamine|strawberry|clementine|audacious|quod.?libet|tauon|museeks|nuclear|harmonoid|plexamp|roon|jriver|audirvana|zunemusic|wmplayer|groove|anghami|pandora|napster|yandex.*music|qqmusic|cloudmusic|netease|kugou|kuwo|jiosaavn|gaana|wynk|melon|genie|boomplay|audiomack|bandcamp|vlc|potplayer|mpc-hc|mpc-be", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Navega = new(@"brave|chrome|chromium|msedge|microsoft\.?edge|firefox|opera|vivaldi|zen\.browser|librewolf|waterfox|arc\b|308046B0AF4A39CB|F0DC299D809B9700", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// Webs de videos y generadores de canciones: ponen titulo y autor, pero no es musica que alguien haya publicado.
    static readonly Regex Ajeno = new(@"\b(tik ?tok|instagram|facebook|twitch|kick|netflix|x\.com|twitter|reddit|discord|whatsapp|suno|udio|riffusion|mureka|boomy|aiva|soundraw|musicgen|ace.?step|stable audio)\b|https?:|\w+\.(com|net|org|tv|ai|io|app)\b|#\w", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    readonly Ajustes aj; public Func<string, string, bool> Extension = (_, _) => false; /* la extension de YouTube Music dice que esa es la que suena alli */ public Action Aviso; readonly ConcurrentDictionary<string, bool?> visto = new(); public Filtro(Ajustes a) { aj = a; }

    public static bool EsNavegador(string id) => Navega.IsMatch(id) && !DeMusica.IsMatch(id); public static bool EsDeMusica(string id) => DeMusica.IsMatch(id);
    /// Las apps que han sonado, para poder decir en Ajustes cuales cuentan. Se guarda el nombre de la app, no lo que sono en ella.
    void Anotar(string nombre, string id) { if (aj.AppsVistas.ContainsKey(nombre)) return; var n = new Dictionary<string, string>(aj.AppsVistas) { [nombre] = EsDeMusica(id) ? "musica" : EsNavegador(id) ? "navegador" : "otra" }; while (n.Count > 14) n.Remove(n.Keys.First()); aj.AppsVistas = n; aj.Guardar(); }

    public bool Vale(string id, string nombre, string titulo, string artista, string album, bool video, double dura)
    {
        if (nombre == "Aureola") return true; Anotar(nombre, id); if (aj.Apps.TryGetValue(nombre, out bool si)) return si; if (EsDeMusica(id)) return !video; if (!EsNavegador(id)) return false; if (Extension(titulo, artista)) return true; if (Ajeno.IsMatch(titulo + " " + artista + " " + album) || string.IsNullOrWhiteSpace(artista)) return false;
        if (!string.IsNullOrWhiteSpace(album) && album != titulo + artista) return true; /* las webs de musica dicen el disco; las de videos, no */ return aj.MusicaNavegador && Publicada(titulo, artista, dura) == true;
    }
    static readonly System.Net.Http.HttpClient web = new() { Timeout = TimeSpan.FromSeconds(9) };
    static async Task<List<Pista>> EnDeezer(Pista p) { string q = Voces.Nombres(p.Artista).FirstOrDefault() + " " + Voces.Limpio(p.Titulo); using var j = System.Text.Json.JsonDocument.Parse(await web.GetStringAsync("https://api.deezer.com/search?limit=15&q=" + Uri.EscapeDataString(q))); return !j.RootElement.TryGetProperty("data", out var l) ? new() : l.EnumerateArray().Select(x => new Pista { Titulo = SpotifyWeb.S(x, "title"), Artista = x.TryGetProperty("artist", out var a) ? SpotifyWeb.S(a, "name") : "", Dur = x.TryGetProperty("duration", out var d) && d.TryGetDouble(out double s) ? s : 0 }).ToList(); }
    /// Existe esa cancion en los catalogos publicos de Apple o de Deezer? Solo se pregunta si se pidio en Ajustes. null = aun no se sabe.
    bool? Publicada(string titulo, string artista, double dura)
    {
        var (t, a, _) = Musica.Limpiar(titulo, artista); string k = Clip.Llano(a + t); if (k == "" || dura is > 0 and < 45 or > 1200) return false; if (visto.TryGetValue(k, out var v)) return v; if (visto.Count > 400) visto.Clear(); visto[k] = null;
        Task.Run(async () => { try { var pa = Regex.Split(t, @"\s+[-–—]\s+"); var p = pa.Length == 2 ? new Pista { Titulo = pa[1], Artista = pa[0], Dur = dura } : new Pista { Titulo = t, Artista = a, Dur = dura }; /* los videos suelen llamarse «Artista - Cancion» */ var l = await Biblioteca.EnApple(Voces.Nombres(p.Artista).FirstOrDefault() + " " + Voces.Limpio(p.Titulo)); visto[k] = SpotifyWeb.Elegir(p, l) != null || SpotifyWeb.Elegir(p, await EnDeezer(p)) != null; } catch (Exception e) { visto.TryRemove(k, out _); Diario.Apuntar("comprobar cancion", e); await Task.Delay(20000); } Aviso?.Invoke(); }); return null;
    }
}
