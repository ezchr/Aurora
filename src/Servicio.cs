using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Aureola;

/// Una plataforma de la que Aureola sabe leer listas, buscar y tocar por su nombre.
public interface IServicio
{
    string Nombre { get; } string Prefijo { get; } bool Conectada { get; } bool Leyendo { get; } bool Sonando { get; } bool Anuncio { get; } bool Falta { get; } bool? Sesion { get; } string SuenaV { get; } string SuenaLista { get; } string Aviso { get; } string ColaTitulo { get; } List<ListaYt> Listas { get; } Puente.Cinta Viva { get; }
    Task Actualizar(); Task<bool> Abrir(string lista, Action<List<Pista>> parte); Task<List<Pista>> Buscar(string texto); void Tocar(string v, string lista = null, bool azar = false); void Pausar(); Task AbrirPestana();
}

/// La plataforma elegida ahora mismo. Sin ninguna elegida, vale la extension del navegador, como siempre.
public sealed class Servicio : IServicio
{
    readonly Puente yt; readonly SpotifyApi sp; readonly SpotifyWeb sw; readonly Web web; public Servicio(Puente yt, SpotifyApi sp, SpotifyWeb sw, Web web) { this.yt = yt; this.sp = sp; this.sw = sw; this.web = web; } IServicio S => web.Puesto?.Id switch { "sdk" => sp, "spotify" => sw, _ => yt };
    /// Spotify con su pagina: lo que se pone en una lista propia va cancion a cancion.
    public bool EnSpotify => web.Puesto?.Id == "spotify"; public SpotifyWeb Pagina => sw; /// Hay cuenta en la plataforma elegida? null = aun no se sabe, o no hay ninguna elegida.
    public bool? Cuenta => web.Puesto?.Id switch { null => null, "spotify" => sw.Sesion ?? web.Cuenta, "ytm" => yt.Sesion, "sdk" => sp.Sesion, _ => web.Cuenta }; public Turno Turno;
    /// Tiene listas y busqueda dentro de Aureola? Las demas plataformas se manejan en su ventana.
    public bool Hondo => web.Puesto == null || web.Puesto.Id is "ytm" or "sdk" or "spotify"; public Web Web => web; public SpotifyApi Spotify => sp; public Puente Puente => yt; public bool Dentro => web.Puesto != null;
    public string Nombre => web.Puesto?.Nombre ?? "YouTube Music"; public string Prefijo => S.Prefijo; public bool Conectada => Hondo && S.Conectada; public bool Leyendo => S.Leyendo; public bool Sonando => Dentro && !Hondo ? web.Ahora?.Toca == true : S.Sonando; public bool Anuncio => S.Anuncio; public bool Falta => S.Falta; public bool? Sesion => S.Sesion; public string SuenaV => S.SuenaV; public string SuenaLista => S.SuenaLista; public string Aviso => S.Aviso; public string ColaTitulo => S.ColaTitulo; public List<ListaYt> Listas => Hondo ? S.Listas : new(); public Puente.Cinta Viva => Hondo ? S.Viva : null;
    public Task Actualizar() => S.Actualizar(); public Task<bool> Abrir(string l, Action<List<Pista>> p) => S.Abrir(l, p); public Task<List<Pista>> Buscar(string t) => Conectada ? S.Buscar(t) : Task.FromResult(new List<Pista>()); public void Tocar(string v, string l = null, bool azar = false) => S.Tocar(v, l, azar); public void Pausar() { if (Dentro) web.Mandar("parar"); else S.Pausar(); } public Task AbrirPestana() => S.AbrirPestana();

    /// Toca una cancion venga de donde venga: si es de esta plataforma, tal cual; si no, la busca aqui.
    public async void TocarPista(Pista p, string lista = null, bool azar = false)
    {
        try
        {
            if (EnSpotify) { if (p.Id.StartsWith("sp:")) Tocar(p.Id[3..], lista, azar); else Turno.Poner(new[] { p }, p, ""); return; }
            if (p.Id.StartsWith(Prefijo) && Conectada) { Tocar(p.Id[3..], lista, azar); return; }
            if (Dentro && !Hondo) { web.Buscar(p.Artista + " " + p.Titulo); return; }
            if (Conectada) { var c = new Cancion { Titulo = p.Titulo, Artista = p.Artista }; var l = await Buscar(p.Artista + " " + p.Titulo); for (int i = 0; l.Count == 0 && i < 5 && Conectada; i++) { await Task.Delay(1500); l = await Buscar(p.Artista + " " + p.Titulo); } /* recien abierta, la pagina tarda en saber buscar */ var q = l.Find(x => Vecinas.Misma(x, c)) ?? l.Find(x => Clip.Llano(x.Artista).Contains(Clip.Llano(p.Artista.Split(',')[0]))); if (q != null) { Tocar(q.Id[3..]); return; } }
            if (Dentro) { if (web.Puesto.Id != "sdk") web.Ensenar(); return; }
            Hoja.AbrirFuera("https://music.youtube.com/" + (p.Id.StartsWith("yt:") ? "watch?v=" + p.Id[3..] + (lista != null ? "&list=" + lista : "") : "search?q=" + Uri.EscapeDataString(p.Artista + " " + p.Titulo)));
        }
        catch (Exception e) { Diario.Apuntar("tocar en la plataforma", e); }
    }
}
