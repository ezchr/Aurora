using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Aureola;

/// OpenGL ES 3.0 y EGL, llamados directamente: sin pasar por Java en cada cuadro.
static unsafe class G
{
    const string L = "libGLESv3.so";
    public const uint COLOR_BUFFER_BIT = 0x4000, TRIANGLES = 4, BLEND = 0x0BE2, SCISSOR_TEST = 0x0C11, ONE = 1, ONE_MINUS_SRC_ALPHA = 0x0303, TEXTURE_2D = 0x0DE1, TEXTURE0 = 0x84C0, RGBA = 0x1908, RED = 0x1903, RGBA8 = 0x8058, R16F = 0x822D, UNSIGNED_BYTE = 0x1401, HALF_FLOAT = 0x140B, FLOAT = 0x1406,
        MIN_FILTER = 0x2801, MAG_FILTER = 0x2800, WRAP_S = 0x2802, WRAP_T = 0x2803, LINEAR = 0x2601, LINEAR_MIPMAP_LINEAR = 0x2703, CLAMP = 0x812F, REPEAT = 0x2901, MIRROR = 0x8370, ARRAY_BUFFER = 0x8892, STREAM_DRAW = 0x88E0, VERTEX_SHADER = 0x8B31, FRAGMENT_SHADER = 0x8B30, COMPILE_STATUS = 0x8B81, LINK_STATUS = 0x8B82, UNPACK_ALIGNMENT = 0x0CF5, RENDERER = 0x1F01, FRAMEBUFFER = 0x8D40, COLOR_ATTACHMENT0 = 0x8CE0;
    [DllImport(L)] public static extern void glClearColor(float r, float g, float b, float a); [DllImport(L)] public static extern void glClear(uint m); [DllImport(L)] public static extern void glViewport(int x, int y, int w, int h); [DllImport(L)] public static extern void glScissor(int x, int y, int w, int h); [DllImport(L)] public static extern void glEnable(uint c); [DllImport(L)] public static extern void glDisable(uint c); [DllImport(L)] public static extern void glBlendFunc(uint s, uint d); [DllImport(L)] public static extern uint glGetError(); [DllImport(L)] public static extern void glFinish(); [DllImport(L)] public static extern void glFlush(); [DllImport(L)] static extern nint glGetString(uint n);
    [DllImport(L)] static extern void glGenTextures(int n, uint* t); [DllImport(L)] static extern void glDeleteTextures(int n, uint* t); [DllImport(L)] public static extern void glBindTexture(uint d, uint t); [DllImport(L)] public static extern void glActiveTexture(uint t); [DllImport(L)] public static extern void glTexParameteri(uint d, uint p, int v); [DllImport(L)] public static extern void glTexImage2D(uint d, int n, int fi, int w, int h, int b, uint f, uint t, nint p); [DllImport(L)] public static extern void glTexSubImage2D(uint d, int n, int x, int y, int w, int h, uint f, uint t, nint p); [DllImport(L)] public static extern void glTexStorage2D(uint d, int n, uint f, int w, int h); [DllImport(L)] public static extern void glGenerateMipmap(uint d); [DllImport(L)] public static extern void glPixelStorei(uint p, int v);
    [DllImport(L)] static extern void glGenBuffers(int n, uint* b); [DllImport(L)] static extern void glDeleteBuffers(int n, uint* b); [DllImport(L)] public static extern void glBindBuffer(uint d, uint b); [DllImport(L)] public static extern void glBufferData(uint d, nint n, nint p, uint u); [DllImport(L)] static extern void glGenVertexArrays(int n, uint* a); [DllImport(L)] static extern void glDeleteVertexArrays(int n, uint* a); [DllImport(L)] public static extern void glBindVertexArray(uint a); [DllImport(L)] public static extern void glVertexAttribPointer(uint i, int n, uint t, byte norm, int paso, nint p); [DllImport(L)] public static extern void glEnableVertexAttribArray(uint i); [DllImport(L)] public static extern void glVertexAttribDivisor(uint i, uint d); [DllImport(L)] public static extern void glDrawArrays(uint m, int a, int n); [DllImport(L)] public static extern void glDrawArraysInstanced(uint m, int a, int n, int k);
    [DllImport(L)] static extern uint glCreateShader(uint t); [DllImport(L)] static extern void glShaderSource(uint s, int n, byte** p, int* l); [DllImport(L)] static extern void glCompileShader(uint s); [DllImport(L)] static extern void glGetShaderiv(uint s, uint p, int* v); [DllImport(L)] static extern void glGetShaderInfoLog(uint s, int m, int* l, byte* b); [DllImport(L)] static extern void glDeleteShader(uint s); [DllImport(L)] static extern uint glCreateProgram(); [DllImport(L)] static extern void glAttachShader(uint p, uint s); [DllImport(L)] static extern void glLinkProgram(uint p); [DllImport(L)] static extern void glGetProgramiv(uint p, uint q, int* v); [DllImport(L)] static extern void glGetProgramInfoLog(uint p, int m, int* l, byte* b); [DllImport(L)] public static extern void glUseProgram(uint p); [DllImport(L)] public static extern void glDeleteProgram(uint p); [DllImport(L)] public static extern int glGetUniformLocation(uint p, [MarshalAs(UnmanagedType.LPStr)] string n); [DllImport(L)] public static extern void glUniform1i(int l, int v); [DllImport(L)] public static extern void glUniform4fv(int l, int n, float* v); [DllImport(L)] public static extern void glUniform2f(int l, float a, float b);
    [DllImport(L)] static extern void glGenFramebuffers(int n, uint* f); [DllImport(L)] static extern void glDeleteFramebuffers(int n, uint* f); [DllImport(L)] public static extern void glBindFramebuffer(uint d, uint f); [DllImport(L)] public static extern void glFramebufferTexture2D(uint d, uint a, uint t, uint x, int n); [DllImport(L)] public static extern void glReadPixels(int x, int y, int w, int h, uint f, uint t, nint p);
    public static uint Textura() { uint t; glGenTextures(1, &t); return t; } public static void Quita(ref uint t) { if (t == 0) return; uint x = t; glDeleteTextures(1, &x); t = 0; }
    public static uint Bufer() { uint t; glGenBuffers(1, &t); return t; } public static void QuitaBufer(uint x) => glDeleteBuffers(1, &x); public static uint Vao() { uint t; glGenVertexArrays(1, &t); return t; } public static void QuitaVao(uint x) => glDeleteVertexArrays(1, &x);
    public static uint Marco() { uint t; glGenFramebuffers(1, &t); return t; } public static void QuitaMarco(uint x) => glDeleteFramebuffers(1, &x); public static string Tarjeta => Marshal.PtrToStringAnsi(glGetString(RENDERER)) ?? "?";

    static uint Sombra(uint tipo, string src)
    {
        var b = Encoding.UTF8.GetBytes(src); uint s = glCreateShader(tipo); fixed (byte* p = b) { byte* q = p; int n = b.Length; glShaderSource(s, 1, &q, &n); } glCompileShader(s); int ok; glGetShaderiv(s, COMPILE_STATUS, &ok); if (ok != 0) return s;
        var l = new byte[4096]; int k; fixed (byte* p = l) glGetShaderInfoLog(s, l.Length, &k, p); glDeleteShader(s); throw new Exception("sombreador: " + Encoding.UTF8.GetString(l, 0, Math.Max(0, k)));
    }
    public static uint Programa(string vs, string fs)
    {
        uint a = Sombra(VERTEX_SHADER, vs), b; try { b = Sombra(FRAGMENT_SHADER, fs); } catch { glDeleteShader(a); throw; } uint p = glCreateProgram(); glAttachShader(p, a); glAttachShader(p, b); glLinkProgram(p); glDeleteShader(a); glDeleteShader(b); int ok; glGetProgramiv(p, LINK_STATUS, &ok); if (ok != 0) return p;
        var l = new byte[4096]; int k; fixed (byte* q = l) glGetProgramInfoLog(p, l.Length, &k, q); glDeleteProgram(p); throw new Exception("programa: " + Encoding.UTF8.GetString(l, 0, Math.Max(0, k)));
    }
    public const string Cabeza = "#version 300 es\nprecision highp float; precision highp int; precision highp sampler2D;\n", Entera = Cabeza + "void main() { vec2 u = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2)); gl_Position = vec4(u * 2.0 - 1.0, 0.0, 1.0); }\n";
    static readonly Dictionary<string, string> textos = new();
    public static string Lee(string f)
    {
#if PRUEBAS
        var fu = Path.Combine(Diario.Carpeta, "sombras", f); if (File.Exists(fu)) return File.ReadAllText(fu).Replace("\r", "");
#endif
        lock (textos) { if (textos.TryGetValue(f, out var s)) return s; using var r = new StreamReader(typeof(G).Assembly.GetManifestResourceStream(f)!); return textos[f] = r.ReadToEnd().Replace("\r", ""); }
    }
}

/// EGL: el enlace entre OpenGL y una superficie de Android.
static unsafe class Egl
{
    const string L = "libEGL.so"; public static nint Dpy; static nint cfg, cfgT; static readonly object k = new();
    [DllImport(L)] static extern nint eglGetDisplay(nint n); [DllImport(L)] static extern int eglInitialize(nint d, out int a, out int b); [DllImport(L)] static extern int eglChooseConfig(nint d, int* at, nint* c, int n, out int k); [DllImport(L)] static extern nint eglCreateContext(nint d, nint c, nint s, int* at); [DllImport(L)] static extern nint eglCreateWindowSurface(nint d, nint c, nint w, int* at); [DllImport(L)] static extern nint eglCreatePbufferSurface(nint d, nint c, int* at); [DllImport(L)] public static extern int eglMakeCurrent(nint d, nint a, nint b, nint c); [DllImport(L)] public static extern int eglSwapBuffers(nint d, nint s); [DllImport(L)] public static extern int eglDestroySurface(nint d, nint s); [DllImport(L)] public static extern int eglDestroyContext(nint d, nint c); [DllImport(L)] public static extern int eglSwapInterval(nint d, int n); [DllImport(L)] public static extern int eglGetError(); [DllImport(L)] static extern int eglReleaseThread(); [DllImport(L)] static extern int eglGetConfigAttrib(nint d, nint c, int a, out int v);
    [DllImport("libandroid.so")] static extern nint ANativeWindow_fromSurface(nint env, nint s); [DllImport("libandroid.so")] public static extern void ANativeWindow_release(nint w); [DllImport("libandroid.so")] static extern int ANativeWindow_setBuffersGeometry(nint w, int an, int al, int f);
    static void Abrir()
    {
        lock (k)
        {
            if (Dpy != 0) return; var d = eglGetDisplay(0); if (eglInitialize(d, out _, out _) == 0) throw new Exception("EGL no arranca"); nint Elige(int alfa, int es) { int* at = stackalloc int[] { 0x3040, es, 0x3033, 0x5, 0x3024, 8, 0x3023, 8, 0x3022, 8, 0x3021, alfa, 0x3038 }; var c = stackalloc nint[32]; if (eglChooseConfig(d, at, c, 32, out int n) == 0 || n < 1) return 0; for (int i = 0; i < n; i++) { eglGetConfigAttrib(d, c[i], 0x3021, out int a); eglGetConfigAttrib(d, c[i], 0x3024, out int r); eglGetConfigAttrib(d, c[i], 0x3031, out int m); if (a == alfa && r == 8 && m == 0) return c[i]; } return c[0]; }
            cfgT = Elige(8, 0x40); if (cfgT == 0) cfgT = Elige(8, 4); cfg = cfgT; if (cfgT == 0) throw new Exception("sin OpenGL ES 3"); Dpy = d;
        }
    }
    public static nint Contexto(nint comparte) { Abrir(); int* at = stackalloc int[] { 0x3098, 3, 0x3038 }; var c = eglCreateContext(Dpy, cfg, comparte, at); if (c == 0) throw new Exception("sin contexto: 0x" + eglGetError().ToString("x")); return c; }
    public static nint Chica() { int* at = stackalloc int[] { 0x3057, 1, 0x3056, 1, 0x3038 }; return eglCreatePbufferSurface(Dpy, cfg, at); }
    public static nint Ventana(Android.Views.Surface s, out nint w) { w = ANativeWindow_fromSurface(Android.Runtime.JNIEnv.Handle, s.Handle); if (w == 0) return 0; int* at = stackalloc int[] { 0x3038 }; var e = eglCreateWindowSurface(Dpy, cfg, w, at); if (e == 0) { ANativeWindow_release(w); w = 0; } return e; }
    public static bool Usar(nint sup, nint ctx) => eglMakeCurrent(Dpy, sup, sup, ctx) != 0; public static void Dejar() { eglMakeCurrent(Dpy, 0, 0, 0); eglReleaseThread(); }
}

/// Compila los sombreadores en otro hilo, con un contexto que comparte con el que pinta: cambiar de escena no da tirones.
public sealed class Taller : IDisposable
{
    readonly System.Collections.Concurrent.BlockingCollection<(string K, Func<string> F)> cola = new(); readonly System.Collections.Concurrent.ConcurrentDictionary<string, uint> hechos = new(); readonly HashSet<string> pedidos = new(); readonly nint ctx, sup; readonly System.Threading.Thread hilo;
    public Taller(nint comparte)
    {
        ctx = Egl.Contexto(comparte); sup = Egl.Chica(); hilo = new(() => { try { if (!Egl.Usar(sup, ctx)) throw new Exception("taller: 0x" + Egl.eglGetError().ToString("x")); foreach (var (k, f) in cola.GetConsumingEnumerable()) { try { string s = f(); uint p; if (s[0] == '@') { int i = s.IndexOf('@', 1); p = G.Programa(s[1..i], s[(i + 1)..]); } else p = G.Programa(G.Entera, s); G.glFinish(); hechos[k] = p; } catch (Exception e) { Diario.Apuntar("sombra " + k, e); hechos[k] = 0; } } } catch (Exception e) { Diario.Apuntar("taller", e); } finally { Egl.Dejar(); Egl.eglDestroySurface(Egl.Dpy, sup); Egl.eglDestroyContext(Egl.Dpy, ctx); } }) { IsBackground = true, Name = "sombras" }; hilo.Start();
    }
    /// El programa, o 0 si todavia se esta haciendo.
    public uint Dame(string k, Func<string> f) { if (hechos.TryGetValue(k, out var p)) return p; if (pedidos.Add(k)) cola.Add((k, f)); return 0; }
    public bool Listo(string k) => hechos.ContainsKey(k); public void Dispose() => cola.CompleteAdding();
}

/// Lo que falla se apunta en el registro del telefono y en un archivo corto, sin titulos ni nada del usuario.
static class Diario
{
    public static string Carpeta = ""; static readonly object k = new(); static string ultimo = ""; static int veces;
    public static void Apuntar(string que, Exception e) => Apuntar(que + ": " + e.GetType().Name + " " + e.Message + (e.StackTrace is { } s ? " @ " + s.Split('\n')[0].Trim() : ""));
    public static void Apuntar(string que) { Android.Util.Log.Warn("Aureola", que); lock (k) { if (que == ultimo && ++veces > 3) return; if (que != ultimo) { ultimo = que; veces = 0; } if (Carpeta == "") return; try { var f = Path.Combine(Carpeta, "diario.txt"); if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:MM-dd HH:mm:ss} {que}\n"); } catch (IOException) { } } }
}
