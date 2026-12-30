using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Android.Content;

namespace Aureola;

public static class Modo { public const int Letra = 0, Karaoke = 1, Reproductor = 2, Reloj = 3, Luz = 4, Siempre = 5; public static readonly string[] Nombres = { "Letra en movimiento", "Karaoke", "Reproductor", "Reloj con luz", "Solo luz", "Siempre encendida" }; }

/// Lo que elige el usuario. Vive en las preferencias de la app; todas las pantallas lo leen de aqui.
static class Ajustes
{
    static readonly ISharedPreferences p = global::Android.App.Application.Context.GetSharedPreferences("aureola", FileCreationMode.Private)!; public static event Action? Cambio; static readonly Dictionary<string, object> v = new();
    static T Lee<T>(string k, T def) { lock (v) { if (v.TryGetValue(k, out var x)) return (T)x; object r = def switch { bool b => p.GetBoolean(k, b), int i => p.GetInt(k, i), float f => p.GetFloat(k, f), string s => p.GetString(k, s) ?? s, _ => def! }; v[k] = r; return (T)r; } }
    static void Pon<T>(string k, T x) { lock (v) { if (v.TryGetValue(k, out var y) && Equals(x, y)) return; v[k] = x!; } var e = p.Edit()!; switch (x) { case bool b: e.PutBoolean(k, b); break; case int i: e.PutInt(k, i); break; case float f: e.PutFloat(k, f); break; case string s: e.PutString(k, s); break; } e.Apply(); luz = null; Cambio?.Invoke(); }

    // que modo sale en cada sitio
    public static int ModoBloqueo { get => Math.Clamp(Lee("modo", 0), 0, 5); set => Pon("modo", value); } public static int ModoCargando { get => Math.Clamp(Lee("modoCargando", -1), -1, 5); set => Pon("modoCargando", value); } /* -1: el mismo */ public static int ModoFondo { get => Math.Clamp(Lee("modoFondo", 0), 0, 4); set => Pon("modoFondo", value); }
    public static int ModoAhora { get => Estado.Cargando && ModoCargando >= 0 ? ModoCargando : ModoBloqueo; set { if (Estado.Cargando && ModoCargando >= 0) ModoCargando = value; else ModoBloqueo = value; } }
    // donde
    public static bool Bloqueo { get => Lee("bloqueo", true); set => Pon("bloqueo", value); } public static bool SiempreAlApagar { get => Lee("siempre", false); set => Pon("siempre", value); } public static bool Encima { get => Lee("encima", false); set => Pon("encima", value); } public static int Despierta { get => Lee("despierta", 1); set => Pon("despierta", value); } /* mantener la pantalla encendida: 0 nunca, 1 cargando, 2 siempre */ public static int AlDeslizar { get => Lee("deslizar", 0); set => Pon("deslizar", value); } /* 0: queda el bloqueo; 1: pide el PIN */ public static bool Hora { get => Lee("hora", true); set => Pon("hora", value); } public static bool LetraInicio { get => Lee("letraInicio", false); set => Pon("letraInicio", value); }
    // la luz
    public static int Estilo { get => Math.Clamp(Lee("estilo", 0), 0, Luz.Estilos.Length - 1); set => Pon("estilo", value); } public static float Grosor { get => Lee("grosor", 0.38f); set => Pon("grosor", value); } public static float Brillo { get => Lee("brillo", 0.70f); set => Pon("brillo", value); } public static float Chispas { get => Lee("chispas", 0.6f); set => Pon("chispas", value); } public static bool LuzEnModos { get => Lee("luzModos", true); set => Pon("luzModos", value); }
    public static int Color { get => Math.Clamp(Lee("color", 0), 0, Fijas.Length - 1); set => Pon("color", value); } static AjusteLuz? luz; public static AjusteLuz LuzDe => luz ??= new AjusteLuz { Estilo = Estilo, Grosor = Grosor, Brillo = Brillo, Chispas = Chispas };
    public static readonly string[] Colores = { "De la portada", "Aureola", "Mar", "Brasa", "Selva", "Plata", "Dulce" }; public static readonly Vector3[]?[] Fijas = { null, Paleta.Propia, Paleta.Hex("#2ec4ff", "#5b6cff", "#9a6bff", "#38e0c8", "#4f9dff"), Paleta.Hex("#ff4d2e", "#ff8a3d", "#ffc857", "#ff5e7a", "#ff3d6e"), Paleta.Hex("#7dff9b", "#2fd6a3", "#c8ff6b", "#3fc1ff", "#5affd8"), Paleta.Hex("#f2f4ff", "#c9d2ea", "#e9e2d8", "#b8c4dc", "#ffffff"), Paleta.Hex("#ff5fd2", "#b36bff", "#ff8ad8", "#7a5cff", "#ff4fa0") };
    public static Vector3[] PaletaDe(Cancion? c) => Fijas[Color] ?? c?.Paleta ?? Paleta.Propia;
    // disenos y escenas
    public static int Reproductor { get => Math.Clamp(Lee("reproductor", 0), 0, LetraViva.Reproductores.Length - 1); set => Pon("reproductor", value); } public static int Reloj { get => Math.Clamp(Lee("reloj", 0), 0, LetraViva.Relojes.Length - 1); set => Pon("reloj", value); }
    static string FueraTx { get => Lee("fuera", ""); set => Pon("fuera", value); } public static bool Sale(int e) => !FueraTx.Split(',').Contains(e.ToString()); static string vanDe = "?"; static List<int> van = new(); public static List<int> Escenas { get { string f = FueraTx; if (f != vanDe) { van = Enumerable.Range(0, LetraViva.Escenas.Length).Where(Sale).ToList(); vanDe = f; } return van; } }
    public static void PonEscena(int e, bool sale) { var f = FueraTx.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(); if (sale) f.Remove(e.ToString()); else if (Escenas.Count > 1) f.Add(e.ToString()); FueraTx = string.Join(",", f); } public static void SoloEscena(int e) => FueraTx = e < 0 ? "" : string.Join(",", Enumerable.Range(0, LetraViva.Escenas.Length).Where(x => x != e));
    // la PC que se maneja desde aqui: donde esta, como se llama y la llave que dio; y con que nombre secreto se presenta este telefono
    public static string PcDire { get => Lee("pcDire", ""); set => Pon("pcDire", value); } public static string PcNombre { get => Lee("pcNombre", ""); set => Pon("pcNombre", value); } public static string PcClave { get => Lee("pcClave", ""); set => Pon("pcClave", value); } public static string MiId { get => Lee("miId", ""); set => Pon("miId", value); }
    // lo demas
    public static bool Oir { get => Lee("oir", true); set { Pon("oir", value); Escucha.Revisa(); } } public static bool LetraRed { get => Lee("letraRed", true); set => Pon("letraRed", value); } public static float Retraso { get => Lee("retraso", 0f); set => Pon("retraso", value); } /* segundos: mas = la letra sale antes */ public static bool SoloMusica { get => Lee("soloMusica", true); set => Pon("soloMusica", value); } public static bool Ahorro { get => Lee("ahorro", true); set => Pon("ahorro", value); } public static bool Bolsillo { get => Lee("bolsillo", true); set => Pon("bolsillo", value); } public static bool Vista { get => Lee("vista", false); set => Pon("vista", value); } /* la ayuda de los gestos ya se enseno */
}

/// Como esta el telefono ahora: lo actualiza Vigia y lo miran todos para no gastar de mas.
static class Estado
{
    public static volatile bool Cargando, PocaBateria, Encendida = true; static Android.App.KeyguardManager? kg; public static bool Bloqueado => (kg ??= (Android.App.KeyguardManager)global::Android.App.Application.Context.GetSystemService(Context.KeyguardService)!).IsKeyguardLocked; public static bool ConClave => (kg ??= (Android.App.KeyguardManager)global::Android.App.Application.Context.GetSystemService(Context.KeyguardService)!).IsDeviceSecure;
    static Android.OS.PowerManager? pm; static Android.Media.AudioManager? am; public static bool Interactiva => (pm ??= (Android.OS.PowerManager)global::Android.App.Application.Context.GetSystemService(Context.PowerService)!).IsInteractive;
    /// Suena una llamada o se esta hablando: la musica no se pone delante.
    public static bool Llamada => (am ??= (Android.Media.AudioManager)global::Android.App.Application.Context.GetSystemService(Context.AudioService)!).Mode != Android.Media.Mode.Normal;
    /// Si la grafica del telefono llega (OpenGL ES 3.0). Si no, Aureola lo dice y no abre nada: mejor eso que una pantalla negra sobre el bloqueo.
    static int gl = -1; public static bool Grafica { get { if (gl < 0) { try { gl = ((Android.App.ActivityManager)global::Android.App.Application.Context.GetSystemService(Context.ActivityService)!).DeviceConfigurationInfo!.ReqGlEsVersion >= 0x30000 ? 1 : 0; } catch (Exception) { gl = 1; } } return gl == 1; } }
    /// Lo mismo, preguntado como mucho cuatro veces por segundo: para quien pinta.
    public static bool BloqueadoR { get { double a = Oido.Reloj; if (a - blEn > 0.25) { blEn = a; bl = Bloqueado; } return bl; } } static double blEn = -9; static volatile bool bl;
    /// Con bateria baja y sin cargar, nada de lo que se abre solo se abre ni se pinta.
    public static bool Ahorrando => PocaBateria && !Cargando && Ajustes.Ahorro;
    public static void Mirar() { var c = global::Android.App.Application.Context; using var f = new IntentFilter(Intent.ActionBatteryChanged); var i = c.RegisterReceiver(null, f); if (i != null) { int n = i.GetIntExtra("level", 50), m = i.GetIntExtra("scale", 100); Cargando = i.GetIntExtra("plugged", 0) != 0; PocaBateria = n * 100 / Math.Max(1, m) <= 15 || ((Android.OS.PowerManager)c.GetSystemService(Context.PowerService)!).IsPowerSaveMode; } }
}
