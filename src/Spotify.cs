using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

/// Spotify por la puerta oficial: se entra en el navegador de siempre (Aureola nunca ve la contrasena), la musica la toca su Web Playback SDK
/// y las listas salen de su Web API. Las llaves se guardan cifradas para este usuario de Windows.
public sealed class SpotifyApi : IServicio, IDisposable
{
    public const int Puerto = 47835; public static readonly string Vuelta = $"http://127.0.0.1:{Puerto}/spotify"; const string Permisos = "streaming user-read-email user-read-private playlist-read-private playlist-read-collaborative user-library-read user-read-playback-state user-modify-playback-state user-read-currently-playing", Gustan = "megusta";
    static readonly string Prueba = Environment.GetEnvironmentVariable("AUREOLA_SPOTIFY"), Cuentas = Prueba ?? "https://accounts.spotify.com", Api = (Prueba ?? "https://api.spotify.com") + "/v1/"; static string Ruta => Path.Combine(Ajustes.Carpeta, "spotify.bin");
    sealed class Llaves { public string A { get; set; } public string R { get; set; } public DateTime Hasta { get; set; } }
    readonly Ajustes aj; readonly Web web; readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12) }; readonly SemaphoreSlim una = new(1); Llaves ll; string aparato; TcpListener oye; CancellationTokenSource esperando; bool gratis;

    public string Nombre => "Spotify"; public string Prefijo => "sp:"; public bool Conectada => ll != null && web.Puesto?.Id == "sdk"; public bool Leyendo { get; private set; } public bool Anuncio => false; public bool Falta => false; public bool? Sesion => ll != null; public string Aviso { get; private set; } = ""; public List<ListaYt> Listas { get; private set; } = new(); public bool Entrando => esperando != null; public bool Lista => aparato != null; public string Quien { get; private set; } = "";
    Web.Dato D => web.Puesto?.Id == "sdk" ? web.Ahora : null; public bool Sonando => D?.Toca == true; public string SuenaV => D?.Uri.Split(':')[^1] ?? ""; public string SuenaLista => D?.Lista is { } l && l.StartsWith("spotify:playlist:") ? l[17..] : ""; public string ColaTitulo => Listas.FirstOrDefault(x => x.Id == SuenaLista)?.Titulo ?? Di("En Spotify"); public Puente.Cinta Viva => D is { } d ? new Puente.Cinta(new Pista { Id = "sp:" + SuenaV, Titulo = d.Titulo, Artista = d.Artista }, d.Antes, d.Luego) : null;

    public SpotifyApi(Ajustes aj, Web web)
    {
        this.aj = aj; this.web = web; try { ll = JsonSerializer.Deserialize<Llaves>(ProtectedData.Unprotect(File.ReadAllBytes(Ruta), null, DataProtectionScope.CurrentUser)); } catch (IOException) { } catch (Exception e) { Diario.Apuntar("llaves de Spotify", e); }
        web.Aparte += async j => { switch (j.GetProperty("t").GetString()) { case "llave": { var t = await Llave(); if (t != null) web.Mandar("llave", t); break; } case "listo": aparato = j.TryGetProperty("aparato", out var a) ? a.GetString() : null; Aviso = ""; break; case "fuera": aparato = null; break; case "error": { string c = j.GetProperty("cual").GetString(); gratis |= c == "premium"; Aviso = c switch { "premium" => Di("Esta cuenta no es Premium, y Spotify lo pide para tocar aquí. Usa la plataforma «Spotify», que vale con cuenta gratis."), "cuenta" => ll == null ? "" : Di("Spotify no aceptó la cuenta. Vuelve a entrar."), "tocar" => Di("Spotify no pudo tocar esa canción."), _ => Di("El reproductor de Spotify no arrancó en este Windows.") }; Diario.Apuntar("spotify " + c + ": " + j.GetProperty("texto").GetString()); break; } } };
        if (ll != null) _ = Actualizar();
    }

    static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    /// Abre el navegador para dar permiso, y espera la respuesta en esta misma PC.
    public async void Entrar()
    {
        esperando?.Cancel(); string id = aj.SpotifyId.Trim(); if (!Regex.IsMatch(id, "^[0-9a-fA-F]{32}$")) { Aviso = Di("Esa clave no parece un Client ID: son 32 letras y números."); return; } var fin = esperando = new CancellationTokenSource(TimeSpan.FromMinutes(5)); string ver = B64(RandomNumberGenerator.GetBytes(64)), sello = B64(RandomNumberGenerator.GetBytes(18)); Aviso = Di("Sigue en tu navegador para dar permiso…");
        try
        {
            oye?.Stop(); var o = oye = new TcpListener(IPAddress.Loopback, Puerto); o.Server.ExclusiveAddressUse = true; o.Start(4); Hoja.AbrirFuera($"{Cuentas}/authorize?response_type=code&client_id={id}&scope={Uri.EscapeDataString(Permisos)}&redirect_uri={Uri.EscapeDataString(Vuelta)}&code_challenge_method=S256&code_challenge={B64(SHA256.HashData(Encoding.ASCII.GetBytes(ver)))}&state={sello}"); string codigo = null, mal = null;
            while (codigo == null && mal == null)
            {
                using var c = await o.AcceptTcpClientAsync(fin.Token); using var lim = CancellationTokenSource.CreateLinkedTokenSource(fin.Token); lim.CancelAfter(4000); try
                {
                    var s = c.GetStream(); var b = new byte[8192]; int n = 0; while (n < b.Length && !Encoding.ASCII.GetString(b, 0, n).Contains("\r\n\r\n")) { int r = await s.ReadAsync(b.AsMemory(n), lim.Token); if (r == 0) break; n += r; } var m = Regex.Match(Encoding.ASCII.GetString(b, 0, n), @"^GET /spotify\?(\S+) HTTP"); var q = m.Success ? m.Groups[1].Value.Split('&').Select(x => x.Split('=', 2)).Where(x => x.Length == 2).GroupBy(x => x[0]).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1])) : new(); bool nuestra = q.TryGetValue("state", out var es) && es == sello; // sin el sello, no es nuestra
                    if (nuestra) { if (!q.TryGetValue("code", out codigo)) mal = q.GetValueOrDefault("error", "sin respuesta"); } string t = !nuestra ? Di("Esta página solo sirve para entrar desde Aureola.") : codigo != null ? Di("Listo. Ya puedes cerrar esta pestaña y volver a Aureola.") : Di("No se dio permiso. Puedes cerrar esta pestaña."); var p = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Aureola</title><body style=\"font:20px 'Segoe UI';background:#16151c;color:#fff;display:grid;place-items:center;height:95vh\">" + t); await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(nuestra ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {p.Length}\r\nConnection: close\r\n\r\n"), lim.Token); await s.WriteAsync(p, lim.Token);
                }
                catch (Exception e) when (e is IOException or OperationCanceledException && !fin.IsCancellationRequested) { }
            }
            if (mal != null) { Aviso = mal == "access_denied" ? Di("No diste permiso en Spotify.") : Di("Spotify contestó: ") + mal; return; }
            await Canjear(new() { ["grant_type"] = "authorization_code", ["code"] = codigo, ["redirect_uri"] = Vuelta, ["client_id"] = id, ["code_verifier"] = ver }); Aviso = ""; if (web.Puesto?.Id == "sdk") web.Reabrir(); await Actualizar();
        }
        catch (OperationCanceledException) { if (esperando == fin) Aviso = Di("Se acabó el tiempo para dar permiso. Prueba otra vez."); } catch (SocketException) { Aviso = Dif($"El puerto {Puerto} está ocupado por otro programa."); } catch (Exception e) { Aviso = e.Message; Diario.Apuntar("entrar en Spotify", e); }
        finally { if (esperando == fin) { esperando = null; oye?.Stop(); oye = null; } }
    }
    async Task Canjear(Dictionary<string, string> q)
    {
        using var r = await http.PostAsync(Cuentas + "/api/token", new FormUrlEncodedContent(q)); var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement; if (!r.IsSuccessStatusCode) { string e = S(j, "error"); if (e == "invalid_grant") { Tirar(); throw new IOException("El permiso de Spotify caducó. Vuelve a entrar."); } throw new IOException("Spotify no dio la llave: " + (S(j, "error_description") is { Length: > 0 } d ? d : e)); }
        ll = new Llaves { A = S(j, "access_token"), R = S(j, "refresh_token") is { Length: > 0 } nr ? nr : ll?.R, Hasta = DateTime.UtcNow.AddSeconds(j.GetProperty("expires_in").GetInt32()) }; Directory.CreateDirectory(Ajustes.Carpeta); File.WriteAllBytes(Ruta, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(ll), null, DataProtectionScope.CurrentUser));
    }
    void Tirar() { ll = null; try { File.Delete(Ruta); } catch (IOException) { } }
    async Task<string> Llave() { await una.WaitAsync(); try { if (ll == null) return null; if (ll.Hasta < DateTime.UtcNow.AddSeconds(90)) await Canjear(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = ll.R, ["client_id"] = aj.SpotifyId.Trim() }); return ll?.A; } catch (Exception e) { Aviso = e.Message; Diario.Apuntar("llave de Spotify", e); return null; } finally { una.Release(); } }
    /// Desconecta la cuenta y borra lo que Aureola guardo de ella.
    public void Salir() { web.Mandar("parar"); Tirar(); Listas = new(); Quien = ""; Aviso = ""; aparato = null; gratis = false; if (web.Puesto?.Id == "sdk") web.Reabrir(); }

    async Task<JsonElement> Pide(HttpMethod m, string ruta, object cuerpo = null)
    {
        for (int i = 0; ; i++)
        {
            string t = await Llave() ?? throw new IOException(Aviso == "" ? Di("Entra con tu cuenta de Spotify.") : Aviso); using var q = new HttpRequestMessage(m, ruta.StartsWith("http") ? ruta : Api + ruta); q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", t); if (cuerpo != null) q.Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json"); using var r = await http.SendAsync(q); string s = await r.Content.ReadAsStringAsync(); JsonElement j = default; try { if (s != "") j = JsonDocument.Parse(s).RootElement; } catch (JsonException) { }
            if (r.IsSuccessStatusCode) return j; var e = j.ValueKind == JsonValueKind.Object && j.TryGetProperty("error", out var x) && x.ValueKind == JsonValueKind.Object ? x : default; string razon = S(e, "reason"), msg = S(e, "message"); int cod = (int)r.StatusCode, esp = (int)(r.Headers.RetryAfter?.Delta?.TotalSeconds ?? 1);
            if (cod == 401 && i == 0 && ll != null) { ll.Hasta = default; continue; } if (cod == 429 && razon != "QUOTA_EXCEEDED" && i < 3 && esp <= 8) { await Task.Delay(Math.Max(1, esp) * 1000); continue; } if (cod == 404 && ruta.Contains("me/player") && i < 2) { await Task.Delay(900); continue; } // recien conectado, el aparato tarda en aparecer
            throw new IOException(cod switch { 429 => Di("Spotify pide esperar un rato antes de seguir."), 403 when razon == "PREMIUM_REQUIRED" => Di("Spotify pide Premium para esto."), 403 => Di("Spotify no dio permiso. La cuenta tiene que estar en tu app de Spotify, y su dueño tener Premium."), _ => Dif($"Spotify contestó {cod}{(msg == "" ? "" : ": " + msg)}") });
        }
    }
    static string S(JsonElement j, string k) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; static JsonElement O(JsonElement j, string k) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(k, out var v) ? v : default; static IEnumerable<JsonElement> L(JsonElement j, string k) => O(j, k) is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray() : Array.Empty<JsonElement>();
    static string Imagen(JsonElement j) => L(j, "images").OrderBy(x => Math.Abs((O(x, "width") is { ValueKind: JsonValueKind.Number } w ? w.GetInt32() : 300) - 300)).Select(x => S(x, "url")).FirstOrDefault() ?? "";
    static Pista P(JsonElement t) { string id = S(t, "id"); return new Pista { Id = id == "" || S(t, "type") is not ("track" or "") ? "falta:" + S(t, "name") : "sp:" + id, Titulo = S(t, "name"), Artista = string.Join(", ", L(t, "artists").Select(a => S(a, "name"))), Album = S(O(t, "album"), "name"), Foto = Imagen(O(t, "album")), Dur = O(t, "duration_ms") is { ValueKind: JsonValueKind.Number } d ? d.GetDouble() / 1000 : 0, App = "Spotify" }; }

    public async Task Actualizar()
    {
        if (ll == null || Leyendo) return; Leyendo = true; try { var yo = await Pide(HttpMethod.Get, "me"); Quien = S(yo, "display_name"); if (S(yo, "product") is { Length: > 0 } pr && pr != "premium") { gratis = true; Aviso = Di("Esta cuenta no es Premium, y Spotify lo pide para tocar aquí. Usa la plataforma «Spotify», que vale con cuenta gratis."); } else if (!gratis) Aviso = ""; var l = new List<ListaYt> { new() { Id = Gustan, Titulo = Di("Canciones que te gustan"), Sub = Di("Tus favoritas") } }; string sig = "me/playlists?limit=50"; for (int i = 0; sig != null && i < 20; i++) { var j = await Pide(HttpMethod.Get, sig); foreach (var x in L(j, "items")) { if (x.ValueKind != JsonValueKind.Object) continue; var n = O(O(x, "items"), "total") is { ValueKind: JsonValueKind.Number } a ? a : O(O(x, "tracks"), "total"); string du = S(O(x, "owner"), "display_name"); l.Add(new ListaYt { Id = S(x, "id"), Titulo = S(x, "name"), Sub = (n.ValueKind == JsonValueKind.Number ? Dif($"{n.GetInt32()} canciones") : "") + (du != "" && du != Quien ? "  ·  " + du : ""), Foto = Imagen(x) }); } sig = Siguiente(j); } Listas = l; }
        catch (Exception e) { Aviso = e.Message; Diario.Apuntar("listas de Spotify", e); } finally { Leyendo = false; }
    }
    static string Siguiente(JsonElement j) { string n = S(j, "next"); return n.StartsWith(Api) ? n : null; }
    public async Task<bool> Abrir(string lista, Action<List<Pista>> parte)
    {
        if (lista != Gustan && !Regex.IsMatch(lista, "^[0-9A-Za-z]{10,40}$")) throw new IOException("lista no válida"); string sig = lista == Gustan ? "me/tracks?limit=50" : $"playlists/{lista}/items?limit=50"; var todas = new List<Pista>(); abiertas[lista] = todas;
        for (int i = 0; sig != null && i < 100; i++) { var j = await Pide(HttpMethod.Get, sig); var l = L(j, "items").Select(x => O(x, "item") is { ValueKind: JsonValueKind.Object } a ? a : O(x, "track")).Where(x => x.ValueKind == JsonValueKind.Object).Select(P).ToList(); todas.AddRange(l); if (l.Count > 0) parte(l); sig = Siguiente(j); } return sig == null;
    }
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<Pista>> abiertas = new();
    public async Task<List<Pista>> Buscar(string texto) { if (!Conectada) return new(); try { var j = await Pide(HttpMethod.Get, "search?type=track&limit=10&q=" + Uri.EscapeDataString(texto)); return L(O(j, "tracks"), "items").Where(x => x.ValueKind == JsonValueKind.Object).Select(P).Where(p => p.Id.StartsWith("sp:")).ToList(); } catch (Exception e) { Aviso = e.Message; Diario.Apuntar("buscar en Spotify", e); return new(); } }
    public async void Tocar(string v, string lista = null, bool azar = false)
    {
        try
        {
            for (int i = 0; aparato == null && i < 40; i++) await Task.Delay(200); if (aparato == null) { Aviso = gratis ? Di("Spotify pide Premium para tocar aquí.") : Di("El reproductor de Spotify todavía no está listo."); return; } web.Mandar("activar"); string en = "?device_id=" + Uri.EscapeDataString(aparato); object q;
            if (lista is { Length: > 0 } && lista != Gustan) q = v == "" || azar ? new { context_uri = "spotify:playlist:" + lista } : new { context_uri = "spotify:playlist:" + lista, offset = new { uri = "spotify:track:" + v } };
            else { var l = lista == Gustan && abiertas.TryGetValue(Gustan, out var t) ? t.Where(p => p.Id.StartsWith("sp:")).Select(p => p.Id[3..]).ToList() : new List<string> { v }; if (azar) l = l.OrderBy(_ => Random.Shared.Next()).ToList(); int d = azar ? 0 : Math.Max(0, l.IndexOf(v)); q = new { uris = l.Skip(d).Take(100).Select(x => "spotify:track:" + x).ToArray() }; }
            if (lista != Gustan) try { await Pide(HttpMethod.Put, "me/player/shuffle?state=" + (azar ? "true" : "false") + "&device_id=" + Uri.EscapeDataString(aparato)); } catch (IOException) { } /* sin nada sonando todavia, no lo admite */ await Pide(HttpMethod.Put, "me/player/play" + en, q); Aviso = "";
        }
        catch (Exception e) { Aviso = Di("No se pudo tocar: ") + e.Message; Diario.Apuntar("tocar en Spotify", e); }
    }
    public void Pausar() => web.Mandar("parar"); public Task AbrirPestana() => Task.CompletedTask;
    public void Dispose() { esperando?.Cancel(); oye?.Stop(); http.Dispose(); }
}
