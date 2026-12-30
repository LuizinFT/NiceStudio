using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using Microsoft.Win32;

namespace StudioChroma
{
    /// <summary>Estilos de letra oferecidos na aba Fontes.</summary>
    public static class FontStyles
    {
        public const string Regular = "Regular";
        public const string Bold = "Negrito";
        public const string Italic = "Itálico";
        public const string BoldItalic = "Negrito + Itálico";

        public static readonly string[] All = { Regular, Bold, Italic, BoldItalic };

        public static bool IsValid(string style)
        {
            for (int i = 0; i < All.Length; i++) if (All[i] == style) return true;
            return false;
        }

        public static FontStyle ToFontStyle(string style)
        {
            switch (style)
            {
                case Bold: return FontStyle.Bold;
                case Italic: return FontStyle.Italic;
                case BoldItalic: return FontStyle.Bold | FontStyle.Italic;
                default: return FontStyle.Regular;
            }
        }

        public static string Hint(string style)
        {
            switch (style)
            {
                case Bold: return "palavras em negrito";
                case Italic: return "palavras inclinadas";
                case BoldItalic: return "negrito e inclinado";
                default: return "palavras com traço normal";
            }
        }
    }

    public sealed class FontApplyResult
    {
        public bool Ok;
        public string Message;
    }

    /// <summary>Localiza fontes instaladas no Windows e aplica/restaura a fonte escolhida nos arquivos
    /// de fonte do Roblox Studio (StudioFonts, content\fonts) e nas preferências QFont (GlobalSettings_13.xml).
    /// Os arquivos originais são guardados em %LOCALAPPDATA%\StudioChroma\fonts-backup para restauração.</summary>
    public static class FontManager
    {
        private const string BackupFolder = "fonts-backup";
        private const string GlobalSettingsFile = "GlobalSettings_13.xml";
        private const string DefaultFamilyName = "Fonte default";

        // Valores originais das preferências QFont do Roblox Studio (CommandBar, editor e saída).
        // São usados como base quando o backup da versão atual não existe (por exemplo, após o
        // Studio atualizar) e garantem que "Restaurar fontes originais" sempre volte ao padrão.
        private static readonly Dictionary<string, string> StockQFonts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "CommandBarFont", "Fira Mono,10,-1,5,50,0,0,0,0,0" },
            { "Font", "Fira Mono,14,-1,5,50,0,0,0,0,0" },
            { "Output Font", "Fira Mono,10,-1,5,50,0,0,0,0,0" }
        };

        private static PrivateFontCollection _builderPreviewCollection;
        private static FontFamily _builderPreviewFamily;
        private static readonly Dictionary<string, Font> BuilderPreviewFonts = new Dictionary<string, Font>();

        public static bool IsDefaultFamily(string family)
        {
            return string.Equals((family ?? "").Trim(), DefaultFamilyName, StringComparison.OrdinalIgnoreCase);
        }

        private sealed class FontEntry
        {
            public string Family;
            public string StyleName;
            public bool Bold;
            public bool Italic;
            public string Path;
        }

        private static List<FontEntry> _entries;

        // Nomes de arquivo conhecidos (fallback quando o registro não descreve a família).
        private static readonly Dictionary<string, string[]> KnownFiles = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Times New Roman", new[] { "times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf" } },
            { "Arial", new[] { "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf" } },
            { "Arial Black", new[] { "ariblk.ttf", "ariblk.ttf", "ariblk.ttf", "ariblk.ttf" } },
            { "Courier New", new[] { "cour.ttf", "courbd.ttf", "couri.ttf", "courbi.ttf" } },
            { "Georgia", new[] { "georgia.ttf", "georgiab.ttf", "georgiai.ttf", "georgiaz.ttf" } },
            { "Verdana", new[] { "verdana.ttf", "verdanab.ttf", "verdanai.ttf", "verdanaz.ttf" } },
            { "Tahoma", new[] { "tahoma.ttf", "tahomabd.ttf", "tahoma.ttf", "tahomabd.ttf" } },
            { "Consolas", new[] { "consola.ttf", "consolab.ttf", "consolai.ttf", "consolaz.ttf" } },
            { "Segoe UI", new[] { "segoeui.ttf", "segoeuib.ttf", "segoeuii.ttf", "segoeuiz.ttf" } },
            { "Comic Sans MS", new[] { "comic.ttf", "comicbd.ttf", "comici.ttf", "comicz.ttf" } },
            { "Trebuchet MS", new[] { "trebuc.ttf", "trebucbd.ttf", "trebucit.ttf", "trebucbi.ttf" } },
            { "Calibri", new[] { "calibri.ttf", "calibrib.ttf", "calibrii.ttf", "calibriz.ttf" } },
            { "Cambria", new[] { "cambria.ttc", "cambriab.ttf", "cambriai.ttf", "cambriaz.ttf" } },
            { "Lucida Console", new[] { "lucon.ttf", "lucon.ttf", "lucon.ttf", "lucon.ttf" } },
            { "Impact", new[] { "impact.ttf", "impact.ttf", "impact.ttf", "impact.ttf" } }
        };

        // ------------------------------------------------------------------ catálogo de fontes instaladas

        public static void RefreshInstalledFamilies() { _entries = null; }

        public static string InstallForCurrentUser(string sourceFile)
        {
            if (string.IsNullOrWhiteSpace(sourceFile) || !File.Exists(sourceFile)) throw new FileNotFoundException("Arquivo de fonte não encontrado.", sourceFile);
            string ext = Path.GetExtension(sourceFile).ToLowerInvariant();
            if (ext != ".ttf" && ext != ".otf" && ext != ".ttc") throw new InvalidDataException("Formato de fonte não suportado.");
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string destinationDir;
            if (Environment.OSVersion.Platform == PlatformID.Unix || Environment.OSVersion.Platform == PlatformID.MacOSX)
                destinationDir = Path.Combine(home, ".local", "share", "fonts", "NiceStudio");
            else
                destinationDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");
            Directory.CreateDirectory(destinationDir);
            string destination = Path.Combine(destinationDir, Path.GetFileName(sourceFile));
            File.Copy(sourceFile, destination, true);
            if (Environment.OSVersion.Platform == PlatformID.Unix || Environment.OSVersion.Platform == PlatformID.MacOSX)
            {
                try { using (Process p = Process.Start(new ProcessStartInfo("fc-cache", "-f \"" + destinationDir + "\"") { UseShellExecute = false, CreateNoWindow = true })) { if (p != null) p.WaitForExit(10000); } } catch { }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"))
                    key.SetValue(Path.GetFileNameWithoutExtension(destination) + " (TrueType)", destination, RegistryValueKind.String);
                try { SystemParametersInfoRefresh(); } catch { }
            }
            RefreshInstalledFamilies();
            return destination;
        }

        private static void SystemParametersInfoRefresh()
        {
            try { using (Process p = Process.Start(new ProcessStartInfo("rundll32.exe", "user32.dll,UpdatePerUserSystemParameters") { UseShellExecute = false, CreateNoWindow = true })) { if (p != null) p.WaitForExit(3000); } } catch { }
        }

        public static List<string> InstalledFamilies()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> list = new List<string>();
            try
            {
                using (InstalledFontCollection col = new InstalledFontCollection())
                {
                    foreach (FontFamily f in col.Families)
                    {
                        if (f == null) continue;
                        string name = f.Name;
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (seen.Add(name)) list.Add(name);
                    }
                }
            }
            catch { }
            try
            {
                foreach (FontEntry e in Entries())
                {
                    if (!string.IsNullOrWhiteSpace(e.Family) && seen.Add(e.Family)) list.Add(e.Family);
                }
            }
            catch { }
            // A fonte nativa do Studio é distribuída junto com o próprio Roblox (Builder Sans).
            // Exibe um nome amigável no topo sem duplicar nem instalar a fonte no sistema.
            list.RemoveAll(delegate(string name) { return string.Equals(name, "Fonte default", StringComparison.OrdinalIgnoreCase); });
            list.Insert(0, "Fonte default");
            if (seen.Add("Times New Roman")) list.Add("Times New Roman");
            list.Sort(delegate(string a, string b)
            {
                if (string.Equals(a, "Fonte default", StringComparison.OrdinalIgnoreCase)) return -1;
                if (string.Equals(b, "Fonte default", StringComparison.OrdinalIgnoreCase)) return 1;
                return string.Compare(a, b, CultureInfo.CurrentCulture, CompareOptions.IgnoreCase);
            });
            return list;
        }

        private static string StripFontType(string valueName)
        {
            return Regex.Replace(valueName ?? "", @"\s*\((TrueType|OpenType|All res|VGA res|Plotter|Vector|Bitmap)\)\s*$", "", RegexOptions.IgnoreCase).Trim();
        }

        private static void SplitStyle(string baseName, out string family, out string style)
        {
            family = (baseName ?? "").Trim();
            style = "";
            string[] suffixes =
            {
                " Bold Italic", " BoldItalic", " Bold Oblique", " BoldOblique",
                " Bold", " Italic", " Oblique", " Regular",
                " Semibold Italic", " SemiBold Italic", " Semibold", " SemiBold",
                " Light Italic", " Light", " Medium Italic", " Medium",
                " ExtraBold Italic", " ExtraBold", " Extra Bold Italic", " Extra Bold",
                " Black Italic", " Black", " Thin Italic", " Thin",
                " Condensed Bold Italic", " Condensed Bold", " Condensed Italic", " Condensed"
            };
            string lower = family.ToLowerInvariant();
            foreach (string suf in suffixes)
            {
                if (lower.EndsWith(suf.ToLowerInvariant(), StringComparison.Ordinal))
                {
                    style = suf.Trim();
                    family = family.Substring(0, family.Length - suf.Length).Trim();
                    break;
                }
            }
            // A lista de sufixos já está em ordem de prioridade ("Bold Italic" antes de "Bold" e "Italic").
        }

        private static bool IsBoldStyle(string style)
        {
            if (string.IsNullOrEmpty(style)) return false;
            return style.IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0
                || style.IndexOf("Negrito", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsItalicStyle(string style)
        {
            if (string.IsNullOrEmpty(style)) return false;
            return style.IndexOf("Italic", StringComparison.OrdinalIgnoreCase) >= 0
                || style.IndexOf("Oblique", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsExactStyle(string style)
        {
            string s = (style ?? "").Trim();
            return s.Length == 0
                || string.Equals(s, "Regular", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "Bold", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "Italic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "Bold Italic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "BoldItalic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "Bold Oblique", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveFontFile(string fileNameOrPath)
        {
            if (string.IsNullOrWhiteSpace(fileNameOrPath)) return null;
            try
            {
                string value = Environment.ExpandEnvironmentVariables(fileNameOrPath.Trim().Trim('"'));
                if (Path.IsPathRooted(value))
                    return File.Exists(value) ? value : null;
                string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string[] roots =
                {
                    Path.Combine(windir, "Fonts"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")
                };
                foreach (string root in roots)
                {
                    string candidate = Path.Combine(root, value);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch { }
            return null;
        }

        private static void ReadFontRegistry(RegistryKey root, List<FontEntry> entries, HashSet<string> seenPaths)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"))
                {
                    if (key == null) return;
                    foreach (string valueName in key.GetValueNames())
                    {
                        string file = key.GetValue(valueName) as string;
                        string full = ResolveFontFile(file);
                        if (full == null) continue;
                        string baseName = StripFontType(valueName);
                        if (baseName.Length == 0) continue;
                        string family, style;
                        SplitStyle(baseName, out family, out style);
                        if (family.Length == 0) continue;
                        FontEntry e = new FontEntry();
                        e.Family = family;
                        e.StyleName = style;
                        e.Bold = IsBoldStyle(style);
                        e.Italic = IsItalicStyle(style);
                        e.Path = full;
                        entries.Add(e);
                        seenPaths.Add(full + "|" + family.ToLowerInvariant());
                    }
                }
            }
            catch { }
        }

        private static List<FontEntry> Entries()
        {
            if (_entries != null) return _entries;
            List<FontEntry> entries = new List<FontEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ReadFontRegistry(Registry.LocalMachine, entries, seen);
            ReadFontRegistry(Registry.CurrentUser, entries, seen);
            _entries = entries;
            return entries;
        }

        private static string FindKnownFile(string family, int styleSlot)
        {
            string[] files;
            if (!KnownFiles.TryGetValue(family ?? "", out files) || files == null) return null;
            string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string[] roots =
            {
                Path.Combine(windir, "Fonts"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")
            };
            foreach (string root in roots)
            {
                string candidate = Path.Combine(root, files[Math.Max(0, Math.Min(3, styleSlot))]);
                if (File.Exists(candidate)) return candidate;
            }
            // Alguns arquivos "bi" não existem: tenta Bold, Italic e Regular.
            int[] fallback = styleSlot == 3 ? new[] { 1, 2, 0 } : (styleSlot == 2 ? new[] { 0 } : (styleSlot == 1 ? new[] { 0 } : new int[0]));
            foreach (int slot in fallback)
            {
                foreach (string root in roots)
                {
                    string candidate = Path.Combine(root, files[slot]);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return null;
        }

        /// <summary>Retorna o arquivo da fonte (ttf/otf/ttc) para a família e estilo pedidos, ou null.</summary>
        public static string ResolveFontFile(string family, string style)
        {
            family = (family ?? "").Trim();
            if (family.Length == 0) return null;
            if (IsDefaultFamily(family))
            {
                StudioInfo defaultStudio = StudioLocator.Find();
                if (defaultStudio != null)
                {
                    string defaultDir = Path.Combine(Path.GetDirectoryName(defaultStudio.ExePath), "StudioFonts");
                    string defaultFile = Path.Combine(defaultDir, "BuilderSans-" + (FontStyles.IsValid(style) ? (style == FontStyles.Bold ? "Bold" : style == FontStyles.Italic ? "Italic" : style == FontStyles.BoldItalic ? "BoldItalic" : "Regular") : "Regular") + ".otf");
                    if (File.Exists(defaultFile)) return defaultFile;
                    string fallbackDefault = Path.Combine(defaultDir, "BuilderSans-Regular.otf");
                    if (File.Exists(fallbackDefault)) return fallbackDefault;
                }
                return null;
            }
            string st = FontStyles.IsValid(style) ? style : FontStyles.Regular;
            bool wantBold = st == FontStyles.Bold || st == FontStyles.BoldItalic;
            bool wantItalic = st == FontStyles.Italic || st == FontStyles.BoldItalic;
            bool wantRegular = !wantBold && !wantItalic;

            int bestScore = int.MinValue;
            string best = null;
            List<FontEntry> entries = Entries();
            foreach (FontEntry e in entries)
            {
                if (!string.Equals(e.Family, family, StringComparison.OrdinalIgnoreCase)) continue;
                int score = 0;
                if (e.Bold == wantBold) score += 4; else score -= 2;
                if (e.Italic == wantItalic) score += 4; else score -= 2;
                if (wantRegular && !e.Bold && !e.Italic) score += 2;
                if (IsExactStyle(e.StyleName)) score += 1;
                if (score > bestScore) { bestScore = score; best = e.Path; }
            }
            if (best != null && bestScore >= (wantRegular ? 6 : 7)) return best;

            int slot = st == FontStyles.BoldItalic ? 3 : (st == FontStyles.Bold ? 1 : (st == FontStyles.Italic ? 2 : 0));
            string known = FindKnownFile(family, slot);
            if (known != null) return known;
            if (best != null) return best;
            // Por último, procura qualquer arquivo com o nome da família na pasta de fontes.
            try
            {
                string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string fonts = Path.Combine(windir, "Fonts");
                string compact = Regex.Replace(family, @"\s+", "").ToLowerInvariant();
                if (Directory.Exists(fonts))
                {
                    foreach (string file in Directory.GetFiles(fonts))
                    {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext != ".ttf" && ext != ".otf" && ext != ".ttc") continue;
                        string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                        if (name.StartsWith(compact, StringComparison.Ordinal)) return file;
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>Cria a fonte usada na lista/prévia da aba Fontes. Para "Fonte default" carrega o
        /// Builder Sans real que acompanha o Roblox Studio, em vez de deixar o Windows substituí-lo.</summary>
        public static Font CreatePreviewFont(string family, string style, float px, FontStyle extra)
        {
            FontStyle fs = FontStyles.ToFontStyle(FontStyles.IsValid(style) ? style : FontStyles.Regular) | extra;
            if (!IsDefaultFamily(family)) return Ui.RawF(px, fs, family);
            try
            {
                EnsureBuilderPreviewFamily();
                if (_builderPreviewFamily != null)
                {
                    string key = px.ToString("0.##", CultureInfo.InvariantCulture) + "|" + ((int)fs).ToString(CultureInfo.InvariantCulture);
                    Font cached;
                    if (BuilderPreviewFonts.TryGetValue(key, out cached)) return cached;
                    Font built = new Font(_builderPreviewFamily, px * 0.75f * Ui.Scale, fs, GraphicsUnit.Point);
                    BuilderPreviewFonts[key] = built;
                    return built;
                }
            }
            catch { }
            return Ui.RawF(px, fs, "Segoe UI");
        }

        private static void EnsureBuilderPreviewFamily()
        {
            if (_builderPreviewFamily != null || _builderPreviewCollection != null) return;
            StudioInfo studio = StudioLocator.Find();
            if (studio == null || string.IsNullOrEmpty(studio.ExePath)) return;
            string studioFonts = Path.Combine(Path.GetDirectoryName(studio.ExePath), "StudioFonts");
            if (!Directory.Exists(studioFonts)) return;
            PrivateFontCollection collection = new PrivateFontCollection();
            string[] names = { "BuilderSans-Regular.otf", "BuilderSans-Bold.otf", "BuilderSans-Italic.otf", "BuilderSans-BoldItalic.otf" };
            foreach (string name in names)
            {
                string file = Path.Combine(studioFonts, name);
                if (!File.Exists(file)) continue;
                try { collection.AddFontFile(file); } catch { }
            }
            if (collection.Families == null || collection.Families.Length == 0) { try { collection.Dispose(); } catch { } return; }
            FontFamily chosen = collection.Families[0];
            foreach (FontFamily ff in collection.Families)
                if (string.Equals(ff.Name, "Builder Sans", StringComparison.OrdinalIgnoreCase)) { chosen = ff; break; }
            _builderPreviewCollection = collection;
            _builderPreviewFamily = chosen;
        }

        // ------------------------------------------------------------------ aplicação / restauração

        private static readonly string[] TargetPrefixes = { "BuilderSans-", "BuilderMono-", "BuilderExtended-", "FiraMono-" };

        private sealed class TargetFile
        {
            public string Relative;   // relativo à pasta da versão (com '/')
            public string FullPath;
        }

        private static List<TargetFile> FindTargets(string versionDir)
        {
            List<TargetFile> list = new List<TargetFile>();
            string studioFonts = Path.Combine(versionDir, "StudioFonts");
            AddTargets(list, studioFonts, "StudioFonts");
            AddTargets(list, Path.Combine(versionDir, "content", "fonts"), "content/fonts");
            return list;
        }

        private static void AddTargets(List<TargetFile> list, string dir, string prefixRelative)
        {
            if (!Directory.Exists(dir)) return;
            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    string name = Path.GetFileName(file);
                    string ext = Path.GetExtension(name).ToLowerInvariant();
                    if (ext != ".otf" && ext != ".ttf") continue;
                    bool match = false;
                    foreach (string prefix in TargetPrefixes)
                        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { match = true; break; }
                    if (!match) continue;
                    TargetFile t = new TargetFile();
                    t.Relative = prefixRelative + "/" + name;
                    t.FullPath = file;
                    list.Add(t);
                }
            }
            catch { }
        }

        private static string BackupDirFor(StudioInfo studio)
        {
            return Path.Combine(BackupRootDir(), studio.VersionFolder ?? "unknown");
        }

        private static string BackupRootDir()
        {
            return Path.Combine(AppPaths.LocalDir, BackupFolder);
        }

        private static List<string> BackupDirectories(StudioInfo studio)
        {
            List<string> dirs = new List<string>();
            string current = BackupDirFor(studio);
            if (Directory.Exists(current)) dirs.Add(current);
            try
            {
                if (Directory.Exists(BackupRootDir()))
                {
                    DirectoryInfo[] infos = new DirectoryInfo(BackupRootDir()).GetDirectories();
                    Array.Sort(infos, delegate(DirectoryInfo a, DirectoryInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); });
                    foreach (DirectoryInfo di in infos)
                        if (!string.Equals(di.FullName, current, StringComparison.OrdinalIgnoreCase)) dirs.Add(di.FullName);
                }
            }
            catch { }
            return dirs;
        }

        private static bool TryFindBackupCopy(StudioInfo studio, string relative, out string backupFile)
        {
            backupFile = null;
            string rel = (relative ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            foreach (string dir in BackupDirectories(studio))
            {
                string candidate = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidate)) { backupFile = candidate; return true; }
            }
            return false;
        }

        private static Dictionary<string, string> ParseQFonts(string xml)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(xml)) return map;
            foreach (Match m in Regex.Matches(xml, "<QFont\\s+name=\"(?<name>[^\"]+)\">(?<value>[^<]*)</QFont>", RegexOptions.IgnoreCase))
            {
                string name = m.Groups["name"].Value;
                if (!map.ContainsKey(name)) map[name] = m.Groups["value"].Value;
            }
            return map;
        }

        private static bool LooksLikeStockQFonts(Dictionary<string, string> values)
        {
            if (values == null || values.Count == 0) return false;
            bool compared = false;
            foreach (KeyValuePair<string, string> kv in StockQFonts)
            {
                string value;
                if (!values.TryGetValue(kv.Key, out value)) continue;
                compared = true;
                if (!string.Equals(value, kv.Value, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return compared;
        }

        /// <summary>Valores QFont originais: usa o padrão conhecido do Studio e completa nomes
        /// desconhecidos com backups que ainda estejam no padrão.</summary>
        private static Dictionary<string, string> CollectQFontDefaults(StudioInfo studio)
        {
            Dictionary<string, string> defaults = new Dictionary<string, string>(StockQFonts, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in BackupDirectories(studio))
            {
                try
                {
                    string file = Path.Combine(dir, GlobalSettingsFile);
                    if (!File.Exists(file)) continue;
                    Dictionary<string, string> parsed = ParseQFonts(File.ReadAllText(file, Encoding.UTF8));
                    if (!LooksLikeStockQFonts(parsed)) continue;
                    foreach (KeyValuePair<string, string> kv in parsed)
                        if (!defaults.ContainsKey(kv.Key)) defaults[kv.Key] = kv.Value;
                }
                catch { }
            }
            return defaults;
        }

        private static bool RestoreQFonts(StudioInfo studio, out bool globalExists)
        {
            globalExists = false;
            string globalPath = GlobalSettingsPath();
            if (!File.Exists(globalPath)) return false;
            globalExists = true;
            Dictionary<string, string> defaults = CollectQFontDefaults(studio);
            string xml = File.ReadAllText(globalPath, Encoding.UTF8);
            string updated = Regex.Replace(xml, "(?<prefix><QFont\\s+name=\"(?<name>[^\"]+)\">)(?<value>[^<]*)(?<suffix></QFont>)",
                delegate(Match m)
                {
                    string value;
                    if (!defaults.TryGetValue(m.Groups["name"].Value, out value))
                    {
                        string current = m.Groups["value"].Value ?? "";
                        int comma = current.IndexOf(',');
                        value = "Fira Mono" + (comma >= 0 ? current.Substring(comma) : ",14,-1,5,50,0,0,0,0,0");
                    }
                    return m.Groups["prefix"].Value + value + m.Groups["suffix"].Value;
                }, RegexOptions.IgnoreCase);
            if (!string.Equals(updated, xml, StringComparison.Ordinal))
            {
                try { File.SetAttributes(globalPath, FileAttributes.Normal); } catch { }
                File.WriteAllText(globalPath, updated, new UTF8Encoding(false));
                return true;
            }
            return false;
        }

        private static bool HasCustomQFonts(StudioInfo studio)
        {
            try
            {
                string globalPath = GlobalSettingsPath();
                if (!File.Exists(globalPath)) return false;
                Dictionary<string, string> current = ParseQFonts(File.ReadAllText(globalPath, Encoding.UTF8));
                if (current.Count == 0) return false;
                Dictionary<string, string> defaults = CollectQFontDefaults(studio);
                foreach (KeyValuePair<string, string> kv in current)
                {
                    string expected;
                    if (defaults.TryGetValue(kv.Key, out expected) && !string.Equals(kv.Value, expected, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { }
            return false;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Copia o original para o destino somente quando o conteúdo é diferente.
        /// Retorna false se o caminho relativo tentar sair da pasta da versão.</summary>
        private static bool RestoreTargetFile(string versionDir, string sourceFile, string relative, out bool copied)
        {
            copied = false;
            string rel = (relative ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            string root = Path.GetFullPath(versionDir);
            string target = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            byte[] sourceBytes = File.ReadAllBytes(sourceFile);
            if (File.Exists(target))
            {
                try
                {
                    if (BytesEqual(File.ReadAllBytes(target), sourceBytes)) return true;
                }
                catch { }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            try { if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal); } catch { }
            File.WriteAllBytes(target, sourceBytes);
            copied = true;
            return true;
        }

        private static string GlobalSettingsPath()
        {
            return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox"), GlobalSettingsFile);
        }

        private static string BackupGlobalSettingsPath(StudioInfo studio)
        {
            return Path.Combine(BackupDirFor(studio), GlobalSettingsFile);
        }

        private static bool StudioOpen(StudioInfo studio)
        {
            try { return StudioLocator.IsRunning(); } catch { return false; }
        }

        /// <summary>Aplica a família/estilo escolhidos aos arquivos de fonte do Studio e aos QFont do GlobalSettings_13.xml.</summary>
        public static FontApplyResult Apply(StudioInfo studio, string family, string style, int scalePercent)
        {
            FontApplyResult r = new FontApplyResult();
            if (studio == null || string.IsNullOrEmpty(studio.ExePath) || !File.Exists(studio.ExePath))
            {
                r.Message = "Roblox Studio não foi encontrado.";
                return r;
            }
            if (StudioOpen(studio))
            {
                r.Message = "O Roblox Studio está aberto.\n\nFeche o Studio (salvando seus projetos) e clique em \"Aplicar fonte\" novamente.";
                return r;
            }
            family = (family ?? "").Trim();
            if (family.Length == 0)
            {
                r.Message = "Escolha uma fonte na lista.";
                return r;
            }
            if (IsDefaultFamily(family))
            {
                FontApplyResult restored = Restore(studio);
                if (restored.Ok)
                    restored.Message = "Fonte padrão do Roblox Studio aplicada.\n\n" + restored.Message +
                        "\n\nAbra o Roblox Studio para ver o resultado.";
                return restored;
            }
            style = FontStyles.IsValid(style) ? style : FontStyles.Regular;
            string fontFile = ResolveFontFile(family, style);
            if (fontFile == null || !File.Exists(fontFile))
            {
                r.Message = "Não encontrei o arquivo da fonte \"" + family + "\" (" + style + ") no Windows.\n\nEscolha outra fonte instalada ou verifique se ela está disponível para todos os usuários.";
                return r;
            }

            string versionDir = Path.GetDirectoryName(studio.ExePath);
            List<TargetFile> targets = FindTargets(versionDir);
            string globalPath = GlobalSettingsPath();
            bool hasGlobal = File.Exists(globalPath);
            if (targets.Count == 0 && !hasGlobal)
            {
                r.Message = "Nenhum arquivo de fonte do Roblox Studio foi encontrado nesta versão.";
                return r;
            }

            try
            {
                string backupDir = BackupDirFor(studio);
                Directory.CreateDirectory(backupDir);
                string manifestPath = Path.Combine(backupDir, "manifest.json");
                List<string> recorded = new List<string>();
                bool globalRecorded = false;
                if (File.Exists(manifestPath))
                {
                    try
                    {
                        JNode old = JNode.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                        if (old != null)
                        {
                            JNode files = old.Get("Files");
                            if (files != null && files.Kind == JKind.Array && files.Items != null)
                                foreach (JNode item in files.Items)
                                    if (item != null && item.Kind == JKind.String && !string.IsNullOrEmpty(item.Str)) recorded.Add(item.Str);
                            JNode gs = old.Get("GlobalSettings");
                            globalRecorded = gs != null && gs.Kind == JKind.Bool && gs.BoolValue;
                        }
                    }
                    catch { }
                }

                byte[] fontBytes = File.ReadAllBytes(fontFile);
                int replaced = 0;
                foreach (TargetFile t in targets)
                {
                    string backupFile = Path.Combine(backupDir, t.Relative.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(backupFile))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(backupFile));
                        // Se o Studio atualizou de versão, aproveita o original íntegro guardado
                        // para outra versão antes de copiar o arquivo atual.
                        string pristine;
                        if (TryFindBackupCopy(studio, t.Relative, out pristine))
                            File.Copy(pristine, backupFile, true);
                        else
                            File.Copy(t.FullPath, backupFile, true);
                    }
                    if (!recorded.Contains(t.Relative)) recorded.Add(t.Relative);
                    try
                    {
                        File.SetAttributes(t.FullPath, FileAttributes.Normal);
                    }
                    catch { }
                    File.WriteAllBytes(t.FullPath, fontBytes);
                    replaced++;
                }

                // Preferências de fonte do Qt (barra de comandos, saída, interface).
                bool globalChanged = false;
                if (hasGlobal)
                {
                    string backupGlobal = BackupGlobalSettingsPath(studio);
                    if (!File.Exists(backupGlobal))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(backupGlobal));
                        File.Copy(globalPath, backupGlobal, true);
                    }
                    globalRecorded = true;
                    string xml = File.ReadAllText(globalPath, Encoding.UTF8);
                    Dictionary<string, string> qFontDefaults = CollectQFontDefaults(studio);
                    string updated = Regex.Replace(xml, "(<QFont\\s+name=\"[^\"]+\">)([^<]*)(</QFont>)",
                        delegate(Match m)
                        {
                            string value = m.Groups[2].Value;
                            int comma = value.IndexOf(',');
                            string rest = comma >= 0 ? value.Substring(comma) : "";
                            string oldFamily = comma >= 0 ? value.Substring(0, comma) : value;
                            if (string.Equals(oldFamily, family, StringComparison.Ordinal)) return m.Value;
                            return m.Groups[1].Value + family + rest + m.Groups[3].Value;
                        }, RegexOptions.IgnoreCase);
                    int scale = Math.Max(75, Math.Min(150, scalePercent));
                    updated = Regex.Replace(updated, "(<QFont\\s+name=\"[^\"]+\">[^,]*,)([0-9]+)(,)", delegate(Match m)
                    {
                        int pointSize;
                        if (!int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out pointSize) || pointSize <= 0) return m.Value;
                        // Escala sempre a partir do tamanho original, sem acumular.
                        string name = Regex.Match(m.Groups[1].Value, "name=\"([^\"]+)\"").Groups[1].Value;
                        string originalValue;
                        if (qFontDefaults.TryGetValue(name, out originalValue))
                        {
                            Match original = Regex.Match(originalValue, "^[^,]*,([0-9]+),");
                            int size;
                            if (original.Success && int.TryParse(original.Groups[1].Value, out size) && size > 0) pointSize = size;
                        }
                        int scaled = Math.Max(8, Math.Min(48, (int)Math.Round(pointSize * scale / 100.0)));
                        return m.Groups[1].Value + scaled.ToString(CultureInfo.InvariantCulture) + m.Groups[3].Value;
                    }, RegexOptions.IgnoreCase);
                    if (!string.Equals(updated, xml, StringComparison.Ordinal))
                    {
                        File.WriteAllText(globalPath, updated, new UTF8Encoding(false));
                        globalChanged = true;
                    }
                }
                if (!globalChanged && globalRecorded && !hasGlobal) globalRecorded = false;

                JNode manifest = JNode.NewObject();
                manifest.Set("Format", JNode.String("NiceStudioFonts/1"));
                manifest.Set("Family", JNode.String(family));
                manifest.Set("Style", JNode.String(style));
                manifest.Set("SourceFile", JNode.String(Path.GetFileName(fontFile)));
                manifest.Set("GlobalSettings", JNode.Bool(globalRecorded));
                JNode filesArr = JNode.NewArray();
                foreach (string rel in recorded) filesArr.Items.Add(JNode.String(rel));
                manifest.Set("Files", filesArr);
                manifest.Set("AppliedUtc", JNode.String(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)));
                AppPaths.AtomicWriteAllText(manifestPath, manifest.ToJson());

                r.Ok = true;
                r.Message = "Fonte \"" + family + "\" (" + style + ") aplicada ao Roblox Studio" +
                    (replaced > 0 ? " — " + replaced + " arquivo(s) de fonte substituído(s)." : ".") +
                    (globalRecorded ? "\nPreferências de fonte (QFont) atualizadas." : "") +
                    "\n\nOriginais guardados em: " + backupDir +
                    "\nAbra o Roblox Studio para ver o resultado. Use \"Restaurar fontes originais\" para voltar ao padrão.";
            }
            catch (Exception ex)
            {
                r.Message = "Não foi possível aplicar a fonte: " + ex.Message;
            }
            return r;
        }

        /// <summary>Restaura os arquivos de fonte originais e devolve os QFont ao padrão do
        /// Roblox Studio. Funciona mesmo após uma atualização do Studio ou sem manifesto para a
        /// versão atual, aproveitando os originais íntegros guardados em qualquer backup.</summary>
        public static FontApplyResult Restore(StudioInfo studio)
        {
            FontApplyResult r = new FontApplyResult();
            if (studio == null || string.IsNullOrEmpty(studio.ExePath) || !File.Exists(studio.ExePath))
            {
                r.Message = "Roblox Studio não foi encontrado.";
                return r;
            }
            if (StudioOpen(studio))
            {
                r.Message = "O Roblox Studio está aberto.\n\nFeche o Studio e tente restaurar as fontes novamente.";
                return r;
            }
            string versionDir = Path.GetDirectoryName(studio.ExePath);
            string backupDir = BackupDirFor(studio);
            string manifestPath = Path.Combine(backupDir, "manifest.json");
            try
            {
                HashSet<string> rels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (TargetFile t in FindTargets(versionDir)) rels.Add(t.Relative);

                if (File.Exists(manifestPath))
                {
                    JNode manifest = JNode.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                    JNode files = manifest != null ? manifest.Get("Files") : null;
                    if (files != null && files.Kind == JKind.Array && files.Items != null)
                    {
                        foreach (JNode item in files.Items)
                            if (item != null && item.Kind == JKind.String && !string.IsNullOrEmpty(item.Str))
                                rels.Add(item.Str.Replace('\\', '/').TrimStart('/'));
                    }
                }
                if (Directory.Exists(backupDir))
                {
                    try
                    {
                        foreach (string file in Directory.GetFiles(backupDir, "*", SearchOption.AllDirectories))
                        {
                            string ext = Path.GetExtension(file).ToLowerInvariant();
                            if (ext != ".otf" && ext != ".ttf") continue;
                            string rel = file.Substring(backupDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
                            if (rel.StartsWith("StudioFonts/", StringComparison.OrdinalIgnoreCase) ||
                                rel.StartsWith("content/fonts/", StringComparison.OrdinalIgnoreCase))
                                rels.Add(rel);
                        }
                    }
                    catch { }
                }

                int restored = 0, verified = 0, missing = 0;
                foreach (string relative in rels)
                {
                    string rel = relative.Replace('\\', '/').TrimStart('/');
                    string source;
                    if (!TryFindBackupCopy(studio, rel, out source))
                    {
                        // Arquivos novos do Studio que nunca foram substituídos não têm backup;
                        // só avisa quando o próprio manifesto atual apontava para um original sumido.
                        if (File.Exists(manifestPath)) missing++;
                        continue;
                    }
                    bool copied;
                    if (!RestoreTargetFile(versionDir, source, rel, out copied)) continue;
                    if (copied) restored++; else verified++;
                }

                bool globalExists;
                bool qFontsChanged = RestoreQFonts(studio, out globalExists);
                try { if (Directory.Exists(backupDir)) Directory.Delete(backupDir, true); } catch { }

                StringBuilder message = new StringBuilder();
                message.Append("Fontes padrão do Roblox Studio restauradas.");
                if (restored > 0) message.Append("\nArquivos de fonte originais recuperados: " + restored + ".");
                else if (verified > 0) message.Append("\nArquivos de fonte verificados: " + verified + " (já estavam no padrão).");
                else message.Append("\nNenhum arquivo de fonte precisou ser substituído.");
                if (!globalExists) message.Append("\nGlobalSettings_13.xml não encontrado; as preferências de fonte não foram alteradas.");
                else if (qFontsChanged) message.Append("\nPreferências de fonte (QFont) restauradas para Fira Mono.");
                else message.Append("\nPreferências de fonte (QFont) já estavam no padrão.");
                if (missing > 0) message.Append("\nAtenção: " + missing + " arquivo(s) do backup atual não foram encontrados; os demais originais foram restaurados.");
                r.Ok = true;
                r.Message = message.ToString();
            }
            catch (Exception ex)
            {
                r.Message = "Não foi possível restaurar as fontes originais: " + ex.Message;
            }
            return r;
        }

        /// <summary>Descreve se há uma fonte personalizada aplicada (manifesto atual ou QFont fora do padrão).</summary>
        public static string DescribeApplied(StudioInfo studio)
        {
            try
            {
                if (studio == null) return "";
                string manifestPath = Path.Combine(BackupDirFor(studio), "manifest.json");
                if (File.Exists(manifestPath))
                {
                    JNode m = JNode.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                    if (m != null)
                    {
                        JNode f = m.Get("Family"); JNode s = m.Get("Style");
                        if (f != null && f.Kind == JKind.String && !string.IsNullOrWhiteSpace(f.Str))
                            return "Fonte aplicada no Studio: " + f.Str + (s != null && s.Kind == JKind.String ? " (" + s.Str + ")" : "");
                    }
                }
                if (HasCustomQFonts(studio)) return "Preferências de fonte personalizadas detectadas no Studio";
            }
            catch { }
            return "";
        }
    }
}
