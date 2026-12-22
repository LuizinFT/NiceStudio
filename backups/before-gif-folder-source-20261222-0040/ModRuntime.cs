using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;
using Microsoft.Win32;

namespace StudioChroma
{
    internal static class ModRuntime
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "NiceStudioMods";

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int WS_CHILD = 0x40000000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const uint GW_HWNDPREV = 3;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint command);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr hWnd, ref NativePoint point);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int index, int newStyle);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        /// <summary>True while the Studio main window exists and is visible (maximized, restored or
        /// in any non-minimized window size). Mods are attached to the Studio client area instead of
        /// depending on the maximized state.</summary>
        public static bool IsStudioWindowVisible(int processId)
        {
            return FindStudioMainWindow(processId) != IntPtr.Zero;
        }

        private static bool IsUsableStudioWindow(IntPtr handle)
        {
            if (handle == IntPtr.Zero || !IsWindowVisible(handle)) return false;
            // Ignore helper/tool windows (floating palettes, tooltips, IME windows, etc.).
            int exStyle = GetWindowLong(handle, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;
            NativeRect rect;
            if (!GetClientRect(handle, out rect)) return false;
            return rect.Right - rect.Left > 200 && rect.Bottom - rect.Top > 150;
        }

        /// <summary>Returns the largest visible top-level window owned by the given process.
        /// Process.MainWindowHandle can point to a transient splash/tool window while Studio
        /// is starting; picking the largest visible window avoids attaching overlays to it.</summary>
        private static IntPtr FindStudioMainWindow(int processId)
        {
            IntPtr best = IntPtr.Zero;
            long bestArea = 0;
            try
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    uint ownerPid;
                    GetWindowThreadProcessId(hWnd, out ownerPid);
                    if (ownerPid != (uint)processId) return true;
                    if (!IsUsableStudioWindow(hWnd)) return true;

                    NativeRect rect;
                    if (!GetClientRect(hWnd, out rect)) return true;
                    long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                    if (area > bestArea)
                    {
                        bestArea = area;
                        best = hWnd;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            if (best != IntPtr.Zero) return best;

            try
            {
                using (Process process = Process.GetProcessById(processId))
                {
                    process.Refresh();
                    if (process.HasExited) return IntPtr.Zero;
                    IntPtr handle = process.MainWindowHandle;
                    return IsUsableStudioWindow(handle) ? handle : IntPtr.Zero;
                }
            }
            catch { return IntPtr.Zero; }
        }

        private static bool TryGetStudioClientArea(int processId, out IntPtr window, out Rectangle bounds)
        {
            return TryGetStudioClientArea(processId, IntPtr.Zero, out window, out bounds);
        }

        // Prefer the HWND already attached to this overlay. Studio creates many transient
        // top-level helper windows while loading; re-enumerating and selecting the "largest"
        // window every 250 ms can switch HWNDs and reset the GIF's user-chosen position.
        private static bool TryGetStudioClientArea(int processId, IntPtr preferredWindow,
            out IntPtr window, out Rectangle bounds)
        {
            window = IntPtr.Zero;
            bounds = Rectangle.Empty;
            try
            {
                using (Process process = Process.GetProcessById(processId))
                {
                    process.Refresh();
                    if (process.HasExited) return false;
                }

                IntPtr handle = IntPtr.Zero;
                if (preferredWindow != IntPtr.Zero && IsUsableStudioWindow(preferredWindow))
                {
                    uint ownerPid;
                    GetWindowThreadProcessId(preferredWindow, out ownerPid);
                    if (ownerPid == (uint)processId)
                        handle = preferredWindow;
                }
                if (handle == IntPtr.Zero)
                    handle = FindStudioMainWindow(processId);

                // Any visible window size is accepted: maximized, restored or manually resized.
                // A minimized Studio keeps its client rectangle; child overlays inherit the
                // minimized state and reappear in the right place when the window is restored.
                if (handle == IntPtr.Zero) return false;
                NativeRect rect;
                if (!GetClientRect(handle, out rect)) return false;
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (width <= 200 || height <= 150) return false;
                window = handle;
                bounds = new Rectangle(0, 0, width, height);
                return true;
            }
            catch
            {
                window = IntPtr.Zero;
                bounds = Rectangle.Empty;
                return false;
            }
        }

        public static string RuntimeRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NiceStudio", "ModsRuntime"); }
        }

        public static string GetRuntimeDirectory(string runtime)
        {
            if (string.Equals(runtime, "Gif", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(RuntimeRoot, "Gif");
            if (string.Equals(runtime, "Oneko", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(RuntimeRoot, "Oneko");
            throw new InvalidOperationException("Tipo de mod externo não suportado: " + runtime);
        }

        public static string GetMarkerPath(string runtime)
        {
            return Path.Combine(GetRuntimeDirectory(runtime), ".enabled");
        }

        public static bool IsInstalled(string runtime)
        {
            try
            {
                if (!File.Exists(GetMarkerPath(runtime))) return false;
                string directory = GetRuntimeDirectory(runtime);

                if (string.Equals(runtime, "Gif", StringComparison.OrdinalIgnoreCase))
                {
                    string gifs = Path.Combine(directory, "gifs");
                    return Directory.Exists(gifs) &&
                        Directory.GetFiles(gifs, "*.gif", SearchOption.TopDirectoryOnly).Length > 0;
                }

                if (string.Equals(runtime, "Oneko", StringComparison.OrdinalIgnoreCase))
                {
                    string images = Path.Combine(directory, "images");
                    if (!Directory.Exists(images)) return false;
                    for (int i = 1; i <= 32; i++)
                        if (!File.Exists(Path.Combine(images, i.ToString() + ".GIF"))) return false;
                    return true;
                }

                return false;
            }
            catch { return false; }
        }

        public static int InstallGif(string gifSource, string legacyPluginFile)
        {
            if (string.IsNullOrWhiteSpace(gifSource) || !File.Exists(gifSource))
                throw new FileNotFoundException("O GIF cyberleekedit.gif não foi encontrado.", gifSource);

            string target = GetRuntimeDirectory("Gif");
            string gifsTarget = Path.Combine(target, "gifs");
            Directory.CreateDirectory(gifsTarget);

            // Always include the initially selected GIF.
            string firstTarget = Path.Combine(gifsTarget, Path.GetFileName(gifSource));
            File.Copy(gifSource, firstTarget, true);

            // Local GIFs in the mod's "gifs" folder are copied into the live playlist.
            // The text manifest beside them lets users add public Giphy, Tenor and Klipy URLs.
            string extraSource = Path.Combine(Path.GetDirectoryName(gifSource), "gifs");
            int customDownloaded = 0;
            if (Directory.Exists(extraSource))
            {
                foreach (string extra in Directory.GetFiles(extraSource, "*.gif", SearchOption.TopDirectoryOnly))
                {
                    string extraTarget = Path.Combine(gifsTarget, Path.GetFileName(extra));
                    if (!string.Equals(Path.GetFullPath(extra), Path.GetFullPath(extraTarget), StringComparison.OrdinalIgnoreCase))
                        File.Copy(extra, extraTarget, true);
                }

                string customList = Path.Combine(extraSource, "GIFs personalizados.txt");
                customDownloaded = DownloadCustomGifUrls(customList, gifsTarget);
            }

            DisableLegacyPlugin(legacyPluginFile);
            File.WriteAllText(GetMarkerPath("Gif"), "NiceStudio child GIF playlist overlay\r\n", new System.Text.UTF8Encoding(false));
            EnsureWatcherRunning();
            return customDownloaded;
        }

        private static int DownloadCustomGifUrls(string listPath, string destinationDirectory)
        {
            if (!File.Exists(listPath)) return 0;

            List<Uri> urls = new List<Uri>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in File.ReadAllLines(listPath, Encoding.UTF8))
            {
                string value = (rawLine ?? "").Trim();
                if (value.Length == 0 || value.StartsWith("#", StringComparison.Ordinal) ||
                    value.StartsWith(";", StringComparison.Ordinal) || value.StartsWith("//", StringComparison.Ordinal))
                    continue;

                Uri parsed;
                if (!Uri.TryCreate(value, UriKind.Absolute, out parsed) ||
                    (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
                {
                    Log("URL de GIF ignorada (use http:// ou https://): " + value);
                    continue;
                }

                if (seen.Add(parsed.AbsoluteUri))
                    urls.Add(parsed);

                if (urls.Count >= 10)
                {
                    Log("A lista de GIFs personalizados atingiu o limite de 10 URLs por atualização.");
                    break;
                }
            }

            HashSet<string> desiredFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int downloaded = 0;
            foreach (Uri url in urls)
            {
                string fileName = "custom-url-" + GetUrlHash(url.AbsoluteUri) + ".gif";
                desiredFiles.Add(fileName);
                string target = Path.Combine(destinationDirectory, fileName);
                if (File.Exists(target)) continue;

                try
                {
                    byte[] bytes = DownloadGifFromUrl(url);
                    File.WriteAllBytes(target, bytes);
                    downloaded++;
                    Log("GIF personalizado adicionado à playlist: " + url.Host);
                }
                catch (Exception ex)
                {
                    Log("Não foi possível importar o GIF de " + url.Host + ": " + ex.Message);
                }
            }

            // Remove only files generated from the URL list when their URLs are removed.
            foreach (string existing in Directory.GetFiles(destinationDirectory, "custom-url-*.gif", SearchOption.TopDirectoryOnly))
            {
                if (!desiredFiles.Contains(Path.GetFileName(existing)))
                {
                    try { File.Delete(existing); }
                    catch { }
                }
            }

            return downloaded;
        }

        private static string GetUrlHash(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
                return BitConverter.ToString(hash, 0, 8).Replace("-", "").ToLowerInvariant();
            }
        }

        private static bool IsGifContent(byte[] bytes)
        {
            return bytes != null && bytes.Length >= 6 &&
                bytes[0] == (byte)'G' && bytes[1] == (byte)'I' &&
                bytes[2] == (byte)'F' && bytes[3] == (byte)'8' &&
                (bytes[4] == (byte)'7' || bytes[4] == (byte)'9') &&
                bytes[5] == (byte)'a';
        }

        private static byte[] DownloadUrlBytes(Uri url, out string contentType)
        {
            const int maxBytes = 20 * 1024 * 1024;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.UserAgent = "NiceStudio/1.0 (custom GIF importer)";
            request.Accept = "image/gif,image/*;q=0.9,text/html;q=0.8,*/*;q=0.5";
            request.Timeout = 5000;
            request.ReadWriteTimeout = 5000;
            request.AllowAutoRedirect = true;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                contentType = response.ContentType ?? "";
                if (response.ContentLength > maxBytes)
                    throw new InvalidDataException("O arquivo excede o limite de 20 MB.");

                using (Stream input = response.GetResponseStream())
                using (MemoryStream output = new MemoryStream())
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + read > maxBytes)
                            throw new InvalidDataException("O arquivo excede o limite de 20 MB.");
                        output.Write(buffer, 0, read);
                    }
                    return output.ToArray();
                }
            }
        }

        private static string GetHtmlAttribute(string tag, string attribute)
        {
            Match match = Regex.Match(tag,
                @"(?:^|\s)" + Regex.Escape(attribute) + @"\s*=\s*(['""])(.*?)\1",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[2].Value.Trim()) : "";
        }

        private static List<Uri> ExtractGifCandidates(string html, Uri pageUrl)
        {
            List<Uri> result = new List<Uri>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match tagMatch in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                string tag = tagMatch.Value;
                string key = GetHtmlAttribute(tag, "property");
                if (key.Length == 0) key = GetHtmlAttribute(tag, "name");
                if (!key.Equals("og:image", StringComparison.OrdinalIgnoreCase) &&
                    !key.Equals("og:image:url", StringComparison.OrdinalIgnoreCase) &&
                    !key.Equals("twitter:image", StringComparison.OrdinalIgnoreCase) &&
                    !key.Equals("twitter:image:src", StringComparison.OrdinalIgnoreCase))
                    continue;

                AddGifCandidate(result, seen, pageUrl, GetHtmlAttribute(tag, "content"));
            }

            foreach (Match match in Regex.Matches(html,
                @"https?://[^""'\s<>]+?\.gif(?:\?[^""'\s<>]*)?",
                RegexOptions.IgnoreCase))
                AddGifCandidate(result, seen, pageUrl, match.Value);

            return result;
        }

        private static void AddGifCandidate(List<Uri> candidates, HashSet<string> seen, Uri pageUrl, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            Uri candidate;
            if (!Uri.TryCreate(pageUrl, WebUtility.HtmlDecode(value.Trim()), out candidate)) return;
            if (candidate.Scheme != Uri.UriSchemeHttp && candidate.Scheme != Uri.UriSchemeHttps) return;
            if (seen.Add(candidate.AbsoluteUri)) candidates.Add(candidate);
        }

        private static byte[] DownloadGifFromUrl(Uri sourceUrl)
        {
            string contentType;
            byte[] first = DownloadUrlBytes(sourceUrl, out contentType);
            if (IsGifContent(first)) return first;

            string html = Encoding.UTF8.GetString(first);
            if (contentType.IndexOf("text/html", StringComparison.OrdinalIgnoreCase) < 0 &&
                !html.TrimStart().StartsWith("<", StringComparison.Ordinal))
                throw new InvalidDataException("O link não entregou um arquivo GIF nem uma página pública de GIF.");

            List<Uri> candidates = ExtractGifCandidates(html, sourceUrl);
            int checkedCandidates = 0;
            foreach (Uri candidate in candidates)
            {
                if (checkedCandidates++ >= 8) break;
                try
                {
                    string imageType;
                    byte[] imageBytes = DownloadUrlBytes(candidate, out imageType);
                    if (IsGifContent(imageBytes)) return imageBytes;
                }
                catch { }
            }

            throw new InvalidDataException("A página não expôs uma imagem GIF direta. Use um link de arquivo .gif ou uma página cujo og:image seja um GIF.");
        }

        public static void InstallOneko(string imagesSource, string legacyPluginFile)
        {
            if (string.IsNullOrWhiteSpace(imagesSource) || !Directory.Exists(imagesSource))
                throw new DirectoryNotFoundException("A pasta de sprites do Oneko não foi encontrada: " + imagesSource);

            for (int i = 1; i <= 32; i++)
            {
                string source = Path.Combine(imagesSource, i.ToString() + ".GIF");
                if (!File.Exists(source))
                    throw new FileNotFoundException("Sprite original do Oneko ausente.", source);
            }

            string target = GetRuntimeDirectory("Oneko");
            string imagesTarget = Path.Combine(target, "images");
            if (Directory.Exists(imagesTarget))
                Directory.Delete(imagesTarget, true);
            Directory.CreateDirectory(imagesTarget);

            for (int i = 1; i <= 32; i++)
            {
                string source = Path.Combine(imagesSource, i.ToString() + ".GIF");
                string destination = Path.Combine(imagesTarget, i.ToString() + ".GIF");
                File.Copy(source, destination, true);
            }

            // Keep the user's runtime configuration when reinstalling/updating the sprites.
            string runtimeConfig = Path.Combine(target, "Configuração.txt");
            string sourceConfig = Path.Combine(Path.GetDirectoryName(imagesSource), "Configuração.txt");
            if (!File.Exists(runtimeConfig))
            {
                if (File.Exists(sourceConfig))
                    File.Copy(sourceConfig, runtimeConfig, true);
                else
                    File.WriteAllText(runtimeConfig,
                        "# Oneko - altere os níveis e salve o arquivo para a próxima inicialização do gato.\r\nDistancia=1\r\nVelocidade=1\r\n",
                        new System.Text.UTF8Encoding(false));
            }

            DisableLegacyPlugin(legacyPluginFile);
            File.WriteAllText(GetMarkerPath("Oneko"),
                "NiceStudio Oneko desktop overlay; glreno/oneko assets\r\n",
                new System.Text.UTF8Encoding(false));
            EnsureWatcherRunning();
            Log("Oneko instalado: 32 sprites originais copiados para " + imagesTarget + ".");
        }

        public static void Uninstall(string runtime)
        {
            string directory = GetRuntimeDirectory(runtime);
            string marker = GetMarkerPath(runtime);
            if (File.Exists(marker)) File.Delete(marker);
            try
            {
                if (Directory.Exists(directory))
                {
                    // The overlay loads sprite/GIF bytes into memory, so removing the package is safe.
                    Directory.Delete(directory, true);
                }
            }
            catch
            {
                // The marker is the authoritative enabled state; the watcher closes the overlay.
            }
            UpdateAutoStart();
        }

        private static void DisableLegacyPlugin(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName) return;
            string plugins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Plugins");
            string source = Path.Combine(plugins, fileName);
            if (!File.Exists(source)) return;

            string backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NiceStudio", "LegacyPluginBackup");
            Directory.CreateDirectory(backupDir);
            string backup = Path.Combine(backupDir, fileName + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".disabled");
            File.Move(source, backup);
        }

        public static void EnsureWatcherRunning()
        {
            UpdateAutoStart();
            // O monitor também aplica o limite de CPU de 20% ao Roblox Studio, por isso fica
            // sempre ativo (não depende de haver mods instalados).
            try
            {
                using (Mutex existing = Mutex.OpenExisting(@"Local\NiceStudio.ModWatcher"))
                {
                    if (existing != null) return;
                }
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch { }
            try
            {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = Application.ExecutablePath;
                info.Arguments = "--mods-watch";
                info.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch (Exception ex) { Log("Não foi possível iniciar o monitor de mods: " + ex); }
        }

        private static void UpdateAutoStart()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return;
                    // Mantém o monitor (mods + limite de CPU do Studio) na inicialização do Windows.
                    string command = "\"" + Application.ExecutablePath + "\" --mods-watch";
                    key.SetValue(RunValue, command, RegistryValueKind.String);
                }
            }
            catch (Exception ex) { Log("Não foi possível atualizar a inicialização automática: " + ex); }
        }

        /// <summary>True while the Roblox Studio process is still running. Used during the brief
        /// window transition at startup, when the process exists but its main window is not ready yet.</summary>
        public static bool IsStudioProcessRunning(int processId)
        {
            try
            {
                using (Process process = Process.GetProcessById(processId))
                {
                    process.Refresh();
                    if (process.HasExited) return false;
                    return process.ProcessName.StartsWith("RobloxStudio", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        public static bool IsStudioProcessAlive(int processId)
        {
            return IsStudioProcessRunning(processId) && FindStudioMainWindow(processId) != IntPtr.Zero;
        }

        public static void Log(string message)
        {
            try
            {
                string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NiceStudio");
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "mods-runtime.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }

        internal static void RunWatcher()
        {
            Application.Run(new ModWatcherContext());
        }

        internal static void RunGif(int studioPid, string gifsDirectory, string marker)
        {
            GifOverlayForm form = new GifOverlayForm(studioPid, gifsDirectory, marker);
            if (!form.AttachToStudioWindow())
            {
                Log("GIF PID " + studioPid + ": não foi possível anexar à janela principal do Studio.");
                form.Dispose();
                return;
            }
            form.Show();
            Log("GIF exibido para Roblox Studio PID " + studioPid +
                "; Visible=" + form.Visible + "; HWND=" + form.Handle.ToInt64().ToString("X") + ".");
            Application.Run(form);
        }

        private sealed class TrackedHost
        {
            public int StudioPid;
            public int HostPid;
            public string Runtime;
        }

        private sealed class ModWatcherContext : ApplicationContext
        {
            private readonly Mutex _mutex;
            private readonly bool _ownsMutex;
            private readonly Timer _timer;
            private readonly Dictionary<string, TrackedHost> _hosts = new Dictionary<string, TrackedHost>();

            public ModWatcherContext()
            {
                bool created;
                _mutex = new Mutex(true, @"Local\NiceStudio.ModWatcher", out created);
                _ownsMutex = created;
                if (!created)
                {
                    // This executable was launched as a duplicate background watcher.
                    // It has no UI in this mode, so exit the process before Application.Run
                    // starts a message loop with an already-exited ApplicationContext.
                    try { _mutex.Dispose(); } catch { }
                    Environment.Exit(0);
                    return;
                }

                _timer = new Timer();
                _timer.Interval = 500;
                _timer.Tick += WatcherTick;
                _timer.Start();
                WatcherTick(null, EventArgs.Empty);
            }

            private void WatcherTick(object sender, EventArgs e)
            {
                bool gif = IsInstalled("Gif");
                bool oneko = IsInstalled("Oneko");

                // Limite de 20% de CPU para o Roblox Studio, mesmo sem mods instalados.
                // O monitor permanece ativo enquanto o Windows estiver ligado.
                CpuCap.EnforceOnStudioProcesses();

                Process[] studios;
                try { studios = Process.GetProcessesByName("RobloxStudioBeta"); }
                catch { studios = new Process[0]; }

                HashSet<int> liveStudioIds = new HashSet<int>();
                foreach (Process studio in studios)
                {
                    try
                    {
                        studio.Refresh();
                        if (studio.HasExited) continue;

                        // Keep any live Studio process in the active set even while its main window
                        // is temporarily hidden during startup, so the overlays are not killed and
                        // relaunched in the middle of Studio's loading transition.
                        int pid = studio.Id;
                        liveStudioIds.Add(pid);

                        // Launch overlays only once Studio has created a real, visible main window.
                        // Mods follow that window (maximized, restored, resized or minimized) as child
                        // windows, clipped to the Studio area and hidden automatically while minimized.
                        IntPtr studioWindow = FindStudioMainWindow(pid);
                        if (studioWindow == IntPtr.Zero)
                            continue;
                        if (gif)
                            EnsureHost("Gif:" + pid, "Gif", pid,
                                Path.Combine(GetRuntimeDirectory("Gif"), "gifs"), GetMarkerPath("Gif"));
                        if (oneko)
                            EnsureHost("Oneko:" + pid, "Oneko", pid,
                                Path.Combine(GetRuntimeDirectory("Oneko"), "images"), GetMarkerPath("Oneko"));
                    }
                    catch (Exception ex) { Log("Falha ao detectar o Roblox Studio: " + ex.Message); }
                    finally { studio.Dispose(); }
                }

                List<string> remove = new List<string>();
                foreach (KeyValuePair<string, TrackedHost> item in _hosts)
                {
                    TrackedHost host = item.Value;
                    bool installed = string.Equals(host.Runtime, "Gif", StringComparison.OrdinalIgnoreCase)
                        ? gif : string.Equals(host.Runtime, "Oneko", StringComparison.OrdinalIgnoreCase) && oneko;
                    if (!liveStudioIds.Contains(host.StudioPid) || !installed)
                    {
                        StopHost(host.HostPid);
                        remove.Add(item.Key);
                    }
                    else if (!IsProcessAlive(host.HostPid))
                    {
                        Log(host.Runtime + " overlay PID " + host.HostPid +
                            " terminou inesperadamente para o Studio PID " + host.StudioPid +
                            "; o monitor tentará iniciá-lo novamente.");
                        remove.Add(item.Key);
                    }
                }
                foreach (string key in remove) _hosts.Remove(key);
            }

            private void EnsureHost(string key, string runtime, int studioPid, string payload, string marker)
            {
                TrackedHost current;
                if (_hosts.TryGetValue(key, out current))
                {
                    if (IsProcessAlive(current.HostPid)) return;
                    _hosts.Remove(key);
                }

                try
                {
                    ProcessStartInfo info = new ProcessStartInfo();
                    info.FileName = Application.ExecutablePath;
                    string modeArgument = string.Equals(runtime, "Oneko", StringComparison.OrdinalIgnoreCase)
                        ? "--mod-oneko" : "--mod-gif";
                    info.Arguments = modeArgument + " " +
                        studioPid.ToString() + " " + Quote(payload) + " " + Quote(marker);
                    info.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                    info.UseShellExecute = false;
                    info.CreateNoWindow = true;
                    info.WindowStyle = ProcessWindowStyle.Hidden;
                    Log("Iniciando overlay " + runtime + " para Roblox Studio PID " + studioPid + ".");
                    Process child = Process.Start(info);
                    if (child != null)
                    {
                        _hosts[key] = new TrackedHost { StudioPid = studioPid, HostPid = child.Id, Runtime = runtime };
                        Log("Overlay " + runtime + " iniciado com PID " + child.Id + ".");
                        child.Dispose();
                    }
                }
                catch (Exception ex) { Log("Falha ao iniciar o mod " + runtime + ": " + ex); }
            }

            private static bool IsProcessAlive(int pid)
            {
                try { using (Process p = Process.GetProcessById(pid)) return !p.HasExited; }
                catch { return false; }
            }

            private static void StopHost(int pid)
            {
                try
                {
                    using (Process process = Process.GetProcessById(pid))
                    {
                        if (!process.HasExited) process.Kill();
                    }
                }
                catch { }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (_timer != null) { _timer.Stop(); _timer.Dispose(); }
                    if (_ownsMutex && _mutex != null)
                    {
                        try { _mutex.ReleaseMutex(); } catch { }
                    }
                    if (_mutex != null) _mutex.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        private abstract class OverlayForm : Form
        {
            protected readonly int StudioPid;
            protected readonly string EnabledMarker;
            private readonly string _runtimeName;
            protected IntPtr StudioWindowHandle { get; private set; }
            protected Rectangle StudioClientBounds { get; private set; }
            private readonly Timer _lifetimeTimer;
            private DateTime _studioWindowMissingSinceUtc = DateTime.MinValue;
            private bool _hasAttachedOnce;
            private bool _lastStudioVisible = true;
            private const double StudioWindowGraceSeconds = 8.0;

            protected OverlayForm(int studioPid, string enabledMarker, string runtimeName)
            {
                StudioPid = studioPid;
                EnabledMarker = enabledMarker;
                _runtimeName = runtimeName;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;

                _lifetimeTimer = new Timer();
                _lifetimeTimer.Interval = 250;
                _lifetimeTimer.Tick += delegate
                {
                    if (!File.Exists(EnabledMarker))
                    {
                        Log(_runtimeName + " encerrado: o mod foi desinstalado ou desativado.");
                        CloseOverlay();
                        return;
                    }
                    if (!IsStudioProcessRunning(StudioPid))
                    {
                        Log(_runtimeName + " encerrado: processo do Roblox Studio " + StudioPid + " terminou.");
                        CloseOverlay();
                        return;
                    }

                    IntPtr currentWindow;
                    Rectangle currentBounds;
                    if (!TryGetStudioClientArea(StudioPid, StudioWindowHandle, out currentWindow, out currentBounds))
                    {
                        // Studio can briefly hide, resize below the threshold or recreate its main
                        // window while loading (splash screen -> start page -> place). Do not close
                        // immediately: wait a short grace period and reattach when the window returns.
                        if (_studioWindowMissingSinceUtc == DateTime.MinValue)
                            _studioWindowMissingSinceUtc = DateTime.UtcNow;
                        else if ((DateTime.UtcNow - _studioWindowMissingSinceUtc).TotalSeconds >= StudioWindowGraceSeconds)
                        {
                            Log(_runtimeName + " encerrado: janela principal do Studio permaneceu indisponível por " +
                                StudioWindowGraceSeconds + " segundos.");
                            CloseOverlay();
                        }
                        return;
                    }
                    _studioWindowMissingSinceUtc = DateTime.MinValue;

                    if (StudioWindowHandle != currentWindow)
                    {
                        Log(_runtimeName + " PID " + StudioPid + ": anexando/reanexando HWND " +
                            currentWindow.ToInt64().ToString("X") + ".");
                        if (!AttachToStudioWindow())
                            return;
                    }

                    bool boundsChanged = currentBounds != StudioClientBounds;
                    StudioClientBounds = currentBounds;
                    if (boundsChanged) OnStudioClientAreaChanged(currentBounds);

                    bool studioVisible = IsWindowVisible(currentWindow) && !IsIconic(currentWindow);
                    if (studioVisible != _lastStudioVisible)
                    {
                        _lastStudioVisible = studioVisible;
                        OnOverlayVisibilityChanged(studioVisible);
                    }

                    ConstrainToStudioClient(currentBounds);
                    EnsureTopOfZOrder();
                };
                _lifetimeTimer.Start();
            }

            private void CloseOverlay()
            {
                if (IsDisposed) return;
                _lifetimeTimer.Stop();
                Close();
            }

            internal bool AttachToStudioWindow()
            {
                IntPtr window;
                Rectangle bounds;
                if (!TryGetStudioClientArea(StudioPid, out window, out bounds))
                    return false;

                try
                {
                    // Create the HWND first, then convert it to a native child and reparent it.
                    // Form.TopLevel=false before Handle creation is not supported for a Form
                    // without a managed Control parent and causes CreateWindowEx to fail.
                    // The explicit Show() in RunGif makes this native child visible.
                    IntPtr childHandle = Handle;

                    // Save the actual client-relative position before changing parent HWND.
                    // Form.Left/Top are desktop coordinates for this manually reparented Form.
                    Rectangle previousChildBounds = Rectangle.Empty;
                    bool hadPreviousChildBounds = _hasAttachedOnce &&
                        TryGetChildBoundsInParent(childHandle, StudioWindowHandle, out previousChildBounds);

                    int style = GetWindowLong(childHandle, GWL_STYLE);
                    style = (style | WS_CHILD) & ~WS_POPUP;
                    SetWindowLong(childHandle, GWL_STYLE, style);

                    SetParent(childHandle, window);
                    if (GetParent(childHandle) != window)
                        throw new InvalidOperationException("O Windows não confirmou o vínculo do overlay como janela-filha do Roblox Studio.");

                    StudioWindowHandle = window;
                    StudioClientBounds = bounds;

                    // Notify Windows about the style change without resetting the saved position.
                    SetWindowPos(childHandle, IntPtr.Zero, 0, 0, Width, Height,
                        SWP_NOMOVE | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_NOZORDER);

                    // Place the window only on its first attachment. If Studio recreates its
                    // main HWND, retain the GIF's user-chosen client-relative bounds.
                    if (!_hasAttachedOnce)
                    {
                        OnStudioWindowAttached(bounds);
                        _hasAttachedOnce = true;
                    }
                    else
                    {
                        if (_runtimeName == "GIF" && hadPreviousChildBounds)
                            SetChildBounds(previousChildBounds);
                        OnStudioClientAreaChanged(bounds);
                    }
                    ConstrainToStudioClient(bounds);
                    EnsureTopOfZOrder();
                    Rectangle actualChildBounds;
                    bool hasActualChildBounds = TryGetChildBoundsInParent(childHandle, window, out actualChildBounds);
                    Log(_runtimeName + " anexado ao Studio: TopLevel=" + TopLevel +
                        "; Parent=0x" + GetParent(childHandle).ToInt64().ToString("X") +
                        "; NativeVisible=" + IsWindowVisible(childHandle) +
                        "; ClientBounds=" + (hasActualChildBounds ? actualChildBounds.ToString() : "indisponível") + ".");
                    return true;
                }
                catch (Exception ex)
                {
                    Log("Não foi possível anexar o mod à janela do Roblox Studio: " + ex);
                    return false;
                }
            }

            /// <summary>Keeps the overlay above Roblox Studio's own child windows (toolbar, ribbon,
            /// viewport and so on). Studio creates and raises those windows while it starts and while
            /// the user works; without this the overlay ends up buried underneath them and looks as
            /// if it had closed. The overlay is raised without taking focus from Studio.</summary>
            private void EnsureTopOfZOrder()
            {
                if (IsDisposed) return;
                try
                {

[executed on device: DESKTOP-URQET71 (a6566f6e-2931-4156-a809-ab93f4535978)]