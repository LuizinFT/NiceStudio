using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace StudioChroma
{
    /// <summary>
    /// Desktop overlay port of the original glreno/oneko behavior.
    /// It is started by ModRuntime only after Roblox Studio has a visible main window.
    /// </summary>
    internal static class OnekoOverlay
    {
        internal static void Run(int studioPid, string imagesDirectory, string markerPath)
        {
            try
            {
                Application.Run(new OnekoForm(studioPid, imagesDirectory, markerPath));
            }
            catch (Exception ex)
            {
                ModRuntime.Log("Oneko não pôde ser iniciado para o Studio PID " + studioPid + ": " + ex);
            }
        }

        private sealed class OnekoForm : Form
        {
            private enum EdgePosition { Over, Under, Left, Right }

            private readonly int _studioPid;
            private readonly string _markerPath;
            private readonly Image[] _sprites = new Image[33];
            private readonly Timer _timer;

            // Defaults from glreno/oneko, overridable in Configuração.txt.
            private const int OffsetX = -2;
            private const int OffsetY = -3;
            private const int TimerDelay = 50;
            private int _followDistance = 32;
            private int _triggerDistance = 64;
            private int _catchDistance = 2;
            private int _runDistance = 16;
            private int _runDelay = 125;
            private const int SitDelay = 333;       // 3 fps
            private const int ScratchDelay = 100;   // 10 fps
            private const int SharpenDelay = 333;   // 3 fps
            private const int LoadDelay = 50;       // 20 fps
            private const int SleepDelay = 1200;
            private const int YawnDelay = 1500;
            private const int SurpriseDelay = 1000;

            private int _catX;
            private int _catY;
            private int _frame;
            private int _state;
            private int _sleepMs;
            private int _initialFrame;
            private int _loop1;
            private int _loop2;
            private bool _mouseMoved;

            public OnekoForm(int studioPid, string imagesDirectory, string markerPath)
            {
                _studioPid = studioPid;
                _markerPath = markerPath;
                LoadUserSettings(Path.Combine(Path.GetDirectoryName(markerPath), "Configuração.txt"));

                for (int i = 1; i <= 32; i++)
                {
                    string path = Path.Combine(imagesDirectory, i.ToString() + ".GIF");
                    if (!File.Exists(path))
                        throw new FileNotFoundException("Sprite original do Oneko ausente.", path);
                    using (Image original = Image.FromFile(path))
                        _sprites[i] = new Bitmap(original);
                }

                // In the original app image 0 is an alias for image 25.
                _sprites[0] = _sprites[25];

                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                ShowIcon = false;
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.Fuchsia;
                TransparencyKey = Color.Fuchsia;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Size = _sprites[1].Size;

                Point mouse = Cursor.Position;
                Location = new Point(mouse.X - 16, mouse.Y - 30);

                _timer = new Timer();
                _timer.Interval = TimerDelay;
                _timer.Tick += Animate;
                _timer.Start();
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    // Tool window, click-through, layered and no-activate.
                    cp.ExStyle |= 0x00000080 | 0x00000020 | 0x00080000 | 0x08000000;
                    return cp;
                }
            }

            private void LoadUserSettings(string configPath)
            {
                try
                {
                    if (!File.Exists(configPath)) return;
                    foreach (string rawLine in File.ReadAllLines(configPath))
                    {
                        string line = rawLine.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int separator = line.IndexOf('=');
                        if (separator <= 0) continue;
                        string key = line.Substring(0, separator).Trim();
                        string value = line.Substring(separator + 1).Trim();
                        int level;
                        if (!int.TryParse(value, out level)) continue;
                        level = Math.Max(1, Math.Min(3, level));

                        if (key.Equals("Distancia", StringComparison.OrdinalIgnoreCase))
                        {
                            int[] distances = { 32, 64, 100 };
                            _followDistance = distances[level - 1];
                        }
                        else if (key.Equals("Velocidade", StringComparison.OrdinalIgnoreCase))
                        {
                            int[] speeds = { 16, 20, 26 };
                            int[] delays = { 125, 100, 75 };
                            _runDistance = speeds[level - 1];
                            _runDelay = delays[level - 1];
                        }
                    }
                    ModRuntime.Log("Configuração Oneko carregada: distância=" + _followDistance +
                        "px; velocidade=" + _runDistance + "px/" + _runDelay + "ms.");
                }
                catch (Exception ex)
                {
                    ModRuntime.Log("Não foi possível ler Configuração.txt do Oneko; usando padrão: " + ex.Message);
                }
            }
            private static bool IsStudioProcessRunning(int pid)
            {
                try
                {
                    using (Process process = Process.GetProcessById(pid))
                    {
                        process.Refresh();
                        if (process.HasExited) return false;
                        return process.ProcessName.StartsWith("RobloxStudio", StringComparison.OrdinalIgnoreCase);
                    }
                }
                catch { return false; }
            }

            private void Animate(object sender, EventArgs e)
            {
                if (!File.Exists(_markerPath) || !IsStudioProcessRunning(_studioPid))
                {
                    _timer.Stop();
                    Close();
                    return;
                }

                Point pointer = Cursor.Position;
                Rectangle work = Screen.FromPoint(pointer).WorkingArea;
                Rectangle bounds = new Rectangle(
                    work.Left + Width / 2,
                    work.Top + Height,
                    Math.Max(1, work.Width - Width),
                    Math.Max(1, work.Height - Height));

                int pointerX = pointer.X + OffsetX;
                int pointerY = pointer.Y + OffsetY;
                double pointerDx = pointerX - _catX;
                double pointerDy = _catY - pointerY;
                double pointerDistance = Math.Sqrt(pointerDx * pointerDx + pointerDy * pointerDy);
                int mx = pointerX;
                int my = pointerY;
                if (pointerDistance > 0.001 && _followDistance > 0)
                {
                    mx = pointerX - (int)Math.Round(pointerDx / pointerDistance * _followDistance);
                    my = pointerY + (int)Math.Round(pointerDy / pointerDistance * _followDistance);
                }
                EdgePosition? edge = null;
                int x = mx;
                int y = my;

                if (!bounds.Contains(mx, my))
                {
                    if (y < bounds.Top) { y = bounds.Top; edge = EdgePosition.Over; }
                    if (y > bounds.Bottom) { y = bounds.Bottom; edge = EdgePosition.Under; }
                    if (x < bounds.Left) { x = bounds.Left; edge = EdgePosition.Left; }
                    if (x > bounds.Right) { x = bounds.Right; edge = EdgePosition.Right; }
                }

                int dx = x - _catX;
                int dy = _catY - y;
                double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
                double theta = Math.Atan2(dy, dx);

                _mouseMoved = _mouseMoved || distance > _triggerDistance;
                _sleepMs = Math.Max(0, _sleepMs - TimerDelay);
                if (_sleepMs == 0)
                    AnimateCat(edge, theta, distance, bounds);

                Invalidate();
            }

            private void AnimateCat(EdgePosition? edge, double theta, double distance, Rectangle bounds)
            {
                bool move = false;

                if (_state == 0)
                {
                    if (_initialFrame < 33)
                    {
                        move = true;
                        _sleepMs = LoadDelay;
                        _catX = bounds.Left + bounds.Width / 2;
                        _catY = bounds.Top + bounds.Height / 2;
                        _frame = _initialFrame;
                        _initialFrame++;
                    }
                    else
                    {
                        _state = 1;
                    }
                }
                else if (_state == 1)
                {
                    move = true;
                    _sleepMs = _runDelay;

                    double step = Math.Min(_runDistance, distance);
                    _catX = (int)(_catX + Math.Cos(theta) * step);
                    _catY = (int)(_catY - Math.Sin(theta) * step);
                    distance -= step;
                    if (distance < _catchDistance)
                        _state = 2;

                    const double pi = Math.PI;
                    if (theta >= -pi / 8 && theta <= pi / 8)
                        _frame = _frame == 5 ? 6 : 5;
                    if (theta > pi / 8 && theta < 3 * pi / 8)
                        _frame = _frame == 3 ? 4 : 3;
                    if (theta >= 3 * pi / 8 && theta <= 5 * pi / 8)
                        _frame = _frame == 1 ? 2 : 1;
                    if (theta > 5 * pi / 8 && theta < 7 * pi / 8)
                        _frame = _frame == 15 ? 16 : 15;
                    if (theta >= 7 * pi / 8 || theta <= -7 * pi / 8)
                        _frame = _frame == 13 ? 14 : 13;
                    if (theta > -7 * pi / 8 && theta < -5 * pi / 8)
                        _frame = _frame == 11 ? 12 : 11;
                    if (theta >= -5 * pi / 8 && theta <= -3 * pi / 8)
                        _frame = _frame == 9 ? 10 : 9;
                    if (theta > -3 * pi / 8 && theta < -pi / 8)
                        _frame = _frame == 7 ? 8 : 7;

                    _mouseMoved = false;
                }
                else
                {
                    switch (_frame)
                    {
                        case 0:
                            if (edge.HasValue)
                            {
                                _sleepMs = SharpenDelay;
                                switch (edge.Value)
                                {
                                    case EdgePosition.Over: _frame = 17; break;
                                    case EdgePosition.Under: _frame = 21; break;
                                    case EdgePosition.Left: _frame = 23; break;
                                    case EdgePosition.Right: _frame = 19; break;
                                }
                            }
                            else
                            {
                                _sleepMs = SitDelay;
                                _frame = 31;
                            }
                            break;

                        case 17:
                            _sleepMs = SharpenDelay;
                            _frame = 18;
                            _loop1++;
                            if (_loop1 == 6) { _frame = 27; _loop1 = 0; }
                            break;
                        case 18:
                            _sleepMs = SharpenDelay;
                            _frame = 17;
                            break;
                        case 21:
                            _sleepMs = SharpenDelay;
                            _frame = 22;
                            _loop1++;
                            if (_loop1 == 6) { _frame = 27; _loop1 = 0; }
                            break;
                        case 22:
                            _sleepMs = SharpenDelay;
                            _frame = 21;
                            break;
                        case 23:
                            _sleepMs = SharpenDelay;
                            _frame = 24;
                            _loop1++;
                            if (_loop1 == 6) { _frame = 27; _loop1 = 0; }
                            break;
                        case 24:
                            _sleepMs = SharpenDelay;
                            _frame = 23;
                            break;
                        case 19:
                            _sleepMs = SharpenDelay;
                            _frame = 20;
                            _loop1++;
                            if (_loop1 == 6) { _frame = 27; _loop1 = 0; }
                            break;
                        case 20:
                            _sleepMs = SharpenDelay;
                            _frame = 19;
                            break;
                        case 31:
                            _sleepMs = SitDelay;
                            _frame = 25;
                            _loop1++;
                            if (_loop1 == 6)
                            {
                                _sleepMs = ScratchDelay;
                                _frame = 27;
                                _loop1 = 0;
                            }
                            break;
                        case 25:
                            _sleepMs = SitDelay;
                            _frame = 31;
                            break;
                        case 27:
                            _sleepMs = ScratchDelay;
                            _frame = 28;
                            break;
                        case 28:
                            _frame = 27;
                            _loop2++;
                            if (_loop2 == 4)
                            {
                                _frame = 26;
                                _sleepMs = YawnDelay;
                                _loop2 = 0;
                            }
                            break;
                        case 26:
                            _frame = 29;
                            _sleepMs = SleepDelay;
                            break;
                        case 29:
                            _frame = 30;
                            _sleepMs = SleepDelay;
                            break;
                        case 30:
                            _frame = 29;
                            _sleepMs = SleepDelay;
                            break;
                        default:
                            _frame = 0;
                            break;
                    }

                    if (_mouseMoved)
                    {
                        _sleepMs = SurpriseDelay;
                        _frame = 32;
                        _loop1 = 0;
                        _loop2 = 0;
                        _state = 1;
                    }
                }

                if (move)
                    Location = new Point(_catX - 16, _catY - 30);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // Clear the previous sprite before drawing the current animation frame.
                // Without this, old pixels remain on the transparent overlay and all 32
                // poses accumulate into one composite image.
                e.Graphics.Clear(Color.Fuchsia);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (_frame < 0 || _frame > 32 || _sprites[_frame] == null) return;
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                e.Graphics.DrawImageUnscaled(_sprites[_frame], 0, 0);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                if (_timer != null)
                {
                    _timer.Stop();
                    _timer.Dispose();
                }

                for (int i = 1; i <= 32; i++)
                {
                    if (_sprites[i] != null)
                        _sprites[i].Dispose();
                }
                base.OnFormClosed(e);
            }
        }

    }
}
