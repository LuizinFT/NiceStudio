using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace StudioChroma
{
    public sealed class PluginPatchState
    {
        public string RelativePath;
        public string OriginalSha256;
        public string PatchedSha256;
    }

    public sealed class AppliedState
    {
        public string ExePath;
        public string VersionFolder;
        public long ExeSize;
        public string Sha256Original;
        public string Sha256Patched;
        public long[] Offsets;
        public string OriginalBytesHex;
        public string PatchedBytesHex;
        public string AppliedUtc;
        public long SigOffset;         // 0 = no signature-check bypass patch
        public string SigOriginalHex;
        public string SigPatchedHex;
        public List<PluginPatchState> Plugins = new List<PluginPatchState>();
    }

    public enum PatchStatus { NotApplied, Applied, StudioUpdated, PatchedUnknown, Inconsistent }

    public sealed class PatchStatusInfo
    {
        public PatchStatus Status;
        public string Headline;
        public string Detail;
        public AppliedState State;
    }

    public sealed class ExeScan
    {
        public List<long> Unpatched = new List<long>();
        public List<long> Patched = new List<long>();
        public bool UnpatchedLooksComplete;  // exactly 2: one Light + one Dark
        public bool PatchedLooksComplete;
    }

    public sealed class ApplyOutcome
    {
        public bool Ok;
        public string Message;
        public string Notes = "";
        public bool ChangedExe;
        public StudioInfo Studio;
    }

    public static class StateStore
    {
        public static AppliedState LoadApplied()
        {
            try
            {
                if (!File.Exists(AppPaths.StateFile)) return null;
                JNode root = JNode.Parse(File.ReadAllText(AppPaths.StateFile));
                if (root == null || root.Kind != JKind.Object) return null;
                return AppliedFromNode(root.Get("Applied"));
            }
            catch { return null; }
        }

        private static string S(JNode o, string k) { JNode n = o.Get(k); return n != null && n.Kind == JKind.String ? n.Str : null; }

        private static AppliedState AppliedFromNode(JNode n)
        {
            if (n == null || n.Kind != JKind.Object) return null;
            AppliedState st = new AppliedState();
            st.ExePath = S(n, "ExePath");
            st.VersionFolder = S(n, "VersionFolder");
            st.Sha256Original = S(n, "Sha256Original");
            st.Sha256Patched = S(n, "Sha256Patched");
            st.OriginalBytesHex = S(n, "OriginalBytesHex");
            st.PatchedBytesHex = S(n, "PatchedBytesHex");
            st.AppliedUtc = S(n, "AppliedUtc");
            JNode sz = n.Get("ExeSize");
            if (sz != null && sz.Kind == JKind.Number) { long v; long.TryParse(sz.RawNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); st.ExeSize = v; }
            JNode so = n.Get("SigOffset");
            if (so != null && so.Kind == JKind.Number) { long v; long.TryParse(so.RawNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); st.SigOffset = v; }
            st.SigOriginalHex = S(n, "SigOriginalHex");
            st.SigPatchedHex = S(n, "SigPatchedHex");
            JNode offs = n.Get("Offsets");
            if (offs != null && offs.Kind == JKind.Array && offs.Items != null)
            {
                List<long> l = new List<long>();
                foreach (JNode it in offs.Items)
                {
                    long v;
                    if (it != null && it.Kind == JKind.Number && long.TryParse(it.RawNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) l.Add(v);
                }
                st.Offsets = l.ToArray();
            }
            JNode plugs = n.Get("Plugins");
            if (plugs != null && plugs.Kind == JKind.Array && plugs.Items != null)
            {
                foreach (JNode it in plugs.Items)
                {
                    if (it == null || it.Kind != JKind.Object) continue;
                    string rel = S(it, "RelativePath"), orig = S(it, "OriginalSha256"), patched = S(it, "PatchedSha256");
                    if (string.IsNullOrEmpty(rel) || string.IsNullOrEmpty(orig)) continue;
                    st.Plugins.Add(new PluginPatchState { RelativePath = rel, OriginalSha256 = orig, PatchedSha256 = patched });
                }
            }
            if (string.IsNullOrEmpty(st.ExePath) || st.Offsets == null || st.Offsets.Length != 2 || string.IsNullOrEmpty(st.OriginalBytesHex) || string.IsNullOrEmpty(st.PatchedBytesHex)) return null;
            return st;
        }

        public static void SaveApplied(AppliedState st)
        {
            JNode root = JNode.NewObject();
            if (st == null) root.Set("Applied", JNode.Null());
            else
            {
                JNode a = JNode.NewObject();
                a.Set("ExePath", JNode.String(st.ExePath));
                a.Set("VersionFolder", JNode.String(st.VersionFolder ?? ""));
                a.Set("ExeSize", JNode.Number(st.ExeSize.ToString(CultureInfo.InvariantCulture)));
                a.Set("Sha256Original", JNode.String(st.Sha256Original ?? ""));
                a.Set("Sha256Patched", st.Sha256Patched != null ? JNode.String(st.Sha256Patched) : JNode.Null());
                JNode offs = JNode.NewArray();
                foreach (long o in st.Offsets) offs.Items.Add(JNode.Number(o.ToString(CultureInfo.InvariantCulture)));
                a.Set("Offsets", offs);
                a.Set("OriginalBytesHex", JNode.String(st.OriginalBytesHex));
                a.Set("PatchedBytesHex", JNode.String(st.PatchedBytesHex));
                a.Set("AppliedUtc", JNode.String(st.AppliedUtc ?? ""));
                if (st.SigOffset > 0 && !string.IsNullOrEmpty(st.SigOriginalHex) && !string.IsNullOrEmpty(st.SigPatchedHex))
                {
                    a.Set("SigOffset", JNode.Number(st.SigOffset.ToString(CultureInfo.InvariantCulture)));
                    a.Set("SigOriginalHex", JNode.String(st.SigOriginalHex));
                    a.Set("SigPatchedHex", JNode.String(st.SigPatchedHex));
                }
                JNode plugs = JNode.NewArray();
                if (st.Plugins != null)
                {
                    foreach (PluginPatchState p in st.Plugins)
                    {
                        if (p == null || string.IsNullOrEmpty(p.RelativePath) || string.IsNullOrEmpty(p.OriginalSha256)) continue;
                        JNode po = JNode.NewObject();
                        po.Set("RelativePath", JNode.String(p.RelativePath));
                        po.Set("OriginalSha256", JNode.String(p.OriginalSha256));
                        po.Set("PatchedSha256", string.IsNullOrEmpty(p.PatchedSha256) ? JNode.Null() : JNode.String(p.PatchedSha256));
                        plugs.Items.Add(po);
                    }
                }
                a.Set("Plugins", plugs);
                root.Set("Applied", a);
            }
            AppPaths.AtomicWriteAllText(AppPaths.StateFile, root.ToJson());
        }
    }

    public static class Patcher
    {
        public static readonly byte[] OrigBytes = Encoding.ASCII.GetBytes(":/Platform");
        public static readonly byte[] PatchBytes = Encoding.ASCII.GetBytes("C:/Platfor");
        public static readonly byte[] PatternUnpatched = Encoding.ASCII.GetBytes(":/Platform/Base/QtUI/themes/Foundation");
        public static readonly byte[] PatternPatched = Encoding.ASCII.GetBytes("C:/Platfor/Base/QtUI/themes/Foundation");
        public const string PrefixUnpatched = ":/Platform/Base/QtUI/themes/";
        public const string PrefixPatched = "C:/Platfor/Base/QtUI/themes/";

        // Signature check in the Studio exe that rejects modified plugin bundles (rbxm).
        // Pattern matches: lea rdx,[rbp+0C8h]; mov rcx,r14; call verify; test al,al; jne ok; mov rax,[rip+..]; cmp al,6; jb ...
        // The patch turns "test al,al; jne ok" into "mov al,1; jmp ok; nop" so modified plugins load.
        private static readonly int[] SigPattern =
        {
            0x8d, 0x95, 0xc8, 0x00, 0x00, 0x00, 0x49, 0x8b, 0xce, 0xe8, -1, -1, -1, -1,
            0x84, 0xc0, 0x0f, 0x85, -1, -1, -1, -1, 0x48, 0x8b, 0x05, -1, -1, -1, -1,
            0x3c, 0x06, 0x0f, 0x82
        };

        /// <summary>Locates the signature-bypass site in the Studio exe. Only succeeds when the pattern
        /// appears exactly once with the expected instructions around it.</summary>
        public static bool FindSigBypassSite(string exePath, out long offset, out byte[] original, out byte[] patched, out string error)
        {
            offset = 0;
            original = null;
            patched = null;
            error = null;
            try
            {
                const int CHUNK = 16 * 1024 * 1024;
                int plen = SigPattern.Length;
                long count = 0, found = -1;
                byte[] foundBytes = null;
                using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan))
                {
                    byte[] buf = new byte[CHUNK + plen];
                    long nextOff = 0;
                    int carry = 0;
                    while (true)
                    {
                        int read = fs.Read(buf, carry, CHUNK);
                        int len = carry + read;
                        long bufStart = nextOff - carry;
                        if (len >= plen)
                        {
                            int limit = len - plen;
                            for (int i = 0; i <= limit; i++)
                            {
                                if (buf[i] != (byte)SigPattern[0]) continue;
                                int j = 1;
                                while (j < plen)
                                {
                                    int p = SigPattern[j];
                                    if (p >= 0 && buf[i + j] != (byte)p) break;
                                    j++;
                                }
                                if (j != plen) continue;
                                count++;
                                if (count == 1)
                                {
                                    found = bufStart + i;
                                    foundBytes = new byte[8];
                                    Buffer.BlockCopy(buf, i + 14, foundBytes, 0, 8);
                                }
                                i += plen - 1;
                            }
                        }
                        if (read <= 0) break;
                        nextOff += read;
                        carry = Math.Min(plen - 1, len);
                        Buffer.BlockCopy(buf, len - carry, buf, 0, carry);
                    }
                }
                if (count == 0)
                {
                    error = "ponto de verificação de assinatura não encontrado";
                    return false;
                }
                if (count > 1)
                {
                    error = "padrão de verificação de assinatura ambíguo (" + count + " ocorrências)";
                    return false;
                }
                if (foundBytes == null || foundBytes[0] != 0x84 || foundBytes[1] != 0xc0 || foundBytes[2] != 0x0f || foundBytes[3] != 0x85)
                {
                    error = "bytes inesperados no ponto de verificação de assinatura";
                    return false;
                }
                // test al,al; jne rel32  ->  mov al,1; nop; jmp rel32 (same relative displacement, jump ends at the same next IP)
                byte[] patchedBytes = new byte[8];
                patchedBytes[0] = 0xb0; patchedBytes[1] = 0x01; patchedBytes[2] = 0x90; patchedBytes[3] = 0xe9;
                patchedBytes[4] = foundBytes[4]; patchedBytes[5] = foundBytes[5]; patchedBytes[6] = foundBytes[6]; patchedBytes[7] = foundBytes[7];
                offset = found + 14;
                original = foundBytes;
                patched = patchedBytes;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static byte[] ReadExeDelta(string exePath, long offset, int length)
        {
            using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                fs.Position = offset;
                byte[] b = new byte[length];
                int got = 0;
                while (got < length) { int r = fs.Read(b, got, length - got); if (r <= 0) break; got += r; }
                if (got != length) throw new IOException("Não foi possível ler " + length + " bytes no deslocamento " + offset + ".");
                return b;
            }
        }

        private static void WriteExeDelta(string exePath, long offset, byte[] bytes)
        {
            using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                fs.Position = offset;
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
        }

        private static bool SigStateValid(AppliedState st)
        {
            if (st == null || st.SigOffset <= 0 || string.IsNullOrEmpty(st.SigOriginalHex) || string.IsNullOrEmpty(st.SigPatchedHex)) return false;
            byte[] o = FromHex(st.SigOriginalHex), p = FromHex(st.SigPatchedHex);
            return o != null && p != null && o.Length == 8 && p.Length == 8;
        }

        private static readonly Dictionary<string, ExeScan> ScanCache = new Dictionary<string, ExeScan>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> HashCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string ToHex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static byte[] FromHex(string hex)
        {
            if (hex == null || hex.Length % 2 != 0) return null;
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
            {
                int v;
                if (!int.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return null;
                b[i] = (byte)v;
            }
            return b;
        }

        public static string Sha256File(string path)
        {
            FileInfo fi = new FileInfo(path);
            string key = fi.FullName + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
            lock (HashCache)
            {
                string cached;
                if (HashCache.TryGetValue(key, out cached)) return cached;
            }
            string hash;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                hash = sb.ToString();
            }
            lock (HashCache) { HashCache[key] = hash; }
            return hash;
        }

        public static void InvalidateCaches()
        {
            lock (ScanCache) ScanCache.Clear();
            lock (HashCache) HashCache.Clear();
        }

        private static int IndexOf(byte[] hay, int hayLen, byte[] needle)
        {
            int n = needle.Length;
            if (hayLen < n) return -1;
            byte first = needle[0];
            int limit = hayLen - n;
            for (int i = 0; i <= limit; i++)
            {
                if (hay[i] != first) continue;
                int j = 1;
                while (j < n && hay[i + j] == needle[j]) j++;
                if (j == n) return i;
            }
            return -1;
        }

        /// <summary>Scans the exe for the theme-path marker (original or patched). Does not modify anything.</summary>
        public static ExeScan Scan(string exePath)
        {
            FileInfo fi = new FileInfo(exePath);
            string key = fi.FullName + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
            lock (ScanCache)
            {
                ExeScan cached;
                if (ScanCache.TryGetValue(key, out cached)) return cached;
            }
            ExeScan res = new ExeScan();
            const int CHUNK = 16 * 1024 * 1024;
            int overlap = PatternUnpatched.Length + 128;
            byte[] buf = new byte[CHUNK + overlap];
            using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan))
            {
                long size = fs.Length;
                long off = 0;
                int carry = 0;
                while (off < size)
                {
                    int want = (int)Math.Min(CHUNK, size - off);
                    int read = 0;
                    while (read < want)
                    {
                        int r = fs.Read(buf, carry + read, want - read);
                        if (r <= 0) break;
                        read += r;
                    }
                    int len = carry + read;
                    long baseOff = off - carry;
                    int i = 0;
                    while (true)
                    {
                        // search both patterns in order
                        int u = IndexOfFrom(buf, len, PatternUnpatched, i);
                        int pp = IndexOfFrom(buf, len, PatternPatched, i);
                        if (u < 0 && pp < 0) break;
                        if (u >= 0 && (pp < 0 || u < pp)) { res.Unpatched.Add(baseOff + u); i = u + 1; }
                        else { res.Patched.Add(baseOff + pp); i = pp + 1; }
                    }
                    off += read;
                    if (read < want) break;
                    // keep tail as overlap for the next chunk
                    carry = Math.Min(overlap, len);
                    Buffer.BlockCopy(buf, len - carry, buf, 0, carry);
                }
            }
            res.UnpatchedLooksComplete = IsCompletePair(exePath, res.Unpatched, PrefixUnpatched);
            res.PatchedLooksComplete = IsCompletePair(exePath, res.Patched, PrefixPatched);
            lock (ScanCache) { ScanCache[key] = res; }
            return res;
        }

        private static int IndexOfFrom(byte[] hay, int hayLen, byte[] needle, int start)
        {
            int n = needle.Length;
            if (hayLen < n || start > hayLen - n) return -1;
            byte first = needle[0];
            int limit = hayLen - n;
            for (int i = start; i <= limit; i++)
            {
                if (hay[i] != first) continue;
                int j = 1;
                while (j < n && hay[i + j] == needle[j]) j++;
                if (j == n) return i;
            }
            return -1;
        }

        private static bool IsCompletePair(string exePath, List<long> offsets, string prefix)
        {
            if (offsets.Count != 2) return false;
            bool light = false, dark = false;
            try
            {
                using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    foreach (long o in offsets)
                    {
                        byte[] b = new byte[prefix.Length + 32];
                        fs.Position = o;
                        int got = 0;
                        while (got < b.Length) { int r = fs.Read(b, got, b.Length - got); if (r <= 0) break; got += r; }
                        string s = Encoding.ASCII.GetString(b, 0, got);
                        if (!s.StartsWith(prefix, StringComparison.Ordinal)) return false;
                        string rest = s.Substring(prefix.Length);
                        if (rest.StartsWith("FoundationLightTheme.json", StringComparison.Ordinal)) light = true;
                        else if (rest.StartsWith("FoundationDarkTheme.json", StringComparison.Ordinal)) dark = true;
                        else return false;
                    }
                }
            }
            catch { return false; }
            return light && dark;
        }

        public static PatchStatusInfo GetStatus(StudioInfo studio)
        {
            AppliedState st = StateStore.LoadApplied();
            PatchStatusInfo info = new PatchStatusInfo();
            info.State = st;
            if (st != null && studio != null && string.Equals(st.ExePath, studio.ExePath, StringComparison.OrdinalIgnoreCase))
            {
                // fast check via recorded offsets
                try
                {
                    byte[] patched = FromHex(st.PatchedBytesHex), orig = FromHex(st.OriginalBytesHex);
                    using (FileStream fs = new FileStream(st.ExePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        bool allPatched = true, allOrig = true;
                        foreach (long o in st.Offsets)
                        {
                            fs.Position = o;
                            byte[] b = new byte[10];
                            int got = 0;
                            while (got < 10) { int r = fs.Read(b, got, 10 - got); if (r <= 0) break; got += r; }
                            if (got != 10) { allPatched = false; allOrig = false; break; }
                            if (!BytesEqual(b, patched)) allPatched = false;
                            if (!BytesEqual(b, orig)) allOrig = false;
                        }
                        if (SigStateValid(st))
                        {
                            try
                            {
                                fs.Position = st.SigOffset;
                                byte[] sb = new byte[8];
                                int got = 0;
                                while (got < 8) { int r = fs.Read(sb, got, 8 - got); if (r <= 0) break; got += r; }
                                if (got != 8) { allPatched = false; allOrig = false; }
                                else
                                {
                                    if (!BytesEqual(sb, FromHex(st.SigPatchedHex))) allPatched = false;
                                    if (!BytesEqual(sb, FromHex(st.SigOriginalHex))) allOrig = false;
                                }
                            }
                            catch { allPatched = false; allOrig = false; }
                        }
                        if (allPatched)
                        {
                            info.Status = PatchStatus.Applied;
                            info.Headline = "Tema aplicado";
                            info.Detail = "O Roblox Studio desta versão carrega os temas de C:\\Platfor\\Base\\QtUI\\themes ao abrir.";
                            return info;
                        }
                        if (!allOrig)
                        {
                            info.Status = PatchStatus.Inconsistent;
                            info.Headline = "Estado inconsistente";
                            info.Detail = "Os bytes registrados no backup não correspondem ao executável atual. Use Restaurar para tentar reverter.";
                            return info;
                        }
                    }
                }
                catch
                {
                    info.Status = PatchStatus.Inconsistent;
                    info.Headline = "Executável inacessível";
                    info.Detail = "Não foi possível ler o executável do Studio.";
                    return info;
                }
                // bytes are original but state remains -> treat as Studio updated / not applied
                info.Status = PatchStatus.NotApplied;
                info.Headline = "Não aplicado";
                info.Detail = "O executável está no estado original; clique em Aplicar tema.";
                return info;
            }
            if (studio == null)
            {
                info.Status = PatchStatus.NotApplied;
                info.Headline = "Studio não encontrado";
                info.Detail = "Não encontrei o Roblox Studio em %LOCALAPPDATA%\\Roblox\\Versions.";
                return info;
            }
            // state missing or for another exe: scan the current exe
            ExeScan scan = null;
            try { scan = Scan(studio.ExePath); } catch { }
            if (scan != null && scan.PatchedLooksComplete)
            {
                info.Status = PatchStatus.PatchedUnknown;
                info.Headline = "Executável já modificado";
                info.Detail = "O Studio já está redirecionado para C:\\Platfor, mas não há backup do StudioChroma para esta versão.";
                return info;
            }
            if (st != null && !string.Equals(st.ExePath, studio.ExePath, StringComparison.OrdinalIgnoreCase))
            {
                info.Status = PatchStatus.StudioUpdated;
                info.Headline = "Studio atualizado";
                info.Detail = "Há um tema aplicado em uma versão anterior (" + VersionShort(st.VersionFolder) + "). Clique em Aplicar tema para reaplicar nesta versão (" + studio.ShortVersion + ").";
                return info;
            }
            info.Status = PatchStatus.NotApplied;
            info.Headline = "Não aplicado";
            info.Detail = "Nenhum tema do StudioChroma está ativo.";
            return info;
        }

        private static string VersionShort(string folder)
        {
            string v = folder ?? "";
            if (v.StartsWith("version-", StringComparison.OrdinalIgnoreCase)) v = v.Substring(8);
            if (v.Length > 8) v = v.Substring(0, 8);
            return v;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static string LockedMessage
        {
            get { return "O Roblox Studio está aberto. Feche-o (salvando seus projetos) e tente novamente."; }
        }

        private sealed class PluginPatchItem
        {
            public string RelativePath;
            public string TargetPath;
            public string BackupPath;
            public byte[] Original;
            public byte[] Patched;
            public byte[] Previous;
            public bool Written;
            public PluginPatchState Record;
        }

        private static PluginPatchState FindPluginRecord(AppliedState st, string relativePath)
        {
            if (st == null || st.Plugins == null) return null;
            for (int i = 0; i < st.Plugins.Count; i++)
            {
                PluginPatchState p = st.Plugins[i];
                if (p != null && string.Equals(p.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        private static string Sha256Bytes(byte[] b)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(b);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        private static void WriteBytesAtomic(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) AppPaths.EnsureDir(dir);
            string tmp = path + ".stchroma.tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                File.Copy(tmp, path, true);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static string FindFoundationColorsRelativePath(string versionDir)
        {
            try
            {
                string indexDir = Path.Combine(versionDir, "ExtraContent", "LuaPackages", "Packages", "_Index");
                string foundationLock = Path.Combine(indexDir, "Foundation", "lock.toml");
                if (!File.Exists(foundationLock)) return null;

                string lockText = File.ReadAllText(foundationLock);
                Match dependency = Regex.Match(lockText,
                    @"RbxDesignFoundations\s+RbxDesignFoundations\s+(?<version>[0-9A-Za-z.\-]+)\s+registry",
                    RegexOptions.CultureInvariant);
                if (!dependency.Success) return null;
                string wantedVersion = dependency.Groups["version"].Value;

                foreach (string folder in Directory.GetDirectories(indexDir, "RbxDesignFoundations-*", SearchOption.TopDirectoryOnly))
                {
                    string folderName = Path.GetFileName(folder);
                    if (!folderName.EndsWith("-" + wantedVersion, StringComparison.OrdinalIgnoreCase)) continue;
                    string relative = Path.Combine("ExtraContent", "LuaPackages", "Packages", "_Index",
                        folderName, "RbxDesignFoundations", "Default", "Colors.lua");
                    if (File.Exists(Path.Combine(versionDir, relative))) return relative;
                }
            }
            catch { }
            return null;
        }

        /// <summary>Reads the original plugin bundles and Foundation color tokens, writes verified backups,
        /// and computes the patched bytes for the selected preset. Does not modify targets yet.</summary>
        private static bool PreparePlugins(StudioInfo studio, AppliedState old, bool sameExe, Dictionary<string, string> map,
            ThemeSettings darkTheme, ThemeSettings lightTheme, List<PluginPatchItem> items, StringBuilder notes, out string error)
        {
            error = null;
            string versionDir = Path.GetDirectoryName(studio.ExePath);
            string backupDir = AppPaths.PluginBackupDirFor(studio.VersionFolder);
            List<string> targetPaths = new List<string>(PluginPalette.TargetRelativePaths);
            string foundationColorsRelativePath = FindFoundationColorsRelativePath(versionDir);
            bool foundationThemeEnabled = darkTheme != null &&
                (PluginPalette.BuildMap(darkTheme, false).Count > 0 || PluginPalette.BuildMap(lightTheme, true).Count > 0);
            if (foundationThemeEnabled && !string.IsNullOrEmpty(foundationColorsRelativePath))
                targetPaths.Add(foundationColorsRelativePath);
            foreach (string rel in targetPaths)
            {
                string fileName = Path.GetFileName(rel);
                string target = Path.Combine(versionDir, rel);
                if (!File.Exists(target))
                {
                    notes.Append("Plugin " + fileName + " não existe nesta versão do Studio (cores do plugin não alteradas). ");
                    continue;
                }
                string backupPath = Path.Combine(backupDir, fileName);
                PluginPatchState rec = sameExe ? FindPluginRecord(old, rel) : null;
                byte[] current = File.ReadAllBytes(target);
                string curHash = Sha256Bytes(current);
                byte[] original;
                bool newBackup = false;
                if (rec != null)
                {
                    if (!File.Exists(backupPath))
                    {
                        // Safe self-heal: recreate a missing backup only when the installed file
                        // itself is byte-for-byte identical to the original hash in state.json.
                        if (string.Equals(curHash, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                WriteBytesAtomic(backupPath, current);
                                notes.Append("Backup ausente do plugin " + fileName + " reconstruído a partir do original instalado (SHA-256 conferido). ");
                            }
                            catch (Exception ex)
                            {
                                error = "O backup do plugin " + fileName + " estava ausente e não pôde ser reconstruído: " + ex.Message;
                                return false;
                            }
                        }
                        else
                        {
                            error = "O backup original do plugin " + fileName + " está ausente em " + backupPath +
                                " e o arquivo instalado não corresponde ao hash original registrado. Nada foi alterado.";
                            return false;
                        }
                    }
                    original = File.ReadAllBytes(backupPath);
                    if (!string.Equals(Sha256Bytes(original), rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        error = "O backup original do plugin " + fileName + " não confere com o hash registrado em state.json. Nada foi alterado.";
                        return false;
                    }
                    bool isOrig = string.Equals(curHash, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase);
                    bool isPatched = !string.IsNullOrEmpty(rec.PatchedSha256) && string.Equals(curHash, rec.PatchedSha256, StringComparison.OrdinalIgnoreCase);
                    if (!isOrig && !isPatched)
                    {
                        error = "O arquivo do plugin " + fileName + " foi modificado por outro programa (não corresponde ao original nem ao patch do StudioChroma). Restaure o Studio antes de continuar.";
                        return false;
                    }
                }
                else
                {
                    original = current;
                    newBackup = true;
                    rec = new PluginPatchState { RelativePath = rel, OriginalSha256 = curHash, PatchedSha256 = null };
                    try { WriteBytesAtomic(backupPath, original); }
                    catch (Exception ex) { error = "Não foi possível guardar o backup do plugin " + fileName + ": " + ex.Message; return false; }
                }

                byte[] patched;
                int patchedTriplets, totalTriplets;
                bool isFoundationColors = string.Equals(Path.GetExtension(rel), ".lua", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetFileName(rel), "Colors.lua", StringComparison.OrdinalIgnoreCase);
                try
                {
                    if (isFoundationColors)
                    {
                        patched = PluginPalette.PatchFoundationColors(original, darkTheme, lightTheme, out patchedTriplets, out totalTriplets);
                    }
                    else
                    {
                        patched = PluginPalette.PatchRbxm(original, map, out patchedTriplets, out totalTriplets);
                    }
                }
                catch (Exception ex)
                {
                    if (newBackup) { try { if (File.Exists(backupPath)) File.Delete(backupPath); } catch { } }
                    error = "Falha ao preparar as cores do " + (isFoundationColors ? "Foundation (StyleSheet)" : "plugin") + " " + fileName + ": " + ex.Message;
                    return false;
                }
                bool hasColorsToMap = isFoundationColors
                    ? ((darkTheme != null && PluginPalette.BuildMap(darkTheme, false).Count > 0) ||
                       (lightTheme != null && PluginPalette.BuildMap(lightTheme, true).Count > 0))
                    : (map != null && map.Count > 0);
                if (hasColorsToMap && patchedTriplets == 0)
                {
                    if (newBackup) { try { if (File.Exists(backupPath)) File.Delete(backupPath); } catch { } }
                    error = isFoundationColors
                        ? "A estrutura de RbxDesignFoundations Default\\Colors.lua foi reconhecida, mas nenhuma das " +
                          totalTriplets.ToString(CultureInfo.InvariantCulture) +
                          " cores analisadas correspondeu ao mapa do preset selecionado. Nenhum arquivo foi alterado. Atualize o NiceStudio para a compatibilidade com a paleta desta versão."
                        : "O formato do plugin " + fileName + " desta versão do Studio não foi reconhecido (nenhuma paleta compatível encontrada). Nada foi alterado.";
                    return false;
                }
                rec.PatchedSha256 = Sha256Bytes(patched);
                items.Add(new PluginPatchItem
                {
                    RelativePath = rel,
                    TargetPath = target,
                    BackupPath = backupPath,
                    Original = original,
                    Patched = patched,
                    Previous = current,
                    Record = rec
                });
            }
            return true;
        }

        private static List<PluginPatchState> RecordsOf(List<PluginPatchItem> items)
        {
            List<PluginPatchState> list = new List<PluginPatchState>();
            for (int i = 0; i < items.Count; i++)
            {
                PluginPatchState r = items[i].Record;
                list.Add(new PluginPatchState { RelativePath = r.RelativePath, OriginalSha256 = r.OriginalSha256, PatchedSha256 = r.PatchedSha256 });
            }
            return list;
        }

        private static bool CommitPlugins(List<PluginPatchItem> items, out string error)
        {
            error = null;
            for (int i = 0; i < items.Count; i++)
            {
                PluginPatchItem it = items[i];
                try
                {
                    byte[] cur = File.ReadAllBytes(it.TargetPath);
                    if (BytesEqual(cur, it.Patched)) continue;
                    if (!BytesEqual(cur, it.Previous))
                        throw new IOException("O arquivo mudou durante a aplicação.");
                    WriteBytesAtomic(it.TargetPath, it.Patched);
                    it.Written = true;
                    if (!BytesEqual(File.ReadAllBytes(it.TargetPath), it.Patched))
                        throw new IOException("A verificação após a gravação falhou.");
                }
                catch (Exception ex)
                {
                    RollbackPluginWrites(items);
                    error = "Falha ao gravar as cores do plugin " + Path.GetFileName(it.TargetPath) + ": " + ex.Message + " A alteração do plugin foi revertida.";
                    return false;
                }
            }
            return true;
        }

        private static void RollbackPluginWrites(List<PluginPatchItem> items)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                PluginPatchItem it = items[i];
                if (!it.Written) continue;
                try { WriteBytesAtomic(it.TargetPath, it.Previous); it.Written = false; } catch { }
            }
        }

        /// <summary>Restores the plugin files listed in the state from their backups (checking the recorded hashes).</summary>
        private static bool RestorePlugins(AppliedState st, StringBuilder notes, out string message)
        {
            message = "";
            if (st == null || st.Plugins == null || st.Plugins.Count == 0) return true;
            string versionDir = Path.GetDirectoryName(st.ExePath ?? "");
            if (string.IsNullOrEmpty(versionDir)) return true;
            string backupDir = AppPaths.PluginBackupDirFor(st.VersionFolder);
            foreach (PluginPatchState rec in st.Plugins)
            {
                if (rec == null) continue;
                string fileName = Path.GetFileName(rec.RelativePath ?? "");
                if (string.IsNullOrEmpty(fileName)) continue;
                string target = Path.Combine(versionDir, rec.RelativePath);
                string backupPath = Path.Combine(backupDir, fileName);
                if (!File.Exists(target))
                {
                    if (notes != null) notes.Append("Plugin " + fileName + " não existe mais nesta versão; backup descartado. ");
                    continue;
                }
                byte[] cur = File.ReadAllBytes(target);
                string curHash = Sha256Bytes(cur);
                if (!File.Exists(backupPath))
                {
                    // A backup can be rebuilt only if the live file already has the exact
                    // original hash recorded in state.json. Never treat a patched/unknown file as original.
                    if (string.Equals(curHash, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            WriteBytesAtomic(backupPath, cur);
                            if (notes != null) notes.Append("Backup ausente do plugin " + fileName + " reconstruído após conferência SHA-256. ");
                        }
                        catch (Exception ex)
                        {
                            message = "Backup original do plugin " + fileName + " ausente e não pôde ser reconstruído: " + ex.Message;
                            return false;
                        }
                    }
                    else
                    {
                        message = "Backup original do plugin " + fileName + " ausente em " + backupPath +
                            " e o arquivo instalado não corresponde ao hash original registrado.";
                        return false;
                    }
                }
                byte[] orig = File.ReadAllBytes(backupPath);
                if (!string.Equals(Sha256Bytes(orig), rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                {
                    message = "Backup original do plugin " + fileName + " não confere com o hash registrado.";
                    return false;
                }
                if (BytesEqual(cur, orig)) continue;
                bool known = string.Equals(curHash, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase) ||
                             (!string.IsNullOrEmpty(rec.PatchedSha256) && string.Equals(curHash, rec.PatchedSha256, StringComparison.OrdinalIgnoreCase));
                if (!known)
                {
                    message = "O arquivo do plugin " + fileName + " não corresponde ao original nem ao patch registrado; nada foi alterado nele.";
                    return false;
                }
                try { WriteBytesAtomic(target, orig); }
                catch (Exception ex) { message = "Falha ao restaurar o plugin " + fileName + ": " + ex.Message; return false; }
                if (!BytesEqual(File.ReadAllBytes(target), orig))
                {
                    message = "A verificação após restaurar o plugin " + fileName + " falhou.";
                    return false;
                }
                if (notes != null) notes.Append("Plugin restaurado: " + fileName + ". ");
            }
            return true;
        }

        private static void DeletePluginBackups(string versionFolder)
        {
            try
            {
                string dir = AppPaths.PluginBackupDirFor(versionFolder);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch { }
        }

        public static ApplyOutcome Apply(StudioInfo studio, string darkJson, string lightJson)
        {
            return Apply(studio, darkJson, lightJson, null, null);
        }

        public static ApplyOutcome Apply(StudioInfo studio, string darkJson, string lightJson, ThemeSettings darkTheme)
        {
            return Apply(studio, darkJson, lightJson, darkTheme, null);
        }

        public static ApplyOutcome Apply(StudioInfo studio, string darkJson, string lightJson,
            ThemeSettings darkTheme, ThemeSettings lightTheme)
        {
            ApplyOutcome o = new ApplyOutcome();
            o.Studio = studio;
            if (studio == null || !File.Exists(studio.ExePath)) { o.Message = "Roblox Studio não encontrado."; return o; }
            if (StudioLocator.IsRunning()) { o.Message = LockedMessage; return o; }

            StringBuilder notes = new StringBuilder();
            AppliedState old = StateStore.LoadApplied();
            bool sameExe = old != null && string.Equals(old.ExePath, studio.ExePath, StringComparison.OrdinalIgnoreCase);
            if (old != null && !sameExe)
            {
                // A previous Studio version is still patched: restore it before moving on.
                if (File.Exists(old.ExePath))
                {
                    string rmsg;
                    if (!RestoreExeFile(old, out rmsg))
                    {
                        o.Message = "Não foi possível restaurar a versão anterior do Studio (" + VersionShort(old.VersionFolder) + ") antes de aplicar na nova. " + rmsg;
                        return o;
                    }
                    notes.Append("Versão anterior restaurada (" + VersionShort(old.VersionFolder) + "). ");
                }
                string pmsg;
                if (!RestorePlugins(old, notes, out pmsg))
                {
                    o.Message = "Não foi possível restaurar os plugins da versão anterior do Studio (" + VersionShort(old.VersionFolder) + ") antes de aplicar na nova. " + pmsg;
                    return o;
                }
                DeletePluginBackups(old.VersionFolder);
            }

            ExeScan scan;
            try { scan = Scan(studio.ExePath); }
            catch (Exception ex) { o.Message = "Falha ao ler o executável do Studio: " + ex.Message; return o; }

            bool alreadyPatchedByUs = false;
            if (scan.UnpatchedLooksComplete)
            {
                alreadyPatchedByUs = false;
            }
            else if (scan.PatchedLooksComplete)
            {
                if (sameExe)
                {
                    // Our state points at this exe and the exe is patched: accept only if it matches the recorded patched hash
                    string cur = Sha256File(studio.ExePath);
                    if (old.Sha256Patched != null && string.Equals(cur, old.Sha256Patched, StringComparison.OrdinalIgnoreCase)) alreadyPatchedByUs = true;
                    else if (old.Sha256Original != null && string.Equals(cur, old.Sha256Original, StringComparison.OrdinalIgnoreCase)) alreadyPatchedByUs = false;
                    else
                    {
                        // Could be a crash between patch and last state save: verify the recorded offsets hold our patched bytes
                        bool okOffsets = true;
                        byte[] patched = FromHex(old.PatchedBytesHex);
                        using (FileStream fs = new FileStream(studio.ExePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            foreach (long off in old.Offsets)
                            {
                                fs.Position = off; byte[] b = new byte[10]; int got = fs.Read(b, 0, 10);
                                if (got != 10 || !BytesEqual(b, patched)) { okOffsets = false; break; }
                            }
                        }
                        if (!okOffsets)
                        {
                            o.Message = "O executável do Studio está modificado de uma forma que o StudioChroma não reconhece como sua. Restaure o Studio antes de continuar.";
                            return o;
                        }
                        alreadyPatchedByUs = true;
                        old.Sha256Patched = cur;
                        StateStore.SaveApplied(old);
                    }
                }
                else
                {
                    o.Message = "O executável desta versão do Studio já está modificado (provavelmente por outro programa) e não há backup do StudioChroma para ela. Restaure/reinstale o Studio ou aguarde uma atualização e tente de novo.";
                    return o;
                }
            }
            else
            {
                o.Message = "Não foi possível localizar exatamente 2 marcadores de tema (FoundationLightTheme.json e FoundationDarkTheme.json) no executável desta versão do Studio. Nada foi alterado.";
                return o;
            }

            // 1) Theme files
            try
            {
                AppPaths.EnsureDir(AppPaths.TargetThemesDir);
                File.WriteAllText(Path.Combine(AppPaths.TargetThemesDir, "FoundationDarkTheme.json"), darkJson, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(AppPaths.TargetThemesDir, "FoundationLightTheme.json"), lightJson, new UTF8Encoding(false));
            }
            catch (UnauthorizedAccessException)
            {
                o.Message = "Sem permissão para gravar em C:\\Platfor\\Base\\QtUI\\themes. Feche o Studio e execute o StudioChroma como administrador.";
                return o;
            }
            catch (Exception ex)
            {
                o.Message = "Falha ao gravar os arquivos de tema em C:\\Platfor\\Base\\QtUI\\themes: " + ex.Message;
                return o;
            }

            // 1b) Built-in plugin bundles: Ribbon, Explorer, device toolbar, Toolbox, Terrain Editor, Asset Manager and notifications.
            bool managePlugins = darkTheme != null;
            Dictionary<string, string> pluginMap = managePlugins ? PluginPalette.BuildMap(darkTheme) : null;
            long sigOffset = 0;
            byte[] sigOrigBytes = null, sigPatchedBytes = null;
            if (managePlugins && pluginMap != null && pluginMap.Count > 0)
            {
                string sigErr;
                if (!FindSigBypassSite(studio.ExePath, out sigOffset, out sigOrigBytes, out sigPatchedBytes, out sigErr))
                {
                    // If the executable already carries our recorded signature bypass, reuse
                    // its exact offset/bytes. The patched executable no longer contains the
                    // original search pattern, so searching for it again would skip plugin updates.
                    if (sameExe && SigStateValid(old))
                    {
                        sigOffset = old.SigOffset;
                        sigOrigBytes = FromHex(old.SigOriginalHex);
                        sigPatchedBytes = FromHex(old.SigPatchedHex);
                        try
                        {
                            byte[] currentSig = ReadExeDelta(studio.ExePath, sigOffset, 8);
                            if (!BytesEqual(currentSig, sigOrigBytes) && !BytesEqual(currentSig, sigPatchedBytes))
                            {
                                notes.Append("As cores dos plugins não foram alteradas: o ponto de verificação de assinatura não corresponde ao backup registrado. ");
                                managePlugins = false;
                            }
                        }
                        catch (Exception ex)
                        {
                            notes.Append("As cores dos plugins não foram alteradas: não foi possível verificar o ponto de assinatura (" + ex.Message + "). ");
                            managePlugins = false;
                        }
                    }
                    else
                    {
                        // Without a verified bypass, modified bundles fail Roblox's signature check.
                        notes.Append("As cores dos plugins não foram alteradas nesta versão do Studio (" + sigErr + "). ");
                        managePlugins = false;
                    }
                }
            }
            List<PluginPatchItem> pluginItems = new List<PluginPatchItem>();
            if (managePlugins)
            {
                string perr;
                if (!PreparePlugins(studio, old, sameExe, pluginMap, darkTheme, lightTheme, pluginItems, notes, out perr))
                {
                    o.Message = perr;
                    return o;
                }
            }
            bool needSigPatch = false;
            if (managePlugins && sigPatchedBytes != null)
            {
                for (int i = 0; i < pluginItems.Count; i++)
                {
                    // Plain Lua Foundation token tables are not signed RBXM bundles.
                    if (string.Equals(Path.GetExtension(pluginItems[i].RelativePath), ".lua", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!BytesEqual(pluginItems[i].Patched, pluginItems[i].Original)) { needSigPatch = true; break; }
                }
            }

            if (alreadyPatchedByUs)
            {
                if (managePlugins)
                {
                    // Plan the signature-bypass change in the exe (add, keep or remove it).
                    bool oldHasSig = SigStateValid(old);
                    byte[] oldSigOrig = oldHasSig ? FromHex(old.SigOriginalHex) : null;
                    byte[] oldSigPatched = oldHasSig ? FromHex(old.SigPatchedHex) : null;
                    byte[] sigWrite = null, sigUndo = null;
                    long sigWriteOff = 0;
                    string sigPlanError = null;
                    try
                    {
                        if (needSigPatch)
                        {
                            if (oldHasSig)
                            {
                                if (old.SigOffset != sigOffset || !BytesEqual(oldSigOrig, sigOrigBytes) || !BytesEqual(oldSigPatched, sigPatchedBytes))
                                    sigPlanError = "O ponto de verificação de assinatura do executável não corresponde ao backup registrado.";
                                else
                                {
                                    byte[] cur = ReadExeDelta(studio.ExePath, sigOffset, 8);
                                    if (BytesEqual(cur, sigPatchedBytes)) { }
                                    else if (BytesEqual(cur, sigOrigBytes)) { sigWrite = sigPatchedBytes; sigUndo = cur; sigWriteOff = sigOffset; }
                                    else sigPlanError = "Os bytes de verificação de assinatura do executável não correspondem ao esperado.";
                                }
                            }
                            else
                            {
                                byte[] cur = ReadExeDelta(studio.ExePath, sigOffset, 8);
                                if (BytesEqual(cur, sigOrigBytes)) { sigWrite = sigPatchedBytes; sigUndo = cur; sigWriteOff = sigOffset; }
                                else if (BytesEqual(cur, sigPatchedBytes)) { }
                                else sigPlanError = "Os bytes de verificação de assinatura do executável não correspondem ao esperado.";
                            }
                        }
                        else if (oldHasSig)
                        {
                            byte[] cur = ReadExeDelta(studio.ExePath, old.SigOffset, 8);
                            if (BytesEqual(cur, oldSigPatched)) { sigWrite = oldSigOrig; sigUndo = cur; sigWriteOff = old.SigOffset; }
                            else if (BytesEqual(cur, oldSigOrig)) { }
                            else sigPlanError = "Os bytes de verificação de assinatura do executável não correspondem ao backup.";
                        }
                    }
                    catch (Exception ex) { sigPlanError = ex.Message; }
                    if (sigPlanError != null)
                    {
                        o.Message = sigPlanError + " Nada foi alterado.";
                        return o;
                    }
                    bool sigWritten = false;
                    if (sigWrite != null)
                    {
                        try { WriteExeDelta(studio.ExePath, sigWriteOff, sigWrite); sigWritten = true; }
                        catch (Exception ex)
                        {
                            o.Message = "Falha ao ajustar a verificação de assinatura do executável: " + ex.Message + " Nada foi alterado.";
                            return o;
                        }
                    }
                    string cerr;
                    if (!CommitPlugins(pluginItems, out cerr))
                    {
                        if (sigWritten) { try { WriteExeDelta(studio.ExePath, sigWriteOff, sigUndo); } catch { } }
                        o.Message = cerr;
                        return o;
                    }
                    long prevSigOffset = old.SigOffset; string prevSigOrigHex = old.SigOriginalHex, prevSigPatchedHex = old.SigPatchedHex;
                    List<PluginPatchState> prevPlugins = old.Plugins;
                    string prevPatchedHash = old.Sha256Patched;
                    try
                    {
                        if (needSigPatch)
                        {
                            old.SigOffset = sigOffset;
                            old.SigOriginalHex = ToHex(sigOrigBytes);
                            old.SigPatchedHex = ToHex(sigPatchedBytes);
                        }
                        else
                        {
                            old.SigOffset = 0; old.SigOriginalHex = null; old.SigPatchedHex = null;
                        }
                        old.Plugins = RecordsOf(pluginItems);
                        old.Sha256Patched = Sha256File(studio.ExePath);
                        StateStore.SaveApplied(old);
                    }
                    catch (Exception ex)
                    {
                        RollbackPluginWrites(pluginItems);
                        if (sigWritten) { try { WriteExeDelta(studio.ExePath, sigWriteOff, sigUndo); } catch { } }
                        old.SigOffset = prevSigOffset; old.SigOriginalHex = prevSigOrigHex; old.SigPatchedHex = prevSigPatchedHex;
                        old.Plugins = prevPlugins; old.Sha256Patched = prevPatchedHash;
                        o.Message = "Não foi possível registrar o estado dos plugins em " + AppPaths.StateFile + ": " + ex.Message + ". As alterações foram revertidas.";
                        return o;
                    }
                    notes.Append("Cores do Ribbon, Explorer, barra de dispositivos, Toolbox, Terrain Editor, Asset Manager e notificações atualizadas para o preset selecionado quando os módulos existem nesta versão. ");
                    if (pluginItems.Exists(delegate(PluginPatchItem item) { return string.Equals(Path.GetFileName(item.RelativePath), "Colors.lua", StringComparison.OrdinalIgnoreCase); }))
                        notes.Append("Tokens Foundation/StyleSheet (RbxDesignFoundations) escuros e claros também foram atualizados. ");
                }
                o.Ok = true;
                o.ChangedExe = false;
                o.Notes = notes.ToString();
                o.Message = "Tema atualizado em C:\\Platfor\\Base\\QtUI\\themes (o executável já estava redirecionado).";
                InvalidateCaches();
                return o;
            }

            // 2) Patch exe
            AppliedState st = new AppliedState();
            st.ExePath = studio.ExePath;
            st.VersionFolder = studio.VersionFolder;
            st.ExeSize = studio.Size;
            st.Offsets = new long[] { scan.Unpatched[0], scan.Unpatched[1] };
            // order: Light first, Dark second is cosmetic only
            st.OriginalBytesHex = ToHex(OrigBytes);
            st.PatchedBytesHex = ToHex(PatchBytes);
            st.AppliedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            if (managePlugins) st.Plugins = RecordsOf(pluginItems);
            if (needSigPatch)
            {
                st.SigOffset = sigOffset;
                st.SigOriginalHex = ToHex(sigOrigBytes);
                st.SigPatchedHex = ToHex(sigPatchedBytes);
            }
            try
            {
                st.Sha256Original = Sha256File(studio.ExePath);
                StateStore.SaveApplied(st); // backup recorded BEFORE modifying the exe
            }
            catch (Exception ex)
            {
                o.Message = "Não foi possível registrar o backup em " + AppPaths.StateFile + ": " + ex.Message + ". Nada foi alterado.";
                return o;
            }

            try
            {
                using (FileStream fs = new FileStream(studio.ExePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    // verify once more, then write
                    foreach (long off in st.Offsets)
                    {
                        fs.Position = off;
                        byte[] cur = new byte[10];
                        int got = 0;
                        while (got < 10) { int r = fs.Read(cur, got, 10 - got); if (r <= 0) break; got += r; }
                        if (got != 10 || !BytesEqual(cur, OrigBytes))
                            throw new IOException("Os bytes no deslocamento " + off + " mudaram durante a aplicação. O executável pode ter sido atualizado. Nada foi alterado.");
                    }
                    if (needSigPatch)
                    {
                        fs.Position = st.SigOffset;
                        byte[] cur = new byte[8];
                        int got = 0;
                        while (got < 8) { int r = fs.Read(cur, got, 8 - got); if (r <= 0) break; got += r; }
                        if (got != 8 || !BytesEqual(cur, sigOrigBytes))
                            throw new IOException("Os bytes do ponto de verificação de assinatura mudaram durante a aplicação. O executável pode ter sido atualizado. Nada foi alterado.");
                    }
                    foreach (long off in st.Offsets)
                    {
                        fs.Position = off;
                        fs.Write(PatchBytes, 0, PatchBytes.Length);
                    }
                    if (needSigPatch)
                    {
                        fs.Position = st.SigOffset;
                        fs.Write(sigPatchedBytes, 0, sigPatchedBytes.Length);
                    }
                    fs.Flush(true);
                }
            }
            catch (Exception ex)
            {
                // roll back anything already written (best effort)
                string rbMsg;
                RestoreExeFile(st, out rbMsg);
                o.Message = "Falha ao modificar o executável do Studio: " + ex.Message + ". " + rbMsg;
                return o;
            }

            if (managePlugins)
            {
                string cerr;
                if (!CommitPlugins(pluginItems, out cerr))
                {
                    // Plugins could not be written: undo the exe patch and restore the previous state.
                    string rbMsg;
                    RestoreExeFile(st, out rbMsg);
                    try { StateStore.SaveApplied(old); } catch { }
                    o.Message = cerr + " A alteração do executável foi revertida. " + rbMsg;
                    InvalidateCaches();
                    return o;
                }
            }

            try
            {
                string patchedHash = Sha256File(studio.ExePath);
                st.Sha256Patched = patchedHash;
                StateStore.SaveApplied(st);
                ExeScan verify = Scan(studio.ExePath);
                if (!verify.PatchedLooksComplete)
                {
                    string rbMsg;
                    RestoreExeFile(st, out rbMsg);
                    o.Message = "A verificação após a modificação falhou; alteração revertida. " + rbMsg;
                    return o;
                }
            }
            catch (Exception ex)
            {
                // exe is patched and state contains original backup; only the patched hash is missing
                o.Ok = true;
                o.ChangedExe = true;
                o.Notes = notes.ToString() + "Aviso: não foi possível concluir a verificação pós-aplicação (" + ex.Message + "). O backup original está em " + AppPaths.StateFile + ".";
                o.Message = "Tema aplicado.";
                InvalidateCaches();
                return o;
            }

            o.Ok = true;
            o.ChangedExe = true;
            o.Notes = notes.ToString();
            o.Message = "Tema aplicado. O Roblox Studio (versão " + studio.ShortVersion + ") vai carregar o tema ao abrir.";
            InvalidateCaches();
            return o;
        }

        /// <summary>Restores the exe bytes using the recorded backup. Returns false without writing if any offset looks unexpected.</summary>
        private static bool RestoreExeFile(AppliedState st, out string message)
        {
            message = "";
            if (!File.Exists(st.ExePath)) { message = "O executável registrado não existe mais; backup descartado."; return true; }
            byte[] orig = FromHex(st.OriginalBytesHex), patched = FromHex(st.PatchedBytesHex);
            if (orig == null || patched == null || orig.Length != 10 || patched.Length != 10) { message = "Backup inválido em state.json."; return false; }
            bool hasSig = st.SigOffset > 0;
            byte[] sigOrig = null, sigPatched = null;
            if (hasSig)
            {
                sigOrig = FromHex(st.SigOriginalHex); sigPatched = FromHex(st.SigPatchedHex);
                if (sigOrig == null || sigPatched == null || sigOrig.Length != 8 || sigPatched.Length != 8) { message = "Backup de assinatura inválido em state.json."; return false; }
            }
            try
            {
                using (FileStream fs = new FileStream(st.ExePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    if (fs.Length < 16) { message = "Executável truncado."; return false; }
                    bool[] needWrite = new bool[st.Offsets.Length];
                    for (int i = 0; i < st.Offsets.Length; i++)
                    {
                        fs.Position = st.Offsets[i];
                        byte[] cur = new byte[10];
                        int got = 0;
                        while (got < 10) { int r = fs.Read(cur, got, 10 - got); if (r <= 0) break; got += r; }
                        if (got != 10) { message = "Não foi possível ler o deslocamento " + st.Offsets[i] + "."; return false; }
                        if (BytesEqual(cur, patched)) needWrite[i] = true;
                        else if (BytesEqual(cur, orig)) needWrite[i] = false;
                        else { message = "Os bytes no deslocamento " + st.Offsets[i] + " não correspondem ao esperado; nada foi alterado."; return false; }
                    }
                    bool needSigWrite = false;
                    if (hasSig)
                    {
                        fs.Position = st.SigOffset;
                        byte[] cur = new byte[8];
                        int got = 0;
                        while (got < 8) { int r = fs.Read(cur, got, 8 - got); if (r <= 0) break; got += r; }
                        if (got != 8) { message = "Não foi possível ler o deslocamento de assinatura " + st.SigOffset + "."; return false; }
                        if (BytesEqual(cur, sigPatched)) needSigWrite = true;
                        else if (BytesEqual(cur, sigOrig)) needSigWrite = false;
                        else { message = "Os bytes no deslocamento de assinatura " + st.SigOffset + " não correspondem ao esperado; nada foi alterado."; return false; }
                    }
                    for (int i = 0; i < st.Offsets.Length; i++)
                    {
                        if (!needWrite[i]) continue;
                        fs.Position = st.Offsets[i];
                        fs.Write(orig, 0, orig.Length);
                    }
                    if (needSigWrite)
                    {
                        fs.Position = st.SigOffset;
                        fs.Write(sigOrig, 0, sigOrig.Length);
                    }
                    fs.Flush(true);
                }
            }
            catch (Exception ex) { message = "Falha ao restaurar o executável: " + ex.Message; return false; }

            // verify full hash when we know the original
            if (!string.IsNullOrEmpty(st.Sha256Original))
            {
                try
                {
                    string h = Sha256File(st.ExePath);
                    if (!string.Equals(h, st.Sha256Original, StringComparison.OrdinalIgnoreCase))
                    {
                        message = "Os bytes foram revertidos, mas o hash SHA-256 do executável não confere com o original registrado (outro programa pode ter alterado o arquivo).";
                        return false;
                    }
                }
                catch { }
            }
            return true;
        }

        public static void CleanupTargetThemeFiles(StringBuilder notes)
        {
            try
            {
                string[] names = { "FoundationDarkTheme.json", "FoundationLightTheme.json" };
                foreach (string n in names)
                {
                    string p = Path.Combine(AppPaths.TargetThemesDir, n);
                    if (File.Exists(p)) { File.Delete(p); if (notes != null) notes.Append("Arquivo removido: " + p + ". "); }
                }
                string[] dirs = { AppPaths.TargetThemesDir, @"C:\Platfor\Base\QtUI", @"C:\Platfor\Base", @"C:\Platfor" };
                foreach (string d in dirs)
                {
                    try { if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d, false); } catch { }
                }
            }
            catch (Exception ex) { if (notes != null) notes.Append("Não foi possível remover todos os arquivos em C:\\Platfor (" + ex.Message + "). "); }
        }

        public static ApplyOutcome Restore()
        {
            ApplyOutcome o = new ApplyOutcome();
            if (StudioLocator.IsRunning()) { o.Message = LockedMessage; return o; }
            AppliedState st = StateStore.LoadApplied();
            StringBuilder notes = new StringBuilder();
            if (st == null)
            {
                CleanupTargetThemeFiles(notes);
                o.Ok = true;
                o.Message = "Nada para restaurar: não há backup registrado (o executável do Studio nunca foi modificado pelo StudioChroma). " + notes.ToString();
                InvalidateCaches();
                return o;
            }
            bool existed = File.Exists(st.ExePath);
            string msg;
            bool ok = RestoreExeFile(st, out msg);
            if (!ok)
            {
                o.Message = "Restauração não concluída: " + msg + " O backup foi mantido em " + AppPaths.StateFile + ".";
                InvalidateCaches();
                return o;
            }
            string pmsg;
            if (!RestorePlugins(st, notes, out pmsg))
            {
                o.Message = "Restauração não concluída: " + pmsg + " O backup foi mantido em " + AppPaths.StateFile + ".";
                InvalidateCaches();
                return o;
            }
            StateStore.SaveApplied(null);
            DeletePluginBackups(st.VersionFolder);
            CleanupTargetThemeFiles(notes);
            InvalidateCaches();
            o.Ok = true;
            o.ChangedExe = existed;
            if (existed) o.Message = "Studio restaurado ao original. SHA-256 conferido com o backup. " + notes.ToString();
            else o.Message = "A versão do Studio que estava modificada não existe mais (" + VersionShort(st.VersionFolder) + "). Backup descartado e arquivos de tema removidos. " + notes.ToString();
            return o;
        }

        public static void LaunchStudio(StudioInfo studio)
        {
            if (studio == null) return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = studio.ExePath,
                WorkingDirectory = Path.GetDirectoryName(studio.ExePath),
                UseShellExecute = true
            });
        }
    }
}
