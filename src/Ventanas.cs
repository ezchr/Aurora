using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace Aureola;

static class Win
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetLong(nint h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetLong(nint h, int i, nint v);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(nint h, uint k, byte a, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetProp(nint h, string n, nint v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, char[] s, int n);
    /// En las pruebas ninguna ventana se lleva el foco: el usuario puede estar usando la de verdad.
    public static bool SinFoco; [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool si); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h, uint f);
    /// Esta cambiando de ventana a proposito? Solo se mira si estan pulsadas Alt, Windows, Tab o los botones del raton.
    public static bool Cambiando() { foreach (int k in new[] { 0x12, 0x5B, 0x5C, 0x09, 0x01, 0x02 }) if ((GetAsyncKeyState(k) & 0x8000) != 0) return true; return false; }
    public static bool MismaPantalla(nint a, nint b) => MonitorFromWindow(a, 2) == MonitorFromWindow(b, 2);
    /// Recupera el teclado cuando otro programa se lo llevo sin que nadie lo pidiera.
    public static void Reclamar(nint h) { nint f = GetForegroundWindow(); uint o = f == 0 ? 0 : GetWindowThreadProcessId(f, out _), yo = GetCurrentThreadId(); bool j = o != 0 && o != yo && AttachThreadInput(yo, o, true); try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (j) AttachThreadInput(yo, o, false); } }
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h); [DllImport("user32.dll")] public static extern bool BringWindowToTop(nint h); [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint c); [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(nint h, uint a);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int c);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(nint h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] public static extern bool PrintWindow(nint h, nint dc, uint f);
    [DllImport("user32.dll")] public static extern bool PostMessageW(nint h, uint m, nint w, nint l);
    /// Foto de una ventana propia, aunque este fuera de la pantalla.
    public static void Foto(nint h, string f) { GetWindowRect(h, out var r); using var b = new Bitmap(r.R - r.L, r.B - r.T); using (var g = Graphics.FromImage(b)) { nint dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(f); }
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint h, int a, ref int v, int n);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct Pos { public nint H, Tras; public int X, Y, W, Al; public uint F; }
}

/// Ventana sin marco y sin fondo: lo que no se dibuja no existe, y los clics la atraviesan.
public sealed class Capa : Form
{
    readonly bool encima; bool pasa = true, delante; public Action<Point> Pulsa, Mueve, Suelta, Derecho; public Action<int, bool> Gira;
    public Capa(bool encima, Rectangle r) { this.encima = encima; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Aureola"; Bounds = r; }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style = unchecked((int)0x80000000); c.ExStyle = 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x08000000 | (encima ? 8 : 0); return c; } }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); Win.SetLayeredWindowAttributes(Handle, 0, 255, 2); Win.SetProp(Handle, "NonRudeHWND", 1); // cubre la pantalla, pero no es un juego: que Windows no calle los avisos
        if (!encima) Win.SetLong(Handle, -8, Win.FindWindow("Progman", null)); // hija del escritorio: sigue ahi con Win+D
    }
    public void Atravesar(bool si) { if (si == pasa) return; pasa = si; nint x = Win.GetLong(Handle, -20); Win.SetLong(Handle, -20, si ? x | 0x20 : x & ~0x20); Cursor = si ? Cursors.Default : Cursors.Hand; }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x46 && !encima && !delante) unsafe { var p = (Win.Pos*)m.LParam; p->Tras = 1; p->F &= ~4u; } // siempre detras de las demas ventanas
        if (m.Msg == 0x21) { m.Result = 3; return; } // no robar el foco al pulsar
        base.WndProc(ref m);
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint tras, int x, int y, int w, int al, uint f);
    /// Al frente de todo, o de vuelta a su sitio detras de las ventanas.
    /// Mientras dura, su duena es el telon: Windows mantiene siempre a una ventana por encima de su duena, aunque se pulse el telon.
    /// Las que van encima de todo a veces dejan de estarlo porque otro programa las baja: se vuelven a subir.
    public void Sostener() { if ((encima || delante) && Visible && (Win.GetLong(Handle, -20) & 8) == 0) SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); }
    public void Delante(nint telon)
    {
        bool si = telon != 0; if (si) { delante = true; Win.SetLong(Handle, -8, telon); SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); return; } if (!delante) return; Win.SetLong(Handle, -8, encima ? 0 : Win.FindWindow("Progman", null));
        if (!encima) SetWindowPos(Handle, -2, 0, 0, 0, 0, 0x13); delante = false; SetWindowPos(Handle, encima ? -1 : 1, 0, 0, 0, 0, 0x13);
    }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Pulsa?.Invoke(e.Location); else if (e.Button == MouseButtons.Right) Derecho?.Invoke(PointToScreen(e.Location)); }
    protected override void OnMouseWheel(MouseEventArgs e) => Gira?.Invoke(e.Delta, (ModifierKeys & Keys.Shift) != 0);
    protected override void OnMouseMove(MouseEventArgs e) => Mueve?.Invoke(e.Location);
    protected override void OnMouseUp(MouseEventArgs e) => Suelta?.Invoke(e.Location);
}

/// Ventana normal cuyo contenido lo dibuja una Hoja.
public sealed class VentanaHoja : Form
{
    public readonly Hoja P; public readonly nint Asa; public float Esc { get; } public volatile bool Abierta;
    public VentanaHoja(Hoja p, Icon ico, int lejos)
    {
        P = p; Text = p.Titulo; Icon = ico; bool suelta = p.Menu; ShowInTaskbar = lejos == 0 && !suelta; FormBorderStyle = suelta ? FormBorderStyle.None : FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; KeyPreview = true; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); var a = Screen.PrimaryScreen.WorkingArea;
        Asa = Handle; int si = 1; Win.DwmSetWindowAttribute(Asa, 20, ref si, 4); float e = DeviceDpi / 96f; Esc = Math.Min(e, (a.Height - 48f) / p.Al); ClientSize = new Size((int)(p.An * Esc), (int)(p.Al * Esc)); Location = p is Panel ? new Point(a.Right - Width - 24 + lejos, Math.Max(a.Top, a.Bottom - Height - 24)) : new Point(a.Left + (a.Width - Width) / 2 + lejos, a.Top + Math.Max(0, (a.Height - Height) / 2));
        if (suelta) { int re = 1, nada = unchecked((int)0xFFFFFFFE); Win.DwmSetWindowAttribute(Asa, 33, ref re, 4); Win.DwmSetWindowAttribute(Asa, 34, ref nada, 4); if (!Win.SinFoco && !p.Fija) Deactivate += (_, _) => P.Recoge(); } // sale del reproductor como un menu: al pulsar fuera, se cierra
        if (lejos > 0) { MinimizeBox = false; } VisibleChanged += (_, _) => Abierta = Visible && WindowState != FormWindowState.Minimized; Resize += (_, _) => Abierta = Visible && WindowState != FormWindowState.Minimized;
    }
    protected override bool ShowWithoutActivation => Win.SinFoco; public void Abrir() { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; if (Left < 10000 && !Win.SinFoco) Activate(); }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x00200000 | (Win.SinFoco ? 0x08000000 : 0); return c; } }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason is not (CloseReason.ApplicationExitCall or CloseReason.WindowsShutDown)) { e.Cancel = true; Hide(); } base.OnFormClosing(e); }
    void R(MouseEventArgs e) => P.Vivo = new(e.X / Esc, e.Y / Esc);
    protected override void OnMouseMove(MouseEventArgs e) => R(e);
    protected override void OnMouseDown(MouseEventArgs e) { R(e); if (e.Button == MouseButtons.Left) { P.Abajo = true; P.Clics.Enqueue(new(e.X / Esc, e.Y / Esc)); Capture = true; } }
    protected override void OnMouseUp(MouseEventArgs e) { R(e); P.Abajo = false; }
    protected override void OnMouseWheel(MouseEventArgs e) => System.Threading.Interlocked.Add(ref P.Rueda, e.Delta);
    protected override void OnMouseLeave(EventArgs e) { if (!P.Abajo) P.Vivo = new(-1, -1); }
    protected override void OnKeyPress(KeyPressEventArgs e) { if (e.KeyChar == 22) { try { foreach (char c in Clipboard.GetText()) if (!char.IsControl(c)) P.Teclas.Enqueue(c); } catch (ExternalException) { } } else P.Teclas.Enqueue(e.KeyChar); e.Handled = true; }
}

/// El fondo traido al frente: tapa iconos, ventanas y barra de tareas. Se queda con el teclado y el raton para que nada llegue a lo que hay debajo.
public sealed class Telon : Form
{
    public Action<Keys> Tecla; public Action Salir; Point quieto; DateTime movido = DateTime.UtcNow; bool sinRaton;
    public Telon(Rectangle r) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Aureola al frente"; Bounds = r; KeyPreview = true; SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style = unchecked((int)0x80000000); c.ExStyle = 0x00200000 | 0x80 | 8 | (Win.SinFoco ? 0x08000000 : 0); return c; } }
    protected override bool ShowWithoutActivation => Win.SinFoco;
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) Salir?.Invoke(); else Tecla?.Invoke(k); return true; }
    protected override void OnMouseDoubleClick(MouseEventArgs e) => Salir?.Invoke();
    protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason is not (CloseReason.ApplicationExitCall or CloseReason.WindowsShutDown)) { e.Cancel = true; Salir?.Invoke(); } base.OnFormClosing(e); }
    /// Con el raton quieto tres segundos, la flecha desaparece.
    public void Mirar(bool puesto, Point p) { if (p != quieto) { quieto = p; movido = DateTime.UtcNow; } bool si = puesto && (DateTime.UtcNow - movido).TotalSeconds > 3; if (si == sinRaton) return; sinRaton = si; if (si) Cursor.Hide(); else Cursor.Show(); }
}

/// La capa que va detras de los iconos y delante del fondo de Windows.
public sealed class CapaFondo : Form
{
    [DllImport("user32.dll")] static extern nint SetParent(nint h, nint p); [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint tras, int x, int y, int w, int al, uint f); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowEx(nint p, nint d, string c, string t); [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint f, uint ms, out nint r); [DllImport("user32.dll")] static extern nint GetWindow(nint h, uint c); [DllImport("user32.dll")] static extern nint GetParent(nint h);
    delegate bool Mira(nint h, nint l); [DllImport("user32.dll")] static extern bool EnumWindows(Mira f, nint l);
    public CapaFondo(Rectangle r, bool lejos)
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Aureola fondo"; Bounds = r; nint h = Handle, pm = Win.FindWindow("Progman", null); Win.SetLayeredWindowAttributes(h, 0, 255, 2); var vi = SystemInformation.VirtualScreen; int x = r.X - vi.X + (lejos ? 12000 : 0), y = r.Y - vi.Y;
        SendMessageTimeoutW(pm, 0x052C, 0xD, 1, 0, 1000, out _); nint def = FindWindowEx(pm, 0, "SHELLDLL_DefView", null);
        iconos = def; Win.SetLong(h, -16, 0x40000000); // tiene que ser hija de verdad para respetar el orden
        if (def != 0) { SetParent(h, pm); SetWindowPos(h, def, x, y, r.Width, r.Height, 0x10); } // Windows 11 actual: justo debajo de los iconos
        else { nint w = 0; EnumWindows((q, _) => { if (FindWindowEx(q, 0, "SHELLDLL_DefView", null) != 0) w = FindWindowEx(0, q, "WorkerW", null); return true; }, 0); if (w != 0) { SetParent(h, w); SetWindowPos(h, 0, x, y, r.Width, r.Height, 0x14); } else Diario.Apuntar("fondo: no encuentro el escritorio"); }
    }
    readonly nint iconos;
    /// Si algo la subio por delante de los iconos, la devuelve a su sitio.
    public void Asentar() { if (iconos == 0) return; for (nint q = GetWindow(Handle, 3); q != 0; q = GetWindow(q, 3)) if (q == iconos) return; SetWindowPos(Handle, iconos, 0, 0, 0, 0, 0x13); }
    /// Que hay de arriba a abajo dentro del escritorio (para comprobar que los iconos quedan delante).
    public string Orden() { var s = new System.Text.StringBuilder(); for (nint q = GetWindow(GetWindow(Handle, 0), 0); q != 0; q = GetWindow(q, 2)) { var c = new char[64]; int n = Win.GetClassName(q, c, 64); s.Append(q == Handle ? "[AUREOLA] " : new string(c, 0, n) + " "); } return s.ToString(); }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style = unchecked((int)0x80000000); c.ExStyle = 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x08000000; return c; } }
    protected override void OnPaintBackground(PaintEventArgs e) { }
}

/// Atajos de teclado que valen en cualquier programa.
sealed class Atajos : NativeWindow, IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h, int id, uint mod, uint k); [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id); readonly Action<int> f;
    public Atajos(Action<int> f) { this.f = f; CreateHandle(new CreateParams()); uint[] k = { 'A', 'B', 'L', 'K', 'F' }; for (int i = 0; i < 5; i++) if (!RegisterHotKey(Handle, i, 0x4003, k[i])) Diario.Apuntar("atajo ocupado: Ctrl+Alt+" + (char)k[i]); }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) f((int)m.WParam); base.WndProc(ref m); }
    public void Dispose() { for (int i = 0; i < 5; i++) UnregisterHotKey(Handle, i); DestroyHandle(); }
}

sealed class Pausa : IDisposable
{   // despertador de precision: esperar 10 ms sin dar vueltas
    [DllImport("kernel32.dll")] static extern nint CreateWaitableTimerExW(nint a, nint n, uint f, uint acc); [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(nint h, ref long t, int p, nint c, nint d, bool r); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h, uint ms); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    readonly nint h = CreateWaitableTimerExW(0, 0, 2, 0x1F0003); public void Dormir(double s) { long t = -(long)(s * 1e7); if (h != 0 && SetWaitableTimer(h, ref t, 0, 0, 0, false)) WaitForSingleObject(h, 100); else System.Threading.Thread.Sleep(1); } public void Dispose() => CloseHandle(h);
}

/// Una superficie dibujable compuesta por Windows con transparencia de verdad.
public sealed class Lienzo : IDisposable
{
    readonly ID3D11Device dev; public readonly IDXGISwapChain1 Sc; public readonly IDCompositionVisual Vis; ID3D11RenderTargetView rtv; ID2D1Bitmap1 des; public int W, H;
    public Lienzo(ID3D11Device dev, IDXGIFactory2 fab, IDCompositionDevice dc, int w, int h)
    {
        this.dev = dev; W = w; H = h; Sc = fab.CreateSwapChainForComposition(dev, new SwapChainDescription1((uint)w, (uint)h, Format.B8G8R8A8_UNorm, false, Usage.RenderTargetOutput, 2, Scaling.Stretch, SwapEffect.FlipSequential, Vortice.DXGI.AlphaMode.Premultiplied, SwapChainFlags.None));
        Vis = dc.CreateVisual(); Vis.SetContent(Sc).CheckError();
    }
    public ID3D11RenderTargetView Rtv { get { if (rtv == null) { using var t = Sc.GetBuffer<ID3D11Texture2D>(0); rtv = dev.CreateRenderTargetView(t); } return rtv; } }
    public ID2D1Bitmap1 Des(Dibujo d) { if (des == null) { using var s = Sc.GetBuffer<IDXGISurface>(0); des = d.Destino(s); } return des; }
    // Algunos controladores (NVIDIA) no dejan ensenar dos ventanas con menos de un milisegundo entre una y otra, y esa espera la hacen dando vueltas: con cinco ventanas, casi todo el gasto era ese.
    // Si aqui pasa, se espera durmiendo. Donde no pasa, no se espera nada. Solo se usa desde el hilo que dibuja.
    static readonly Pausa pausa = new(); static long ultima; static int sospechas; static bool frena; public static bool Frena => frena;
    public void Mostrar()
    {
        double van = System.Diagnostics.Stopwatch.GetElapsedTime(ultima).TotalMilliseconds; if (frena && van < 0.95) pausa.Dormir((1.02 - van) / 1000); long a = System.Diagnostics.Stopwatch.GetTimestamp(); Sc.Present(0).CheckError(); ultima = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!frena && van < 0.6) { double tardo = (ultima - a) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (Math.Abs(van + tardo - 1) < 0.12) { if (++sospechas > 40) frena = true; } else if (sospechas > 0) sospechas--; }
    }
    public void Tam(int w, int h) { if (w == W && h == H) return; rtv?.Dispose(); rtv = null; des?.Dispose(); des = null; dev.ImmediateContext.OMSetRenderTargets((ID3D11RenderTargetView)null); Sc.ResizeBuffers(2, (uint)w, (uint)h, Format.B8G8R8A8_UNorm, SwapChainFlags.None).CheckError(); W = w; H = h; }
    public void Dispose() { rtv?.Dispose(); des?.Dispose(); Vis.Dispose(); Sc.Dispose(); }
}
