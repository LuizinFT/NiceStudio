using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace StudioChroma
{
    /// <summary>
    /// Visual Vidro: amplia o viewport 3D nativo para ocupar a area de trabalho
    /// atras dos paineis laterais/inferiores. Somente esses paineis recebem vidro;
    /// o viewport central, a interface do jogo e o HUD permanecem sem opacidade global.
    /// </summary>
    internal static class GlassRuntime
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const uint LWA_ALPHA = 0x00000002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const int GW_HWNDNEXT = 2;
        private const int GW_HWNDPREV = 3;
        private const int GW_CHILD = 5;
        private const int WM_SETREDRAW = 0x000B;
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;
        private const uint RDW_INVALIDATE = 0x0001;
        private const uint RDW_ERASE = 0x0004;
        private const uint RDW_ALLCHILDREN = 0x0080;
        private const uint RDW_UPDATENOW = 0x0100;
        private const int ACCENT_DISABLED = 0;
        private const int ACCENT_ENABLE_TRANSPARENTGRADIENT = 2;
        private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
        private const int WCA_ACCENT_POLICY = 19;

        private const string PanelMarker = "NiceStudio.VisualVidro.Panel";
        private const string PanelStyle = "NiceStudio.VisualVidro.PanelStyle";
        private const string PanelAlpha = "NiceStudio.VisualVidro.PanelAlpha";
        private const string PanelFlags = "NiceStudio.VisualVidro.PanelFlags";
        private const string PanelGlassAlpha = "NiceStudio.VisualVidro.GlassAlpha";
        private const string PanelKey = "NiceStudio.VisualVidro.PanelKey";
        private const string LayoutMarker = "NiceStudio.VisualVidro.Layout";
        private const string LayoutLeft = "NiceStudio.VisualVidro.Left";
        private const string LayoutTop = "NiceStudio.VisualVidro.Top";
        private const string LayoutRight = "NiceStudio.VisualVidro.Right";
        private const string LayoutBottom = "NiceStudio.VisualVidro.Bottom";
        private const string LayoutPrevious = "NiceStudio.VisualVidro.Previous";
        private const string LayoutZMarker = "NiceStudio.VisualVidro.ZOrder";
        private const string BlurMarker = "NiceStudio.VisualVidro.Blur";

        private const int DefaultOpacityPercent = 60;
        private const int MinOpacityPercent = 30;
        private const int MaxOpacityPercent = 100;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENT_POLICY
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWCOMPOSITIONATTRIBDATA
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        private delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int maxCount);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool SetProp(IntPtr hwnd, string name, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr GetProp(IntPtr hwnd, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr RemoveProp(IntPtr hwnd, string name);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

        private sealed class GlassConfig
        {
            public int OpacityPercent = DefaultOpacityPercent;
            public bool Blur;
        }

        private sealed class LayoutInfo
        {
            public IntPtr Viewport, Body, DockHost, Center, Toolbar;
            public List<IntPtr> CenterPath;
            public IntPtr LeftPanel, RightPanel, BottomPanel;
            public Rectangle BodyRect;
            public int TabsHeight, ToolbarHeight;
        }

        private static GlassConfig ReadConfig(string path)
        {
            GlassConfig config = new GlassConfig();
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
                    if (key.Equals("Opacidade", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("Opacity", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("Transparencia", StringComparison.OrdinalIgnoreCase))
                    {
                        int percent;
                        if (int.TryParse(value.Replace("%", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out percent))
                            config.OpacityPercent = Math.Max(MinOpacityPercent, Math.Min(MaxOpacityPercent, percent));
                    }
                    else if (key.Equals("Desfoque", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("Blur", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("VidroFosco", StringComparison.OrdinalIgnoreCase))
                    {
                        bool flag; int number;
                        if (bool.TryParse(value, out flag)) config.Blur = flag;
                        else if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) config.Blur = number != 0;
                        else config.Blur = value.Equals("sim", StringComparison.OrdinalIgnoreCase) ||
                            value.Equals("on", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            return config;
        }

        internal static void Run(int studioPid, string configPath, string markerPath)
        {
            bool created;
            string helperPidPath = ModRuntime.GetHelperPidPath("Glass", studioPid);
            using (Mutex instance = new Mutex(true, @"Local\NiceStudio.VisualVidro." + studioPid, out created))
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
                    RunLoop(studioPid, configPath, markerPath);
                }
                catch (Exception ex)
                {
                    ModRuntime.Log("Visual Vidro: falha no auxiliar do Studio PID " + studioPid + ": " + ex);
                }
                finally
                {
                    try { if (File.Exists(helperPidPath)) File.Delete(helperPidPath); } catch { }
                    try { instance.ReleaseMutex(); } catch { }
                }
            }
        }

        private static void RunLoop(int studioPid, string configPath, string markerPath)
        {
            IntPtr appliedWindow = IntPtr.Zero;
            IntPtr trackedViewport = IntPtr.Zero;
            DateTime nextSearch = DateTime.MinValue;
            DateTime nextLayoutCheck = DateTime.MinValue;
            DateTime mismatchSince = DateTime.MinValue;
            DateTime lastLayoutApply = DateTime.MinValue;
            DateTime configWriteUtc = DateTime.MinValue;
            Rectangle lastAttemptBodyRect = Rectangle.Empty;
            GlassConfig config = new GlassConfig();
            bool configLoaded = false;
            bool loggedTransparencyFailure = false;
            bool glassApplied = false;
            bool underlayApplied = false;
            bool loggedNoWindow = false;
            bool loggedNoLayout = false;

            try
            {
                ModRuntime.Log("Visual Vidro: auxiliar iniciado para o Roblox Studio PID " + studioPid + ".");
                while (File.Exists(markerPath) && ModRuntime.IsStudioProcessRunning(studioPid))
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(configPath) && File.Exists(configPath))
                        {
                            DateTime writeUtc = File.GetLastWriteTimeUtc(configPath);
                            if (!configLoaded || writeUtc != configWriteUtc)
                            {
                                config = ReadConfig(configPath);
                                configWriteUtc = writeUtc;
                                configLoaded = true;
                            }
                        }
                    }
                    catch { }

                    IntPtr window = ModRuntime.FindStudioMainWindow(studioPid);
                    if (window == IntPtr.Zero || !IsWindow(window))
                    {
                        if (!loggedNoWindow) { loggedNoWindow = true; ModRuntime.Log("Visual Vidro: janela do Studio indisponivel/minimizada; aguardando restauracao."); }
                        // FindStudioMainWindow ignora janelas minimizadas. Restaure o
                        // alpha usando o ultimo HWND conhecido antes de aguardar o restore.
                        if (glassApplied && appliedWindow != IntPtr.Zero && IsWindow(appliedWindow))
                        {
                            RestoreSavedWindows(appliedWindow);
                            glassApplied = false;
                            ModRuntime.Log("Visual Vidro: transparencia removida durante minimizacao do Studio.");
                        }
                        Thread.Sleep(120);
                        continue;
                    }

                    if (window != appliedWindow)
                    {
                        if (appliedWindow != IntPtr.Zero && IsWindow(appliedWindow)) RestoreSavedWindows(appliedWindow);
                        // Restore geometry saved by an earlier Visual Vidro build, if any.
                        // This is a one-time recovery; this build never changes viewport geometry.
                        RestoreSavedWindows(window);
                        appliedWindow = window;
                        trackedViewport = IntPtr.Zero;
                        nextSearch = DateTime.MinValue;
                        nextLayoutCheck = DateTime.MinValue;
                        mismatchSince = DateTime.MinValue;
                        lastLayoutApply = DateTime.MinValue;
                        lastAttemptBodyRect = Rectangle.Empty;
                        loggedTransparencyFailure = false;
                    }

                    if (!IsWindowVisible(window) || IsIconic(window))
                    {
                        if (glassApplied)
                        {
                            RestoreSavedWindows(window);
                            glassApplied = false;
                        }
                        Thread.Sleep(120);
                        continue;
                    }

                    DateTime now = DateTime.UtcNow;
                    if (trackedViewport == IntPtr.Zero || !IsWindow(trackedViewport) || !IsWindowVisible(trackedViewport) || now >= nextSearch)
                    {
                        trackedViewport = FindStudioViewport(window);
                        nextSearch = now.AddMilliseconds(750);
                    }

                    if (trackedViewport == IntPtr.Zero)
                    {
                        Thread.Sleep(100);
                        continue;
                    }

                    if (now >= nextLayoutCheck)
                    {
                        nextLayoutCheck = now.AddMilliseconds(100);
                        LayoutInfo layout;
                        if (TryLocateLayout(window, trackedViewport, out layout))
                        {
                            // O Windows move janelas minimizadas/ocultas para coordenadas
                            // como 32000. Nunca expanda a hierarquia Qt nesse estado: espere
                            // a janela voltar para a area visivel do monitor.
                            if (!IsLayoutOnScreen(layout))
                            {
                                // Nao altere a geometria de docks quando o Studio ainda
                                // estiver recompondo a janela apos minimizar/restaurar.
                                Thread.Sleep(80);
                                continue;
                            }
                            // Expande o viewport por tras do layout sem tocar nos docks laterais.
                            if (!underlayApplied || NeedsExpandedLayout(layout))
                            {
                                if (ApplyViewportUnderlayLayout(layout))
                                {
                                    underlayApplied = true;
                                    ModRuntime.Log("Visual Vidro: viewport expandido por tras do layout; docks preservados.");
                                }
                            }
                            List<IntPtr> panels = GetGlassPanels(layout);
                            bool panelFailure = false;
                            byte alpha = (byte)Math.Max(1, Math.Min(255,
                                (int)Math.Round(config.OpacityPercent * 255.0 / 100.0, MidpointRounding.AwayFromZero)));
                            foreach (IntPtr panel in panels)
                            {
                                byte panelAlpha = (ContainsWindow(layout.RightPanel, panel) || panel == layout.RightPanel ||
                                    ContainsWindow(layout.BottomPanel, panel) || panel == layout.BottomPanel)
                                    ? (byte)165 : alpha;
                                if (!ApplyPanelGlass(panel, panelAlpha, config.Blur)) panelFailure = true;
                            }

                            if (panelFailure && !loggedTransparencyFailure)
                            {
                                loggedTransparencyFailure = true;
                                ModRuntime.Log("Visual Vidro: um dos paineis nao aceitou o efeito de transparencia.");
                            }
                            if (!panelFailure)
                            {
                                loggedTransparencyFailure = false;
                                glassApplied = panels.Count > 0;
                                if (panels.Count > 0 && lastLayoutApply == DateTime.MinValue)
                                {
                                    lastLayoutApply = now;
                                    ModRuntime.Log("Visual Vidro: alpha aplicado nas superficies centrais/direita/inferior: " +
                                        string.Join(",", panels.ConvertAll(delegate(IntPtr h) { return "0x" + h.ToInt64().ToString("X"); }).ToArray()) +
                                        "; Toolbox excluida; opacidade=" + config.OpacityPercent + "%.");
                                }
                            }
                        }
                        else if (!loggedNoLayout)
                        {
                            loggedNoLayout = true;
                            ModRuntime.Log("Visual Vidro: estrutura Qt nao localizada para viewport 0x" + trackedViewport.ToInt64().ToString("X") + ".");
                        }
                    }
                    Thread.Sleep(24);
                }
            }
            finally
            {
                if (appliedWindow != IntPtr.Zero && IsWindow(appliedWindow)) RestoreSavedWindows(appliedWindow);
                ModRuntime.Log("Visual Vidro: auxiliar encerrado para o Roblox Studio PID " + studioPid + ".");
            }
        }

        private static IntPtr LargestVisibleChildByArea(IntPtr parent)
        {
            IntPtr best = IntPtr.Zero;
            long bestArea = -1;
            if (parent == IntPtr.Zero || !IsWindow(parent)) return best;
            for (IntPtr child = GetWindow(parent, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (!IsWindowVisible(child)) continue;
                RECT rect;
                if (!GetWindowRect(child, out rect)) continue;
                long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                if (area > bestArea) { bestArea = area; best = child; }
            }
            return best;
        }

        private static IntPtr FindCentralSurfaceFallback(IntPtr main)
        {
            // Quando a aba 3D esta oculta, nao existe uma folha visivel para detectar.
            // Encontra o dock central pela maior cadeia de janelas e mantém o vidro ativo.
            IntPtr first = LargestVisibleChildByArea(main);
            IntPtr second = LargestVisibleChildByArea(first);
            IntPtr body = LargestVisibleChildByArea(second);
            IntPtr dockHost = LargestVisibleChildByArea(body);
            return LargestVisibleChildByArea(dockHost);
        }
        private static IntPtr FindStudioViewport(IntPtr studioWindow)
        {
            // Use sempre o container central: a aba de script pode ocultar a folha 3D,
            // e a maior folha visivel pode pertencer a Toolbox. O container central
            // permanece estavel e permite que o viewport fique por tras do layout.
            return FindCentralSurfaceFallback(studioWindow);
        }
        private static bool TryLocateLayout(IntPtr main, IntPtr viewport, out LayoutInfo layout)
        {
            layout = null;
            IntPtr first = LargestVisibleChild(main, viewport);
            if (first == IntPtr.Zero) return false;
            IntPtr second = LargestVisibleChild(first, viewport);
            if (second == IntPtr.Zero) return false;
            IntPtr body = LargestVisibleChild(second, viewport);
            if (body == IntPtr.Zero) return false;
            IntPtr dockHost = LargestVisibleChild(body, viewport);
            if (dockHost == IntPtr.Zero) return false;
            IntPtr center = LargestVisibleChild(dockHost, viewport);
            if (center == IntPtr.Zero) return false;

            RECT bodyRect;
            if (!GetWindowRect(body, out bodyRect)) return false;
            Rectangle bodyBounds = Rectangle.FromLTRB(bodyRect.Left, bodyRect.Top, bodyRect.Right, bodyRect.Bottom);
            if (bodyBounds.Width < 500 || bodyBounds.Height < 300) return false;

            List<IntPtr> path = BuildPath(center, viewport);
            // Hierarquia Qt mais curta nas versoes recentes do Roblox Studio.
            // A transparencia nao precisa da cadeia profunda do antigo resize.
            if (path == null) return false;

            LayoutInfo info = new LayoutInfo();
            info.Viewport = viewport; info.Body = body; info.DockHost = dockHost; info.Center = center;
            info.CenterPath = path; info.BodyRect = bodyBounds;
            info.Toolbar = IntPtr.Zero;
            info.ToolbarHeight = 0;
            info.TabsHeight = 0;

            FindDockPanels(dockHost, center, body, out info.LeftPanel, out info.RightPanel, out info.BottomPanel);
            layout = info;
            return true;
        }

        private static IntPtr LargestVisibleChild(IntPtr parent, IntPtr mustContain)
        {
            IntPtr best = IntPtr.Zero;
            long bestArea = -1;
            for (IntPtr child = GetWindow(parent, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (!IsWindowVisible(child) || !ContainsWindow(child, mustContain)) continue;
                RECT rect;
                if (!GetWindowRect(child, out rect)) continue;
                long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                if (area > bestArea) { bestArea = area; best = child; }
            }
            return best;
        }

        private static bool ContainsWindow(IntPtr parent, IntPtr target)
        {
            IntPtr current = target;
            while (current != IntPtr.Zero)
            {
                if (current == parent) return true;
                current = GetParent(current);
            }
            return false;
        }

        private static List<IntPtr> BuildPath(IntPtr ancestor, IntPtr descendant)
        {
            List<IntPtr> path = new List<IntPtr>();
            IntPtr current = ancestor;
            while (current != IntPtr.Zero && current != descendant)
            {
                IntPtr next = IntPtr.Zero;
                for (IntPtr child = GetWindow(current, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
                {
                    if (ContainsWindow(child, descendant)) { next = child; break; }
                }
                if (next == IntPtr.Zero) return null;
                path.Add(next);
                current = next;
            }
            return current == descendant ? path : null;
        }

        private static IntPtr FindToolbar(IntPtr parent, IntPtr viewportHost, out int height)
        {
            height = 40;
            if (parent == IntPtr.Zero) return IntPtr.Zero;
            RECT host;
            if (!GetWindowRect(viewportHost, out host)) return IntPtr.Zero;
            IntPtr best = IntPtr.Zero;
            int bestHeight = 0;
            for (IntPtr child = GetWindow(parent, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (child == viewportHost || !IsWindowVisible(child)) continue;
                RECT rect;
                if (!GetWindowRect(child, out rect)) continue;
                int w = rect.Right - rect.Left, h = rect.Bottom - rect.Top;
                if (h < 24 || h > 80 || w < (host.Right - host.Left) / 2) continue;
                if (Math.Abs(rect.Bottom - host.Top) > 8) continue;
                if (h > bestHeight) { best = child; bestHeight = h; }
            }
            if (best != IntPtr.Zero) height = bestHeight;
            return best;
        }

        private static void FindDockPanels(IntPtr dockHost, IntPtr center, IntPtr body,
            out IntPtr left, out IntPtr right, out IntPtr bottom)
        {
            left = right = bottom = IntPtr.Zero;
            RECT br;
            if (!GetWindowRect(body, out br)) return;
            int bodyWidth = br.Right - br.Left, bodyHeight = br.Bottom - br.Top;
            int leftEdge = br.Left, rightEdge = br.Right;
            List<IntPtr> sidePanels = new List<IntPtr>();
            for (IntPtr child = GetWindow(dockHost, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (child == center || !IsWindowVisible(child)) continue;
                RECT r;
                if (!GetWindowRect(child, out r)) continue;
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                if (w < 150 || h < bodyHeight / 2 || w > bodyWidth / 2) continue;
                sidePanels.Add(child);
                if (r.Left <= br.Left + 20 && r.Right > leftEdge) { left = child; leftEdge = r.Right; }
                if (r.Right >= br.Right - 20 && r.Left < rightEdge) { right = child; rightEdge = r.Left; }
            }
            if ((left == IntPtr.Zero || right == IntPtr.Zero) && sidePanels.Count >= 2)
            {
                sidePanels.Sort(delegate(IntPtr a, IntPtr b) { return WidthOf(a).CompareTo(WidthOf(b)); });
                if (left == IntPtr.Zero) left = sidePanels[0];
                if (right == IntPtr.Zero) right = sidePanels[sidePanels.Count - 1];
            }            for (IntPtr child = GetWindow(body, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (child == dockHost || !IsWindowVisible(child)) continue;
                RECT r;
                if (!GetWindowRect(child, out r)) continue;
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                if (w >= bodyWidth * 6 / 10 && h >= Math.Max(60, bodyHeight / 10) && r.Top >= br.Top + bodyHeight * 6 / 10)
                {
                    if (bottom == IntPtr.Zero || h > HeightOf(bottom)) bottom = child;
                }
            }
        }

        private static int WidthOf(IntPtr hwnd)
        {
            RECT r;
            return GetWindowRect(hwnd, out r) ? r.Right - r.Left : 0;
        }
        private static int HeightOf(IntPtr hwnd)
        {
            RECT r;
            return GetWindowRect(hwnd, out r) ? r.Bottom - r.Top : 0;
        }

        private static IntPtr FindDeepestPanelSurface(IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root)) return IntPtr.Zero;
            RECT rootRect;
            if (!GetWindowRect(root, out rootRect)) return root;
            long rootArea = (long)(rootRect.Right - rootRect.Left) * (rootRect.Bottom - rootRect.Top);
            int bestDepth = 0;
            IntPtr best = root;
            EnumChildWindows(root, delegate(IntPtr child, IntPtr state)
            {
                if (!IsWindowVisible(child)) return true;
                RECT rect;
                if (!GetWindowRect(child, out rect)) return true;
                long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                // Somente wrappers que cobrem quase todo o dock: ignora botoes,
                // labels, abas e controles internos para nao esmaecer o texto.
                if (area < rootArea * 55 / 100) return true;
                int depth = GetDepth(child, root);
                if (depth > bestDepth) { bestDepth = depth; best = child; }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        private static void AddGlassSurface(List<IntPtr> panels, IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root) || !IsWindowVisible(root)) return;
            IntPtr surface = FindDeepestPanelSurface(root);
            if (surface != IntPtr.Zero && !panels.Contains(surface)) panels.Add(surface);
        }

        private static void AddGlassPanelChain(List<IntPtr> panels, IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root) || !IsWindowVisible(root)) return;
            RECT rr;
            if (!GetWindowRect(root, out rr)) return;
            long rootArea = (long)(rr.Right - rr.Left) * (rr.Bottom - rr.Top);
            if (!panels.Contains(root)) panels.Add(root);
            EnumChildWindows(root, delegate(IntPtr child, IntPtr state)
            {
                if (!IsWindowVisible(child)) return true;
                RECT cr;
                if (!GetWindowRect(child, out cr)) return true;
                long area = (long)(cr.Right - cr.Left) * (cr.Bottom - cr.Top);
                if (area >= rootArea * 55 / 100 && !panels.Contains(child)) panels.Add(child);
                return true;
            }, IntPtr.Zero);
        }

        private static List<IntPtr> GetGlassPanels(LayoutInfo layout)
        {
            // Centro recebe alpha de configuracao. Docks Qt recebem alpha em cada
            // wrapper grande, pois cada QWidget pode pintar seu proprio fundo preto.
            // Toolbox/Creator Store nunca entra nesta lista.
            List<IntPtr> panels = new List<IntPtr>();
            AddGlassSurface(panels, layout.Center);
            if (layout.CenterPath != null && layout.CenterPath.Count > 2)
                AddGlassSurface(panels, layout.CenterPath[2]);
            AddGlassSurface(panels, layout.Toolbar);
            AddGlassPanelChain(panels, layout.RightPanel);
            AddGlassPanelChain(panels, layout.BottomPanel);
            return panels;
        }
        private static bool IsLayoutOnScreen(LayoutInfo layout)
        {
            RECT bodyRect, viewportRect;
            if (!GetWindowRect(layout.Body, out bodyRect) ||
                !GetWindowRect(layout.Viewport, out viewportRect)) return false;

            int screenX = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int screenY = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int screenWidth = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int screenHeight = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (screenWidth <= 0 || screenHeight <= 0) return false;

            Rectangle visibleArea = new Rectangle(screenX, screenY, screenWidth, screenHeight);
            Rectangle body = Rectangle.FromLTRB(bodyRect.Left, bodyRect.Top, bodyRect.Right, bodyRect.Bottom);
            Rectangle viewport = Rectangle.FromLTRB(viewportRect.Left, viewportRect.Top,
                viewportRect.Right, viewportRect.Bottom);

            return body.Width >= 500 && body.Height >= 300 &&
                visibleArea.IntersectsWith(body) && visibleArea.IntersectsWith(viewport);
        }

        private static void RestoreChildTree(IntPtr parent)
        {
            RECT pr;
            if (parent == IntPtr.Zero || !GetClientRect(parent, out pr)) return;
            int pw = pr.Right - pr.Left, ph = pr.Bottom - pr.Top;
            for (IntPtr child = GetWindow(parent, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                RECT cr;
                if (!IsWindow(child) || !GetWindowRect(child, out cr)) continue;
                int w = Math.Min(pw, cr.Right - cr.Left);
                int h = Math.Min(ph, cr.Bottom - cr.Top);
                int dx = pw - w, dy = ph - h;
                int x = dx > 0 && dx <= 3 ? dx / 2 : 0;
                int y = 0;
                if (dx >= 1 && dx <= 3 && dy >= 20 && dy <= 30) y = 24;
                else if (dy >= 30 && dy <= 45) y = 36;
                SetWindowPos(child, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                RestoreChildTree(child);
            }
        }

        private static void RepairOffscreenLayout(LayoutInfo layout)
        {
            RECT body, left, right, bottom;
            if (!GetWindowRect(layout.Body, out body) ||
                !GetWindowRect(layout.LeftPanel, out left) ||
                !GetWindowRect(layout.RightPanel, out right) ||
                !GetWindowRect(layout.BottomPanel, out bottom)) return;
            int bodyW = body.Right - body.Left, bodyH = body.Bottom - body.Top;
            int leftW = left.Right - left.Left, rightW = right.Right - right.Left;
            int bottomH = bottom.Bottom - bottom.Top;
            int dockH = Math.Max(300, bodyH - bottomH - 3);
            int centerW = Math.Max(300, bodyW - leftW - rightW - 6);
            SetWindowPos(layout.DockHost, IntPtr.Zero, 0, 0, bodyW, dockH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            SetWindowPos(layout.LeftPanel, IntPtr.Zero, 0, 0, leftW, dockH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            SetWindowPos(layout.Center, IntPtr.Zero, leftW + 3, 0, centerW, dockH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            SetWindowPos(layout.RightPanel, IntPtr.Zero, leftW + 3 + centerW + 3, 0, rightW, dockH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            SetWindowPos(layout.BottomPanel, IntPtr.Zero, 0, dockH + 3, bodyW, bottomH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            RestoreChildTree(layout.LeftPanel);
            RestoreChildTree(layout.Center);
            RestoreChildTree(layout.RightPanel);
            RestoreChildTree(layout.BottomPanel);
        }
        private static bool ApplyViewportUnderlayLayout(LayoutInfo layout)
        {
            Rectangle b = layout.BodyRect;
            if (b.Width < 500 || b.Height < 300) return false;
            IntPtr centerSurface = FindDeepestPanelSurface(layout.Center);
            List<IntPtr> surfacePath = centerSurface != IntPtr.Zero && centerSurface != layout.Center
                ? BuildPath(layout.Center, centerSurface) : layout.CenterPath;
            if (surfacePath == null) return false;
            SaveLayoutWindow(layout.DockHost, false);
            SaveLayoutWindow(layout.Center, true);
            for (int i = 0; i < surfacePath.Count; i++) SaveLayoutWindow(surfacePath[i], false);
            SaveLayoutWindow(layout.BottomPanel, true);
            SendMessage(layout.Body, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            bool ok = true;
            try
            {
                SetWindowPos(layout.Center, new IntPtr(1), 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                ok &= MoveAbsolute(layout.DockHost, b.Left, b.Top, b.Width, b.Height);
                ok &= MoveAbsolute(layout.Center, b.Left, b.Top, b.Width, b.Height);
                for (int i = 0; i < surfacePath.Count; i++)
                    ok &= MoveAbsolute(surfacePath[i], b.Left, b.Top, b.Width, b.Height);
                if (layout.BottomPanel != IntPtr.Zero && IsWindow(layout.BottomPanel) && IsWindowVisible(layout.BottomPanel))
                    SetWindowPos(layout.BottomPanel, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            }
            finally
            {
                SendMessage(layout.Body, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                RedrawWindow(layout.Body, IntPtr.Zero, IntPtr.Zero,
                    RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
            return ok;
        }
        private static bool NeedsExpandedLayout(LayoutInfo layout)
        {
            RECT br, dr, cr, vr;
            if (!GetWindowRect(layout.Body, out br) || !GetWindowRect(layout.DockHost, out dr) ||
                !GetWindowRect(layout.Center, out cr) || !GetWindowRect(layout.Viewport, out vr)) return true;
            if (!SameRect(br, dr) || !SameRect(br, cr)) return true;
            IntPtr surface = FindDeepestPanelSurface(layout.Center);
            RECT sr;
            if (surface != IntPtr.Zero && GetWindowRect(surface, out sr) && !SameRect(br, sr)) return true;
            int expectedTop = br.Top + layout.TabsHeight + 1 + layout.ToolbarHeight + 2;
            if (vr.Left > br.Left + 8 || vr.Right < br.Right - 8 ||
                vr.Top > expectedTop + 12 || vr.Bottom < br.Bottom - 8) return true;
            return false;
        }

        private static bool SameRect(RECT a, RECT b)
        {
            // Qt pode arredondar as bordas em 1-2 px entre o layout e o compositor.
            // Essa tolerancia evita tratar pequenas diferencas de DPI como um layout novo.
            const int tolerance = 3;
            return Math.Abs(a.Left - b.Left) <= tolerance &&
                Math.Abs(a.Top - b.Top) <= tolerance &&
                Math.Abs(a.Right - b.Right) <= tolerance &&
                Math.Abs(a.Bottom - b.Bottom) <= tolerance;
        }

        private static string GetLayoutSignature(LayoutInfo layout)
        {
            StringBuilder value = new StringBuilder();
            value.Append(layout.Body.ToInt64()).Append('|')
                .Append(layout.DockHost.ToInt64()).Append('|')
                .Append(layout.Center.ToInt64()).Append('|')
                .Append(layout.Viewport.ToInt64()).Append('|')
                .Append(layout.LeftPanel.ToInt64()).Append('|')
                .Append(layout.RightPanel.ToInt64()).Append('|')
                .Append(layout.BottomPanel.ToInt64()).Append('|')
                .Append(layout.Toolbar.ToInt64());
            if (layout.CenterPath != null)
                foreach (IntPtr hwnd in layout.CenterPath) value.Append('|').Append(hwnd.ToInt64());
            return value.ToString();
        }

        private static string DescribeLayoutGeometry(LayoutInfo layout)
        {
            return "Body=" + WindowRectText(layout.Body) +
                "; Dock=" + WindowRectText(layout.DockHost) +
                "; Center=" + WindowRectText(layout.Center) +
                "; Viewport=" + WindowRectText(layout.Viewport) +
                "; Panels=" + GetGlassPanels(layout).Count;
        }

        private static string WindowRectText(IntPtr hwnd)
        {
            RECT rect;
            return hwnd != IntPtr.Zero && GetWindowRect(hwnd, out rect)
                ? string.Format("[{0},{1},{2},{3}]", rect.Left, rect.Top, rect.Right, rect.Bottom)
                : "[indisponivel]";
        }

        private static void SaveLayoutWindow(IntPtr hwnd, bool saveZOrder)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || GetProp(hwnd, LayoutMarker) != IntPtr.Zero) return;
            RECT rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            SetProp(hwnd, LayoutMarker, new IntPtr(1));
            SetProp(hwnd, LayoutLeft, new IntPtr(rect.Left));
            SetProp(hwnd, LayoutTop, new IntPtr(rect.Top));
            SetProp(hwnd, LayoutRight, new IntPtr(rect.Right));
            SetProp(hwnd, LayoutBottom, new IntPtr(rect.Bottom));
            if (saveZOrder)
            {
                SetProp(hwnd, LayoutZMarker, new IntPtr(1));
                SetProp(hwnd, LayoutPrevious, GetWindow(hwnd, GW_HWNDPREV));
            }
        }

        private static void SavePanelStyle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || GetProp(hwnd, PanelMarker) != IntPtr.Zero) return;
            int style = GetWindowLong(hwnd, GWL_EXSTYLE);
            uint key = 0, flags = 0;
            byte alpha = 255;
            GetLayeredWindowAttributes(hwnd, out key, out alpha, out flags);
            SetProp(hwnd, PanelMarker, new IntPtr(1));
            SetProp(hwnd, PanelStyle, new IntPtr(style));
            SetProp(hwnd, PanelAlpha, new IntPtr(alpha));
            SetProp(hwnd, PanelFlags, new IntPtr(flags));
            SetProp(hwnd, PanelKey, new IntPtr(unchecked((int)key)));
        }

        private static bool MoveAbsolute(IntPtr hwnd, int x, int y, int width, int height)
        {
            IntPtr parent = GetParent(hwnd);
            if (parent == IntPtr.Zero || !IsWindow(parent)) return false;

            // SetWindowPos expects client coordinates for child windows. GetWindowRect
            // returns the parent's outer screen rectangle and can be offset by non-client
            // borders/DPI. Convert the intended screen position to the exact parent client
            // coordinate space before resizing the Qt hierarchy.
            POINT position = new POINT();
            position.X = x;
            position.Y = y;
            if (!ScreenToClient(parent, ref position)) return false;

            return SetWindowPos(hwnd, IntPtr.Zero, position.X, position.Y, width, height,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        private static bool ApplyExpandedLayout(LayoutInfo layout)
        {
            Rectangle b = layout.BodyRect;
            List<IntPtr> path = layout.CenterPath;
            if (path == null || path.Count < 8 || b.Width < 500 || b.Height < 300) return false;
            RECT leftRect, rightRect;
            int leftEdge = b.Left + 4, rightEdge = b.Right - 4;
            if (layout.LeftPanel != IntPtr.Zero && GetWindowRect(layout.LeftPanel, out leftRect))
                leftEdge = Math.Max(leftEdge, leftRect.Right + 4);
            if (layout.RightPanel != IntPtr.Zero && GetWindowRect(layout.RightPanel, out rightRect))
                rightEdge = Math.Min(rightEdge, rightRect.Left - 4);

            int tabHeight = layout.TabsHeight;
            int toolbarHeight = layout.ToolbarHeight;
            int viewportHostIndex = path.Count - 4;
            int toolbarParentIndex = viewportHostIndex - 1;
            if (toolbarParentIndex < 2) return false;

            // Grava o estado original uma unica vez para permitir restauracao exata ao remover.
            SaveLayoutWindow(layout.Body, false);
            SaveLayoutWindow(layout.DockHost, false);
            SaveLayoutWindow(layout.Center, true);
            IntPtr centerSurface = FindDeepestPanelSurface(layout.Center);
            if (centerSurface != IntPtr.Zero && centerSurface != layout.Center)
                SaveLayoutWindow(centerSurface, false);
            for (int i = 0; i < path.Count; i++) SaveLayoutWindow(path[i], false);
            SaveLayoutWindow(layout.Toolbar, false);
            // Guarda tambÃ©m a ordem original dos trÃªs docks principais antes de
            // trazÃª-los Ã  frente do viewport expandido.
            SaveLayoutWindow(layout.LeftPanel, true);
            SaveLayoutWindow(layout.RightPanel, true);
            SaveLayoutWindow(layout.BottomPanel, true);

            SendMessage(layout.Body, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            bool ok = true;
            try
            {
                // O centro passa para tras dos docks laterais, que continuam interativos.
                SetWindowPos(layout.Center, new IntPtr(1), 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

                ok &= MoveAbsolute(layout.DockHost, b.Left, b.Top, b.Width, b.Height);
                ok &= MoveAbsolute(layout.Center, b.Left, b.Top, b.Width, b.Height);
                ok &= MoveAbsolute(path[0], b.Left, b.Top, b.Width, b.Height);
                if (path.Count > 1) ok &= MoveAbsolute(path[1], b.Left, b.Top, b.Width, b.Height);

                int tabsIndex = 2;
                ok &= MoveAbsolute(path[tabsIndex], b.Left, b.Top + tabHeight, b.Width, b.Height - tabHeight);

                int contentTop = b.Top + tabHeight + 1;
                for (int i = 3; i < viewportHostIndex; i++)
                    ok &= MoveAbsolute(path[i], b.Left + 1, contentTop, b.Width - 2, b.Height - tabHeight - 2);

                if (layout.Toolbar != IntPtr.Zero && rightEdge > leftEdge)
                    ok &= MoveAbsolute(layout.Toolbar, leftEdge, contentTop, rightEdge - leftEdge, toolbarHeight);

                int hostTop = contentTop + toolbarHeight;
                int hostHeight = b.Bottom - hostTop - 1;
                ok &= MoveAbsolute(path[viewportHostIndex], b.Left + 1, hostTop, b.Width - 2, hostHeight);

                int viewTop = hostTop + 2;
                int viewHeight = b.Bottom - viewTop - 3;
                for (int i = viewportHostIndex + 1; i < path.Count; i++)
                    ok &= MoveAbsolute(path[i], b.Left + 3, viewTop, b.Width - 6, viewHeight);

                // O viewport ocupa a Ã¡rea toda por trÃ¡s dos docks. Recoloque
                // explicitamente os painÃ©is na frente para nÃ£o encobrir o dock
                // inferior (Output/SaÃ­da) quando o centro Ã© expandido.
                if (layout.LeftPanel != IntPtr.Zero && IsWindow(layout.LeftPanel))
                    SetWindowPos(layout.LeftPanel, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                if (layout.RightPanel != IntPtr.Zero && IsWindow(layout.RightPanel))
                    SetWindowPos(layout.RightPanel, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                if (layout.BottomPanel != IntPtr.Zero && IsWindow(layout.BottomPanel) && IsWindowVisible(layout.BottomPanel))
                    SetWindowPos(layout.BottomPanel, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            }
            finally
            {
                SendMessage(layout.Body, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                RedrawWindow(layout.Body, IntPtr.Zero, IntPtr.Zero,
                    RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
            return ok;
        }

        private static bool ApplyPanelGlass(IntPtr hwnd, byte alpha, bool blur)
        {
            try
            {
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !IsWindowVisible(hwnd)) return true;
                SavePanelStyle(hwnd);
                int style = GetWindowLong(hwnd, GWL_EXSTYLE);
                if ((style & WS_EX_LAYERED) == 0)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_LAYERED);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
                }
                IntPtr previousAlpha = GetProp(hwnd, PanelGlassAlpha);
                if (previousAlpha == IntPtr.Zero || previousAlpha.ToInt32() != alpha || GetProp(hwnd, BlurMarker) == IntPtr.Zero)
                {
                    // DWM Accent Policy nao altera de forma confiavel filhos Qt.
                    // WS_EX_LAYERED + LWA_ALPHA compoe a superficie com o que estiver atras,
                    // sem alterar tamanho, ordem Z ou agrupamento dos docks.
                    if (!SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA))
                    {
                        ModRuntime.Log("Visual Vidro: SetLayeredWindowAttributes falhou em 0x" + hwnd.ToInt64().ToString("X") + " (erro " + Marshal.GetLastWin32Error() + ").");
                        return false;
                    }
                    SetProp(hwnd, PanelGlassAlpha, new IntPtr(alpha));
                    SetProp(hwnd, BlurMarker, new IntPtr(3));
                }
                return true;
            }
            catch (Exception ex)
            {
                ModRuntime.Log("Visual Vidro: falha ao aplicar transparencia: " + ex.Message);
                return false;
            }
        }
        private static bool ApplyPanelBlur(IntPtr hwnd, byte alpha, bool blur)
        {
            ACCENT_POLICY policy = new ACCENT_POLICY();
            policy.AccentState = blur ? ACCENT_ENABLE_ACRYLICBLURBEHIND : ACCENT_ENABLE_TRANSPARENTGRADIENT;
            policy.AccentFlags = 2;
            policy.GradientColor = unchecked((int)(((uint)alpha << 24) | 0x00151A22));
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT_POLICY)));
            try
            {
                Marshal.StructureToPtr(policy, memory, false);
                WINDOWCOMPOSITIONATTRIBDATA data = new WINDOWCOMPOSITIONATTRIBDATA();
                data.Attribute = WCA_ACCENT_POLICY;
                data.Data = memory;
                data.SizeOfData = Marshal.SizeOf(typeof(ACCENT_POLICY));
                return SetWindowCompositionAttribute(hwnd, ref data);
            }
            catch { return false; }
            finally { Marshal.FreeHGlobal(memory); }
        }
        private static int GetDepth(IntPtr hwnd, IntPtr root)
        {
            int depth = 0;
            IntPtr parent = GetParent(hwnd);
            while (parent != IntPtr.Zero && parent != root && depth < 64)
            {
                depth++;
                parent = GetParent(parent);
            }
            return depth;
        }

        private static void RestorePanelStylesOnly(IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root)) return;
            List<IntPtr> children = new List<IntPtr>();
            EnumChildWindows(root, delegate(IntPtr hwnd, IntPtr state)
            {
                if (GetProp(hwnd, PanelMarker) != IntPtr.Zero) children.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            foreach (IntPtr hwnd in children)
            {
                if (!IsWindow(hwnd)) continue;
                int originalStyle = GetProp(hwnd, PanelStyle).ToInt32();
                int currentStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (currentStyle != originalStyle)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, originalStyle);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
                }
                if ((originalStyle & WS_EX_LAYERED) != 0)
                {
                    uint key = unchecked((uint)GetProp(hwnd, PanelKey).ToInt32());
                    byte alpha = (byte)GetProp(hwnd, PanelAlpha).ToInt32();
                    uint flags = unchecked((uint)GetProp(hwnd, PanelFlags).ToInt32());
                    if (flags != 0) SetLayeredWindowAttributes(hwnd, key, alpha, flags);
                }
                if (GetProp(hwnd, BlurMarker) != IntPtr.Zero)
                {
                    ACCENT_POLICY policy = new ACCENT_POLICY();
                    policy.AccentState = ACCENT_DISABLED;
                    IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT_POLICY)));
                    try
                    {
                        Marshal.StructureToPtr(policy, memory, false);
                        WINDOWCOMPOSITIONATTRIBDATA data = new WINDOWCOMPOSITIONATTRIBDATA();
                        data.Attribute = WCA_ACCENT_POLICY; data.Data = memory;
                        data.SizeOfData = Marshal.SizeOf(typeof(ACCENT_POLICY));
                        SetWindowCompositionAttribute(hwnd, ref data);
                    }
                    catch { }
                    finally { Marshal.FreeHGlobal(memory); }
                }
                RemoveProp(hwnd, PanelMarker); RemoveProp(hwnd, PanelStyle); RemoveProp(hwnd, PanelAlpha);
                RemoveProp(hwnd, PanelFlags); RemoveProp(hwnd, PanelKey); RemoveProp(hwnd, PanelGlassAlpha);
                RemoveProp(hwnd, BlurMarker);
            }
        }
        private static void RestoreSavedWindows(IntPtr root)
        {
            if (root == IntPtr.Zero || !IsWindow(root)) return;
            List<IntPtr> children = new List<IntPtr>();
            EnumChildWindows(root, delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (GetProp(hwnd, LayoutMarker) != IntPtr.Zero || GetProp(hwnd, PanelMarker) != IntPtr.Zero)
                    children.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            children.Sort(delegate(IntPtr a, IntPtr b) { return GetDepth(a, root).CompareTo(GetDepth(b, root)); });

            // Restaura geometria de cima para baixo, para manter as coordenadas dos filhos.
            foreach (IntPtr hwnd in children)
            {
                if (!IsWindow(hwnd) || GetProp(hwnd, LayoutMarker) == IntPtr.Zero) continue;
                int left = GetProp(hwnd, LayoutLeft).ToInt32();
                int top = GetProp(hwnd, LayoutTop).ToInt32();
                int right = GetProp(hwnd, LayoutRight).ToInt32();
                int bottom = GetProp(hwnd, LayoutBottom).ToInt32();
                MoveAbsolute(hwnd, left, top, right - left, bottom - top);
            }
            foreach (IntPtr hwnd in children)
            {
                if (!IsWindow(hwnd) || GetProp(hwnd, LayoutZMarker) == IntPtr.Zero) continue;
                IntPtr previous = GetProp(hwnd, LayoutPrevious);
                if (previous != IntPtr.Zero && IsWindow(previous) && GetParent(previous) == GetParent(hwnd))
                    SetWindowPos(hwnd, previous, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            foreach (IntPtr hwnd in children)
            {
                if (!IsWindow(hwnd) || GetProp(hwnd, PanelMarker) == IntPtr.Zero) continue;
                int originalStyle = GetProp(hwnd, PanelStyle).ToInt32();
                int currentStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (currentStyle != originalStyle)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, originalStyle);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
                }
                if ((originalStyle & WS_EX_LAYERED) != 0)
                {
                    uint key = unchecked((uint)GetProp(hwnd, PanelKey).ToInt32());
                    byte alpha = (byte)GetProp(hwnd, PanelAlpha).ToInt32();
                    uint flags = unchecked((uint)GetProp(hwnd, PanelFlags).ToInt32());
                    if (flags != 0) SetLayeredWindowAttributes(hwnd, key, alpha, flags);
                }
                if (GetProp(hwnd, BlurMarker) != IntPtr.Zero)
                {
                    ACCENT_POLICY policy = new ACCENT_POLICY();
                    policy.AccentState = ACCENT_DISABLED;
                    IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT_POLICY)));
                    try
                    {
                        Marshal.StructureToPtr(policy, memory, false);
                        WINDOWCOMPOSITIONATTRIBDATA data = new WINDOWCOMPOSITIONATTRIBDATA();
                        data.Attribute = WCA_ACCENT_POLICY; data.Data = memory;
                        data.SizeOfData = Marshal.SizeOf(typeof(ACCENT_POLICY));
                        SetWindowCompositionAttribute(hwnd, ref data);
                    }
                    catch { }
                    finally { Marshal.FreeHGlobal(memory); }
                }
            }
            foreach (IntPtr hwnd in children)
            {
                RemoveProp(hwnd, PanelMarker); RemoveProp(hwnd, PanelStyle); RemoveProp(hwnd, PanelAlpha);
                RemoveProp(hwnd, PanelFlags); RemoveProp(hwnd, PanelKey); RemoveProp(hwnd, PanelGlassAlpha);
                RemoveProp(hwnd, BlurMarker);
                RemoveProp(hwnd, LayoutMarker); RemoveProp(hwnd, LayoutLeft); RemoveProp(hwnd, LayoutTop);
                RemoveProp(hwnd, LayoutRight); RemoveProp(hwnd, LayoutBottom); RemoveProp(hwnd, LayoutPrevious);
                RemoveProp(hwnd, LayoutZMarker);
            }
        }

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

                    // Aguarda o auxiliar concluir o seu ciclo final. Isso evita que ele
                    // reaplique o vidro enquanto o NiceStudio restaura os painÃ©is.
                    using (Mutex sync = new Mutex(false, @"Local\NiceStudio.VisualVidro." + studio.Id.ToString(CultureInfo.InvariantCulture)))
                    {
                        bool owns = false;
                        try
                        {
                            try { owns = sync.WaitOne(1800); }
                            catch (AbandonedMutexException) { owns = true; }
                            if (owns) RestoreSavedWindows(window);
                            else RestoreSavedWindows(window); // fallback se o processo auxiliar travou
                        }
                        finally { if (owns) try { sync.ReleaseMutex(); } catch { } }
                    }
                }
                catch { }
                finally { studio.Dispose(); }
            }
        }
    }
}



