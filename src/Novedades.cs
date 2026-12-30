using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Aureola;

/// Avisa cuando hay una version nueva y la pone sola. Pregunta a GitHub una vez al dia, sin mandar nada de quien la usa, y se puede apagar.
/// Lo que baja tiene que venir de ahi mismo y coincidir con la suma que publica GitHub; si no, no se abre.
public sealed class Novedades : IDisposable
{
    public static readonly string Mia = typeof(Novedades).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).Cast<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "0";
    static readonly string Donde = Environment.GetEnvironmentVariable("AUREOLA_VERSIONES") ?? "https://api.github.com/repos/ezchr/Aurora/releases/latest"; static readonly bool Prueba = Environment.GetEnvironmentVariable("AUREOLA_VERSIONES") != null; static readonly HttpClient web = Web_(); static HttpClient Web_() { var h = new HttpClient { Timeout = TimeSpan.FromMinutes(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Aureola/" + new string(Mia.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray())); return h; }
    readonly Ajustes aj; readonly CancellationTokenSource fin = new(); volatile bool mirando; DateTime ultima;
    public volatile string Nueva = "", Pagina = "", Estado = "", Lista = ""; public volatile bool Trabaja; public float Va; string url = "", suma = "", nombre = ""; long peso; /// Cierra Aureola para que se pueda cambiar.
    public Action Cerrar = () => { };
    /// Con el instalador hay un desinstalador al lado; si no, es la carpeta del zip.
    public static bool Instalada => File.Exists(Path.Combine(AppContext.BaseDirectory, "..", "unins000.exe")); static string Raiz => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));

    public Novedades(Ajustes a, bool sola = true) { aj = a; if (sola && !Prueba) _ = Task.Run(async () => { try { await Task.Delay(TimeSpan.FromSeconds(70), fin.Token); string v = Path.Combine(Raiz, "app.antes"), b = Path.Combine(Ajustes.Carpeta, "version"); /* esta version ya arranco bien: la de antes sobra */ if (File.Exists(Path.Combine(v, "Aureola.exe"))) Directory.Delete(v, true); if (Directory.Exists(b)) Directory.Delete(b, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { } }); if (sola) _ = Task.Run(async () => { try { await Task.Delay(TimeSpan.FromSeconds(Prueba ? 1 : 25), fin.Token); while (true) { if (aj.AvisaVersion) await Mirar(); await Task.Delay(TimeSpan.FromHours(24), fin.Token); } } catch (OperationCanceledException) { } }); }
    /// 1.10.0 va despues de 1.9.2, y una de prueba va antes que la buena del mismo numero.
    public static int Compara(string a, string b) { static (int[], bool) P(string s) { s = s.TrimStart('v', 'V'); var q = s.Split('-', 2); return (q[0].Split('.').Select(x => int.TryParse(x, out int n) ? n : 0).Concat(new int[4]).Take(4).ToArray(), q.Length > 1); } var (x, xp) = P(a); var (y, yp) = P(b); for (int i = 0; i < 4; i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]); return yp.CompareTo(xp); }
    static bool Vale(string u) => Uri.TryCreate(u, UriKind.Absolute, out var q) && (Prueba && q.IsLoopback || q.Scheme == "https" && q.Host == "github.com" && (q.AbsolutePath.StartsWith("/ezchr/Aurora/releases/download/", StringComparison.OrdinalIgnoreCase) || q.AbsolutePath.StartsWith("/ezchr/Aureola/releases/download/", StringComparison.OrdinalIgnoreCase)));

    public async Task Mirar(bool aMano = false)
    {
        if (mirando || Trabaja) return; mirando = true; if (aMano) Estado = Di("Mirando…"); try
        {
            using var lim = CancellationTokenSource.CreateLinkedTokenSource(fin.Token); lim.CancelAfter(15000); using var r = await web.GetAsync(Donde, lim.Token); if (!r.IsSuccessStatusCode) { if (aMano) Estado = Di("No pude mirar ahora. Prueba más tarde."); return; } using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(lim.Token)); var e = j.RootElement; string v = e.GetProperty("tag_name").GetString().TrimStart('v'); ultima = DateTime.UtcNow; if (Compara(v, Mia) <= 0) { Nueva = ""; if (aMano) Estado = Di("Tienes la última versión."); return; }
            var ar = e.GetProperty("assets").EnumerateArray().Select(x => (N: x.GetProperty("name").GetString(), U: x.GetProperty("browser_download_url").GetString(), P: x.GetProperty("size").GetInt64(), S: x.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : "")).ToList(); var el = ar.FirstOrDefault(x => Instalada ? x.N.EndsWith("-instalador.exe", StringComparison.OrdinalIgnoreCase) : x.N.EndsWith("-win-x64.zip", StringComparison.OrdinalIgnoreCase)); if (el.N == null) el = ar.FirstOrDefault(x => x.N.EndsWith("-win-x64.zip", StringComparison.OrdinalIgnoreCase)); Pagina = e.TryGetProperty("html_url", out var h) ? h.GetString() : "";
            (url, peso, suma, nombre) = el.N != null && Vale(el.U) && el.S.StartsWith("sha256:") ? (el.U, el.P, el.S[7..], el.N) : ("", 0, "", ""); Nueva = v; Estado = ""; Diario.Apuntar("version nueva: " + v);
        }
        catch (Exception x) when (x is HttpRequestException or OperationCanceledException or JsonException or System.Collections.Generic.KeyNotFoundException or InvalidOperationException) { if (aMano) Estado = Di("No pude mirar ahora. Prueba más tarde."); } finally { mirando = false; }
    }
    /// Sin suma publicada no se instala sola: se abre su pagina.
    public bool Sola => url != "";
    public async void Poner()
    {
        if (Trabaja || Nueva == "") return; if (!Sola) { Hoja.AbrirFuera(Pagina); return; } Trabaja = true; Va = 0; string dir = Path.Combine(Ajustes.Carpeta, "version"), f = Path.Combine(dir, Path.GetFileName(nombre)); try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); Estado = Di("Bajando la versión nueva…"); using (var r = await web.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, fin.Token)) { r.EnsureSuccessStatusCode(); using var s = await r.Content.ReadAsStreamAsync(fin.Token); using var o = File.Create(f); var b = new byte[1 << 17]; long n = 0; int k; while ((k = await s.ReadAsync(b, fin.Token)) > 0) { await o.WriteAsync(b.AsMemory(0, k), fin.Token); n += k; if (n > peso) break; Va = (float)n / Math.Max(1, peso); Estado = Dif($"Bajando la versión nueva: {Va * 100:0} %"); } }
            Estado = Di("Comprobando que llegó bien…"); string h; using (var s = File.OpenRead(f)) h = Convert.ToHexString(await SHA256.HashDataAsync(s, fin.Token)); if (!h.Equals(suma, StringComparison.OrdinalIgnoreCase)) throw new IOException("la suma no coincide"); if (f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { Lista = f; Estado = Di("Cerrando para ponerla. Vuelve a abrirse sola."); Process.Start(new ProcessStartInfo(f, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ABRIR") { UseShellExecute = true }); Cerrar(); return; }
            Estado = Di("Preparándola…"); string x = Path.Combine(dir, "x"); await Task.Run(() => ZipFile.ExtractToDirectory(f, x)); string ap = Path.Combine(x, "Aureola", "app"); if (!File.Exists(Path.Combine(ap, "Aureola.exe"))) throw new IOException("al zip le falta la app"); Lista = ap; Estado = Di("Cerrando para ponerla. Vuelve a abrirse sola."); Cambiar(ap); Cerrar();
        }
        catch (Exception e) when (e is not OperationCanceledException) { Diario.Apuntar("version nueva", e); Estado = Di("No se pudo poner. Bájala de su página."); url = ""; } catch (OperationCanceledException) { } finally { Trabaja = false; }
    }
    /// La carpeta de una app abierta no se puede cambiar: lo hace un guion en cuanto se cierra. La de antes se queda en «app.antes» hasta la proxima vez, y vuelve si algo falla.
    static void Cambiar(string nueva)
    {
        string app = AppContext.BaseDirectory.TrimEnd('\\', '/'), vieja = Path.Combine(Raiz, Path.GetFileName(app) + ".antes"), g = Path.Combine(Ajustes.Carpeta, "version", "cambia.cmd"), log = Path.Combine(Ajustes.Carpeta, "version", "cambia.txt");
        string pid = Environment.ProcessId.ToString(); File.WriteAllText(g, string.Join("\r\n", "@echo off", "chcp 65001 >nul", "set n=0", ":espera", $"tasklist /fi \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul || goto ido", "set /a n+=1", "if %n% geq 60 goto ido", "ping -n 2 127.0.0.1 >nul", "goto espera", ":ido", $"if exist \"{vieja}\" rmdir /s /q \"{vieja}\"", "set n=0", ":aparta", $"move \"{app}\" \"{vieja}\" >nul 2>&1", $"if not exist \"{app}\" goto pon", "set /a n+=1", $"if %n% geq 20 (echo no se pudo apartar> \"{log}\" & goto abre)", "ping -n 2 127.0.0.1 >nul", "goto aparta", ":pon", $"move \"{nueva}\" \"{app}\" >nul 2>&1", $"if exist \"{app}\\Aureola.exe\" (echo puesta> \"{log}\" & goto abre)", $"echo no se pudo poner> \"{log}\"", $"if exist \"{app}\" rmdir /s /q \"{app}\"", $"move \"{vieja}\" \"{app}\" >nul 2>&1", ":abre", Prueba ? "exit" : $"start \"\" \"{app}\\Aureola.exe\" --espera") + "\r\n", new System.Text.UTF8Encoding(false));
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"\"{g}\"\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
    public void Dispose() => fin.Cancel();
}

public sealed partial class Panel
{
    public Novedades Nov;
    /// Abajo a la izquierda, solo cuando hay algo que decir. En coordenadas de la ventana, sin correr.
    void AvisoVersion()
    {
        if (Nov == null || Nov.Nueva == "" || !aj.AvisaVersion && !Nov.Trabaja) return; float y = Al - 112; d.Caja(12, y, Lat - 34, 98, 14, tono, 0.16f); d.Marco(12, y, Lat - 34, 98, 14, tono, 0.55f, 1.2f); d.Texto(Dif($"Versión {Nov.Nueva}"), 24, y + 8, Lat - 58, 22, 14.5f, 700, 0, B); if (Nov.Trabaja) { d.Texto(Nov.Va < 0.995f ? Dif($"Bajando… {Nov.Va * 100:0} %") : Di("Preparándola…"), 24, y + 34, Lat - 58, 22, 12.5f, 550, 0, B, 0.85f); d.Caja(24, y + 76, Lat - 58, 6, 3, B, 0.18f); d.Caja(24, y + 76, Math.Max(6, (Lat - 58) * Nov.Va), 6, 3, tono); return; }
        d.Texto(Nov.Sola || Nov.Estado == "" ? Di("Ya se puede poner") : Di("Bájala de su página"), 24, y + 31, Lat - 58, 18, 11, 500, 0, B, 0.75f); if (Pastilla(Nov.Sola ? Di("Actualizar") : Di("Ver su página"), 24, y + 58, Lat - 58, true, 30)) { Nov.Poner(); Clic = false; }
    }
}
