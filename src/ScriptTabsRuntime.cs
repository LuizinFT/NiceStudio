using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace StudioChroma
{
    // Anima a lista de scripts abertos (abas de documento do Studio).
    // As abas nao tem janela propria, entao sao lidas por UI Automation.
    internal static partial class MotionRuntime
    {
        private const string ScriptTabBarClass = "Qtitan::DockDocumentAreaTabBar";

        private sealed class TabInfo
        {
            public string Name;
            public Rectangle Rect;
        }

        private sealed class TabBarState
        {
            public AutomationElement Element;
            public string Id;
            public Rectangle Rect;
            public List<TabInfo> Tabs;
            public Bitmap Image;
            public Rectangle ImageRect;
            public double NextCapture;
            public int Background = DockBackground;

            public void DropImages()
            {
                if (Image != null) Image.Dispose();
                Image = null;
            }
        }

        private sealed class TabAnimation
        {
            public OverlayWindow Overlay;
            public Rectangle Rect;
            public bool Open;
            public double Start, Duration;
            public int[] Source, Frame;
            public int Background;
        }

        private sealed class ScriptTabAnimator
        {
            private readonly int _pid;
            private readonly string _configPath, _markerPath;
            private readonly AutoResetEvent _wake = new AutoResetEvent(false);
            private readonly List<TabAnimation> _animations = new List<TabAnimation>();
            private List<TabBarState> _bars = new List<TabBarState>();
            private MotionConfig _config = new MotionConfig();
            private IntPtr _main = IntPtr.Zero;
            private double _nextConfig, _nextScan, _nextTabRead, _nextFrame, _lastStructureScan;
            private AutomationElement _observedRoot;
            private StructureChangedEventHandler _structureHandler;
            private volatile int _structureSignal;
            private int _errors, _tabAnimationLogs;
            private bool _loggedBars;
            private volatile bool _stop;

            public ScriptTabAnimator(int pid, string configPath, string markerPath)
            {
                _pid = pid;
                _configPath = configPath;
                _markerPath = markerPath;
            }

            public void Stop() { _stop = true; try { _wake.Set(); } catch { } }

            private static double Now()
            {
                return (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
            }

            public void Run()
            {
                try
                {
                    while (!_stop && File.Exists(_markerPath))
                    {
                        try { Step(); }
                        catch (Exception ex)
                        {
                            if (_errors++ < 10) ModRuntime.Log("Animações Fluidas (abas de scripts): " + ex.GetType().FullName + ": " + ex.ToString());
                            Reset();
                            Thread.Sleep(500);
                        }
                        MSG msg;
                        while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                        {
                            TranslateMessage(ref msg);
                            DispatchMessage(ref msg);
                        }
                        // Mantém o quadro em ~60 Hz, mas eventos UIA acordam este loop
                        // imediatamente, para cobrir a aba assim que o Qt a cria/remove.
                        _wake.WaitOne(!_config.AnimateScriptTabs ? 300 : (_animations.Count > 0 ? 16 : 20));
                    }
                }
                finally
                {
                    Reset();
                    try { _wake.Dispose(); } catch { }
                }
            }

            private void Reset()
            {
                foreach (TabAnimation anim in _animations)
                {
                    try { if (anim.Overlay != null) anim.Overlay.Dispose(); } catch { }
                }
                _animations.Clear();
                foreach (TabBarState bar in _bars) bar.DropImages();
                _bars.Clear();
                DetachStructureObserver();
                _nextScan = 0;
                _nextTabRead = 0;
                _nextFrame = 0;
            }

            private void AttachStructureObserver()
            {
                if (_observedRoot != null || _main == IntPtr.Zero) return;
                try
                {
                    _observedRoot = AutomationElement.FromHandle(_main);
                    _structureHandler = delegate(object sender, StructureChangedEventArgs args)
                    {
                        Interlocked.Exchange(ref _structureSignal, 1);
                        // Interrompe a espera do loop imediatamente: nao aguarda o tick de 16 ms.
                        try { _wake.Set(); } catch { }
                    };
                    Automation.AddStructureChangedEventHandler(_observedRoot, TreeScope.Descendants, _structureHandler);
                    Interlocked.Exchange(ref _structureSignal, 1);
                    ModRuntime.Log("Animações Fluidas (abas): observador de alterações da árvore UI Automation ativo.");
                }
                catch (Exception ex)
                {
                    _observedRoot = null;
                    _structureHandler = null;
                    if (_errors++ < 10) ModRuntime.Log("Animações Fluidas (abas): não foi possível registrar o observador UIA: " + ex);
                }
            }

            private void DetachStructureObserver()
            {
                try
                {
                    if (_observedRoot != null && _structureHandler != null)
                        Automation.RemoveStructureChangedEventHandler(_observedRoot, _structureHandler);
                }
                catch { }
                _observedRoot = null;
                _structureHandler = null;
                Interlocked.Exchange(ref _structureSignal, 0);
            }

            private void Step()
            {
                double now = Now();
                if (now >= _nextConfig)
                {
                    _nextConfig = now + 0.5;
                    _config = ReadConfig(_configPath);
                    IntPtr previousMain = _main;
                    _main = ModRuntime.FindStudioMainWindow(_pid);
                    if (previousMain != _main && _observedRoot != null) Reset();
                }
                IntPtr foreground = GetForegroundWindow();
                uint foregroundPid = 0;
                if (foreground != IntPtr.Zero) GetWindowThreadProcessId(foreground, out foregroundPid);
                if (!_config.AnimateScriptTabs || _main == IntPtr.Zero || IsIconic(_main) || foregroundPid != (uint)_pid)
                {
                    if (_bars.Count > 0 || _animations.Count > 0 || _observedRoot != null) Reset();
                    return;
                }
                AttachStructureObserver();
                bool structureChanged = Interlocked.Exchange(ref _structureSignal, 0) != 0;
                if (structureChanged)
                {
                    // Responde à alteração no mesmo ciclo, sem aguardar o próximo polling.
                    _nextTabRead = Math.Min(_nextTabRead, now);
                    if (now - _lastStructureScan >= 0.060) _nextScan = Math.Min(_nextScan, now);
                    else Interlocked.Exchange(ref _structureSignal, 1);
                }
                if (now >= _nextScan)
                {
                    // Eventos UIA acordam a descoberta quase imediatamente; a varredura
                    // periódica é apenas uma recuperação para eventos perdidos.
                    _nextScan = now + 1.0;
                    _lastStructureScan = now;
                    ScanBars();
                }
                // A barra é pequena; leitura a 50 Hz reduz o atraso entre o Qt criar/remover
                // a aba e o overlay cobrir a área antes que o usuário veja o estado completo.
                if (now >= _nextTabRead)
                {
                    _nextTabRead = now + 0.020;
                    foreach (TabBarState bar in _bars)
                    {
                        try { Update(bar); }
                        catch (ElementNotAvailableException) { Interlocked.Exchange(ref _structureSignal, 1); }
                    }
                }
                if (now >= _nextFrame)
                {
                    _nextFrame = now + 0.016;
                    Advance();
                }
            }

            private void ScanBars()
            {
                AutomationElement root = AutomationElement.FromHandle(_main);
                AutomationElementCollection found = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ClassNameProperty, ScriptTabBarClass));
                List<TabBarState> next = new List<TabBarState>();
                foreach (AutomationElement element in found)
                {
                    string id = string.Join(".", Array.ConvertAll(element.GetRuntimeId(), delegate(int i) { return i.ToString(); }));
                    TabBarState state = _bars.Find(delegate(TabBarState b) { return b.Id == id; });
                    if (state == null) state = new TabBarState { Id = id };
                    state.Element = element;
                    next.Add(state);
                }
                foreach (TabBarState old in _bars)
                    if (!next.Contains(old)) old.DropImages();
                _bars = next;
                if (!_loggedBars && next.Count > 0)
                {
                    _loggedBars = true;
                    ModRuntime.Log("Animações Fluidas (abas): " + next.Count + " barra(s) de documentos encontrada(s) no Roblox Studio.");
                }
            }

            private static Rectangle ToRectangle(System.Windows.Rect r)
            {
                if (r.IsEmpty || double.IsInfinity(r.Width) || double.IsInfinity(r.X) ||
                    double.IsNaN(r.Width) || double.IsNaN(r.Height) || r.Width < 0 || r.Height < 0 ||
                    r.Width > 4096 || r.Height > 256) return Rectangle.Empty;
                return new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
            }

            private static List<TabInfo> ReadTabs(AutomationElement element, out Rectangle barRect)
            {
                List<TabInfo> tabs = new List<TabInfo>();
                barRect = ToRectangle(element.Current.BoundingRectangle);
                AutomationElementCollection items = element.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));
                foreach (AutomationElement item in items)
                {
                    // Current é mais resiliente do que Cached quando o Qt recria
                    // rapidamente um TabItem após o duplo clique no Explorer.
                    try
                    {
                        string name = item.Current.Name ?? "";
                        Rectangle rect = ToRectangle(item.Current.BoundingRectangle);
                        if (!rect.IsEmpty) tabs.Add(new TabInfo { Name = name, Rect = rect });
                    }
                    catch (ElementNotAvailableException) { }
                }
                return tabs;
            }

            private static bool SameTabs(List<TabInfo> a, List<TabInfo> b)
            {
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                    if (a[i].Name != b[i].Name || a[i].Rect != b[i].Rect) return false;
                return true;
            }

            private void Update(TabBarState bar)
            {
                Rectangle barRect;
                List<TabInfo> tabs = ReadTabs(bar.Element, out barRect);
                if (barRect.Width < 20 || barRect.Height < 8) return;
                List<TabInfo> old = bar.Tabs;
                bool moved = bar.Rect != barRect;
                bar.Tabs = tabs;
                bar.Rect = barRect;
                if (old == null || moved)
                {
                    bar.DropImages();
                    bar.NextCapture = 0;
                    return;
                }

                double now = Now();
                if (!SameTabs(old, tabs))
                {
                    // Calcula inclusões e remoções independentemente da diferença de
                    // quantidade. Assim também anima substituições rápidas (abre/fecha)
                    // e não perde mudanças quando a contagem final permanece igual.
                    List<int> added = Unmatched(tabs, old);
                    List<int> removed = Unmatched(old, tabs);
                    if (_config.AnimateOpen)
                    {
                        int count = Math.Min(6, added.Count);
                        for (int i = 0; i < count; i++) StartOpen(bar, tabs[added[i]]);
                    }
                    if (_config.AnimateClose)
                    {
                        int count = Math.Min(6, removed.Count);
                        for (int i = 0; i < count; i++) StartClose(bar, ClickedTab(old, removed[i]));
                    }
                    // A captura anterior é usada primeiro no fechamento; só depois
                    // substituímos o cache pelo novo estado visível da barra.
                    ReplaceBarImage(bar, Capture(barRect));
                    bar.NextCapture = now + 0.02;
                    return;
                }

                // Mantém uma captura anterior recente para o clique no X; ela precisa
                // existir antes de o Qt remover a aba da árvore de acessibilidade.
                if (now >= bar.NextCapture)
                {
                    bar.NextCapture = now + 0.02;
                    ReplaceBarImage(bar, Capture(barRect));
                    if (bar.Image != null)
                    {
                        int right = barRect.Left;
                        foreach (TabInfo tab in tabs) right = Math.Max(right, tab.Rect.Right);
                        if (right + 12 < barRect.Right)
                        {
                            try { bar.Background = bar.Image.GetPixel(right + 10 - barRect.Left, barRect.Height / 2).ToArgb(); }
                            catch { }
                        }
                    }
                }
            }

            private static void ReplaceBarImage(TabBarState bar, Bitmap image)
            {
                if (image == null) return;
                if (bar.Image != null) bar.Image.Dispose();
                bar.Image = image;
                bar.ImageRect = bar.Rect;
            }

            // Indices de "from" sem par em "other" (subsequencia comum pelos nomes).
            private static List<int> Unmatched(List<TabInfo> from, List<TabInfo> other)
            {
                int n = from.Count, m = other.Count;
                int[,] lcs = new int[n + 1, m + 1];
                for (int i = n - 1; i >= 0; i--)
                    for (int j = m - 1; j >= 0; j--)
                        lcs[i, j] = from[i].Name == other[j].Name ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
                List<int> result = new List<int>();
                int a = 0, c = 0;
                while (a < n)
                {
                    if (c < m && from[a].Name == other[c].Name) { a++; c++; }
                    else if (c < m && lcs[a, c + 1] > lcs[a + 1, c]) c++;
                    else result.Add(a++);
                }
                return result;
            }

            // Com nomes repetidos, a aba fechada e a que esta sob o cursor (clique no X).
            private static TabInfo ClickedTab(List<TabInfo> old, int index)
            {
                Point cursor = System.Windows.Forms.Cursor.Position;
                foreach (TabInfo tab in old)
                    if (tab.Name == old[index].Name && tab.Rect.Contains(cursor)) return tab;
                return old[index];
            }

            private static Bitmap Capture(Rectangle rect)
            {
                // A barra de documentos deve ser pequena. Recuse geometrias anormais
                // para impedir alocacoes gigantescas quando o Qt retorna bounds invalidos.
                if (rect.Width < 8 || rect.Height < 8 || rect.Width > 4096 || rect.Height > 256 ||
                    (long)rect.Width * rect.Height > 524288) return null;
                try
                {
                    Bitmap bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bitmap))
                        g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
                    return bitmap;
                }
                catch { return null; }
            }

            private void StartOpen(TabBarState bar, TabInfo tab)
            {
                Rectangle rect = Rectangle.Intersect(tab.Rect, bar.Rect);
                if (rect.Width < 8 || rect.Height < 8) return;
                int background = bar.Background | unchecked((int)0xFF000000);
                int[] source = null;
                using (Bitmap bitmap = Capture(rect))
                {
                    if (bitmap != null) source = BitmapPixels(bitmap);
                }
                // Se a captura falhar, ainda cobrimos a aba de imediato e fazemos a
                // cortina desaparecer. Normalmente a imagem real desliza da esquerda.
                if (source == null)
                {
                    source = new int[rect.Width * rect.Height];
                    for (int i = 0; i < source.Length; i++) source[i] = background;
                }
                Start(rect, source, true, background);
                if (_tabAnimationLogs++ < 80)
                    ModRuntime.Log("Animações Fluidas (abas): abertura Sine InOut de '" + tab.Name + "' em " + rect.Width + "x" + rect.Height + ".");
            }

            private static int[] BitmapPixels(Bitmap bitmap)
            {
                int width = bitmap.Width, height = bitmap.Height;
                int[] pixels = new int[width * height];
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * width, width);
                }
                finally { bitmap.UnlockBits(data); }
                for (int i = 0; i < pixels.Length; i++) pixels[i] |= unchecked((int)0xFF000000);
                return pixels;
            }

            private void StartClose(TabBarState bar, TabInfo tab)
            {
                Rectangle rect = Rectangle.Intersect(tab.Rect, bar.Image != null ? bar.ImageRect : bar.Rect);
                if (rect.Width < 8 || rect.Height < 8) return;
                int[] source = new int[rect.Width * rect.Height];
                if (bar.Image == null)
                {
                    int background = bar.Background | unchecked((int)0xFF000000);
                    for (int i = 0; i < source.Length; i++) source[i] = background;
                    Start(rect, source, false, background);
                    if (_tabAnimationLogs++ < 80)
                        ModRuntime.Log("Animações Fluidas (abas): fechamento Sine InOut de '" + tab.Name + "' (captura de segurança).");
                    return;
                }
                BitmapData data = bar.Image.LockBits(
                    new Rectangle(rect.X - bar.ImageRect.X, rect.Y - bar.ImageRect.Y, rect.Width, rect.Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < rect.Height; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), source, y * rect.Width, rect.Width);
                }
                finally { bar.Image.UnlockBits(data); }
                for (int i = 0; i < source.Length; i++) source[i] |= unchecked((int)0xFF000000);
                Start(rect, source, false, bar.Background | unchecked((int)0xFF000000));
                if (_tabAnimationLogs++ < 80)
                    ModRuntime.Log("Animações Fluidas (abas): fechamento Sine InOut de '" + tab.Name + "' com captura anterior.");
            }

            private void Start(Rectangle rect, int[] source, bool open, int background)
            {
                if (source == null || source.Length != rect.Width * rect.Height || _animations.Count >= 8) return;
                TabAnimation anim = new TabAnimation();
                anim.Rect = rect;
                anim.Open = open;
                anim.Source = source;
                anim.Frame = new int[source.Length];
                anim.Background = background | unchecked((int)0xFF000000);
                if (open)
                {
                    // O primeiro quadro é uma cobertura opaca; nunca mostramos a nova
                    // aba inteira antes do movimento começar.
                    for (int i = 0; i < anim.Frame.Length; i++) anim.Frame[i] = anim.Background;
                }
                else Array.Copy(source, anim.Frame, source.Length);
                anim.Duration = Math.Max(0.06, _config.DurationMs / 1000.0);
                anim.Overlay = new OverlayWindow();
                anim.Overlay.SetOwner(_main);
                anim.Overlay.Prepare(anim.Frame, rect.Width, rect.Height);
                anim.Start = Now();
                anim.Overlay.Present(rect.X, rect.Y, 255, true);
                _animations.Add(anim);
            }

            // Sine InOut varrendo na horizontal. Abrir: esquerda para a direita.
            // Fechar: o inverso, a aba some da direita para a esquerda.
            private void Advance()
            {
                double now = Now();
                for (int i = _animations.Count - 1; i >= 0; i--)
                {
                    TabAnimation anim = _animations[i];
                    double p = (now - anim.Start) / anim.Duration;
                    if (p >= 1.0)
                    {
                        anim.Overlay.Dispose();
                        _animations.RemoveAt(i);
                        continue;
                    }
                    // Curva Sine InOut: acelera e desacelera suavemente, sem salto
                    // inicial/final (equivalente a easeInOutSine).
                    double eased = 0.5 - 0.5 * Math.Cos(Math.PI * p);
                    int w = anim.Rect.Width, h = anim.Rect.Height;
                    double soft = Math.Max(12.0, w * 0.22);
                    double front = anim.Open ? -soft + eased * (w + soft) : w - eased * (w + soft);
                    for (int x = 0; x < w; x++)
                    {
                        double amount = anim.Open
                            ? (front - x + soft) / soft
                            : (front + soft - x) / soft;
                        int a = (int)Math.Round(255 * Math.Max(0.0, Math.Min(1.0, amount)));
                        for (int y = 0; y < h; y++)
                        {
                            int index = y * w + x;
                            int c = anim.Source[index];
                            if (anim.Open)
                            {
                                // A imagem real da aba é revelada progressivamente sobre
                                // uma cortina opaca; o conteúdo nativo fica coberto até o fim.
                                int inv = 255 - a;
                                int r = (((c >> 16) & 0xFF) * a + ((anim.Background >> 16) & 0xFF) * inv + 127) / 255;
                                int g = (((c >> 8) & 0xFF) * a + ((anim.Background >> 8) & 0xFF) * inv + 127) / 255;
                                int b = ((c & 0xFF) * a + (anim.Background & 0xFF) * inv + 127) / 255;
                                anim.Frame[index] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                            }
                            else
                            {
                                int r = ((c >> 16) & 0xFF) * a / 255;
                                int g = ((c >> 8) & 0xFF) * a / 255;
                                int b = (c & 0xFF) * a / 255;
                                anim.Frame[index] = (a << 24) | (r << 16) | (g << 8) | b;
                            }
                        }
                    }
                    anim.Overlay.Present(anim.Rect.X, anim.Rect.Y, 255, true);
                }
            }
        }
    }
}
