using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Globalization;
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
        internal static IntPtr FindStudioMainWindow(int processId)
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
            if (string.Equals(runtime, "Glass", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(RuntimeRoot, "Glass");
            if (string.Equals(runtime, "Motion", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(RuntimeRoot, "Motion");
            throw new InvalidOperationException("Tipo de mod externo não suportado: " + runtime);
        }

        public static string GetMarkerPath(string runtime)
        {
            return Path.Combine(GetRuntimeDirectory(runtime), ".enabled");
        }

        // The GIF player reads the user's mod folder directly. The pointer survives
        // the watcher/overlay child-process boundary and keeps the path configurable
        // when the mod is installed from a different NiceStudio Mods directory.
        private static string GetGifPlaylistDirectory()
        {
            string runtimeDirectory = GetRuntimeDirectory("Gif");
            string configuredDirectory = "";
            try
            {
                string pointer = Path.Combine(runtimeDirectory, "playlist-directory.txt");
                if (File.Exists(pointer))
                    configuredDirectory = File.ReadAllText(pointer, Encoding.UTF8).Trim();
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(configuredDirectory) && Directory.Exists(configuredDirectory))
                return configuredDirectory;

            return Path.Combine(runtimeDirectory, "gifs");
        }

        public static string GetGlassConfigPath()
        {
            string runtimeDirectory = GetRuntimeDirectory("Glass");
            try
            {
                string pointer = Path.Combine(runtimeDirectory, "config-path.txt");
                if (File.Exists(pointer))
                {
                    string configured = File.ReadAllText(pointer, Encoding.UTF8).Trim();
                    if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
                        return configured;
                }
            }
            catch { }
            return Path.Combine(runtimeDirectory, "vidro.ini");
        }

        public static string GetMotionConfigPath()
        {
            string runtimeDirectory = GetRuntimeDirectory("Motion");
            try
            {
                string pointer = Path.Combine(runtimeDirectory, "config-path.txt");
                if (File.Exists(pointer))
                {
                    string configured = File.ReadAllText(pointer, Encoding.UTF8).Trim();
                    if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
                        return configured;
                }
            }
            catch { }
            return Path.Combine(runtimeDirectory, "animacoes.ini");
        }

        public static bool IsInstalled(string runtime)
        {
            try
            {
                if (!File.Exists(GetMarkerPath(runtime))) return false;
                string directory = GetRuntimeDirectory(runtime);

                if (string.Equals(runtime, "Gif", StringComparison.OrdinalIgnoreCase))
                {
                    // Installation state is the marker + source folder. It must not depend
                    // on remote links working, otherwise the UI cannot offer "Remover Mod"
                    // when a GIF host returns 403 or the user temporarily has no URLs.
                    return Directory.Exists(GetGifPlaylistDirectory());
                }

                if (string.Equals(runtime, "Oneko", StringComparison.OrdinalIgnoreCase))
                {
                    string images = Path.Combine(directory, "images");
                    if (!Directory.Exists(images)) return false;
                    for (int i = 1; i <= 32; i++)
                        if (!File.Exists(Path.Combine(images, i.ToString() + ".GIF"))) return false;
                    return true;
                }

                if (string.Equals(runtime, "Glass", StringComparison.OrdinalIgnoreCase))
                    return Directory.Exists(directory) && File.Exists(Path.Combine(directory, "vidro.ini"));

                if (string.Equals(runtime, "Motion", StringComparison.OrdinalIgnoreCase))
                    return Directory.Exists(directory) && File.Exists(Path.Combine(directory, "animacoes.ini"));

                return false;
            }
            catch { return false; }
        }

        // The text document is the playlist manifest: only GIFs explicitly listed
        // there are eligible for random playback. Unlisted files remain untouched.
        private static string[] GetSelectedGifFiles(string directory)
        {
            try
            {
                if (!Directory.Exists(directory)) return new string[0];

                string listPath = Path.Combine(directory, "GIFs personalizados.txt");
                if (!File.Exists(listPath)) return new string[0];

                List<string> selected = new List<string>();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Uri url in ReadCustomGifUrls(listPath))
                {
                    string fileName = GetCustomGifFileName(url);
                    string path = Path.Combine(directory, fileName);
                    if (IsGifFile(path) && seen.Add(path))
                        selected.Add(path);
                }

                foreach (string rawLine in File.ReadAllLines(listPath, Encoding.UTF8))
                {
                    string value = (rawLine ?? "").Trim();
                    if (value.Length == 0 || value.StartsWith("#", StringComparison.Ordinal) ||
                        value.StartsWith(";", StringComparison.Ordinal) || value.StartsWith("//", StringComparison.Ordinal))
                        continue;

                    // A plain GIF filename selects an existing file in the same folder.
                    if (!value.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(Path.GetFileName(value), value, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string path = Path.Combine(directory, value);
                    if (IsGifFile(path) && seen.Add(path))
                        selected.Add(path);
                }

                return selected.ToArray();
            }
            catch { return new string[0]; }
        }

        public static bool IsGifOverlayReady()
        {
            try
            {
                return IsInstalled("Gif") && GetSelectedGifFiles(GetGifPlaylistDirectory()).Length > 0;
            }
            catch { return false; }
        }

        private static bool IsGifFile(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (stream.Length < 6) return false;
                    byte[] header = new byte[6];
                    int total = 0;
                    while (total < header.Length)
                    {
                        int read = stream.Read(header, total, header.Length - total);
                        if (read <= 0) return false;
                        total += read;
                    }
                    return IsGifContent(header);
                }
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

            // Use the source folder itself as the live playlist, not a separate copied cache.
            string extraSource = Path.Combine(Path.GetDirectoryName(gifSource), "gifs");
            Directory.CreateDirectory(extraSource);
            File.WriteAllText(
                Path.Combine(target, "playlist-directory.txt"),
                extraSource,
                new UTF8Encoding(false));

            // Keep the mod's original GIF available in the same folder as the other local GIFs.
            string firstSource = Path.Combine(extraSource, Path.GetFileName(gifSource));
            if (!string.Equals(Path.GetFullPath(gifSource), Path.GetFullPath(firstSource), StringComparison.OrdinalIgnoreCase))
                File.Copy(gifSource, firstSource, true);
            // URL-based GIFs are also saved into the selected source folder, so the overlay
            // displays every GIF from exactly the directory the user selected.
            string customList = Path.Combine(extraSource, "GIFs personalizados.txt");
            int customDownloaded = DownloadCustomGifUrls(customList, extraSource);

            DisableLegacyPlugin(legacyPluginFile);
            File.WriteAllText(GetMarkerPath("Gif"), "NiceStudio child GIF playlist overlay\r\n", new System.Text.UTF8Encoding(false));
            EnsureWatcherRunning();
            return customDownloaded;
        }

        private static List<Uri> ReadCustomGifUrls(string listPath)
        {
            List<Uri> urls = new List<Uri>();
            if (!File.Exists(listPath)) return urls;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in File.ReadAllLines(listPath, Encoding.UTF8))
            {
                string value = (rawLine ?? "").Trim();
                if (value.Length == 0 || value.StartsWith("#", StringComparison.Ordinal) ||
                    value.StartsWith(";", StringComparison.Ordinal) || value.StartsWith("//", StringComparison.Ordinal))
                    continue;

                // The document may contain its instruction sentence; only actual HTTP(S)
                // links are treated as GIF entries.
                if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    continue;

                Uri parsed;
                if (!Uri.TryCreate(value, UriKind.Absolute, out parsed) ||
                    (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
                    continue;

                if (seen.Add(parsed.AbsoluteUri))
                    urls.Add(parsed);
            }

            return urls;
        }

        private static int DownloadCustomGifUrls(string listPath, string destinationDirectory)
        {
            Directory.CreateDirectory(destinationDirectory);
            List<Uri> urls = ReadCustomGifUrls(listPath);

            HashSet<string> desiredFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int downloaded = 0;
            foreach (Uri url in urls)
            {
                string fileName = GetCustomGifFileName(url);
                desiredFiles.Add(fileName);
                string target = Path.Combine(destinationDirectory, fileName);
                if (File.Exists(target))
                {
                    if (IsGifFile(target)) continue;
                    try { File.Delete(target); } catch { }
                }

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

            // Remove only files generated from URLs that are no longer in the document.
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

        private static string GetCustomGifFileName(Uri url)
        {
            string host = url == null ? "" : (url.Host ?? "");
            string prefix = (IsTenorPageHost(host) || IsTenorMediaHost(host))
                ? "custom-url-tenor-v2-" : "custom-url-";
            return prefix + GetUrlHash(url == null ? "" : url.AbsoluteUri) + ".gif";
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

            // The legacy .NET Framework default may negotiate obsolete TLS protocols.
            // KLIPY and other HTTPS providers require TLS 1.2.
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.Expect100Continue = false;

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            // Tenor serves an HTML protection page to non-browser user agents for some media formats.
            // A standard browser identity returns the actual GIF bytes for the selected media URL.
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
            request.Accept = "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8";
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

        private static bool IsTenorPageHost(string host)
        {
            return host.Equals("tenor.com", StringComparison.OrdinalIgnoreCase) ||
                   host.Equals("www.tenor.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTenorMediaHost(string host)
        {
            return Regex.IsMatch(host ?? "", @"^media\d*\.tenor\.com$", RegexOptions.IgnoreCase);
        }

        private static string GetTenorItemId(Uri url)
        {
            if (url == null) return "";

            string host = url.Host ?? "";
            if (IsTenorMediaHost(host))
            {
                string[] parts = url.AbsolutePath.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in parts)
                {
                    if (!Regex.IsMatch(part, @"^[A-Za-z0-9_-]{16}$")) continue;

                    // Tenor media IDs encode the 64-bit post ID in the first 11
                    // base64url characters; the final character is only a format code.
                    try
                    {
                        string encoded = part.Substring(0, 11).Replace('-', '+').Replace('_', '/') + "=";
                        byte[] bytes = Convert.FromBase64String(encoded);
                        if (bytes.Length != 8) continue;

                        ulong id = 0;
                        for (int i = 0; i < bytes.Length; i++)
                        {
                            if (id > (ulong.MaxValue - bytes[i]) / 256UL)
                                return "";
                            id = (id * 256UL) + bytes[i];
                        }
                        return id.ToString(CultureInfo.InvariantCulture);
                    }
                    catch { return ""; }
                }

                string queryId = "";
                Match queryMatch = Regex.Match(url.Query, @"(?:^|[?&])itemid=(\d{1,20})(?:&|$)", RegexOptions.IgnoreCase);
                if (queryMatch.Success) return queryMatch.Groups[1].Value;
                return queryId;
            }

            Match pageMatch = Regex.Match(url.AbsolutePath, @"-(\d{6,20})(?:\.gif)?$", RegexOptions.IgnoreCase);
            return pageMatch.Success ? pageMatch.Groups[1].Value : "";
        }

        private static byte[] DownloadTenorGifFromPage(Uri sourceUrl)
        {
            Uri pageUrl = sourceUrl;
            string host = sourceUrl.Host ?? "";

            if (IsTenorMediaHost(host))
            {
                string itemId = GetTenorItemId(sourceUrl);
                if (itemId.Length == 0)
                    throw new InvalidDataException("Não foi possível identificar o GIF selecionado neste link do Tenor.");

                pageUrl = new Uri("https://tenor.com/view/x-gif-" + itemId);
            }
            else if (!IsTenorPageHost(host))
            {
                throw new InvalidDataException("O link não é uma página ou mídia válida do Tenor.");
            }

            string pageType;
            byte[] pageBytes = DownloadUrlBytes(pageUrl, out pageType);
            string html = Encoding.UTF8.GetString(pageBytes);
            Match cacheMatch = Regex.Match(
                html,
                @"<script\s+id=[""']store-cache[""']\s+type=[""']text/x-cache[""'][^>]*>([\s\S]*?)</script>",
                RegexOptions.IgnoreCase);

            if (!cacheMatch.Success)
                throw new InvalidDataException("O Tenor não forneceu os dados do GIF selecionado nesta página.");

            JNode store;
            try { store = JNode.Parse(cacheMatch.Groups[1].Value); }
            catch (Exception ex) { throw new InvalidDataException("Não foi possível interpretar os dados do GIF selecionado no Tenor.", ex); }

            JNode gifs = store.Get("gifs");
            JNode byId = gifs == null ? null : gifs.Get("byId");
            if (byId == null || byId.Kind != JKind.Object || byId.Props == null || byId.Props.Count == 0)
                throw new InvalidDataException("A página do Tenor não contém o GIF selecionado.");

            string selectedId = GetTenorItemId(pageUrl);
            JNode selectedPost = null;

            foreach (KeyValuePair<string, JNode> entry in byId.Props)
            {
                if (selectedId.Length > 0 &&
                    !entry.Key.Equals("g:" + selectedId, StringComparison.OrdinalIgnoreCase))
                    continue;

                JNode results = entry.Value == null ? null : entry.Value.Get("results");
                if (results == null || results.Kind != JKind.Array || results.Items == null || results.Items.Count == 0)
                    continue;

                JNode post = results.Items[0];
                // Some older/short Tenor URLs use a legacy page key while the result
                // carries a newer post ID. The byId key identifies the page's selected item.
                selectedPost = post;
                break;
            }

            // Short links may redirect to a canonical page without keeping its ID in
            // the input URL. If the page store contains exactly one post, it is the
            // selected item; never inspect related/recommended content elsewhere.
            if (selectedPost == null && byId.Props.Count == 1)
            {
                JNode results = byId.Props[0].Value == null ? null : byId.Props[0].Value.Get("results");
                if (results != null && results.Kind == JKind.Array && results.Items != null && results.Items.Count == 1)
                    selectedPost = results.Items[0];
            }

            if (selectedPost == null)
                throw new InvalidDataException("O Tenor não conseguiu associar esta URL ao GIF exato selecionado. Copie o link da página individual do GIF.");

            JNode mediaFormats = selectedPost.Get("media_formats");
            string[] formats = new string[] { "mediumgif", "gif", "tinygif" };
            foreach (string format in formats)
            {
                JNode media = mediaFormats == null ? null : mediaFormats.Get(format);
                JNode mediaUrl = media == null ? null : media.Get("url");
                if (mediaUrl == null || string.IsNullOrWhiteSpace(mediaUrl.Str)) continue;

                Uri exactMedia;
                if (!Uri.TryCreate(mediaUrl.Str, UriKind.Absolute, out exactMedia)) continue;

                string imageType;
                byte[] imageBytes = DownloadUrlBytes(exactMedia, out imageType);
                if (IsGifContent(imageBytes))
                {
                    JNode resolvedIdNode = selectedPost.Get("id");
                    string resolvedId = resolvedIdNode != null && !string.IsNullOrWhiteSpace(resolvedIdNode.Str)
                        ? resolvedIdNode.Str : selectedId;
                    Log("GIF do Tenor resolvido pelo item selecionado ID " + resolvedId + " usando " + format + ".");
                    return imageBytes;
                }
            }

            throw new InvalidDataException("O GIF selecionado no Tenor não disponibilizou um arquivo GIF direto.");
        }

        private static byte[] DownloadGifFromUrl(Uri sourceUrl)
        {
            string host = sourceUrl == null ? "" : (sourceUrl.Host ?? "");
            if (host.Equals("klipy.com", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".klipy.com", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "A importação direta/cache de mídia do KLIPY exige aprovação prévia do serviço. Use links GIF diretos de outros provedores até configurar uma integração autorizada.");

            // Tenor page links are resolved through the page's own store-cache entry,
            // which identifies the exact selected post. Never scan its related GIF URLs.
            if (IsTenorPageHost(host))
                return DownloadTenorGifFromPage(sourceUrl);

            string contentType;
            byte[] first = DownloadUrlBytes(sourceUrl, out contentType);
            if (IsGifContent(first)) return first;

            if (IsTenorMediaHost(host))
                return DownloadTenorGifFromPage(sourceUrl);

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

        private static string GetGlassDeferredPidsPath()
        {
            return Path.Combine(GetRuntimeDirectory("Glass"), "defer-until-next-studio-session.txt");
        }

        private static HashSet<int> ReadGlassDeferredPids()
        {
            HashSet<int> pids = new HashSet<int>();
            string path = GetGlassDeferredPidsPath();
            try
            {
                if (!File.Exists(path)) return pids;
                foreach (string line in File.ReadAllLines(path))
                {
                    int pid;
                    if (int.TryParse((line ?? "").Trim(), out pid) && pid > 0 && IsStudioProcessRunning(pid)) pids.Add(pid);
                }
                File.WriteAllLines(path, pids.Select(delegate(int pid) { return pid.ToString(CultureInfo.InvariantCulture); }).ToArray(), new UTF8Encoding(false));
            }
            catch { }
            return pids;
        }

        private static bool IsGlassDeferredForStudio(int studioPid)
        {
            return ReadGlassDeferredPids().Contains(studioPid);
        }
        public static void InstallGlass(string configSource)
        {
            if (string.IsNullOrWhiteSpace(configSource) || !File.Exists(configSource))
                throw new FileNotFoundException("O arquivo de configuração do Visual Vidro não foi encontrado.", configSource);

            string target = GetRuntimeDirectory("Glass");
            Directory.CreateDirectory(target);
            File.Copy(configSource, Path.Combine(target, "vidro.ini"), true);
            File.WriteAllText(Path.Combine(target, "config-path.txt"),
                Path.GetFullPath(configSource), new UTF8Encoding(false));
            File.WriteAllText(GetMarkerPath("Glass"),
                "NiceStudio Visual Vidro; native viewport expansion and panel glass\r\n",
                new UTF8Encoding(false));

            // A instalacao durante uma sessao aberta so ativa o mod na proxima abertura.
            List<int> activeStudioPids = new List<int>();
            try
            {
                foreach (Process studio in Process.GetProcessesByName("RobloxStudioBeta"))
                {
                    try { studio.Refresh(); if (!studio.HasExited) activeStudioPids.Add(studio.Id); }
                    catch { }
                    finally { studio.Dispose(); }
                }
            }
            catch { }
            File.WriteAllLines(GetGlassDeferredPidsPath(), activeStudioPids.Select(delegate(int pid) { return pid.ToString(CultureInfo.InvariantCulture); }).ToArray(), new UTF8Encoding(false));
            EnsureWatcherRunning();
            Log("Visual Vidro instalado; inicializacao adiada ate a proxima abertura do Roblox Studio.");

        }

        public static void InstallMotion(string configSource)
        {
            if (string.IsNullOrWhiteSpace(configSource) || !File.Exists(configSource))
                throw new FileNotFoundException("O arquivo de configuração das Animações Fluidas não foi encontrado.", configSource);

            string target = GetRuntimeDirectory("Motion");
            Directory.CreateDirectory(target);
            File.Copy(configSource, Path.Combine(target, "animacoes.ini"), true);
            File.WriteAllText(Path.Combine(target, "config-path.txt"),
                Path.GetFullPath(configSource), new UTF8Encoding(false));
            File.WriteAllText(GetMarkerPath("Motion"),
                "NiceStudio Animações Fluidas; dock and panel motion\r\n", new UTF8Encoding(false));
            EnsureWatcherRunning();
            Log("Animações Fluidas instalado; auxiliar de movimento ativado para as próximas sessões e para o Studio aberto.");
        }

        internal static string GetHelperPidPath(string runtime, int pid)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NiceStudio", "helpers", runtime + "-" + pid.ToString(CultureInfo.InvariantCulture) + ".pid");
        }

        public static void Uninstall(string runtime)
        {
            string directory = GetRuntimeDirectory(runtime);
            string marker = GetMarkerPath(runtime);
            if (File.Exists(marker)) File.Delete(marker);
            if (string.Equals(runtime, "Glass", StringComparison.OrdinalIgnoreCase))
            {
                try { GlassRuntime.RestoreAllStudioWindows(); } catch { }
            }
            else if (string.Equals(runtime, "Motion", StringComparison.OrdinalIgnoreCase))
            {
                // O marcador já foi removido: o auxiliar encerra e restaura os estilos.
                // A restauração direta cobre uma eventual saída demorada do processo.
                try { MotionRuntime.RestoreAllStudioWindows(); } catch { }
            }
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
            // O monitor mantém os mods externos sincronizados e ativos enquanto o Studio estiver aberto.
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
                    // Mantém o monitor de mods na inicialização do Windows.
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
            private DateTime _lastGifPlaylistRefreshUtc = DateTime.MinValue;
            private DateTime _lastGifListWriteUtc = DateTime.MinValue;
            private int _gifPlaylistRefreshInProgress;
            private readonly object _gifStartupSyncLock = new object();
            private readonly HashSet<int> _gifStartupSyncPending = new HashSet<int>();
            private readonly HashSet<int> _gifStartupSyncCompleted = new HashSet<int>();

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

            private void RefreshGifPlaylistIfNeeded()
            {
                // Do not download or show the playlist when the user has removed the mod.
                if (!File.Exists(GetMarkerPath("Gif"))) return;

                string directory = GetGifPlaylistDirectory();
                string listPath = Path.Combine(directory, "GIFs personalizados.txt");
                DateTime lastWrite = DateTime.MinValue;
                try { if (File.Exists(listPath)) lastWrite = File.GetLastWriteTimeUtc(listPath); }
                catch { }

                DateTime now = DateTime.UtcNow;
                bool documentChanged = lastWrite != _lastGifListWriteUtc;
                if (!documentChanged &&
                    (now - _lastGifPlaylistRefreshUtc) < TimeSpan.FromMinutes(5))
                    return;

                if (Interlocked.CompareExchange(ref _gifPlaylistRefreshInProgress, 1, 0) != 0)
                    return;

                _lastGifPlaylistRefreshUtc = now;
                _lastGifListWriteUtc = lastWrite;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        int links = ReadCustomGifUrls(listPath).Count;
                        int added = DownloadCustomGifUrls(listPath, directory);
                        int ready = Directory.Exists(directory)
                            ? Directory.GetFiles(directory, "custom-url-*.gif", SearchOption.TopDirectoryOnly).Length
                            : 0;
                        Log("Sincronização automática da lista de GIFs: " + links +
                            " link(s), " + added + " novo(s), " + ready + " GIF(s) importado(s).");
                    }
                    catch (Exception ex)
                    {
                        Log("Falha ao sincronizar automaticamente a lista de GIFs: " + ex);
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _gifPlaylistRefreshInProgress, 0);
                    }
                });
            }

            private bool IsGifStartupSyncCompleted(int studioPid)
            {
                lock (_gifStartupSyncLock)
                    return _gifStartupSyncCompleted.Contains(studioPid);
            }

            private void EnsureGifStartupSync(int studioPid)
            {
                lock (_gifStartupSyncLock)
                {
                    if (_gifStartupSyncCompleted.Contains(studioPid) ||
                        !_gifStartupSyncPending.Add(studioPid))
                        return;
                }

                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool completed = false;
                    bool acquiredRefreshLock = false;
                    try
                    {
                        if (Interlocked.CompareExchange(ref _gifPlaylistRefreshInProgress, 1, 0) != 0)
                            return;

                        acquiredRefreshLock = true;
                        string directory = GetGifPlaylistDirectory();
                        string listPath = Path.Combine(directory, "GIFs personalizados.txt");
                        int links = ReadCustomGifUrls(listPath).Count;
                        int added = DownloadCustomGifUrls(listPath, directory);
                        int selected = GetSelectedGifFiles(directory).Length;

                        Log("Atualização do mod GIF ao abrir Roblox Studio PID " + studioPid +
                            ": " + links + " link(s), " + added + " novo(s), " +
                            selected + " GIF(s) selecionado(s) e disponível(is).");
                        completed = true;
                    }
                    catch (Exception ex)
                    {
                        Log("Falha na atualização inicial dos GIFs para o Studio PID " +
                            studioPid + ": " + ex.Message);
                        completed = true;
                    }
                    finally
                    {
                        if (acquiredRefreshLock)
                            Interlocked.Exchange(ref _gifPlaylistRefreshInProgress, 0);

                        lock (_gifStartupSyncLock)
                        {
                            _gifStartupSyncPending.Remove(studioPid);
                            if (completed)
                                _gifStartupSyncCompleted.Add(studioPid);
                        }
                    }
                });
            }

            private void WatcherTick(object sender, EventArgs e)
            {
                RefreshGifPlaylistIfNeeded();
                // Only entries selected in GIFs personalizados.txt are eligible for playback.
                // Providers that reject access remain excluded until a permitted URL is supplied.
                bool gif = IsInstalled("Gif");
                bool oneko = IsInstalled("Oneko");
                bool glass = IsInstalled("Glass");
                bool motion = IsInstalled("Motion");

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
                        {
                            // On every new Studio process, synchronize selected links before
                            // creating the overlay, so newly added URLs are part of its first playlist.
                            if (!IsGifStartupSyncCompleted(pid))
                                EnsureGifStartupSync(pid);
                            else if (IsGifOverlayReady())
                                EnsureHost("Gif:" + pid, "Gif", pid,
                                    GetGifPlaylistDirectory(), GetMarkerPath("Gif"));
                        }
                        if (oneko)
                            EnsureHost("Oneko:" + pid, "Oneko", pid,
                                Path.Combine(GetRuntimeDirectory("Oneko"), "images"), GetMarkerPath("Oneko"));
                        if (glass && !IsGlassDeferredForStudio(pid))
                            EnsureHost("Glass:" + pid, "Glass", pid,
                                GetGlassConfigPath(), GetMarkerPath("Glass"));
                        if (motion)
                            EnsureHost("Motion:" + pid, "Motion", pid,
                                GetMotionConfigPath(), GetMarkerPath("Motion"));
                    }
                    catch (Exception ex) { Log("Falha ao detectar o Roblox Studio: " + ex.Message); }
                    finally { studio.Dispose(); }
                }

                lock (_gifStartupSyncLock)
                {
                    _gifStartupSyncCompleted.RemoveWhere(delegate(int pid) { return !liveStudioIds.Contains(pid); });
                    _gifStartupSyncPending.RemoveWhere(delegate(int pid) { return !liveStudioIds.Contains(pid); });
                }

                List<string> remove = new List<string>();
                foreach (KeyValuePair<string, TrackedHost> item in _hosts)
                {
                    TrackedHost host = item.Value;
                    bool installed;
                    if (string.Equals(host.Runtime, "Gif", StringComparison.OrdinalIgnoreCase)) installed = gif;
                    else if (string.Equals(host.Runtime, "Oneko", StringComparison.OrdinalIgnoreCase)) installed = oneko;
                    else if (string.Equals(host.Runtime, "Glass", StringComparison.OrdinalIgnoreCase)) installed = glass;
                    else if (string.Equals(host.Runtime, "Motion", StringComparison.OrdinalIgnoreCase)) installed = motion;
                    else installed = false;
                    if (!liveStudioIds.Contains(host.StudioPid) || !installed)
                    {
                        // Os auxiliares de vidro e animacoes restauram os estilos dos paineis
                        // ao perceber que o marcador sumiu ou que o Studio fechou. Nao os
                        // encerre a forca.
                        if (!string.Equals(host.Runtime, "Glass", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(host.Runtime, "Motion", StringComparison.OrdinalIgnoreCase))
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
                        ? "--mod-oneko"
                        : (string.Equals(runtime, "Glass", StringComparison.OrdinalIgnoreCase)
                            ? "--mod-glass"
                            : (string.Equals(runtime, "Motion", StringComparison.OrdinalIgnoreCase) ? "--mod-motion" : "--mod-gif"));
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
                    IntPtr handle = Handle;
                    if (handle == IntPtr.Zero || !IsWindow(handle)) return;
                    if (GetWindow(handle, GW_HWNDPREV) != IntPtr.Zero)
                    {
                        // HWND_TOP is IntPtr.Zero. Do not pass SWP_NOZORDER here: that flag
                        // cancels the requested z-order change and leaves the overlay behind
                        // the Studio ribbon/viewport, making the player appear to have vanished.
                        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0,
                            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                    }
                }
                catch { }
            }

            private static bool TryGetChildBoundsInParent(IntPtr child, IntPtr parent, out Rectangle bounds)
            {
                bounds = Rectangle.Empty;
                if (child == IntPtr.Zero || parent == IntPtr.Zero) return false;
                NativeRect rect;
                if (!GetWindowRect(child, out rect)) return false;
                NativePoint topLeft = new NativePoint { X = rect.Left, Y = rect.Top };
                if (!ScreenToClient(parent, ref topLeft)) return false;
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (width <= 0 || height <= 0) return false;
                bounds = new Rectangle(topLeft.X, topLeft.Y, width, height);
                return true;
            }

            protected void SetChildPosition(Point location)
            {
                if (IsDisposed || Handle == IntPtr.Zero) return;
                Rectangle current;
                if (!TryGetChildBoundsInParent(Handle, StudioWindowHandle, out current))
                {
                    // Before parenting, this is only a temporary fallback. The derived overlay
                    // sets its real client-relative position again after SetParent succeeds.
                    Location = location;
                    return;
                }
                SetWindowPos(Handle, IntPtr.Zero, location.X, location.Y, current.Width, current.Height,
                    SWP_NOACTIVATE | SWP_NOZORDER);
            }

            private void SetChildBounds(Rectangle bounds)
            {
                if (IsDisposed || Handle == IntPtr.Zero || bounds.Width <= 0 || bounds.Height <= 0) return;
                SetWindowPos(Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                    SWP_NOACTIVATE | SWP_NOZORDER | SWP_FRAMECHANGED);
            }

            private void ConstrainToStudioClient(Rectangle bounds)
            {
                if (bounds.Width <= 0 || bounds.Height <= 0 || IsDisposed ||
                    StudioWindowHandle == IntPtr.Zero) return;

                Rectangle current;
                if (!TryGetChildBoundsInParent(Handle, StudioWindowHandle, out current)) return;

                int nextWidth = Math.Min(current.Width, bounds.Width);
                int nextHeight = Math.Min(current.Height, bounds.Height);
                if (nextWidth < 1 || nextHeight < 1) return;

                int maxX = Math.Max(0, bounds.Width - nextWidth);
                int maxY = Math.Max(0, bounds.Height - nextHeight);
                int nextX = Math.Max(0, Math.Min(maxX, current.X));
                int nextY = Math.Max(0, Math.Min(maxY, current.Y));

                if (current.Width != nextWidth || current.Height != nextHeight ||
                    current.X != nextX || current.Y != nextY)
                {
                    SetWindowPos(Handle, IntPtr.Zero, nextX, nextY, nextWidth, nextHeight,
                        SWP_NOACTIVATE | SWP_NOZORDER | SWP_FRAMECHANGED);
                }
            }

            protected virtual void OnStudioWindowAttached(Rectangle clientBounds) { }
            protected virtual void OnStudioClientAreaChanged(Rectangle clientBounds) { }
            protected virtual void OnOverlayVisibilityChanged(bool visible) { }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                _lifetimeTimer.Stop();
                _lifetimeTimer.Dispose();
                Log(_runtimeName + " overlay fechado para Roblox Studio PID " + StudioPid + ".");
                base.OnFormClosed(e);
            }
        }

        private sealed class GifOverlayForm : OverlayForm
        {
            private MemoryStream _gifStream;
            private Image _gif;
            private readonly FrameDimension _timeDimension = FrameDimension.Time;
            private int _frameCount;
            private int[] _frameDelaysMs;
            private readonly Timer _frameTimer;
            private int _frameIndex;
            private readonly string _gifsDirectory;
            private string[] _gifPaths;
            private readonly Random _random = new Random();
            private string _lastGifPath;

            public GifOverlayForm(int studioPid, string gifsDirectory, string marker)
                : base(studioPid, marker, "GIF")
            {
                if (string.IsNullOrWhiteSpace(gifsDirectory) || !Directory.Exists(gifsDirectory))
                    throw new DirectoryNotFoundException("A pasta da playlist de GIFs não foi encontrada: " + gifsDirectory);

                _gifsDirectory = gifsDirectory;
                _gifPaths = GetAvailableGifs();
                if (_gifPaths.Length == 0)
                    throw new FileNotFoundException("Nenhum arquivo GIF foi encontrado na pasta da playlist.", gifsDirectory);

                Text = "NiceStudio · GIFs";
                FormBorderStyle = FormBorderStyle.SizableToolWindow;
                ShowInTaskbar = false;
                ShowIcon = false;
                MaximizeBox = false;
                MinimizeBox = false;
                TopMost = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.FromArgb(20, 24, 35);
                ForeColor = Color.White;
                DoubleBuffered = true;
                MinimumSize = new Size(80, 80);
                MaximumSize = new Size(200, 200);
                Size = new Size(200, 200);
                Location = new Point(24, 48);

                _frameTimer = new Timer();
                _frameTimer.Tick += AdvanceFrame;
                LoadNextGif();
                _frameTimer.Start();

                ModRuntime.Log("Playlist GIF inicializada: " + _gifPaths.Length + " arquivo(s).");
            }

            protected override void OnStudioWindowAttached(Rectangle clientBounds)
            {
                // The player begins inside the Studio client area, near its upper-right corner.
                SetChildPosition(new Point(
                    Math.Max(0, clientBounds.Width - Width - 24),
                    Math.Max(0, Math.Min(clientBounds.Height - Height, 48))));
            }

            private void LoadNextGif()
            {
                string next = SelectNextGif();
                byte[] bytes = File.ReadAllBytes(next);
                MemoryStream nextStream = new MemoryStream(bytes, false);
                Image nextImage = null;

                try
                {
                    nextImage = Image.FromStream(nextStream, true, true);
                    int count = nextImage.GetFrameCount(_timeDimension);
                    if (count <= 0)
                        throw new InvalidDataException("O GIF não contém quadros: " + next);

                    int[] delays = ReadFrameDelays(nextImage, count);
                    nextImage.SelectActiveFrame(_timeDimension, 0);

                    if (_gif != null) _gif.Dispose();
                    if (_gifStream != null) _gifStream.Dispose();

                    _gifStream = nextStream;
                    _gif = nextImage;
                    _frameCount = count;
                    _frameDelaysMs = delays;
                    _frameIndex = 0;
                    _lastGifPath = next;
                    _frameTimer.Interval = _frameDelaysMs[0];

                    ModRuntime.Log("Reproduzindo GIF: " + Path.GetFileName(next) +
                        "; quadros=" + _frameCount +
                        "; intervalo=" + MinimumDelay(_frameDelaysMs) + "-" +
                        MaximumDelay(_frameDelaysMs) + "ms.");
                }
                catch
                {
                    if (nextImage != null) nextImage.Dispose();
                    nextStream.Dispose();
                    throw;
                }
            }

            private string[] GetAvailableGifs()
            {
                // The custom text file defines the complete allow-list, not just extra GIFs.
                // Existing files absent from that list are kept on disk but never played.
                return GetSelectedGifFiles(_gifsDirectory);
            }

            private string SelectNextGif()
            {
                // Refresh the directory at the end of every animation so newly added GIFs
                // join the random playlist without reinstalling the mod.
                string[] current = GetAvailableGifs();
                _gifPaths = current;
                if (_gifPaths == null || _gifPaths.Length == 0)
                    throw new FileNotFoundException("A playlist não contém arquivos GIF.", _gifsDirectory);

                if (_gifPaths.Length == 1) return _gifPaths[0];

                string candidate = _gifPaths[_random.Next(_gifPaths.Length)];
                int attempts = 0;
                while (string.Equals(candidate, _lastGifPath, StringComparison.OrdinalIgnoreCase) &&
                       attempts < 12)
                {
                    candidate = _gifPaths[_random.Next(_gifPaths.Length)];
                    attempts++;
                }

                if (string.Equals(candidate, _lastGifPath, StringComparison.OrdinalIgnoreCase))
                {
                    int index = Array.IndexOf(_gifPaths, candidate);
                    candidate = _gifPaths[(index + 1) % _gifPaths.Length];
                }
                return candidate;
            }

            private static int[] ReadFrameDelays(Image image, int frameCount)
            {
                int[] delays = new int[frameCount];
                byte[] raw = null;

                try
                {
                    PropertyItem property = image.GetPropertyItem(0x5100); // GIF PropertyTagFrameDelay, 1/100 s per unit.
                    raw = property == null ? null : property.Value;
                }
                catch { }

                for (int i = 0; i < frameCount; i++)
                {
                    int milliseconds = 100; // Safe fallback only when the GIF has no timing metadata.
                    if (raw != null && raw.Length >= ((i + 1) * 4))
                    {
                        int hundredths = BitConverter.ToInt32(raw, i * 4);
                        milliseconds = hundredths * 10;
                    }

                    // Windows Forms timers cannot present a frame faster than the OS message pump.
                    // Do not impose a 30/60 FPS cap; honor the GIF's per-frame delay, with a 10 ms floor
                    // only for malformed/zero-delay frames.
                    delays[i] = Math.Max(10, Math.Min(60000, milliseconds));
                }

                return delays;
            }

            private static int MinimumDelay(int[] values)
            {
                int min = int.MaxValue;
                foreach (int value in values) if (value < min) min = value;
                return min == int.MaxValue ? 0 : min;
            }

            private static int MaximumDelay(int[] values)
            {
                int max = 0;
                foreach (int value in values) if (value > max) max = value;
                return max;
            }

            private void AdvanceFrame(object sender, EventArgs e)
            {
                if (!Visible || IsDisposed || _gif == null) return;

                try
                {
                    _frameIndex++;
                    if (_frameIndex >= _frameCount)
                    {
                        // When one animation finishes, choose a different local GIF and play it.
                        LoadNextGif();
                    }
                    else
                    {
                        _gif.SelectActiveFrame(_timeDimension, _frameIndex);
                        _frameTimer.Interval = _frameDelaysMs[_frameIndex];
                    }
                    Invalidate();
                }
                catch (Exception ex)
                {
                    ModRuntime.Log("Falha ao avançar a playlist de GIFs: " + ex);
                    _frameTimer.Stop();
                }
            }

            protected override void OnOverlayVisibilityChanged(bool visible)
            {
                if (_frameTimer == null || IsDisposed) return;
                if (visible) _frameTimer.Start();
                else _frameTimer.Stop();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.Clear(BackColor);
                e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

                Rectangle target = new Rectangle(
                    8, 8,
                    Math.Max(1, ClientSize.Width - 16),
                    Math.Max(1, ClientSize.Height - 16));

                // SelectActiveFrame is advanced by the per-frame timer above.
                // Paint only renders the current frame; no separate animation throttle is used.
                if (_gif != null)
                    e.Graphics.DrawImage(_gif, target);
                using (Pen pen = new Pen(Color.FromArgb(90, 150, 180, 255)))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                if (_frameTimer != null)
                {
                    _frameTimer.Stop();
                    _frameTimer.Dispose();
                }
                if (_gif != null) _gif.Dispose();
                if (_gifStream != null) _gifStream.Dispose();
                base.OnFormClosed(e);
            }
        }
    }
}
