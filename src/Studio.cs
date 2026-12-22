using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace StudioChroma
{
    public static class AppPaths
    {
        public static readonly string LocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StudioChroma");
        public static readonly string RoamingDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StudioChroma");
        public static readonly string StateFile = Path.Combine(LocalDir, "state.json");
        public static readonly string ProfileFile = Path.Combine(LocalDir, "profile.json");
        public static readonly string ManualStudioPathFile = Path.Combine(LocalDir, "roblox-studio-path.txt");
        public static readonly string ThemesDir = Path.Combine(RoamingDir, "themes");
        public static readonly string TargetThemesDir = @"C:\Platfor\Base\QtUI\themes";

        public static string StockDirFor(string versionFolder)
        {
            return Path.Combine(Path.Combine(LocalDir, "stock"), versionFolder ?? "unknown");
        }

        public static string PluginBackupDirFor(string versionFolder)
        {
            return Path.Combine(Path.Combine(LocalDir, "backup"), versionFolder ?? "unknown");
        }

        public static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        public static void AtomicWriteAllText(string path, string content)
        {
            EnsureDir(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }

    public sealed class StudioInfo
    {
        public string ExePath;
        public string VersionFolder;
        public long Size;
        public DateTime LastWriteTimeUtc;

        public string ShortVersion
        {
            get
            {
                string v = VersionFolder ?? "";
                if (v.StartsWith("version-", StringComparison.OrdinalIgnoreCase)) v = v.Substring(8);
                if (v.Length > 8) v = v.Substring(0, 8);
                return v;
            }
        }
    }

    public static class StudioLocator
    {
        public static StudioInfo Find()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions");

            // Prefer the exe of a running Studio (that is the version actually in use)
            string runningExe = RunningStudioExe();
            if (runningExe != null && File.Exists(runningExe))
            {
                StudioInfo ri = FromExe(runningExe);
                if (ri != null) return ri;
            }

            string manualExe = GetManualPath();
            if (!string.IsNullOrWhiteSpace(manualExe))
            {
                StudioInfo manual = FromExe(manualExe);
                if (manual != null) return manual;
            }

            if (!Directory.Exists(root)) return null;

            StudioInfo best = null;
            try
            {
                foreach (string dir in Directory.GetDirectories(root, "version-*"))
                {
                    StudioInfo info = FromExe(Path.Combine(dir, "RobloxStudioBeta.exe"));
                    if (info == null) continue;
                    if (best == null || info.LastWriteTimeUtc > best.LastWriteTimeUtc) best = info;
                }
            }
            catch { }
            return best;
        }

        public static StudioInfo FromExe(string exePath)
        {
            try
            {
                FileInfo fi = new FileInfo(exePath);
                if (!fi.Exists) return null;
                return new StudioInfo
                {
                    ExePath = fi.FullName,
                    VersionFolder = fi.Directory.Name,
                    Size = fi.Length,
                    LastWriteTimeUtc = fi.LastWriteTimeUtc
                };
            }
            catch { return null; }
        }

        public static string GetManualPath()
        {
            try
            {
                if (!File.Exists(AppPaths.ManualStudioPathFile)) return null;
                return File.ReadAllText(AppPaths.ManualStudioPathFile, Encoding.UTF8).Trim();
            }
            catch { return null; }
        }

        public static void SetManualPath(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath))
                throw new InvalidOperationException("Selecione o arquivo RobloxStudioBeta.exe.");

            string fullPath = Path.GetFullPath(exePath);
            if (!string.Equals(Path.GetFileName(fullPath), "RobloxStudioBeta.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("O arquivo selecionado precisa se chamar RobloxStudioBeta.exe.");

            StudioInfo studio = FromExe(fullPath);
            if (studio == null)
                throw new InvalidOperationException("O arquivo selecionado não existe ou não pode ser acessado.");

            FileVersionInfo version = FileVersionInfo.GetVersionInfo(fullPath);
            string identity = ((version.CompanyName ?? "") + " " + (version.ProductName ?? "") + " " + (version.FileDescription ?? ""));
            if (!string.IsNullOrWhiteSpace(identity) && identity.IndexOf("Roblox", StringComparison.OrdinalIgnoreCase) < 0)
                throw new InvalidOperationException("O executável selecionado não foi identificado como um aplicativo da Roblox.");

            AppPaths.EnsureDir(AppPaths.LocalDir);
            File.WriteAllText(AppPaths.ManualStudioPathFile, fullPath, new UTF8Encoding(false));
        }

        public static string RunningStudioExe()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("RobloxStudioBeta");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        string p = procs[i].MainModule.FileName;
                        if (!string.IsNullOrEmpty(p)) return p;
                    }
                    catch { }
                    finally { procs[i].Dispose(); }
                }
            }
            catch { }
            return null;
        }

        public static bool IsRunning()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("RobloxStudioBeta");
                bool any = procs.Length > 0;
                for (int i = 0; i < procs.Length; i++) procs[i].Dispose();
                return any;
            }
            catch { return false; }
        }
    }

    /// <summary>Extracts the embedded FoundationDarkTheme.json / FoundationLightTheme.json from RobloxStudioBeta.exe.
    /// They are zlib streams (raw deflate after the 2-byte zlib header) inside the executable.</summary>
    public static class QrcExtractor
    {
        public const string ResourceDark = "StudioChroma.Fallback.FoundationDarkTheme.json";
        public const string ResourceLight = "StudioChroma.Fallback.FoundationLightTheme.json";

        public static string ReadEmbedded(string resourceName)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s == null) return null;
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
                }
            }
            catch { return null; }
        }

        /// <summary>Returns { "Dark": json, "Light": json } for whatever was found (keys may be missing).</summary>
        public static Dictionary<string, string> ExtractFromExe(string exePath)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
            const int CHUNK = 8 * 1024 * 1024;
            byte[] buf = new byte[CHUNK];
            try
            {
                using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan))
                {
                    long size = fs.Length;
                    long off = 0;
                    while (off < size && found.Count < 2)
                    {
                        int len = (int)Math.Min(CHUNK, size - off);
                        int read = 0;
                        while (read < len)
                        {
                            int r = fs.Read(buf, read, len - read);
                            if (r <= 0) break;
                            read += r;
                        }
                        for (int i = 0; i + 1 < read && found.Count < 2; i++)
                        {
                            if (buf[i] != 0x78) continue;
                            byte b1 = buf[i + 1];
                            if (b1 != 0x01 && b1 != 0x5E && b1 != 0x9C && b1 != 0xDA) continue;
                            if (((buf[i] << 8) | b1) % 31 != 0) continue;
                            // Quick probe: inflate the first bytes; a theme starts with { "Name": "Dark"|"Light"
                            string name = ProbeName(buf, i, read - i);
                            if (name == null) continue;
                            if (found.ContainsKey(name)) continue;
                            // Full inflate: read a generous window starting at the candidate offset
                            long abs = off + i;
                            int win = (int)Math.Min(768 * 1024, size - abs);
                            byte[] data = new byte[win];
                            fs.Position = abs;
                            int got = 0;
                            while (got < win)
                            {
                                int r = fs.Read(data, got, win - got);
                                if (r <= 0) break;
                                got += r;
                            }
                            string json = InflateTheme(data, got);
                            if (json != null)
                            {
                                string n2 = DetectName(json);
                                if (n2 != null) found[n2] = json;
                            }
                        }
                        off += read;
                        if (read < len) break;
                    }
                }
            }
            catch { }
            return found;
        }

        private static string ProbeName(byte[] buf, int index, int avail)
        {
            try
            {
                int n = Math.Min(4096, avail - 2);
                if (n < 16) return null;
                using (MemoryStream ms = new MemoryStream(buf, index + 2, n, false))
                using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress))
                {
                    byte[] outBuf = new byte[48];
                    int total = 0;
                    try
                    {
                        while (total < outBuf.Length)
                        {
                            int r = ds.Read(outBuf, total, outBuf.Length - total);
                            if (r <= 0) break;
                            total += r;
                        }
                    }
                    catch { }
                    if (total < 16 || outBuf[0] != (byte)'{') return null;
                    string head = Encoding.ASCII.GetString(outBuf, 0, total);
                    int idx = head.IndexOf("\"Name\"", StringComparison.Ordinal);
                    if (idx < 0 || idx > 20) return null;
                    if (head.IndexOf("\"Dark\"", StringComparison.Ordinal) >= 0) return "Dark";
                    if (head.IndexOf("\"Light\"", StringComparison.Ordinal) >= 0) return "Light";
                    return null;
                }
            }
            catch { return null; }
        }

        private static string InflateTheme(byte[] data, int length)
        {
            try
            {
                if (length <= 2) return null;
                using (MemoryStream ms = new MemoryStream(data, 2, length - 2, false))
                using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress))
                using (MemoryStream outp = new MemoryStream(65536))
                {
                    byte[] tmp = new byte[16384];
                    int total = 0;
                    while (true)
                    {
                        int r;
                        try { r = ds.Read(tmp, 0, tmp.Length); }
                        catch { break; }
                        if (r <= 0) break;
                        total += r;
                        if (total > 8 * 1024 * 1024) return null;
                        outp.Write(tmp, 0, r);
                    }
                    if (total < 1000) return null;
                    string text = Encoding.UTF8.GetString(outp.GetBuffer(), 0, (int)outp.Length);
                    string name = DetectName(text);
                    if (name == null) return null;
                    // must be a structurally valid theme
                    JNode root = JNode.Parse(text);
                    if (root.Kind != JKind.Object || root.Get("Colors") == null || root.Get("Colors").Kind != JKind.Array) return null;
                    return text;
                }
            }
            catch { return null; }
        }

        private static string DetectName(string json)
        {
            if (json == null) return null;
            string head = json.Length > 200 ? json.Substring(0, 200) : json;
            int idx = head.IndexOf("\"Name\"", StringComparison.Ordinal);
            if (idx < 0) return null;
            int dark = head.IndexOf("\"Dark\"", StringComparison.Ordinal);
            int light = head.IndexOf("\"Light\"", StringComparison.Ordinal);
            if (dark >= 0 && (light < 0 || dark < light)) return "Dark";
            if (light >= 0) return "Light";
            return null;
        }
    }

    public sealed class StockThemes
    {
        public JNode Dark;
        public JNode Light;
        public string SourceDark;   // "exe" or "fallback"
        public string SourceLight;
        public string CacheNote;
    }

    public static class StockLoader
    {
        /// <summary>Loads the stock theme templates for a Studio version: cache -> exe extraction -> embedded fallback.</summary>
        public static StockThemes Load(StudioInfo studio, out string log)
        {
            StringBuilder sb = new StringBuilder();
            StockThemes res = new StockThemes();
            string dir = AppPaths.StockDirFor(studio != null ? studio.VersionFolder : "none");
            string darkFile = Path.Combine(dir, "FoundationDarkTheme.json");
            string lightFile = Path.Combine(dir, "FoundationLightTheme.json");
            string metaFile = Path.Combine(dir, "meta.txt");
            string expectedMeta = studio == null ? "" : (studio.Size + "|" + studio.LastWriteTimeUtc.Ticks);

            bool cacheValid = false;
            if (studio != null && File.Exists(metaFile) && File.Exists(darkFile) && File.Exists(lightFile))
            {
                try { cacheValid = File.ReadAllText(metaFile).Trim().StartsWith(expectedMeta + "|", StringComparison.Ordinal); } catch { }
            }

            string darkJson = null, lightJson = null, srcDark = null, srcLight = null;
            if (cacheValid)
            {
                try { darkJson = File.ReadAllText(darkFile); srcDark = "cache"; } catch { }
                try { lightJson = File.ReadAllText(lightFile); srcLight = "cache"; } catch { }
                sb.Append("Temas do Studio carregados do cache da versão " + studio.ShortVersion + ".");
            }

            if (darkJson == null || lightJson == null)
            {
                Dictionary<string, string> ex = null;
                if (studio != null)
                {
                    try { ex = QrcExtractor.ExtractFromExe(studio.ExePath); }
                    catch { ex = null; }
                }
                if (ex != null)
                {
                    string d, l;
                    if (ex.TryGetValue("Dark", out d)) { darkJson = d; srcDark = "exe"; }
                    if (ex.TryGetValue("Light", out l)) { lightJson = l; srcLight = "exe"; }
                }
                if (darkJson == null) { darkJson = QrcExtractor.ReadEmbedded(QrcExtractor.ResourceDark); srcDark = "fallback"; }
                if (lightJson == null) { lightJson = QrcExtractor.ReadEmbedded(QrcExtractor.ResourceLight); srcLight = "fallback"; }

                if (darkJson != null && lightJson != null && studio != null)
                {
                    try
                    {
                        AppPaths.EnsureDir(dir);
                        File.WriteAllText(darkFile, darkJson, new UTF8Encoding(false));
                        File.WriteAllText(lightFile, lightJson, new UTF8Encoding(false));
                        File.WriteAllText(metaFile, expectedMeta + "|" + srcDark + "|" + srcLight, new UTF8Encoding(false));
                    }
                    catch { }
                }
                sb.Append("Modelos obtidos: escuro=" + SourceLabel(srcDark) + ", claro=" + SourceLabel(srcLight) + ".");
            }

            try { res.Dark = darkJson != null ? JNode.Parse(darkJson) : null; } catch { res.Dark = null; }
            try { res.Light = lightJson != null ? JNode.Parse(lightJson) : null; } catch { res.Light = null; }
            res.SourceDark = srcDark;
            res.SourceLight = srcLight;
            log = sb.ToString();
            return res;
        }

        public static string SourceLabel(string src)
        {
            if (src == "exe") return "extraído do RobloxStudioBeta.exe";
            if (src == "cache") return "cache local";
            if (src == "fallback") return "modelo embutido (fallback)";
            return src ?? "?";
        }
    }
}
