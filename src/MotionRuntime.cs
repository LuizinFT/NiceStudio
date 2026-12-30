using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace StudioChroma
{
    /// <summary>
    /// Animacoes Fluidas: anima a abertura e o fechamento das abas e docks do
    /// Roblox Studio com deslizamento em direcao a borda da tela e fade.
    /// A janela real do dock continua pertencendo ao Studio; o auxiliar apenas
    /// desenha uma captura temporaria em uma janela em camadas sem ativacao.
    /// </summary>
    internal static partial class MotionRuntime
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint LWA_ALPHA = 0x00000002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const uint GW_CHILD = 5;
        private const uint GW_HWNDNEXT = 2;
        private const uint GA_ROOT = 2;
        private const uint EVENT_OBJECT_SHOW = 0x8002;
        private const uint EVENT_OBJECT_HIDE = 0x8003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint PM_REMOVE = 0x0001;
        private const uint ULW_ALPHA = 2;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int WM_MOUSEACTIVATE = 0x0021;

        private const string PropConcealed = "NiceStudio.Motion.Concealed";
        private const string PropOrigEx = "NiceStudio.Motion.OrigEx";
        private const string PropWasLayered = "NiceStudio.Motion.WasLayered";
        private const string PropKey = "NiceStudio.Motion.Key";
        private const string PropAlpha = "NiceStudio.Motion.Alpha";
        private const string PropFlags = "NiceStudio.Motion.Flags";

        private const int DefaultDurationMs = 220;
        private const int DefaultDistancePercent = 100;
        // Cor de fundo da area de docks do Studio (tema escuro), usada como cortina
        // durante a abertura dos paineis.
        private const int DockBackground = unchecked((int)0xFF0B1E35);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int W, H; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLEND { public byte Op, Flags, Alpha, Format; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr Hwnd;
            public uint Message;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X, Y;
        }

        private delegate void WinEventDelegate(IntPtr hook, uint eventType, IntPtr hwnd, int idObject,
            int idChild, uint eventThread, uint eventTime);

        private delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int maxCount);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetWindowLongPtr64(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] private static extern int SetWindowLong32(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool SetProp(IntPtr hwnd, string name, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr GetProp(IntPtr hwnd, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr RemoveProp(IntPtr hwnd, string name);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr screen, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();
        [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG msg);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventDelegate proc, uint processId, uint threadId, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        internal sealed class MotionConfig
        {
            public int DurationMs = DefaultDurationMs;
            public int DistancePercent = DefaultDistancePercent;
            public bool Fade = true;
            public bool Slide = true;
            public bool AnimateOpen = true;
            public bool AnimateClose = true;
            public bool AnimateScriptTabs = false;
        }

        private static bool ParseBool(string value, bool fallback)
        {
            string v = (value ?? "").Trim().ToLowerInvariant();
            if (v == "1" || v == "true" || v == "sim" || v == "on" || v == "yes" || v == "si" || v == "oui" || v == "ja") return true;
            if (v == "0" || v == "false" || v == "nao" || v == "não" || v == "off" || v == "no" || v == "non" || v == "nein") return false;
            return fallback;
        }

        internal static MotionConfig ReadConfig(string path)
        {
            MotionConfig config = new MotionConfig();
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return config;
                foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = (rawLine ?? "").Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) ||
                        line.StartsWith(";", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal)) continue;
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split).Trim();
                    string value = line.Substring(split + 1).Trim();
                    if (key.Equals("DuracaoMs", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("DuraçãoMs", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("DurationMs", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("Duration", StringComparison.OrdinalIgnoreCase))
                    {
                        int ms;
                        if (int.TryParse(value.Replace("ms", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ms))
                            config.DurationMs = Math.Max(60, Math.Min(1500, ms));
                    }
                    else if (key.Equals("DistanciaPercent", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("DistânciaPercent", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("DistancePercent", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Distance", StringComparison.OrdinalIgnoreCase))
                    {
                        int percent;
                        if (int.TryParse(value.Replace("%", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out percent))
                            config.DistancePercent = Math.Max(0, Math.Min(150, percent));
                    }
                    else if (key.Equals("Desvanecer", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Desvanecimento", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Fade", StringComparison.OrdinalIgnoreCase))
                    {
                        config.Fade = ParseBool(value, true);
                    }
                    else if (key.Equals("Deslizar", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Deslizamento", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Slide", StringComparison.OrdinalIgnoreCase))
                    {
                        config.Slide = ParseBool(value, true);
                    }
                    else if (key.Equals("AnimarAbertura", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("AnimateOpen", StringComparison.OrdinalIgnoreCase))
                    {
                        config.AnimateOpen = ParseBool(value, true);
                    }
                    else if (key.Equals("AnimarAbasScripts", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("AnimateScriptTabs", StringComparison.OrdinalIgnoreCase))
                    {
                        config.AnimateScriptTabs = ParseBool(value, false);
                    }
                    else if (key.Equals("AnimarFechamento", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("AnimateClose", StringComparison.OrdinalIgnoreCase))
                    {
                        config.AnimateClose = ParseBool(value, true);
                    }
                }
            }
            catch { }
            return config;
        }

        internal static void Run(int studioPid, string configPath, string markerPath)
        {
            bool created;
            string helperPidPath = ModRuntime.GetHelperPidPath("Motion", studioPid);
            using (Mutex instance = new Mutex(true, @"Local\NiceStudio.Motion." + studioPid.ToString(CultureInfo.InvariantCulture), out created))
            {
                if (!created) return;
                try
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(helperPidPath));
                        File.WriteAllText(helperPidPath, Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture), new UTF8Encoding(false));
                    }
                    catch { }
                    try { SetProcessDPIAware(); } catch { }
                    MotionEngine engine = new MotionEngine(studioPid, configPath, markerPath);
                    ScriptTabAnimator tabs = new ScriptTabAnimator(studioPid, configPath, markerPath);
                    Thread tabsThread = new Thread(tabs.Run);
                    tabsThread.IsBackground = true;
                    // UI Automation/COM roda em apartamento STA, isolado do Studio.
                    tabsThread.SetApartmentState(ApartmentState.STA);
                    tabsThread.Start();
                    try { engine.RunLoop(); }
                    finally { tabs.Stop(); tabsThread.Join(1500); }
                }
                catch (Exception ex)
                {
                    ModRuntime.Log("Animações Fluidas: falha no auxiliar do Studio PID " + studioPid + ": " + ex);
                }
                finally
                {
                    try { if (File.Exists(helperPidPath)) File.Delete(helperPidPath); } catch { }
                    try { instance.ReleaseMutex(); } catch { }
                }
            }
        }

        private static int PropToInt(IntPtr value)
        {
            return unchecked((int)value.ToInt64());
        }

        private static void RestoreFromProps(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            if (GetProp(hwnd, PropConcealed) == IntPtr.Zero) return;
            try
            {
                int originalEx = PropToInt(GetProp(hwnd, PropOrigEx));
                bool wasLayered = GetProp(hwnd, PropWasLayered) != IntPtr.Zero;
                uint key = unchecked((uint)PropToInt(GetProp(hwnd, PropKey)));
                byte alpha = (byte)PropToInt(GetProp(hwnd, PropAlpha));
                uint flags = unchecked((uint)PropToInt(GetProp(hwnd, PropFlags)));
                int current = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (wasLayered)
                {
                    if ((current & WS_EX_LAYERED) != 0 && flags != 0)
                        SetLayeredWindowAttributes(hwnd, key, alpha, flags);
                }
                else if (current != originalEx)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, originalEx);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
                }
            }
            catch { }
            RemoveProp(hwnd, PropConcealed);
            RemoveProp(hwnd, PropOrigEx);
            RemoveProp(hwnd, PropWasLayered);
            RemoveProp(hwnd, PropKey);
            RemoveProp(hwnd, PropAlpha);
            RemoveProp(hwnd, PropFlags);
        }

        private static void RestoreWindowTree(IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root)) return;
            List<IntPtr> windows = new List<IntPtr>();
            if (GetProp(root, PropConcealed) != IntPtr.Zero) windows.Add(root);
            EnumChildWindows(root, delegate(IntPtr child, IntPtr state)
            {
                if (GetProp(child, PropConcealed) != IntPtr.Zero) windows.Add(child);
                return true;
            }, IntPtr.Zero);
            foreach (IntPtr hwnd in windows) RestoreFromProps(hwnd);
        }

        /// <summary>Restaura estilos de qualquer painel deixado oculto pelo auxiliar (usado ao remover o mod).</summary>
        internal static void RestoreAllStudioWindows()
        {
            Process[] studios;
            try { studios = Process.GetProcessesByName("RobloxStudioBeta"); }
            catch { return; }
            foreach (Process studio in studios)
            {
                try
                {
                    studio.Refresh();
                    if (studio.HasExited) continue;
                    IntPtr window = ModRuntime.FindStudioMainWindow(studio.Id);
                    if (window == IntPtr.Zero) continue;
                    using (Mutex sync = new Mutex(false, @"Local\NiceStudio.Motion." + studio.Id.ToString(CultureInfo.InvariantCulture)))
                    {
                        bool owns = false;
                        try
                        {
                            try { owns = sync.WaitOne(1800); }
                            catch (AbandonedMutexException) { owns = true; }
                            RestoreWindowTree(window);
                        }
                        finally { if (owns) try { sync.ReleaseMutex(); } catch { } }
                    }
                }
                catch { }
                finally { studio.Dispose(); }
            }
        }

        // ------------------------------------------------------------------ helper state

        private sealed class LayoutInfo
        {
            public IntPtr Body, DockHost, Center;
            public Rectangle BodyRect;
        }

        private sealed class PendingEvent
        {
            public uint Type;
            public IntPtr Hwnd, Parent, GrandParent;
            public IntPtr[] Ancestors;
            public RECT Rect, ParentRect;
            public int ExStyle;
            public bool IsQt;
        }

        private sealed class CacheEntry
        {
            public IntPtr Hwnd;
            public Rectangle Rect;
            public int Width, Height;
            public int[] Pixels;
            public Bitmap Bitmap;
            public int[] Raw;
            public double VisibleAt;
        }

        private sealed class OpenCapture
        {
            public IntPtr Hwnd;
            public Rectangle Rect;
            public double Due;
            public double Started;
            public int Attempts;
            public bool NeedsCefDelay;
        }

        private enum Direction { Left = 0, Right = 1, Up = 2, Down = 3 }

        private sealed class MotionAnimation
        {
            public OverlayWindow Overlay;
            public IntPtr TargetHwnd;
            public Rectangle Rect;
            public int Width, Height;
            public Direction Direction;
            public int Distance;
            public bool Open;
            public double Start;
            public double Duration;
            public bool Fade;
            public bool Slide;
            public int[] Source;
            public int[] Frame;
            public int Background;
        }

        private sealed class OverlayWindow : Form
        {
            // A superficie em camadas precisa de um DIB de 32 bits com alfa
            // pre-multiplicado. Bitmap.GetHbitmap descarta o canal alfa e deixava
            // a janela totalmente transparente; por isso o DIB e criado direto.
            private IntPtr _screen, _memDc, _bitmap, _oldBitmap, _dib, _dibBits;
            private int[] _live;
            private int _width, _height;

            public OverlayWindow()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Size = new Size(1, 1);
                BackColor = Color.Black;
                Opacity = 1;
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    m.Result = (IntPtr)3; // MA_NOACTIVATE
                    return;
                }
                base.WndProc(ref m);
            }

            public void SetOwner(IntPtr owner)
            {
                IntPtr handle = Handle;
                if (IntPtr.Size == 8) SetWindowLongPtr64(handle, -8, owner);
                else SetWindowLong32(handle, -8, owner.ToInt32());
            }

            public void Prepare(int[] pixels, int width, int height)
            {
                ReleaseGdi();
                _width = width;
                _height = height;
                _live = pixels;
                _screen = GetDC(IntPtr.Zero);
                _memDc = CreateCompatibleDC(_screen);
                BITMAPINFOHEADER info = new BITMAPINFOHEADER();
                info.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                info.biWidth = width;
                info.biHeight = -height;
                info.biPlanes = 1;
                info.biBitCount = 32;
                info.biCompression = 0;
                _dib = CreateDIBSection(_memDc, ref info, 0, out _dibBits, IntPtr.Zero, 0);
                if (_dib == IntPtr.Zero)
                {
                    ReleaseGdi();
                    return;
                }
                _oldBitmap = SelectObject(_memDc, _dib);
                CopyLiveFrame();
            }

            private void CopyLiveFrame()
            {
                if (_dibBits == IntPtr.Zero || _live == null) return;
                int count = Math.Min(_live.Length, _width * _height);
                Marshal.Copy(_live, 0, _dibBits, count);
                GdiFlush();
            }

            public void Present(int x, int y, byte alpha, bool refreshFrame)
            {
                if (_memDc == IntPtr.Zero) return;
                if (refreshFrame) CopyLiveFrame();
                POINT pos = new POINT();
                pos.X = x; pos.Y = y;
                SIZE size = new SIZE();
                size.W = _width; size.H = _height;
                POINT src = new POINT();
                BLEND blend = new BLEND();
                blend.Op = 0; blend.Flags = 0; blend.Alpha = alpha; blend.Format = 1;
                UpdateLayeredWindow(Handle, _screen, ref pos, ref size, _memDc, ref src, 0, ref blend, (int)ULW_ALPHA);
                // O dono entre processos nao garante a ordem Z sobre o Studio; o overlay
                // precisa ficar no topo enquanto a animacao dura (ele e descartado no fim).
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                if (!IsWindowVisible(Handle)) ShowWindow(Handle, SW_SHOWNOACTIVATE);
            }

            private void ReleaseGdi()
            {
                _live = null;
                if (_memDc != IntPtr.Zero)
                {
                    if (_oldBitmap != IntPtr.Zero) { SelectObject(_memDc, _oldBitmap); _oldBitmap = IntPtr.Zero; }
                    if (_dib != IntPtr.Zero) { DeleteObject(_dib); _dib = IntPtr.Zero; }
                    if (_bitmap != IntPtr.Zero) { DeleteObject(_bitmap); _bitmap = IntPtr.Zero; }
                    DeleteDC(_memDc); _memDc = IntPtr.Zero;
                }
                _dibBits = IntPtr.Zero;
                if (_screen != IntPtr.Zero) { ReleaseDC(IntPtr.Zero, _screen); _screen = IntPtr.Zero; }
            }

            protected override void Dispose(bool disposing)
            {
                ReleaseGdi();
                base.Dispose(disposing);
            }
        }

        // ------------------------------------------------------------------ engine

        private sealed class MotionEngine
        {
            private readonly int _studioPid;
            private readonly string _configPath, _markerPath;
            private MotionConfig _config = new MotionConfig();
            private double _configWriteAt = -1;
            private DateTime _configWriteUtc = DateTime.MinValue;

            private IntPtr _mainWindow = IntPtr.Zero, _hook = IntPtr.Zero;
            private WinEventDelegate _hookProc;
            private LayoutInfo _layout;
            private double _nextLayoutSearch;

            private readonly List<PendingEvent> _pending = new List<PendingEvent>();
            private double _firstPendingAt, _lastPendingAt;
            private readonly Dictionary<IntPtr, CacheEntry> _cache = new Dictionary<IntPtr, CacheEntry>();
            private readonly List<OpenCapture> _pendingCaptures = new List<OpenCapture>();
            private readonly List<MotionAnimation> _animations = new List<MotionAnimation>();
            private double _nextCacheAt;
            private int _animationLogs;
            private bool _loggedNoLayout;

            public MotionEngine(int studioPid, string configPath, string markerPath)
            {
                _studioPid = studioPid;
                _configPath = configPath;
                _markerPath = markerPath;
            }

            private static double Now()
            {
                return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
            }

            private static Rectangle ToRect(RECT r)
            {
                return new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            }

            private static bool IsQtClass(string cls)
            {
                return !string.IsNullOrEmpty(cls) && cls.StartsWith("Qt", StringComparison.Ordinal) &&
                    cls.IndexOf("QWindow", StringComparison.Ordinal) >= 0;
            }

            private static bool IsQtWindow(IntPtr hwnd)
            {
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
                StringBuilder sb = new StringBuilder(128);
                GetClassName(hwnd, sb, sb.Capacity);
                return IsQtClass(sb.ToString());
            }

            private static string ClassNameOf(IntPtr hwnd)
            {
                StringBuilder sb = new StringBuilder(128);
                GetClassName(hwnd, sb, sb.Capacity);
                return sb.ToString();
            }

            private void PumpMessages()
            {
                MSG msg;
                while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            }

            private void ReloadConfigIfNeeded()
            {
                double now = Now();
                if (now < _configWriteAt) return;
                _configWriteAt = now + 0.5;
                try
                {
                    if (string.IsNullOrWhiteSpace(_configPath) || !File.Exists(_configPath)) return;
                    DateTime writeUtc = File.GetLastWriteTimeUtc(_configPath);
                    if (writeUtc == _configWriteUtc) return;
                    _config = ReadConfig(_configPath);
                    _configWriteUtc = writeUtc;
                }
                catch { }
            }

            public void RunLoop()
            {
                ModRuntime.Log("Animações Fluidas: auxiliar iniciado para o Roblox Studio PID " + _studioPid + ".");
                ReloadConfigIfNeeded();
                _hookProc = new WinEventDelegate(OnWinEvent);
                _hook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_HIDE, IntPtr.Zero, _hookProc,
                    (uint)_studioPid, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
                if (_hook == IntPtr.Zero)
                    ModRuntime.Log("Animações Fluidas: SetWinEventHook falhou (erro " + Marshal.GetLastWin32Error() + ").");
                double nextProcessCheck = 0;
                double nextMainCheck = 0;
                bool processAlive = true;
                try
                {
                    while (File.Exists(_markerPath) && processAlive)
                    {
                        PumpMessages();
                        double now = Now();
                        if (now >= nextProcessCheck)
                        {
                            nextProcessCheck = now + 0.25;
                            processAlive = ModRuntime.IsStudioProcessRunning(_studioPid);
                            if (!processAlive) break;
                        }

                        IntPtr main = _mainWindow;
                        if (main == IntPtr.Zero || !IsWindow(main) || now >= nextMainCheck)
                        {
                            nextMainCheck = now + 0.25;
                            main = ModRuntime.FindStudioMainWindow(_studioPid);
                        }
                        if (main == IntPtr.Zero)
                        {
                            if (_mainWindow != IntPtr.Zero || _animations.Count > 0 || _pendingCaptures.Count > 0)
                            {
                                CancelTransientState("janela do Studio indisponivel");
                                _mainWindow = IntPtr.Zero;
                                _layout = null;
                                ClearCache();
                                _pending.Clear();
                            }
                            Thread.Sleep(20);
                            continue;
                        }
                        if (main != _mainWindow)
                        {
                            if (_mainWindow != IntPtr.Zero) CancelTransientState("mudanca de janela do Studio");
                            _mainWindow = main;
                            _layout = null;
                            ClearCache();
                            _pending.Clear();
                            _nextLayoutSearch = 0;
                            _nextCacheAt = 0;
                        }

                        ReloadConfigIfNeeded();
                        RefreshLayoutIfNeeded();
                        ProcessPendingEvents();
                        ProcessPendingCaptures();
                        AdvanceAnimations();
                        RefreshCacheIfDue();
                        // Limita a composição a aproximadamente 60 FPS. O loop de 4 ms anterior
                        // mantinha captura/composição de milhares de pixels em até 250 FPS.
                        Thread.Sleep((_animations.Count > 0 || _pendingCaptures.Count > 0) ? 16 : 35);
                    }
                }
                finally
                {
                    CancelTransientState("encerramento do auxiliar");
                    if (_hook != IntPtr.Zero)
                    {
                        UnhookWinEvent(_hook);
                        _hook = IntPtr.Zero;
                    }
                    RestoreAllConcealedLocally();
                    ClearCache();
                    ModRuntime.Log("Animações Fluidas: auxiliar encerrado para o Roblox Studio PID " + _studioPid + ".");
                }
            }

            private void CancelTransientState(string reason)
            {
                _pending.Clear();
                _pendingCaptures.Clear();
                foreach (MotionAnimation animation in _animations)
                {
                    try { if (animation.Overlay != null) animation.Overlay.Dispose(); }
                    catch { }
                }
                _animations.Clear();
                RestoreAllConcealedLocally();
            }

            private void RestoreAllConcealedLocally()
            {
                // Limpa estilos deixados por versoes anteriores do auxiliar (WS_EX_LAYERED
                // aplicado aos paineis). As animacoes atuais nao alteram estilos do Studio.
                if (_mainWindow != IntPtr.Zero) RestoreWindowTree(_mainWindow);
            }

            private void ClearCache()
            {
                foreach (CacheEntry entry in _cache.Values)
                {
                    try { if (entry.Bitmap != null) entry.Bitmap.Dispose(); } catch { }
                }
                _cache.Clear();
            }

            // -------------------------------------------------------------- WinEvent

            private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint eventThread, uint eventTime)
            {
                if (idObject != 0 || idChild != 0) return;
                if (eventType != EVENT_OBJECT_SHOW && eventType != EVENT_OBJECT_HIDE) return;
                if (hwnd == IntPtr.Zero) return;
                PendingEvent ev = new PendingEvent();
                ev.Type = eventType;
                ev.Hwnd = hwnd;
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid != (uint)_studioPid) return;
                if (!GetWindowRect(hwnd, out ev.Rect)) return;
                ev.Parent = GetParent(hwnd);
                ev.GrandParent = ev.Parent != IntPtr.Zero ? GetParent(ev.Parent) : IntPtr.Zero;
                List<IntPtr> ancestors = new List<IntPtr>(8);
                IntPtr walk = ev.Parent;
                for (int i = 0; i < 16 && walk != IntPtr.Zero; i++)
                {
                    ancestors.Add(walk);
                    walk = GetParent(walk);
                }
                ev.Ancestors = ancestors.ToArray();
                if (ev.Parent != IntPtr.Zero) GetWindowRect(ev.Parent, out ev.ParentRect);
                ev.ExStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                ev.IsQt = IsQtClass(ClassNameOf(hwnd));
                double now = Now();
                if (_pending.Count == 0) _firstPendingAt = now;
                _lastPendingAt = now;
                _pending.Add(ev);
            }

            private void ProcessPendingEvents()
            {
                if (_pending.Count == 0) return;
                double now = Now();
                if ((now - _lastPendingAt) < 0.018 && (now - _firstPendingAt) < 0.050) return;
                List<PendingEvent> batch = new List<PendingEvent>(_pending);
                _pending.Clear();
                ProcessBatch(batch);
            }

            private sealed class ShowCandidate
            {
                public PendingEvent Event;
                public Rectangle Rect;
            }

            private sealed class HideCandidate
            {
                public PendingEvent Event;
                public CacheEntry Entry;
                public Rectangle Rect;
            }

            private void ProcessBatch(List<PendingEvent> batch)
            {
                if (_layout == null) return;
                double now = Now();
                List<ShowCandidate> shows = new List<ShowCandidate>();
                List<HideCandidate> hides = new List<HideCandidate>();
                HashSet<IntPtr> seen = new HashSet<IntPtr>();

                foreach (PendingEvent ev in batch)
                {
                    if (ev.Type == EVENT_OBJECT_SHOW)
                    {
                        if (!ev.IsQt || (ev.ExStyle & WS_EX_LAYERED) != 0) continue;
                        if (!IsWindow(ev.Hwnd) || !IsWindowVisible(ev.Hwnd)) continue;
                        if (ev.Hwnd == _mainWindow || ev.Hwnd == _layout.Body || ev.Hwnd == _layout.DockHost || ev.Hwnd == _layout.Center) continue;
                        RECT current;
                        if (!GetWindowRect(ev.Hwnd, out current)) continue;
                        Rectangle rect = ToRect(current);
                        if (rect.Width < 120 || rect.Height < 80) continue;
                        if (!IsDockUnit(ev, rect, _layout)) continue;
                        if (IsRightContainer(ev.Hwnd, rect) && HasVisibleChildPane(ev.Hwnd, rect)) continue;
                        if (!seen.Add(ev.Hwnd)) continue;
                        ShowCandidate candidate = new ShowCandidate();
                        candidate.Event = ev; candidate.Rect = rect;
                        shows.Add(candidate);
                    }
                    else if (ev.Type == EVENT_OBJECT_HIDE)
                    {
                        CacheEntry entry;
                        if (!_cache.TryGetValue(ev.Hwnd, out entry)) continue;
                        if (entry.Pixels == null || entry.Width < 120 || entry.Height < 80) continue;
                        if ((now - entry.VisibleAt) > 2.5) continue;
                        // O Qt reposiciona alguns paineis (ex.: o conteiner direito vai para
                        // x=1) antes de ocultá-los; a animação precisa usar a geometria em que
                        // a captura foi feita, e não o retângulo do evento de ocultação.
                        Rectangle rect = entry.Rect;
                        if (rect.Width < 120 || rect.Height < 80) rect = ToRect(ev.Rect);
                        if (!seen.Add(ev.Hwnd)) continue;
                        HideCandidate candidate = new HideCandidate();
                        candidate.Event = ev; candidate.Entry = entry; candidate.Rect = rect;
                        hides.Add(candidate);
                    }
                }

                // No fechamento, se um conteiner e um filho foram ocultados juntos,
                // anima apenas o nivel mais externo que possui captura valida.
                for (int i = hides.Count - 1; i >= 0; i--)
                {
                    for (int j = 0; j < hides.Count; j++)
                    {
                        if (i == j) continue;
                        if (EventHasAncestor(hides[i].Event, hides[j].Event.Hwnd)) { hides.RemoveAt(i); break; }
                    }
                }

                // Trocar de aba oculta um painel e mostra outro no mesmo lugar;
                // isso nao e abrir nem fechar, entao nao anima (evita piscadas).
                for (int i = hides.Count - 1; i >= 0; i--)
                {
                    for (int j = shows.Count - 1; j >= 0; j--)
                    {
                        if (!SameArea(hides[i].Rect, shows[j].Rect)) continue;
                        CancelOpenFor(hides[i].Event.Hwnd, true);
                        hides.RemoveAt(i);
                        shows.RemoveAt(j);
                        break;
                    }
                }

                foreach (ShowCandidate show in shows)
                {
                    try { StartOpen(show.Event.Hwnd, show.Rect); }
                    catch (Exception ex) { ModRuntime.Log("Animações Fluidas: falha ao abrir animacao: " + ex.Message); }
                }
                foreach (HideCandidate hide in hides)
                {
                    try { StartClose(hide.Event.Hwnd, hide.Entry, hide.Rect); }
                    catch (Exception ex) { ModRuntime.Log("Animações Fluidas: falha ao fechar animacao: " + ex.Message); }
                }
            }

            private static bool SameArea(Rectangle a, Rectangle b)
            {
                return Math.Abs(a.Left - b.Left) <= 6 && Math.Abs(a.Top - b.Top) <= 6 &&
                    Math.Abs(a.Right - b.Right) <= 6 && Math.Abs(a.Bottom - b.Bottom) <= 6;
            }

            private static bool EventHasAncestor(PendingEvent ev, IntPtr ancestor)
            {
                if (ev == null || ancestor == IntPtr.Zero || ev.Ancestors == null) return false;
                // Hidden Qt children may already be reparented to the desktop by the time
                // the batch runs, so the ancestry recorded during the hook callback wins.
                for (int i = 0; i < ev.Ancestors.Length; i++)
                    if (ev.Ancestors[i] == ancestor) return true;
                return false;
            }

            private bool IsAncestorOf(IntPtr ancestor, IntPtr hwnd)
            {
                IntPtr current = hwnd;
                for (int i = 0; i < 32 && current != IntPtr.Zero; i++)
                {
                    IntPtr parent = GetParent(current);
                    if (parent == ancestor) return true;
                    current = parent;
                }
                return false;
            }

            private bool IsDockUnit(PendingEvent ev, Rectangle rect, LayoutInfo layout)
            {
                Rectangle body = layout.BodyRect;
                if (body.Width < 200 || body.Height < 150) return false;
                if (rect.Left < body.Left - 8 || rect.Right > body.Right + 8 ||
                    rect.Top < body.Top - 8 || rect.Bottom > body.Bottom + 8) return false;
                if (ev.Parent == layout.DockHost && ev.Hwnd != layout.Center) return true;
                if (ev.Parent == layout.Body && ev.Hwnd != layout.DockHost)
                    return rect.Width >= body.Width * 45 / 100;
                if (ev.Parent != IntPtr.Zero && ev.GrandParent == layout.DockHost && ev.Parent != layout.Center)
                {
                    Rectangle parentRect = ToRect(ev.ParentRect);
                    if (parentRect.Width >= 100 && parentRect.Left >= body.Left + body.Width / 2)
                        return true;
                }
                return false;
            }

            private bool IsRightContainer(IntPtr hwnd, Rectangle rect)
            {
                if (_layout == null) return false;
                Rectangle body = _layout.BodyRect;
                if (GetParent(hwnd) != _layout.DockHost) return false;
                if (hwnd == _layout.Center) return false;
                return rect.Left >= body.Left + body.Width / 2 && rect.Width <= body.Width * 48 / 100;
            }

            private bool HasVisibleChildPane(IntPtr container, Rectangle containerRect)
            {
                for (IntPtr child = GetWindow(container, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
                {
                    if (!IsWindowVisible(child) || !IsQtWindow(child)) continue;
                    RECT cr;
                    if (!GetWindowRect(child, out cr)) continue;
                    Rectangle r = ToRect(cr);
                    if (r.Width < 100 || r.Height < 60) continue;
                    if (r.Left < containerRect.Left - 8 || r.Right > containerRect.Right + 8 ||
                        r.Top < containerRect.Top - 8 || r.Bottom > containerRect.Bottom + 8) continue;
                    return true;
                }
                return false;
            }

            // -------------------------------------------------------------- layout

            private void RefreshLayoutIfNeeded()
            {
                if (_mainWindow == IntPtr.Zero) return;
                if (_layout != null && IsWindow(_layout.Body) && IsWindow(_layout.DockHost) && IsWindow(_layout.Center))
                {
                    RECT br;
                    if (GetWindowRect(_layout.Body, out br))
                    {
                        Rectangle rect = ToRect(br);
                        if (rect.Width >= 200 && rect.Height >= 150) _layout.BodyRect = rect;
                    }
                    return;
                }
                double now = Now();
                if (now < _nextLayoutSearch) return;
                _nextLayoutSearch = now + 0.2;
                LayoutInfo layout;
                if (TryFindLayout(_mainWindow, out layout))
                {
                    _layout = layout;
                    _nextCacheAt = 0;
                    ModRuntime.Log("Animações Fluidas: layout localizado (dock=0x" + layout.DockHost.ToInt64().ToString("X") +
                        ", body=0x" + layout.Body.ToInt64().ToString("X") + ", centro=0x" + layout.Center.ToInt64().ToString("X") + ").");
                }
                else if (!_loggedNoLayout)
                {
                    _loggedNoLayout = true;
                    ModRuntime.Log("Animações Fluidas: aguardando o layout de docks do Roblox Studio ficar disponivel.");
                }
            }

            private bool TryFindLayout(IntPtr main, out LayoutInfo layout)
            {
                layout = null;
                IntPtr first = LargestVisibleChild(main);
                if (first == IntPtr.Zero) return false;
                IntPtr second = LargestVisibleChild(first);
                if (second == IntPtr.Zero) return false;
                IntPtr body = LargestVisibleChild(second);
                if (body == IntPtr.Zero) return false;
                IntPtr dockHost = LargestVisibleChild(body);
                if (dockHost == IntPtr.Zero) return false;
                IntPtr center = LargestVisibleChild(dockHost);
                if (center == IntPtr.Zero) return false;
                if (!IsQtWindow(body) || !IsQtWindow(dockHost) || !IsQtWindow(center)) return false;
                RECT br;
                if (!GetWindowRect(body, out br)) return false;
                Rectangle bodyRect = ToRect(br);
                if (bodyRect.Width < 500 || bodyRect.Height < 300) return false;
                if (bodyRect.Width < 600 && bodyRect.Height < 400) return false;
                LayoutInfo info = new LayoutInfo();
                info.Body = body; info.DockHost = dockHost; info.Center = center; info.BodyRect = bodyRect;
                layout = info;
                return true;
            }

            private static IntPtr LargestVisibleChild(IntPtr parent)
            {
                IntPtr best = IntPtr.Zero;
                long bestArea = -1;
                for (IntPtr child = GetWindow(parent, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
                {
                    if (!IsWindowVisible(child) || !IsQtWindow(child)) continue;
                    RECT rect;
                    if (!GetWindowRect(child, out rect)) continue;
                    long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                    if (area > bestArea) { bestArea = area; best = child; }
                }
                return best;
            }

            // -------------------------------------------------------------- cache

            private sealed class CacheUnit
            {
                public IntPtr Hwnd;
                public Rectangle Rect;
            }

            private List<CacheUnit> DiscoverCacheUnits(LayoutInfo layout)
            {
                List<CacheUnit> units = new List<CacheUnit>();
                HashSet<IntPtr> added = new HashSet<IntPtr>();
                Rectangle body = layout.BodyRect;
                for (IntPtr p = GetWindow(layout.DockHost, GW_CHILD); p != IntPtr.Zero; p = GetWindow(p, GW_HWNDNEXT))
                {
                    if (p == layout.Center || !IsWindowVisible(p) || !IsQtWindow(p)) continue;
                    RECT r;
                    if (!GetWindowRect(p, out r)) continue;
                    Rectangle pr = ToRect(r);
                    if (pr.Width < 80 || pr.Height < 80) continue;
                    bool rightSide = pr.Left >= body.Left + body.Width / 2 && pr.Width <= body.Width * 48 / 100;
                    // O contêiner direito e seus painéis filhos são capturados separadamente:
                    // ao fechar só o painel superior (Explorer), anima-se o painel; ao fechar
                    // o último painel, o contêiner inteiro também é ocultado pelo Studio.
                    if (added.Add(p)) { CacheUnit u = new CacheUnit(); u.Hwnd = p; u.Rect = pr; units.Add(u); }
                    if (rightSide)
                    {
                        for (IntPtr c = GetWindow(p, GW_CHILD); c != IntPtr.Zero; c = GetWindow(c, GW_HWNDNEXT))
                        {
                            if (!IsWindowVisible(c) || !IsQtWindow(c)) continue;
                            RECT cr;
                            if (!GetWindowRect(c, out cr)) continue;
                            Rectangle crect = ToRect(cr);
                            if (crect.Width < 100 || crect.Height < 60) continue;
                            if (crect.Left < pr.Left - 8 || crect.Right > pr.Right + 8 ||
                                crect.Top < pr.Top - 8 || crect.Bottom > pr.Bottom + 8) continue;
                            if (added.Add(c)) { CacheUnit u = new CacheUnit(); u.Hwnd = c; u.Rect = crect; units.Add(u); }
                        }
                    }
                }
                for (IntPtr b = GetWindow(layout.Body, GW_CHILD); b != IntPtr.Zero; b = GetWindow(b, GW_HWNDNEXT))
                {
                    if (b == layout.DockHost || !IsWindowVisible(b) || !IsQtWindow(b)) continue;
                    RECT r;
                    if (!GetWindowRect(b, out r)) continue;
                    Rectangle br = ToRect(r);
                    if (br.Width < body.Width * 45 / 100 || br.Height < 60 || br.Height > body.Height * 70 / 100) continue;
                    if (added.Add(b)) { CacheUnit u = new CacheUnit(); u.Hwnd = b; u.Rect = br; units.Add(u); }
                }
                return units;
            }

            private bool IsStudioForeground(IntPtr main)
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                if (fg == main) return true;
                return GetAncestor(fg, GA_ROOT) == main;
            }

            private void RefreshCacheIfDue()
            {
                double now = Now();
                if (now < _nextCacheAt) return;
                if (_layout == null || _mainWindow == IntPtr.Zero || !IsWindowVisible(_mainWindow)) return;
                if (_animations.Count > 0 || _pendingCaptures.Count > 0) return;
                bool foreground = IsStudioForeground(_mainWindow);
                _nextCacheAt = now + (foreground ? 0.17 : 0.5);
                List<CacheUnit> units = DiscoverCacheUnits(_layout);
                foreach (CacheUnit unit in units)
                {
                    if (!IsWindow(unit.Hwnd) || !IsWindowVisible(unit.Hwnd)) continue;
                    RECT r;
                    if (!GetWindowRect(unit.Hwnd, out r)) continue;
                    Rectangle rect = ToRect(r);
                    if (rect.Width < 100 || rect.Height < 60) continue;
                    CacheEntry entry = GetOrCreateCache(unit.Hwnd);
                    // PrintWindow nao devolve o conteudo real dos paineis Qt/CEF filhos
                    // (a superficie e compartilhada e sai deslocada), entao o cache usa
                    // somente captura de tela com o Studio em primeiro plano.
                    if (foreground && CaptureScreen(unit.Hwnd, rect, entry))
                        entry.VisibleAt = now;
                }
            }

            private CacheEntry GetOrCreateCache(IntPtr hwnd)
            {
                CacheEntry entry;
                if (!_cache.TryGetValue(hwnd, out entry))
                {
                    entry = new CacheEntry();
                    entry.Hwnd = hwnd;
                    _cache[hwnd] = entry;
                }
                return entry;
            }

            private void EnsureCacheBuffer(CacheEntry entry, int width, int height)
            {
                if (entry.Bitmap != null && entry.Width == width && entry.Height == height) return;
                if (entry.Bitmap != null) { try { entry.Bitmap.Dispose(); } catch { } }
                entry.Bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                entry.Raw = new int[width * height];
                entry.Pixels = new int[width * height];
                entry.Width = width;
                entry.Height = height;
            }

            private bool CaptureScreen(IntPtr hwnd, Rectangle rect, CacheEntry entry)
            {
                try
                {
                    EnsureCacheBuffer(entry, rect.Width, rect.Height);
                    using (Graphics g = Graphics.FromImage(entry.Bitmap))
                    {
                        g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(rect.Width, rect.Height), CopyPixelOperation.SourceCopy);
                    }
                    BitmapData data = entry.Bitmap.LockBits(new Rectangle(0, 0, rect.Width, rect.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try { Marshal.Copy(data.Scan0, entry.Raw, 0, entry.Raw.Length); }
                    finally { entry.Bitmap.UnlockBits(data); }
                    int nonBlack = 0;
                    for (int i = 0; i < entry.Raw.Length; i++)
                    {
                        int p = entry.Raw[i] | unchecked((int)0xFF000000);
                        entry.Pixels[i] = p;
                        if ((p & 0x00FFFFFF) != 0 && nonBlack < 64) nonBlack++;
                    }
                    if (nonBlack < 8) return false;
                    entry.Rect = rect;
                    entry.Hwnd = hwnd;
                    return true;
                }
                catch { return false; }
            }

            // -------------------------------------------------------------- open / close

            private static bool ContainsCef(IntPtr root)
            {
                bool found = false;
                EnumChildWindows(root, delegate(IntPtr child, IntPtr state)
                {
                    string cls = ClassNameOf(child);
                    if (cls.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal)) { found = true; return false; }
                    return true;
                }, IntPtr.Zero);
                return found;
            }

            private void StartOpen(IntPtr hwnd, Rectangle rect)
            {
                if (!_config.AnimateOpen) return;
                if (!_config.Slide && !_config.Fade) return;
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
                CancelOpenFor(hwnd);
                double now = Now();
                // O conteudo dos paineis Qt/CEF nao pode ser ocultado por atributos de
                // janela (o Studio desenha os docks em uma superficie compartilhada).
                // A abertura usa uma cortina opaca na cor do dock com a captura do painel
                // deslizando por cima; se a captura recente existir, comeca na hora.
                CacheEntry entry;
                if (_cache.TryGetValue(hwnd, out entry) && entry.Pixels != null &&
                    entry.Width == rect.Width && entry.Height == rect.Height &&
                    (now - entry.VisibleAt) <= 2.0)
                {
                    int[] pixels = new int[entry.Pixels.Length];
                    Array.Copy(entry.Pixels, pixels, pixels.Length);
                    StartAnimation(hwnd, rect, pixels, rect.Width, rect.Height, true);
                    return;
                }
                OpenCapture capture = new OpenCapture();
                capture.Hwnd = hwnd;
                capture.Rect = rect;
                capture.Started = now;
                capture.NeedsCefDelay = ContainsCef(hwnd);
                capture.Due = now + (capture.NeedsCefDelay ? 0.09 : 0.03);
                _pendingCaptures.Add(capture);
            }

            private void CancelOpenFor(IntPtr hwnd)
            {
                CancelOpenFor(hwnd, false);
            }

            private void CancelOpenFor(IntPtr hwnd, bool includeDescendants)
            {
                for (int i = _pendingCaptures.Count - 1; i >= 0; i--)
                {
                    IntPtr openHwnd = _pendingCaptures[i].Hwnd;
                    if (openHwnd == hwnd || (includeDescendants && IsAncestorOf(hwnd, openHwnd)))
                        _pendingCaptures.RemoveAt(i);
                }
                for (int i = _animations.Count - 1; i >= 0; i--)
                {
                    IntPtr target = _animations[i].TargetHwnd;
                    if (target == IntPtr.Zero) continue;
                    bool match = target == hwnd ||
                        (includeDescendants && IsAncestorOf(hwnd, target)) ||
                        (_animations[i].Open && IsAncestorOf(target, hwnd));
                    if (!match) continue;
                    try { if (_animations[i].Overlay != null) _animations[i].Overlay.Dispose(); } catch { }
                    _animations.RemoveAt(i);
                }
            }

            private void ProcessPendingCaptures()
            {
                if (_pendingCaptures.Count == 0) return;
                double now = Now();
                for (int i = _pendingCaptures.Count - 1; i >= 0; i--)
                {
                    OpenCapture capture = _pendingCaptures[i];
                    if (now < capture.Due) continue;
                    _pendingCaptures.RemoveAt(i);
                    if (!IsWindow(capture.Hwnd) || !IsWindowVisible(capture.Hwnd)) continue;
                    RECT wr;
                    if (!GetWindowRect(capture.Hwnd, out wr)) continue;
                    Rectangle rect = ToRect(wr);
                    if (rect.Width < 60 || rect.Height < 60) continue;
                    if (!IsStudioForeground(_mainWindow)) continue;
                    int[] pixels = CaptureScreenPixels(rect);
                    if (pixels == null)
                    {
                        if (capture.Attempts < 3 && now - capture.Started < 0.6)
                        {
                            capture.Attempts++;
                            capture.Due = now + 0.03;
                            _pendingCaptures.Add(capture);
                        }
                        continue;
                    }
                    CacheEntry entry = GetOrCreateCache(capture.Hwnd);
                    int w = rect.Width, h = rect.Height;
                    EnsureCacheBuffer(entry, w, h);
                    Array.Copy(pixels, entry.Pixels, pixels.Length);
                    entry.Rect = rect;
                    entry.Hwnd = capture.Hwnd;
                    entry.VisibleAt = now;
                    StartAnimation(capture.Hwnd, rect, pixels, w, h, true);
                }
            }

            private int[] CaptureScreenPixels(Rectangle rect)
            {
                try
                {
                    int w = rect.Width, h = rect.Height;
                    using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                        }
                        int[] raw = new int[w * h];
                        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        try { Marshal.Copy(data.Scan0, raw, 0, raw.Length); }
                        finally { bmp.UnlockBits(data); }
                        int[] pixels = new int[raw.Length];
                        int nonBlack = 0;
                        for (int i = 0; i < raw.Length; i++)
                        {
                            int p = raw[i] | unchecked((int)0xFF000000);
                            pixels[i] = p;
                            if ((p & 0x00FFFFFF) != 0 && nonBlack < 64) nonBlack++;
                        }
                        return nonBlack >= 8 ? pixels : null;
                    }
                }
                catch { return null; }
            }

            private void StartClose(IntPtr hwnd, CacheEntry entry, Rectangle rect)
            {
                if (!_config.AnimateClose) return;
                if (!_config.Slide && !_config.Fade) return;
                if (entry == null || entry.Pixels == null) return;
                // Se o painel for fechado enquanto ainda deslizava para abrir, interrompe
                // a abertura e usa a captura armazenada para animar a saida.
                CancelOpenFor(hwnd, true);
                int w = rect.Width, h = rect.Height;
                if (w < 60 || h < 60) return;
                int[] pixels;
                if (entry.Width == w && entry.Height == h)
                {
                    pixels = entry.Pixels;
                }
                else
                {
                    pixels = ResizePixels(entry.Pixels, entry.Width, entry.Height, w, h);
                    if (pixels == null) return;
                }
                StartAnimation(hwnd, rect, pixels, w, h, false);
            }

            private static int[] ResizePixels(int[] source, int sw, int sh, int dw, int dh)
            {
                if (source == null || sw <= 0 || sh <= 0 || dw <= 0 || dh <= 0) return null;
                GCHandle pin = GCHandle.Alloc(source, GCHandleType.Pinned);
                try
                {
                    using (Bitmap src = new Bitmap(sw, sh, sw * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()))
                    using (Bitmap dst = new Bitmap(dw, dh, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(dst))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(src, new Rectangle(0, 0, dw, dh));
                        }
                        int[] result = new int[dw * dh];
                        BitmapData data = dst.LockBits(new Rectangle(0, 0, dw, dh), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                        try { Marshal.Copy(data.Scan0, result, 0, result.Length); }
                        finally { dst.UnlockBits(data); }
                        for (int i = 0; i < result.Length; i++) result[i] |= unchecked((int)0xFF000000);
                        return result;
                    }
                }
                catch { return null; }
                finally { pin.Free(); }
            }

            private Direction ComputeDirection(Rectangle rect)
            {
                Rectangle body = _layout != null ? _layout.BodyRect : rect;
                if (body.Width < 50 || body.Height < 50) body = rect;
                int leftGap = rect.Left - body.Left;
                int rightGap = body.Right - rect.Right;
                int topGap = rect.Top - body.Top;
                int bottomGap = body.Bottom - rect.Bottom;
                bool wide = rect.Width >= body.Width * 65 / 100;
                bool tall = rect.Height >= body.Height * 65 / 100;
                if (wide && !tall) return topGap <= bottomGap ? Direction.Up : Direction.Down;
                if (tall && !wide) return leftGap <= rightGap ? Direction.Left : Direction.Right;
                int bestGap = leftGap;
                Direction direction = Direction.Left;
                if (rightGap < bestGap) { bestGap = rightGap; direction = Direction.Right; }
                if (topGap < bestGap) { bestGap = topGap; direction = Direction.Up; }
                if (bottomGap < bestGap) { bestGap = bottomGap; direction = Direction.Down; }
                return direction;
            }

            private void StartAnimation(IntPtr targetHwnd, Rectangle rect, int[] pixels, int width, int height, bool open)
            {
                Direction direction = ComputeDirection(rect);
                int axisLength = (direction == Direction.Left || direction == Direction.Right) ? width : height;
                int distance = _config.Slide ? (int)Math.Round(axisLength * (_config.DistancePercent / 100.0)) : 0;
                if (distance <= 0 && !_config.Fade) return;
                OverlayWindow overlay = new OverlayWindow();
                MotionAnimation anim = new MotionAnimation();
                anim.Overlay = overlay;
                anim.TargetHwnd = targetHwnd;
                anim.Rect = rect;
                anim.Width = width;
                anim.Height = height;
                anim.Direction = direction;
                anim.Distance = distance;
                anim.Open = open;
                anim.Start = Now();
                anim.Duration = Math.Max(0.06, _config.DurationMs / 1000.0);
                anim.Fade = _config.Fade;
                anim.Slide = _config.Slide;
                try
                {
                    overlay.SetOwner(_mainWindow);
                    anim.Source = (int[])pixels.Clone();
                    anim.Frame = new int[width * height];
                    if (open)
                    {
                        // A janela cobre o painel real durante toda a abertura: fundo opaco
                        // na cor do dock + captura do painel deslizando e surgindo por cima.
                        anim.Background = DominantColor(pixels);
                        for (int i = 0; i < anim.Frame.Length; i++) anim.Frame[i] = anim.Background;
                        overlay.Prepare(anim.Frame, width, height);
                    }
                    else
                    {
                        Array.Copy(anim.Source, anim.Frame, anim.Frame.Length);
                        overlay.Prepare(anim.Frame, width, height);
                    }
                }
                catch (Exception ex)
                {
                    try { overlay.Dispose(); } catch { }
                    ModRuntime.Log("Animações Fluidas: falha ao preparar janela de animacao: " + ex.Message);
                    return;
                }
                _animations.Add(anim);
                PresentAnimation(anim, 0.0);
                if (_animationLogs < 20)
                {
                    _animationLogs++;
                    ModRuntime.Log("Animações Fluidas: " + (open ? "abrir" : "fechar") + " painel 0x" + (targetHwnd != IntPtr.Zero ? targetHwnd.ToInt64().ToString("X") : "?") +
                        " " + width + "x" + height + " direcao=" + direction + " distancia=" + distance + " duracao=" + _config.DurationMs + "ms.");
                }
            }

            private static double EaseOutCubic(double p)
            {
                double inv = 1.0 - p;
                return 1.0 - inv * inv * inv;
            }

            private static double EaseInQuad(double p)
            {
                return p * p;
            }

            private static void ComposeOpenFrame(int[] dest, int[] src, int w, int h, int dx, int dy, int alpha, int background)
            {
                if (dest == null || src == null) return;
                if (alpha >= 255 && dx == 0 && dy == 0)
                {
                    int count = Math.Min(src.Length, dest.Length);
                    Array.Copy(src, dest, count);
                    return;
                }
                if (alpha <= 0 || dx <= -w || dx >= w || dy <= -h || dy >= h)
                {
                    for (int i = 0; i < dest.Length; i++) dest[i] = background;
                    return;
                }
                int bgR = (background >> 16) & 0xFF;
                int bgG = (background >> 8) & 0xFF;
                int bgB = background & 0xFF;
                int inv = 255 - alpha;
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    int sy = y - dy;
                    if (sy < 0 || sy >= h)
                    {
                        for (int x = 0; x < w; x++) dest[row + x] = background;
                        continue;
                    }
                    int srow = sy * w;
                    for (int x = 0; x < w; x++)
                    {
                        int sx = x - dx;
                        if (sx < 0 || sx >= w)
                        {
                            dest[row + x] = background;
                            continue;
                        }
                        int c = src[srow + sx];
                        if (alpha >= 255)
                        {
                            dest[row + x] = c | unchecked((int)0xFF000000);
                            continue;
                        }
                        int r = (((c >> 16) & 0xFF) * alpha + bgR * inv + 127) / 255;
                        int g = (((c >> 8) & 0xFF) * alpha + bgG * inv + 127) / 255;
                        int b = ((c & 0xFF) * alpha + bgB * inv + 127) / 255;
                        dest[row + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                    }
                }
            }

            private static void ComposeCloseFrame(int[] dest, int[] src, int w, int h, int dx, int dy)
            {
                Array.Clear(dest, 0, dest.Length);
                int copyW = w - Math.Abs(dx);
                if (copyW <= 0 || Math.Abs(dy) >= h) return;
                int srcX = Math.Max(0, -dx), dstX = Math.Max(0, dx);
                for (int y = Math.Max(0, dy); y < Math.Min(h, h + dy); y++)
                    Array.Copy(src, (y - dy) * w + srcX, dest, y * w + dstX, copyW);
            }

            private static int DominantColor(int[] pixels)
            {
                Dictionary<int, int> counts = new Dictionary<int, int>();
                int best = DockBackground, bestCount = 0;
                for (int i = 0; i < pixels.Length; i += 37)
                {
                    int count;
                    counts.TryGetValue(pixels[i], out count);
                    counts[pixels[i]] = ++count;
                    if (count > bestCount) { bestCount = count; best = pixels[i]; }
                }
                return best;
            }

            private void PresentAnimation(MotionAnimation anim, double progress)
            {
                if (anim == null || anim.Overlay == null) return;
                double p = Math.Max(0.0, Math.Min(1.0, progress));
                double eased = anim.Open ? EaseOutCubic(p) : EaseInQuad(p);
                int dx = 0, dy = 0;
                double offset = anim.Open ? -(1.0 - eased) * anim.Distance : eased * anim.Distance;
                switch (anim.Direction)
                {
                    case Direction.Left: dx = (int)Math.Round(-offset); break;
                    case Direction.Right: dx = (int)Math.Round(offset); break;
                    case Direction.Up: dy = (int)Math.Round(-offset); break;
                    case Direction.Down: dy = (int)Math.Round(offset); break;
                }
                double alpha = anim.Open ? eased : (1.0 - eased);
                if (!anim.Fade) alpha = 1.0;
                byte alphaByte = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(alpha * 255.0)));
                if (anim.Open)
                {
                    ComposeOpenFrame(anim.Frame, anim.Source, anim.Width, anim.Height, dx, dy, alphaByte, anim.Background);
                    anim.Overlay.Present(anim.Rect.X, anim.Rect.Y, 255, true);
                }
                else
                {
                    // A janela fica parada sobre o painel: o que passa da borda some,
                    // sem vazar para outros paineis ou para outro monitor.
                    ComposeCloseFrame(anim.Frame, anim.Source, anim.Width, anim.Height, dx, dy);
                    anim.Overlay.Present(anim.Rect.X, anim.Rect.Y, alphaByte, true);
                }
            }

            private void AdvanceAnimations()
            {
                if (_animations.Count == 0) return;
                double now = Now();
                for (int i = _animations.Count - 1; i >= 0; i--)
                {
                    MotionAnimation anim = _animations[i];
                    if (anim.Open && anim.TargetHwnd != IntPtr.Zero &&
                        (!IsWindow(anim.TargetHwnd) || !IsWindowVisible(anim.TargetHwnd)))
                    {
                        try { if (anim.Overlay != null) anim.Overlay.Dispose(); } catch { }
                        _animations.RemoveAt(i);
                        continue;
                    }
                    double progress = (now - anim.Start) / anim.Duration;
                    if (progress >= 1.0)
                    {
                        PresentAnimation(anim, 1.0);
                        try { if (anim.Overlay != null) anim.Overlay.Dispose(); } catch { }
                        _animations.RemoveAt(i);
                        continue;
                    }
                    PresentAnimation(anim, progress);
                }
            }
        }
    }
}
