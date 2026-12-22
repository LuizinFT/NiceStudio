using System;
using System.Collections.Generic;

namespace StudioChroma
{
    /// <summary>A preset palette. Dark presets remap the stock dark palette (neutral roles + accent family).
    /// Light presets remap the stock light palette. "Extra" overrides win over everything else.</summary>
    public sealed class PalettePreset
    {
        public string Id;
        public string Name;
        public string Desc;
        public bool ForLight;
        public string Accent;          // default accent (RGB hex, no '#')
        // Dark presets: 12 neutral roles in this order:
        // Deep, Base, Surface, Surface2, Input, Raised, Control, Muted, Dim, Text2, Text1, Text0
        public string[] Neutrals;
        // Light presets: explicit stock-hex -> new-hex map for neutral colors
        public Dictionary<string, string> LightMap;
        // Extra stock-hex -> new-hex overrides (semantic / syntax colors)
        public Dictionary<string, string> Extra;

        public string[] SwatchHexes()
        {
            // 5 chips for preview card: base, surface, control, accent, text
            if (ForLight)
            {
                uint a = ColorUtil.FromRgbKey(Accent);
                string bg = "FFFFFF", sf = "EEEEF1", ct = "D5D7DD", tx = "000000";
                if (LightMap != null)
                {
                    LightMap.TryGetValue("FFFFFF", out bg); if (bg == null) bg = "FFFFFF";
                    LightMap.TryGetValue("EEEFF1", out sf); if (sf == null) sf = "EEEEF1";
                    LightMap.TryGetValue("D5D7DD", out ct); if (ct == null) ct = "D5D7DD";
                    LightMap.TryGetValue("000000", out tx); if (tx == null) tx = "000000";
                }
                return new[] { "#" + bg, "#" + sf, "#" + ct, "#" + Accent, "#" + tx };
            }
            if (Neutrals == null) return new[] { "#191A1F", "#202227", "#353741", "#" + Accent, "#E6E7EA" };
            return new[] { "#" + Neutrals[1], "#" + Neutrals[2], "#" + Neutrals[6], "#" + Accent, "#" + Neutrals[10] };
        }
    }

    public static class Presets
    {
        public const string DefaultId = "default";
        public const string DefaultLightId = "light-default";

        public static readonly PalettePreset[] All =
        {
            new PalettePreset
            {
                Id = "default", Name = "Roblox Padrão", Desc = "Cores originais do Studio (escuro)",
                Accent = "335FFF",
                Neutrals = new[] { "121215", "191A1F", "202227", "272930", "282931", "2E2E38", "353741", "494D5A", "6A6F81", "BCBEC8", "E6E7EA", "F7F7F8" }
            },
            new PalettePreset
            {
                Id = "amoled", Name = "AMOLED Preto", Desc = "Preto absoluto, contraste máximo",
                Accent = "4D8DFF",
                Neutrals = new[] { "000000", "030305", "0A0A0E", "111116", "0D0D12", "18181F", "22222C", "34343F", "70707E", "B9B9C4", "E8E8EF", "FFFFFF" }
            },
            new PalettePreset
            {
                Id = "midnight-purple", Name = "Roxo Meia-noite", Desc = "Roxo profundo com destaque violeta",
                Accent = "8B5CF6",
                Neutrals = new[] { "090512", "0F0A1B", "171026", "1F1633", "1B1230", "2A1E47", "35275E", "4E3E78", "8C7CB5", "CAC1E2", "EDE8FA", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "C084FC" }, { "F2BA2A", "FBBF24" }, { "8EE9B6", "5EEAD4" }, { "FAE4AA", "FDE68A" },
                    { "E75750", "FB7185" }, { "DF281F", "FB7185" }, { "F57630", "F59E0B" }
                }
            },
            new PalettePreset
            {
                Id = "nord", Name = "Nord", Desc = "Cinza-azulado nórdico e calmo",
                Accent = "88C0D0",
                Neutrals = new[] { "242933", "2E3440", "3B4252", "434C5E", "3B4252", "465066", "4C566A", "5E6A82", "8F9BB3", "C8D0DE", "E5E9F0", "ECEFF4" },
                Extra = new Dictionary<string, string>
                {
                    { "F57630", "D08770" }, { "E75750", "BF616A" }, { "DF281F", "BF616A" }, { "EB7973", "BF616A" },
                    { "F2BA2A", "EBCB8B" }, { "FAE4AA", "EBCB8B" }, { "1DB16A", "A3BE8C" }, { "8EE9B6", "A3BE8C" },
                    { "39C582", "A3BE8C" }, { "01381F", "2B4437" }, { "571E00", "4A2E33" }
                }
            },
            new PalettePreset
            {
                Id = "dracula", Name = "Dracula", Desc = "Roxo, rosa e ciano com fundo grafite",
                Accent = "BD93F9",
                Neutrals = new[] { "191A21", "21222C", "282A36", "2F3140", "282A36", "383A4A", "44475A", "5A5E75", "7F86A8", "C9CDE2", "F8F8F2", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF79C6" }, { "F2BA2A", "BD93F9" }, { "8EE9B6", "F1FA8C" }, { "FAE4AA", "50FA7B" },
                    { "70A0FF", "8BE9FD" }, { "E75750", "FF5555" }, { "DF281F", "FF5555" }, { "F57630", "FFB86C" },
                    { "1DB16A", "50FA7B" }, { "39C582", "50FA7B" }, { "01381F", "143D2E" }, { "571E00", "4A1F26" },
                    { "A766F5", "BD93F9" }, { "B682F7", "FF79C6" }, { "DF6AF7", "FF79C6" }, { "F38FB8", "FF79C6" },
                    { "533D02", "4D3A1E" }
                }
            },
            new PalettePreset
            {
                Id = "cyberpunk", Name = "Cyberpunk Neon", Desc = "Escuro com neon ciano, rosa e verde",
                Accent = "00E5FF",
                Neutrals = new[] { "05010D", "0A0616", "120A24", "1A0F33", "150C2B", "261547", "321C5C", "54398A", "8E72C4", "D6C6F5", "F3ECFF", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF2A6D" }, { "F2BA2A", "FCEE0A" }, { "8EE9B6", "05FFA1" }, { "FAE4AA", "FE53BB" },
                    { "E75750", "FF2A6D" }, { "DF281F", "FF2A6D" }, { "F57630", "FF9E00" }, { "1DB16A", "05FFA1" },
                    { "39C582", "05FFA1" }, { "01381F", "053B2E" }, { "571E00", "3D0F2E" }, { "976C00", "7A4A00" },
                    { "F38FB8", "FF7AC6" }, { "A766F5", "FE53BB" }, { "DF6AF7", "FE53BB" }
                }
            },
            new PalettePreset
            {
                Id = "graphite", Name = "Grafite & Turquesa", Desc = "Cinza neutro com destaque turquesa",
                Accent = "2DD4BF",
                Neutrals = new[] { "0D0F12", "13161A", "1A1E24", "21262E", "1E2329", "2A3039", "333A45", "46505D", "74808F", "B8C1CC", "E4E9EF", "FFFFFF" }
            },
            new PalettePreset
            {
                Id = "light-default", Name = "Roblox Padrão (Claro)", Desc = "Cores originais do tema claro",
                ForLight = true, Accent = "335FFF"
            },
            new PalettePreset
            {
                Id = "light-warm", Name = "Papel Quente", Desc = "Tema claro em tons de papel e âmbar",
                ForLight = true, Accent = "B45309",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "FAF6EF" }, { "F7F7F8", "F5F0E7" }, { "EEEFF1", "EEE8DC" }, { "E6E7EA", "E7DFD1" },
                    { "D5D7DD", "D9D0C0" }, { "BCBEC8", "BFB4A1" }, { "6A6F81", "72675A" }, { "494D5A", "5A4F42" },
                    { "000000", "201A12" }
                }
            },
            new PalettePreset
            {
                Id = "light-soft", Name = "Cinza Suave", Desc = "Tema claro em azul-acinzentado e céu",
                ForLight = true, Accent = "0EA5E9",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "F8FAFC" }, { "F7F7F8", "F1F5F9" }, { "EEEFF1", "E7EDF4" }, { "E6E7EA", "DFE7F0" },
                    { "D5D7DD", "CAD5E2" }, { "BCBEC8", "A9B7CA" }, { "6A6F81", "64748B" }, { "494D5A", "526174" },
                    { "000000", "0F172A" }
                }
            }
        };

        public static PalettePreset Find(string id, bool forLight)
        {
            PalettePreset fallback = null;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].ForLight == forLight)
                {
                    if (fallback == null) fallback = All[i];
                    if (All[i].Id == id) return All[i];
                }
            }
            return fallback;
        }

        public static List<PalettePreset> ForBase(bool forLight)
        {
            List<PalettePreset> l = new List<PalettePreset>();
            for (int i = 0; i < All.Length; i++) if (All[i].ForLight == forLight) l.Add(All[i]);
            return l;
        }

        public static string DefaultIdFor(bool forLight) { return forLight ? DefaultLightId : DefaultId; }

        /// <summary>Builds the stock-RGB -> new-RGB map (all keys are 6 uppercase hex digits, no '#').</summary>
        public static Dictionary<string, string> BuildMap(PalettePreset p, bool forLight, string accentOverride)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            // The stock preset without a custom accent must reproduce the original theme byte-for-byte.
            if (string.IsNullOrEmpty(accentOverride) && (p.Id == DefaultId || p.Id == DefaultLightId)) return map;
            string accentKey = accentOverride;
            if (string.IsNullOrEmpty(accentKey)) accentKey = p.Accent;
            if (string.IsNullOrEmpty(accentKey)) accentKey = "335FFF";
            uint A = ColorUtil.FromRgbKey(accentKey);
            uint white = 0xFFFFFFFFu, black = 0xFF000000u;

            if (!forLight)
            {
                string[] neutralStock = { "121215", "191A1F", "202227", "272930", "282931", "2E2E38", "353741", "494D5A", "6A6F81", "BCBEC8", "E6E7EA", "F7F7F8" };
                string[] n = (p.Neutrals != null && p.Neutrals.Length == 12) ? p.Neutrals : neutralStock;
                for (int i = 0; i < 12; i++) map[neutralStock[i]] = n[i];
                map["FFFFFF"] = "FFFFFF";
                map["000000"] = "000000";
                // alpha-carrier / gray literals that are variants of the neutral roles
                map["353535"] = n[6];
                map["191919"] = n[1];
                map["CCCCCC"] = n[9];
                map["DDDDDD"] = n[10];
                map["BBBBBB"] = n[9];
                map["B5C2BD"] = n[9];

                uint deep = ColorUtil.FromRgbKey(n[0]);
                map["335FFF"] = ColorUtil.RgbKey(A);
                map["528BFF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.18));
                map["002DD6"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.25));
                map["002299"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.42));
                map["0027B8"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.32));
                map["13235D"] = ColorUtil.RgbKey(ColorUtil.Mix(A, deep, 0.68));
                map["8FB4FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.48));
                map["70A0FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.32));
                map["ADC9FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.58));
                map["00145C"] = ColorUtil.RgbKey(ColorUtil.Mix(A, deep, 0.80));
                map["D0D9FB"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.80));
                map["00A2FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.30));
            }
            else
            {
                if (p.LightMap != null)
                    foreach (KeyValuePair<string, string> kv in p.LightMap) map[kv.Key] = kv.Value;
                map["FFFFFF"] = map.ContainsKey("FFFFFF") ? map["FFFFFF"] : "FFFFFF";
                map["000000"] = map.ContainsKey("000000") ? map["000000"] : "000000";

                map["335FFF"] = ColorUtil.RgbKey(A);
                map["528BFF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.16));
                map["002DD6"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.18));
                map["002299"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.30));
                map["0027B8"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.24));
                map["EBF1FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.88));
                map["D0DAFE"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.78));
                map["CCDDFF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.72));
                map["70A0FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.35));
                map["0035F5"] = ColorUtil.RgbKey(ColorUtil.Mix(A, black, 0.22));
                map["8FB4FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.45));
                map["ADC9FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.55));
                map["00A2FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.28));
                map["33B4FF"] = ColorUtil.RgbKey(ColorUtil.Mix(A, white, 0.36));
            }

            if (p.Extra != null)
                foreach (KeyValuePair<string, string> kv in p.Extra) map[kv.Key] = kv.Value;
            return map;
        }

        /// <summary>Applies the RGB map to a color string (#RRGGBB or #AARRGGBB), preserving alpha.</summary>
        public static string TransformHex(string hex, Dictionary<string, string> map)
        {
            if (!ColorUtil.IsEditableHex(hex)) return hex;
            bool alpha = hex.Length == 9;
            string rgb = (alpha ? hex.Substring(3) : hex.Substring(1)).ToUpperInvariant();
            string mapped;
            if (!map.TryGetValue(rgb, out mapped) || mapped == null) return hex;
            return (alpha ? "#" + hex.Substring(1, 2) : "#") + mapped;
        }

        public static string NormalizeAccent(string input)
        {
            string s = ColorUtil.NormalizeInput(input, false);
            return s == null ? null : s.Substring(1);
        }
    }
}
