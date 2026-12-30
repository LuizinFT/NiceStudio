using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StudioChroma
{
    // Visual Vidro: reflexo do viewport somente sobre os pixels de fundo de todo o layout.
    // Icones e palavras ficam normais. Nenhuma janela do Studio e movida ou redimensionada.
    internal sealed class GlassMirror : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref PT p);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref PT pos, ref SZ size, IntPtr src, ref PT srcPos, int key, ref BLEND blend, int flags);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetOwner64(IntPtr h, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetOwner32(IntPtr h, int index, int value);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

        private sealed class Overlay : Form
        {
            public Overlay() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get { CreateParams p = base.CreateParams; p.ExStyle |= 0x20 | 0x80000 | 0x80 | 0x08000000; return p; }
            }
        }

        private Overlay _overlay;
        private IntPtr _studio, _owner, _viewport;
        private double _strength;
        private bool _blur, _invert, _active;
        private DateTime _nextFrame = DateTime.MinValue, _since;
        private int _count;
        private Bitmap _shot;
        private int[] _src, _out;

        public GlassMirror() { timeBeginPeriod(1); }

        public void Update(IntPtr studio, IntPtr viewport, IntPtr right, IntPtr bottom, int opacityPercent, bool blur, bool invert)
        {
            _studio = studio; _viewport = viewport;
            _strength = Math.Max(0, Math.Min(0.70, (100 - opacityPercent) / 100.0));
            _blur = blur; _invert = invert; _active = true;
        }

        // Dobra a coordenada para dentro do viewport, como um espelho.
        private static int Fold(int x, int length)
        {
            int period = 2 * length, m = x % period;
            if (m < 0) m += period;
            return m < length ? m : period - 1 - m;
        }

        public void Render()
        {
            if (!_active || DateTime.UtcNow < _nextFrame) return;
            _nextFrame = DateTime.UtcNow.AddMilliseconds(15);
            RECT client, v;
            PT origin = new PT();
            if (_strength <= 0 || !IsWindowVisible(_viewport) || !GetClientRect(_studio, out client) ||
                !ClientToScreen(_studio, ref origin) || !GetWindowRect(_viewport, out v)) { Hide(); return; }
            int w = client.Right, h = client.Bottom;
            int vx = v.Left - origin.X, vy = v.Top - origin.Y, vw = v.Right - v.Left, vh = v.Bottom - v.Top;
            if (w < 200 || h < 200 || vw < 20 || vh < 20 || vx < 0 || vy < 0 || vx + vw > w || vy + vh > h) { Hide(); return; }

            // Com outro programa na frente, mantem o ultimo quadro.
            uint front, mine;
            GetWindowThreadProcessId(GetForegroundWindow(), out front);
            GetWindowThreadProcessId(_studio, out mine);
            if (front != mine) return;

            if (_overlay != null && _owner != _studio) { _overlay.Dispose(); _overlay = null; }
            if (_overlay == null)
            {
                _overlay = new Overlay();
                IntPtr handle = _overlay.Handle;
                _owner = _studio;
                if (IntPtr.Size == 8) SetOwner64(handle, -8, _studio); else SetOwner32(handle, -8, _studio.ToInt32());
                // Sem isto a captura incluiria o proprio reflexo.
                if (!SetWindowDisplayAffinity(handle, 0x11))
                {
                    ModRuntime.Log("Visual Vidro: este Windows nao permite excluir o reflexo da captura; efeito desligado.");
                    _overlay.Dispose(); _overlay = null; _active = false;
                    return;
                }
            }

            if (_shot == null || _shot.Width != w || _shot.Height != h)
            {
                if (_shot != null) _shot.Dispose();
                _shot = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                _src = new int[w * h]; _out = new int[w * h];
            }
            using (Graphics g = Graphics.FromImage(_shot)) g.CopyFromScreen(origin.X, origin.Y, 0, 0, _shot.Size);
            Rectangle all = new Rectangle(0, 0, w, h);
            BitmapData data = _shot.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(data.Scan0, _src, 0, _src.Length);
            _shot.UnlockBits(data);

            int[] view = new int[vw * vh];
            for (int y = 0; y < vh; y++) Array.Copy(_src, (vy + y) * w + vx, view, y * vw, vw);
            if (_blur) view = Blur(view, vw, vh);

            int[] mapX = new int[w];
            for (int x = 0; x < w; x++) mapX[x] = Fold(x - vx, vw);
            int strength = (int)(_strength * 255);
            for (int y = 0; y < h; y++)
            {
                int row = y * w, viewRow = Fold(y - vy, vh) * vw;
                bool insideY = y >= vy && y < vy + vh;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x;
                    if (insideY && x >= vx && x < vx + vw) { _out[i] = 0; continue; }
                    int c = _src[i];
                    int max = Math.Max(Math.Max((c >> 16) & 255, (c >> 8) & 255), c & 255);
                    // Fundo escuro recebe o reflexo; texto e icones claros ficam intactos.
                    if (max >= 80) { _out[i] = 0; continue; }
                    int a = max <= 48 ? strength : strength * (80 - max) / 32;
                    int p = view[viewRow + mapX[x]];
                    if (_invert) p ^= 0x00FFFFFF;
                    _out[i] = (a << 24) | ((((p >> 16) & 255) * a / 255) << 16) |
                        ((((p >> 8) & 255) * a / 255) << 8) | ((p & 255) * a / 255);
                }
            }
            Present(origin, w, h);
            SavePreview(w, h);
            if (_count == 0) _since = DateTime.UtcNow;
            if (++_count == 101)
                ModRuntime.Log("Visual Vidro: layout inteiro a " + (100 / (DateTime.UtcNow - _since).TotalSeconds).ToString("0.0") + " quadros/s.");
        }

        private static int[] Blur(int[] pixels, int w, int h)
        {
            GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                using (Bitmap full = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject()))
                using (Bitmap small = new Bitmap(Math.Max(2, w / 14), Math.Max(2, h / 14), PixelFormat.Format32bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(small)) g.DrawImage(full, 0, 0, small.Width, small.Height);
                    using (Graphics g = Graphics.FromImage(full)) g.DrawImage(small, 0, 0, w, h);
                }
            }
            finally { pin.Free(); }
            return pixels;
        }

        private void Present(PT origin, int w, int h)
        {
            GCHandle pin = GCHandle.Alloc(_out, GCHandleType.Pinned);
            IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try
            {
                using (Bitmap frame = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()))
                    bitmap = frame.GetHbitmap(Color.FromArgb(0));
                previous = SelectObject(memory, bitmap);
                SZ size = new SZ(); size.W = w; size.H = h;
                PT zero = new PT();
                BLEND blend = new BLEND(); blend.Alpha = 255; blend.Format = 1;
                UpdateLayeredWindow(_overlay.Handle, screen, ref origin, ref size, memory, ref zero, 0, ref blend, 2);
                if (!IsWindowVisible(_overlay.Handle)) ShowWindow(_overlay.Handle, 4);
            }
            finally
            {
                if (previous != IntPtr.Zero) SelectObject(memory, previous);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen); pin.Free();
            }
        }

        // Diagnostico sob demanda: grava o que o usuario ve (tela + reflexo).
        private void SavePreview(int w, int h)
        {
            string request = Path.Combine(Path.GetTempPath(), "vidro_preview.request");
            if (!File.Exists(request)) return;
            try
            {
                GCHandle pin = GCHandle.Alloc(_out, GCHandleType.Pinned);
                try
                {
                    using (Bitmap composed = new Bitmap(_shot))
                    using (Bitmap layer = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()))
                    {
                        using (Graphics g = Graphics.FromImage(composed)) g.DrawImageUnscaled(layer, 0, 0);
                        composed.Save(Path.Combine(Path.GetTempPath(), "vidro_preview.png"), ImageFormat.Png);
                    }
                }
                finally { pin.Free(); }
                File.Delete(request);
            }
            catch (Exception ex) { ModRuntime.Log("Visual Vidro: falha ao salvar previa: " + ex.Message); }
        }

        public void Hide()
        {
            _active = false;
            if (_overlay != null && !_overlay.IsDisposed) ShowWindow(_overlay.Handle, 0);
        }

        public void Dispose()
        {
            if (_overlay != null) _overlay.Dispose();
            if (_shot != null) _shot.Dispose();
            timeEndPeriod(1);
        }
    }
}
