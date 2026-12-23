using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace StudioChroma
{
    /// <summary>P/Invoke binding to the embedded libzstd.dll (x64) used to read/write compressed rbxm chunks.</summary>
    public static class ZstdNative
    {
        public const string ResourceName = "StudioChroma.Native.libzstd.dll";
        private const string DllFileName = "libzstd.dll";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr DecompressFn(IntPtr dst, UIntPtr dstCapacity, IntPtr src, UIntPtr srcSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr CompressFn(IntPtr dst, UIntPtr dstCapacity, IntPtr src, UIntPtr srcSize, int level);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr CompressBoundFn(UIntPtr srcSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate uint IsErrorFn(UIntPtr code);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr GetErrorNameFn(UIntPtr code);

        private static readonly object Sync = new object();
        private static bool _ready;
        private static IntPtr _module;
        private static DecompressFn _decompress;
        private static CompressFn _compress;
        private static CompressBoundFn _compressBound;
        private static IsErrorFn _isError;
        private static GetErrorNameFn _getErrorName;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string lpFileName);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        private static void EnsureInit()
        {
            if (_ready) return;
            lock (Sync)
            {
                if (_ready) return;
                string dllPath = ExtractDll();
                _module = LoadLibrary(dllPath);
                if (_module == IntPtr.Zero) throw new InvalidOperationException("Não foi possível carregar libzstd.dll (erro " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ").");
                _decompress = Bind<DecompressFn>("ZSTD_decompress");
                _compress = Bind<CompressFn>("ZSTD_compress");
                _compressBound = Bind<CompressBoundFn>("ZSTD_compressBound");
                _isError = Bind<IsErrorFn>("ZSTD_isError");
                _getErrorName = Bind<GetErrorNameFn>("ZSTD_getErrorName");
                _ready = true;
            }
        }

        private static T Bind<T>(string name) where T : class
        {
            IntPtr p = GetProcAddress(_module, name);
            if (p == IntPtr.Zero) throw new InvalidOperationException("Símbolo ausente em libzstd.dll: " + name);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        private static string ExtractDll()
        {
            AppPaths.EnsureDir(AppPaths.LocalDir);
            string path = Path.Combine(AppPaths.LocalDir, DllFileName);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (s == null) throw new InvalidOperationException("libzstd.dll não está embutido no StudioChroma.exe.");
                byte[] bytes = new byte[s.Length];
                int got = 0;
                while (got < bytes.Length)
                {
                    int r = s.Read(bytes, got, bytes.Length - got);
                    if (r <= 0) break;
                    got += r;
                }
                if (File.Exists(path))
                {
                    try
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.Length == bytes.Length && FilesEqual(File.ReadAllBytes(path), bytes)) return path;
                    }
                    catch { }
                }
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            return path;
        }

        private static bool FilesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static byte[] Decompress(byte[] src, int expectedLength)
        {
            EnsureInit();
            if (src == null) throw new ArgumentNullException("src");
            if (expectedLength <= 0) throw new InvalidOperationException("Tamanho descompactado inválido.");
            byte[] dst = new byte[expectedLength];
            GCHandle hSrc = GCHandle.Alloc(src, GCHandleType.Pinned);
            GCHandle hDst = GCHandle.Alloc(dst, GCHandleType.Pinned);
            try
            {
                UIntPtr code = _decompress(hDst.AddrOfPinnedObject(), (UIntPtr)(ulong)expectedLength, hSrc.AddrOfPinnedObject(), (UIntPtr)(ulong)src.Length);
                if (_isError(code) != 0) throw new InvalidOperationException("Falha ao descompactar chunk zstd: " + ErrorName(code));
                long n = (long)(ulong)code;
                if (n != expectedLength)
                {
                    byte[] trimmed = new byte[n];
                    Buffer.BlockCopy(dst, 0, trimmed, 0, (int)n);
                    return trimmed;
                }
                return dst;
            }
            finally
            {
                hSrc.Free();
                hDst.Free();
            }
        }

        public static byte[] Compress(byte[] src, int level)
        {
            EnsureInit();
            if (src == null) throw new ArgumentNullException("src");
            UIntPtr bound = _compressBound((UIntPtr)(ulong)src.Length);
            int capacity = (int)(ulong)bound;
            byte[] dst = new byte[capacity];
            GCHandle hSrc = GCHandle.Alloc(src, GCHandleType.Pinned);
            GCHandle hDst = GCHandle.Alloc(dst, GCHandleType.Pinned);
            try
            {
                UIntPtr code = _compress(hDst.AddrOfPinnedObject(), (UIntPtr)(ulong)capacity, hSrc.AddrOfPinnedObject(), (UIntPtr)(ulong)src.Length, level);
                if (_isError(code) != 0) throw new InvalidOperationException("Falha ao compactar chunk zstd: " + ErrorName(code));
                int n = (int)(ulong)code;
                if (n == dst.Length) return dst;
                byte[] trimmed = new byte[n];
                Buffer.BlockCopy(dst, 0, trimmed, 0, n);
                return trimmed;
            }
            finally
            {
                hSrc.Free();
                hDst.Free();
            }
        }

        private static string ErrorName(UIntPtr code)
        {
            try
            {
                IntPtr p = _getErrorName(code);
                if (p != IntPtr.Zero) return Marshal.PtrToStringAnsi(p) ?? "erro desconhecido";
            }
            catch { }
            return "erro desconhecido";
        }
    }

    /// <summary>Parses, patches and rebuilds the palette Color3 triplets inside Roblox rbxm plugin bundles.</summary>
    public static class PluginPalette
    {
        // Paths are relative to the Studio version directory. These modules own the UI
        // surfaces for the Ribbon, Toolbox, Terrain Editor, Asset Manager and notifications.
        public static readonly string[] TargetRelativePaths =
        {
            @"BuiltInStandalonePlugins\Optimized_Embedded_Signature\Ribbon.rbxm",
            @"BuiltInStandalonePlugins\Optimized_Embedded_Signature\ExplorerPlugin.rbxm",
            @"BuiltInStandalonePlugins\Optimized_Embedded_Signature\DeviceSimulatorToolbar.rbxm",
            @"BuiltInStandalonePlugins\Optimized_Embedded_Signature\AssetManager.rbxm",
            @"BuiltInStandalonePlugins\Optimized_Embedded_Signature\Notifications.rbxm",
            @"BuiltInPlugins\Optimized_Embedded_Signature\Toolbox.rbxm",
            @"BuiltInPlugins\Optimized_Embedded_Signature\TerrainEditor.rbxm",
            @"BuiltInPlugins\Optimized_Embedded_Signature\TerrainPaletteEditor.rbxm"
        };

        private sealed class Chunk
        {
            public string Name;
            public uint Cl;
            public uint Ul;
            public uint Res;
            public byte[] Raw;
            public byte[] Dec;
            public bool IsZstd;
            public bool Modified;
        }

        private sealed class RbxmFile
        {
            public byte[] Header;
            public List<Chunk> Chunks = new List<Chunk>();
        }

        private static RbxmFile ParseRbxm(byte[] b)
        {
            if (b == null || b.Length < 32) throw new InvalidDataException("Arquivo rbxm vazio ou truncado.");
            if (b[0] != (byte)'<' || b[1] != (byte)'r' || b[2] != (byte)'o' || b[3] != (byte)'b' || b[4] != (byte)'l' || b[5] != (byte)'o' || b[6] != (byte)'x' || b[7] != (byte)'!')
                throw new InvalidDataException("Assinatura rbxm inválida.");
            RbxmFile f = new RbxmFile();
            f.Header = new byte[32];
            Buffer.BlockCopy(b, 0, f.Header, 0, 32);
            int p = 32;
            while (p + 16 <= b.Length)
            {
                string name = Encoding.ASCII.GetString(b, p, 4);
                uint cl = ReadU32(b, p + 4);
                uint ul = ReadU32(b, p + 8);
                uint res = ReadU32(b, p + 12);
                long dataLen = cl == 0 ? (long)ul : (long)cl;
                if (dataLen < 0 || p + 16 + dataLen > b.Length) throw new InvalidDataException("Chunk rbxm truncado (" + name + ").");
                Chunk c = new Chunk();
                c.Name = name;
                c.Cl = cl;
                c.Ul = ul;
                c.Res = res;
                c.Raw = new byte[dataLen];
                Buffer.BlockCopy(b, p + 16, c.Raw, 0, (int)dataLen);
                if (cl > 0 && c.Raw.Length >= 4 && c.Raw[0] == 0x28 && c.Raw[1] == 0xB5 && c.Raw[2] == 0x2F && c.Raw[3] == 0xFD)
                {
                    c.IsZstd = true;
                }
                f.Chunks.Add(c);
                p += 16 + (int)dataLen;
            }
            if (p != b.Length) throw new InvalidDataException("Bytes extras no final do rbxm.");
            return f;
        }

        private static byte[] RebuildRbxm(RbxmFile f)
        {
            int total = f.Header.Length;
            for (int i = 0; i < f.Chunks.Count; i++) total += 16 + f.Chunks[i].Raw.Length;
            byte[] outBytes = new byte[total];
            Buffer.BlockCopy(f.Header, 0, outBytes, 0, 32);
            int p = 32;
            for (int i = 0; i < f.Chunks.Count; i++)
            {
                Chunk c = f.Chunks[i];
                WriteAscii(outBytes, p, c.Name);
                WriteU32(outBytes, p + 4, c.Cl == 0 ? 0u : (uint)c.Raw.Length);
                WriteU32(outBytes, p + 8, c.Ul);
                WriteU32(outBytes, p + 12, c.Res);
                Buffer.BlockCopy(c.Raw, 0, outBytes, p + 16, c.Raw.Length);
                p += 16 + c.Raw.Length;
            }
            return outBytes;
        }

        private static uint ReadU32(byte[] b, int off)
        {
            return (uint)(b[off] | (b[off + 1] << 8) | (b[off + 2] << 16) | (b[off + 3] << 24));
        }

        private static void WriteU32(byte[] b, int off, uint v)
        {
            b[off] = (byte)(v & 0xFF);
            b[off + 1] = (byte)((v >> 8) & 0xFF);
            b[off + 2] = (byte)((v >> 16) & 0xFF);
            b[off + 3] = (byte)((v >> 24) & 0xFF);
        }

        private static void WriteAscii(byte[] b, int off, string s)
        {
            for (int i = 0; i < 4; i++) b[off + i] = i < s.Length ? (byte)s[i] : (byte)0;
        }

        /// <summary>Patches Color3 RGB triplets in every compressed PROP chunk. Returns the rebuilt rbxm bytes.
        /// If the map is empty the original bytes are returned unchanged.</summary>
        public static byte[] PatchRbxm(byte[] original, Dictionary<string, string> map, out int patchedTriplets, out int totalTriplets)
        {
            patchedTriplets = 0;
            totalTriplets = 0;
            if (map == null || map.Count == 0) return original;

            Dictionary<int, int> rgbMap = new Dictionary<int, int>();
            foreach (KeyValuePair<string, string> kv in map)
            {
                int from, to;
                if (TryParseRgbKey(kv.Key, out from) && TryParseRgbKey(kv.Value, out to) && from != to) rgbMap[from] = to;
            }
            if (rgbMap.Count == 0) return original;

            RbxmFile f = ParseRbxm(original);
            for (int i = 0; i < f.Chunks.Count; i++)
            {
                Chunk c = f.Chunks[i];
                if (c.Name != "PROP" || !c.IsZstd) continue;
                if (c.Ul < 64) continue;
                byte[] dec = ZstdNative.Decompress(c.Raw, (int)c.Ul);
                // Patch named source-code background tokens before scanning Color3 data,
                // so the binary triplet matcher cannot touch the Luau string literals first.
                int sourcePatched = PatchSourceThemeColors(dec, map);

                int patched, total;
                PatchTriplets(dec, rgbMap, out patched, out total);
                patched += sourcePatched;
                total += sourcePatched;

                totalTriplets += total;
                if (patched > 0)
                {
                    c.Raw = ZstdNative.Compress(dec, 3);
                    c.Modified = true;
                    patchedTriplets += patched;
                }
            }
            if (patchedTriplets == 0) return original;
            return RebuildRbxm(f);
        }

        private static bool TryParseRgbKey(string hex6, out int rgb)
        {
            rgb = 0;
            if (hex6 == null || hex6.Length != 6) return false;
            int v;
            if (!int.TryParse(hex6, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            rgb = v & 0xFFFFFF;
            return true;
        }

        // PROP payloads begin with ClassId, string-length, UTF-8 property name, then type.
        private static string ReadPropertyName(byte[] data)
        {
            if (data == null || data.Length < 9) return null;
            uint length = ReadU32(data, 4);
            if (length == 0 || length > 1024 || 8L + length >= data.Length) return null;
            return Encoding.UTF8.GetString(data, 8, (int)length);
        }

        private static string MappedColor(Dictionary<string, string> map, string stockHex, string fallback)
        {
            string value;
            return map != null && map.TryGetValue(stockHex, out value) && !string.IsNullOrEmpty(value)
                ? value.ToUpperInvariant()
                : fallback;
        }

        private static int ReplaceAscii(byte[] data, string oldValue, string newValue)
        {
            if (data == null || string.IsNullOrEmpty(oldValue) || newValue == null || oldValue.Length != newValue.Length)
                return 0;
            byte[] oldBytes = Encoding.ASCII.GetBytes(oldValue);
            byte[] newBytes = Encoding.ASCII.GetBytes(newValue);
            int count = 0;
            for (int i = 0; i <= data.Length - oldBytes.Length; i++)
            {
                int j = 0;
                while (j < oldBytes.Length && data[i + j] == oldBytes[j]) j++;
                if (j != oldBytes.Length) continue;
                Buffer.BlockCopy(newBytes, 0, data, i, newBytes.Length);
                count++;
                i += oldBytes.Length - 1;
            }
            return count;
        }

        // Replaces a literal #RRGGBB associated with one exact compiled Toolbox
        // style token. The search stops before the next Toolbox_ token so unrelated
        // preview palettes, asset thumbnails and semantic warning colors are untouched.
        private static int ReplaceToolboxTokenColor(byte[] data, string tokenName, string stockHex, string newHex)
        {
            if (data == null || string.IsNullOrEmpty(tokenName) || stockHex == null || newHex == null ||
                stockHex.Length != 6 || newHex.Length != 6 || string.Equals(stockHex, newHex, StringComparison.OrdinalIgnoreCase))
                return 0;

            byte[] token = Encoding.ASCII.GetBytes(tokenName);
            byte[] oldValue = Encoding.ASCII.GetBytes("#" + stockHex.ToUpperInvariant());
            byte[] newValue = Encoding.ASCII.GetBytes("#" + newHex.ToUpperInvariant());
            byte[] nextToken = Encoding.ASCII.GetBytes("Toolbox_");
            int count = 0;

            for (int i = 0; i <= data.Length - token.Length; i++)
            {
                int j = 0;
                while (j < token.Length && data[i + j] == token[j]) j++;
                if (j != token.Length) continue;

                int start = i + token.Length;
                int end = Math.Min(data.Length, start + 160);
                for (int p = start; p <= end - oldValue.Length; p++)
                {
                    if (p > start && p <= data.Length - nextToken.Length)
                    {
                        int k = 0;
                        while (k < nextToken.Length && data[p + k] == nextToken[k]) k++;
                        if (k == nextToken.Length) break;
                    }

                    if (data[p] != oldValue[0]) continue;
                    j = 1;
                    while (j < oldValue.Length && data[p + j] == oldValue[j]) j++;
                    if (j != oldValue.Length) continue;

                    Buffer.BlockCopy(newValue, 0, data, p, newValue.Length);
                    count++;
                    p += oldValue.Length - 1;
                    break;
                }
                i += token.Length - 1;
            }
            return count;
        }

        // Tokens in Luau Source payloads are serialized as length-prefixed names.
        // Match named Toolbox roles rather than globally replacing generic gray values:
        // those generic colors also occur in asset thumbnails, makeup swatches and previews.
        private static int PatchSourceThemeColors(byte[] source, Dictionary<string, string> map)
        {
            if (source == null || map == null) return 0;

            string baseColor = MappedColor(map, "191A1F", "191A1F");
            string surfaceColor = MappedColor(map, "202227", "202227");
            string raisedColor = MappedColor(map, "353741", "353741");
            string selectedColor = MappedColor(map, "13235D", "13235D");

            int patched = PatchNamedSemanticSurfaces(source, map);

            // Modern Ribbon gradient and semantic background tokens.
            patched += ReplaceAscii(source, "#000000\rBlackGradient", "#" + baseColor + "\rBlackGradient");
            patched += ReplaceAscii(source, "#1F2024\x10Gray1000Gradient", "#" + surfaceColor + "\x10Gray1000Gradient");
            patched += ReplaceAscii(source, "#2E2E2E\x0EMainBackground", "#" + baseColor + "\x0EMainBackground");
            patched += ReplaceAscii(source, "#25262C\x17SemanticColorSurface200", "#" + surfaceColor + "\x17SemanticColorSurface200");
            patched += ReplaceAscii(source, "#1F2024\x0ASurface100", "#" + surfaceColor + "\x0ASurface100");
            patched += ReplaceAscii(source, "#474747\x13BlackTransparency88", "#" + raisedColor + "\x13BlackTransparency88");

            // Material-picker/Ribbon list row selection and hover surfaces.
            patched += ReplaceAscii(source,
                "#000000\x1ATableRowEmphasisBackground",
                "#" + selectedColor + "\x1ATableRowEmphasisBackground");
            patched += ReplaceAscii(source,
                "#BBC2D1\x17TableRowHoverBackground",
                "#" + raisedColor + "\x17TableRowHoverBackground");
            patched += ReplaceAscii(source,
                "#38393B\x1ASelectInputHoverBackground",
                "#" + raisedColor + "\x1ASelectInputHoverBackground");

            // Modern Toolbox style constants live in compiled Luau Source string tables.
            // Patch only named UI roles; do not globally recolor asset previews, avatar
            // thumbnail palettes, warning icons, or user-generated item thumbnail colors.
            string toolboxSurface = MappedColor(map, "202227", "202227");
            string toolboxSurfaceAlt = MappedColor(map, "272930", "272930");
            string toolboxCard = MappedColor(map, "353741", "353741");
            string toolboxRaised = MappedColor(map, "494D5A", "494D5A");
            string toolboxMutedText = MappedColor(map, "6A6F81", "6A6F81");
            string toolboxText = MappedColor(map, "BCBEC8", "BCBEC8");
            string toolboxAccent = MappedColor(map, "528BFF", "528BFF");
            string toolboxAccentStrong = MappedColor(map, "002299", "002299");
            string toolboxAccentProgress = MappedColor(map, "002DD6", "002DD6");

            patched += ReplaceToolboxTokenColor(source, "Toolbox_AssetOutlineBackground", "3B3B3B", toolboxCard);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_AssetOutlineBoarderColor", "121212", baseColor);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_CreatorLabelThumbnailBackgroundColor", "D9D9D9", toolboxCard);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ItemRowBackgroundColorEven", "222222", toolboxSurface);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ItemRowBackgroundColorOdd", "2C2C2C", toolboxSurfaceAlt);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ItemRowBorderColor", "024897", toolboxAccentStrong);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ItemRowHeaderTextColor", "989898", toolboxMutedText);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ItemRowTitleTextColor", "52ADF4", toolboxAccent);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_AudioPlayerBackgroundColor", "171717", toolboxSurface);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_AudioPlayerProgressBarColor", "0077D6", toolboxAccentProgress);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_AudioPlayerIndicatorColor", "555555", toolboxRaised);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_FontTileBackgroundColor", "292929", toolboxSurfaceAlt);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_NavigationLinkTextColorHover", "AAAAAA", toolboxText);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_SearchPillBackgroundColorHovered", "565656", toolboxRaised);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_RateTextColor", "BDBEBE", toolboxText);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_LowConfidencePercentageColor", "CCCCCC", toolboxMutedText);
            patched += ReplaceToolboxTokenColor(source, "Toolbox_ClearButtonColor", "0B5AAF", toolboxAccentStrong);

            return patched;
        }

        // Roblox occasionally adds new Ribbon/toolbar color tokens between Studio releases.
        // Decode only length-prefixed semantic token names; never recolor anonymous Color3
        // values here, so asset thumbnails, user images and viewport content remain untouched.
        private static int PatchNamedSemanticSurfaces(byte[] source, Dictionary<string, string> map)
        {
            if (source == null || map == null || map.Count == 0) return 0;
            string baseColor = MappedColor(map, "191A1F", "191A1F");
            string surfaceColor = MappedColor(map, "202227", "202227");
            string raisedColor = MappedColor(map, "353741", "353741");
            string selectedColor = MappedColor(map, "13235D", "13235D");
            string borderColor = MappedColor(map, "494D5A", "494D5A");
            int changed = 0;
            for (int i = 0; i + 10 < source.Length; i++)
            {
                if (source[i] != (byte)'#') continue;
                int rgb = 0;
                bool validHex = true;
                for (int h = 1; h <= 6; h++)
                {
                    int v = HexNibble(source[i + h]);
                    if (v < 0) { validHex = false; break; }
                    rgb = (rgb << 4) | v;
                }
                if (!validHex) continue;
                int nameLength = source[i + 7];
                if (nameLength < 3 || nameLength > 64 || i + 8 + nameLength > source.Length) continue;
                bool validName = true;
                for (int n = 0; n < nameLength; n++)
                {
                    byte ch = source[i + 8 + n];
                    if (!((ch >= 65 && ch <= 90) || (ch >= 97 && ch <= 122) ||
                        (ch >= 48 && ch <= 57) || ch == 95))
                    { validName = false; break; }
                }
                if (!validName) continue;
                string name = Encoding.ASCII.GetString(source, i + 8, nameLength);
                if (name.IndexOf("Thumbnail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Preview", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Avatar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Image", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Success", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Danger", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                bool ribbonRole = name.IndexOf("Ribbon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Toolbar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Tab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Group", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Button", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Surface", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Gradient", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("TableRow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("SelectInput", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!ribbonRole) continue;

                string target = null;
                if (name.IndexOf("Selected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Pressed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Emphasis", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = selectedColor;
                else if (name.IndexOf("Hover", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = raisedColor;
                else if (name.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = borderColor;
                else if (name.IndexOf("MainBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("RibbonBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("ToolbarBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("BlackGradient", StringComparison.OrdinalIgnoreCase) >= 0)
                    target = baseColor;
                else
                    target = surfaceColor;

                int targetRgb;
                if (target == null || target.Length != 6 ||
                    !int.TryParse(target, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out targetRgb) ||
                    targetRgb == rgb) continue;
                string hex = targetRgb.ToString("X6", CultureInfo.InvariantCulture);
                byte[] replacement = Encoding.ASCII.GetBytes(hex);
                Buffer.BlockCopy(replacement, 0, source, i + 1, 6);
                changed++;
                i += 7 + nameLength;
            }
            return changed;
        }

        private static int HexNibble(byte value)
        {
            if (value >= 48 && value <= 57) return value - 48;
            if (value >= 65 && value <= 70) return value - 55;
            if (value >= 97 && value <= 102) return value - 87;
            return -1;
        }

        private static void PatchTriplets(byte[] c, Dictionary<int, int> map, out int patched, out int total)
        {
            patched = 0;
            total = 0;
            int limit = c.Length - 16;
            for (int off = 0; off <= limit; off++)
            {
                if (c[off] != 0x04) continue;
                int r = c[off + 1];
                if (r < 1 || r > 251) continue;
                if (c[off + 4] != 0x04 || c[off + 5] != r + 1) continue;
                if (c[off + 8] != 0x04 || c[off + 9] != r + 2) continue;
                if (c[off + 12] != 0x15 || c[off + 13] != r - 1 || c[off + 14] != 0x04 || c[off + 15] != 0x02) continue;
                int R = c[off + 2] | (c[off + 3] << 8);
                int G = c[off + 6] | (c[off + 7] << 8);
                int B = c[off + 10] | (c[off + 11] << 8);
                if (R > 255 || G > 255 || B > 255) continue;
                total++;
                int key = (R << 16) | (G << 8) | B;
                int nk;
                if (!map.TryGetValue(key, out nk) || nk == key) continue;
                c[off + 2] = (byte)(nk >> 16);
                c[off + 3] = 0;
                c[off + 6] = (byte)(nk >> 8);
                c[off + 7] = 0;
                c[off + 10] = (byte)(nk & 0xFF);
                c[off + 11] = 0;
                patched++;
            }
        }

        // RbxDesignFoundations 6.4.0 ships its own semantic palette (Catppuccin-based
        // dark tokens and a separate light palette). These stock RGB values do not overlap
        // the older Qt/plugin palette keys used by Presets.BuildMap, so translate the
        // Foundation stock colors through the equivalent semantic keys before patching.
        private static void AddFoundationAlias(Dictionary<string, string> map, string foundationHex, string presetStockHex)
        {
            if (map == null || map.Count == 0) return;
            string target;
            if (map.TryGetValue(presetStockHex, out target) &&
                !string.IsNullOrEmpty(target) && target.Length == 6)
                map[foundationHex] = target;
        }

        private static void AddFoundationCurrentPaletteAliases(Dictionary<string, string> map, bool forLight)
        {
            if (map == null || map.Count == 0) return;

            if (!forLight)
            {
                // Foundation dark neutral ramp -> the selected preset's neutral roles.
                AddFoundationAlias(map, "181825", "191A1F"); // base surface
                AddFoundationAlias(map, "1E1E2E", "202227"); // main surface
                AddFoundationAlias(map, "313244", "272930"); // raised surface
                AddFoundationAlias(map, "A6ADC8", "BCBEC8"); // secondary text
                AddFoundationAlias(map, "B1B9D4", "BCBEC8"); // secondary text
                AddFoundationAlias(map, "CDD6F4", "F7F7F8"); // primary text

                // Foundation dark accent / status colors -> selected preset semantic colors.
                AddFoundationAlias(map, "CBA6F7", "335FFF"); // emphasis / accent
                AddFoundationAlias(map, "D4B6F8", "528BFF"); // softened accent
                AddFoundationAlias(map, "F5EDFD", "EBF1FF"); // translucent hover/shift carrier
                AddFoundationAlias(map, "F9F4FE", "CCDDFF"); // lighter hover carrier
                AddFoundationAlias(map, "F38BA8", "E75750"); // alert
                AddFoundationAlias(map, "F04433", "E75750"); // alert foreground
                AddFoundationAlias(map, "A6E3A1", "8EE9B6"); // success
                AddFoundationAlias(map, "F9E2AF", "F2BA2A"); // warning

                // Current Roblox Studio RbxDesignFoundations 6.4.0 palette.
                // 6.4.0 replaced the earlier Mocha-like tokens with a Dracula-derived
                // dark palette. Map its real RGB values to the same semantic roles.
                AddFoundationAlias(map, "21222C", "191A1F"); // base surface
                AddFoundationAlias(map, "282A36", "202227"); // main surface
                AddFoundationAlias(map, "2F3140", "272930"); // raised surface
                AddFoundationAlias(map, "C9CDE2", "BCBEC8"); // secondary text
                AddFoundationAlias(map, "BD93F9", "335FFF"); // emphasis / accent
                AddFoundationAlias(map, "C9A6FA", "528BFF"); // softened accent
                AddFoundationAlias(map, "F7F2FE", "D0D9FB"); // translucent hover surface
                AddFoundationAlias(map, "EDE1FD", "8FB4FF"); // soft-emphasis foreground
                AddFoundationAlias(map, "FF5555", "E75750"); // alert
                AddFoundationAlias(map, "F1FA8C", "8EE9B6"); // success
            }
            else
            {
                // Foundation light neutral ramp -> the selected light preset.
                AddFoundationAlias(map, "EFF1F5", "FFFFFF"); // main surface
                AddFoundationAlias(map, "E6E9EF", "F7F7F8"); // secondary surface
                AddFoundationAlias(map, "4C4F69", "000000"); // primary text
                AddFoundationAlias(map, "5C5F77", "494D5A"); // secondary text
                AddFoundationAlias(map, "6C6F85", "6A6F81"); // muted text
                AddFoundationAlias(map, "202227", "000000"); // foreground
                AddFoundationAlias(map, "1B254B", "335FFF"); // subtle accent carrier

                // Foundation light accent / status colors -> selected preset semantic colors.
                AddFoundationAlias(map, "00145C", "002299"); // dark accent shade
                AddFoundationAlias(map, "0A0A0E", "002DD6"); // dark accent shade
                AddFoundationAlias(map, "1446FF", "335FFF"); // accent
                AddFoundationAlias(map, "8839EF", "335FFF"); // default emphasis
                AddFoundationAlias(map, "D20F39", "E75750"); // alert
                AddFoundationAlias(map, "D91C15", "E75750"); // alert foreground
                AddFoundationAlias(map, "40A02B", "8EE9B6"); // success
                AddFoundationAlias(map, "DF8E1D", "F2BA2A"); // warning
            }
        }

        /// <summary>
        /// Patches Foundation semantic color tokens in RbxDesignFoundations/Default/Colors.lua.
        /// The stock source contains separate createDark() and createLight() token factories;
        /// only Color3.fromRGB literals inside those factories are remapped.
        /// </summary>
        public static byte[] PatchFoundationColors(byte[] original, ThemeSettings darkSettings, ThemeSettings lightSettings,
            out int patchedColors, out int totalColors)
        {
            patchedColors = 0;
            totalColors = 0;
            if (original == null) throw new ArgumentNullException("original");

            Dictionary<string, string> darkMap = BuildMap(darkSettings, false);
            Dictionary<string, string> lightMap = BuildMap(lightSettings, true);
            // Map the RGB values used by RbxDesignFoundations 6.4.0 to the selected preset.
            AddFoundationCurrentPaletteAliases(darkMap, false);
            AddFoundationCurrentPaletteAliases(lightMap, true);
            if ((darkMap == null || darkMap.Count == 0) && (lightMap == null || lightMap.Count == 0))
                return original;

            string source = Encoding.UTF8.GetString(original);
            int lightStart = source.IndexOf("local function createLight()", StringComparison.Ordinal);
            int darkStart = source.IndexOf("local function createDark()", StringComparison.Ordinal);
            if (darkStart < 0 || lightStart <= darkStart)
                throw new InvalidDataException("RbxDesignFoundations Colors.lua não contém as fábricas createDark/createLight esperadas.");

            int patchedCount = 0;
            int totalCount = 0;
            Regex colorCall = new Regex(
                @"Color3\.fromRGB\(\s*(?<r>\d+)\s*,\s*(?<g>\d+)\s*,\s*(?<b>\d+)\s*\)",
                RegexOptions.CultureInvariant);

            string patched = colorCall.Replace(source, delegate(Match match)
            {
                bool forLight = match.Index >= lightStart;
                Dictionary<string, string> map = forLight ? lightMap : darkMap;
                if (map == null || map.Count == 0) return match.Value;

                int red, green, blue;
                if (!int.TryParse(match.Groups["r"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out red) ||
                    !int.TryParse(match.Groups["g"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out green) ||
                    !int.TryParse(match.Groups["b"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out blue) ||
                    red < 0 || red > 255 || green < 0 || green > 255 || blue < 0 || blue > 255)
                    return match.Value;

                totalCount++;
                string stock = red.ToString("X2", CultureInfo.InvariantCulture) +
                    green.ToString("X2", CultureInfo.InvariantCulture) +
                    blue.ToString("X2", CultureInfo.InvariantCulture);
                string target;
                if (!map.TryGetValue(stock, out target) || string.IsNullOrEmpty(target)) return match.Value;
                if (target.Length != 6) return match.Value;

                int mapped;
                if (!int.TryParse(target, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out mapped)) return match.Value;
                int nr = (mapped >> 16) & 0xFF;
                int ng = (mapped >> 8) & 0xFF;
                int nb = mapped & 0xFF;
                if (nr == red && ng == green && nb == blue) return match.Value;

                patchedCount++;
                return "Color3.fromRGB(" +
                    nr.ToString(CultureInfo.InvariantCulture) + ", " +
                    ng.ToString(CultureInfo.InvariantCulture) + ", " +
                    nb.ToString(CultureInfo.InvariantCulture) + ")";
            });

            totalColors = totalCount;
            patchedColors = patchedCount;
            if (patchedCount == 0) return original;
            return new UTF8Encoding(false).GetBytes(patched);
        }

        /// <summary>Builds the stock-hex → new-hex map used for the dark Luau plugin palette.</summary>
        public static Dictionary<string, string> BuildMap(ThemeSettings darkSettings)
        {
            return BuildMap(darkSettings, false);
        }

        /// <summary>Builds a color map for the Foundation dark or light semantic palette.</summary>
        public static Dictionary<string, string> BuildMap(ThemeSettings settings, bool forLight)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (settings == null) return map;
            PalettePreset preset = Presets.Find(settings.Preset ?? Presets.DefaultIdFor(forLight), forLight);
            string accentOverride = settings.Accent;
            bool isStockDefault = string.IsNullOrEmpty(accentOverride) && preset.Id == Presets.DefaultIdFor(forLight);
            if (isStockDefault) return map; // preserve Roblox's Foundation colors for the stock preset

            Dictionary<string, string> baseMap = Presets.BuildMap(preset, forLight, accentOverride);
            foreach (KeyValuePair<string, string> kv in baseMap) map[kv.Key] = kv.Value;
            if (forLight) return map; // light presets already provide explicit neutral ramps

            // The dark plugin map adds legacy and semantic variants used by built-in plugins.
            string[] neutralStock = { "121215", "191A1F", "202227", "272930", "282931", "2E2E38", "353741", "494D5A", "6A6F81", "BCBEC8", "E6E7EA", "F7F7F8" };
            string[] n = (preset.Neutrals != null && preset.Neutrals.Length == 12) ? preset.Neutrals : neutralStock;
            string accentKey = accentOverride;
            if (string.IsNullOrEmpty(accentKey)) accentKey = preset.Accent;
            if (string.IsNullOrEmpty(accentKey)) accentKey = "335FFF";
            uint A = ColorUtil.FromRgbKey(accentKey);
            uint white = 0xFFFFFFFFu, black = 0xFF000000u;
            uint deep = ColorUtil.FromRgbKey(n[0]);

            // Stock 121215 is the plugin menu/device-strip background. Keep it on the Base
            // neutral (same role as the ribbon's stock 191A1F) instead of the near-black Deep,
            // so those bars visibly follow the selected preset like the Qt panels do.
            SetUnlessExtra(map, preset, "121215", n[1]);
            SetUnlessExtra(map, preset, "0A0A0E", n[2]);
            SetUnlessExtra(map, preset, "EEEFF1", ColorUtil.RgbKey(ColorUtil.Mix(ColorUtil.FromRgbKey(n[11]), ColorUtil.FromRgbKey(n[10]), 0.5)));
            SetUnlessExtra(map, preset, "D5D7DD", ColorUtil.RgbKey(ColorUtil.Mix(ColorUtil.FromRgbKey(n[10]), ColorUtil.FromRgbKey(n[9]), 0.45)));

            // Extra entries of the accent family that exist only in the plugin stylesheets.
            SetUnlessExtra(map, preset, "EBF1FF", ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.88)));
            SetUnlessExtra(map, preset, "CCDDFF", ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.72)));
            SetUnlessExtra(map, preset, "1446FF", ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.15)));
            SetUnlessExtra(map, preset, "0035F5", ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.22)));
            SetUnlessExtra(map, preset, "001B7A", ColorUtil.RgbKey(ColorUtil.Mix(A, deep, 0.55)));
            SetUnlessExtra(map, preset, "1B254B", ColorUtil.RgbKey(ColorUtil.Mix(A, deep, 0.68)));
            return map;
        }

        private static void SetUnlessExtra(Dictionary<string, string> map, PalettePreset preset, string stockHex, string newHex)
        {
            if (preset.Extra != null && preset.Extra.ContainsKey(stockHex)) return;
            map[stockHex] = newHex;
        }
    }
}
