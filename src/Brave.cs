using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Aureola;

/// Un Brave aparte, solo para la musica de Aureola: con su propia carpeta y su propia sesion. El Brave de siempre, sus pestanas y su cuenta no se tocan.
/// El bloqueo de anuncios es el que Brave trae de fabrica. Si Aureola se cierra, aunque sea de golpe, este Brave se cierra con ella.
public sealed class Brave : IDisposable
{
    delegate bool Mira(nint h, nint l); [DllImport("user32.dll")] static extern bool EnumWindows(Mira f, nint l); [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h); [DllImport("user32.dll")] static extern bool IsIconic(nint h); [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h); [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint tras, int x, int y, int w, int al, uint f);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint CreateJobObjectW(nint a, string n); [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(nint j, int c, ref Limite i, int n); [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(nint j, nint p); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [StructLayout(LayoutKind.Sequential)] struct Limite { public long A, B; public uint Que; public nuint C, D; public uint E; public nuint F; public uint G, H; public ulong I, J, K, L, M, N; public nuint O, P, Q, R; }

    static string Carpeta => Path.Combine(Ajustes.Carpeta, "brave"); static string Extension => Path.Combine(Ajustes.Carpeta, "brave_extension");
    public static readonly string Ruta = Buscar(); static string Buscar() { foreach (var r in new[] { Registry.CurrentUser, Registry.LocalMachine }) try { using var k = r.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\brave.exe"); if (k?.GetValue(null) is string s && File.Exists(s.Trim('"'))) return s.Trim('"'); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }.Select(c => Path.Combine(Environment.GetFolderPath(c), @"BraveSoftware\Brave-Browser\Application\brave.exe")).FirstOrDefault(File.Exists); }
    /// Un Brave recien creado tarda un poco en bajar sus listas de bloqueo.
    public static bool Listas { get { try { var d = Path.Combine(Carpeta, "iodkpdagapdfkphljnddpjlldadblomo"); return Directory.Exists(d) && Directory.EnumerateDirectories(d).Any(v => Directory.EnumerateFiles(v).Any()); } catch (IOException) { return false; } } }

    readonly Process p; readonly nint trabajo; nint h; bool cerrando, vista; readonly int lejos; public int Pid => p.Id; public event Action Salio;
    public Brave(string url, bool muda, int lejos)
    {
        this.lejos = lejos; Preparar(); var si = new ProcessStartInfo(Ruta) { UseShellExecute = false };
        foreach (var a in new[] { "--user-data-dir=" + Carpeta, "--app=" + url, "--load-extension=" + Extension, "--no-first-run", "--no-default-browser-check", "--hide-crash-restore-bubble", "--autoplay-policy=no-user-gesture-required", "--disable-features=DisableLoadExtensionCommandLineSwitch,HardwareMediaKeyHandling,CalculateNativeWinOcclusion,SpareRendererForSitePerProcess", "--js-flags=--optimize-for-size", "--disable-background-timer-throttling", "--disable-renderer-backgrounding", "--disable-backgrounding-occluded-windows", "--window-position=-30000,-30000", "--window-size=1180,780" }) si.ArgumentList.Add(a); if (muda) si.ArgumentList.Add("--mute-audio");
        p = Process.Start(si); trabajo = CreateJobObjectW(0, null); var l = new Limite { Que = 0x2000 }; if (!SetInformationJobObject(trabajo, 9, ref l, Marshal.SizeOf<Limite>()) || !AssignProcessToJobObject(trabajo, p.Handle)) Diario.Apuntar("brave: no se pudo atar a Aureola"); p.EnableRaisingEvents = true; p.Exited += (_, _) => { if (!cerrando) Salio?.Invoke(); };
    }
    /// La extension de siempre, mas el adaptador que cuenta que suena y recibe los botones. Solo para este Brave.
    static void Preparar()
    {
        string de = Path.Combine(AppContext.BaseDirectory, "extension"); Directory.CreateDirectory(Extension); foreach (var f in Directory.GetFiles(de)) File.Copy(f, Path.Combine(Extension, Path.GetFileName(f)), true); File.Copy(Path.Combine(AppContext.BaseDirectory, "web", "adaptador.js"), Path.Combine(Extension, "adaptador.js"), true); File.WriteAllText(Path.Combine(Extension, "modo.js"), "export const DENTRO = true;\n");
        string m = Path.Combine(Extension, "manifest.json"); var j = JsonNode.Parse(File.ReadAllText(m)); j["content_scripts"].AsArray().Insert(0, JsonNode.Parse("""{"matches":["https://music.youtube.com/*"],"js":["canal.js","adaptador.js"],"world":"MAIN","run_at":"document_start"}""")); File.WriteAllText(m, j.ToJsonString());
    }
    /// Espera a su ventana y la aparta. No se esconde del todo: una pagina que se cree escondida no empieza canciones.
    public async Task Acostar() { for (int i = 0; i < 300 && !p.HasExited; i++) { EnumWindows((q, _) => { Win.GetWindowThreadProcessId(q, out uint d); if (d != p.Id || !IsWindowVisible(q)) return true; var c = new char[40]; int n = Win.GetClassName(q, c, 40); if (!new string(c, 0, n).StartsWith("Chrome_WidgetWin")) return true; h = q; return false; }, 0); if (h != 0) { Apartar(); return; } await Task.Delay(40); } }
    /// Fuera de la pantalla, sin icono en la barra de tareas ni en Alt+Tab, pero viva.
    public void Apartar() { vista = false; Win.ShowWindow(h, 0); Win.SetLong(h, -20, (Win.GetLong(h, -20) | 0x80) & ~0x40000); SetWindowPos(h, 1, -30000, -30000, 1180, 780, 0x10); Win.ShowWindow(h, 4); }
    public void Ensenar() { if (h == 0) return; if (!vista) { Win.ShowWindow(h, 0); Win.SetLong(h, -20, (Win.GetLong(h, -20) | 0x40000) & ~0x80); } var a = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea; if (!vista) { int w = Math.Min(a.Width - 60, 1180), al = Math.Min(a.Height - 60, 780); SetWindowPos(h, 0, a.Left + (a.Width - w) / 2 + lejos, a.Top + (a.Height - al) / 2, w, al, 0x14); } vista = true; Win.ShowWindow(h, IsIconic(h) ? 9 : 5); if (lejos == 0) SetForegroundWindow(h); }
    /// Al minimizarla se esconde del todo, como las demas ventanas de Aureola.
    public void Vigilar() { if (vista && h != 0 && IsIconic(h)) Apartar(); }
    public bool Vista => vista; public nint Asa => h;
    public static void Olvidar() { try { if (Directory.Exists(Carpeta)) Directory.Delete(Carpeta, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Diario.Apuntar("olvidar brave", e); } }
    /// Primero por las buenas, para que guarde la sesion.
    public void Dispose() { if (cerrando) return; cerrando = true; try { if (!p.HasExited) { if (h != 0) Win.PostMessageW(h, 0x10, 0, 0); p.WaitForExit(h != 0 ? 3000 : 10); } } catch (InvalidOperationException) { } CloseHandle(trabajo); try { p.WaitForExit(1500); } catch (InvalidOperationException) { } p.Dispose(); }
}
