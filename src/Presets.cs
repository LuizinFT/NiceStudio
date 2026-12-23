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
                Id = "catppuccin-mocha", Name = "Catppuccin Mocha", Desc = "Catppuccin oficial: escuro quente e suave",
                Accent = "CBA6F7",
                Neutrals = new[] { "11111B", "181825", "1E1E2E", "313244", "313244", "45475A", "585B70", "6C7086", "7F849C", "A6ADC8", "BAC2DE", "CDD6F4" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F38BA8" }, { "F2BA2A", "F9E2AF" }, { "8EE9B6", "A6E3A1" }, { "FAE4AA", "94E2D5" },
                    { "E75750", "F38BA8" }, { "DF281F", "F38BA8" }, { "F57630", "FAB387" }, { "1DB16A", "A6E3A1" },
                    { "39C582", "A6E3A1" }, { "70A0FF", "89B4FA" }, { "A766F5", "CBA6F7" }, { "B682F7", "CBA6F7" },
                    { "DF6AF7", "F5C2E7" }, { "F38FB8", "F5C2E7" }
                }
            },
            new PalettePreset
            {
                Id = "catppuccin-macchiato", Name = "Catppuccin Macchiato", Desc = "Catppuccin oficial: escuro azulado",
                Accent = "C6A0F6",
                Neutrals = new[] { "181926", "1E2030", "24273A", "363A4F", "363A4F", "494D64", "5B6078", "6E738D", "8087A2", "A5ADCB", "B8C0E0", "CAD3F5" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "ED8796" }, { "F2BA2A", "EED49F" }, { "8EE9B6", "A6DA95" }, { "FAE4AA", "8BD5CA" },
                    { "E75750", "ED8796" }, { "DF281F", "ED8796" }, { "F57630", "F5A97F" }, { "1DB16A", "A6DA95" },
                    { "39C582", "A6DA95" }, { "70A0FF", "8AADF4" }, { "A766F5", "C6A0F6" }, { "B682F7", "C6A0F6" },
                    { "DF6AF7", "F5BDE6" }, { "F38FB8", "F5BDE6" }
                }
            },
            new PalettePreset
            {
                Id = "catppuccin-frappe", Name = "Catppuccin Frappé", Desc = "Catppuccin oficial: escuro acinzentado",
                Accent = "CA9EE6",
                Neutrals = new[] { "232634", "292C3C", "303446", "414559", "414559", "51576D", "626880", "737994", "838BA7", "A5ADCE", "B5BFE2", "C6D0F5" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E78284" }, { "F2BA2A", "E5C890" }, { "8EE9B6", "A6D189" }, { "FAE4AA", "81C8BE" },
                    { "E75750", "E78284" }, { "DF281F", "E78284" }, { "F57630", "EF9F76" }, { "1DB16A", "A6D189" },
                    { "39C582", "A6D189" }, { "70A0FF", "8CAAEE" }, { "A766F5", "CA9EE6" }, { "B682F7", "CA9EE6" },
                    { "DF6AF7", "F4B8E4" }, { "F38FB8", "F4B8E4" }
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
                Id = "ocean", Name = "Oceano Profundo", Desc = "Azul-marinho com detalhes em ciano",
                Accent = "38BDF8",
                Neutrals = new[] { "071521", "0B1F2E", "102B3D", "16384D", "123246", "1B465F", "225873", "3A7592", "76A8BF", "B8D5E2", "E7F4FA", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FB7185" }, { "F2BA2A", "FBBF24" }, { "8EE9B6", "5EEAD4" },
                    { "E75750", "F87171" }, { "DF281F", "F87171" }, { "F57630", "F59E0B" }
                }
            },
            new PalettePreset
            {
                Id = "forest", Name = "Floresta", Desc = "Verde profundo e tons naturais",
                Accent = "4ADE80",
                Neutrals = new[] { "08140D", "0F1F15", "17291D", "203628", "1B3021", "294333", "365744", "4F735B", "8EAD96", "C3D8C8", "EAF4EC", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FCA5A5" }, { "F2BA2A", "FACC15" }, { "8EE9B6", "86EFAC" },
                    { "E75750", "FB7185" }, { "DF281F", "FB7185" }, { "F57630", "D97706" }
                }
            },
            new PalettePreset
            {
                Id = "rose", Name = "Rosa Neon", Desc = "Grafite com realces em rosa e magenta",
                Accent = "F472B6",
                Neutrals = new[] { "170B13", "21101B", "2D1725", "3A1D30", "321827", "4B263A", "63334C", "84506B", "B98AA0", "DCC1CF", "F7EAF1", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FDA4AF" }, { "F2BA2A", "F9A8D4" }, { "8EE9B6", "86EFAC" },
                    { "E75750", "FB7185" }, { "DF281F", "FB7185" }, { "F57630", "FB923C" }
                }
            },
            new PalettePreset
            {
                Id = "solarized", Name = "Solarized Noite", Desc = "Azul-petróleo com detalhes dourados",
                Accent = "B58900",
                Neutrals = new[] { "00252E", "073642", "0B414D", "164C58", "0B414D", "245765", "316A78", "527E89", "839FA7", "B5C8CC", "E6EFF0", "FDF6E3" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "CB4B16" }, { "F2BA2A", "B58900" }, { "8EE9B6", "859900" },
                    { "E75750", "DC322F" }, { "DF281F", "DC322F" }, { "F57630", "CB4B16" }
                }
            },
            new PalettePreset
            {
                Id = "monokai", Name = "Monokai", Desc = "Tema escuro com cores vibrantes de editor",
                Accent = "A6E22E",
                Neutrals = new[] { "171814", "1E1F1C", "272822", "34352E", "272822", "3E4037", "55564D", "75766A", "A3A497", "C5C6B8", "F2F2E9", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F92672" }, { "F2BA2A", "E6DB74" }, { "8EE9B6", "A6E22E" },
                    { "E75750", "F92672" }, { "DF281F", "F92672" }, { "F57630", "FD971F" }
                }
            },
            // ------------------------------------------------------------------
            // Temas escuros adicionais inspirados em famílias populares de editores
            new PalettePreset
            {
                Id = "tokyo-night", Name = "Tokyo Night", Desc = "Azul noturno com acentos violeta e ciano",
                Accent = "7AA2F7",
                Neutrals = new[] { "16161E", "1A1B26", "24283B", "292E42", "222436", "343B58", "414868", "565F89", "787C99", "A9B1D6", "C0CAF5", "C0CAF5" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F7768E" }, { "F2BA2A", "E0AF68" }, { "8EE9B6", "9ECE6A" }, { "FAE4AA", "73DACA" },
                    { "E75750", "F7768E" }, { "DF281F", "F7768E" }, { "F57630", "FF9E64" }, { "1DB16A", "9ECE6A" },
                    { "39C582", "9ECE6A" }, { "70A0FF", "7AA2F7" }, { "A766F5", "BB9AF7" }, { "B682F7", "BB9AF7" }
                }
            },
            new PalettePreset
            {
                Id = "tokyo-night-storm", Name = "Tokyo Night Storm", Desc = "Tokyo Night com superfícies mais claras",
                Accent = "82AAFF",
                Neutrals = new[] { "1A1B26", "1F2335", "24283B", "2F3549", "292E42", "3B4261", "414868", "565F89", "7982A9", "A9B1D6", "C0CAF5", "C0CAF5" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F7768E" }, { "F2BA2A", "E0AF68" }, { "8EE9B6", "9ECE6A" }, { "FAE4AA", "73DACA" },
                    { "E75750", "F7768E" }, { "DF281F", "F7768E" }, { "F57630", "FF9E64" }, { "1DB16A", "9ECE6A" },
                    { "39C582", "9ECE6A" }, { "70A0FF", "82AAFF" }, { "A766F5", "BB9AF7" }, { "B682F7", "BB9AF7" }
                }
            },
            new PalettePreset
            {
                Id = "one-dark-pro", Name = "One Dark Pro", Desc = "Equilíbrio clássico de azul, laranja e verde",
                Accent = "61AFEF",
                Neutrals = new[] { "20232A", "21252B", "282C34", "31363F", "2C313A", "3A404B", "454C59", "5C6370", "7F848E", "ABB2BF", "D7DAE0", "DFE2E8" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E06C75" }, { "F2BA2A", "E5C07B" }, { "8EE9B6", "98C379" }, { "FAE4AA", "56B6C2" },
                    { "E75750", "E06C75" }, { "DF281F", "E06C75" }, { "F57630", "D19A66" }, { "1DB16A", "98C379" },
                    { "39C582", "98C379" }, { "70A0FF", "61AFEF" }, { "A766F5", "C678DD" }, { "B682F7", "C678DD" }
                }
            },
            new PalettePreset
            {
                Id = "github-dark", Name = "GitHub Dark", Desc = "Grafite neutro com azul de destaque",
                Accent = "2F81F7",
                Neutrals = new[] { "010409", "0D1117", "161B22", "21262D", "161B22", "30363D", "484F58", "6E7681", "8B949E", "B1BAC4", "E6EDF3", "F0F6FC" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF7B72" }, { "F2BA2A", "D29922" }, { "8EE9B6", "3FB950" }, { "FAE4AA", "39C5CF" },
                    { "E75750", "FF7B72" }, { "DF281F", "FF7B72" }, { "F57630", "FFA657" }, { "1DB16A", "3FB950" },
                    { "39C582", "3FB950" }, { "70A0FF", "79C0FF" }, { "A766F5", "D2A8FF" }, { "B682F7", "D2A8FF" }
                }
            },
            new PalettePreset
            {
                Id = "github-dark-dimmed", Name = "GitHub Dark Dimmed", Desc = "GitHub escuro com contraste suavizado",
                Accent = "6CB6FF",
                Neutrals = new[] { "1C2128", "22272E", "2D333B", "373E47", "2D333B", "444C56", "545D68", "768390", "909DAB", "ADBAC7", "CDD9E5", "DAE2EA" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F47067" }, { "F2BA2A", "DDBD7F" }, { "8EE9B6", "8DDB8C" }, { "FAE4AA", "6BCBDA" },
                    { "E75750", "F47067" }, { "DF281F", "F47067" }, { "F57630", "E09B5F" }, { "1DB16A", "8DDB8C" },
                    { "39C582", "8DDB8C" }, { "70A0FF", "6CB6FF" }, { "A766F5", "D8A9FF" }, { "B682F7", "D8A9FF" }
                }
            },
            new PalettePreset
            {
                Id = "rose-pine", Name = "Rosé Pine", Desc = "Violeta profundo com rosa e tons naturais",
                Accent = "C4A7E7",
                Neutrals = new[] { "191724", "1F1D2E", "26233A", "2A283E", "26233A", "393552", "44415A", "6E6A86", "908CAA", "B8B5D1", "E0DEF4", "E0DEF4" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "EB6F92" }, { "F2BA2A", "F6C177" }, { "8EE9B6", "31748F" }, { "FAE4AA", "9CCFD8" },
                    { "E75750", "EB6F92" }, { "DF281F", "EB6F92" }, { "F57630", "F6C177" }, { "1DB16A", "31748F" },
                    { "39C582", "31748F" }, { "70A0FF", "C4A7E7" }, { "A766F5", "C4A7E7" }, { "B682F7", "C4A7E7" }
                }
            },
            new PalettePreset
            {
                Id = "rose-pine-moon", Name = "Rosé Pine Moon", Desc = "Rosé Pine mais escuro e azulado",
                Accent = "3E8FB0",
                Neutrals = new[] { "232136", "2A273F", "393552", "44415A", "393552", "56526E", "6E6A86", "817C9C", "9893B8", "C4C0E0", "E0DEF4", "E0DEF4" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "EB6F92" }, { "F2BA2A", "F6C177" }, { "8EE9B6", "3E8FB0" }, { "FAE4AA", "9CCFD8" },
                    { "E75750", "EB6F92" }, { "DF281F", "EB6F92" }, { "F57630", "F6C177" }, { "1DB16A", "3E8FB0" },
                    { "39C582", "3E8FB0" }, { "70A0FF", "3E8FB0" }, { "A766F5", "C4A7E7" }, { "B682F7", "C4A7E7" }
                }
            },
            new PalettePreset
            {
                Id = "gruvbox-dark", Name = "Gruvbox Dark", Desc = "Retrô quente com marrons, laranja e verde",
                Accent = "FE8019",
                Neutrals = new[] { "1D2021", "282828", "3C3836", "504945", "3C3836", "665C54", "7C6F64", "928374", "A89984", "BDAE93", "D5C4A1", "EBDBB2" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FB4934" }, { "F2BA2A", "FABD2F" }, { "8EE9B6", "B8BB26" }, { "FAE4AA", "8EC07C" },
                    { "E75750", "FB4934" }, { "DF281F", "FB4934" }, { "F57630", "FE8019" }, { "1DB16A", "B8BB26" },
                    { "39C582", "B8BB26" }, { "70A0FF", "83A598" }, { "A766F5", "D3869B" }, { "B682F7", "D3869B" }
                }
            },
            new PalettePreset
            {
                Id = "gruvbox-dark-hard", Name = "Gruvbox Dark Hard", Desc = "Gruvbox com fundo mais profundo",
                Accent = "FE8019",
                Neutrals = new[] { "1B1B1B", "1D2021", "282828", "3C3836", "282828", "504945", "665C54", "7C6F64", "928374", "BDAE93", "D5C4A1", "EBDBB2" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FB4934" }, { "F2BA2A", "FABD2F" }, { "8EE9B6", "B8BB26" }, { "FAE4AA", "8EC07C" },
                    { "E75750", "FB4934" }, { "DF281F", "FB4934" }, { "F57630", "FE8019" }, { "1DB16A", "B8BB26" },
                    { "39C582", "B8BB26" }, { "70A0FF", "83A598" }, { "A766F5", "D3869B" }, { "B682F7", "D3869B" }
                }
            },
            new PalettePreset
            {
                Id = "everforest-dark", Name = "Everforest Dark", Desc = "Verde floresta suave e terroso",
                Accent = "A7C080",
                Neutrals = new[] { "232A2E", "2D353B", "343F44", "3D484D", "343F44", "475258", "56635F", "7A8478", "859289", "9DA9A0", "D3C6AA", "D3C6AA" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E67E80" }, { "F2BA2A", "DBBC7F" }, { "8EE9B6", "A7C080" }, { "FAE4AA", "83C092" },
                    { "E75750", "E67E80" }, { "DF281F", "E67E80" }, { "F57630", "E69875" }, { "1DB16A", "A7C080" },
                    { "39C582", "A7C080" }, { "70A0FF", "7FBBB3" }, { "A766F5", "D699B6" }, { "B682F7", "D699B6" }
                }
            },
            new PalettePreset
            {
                Id = "everforest-dark-hard", Name = "Everforest Dark Hard", Desc = "Everforest com fundo de alto contraste",
                Accent = "A7C080",
                Neutrals = new[] { "1E2326", "272E33", "2E383C", "374145", "2E383C", "414B50", "4F5B58", "6F7A74", "829181", "9DA9A0", "D3C6AA", "D3C6AA" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E67E80" }, { "F2BA2A", "DBBC7F" }, { "8EE9B6", "A7C080" }, { "FAE4AA", "83C092" },
                    { "E75750", "E67E80" }, { "DF281F", "E67E80" }, { "F57630", "E69875" }, { "1DB16A", "A7C080" },
                    { "39C582", "A7C080" }, { "70A0FF", "7FBBB3" }, { "A766F5", "D699B6" }, { "B682F7", "D699B6" }
                }
            },
            new PalettePreset
            {
                Id = "kanagawa-wave", Name = "Kanagawa Wave", Desc = "Azul-índigo inspirado em pintura japonesa",
                Accent = "7E9CD8",
                Neutrals = new[] { "1F1F28", "2A2A37", "363646", "54546D", "363646", "494959", "5D5D72", "727169", "8A8980", "C8C093", "DCD7BA", "DCD7BA" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E46876" }, { "F2BA2A", "E6C384" }, { "8EE9B6", "98BB6C" }, { "FAE4AA", "7AA89F" },
                    { "E75750", "E46876" }, { "DF281F", "E46876" }, { "F57630", "FFA066" }, { "1DB16A", "98BB6C" },
                    { "39C582", "98BB6C" }, { "70A0FF", "7E9CD8" }, { "A766F5", "957FB8" }, { "B682F7", "957FB8" }
                }
            },
            new PalettePreset
            {
                Id = "kanagawa-dragon", Name = "Kanagawa Dragon", Desc = "Carvão profundo com ferrugem e musgo",
                Accent = "C4B28A",
                Neutrals = new[] { "0D0C0C", "181616", "282727", "393836", "282727", "4A4845", "625E5A", "737C73", "A09C93", "C5C9C5", "C8C093", "C8C093" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "C4746E" }, { "F2BA2A", "C4B28A" }, { "8EE9B6", "87A987" }, { "FAE4AA", "8EA4A2" },
                    { "E75750", "C4746E" }, { "DF281F", "C4746E" }, { "F57630", "B98D7B" }, { "1DB16A", "87A987" },
                    { "39C582", "87A987" }, { "70A0FF", "8BA4B0" }, { "A766F5", "A292A3" }, { "B682F7", "A292A3" }
                }
            },
            new PalettePreset
            {
                Id = "material-darker", Name = "Material Darker", Desc = "Material escuro com superfícies grafite",
                Accent = "82AAFF",
                Neutrals = new[] { "101010", "212121", "303030", "424242", "303030", "4A4A4A", "616161", "757575", "9E9E9E", "BDBDBD", "EEEEEE", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F07178" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "C3E88D" }, { "FAE4AA", "89DDFF" },
                    { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "F78C6C" }, { "1DB16A", "C3E88D" },
                    { "39C582", "C3E88D" }, { "70A0FF", "82AAFF" }, { "A766F5", "C792EA" }, { "B682F7", "C792EA" }
                }
            },
            new PalettePreset
            {
                Id = "material-ocean", Name = "Material Ocean", Desc = "Azul profundo com realces turquesa",
                Accent = "80CBC4",
                Neutrals = new[] { "0F111A", "0F111A", "1B1E2B", "292D3E", "1B1E2B", "34394E", "444A60", "676E95", "8F93A2", "BFC7D5", "EEFFFF", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F07178" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "C3E88D" }, { "FAE4AA", "80CBC4" },
                    { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "F78C6C" }, { "1DB16A", "C3E88D" },
                    { "39C582", "C3E88D" }, { "70A0FF", "82AAFF" }, { "A766F5", "C792EA" }, { "B682F7", "C792EA" }
                }
            },
            new PalettePreset
            {
                Id = "palenight", Name = "Material Palenight", Desc = "Índigo suave com lavanda e rosa",
                Accent = "C792EA",
                Neutrals = new[] { "292D3E", "292D3E", "32374D", "3C435E", "32374D", "444B68", "565F89", "676E95", "8796B0", "A6ACCD", "EEFFFF", "EEFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F07178" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "C3E88D" }, { "FAE4AA", "89DDFF" },
                    { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "F78C6C" }, { "1DB16A", "C3E88D" },
                    { "39C582", "C3E88D" }, { "70A0FF", "82AAFF" }, { "A766F5", "C792EA" }, { "B682F7", "C792EA" }
                }
            },
            new PalettePreset
            {
                Id = "ayu-dark", Name = "Ayu Dark", Desc = "Carvão minimalista com laranja solar",
                Accent = "FFB454",
                Neutrals = new[] { "0B0E14", "0F1419", "131A24", "1B2733", "131A24", "253340", "34404B", "5C6773", "707A84", "A0AAB5", "BFBDB6", "E6E1CF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F07178" }, { "F2BA2A", "FFB454" }, { "8EE9B6", "AAD94C" }, { "FAE4AA", "95E6CB" },
                    { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "FF8F40" }, { "1DB16A", "AAD94C" },
                    { "39C582", "AAD94C" }, { "70A0FF", "59C2FF" }, { "A766F5", "D2A6FF" }, { "B682F7", "D2A6FF" }
                }
            },
            new PalettePreset
            {
                Id = "ayu-mirage", Name = "Ayu Mirage", Desc = "Azul petróleo com acentos quentes",
                Accent = "FFCC66",
                Neutrals = new[] { "171B24", "1F2430", "242936", "2D3443", "242936", "3A4252", "4D5566", "707A8C", "8A9199", "B8C0CC", "D9D7CE", "F3F4F5" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F28779" }, { "F2BA2A", "FFCC66" }, { "8EE9B6", "D5FF80" }, { "FAE4AA", "95E6CB" },
                    { "E75750", "F28779" }, { "DF281F", "F28779" }, { "F57630", "FFAD66" }, { "1DB16A", "D5FF80" },
                    { "39C582", "D5FF80" }, { "70A0FF", "73D0FF" }, { "A766F5", "D4BFFF" }, { "B682F7", "D4BFFF" }
                }
            },
            new PalettePreset
            {
                Id = "night-owl", Name = "Night Owl", Desc = "Azul-marinho com ciano e coral",
                Accent = "82AAFF",
                Neutrals = new[] { "010B16", "011627", "0B2942", "0B3558", "0B2942", "17466B", "234D70", "5F7E97", "7E9AB0", "A7C5D6", "D6DEEB", "D6DEEB" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "EF5350" }, { "F2BA2A", "ECC48D" }, { "8EE9B6", "22DA6E" }, { "FAE4AA", "21C7A8" },
                    { "E75750", "EF5350" }, { "DF281F", "EF5350" }, { "F57630", "F78C6C" }, { "1DB16A", "22DA6E" },
                    { "39C582", "22DA6E" }, { "70A0FF", "82AAFF" }, { "A766F5", "C792EA" }, { "B682F7", "C792EA" }
                }
            },
            new PalettePreset
            {
                Id = "horizon", Name = "Horizon", Desc = "Fundo ameixa com cores quentes e vibrantes",
                Accent = "E95678",
                Neutrals = new[] { "1C1E26", "232530", "2E303E", "393B4A", "2E303E", "454758", "5C5F71", "777B8C", "9295A5", "BDBEC9", "D5D8DA", "F9CEC3" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E95678" }, { "F2BA2A", "FAB795" }, { "8EE9B6", "09F7A0" }, { "FAE4AA", "25B0BC" },
                    { "E75750", "E95678" }, { "DF281F", "E95678" }, { "F57630", "F9A875" }, { "1DB16A", "09F7A0" },
                    { "39C582", "09F7A0" }, { "70A0FF", "25B0BC" }, { "A766F5", "B877DB" }, { "B682F7", "B877DB" }
                }
            },
            new PalettePreset
            {
                Id = "synthwave-84", Name = "SynthWave '84", Desc = "Neon retrô com rosa, roxo e azul elétrico",
                Accent = "FF7EDB",
                Neutrals = new[] { "241B2F", "262335", "2A2139", "34294F", "2A2139", "46345E", "594477", "77639A", "A18BC1", "C8B6E2", "F0E6FF", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FE4450" }, { "F2BA2A", "F97E72" }, { "8EE9B6", "72F1B8" }, { "FAE4AA", "36F9F6" },
                    { "E75750", "FE4450" }, { "DF281F", "FE4450" }, { "F57630", "F97E72" }, { "1DB16A", "72F1B8" },
                    { "39C582", "72F1B8" }, { "70A0FF", "36F9F6" }, { "A766F5", "FF7EDB" }, { "B682F7", "FF7EDB" }
                }
            },
            new PalettePreset
            {
                Id = "cobalt2", Name = "Cobalt2", Desc = "Azul intenso com amarelo e ciano",
                Accent = "0088FF",
                Neutrals = new[] { "002240", "002451", "003366", "004080", "003366", "124F88", "1B5D96", "4D78A5", "80A5CC", "B0C7E2", "FFFFFF", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF628C" }, { "F2BA2A", "FFC600" }, { "8EE9B6", "3AD900" }, { "FAE4AA", "80FCFF" },
                    { "E75750", "FF628C" }, { "DF281F", "FF628C" }, { "F57630", "FF9D00" }, { "1DB16A", "3AD900" },
                    { "39C582", "3AD900" }, { "70A0FF", "0088FF" }, { "A766F5", "FF9DFF" }, { "B682F7", "FF9DFF" }
                }
            },
            new PalettePreset
            {
                Id = "shades-of-purple", Name = "Shades of Purple", Desc = "Roxo profundo com amarelo elétrico",
                Accent = "B362FF",
                Neutrals = new[] { "1E1E3F", "2D2B55", "343267", "3F3D7A", "343267", "4E4B8E", "625FA3", "8582BB", "A5A3CF", "C4C2E0", "FFFFFF", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF628C" }, { "F2BA2A", "FAD000" }, { "8EE9B6", "3AD900" }, { "FAE4AA", "9EFFFF" },
                    { "E75750", "FF628C" }, { "DF281F", "FF628C" }, { "F57630", "FF9D00" }, { "1DB16A", "3AD900" },
                    { "39C582", "3AD900" }, { "70A0FF", "9EFFFF" }, { "A766F5", "B362FF" }, { "B682F7", "B362FF" }
                }
            },
            new PalettePreset
            {
                Id = "panda", Name = "Panda", Desc = "Grafite macio com rosa, azul e verde",
                Accent = "19F9D8",
                Neutrals = new[] { "1D1E20", "292A2B", "31353A", "3B4048", "31353A", "484E57", "5A626D", "777F8B", "929AA5", "C0C6CE", "E6E6E6", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF2C70" }, { "F2BA2A", "FFB86C" }, { "8EE9B6", "19F9D8" }, { "FAE4AA", "6FC1FF" },
                    { "E75750", "FF2C70" }, { "DF281F", "FF2C70" }, { "F57630", "FFB86C" }, { "1DB16A", "19F9D8" },
                    { "39C582", "19F9D8" }, { "70A0FF", "6FC1FF" }, { "A766F5", "FF75B5" }, { "B682F7", "FF75B5" }
                }
            },
            new PalettePreset
            {
                Id = "moonfly", Name = "Moonfly", Desc = "Preto azulado com cores vivas e precisas",
                Accent = "80A0FF",
                Neutrals = new[] { "080808", "121212", "1C1C1C", "262626", "1C1C1C", "333333", "444444", "666666", "888888", "AAAAAA", "D0D0D0", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF5454" }, { "F2BA2A", "E3C78A" }, { "8EE9B6", "8CCF7E" }, { "FAE4AA", "79DAC8" },
                    { "E75750", "FF5454" }, { "DF281F", "FF5454" }, { "F57630", "FF9E64" }, { "1DB16A", "8CCF7E" },
                    { "39C582", "8CCF7E" }, { "70A0FF", "80A0FF" }, { "A766F5", "CF87E8" }, { "B682F7", "CF87E8" }
                }
            },
            new PalettePreset
            {
                Id = "nightfly", Name = "Nightfly", Desc = "Azul profundo com contrastes frios",
                Accent = "80A0FF",
                Neutrals = new[] { "080C14", "0C101B", "111827", "1B2638", "111827", "26364B", "34465C", "52647A", "71849B", "A4B1C2", "D6DEEB", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FC514E" }, { "F2BA2A", "E3C78A" }, { "8EE9B6", "A1CD5E" }, { "FAE4AA", "37C5AB" },
                    { "E75750", "FC514E" }, { "DF281F", "FC514E" }, { "F57630", "FCA369" }, { "1DB16A", "A1CD5E" },
                    { "39C582", "A1CD5E" }, { "70A0FF", "80A0FF" }, { "A766F5", "C792EA" }, { "B682F7", "C792EA" }
                }
            },
            new PalettePreset
            {
                Id = "oxocarbon", Name = "Oxocarbon", Desc = "Preto minimalista com tons frios e discretos",
                Accent = "78A9FF",
                Neutrals = new[] { "000000", "0F0F0F", "161616", "262626", "161616", "353535", "525252", "6F6F6F", "8D8D8D", "B0B0B0", "E0E0E0", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "EE5396" }, { "F2BA2A", "D0A215" }, { "8EE9B6", "42BE65" }, { "FAE4AA", "33B1FF" },
                    { "E75750", "EE5396" }, { "DF281F", "EE5396" }, { "F57630", "FF832B" }, { "1DB16A", "42BE65" },
                    { "39C582", "42BE65" }, { "70A0FF", "78A9FF" }, { "A766F5", "BE95FF" }, { "B682F7", "BE95FF" }
                }
            },
            new PalettePreset
            {
                Id = "sonokai", Name = "Sonokai", Desc = "Cores intensas sobre carvão arroxeado",
                Accent = "9ED072",
                Neutrals = new[] { "181819", "222327", "2D2E33", "383A42", "2D2E33", "44464F", "555761", "737680", "92959F", "BFC3CA", "E2E2E3", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FC5D7C" }, { "F2BA2A", "E7C664" }, { "8EE9B6", "9ED072" }, { "FAE4AA", "76CCE0" },
                    { "E75750", "FC5D7C" }, { "DF281F", "FC5D7C" }, { "F57630", "F39660" }, { "1DB16A", "9ED072" },
                    { "39C582", "9ED072" }, { "70A0FF", "76CCE0" }, { "A766F5", "B39DF3" }, { "B682F7", "B39DF3" }
                }
            },
            new PalettePreset
            {
                Id = "zenburn", Name = "Zenburn", Desc = "Verde acinzentado e baixo brilho",
                Accent = "DFAF8F",
                Neutrals = new[] { "1F1F1F", "2B2B2B", "3F3F3F", "4F4F4F", "3F3F3F", "5F5F5F", "6F6F6F", "7F9F7F", "9F9F9F", "BFBFBF", "DCDCCC", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "CC9393" }, { "F2BA2A", "F0DFAF" }, { "8EE9B6", "7F9F7F" }, { "FAE4AA", "93E0E3" },
                    { "E75750", "CC9393" }, { "DF281F", "CC9393" }, { "F57630", "DFAF8F" }, { "1DB16A", "7F9F7F" },
                    { "39C582", "7F9F7F" }, { "70A0FF", "8CD0D3" }, { "A766F5", "DC8CC3" }, { "B682F7", "DC8CC3" }
                }
            },
            new PalettePreset
            {
                Id = "snazzy", Name = "Snazzy", Desc = "Fundo violeta com acentos neon",
                Accent = "57C7FF",
                Neutrals = new[] { "282A36", "282A36", "343746", "43465A", "343746", "4B4F65", "5A5F78", "777C98", "9AA0B8", "C5C8D7", "EFF0EB", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "FF5C57" }, { "F2BA2A", "F3F99D" }, { "8EE9B6", "5AF78E" }, { "FAE4AA", "9AEDFE" },
                    { "E75750", "FF5C57" }, { "DF281F", "FF5C57" }, { "F57630", "FF9F43" }, { "1DB16A", "5AF78E" },
                    { "39C582", "5AF78E" }, { "70A0FF", "57C7FF" }, { "A766F5", "FF6AC1" }, { "B682F7", "FF6AC1" }
                }
            },
            new PalettePreset
            {
                Id = "vercel-dark", Name = "Vercel Dark", Desc = "Preto minimalista com branco e azul",
                Accent = "0070F3",
                Neutrals = new[] { "000000", "0A0A0A", "171717", "262626", "171717", "333333", "404040", "737373", "A3A3A3", "D4D4D4", "FAFAFA", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "EE0000" }, { "F2BA2A", "F5A623" }, { "8EE9B6", "00A86B" }, { "FAE4AA", "0070F3" },
                    { "E75750", "EE0000" }, { "DF281F", "EE0000" }, { "F57630", "F5A623" }, { "1DB16A", "00A86B" },
                    { "39C582", "00A86B" }, { "70A0FF", "3291FF" }, { "A766F5", "7928CA" }, { "B682F7", "7928CA" }
                }
            },
            new PalettePreset
            {
                Id = "duskfox", Name = "Nightfox — Duskfox", Desc = "Violeta crepuscular com rosa e azul",
                Accent = "A3A1F7",
                Neutrals = new[] { "232136", "2D2A45", "393552", "44415A", "393552", "56526E", "6E6A86", "817C9C", "9893B8", "C4C0E0", "E0DEF4", "E0DEF4" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "F38D9E" }, { "F2BA2A", "F0C6C6" }, { "8EE9B6", "A3D6A5" }, { "FAE4AA", "86ABDC" },
                    { "E75750", "F38D9E" }, { "DF281F", "F38D9E" }, { "F57630", "E0A363" }, { "1DB16A", "A3D6A5" },
                    { "39C582", "A3D6A5" }, { "70A0FF", "86ABDC" }, { "A766F5", "A3A1F7" }, { "B682F7", "A3A1F7" }
                }
            },
            new PalettePreset
            {
                Id = "carbonfox", Name = "Nightfox — Carbonfox", Desc = "Carvão quase preto com detalhes frios",
                Accent = "8AB4F8",
                Neutrals = new[] { "161616", "1C1C1C", "242424", "303030", "242424", "3A3A3A", "505050", "707070", "909090", "B0B0B0", "D0D0D0", "FFFFFF" },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "E06C75" }, { "F2BA2A", "EBCB8B" }, { "8EE9B6", "A3BE8C" }, { "FAE4AA", "7DCFFF" },
                    { "E75750", "E06C75" }, { "DF281F", "E06C75" }, { "F57630", "FF9E64" }, { "1DB16A", "A3BE8C" },
                    { "39C582", "A3BE8C" }, { "70A0FF", "8AB4F8" }, { "A766F5", "C6A0F6" }, { "B682F7", "C6A0F6" }
                }
            },
            new PalettePreset
            {
                Id = "light-default", Name = "Roblox Padrão (Claro)", Desc = "Cores originais do tema claro",
                ForLight = true, Accent = "335FFF"
            },
            new PalettePreset
            {
                Id = "catppuccin-latte", Name = "Catppuccin Latte", Desc = "Catppuccin oficial: tema claro suave",
                ForLight = true, Accent = "8839EF",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "EFF1F5" }, { "F7F7F8", "E6E9EF" }, { "EEEFF1", "DCE0E8" }, { "E6E7EA", "CCD0DA" },
                    { "D5D7DD", "BCC0CC" }, { "BCBEC8", "9CA0B0" }, { "6A6F81", "6C6F85" }, { "494D5A", "5C5F77" },
                    { "000000", "4C4F69" }
                },
                Extra = new Dictionary<string, string>
                {
                    { "EB7973", "D20F39" }, { "F2BA2A", "DF8E1D" }, { "8EE9B6", "40A02B" }, { "FAE4AA", "179299" },
                    { "E75750", "D20F39" }, { "DF281F", "D20F39" }, { "F57630", "FE640B" }, { "1DB16A", "40A02B" },
                    { "39C582", "40A02B" }, { "70A0FF", "1E66F5" }, { "A766F5", "8839EF" }, { "B682F7", "8839EF" },
                    { "DF6AF7", "EA76CB" }, { "F38FB8", "EA76CB" }
                }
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
            },
            new PalettePreset
            {
                Id = "light-lavender", Name = "Lavanda", Desc = "Tema claro com violeta suave",
                ForLight = true, Accent = "8B5CF6",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "FAF8FF" }, { "F7F7F8", "F3F0FA" }, { "EEEFF1", "EAE5F4" }, { "E6E7EA", "E1DAEF" },
                    { "D5D7DD", "CFC5E2" }, { "BCBEC8", "ADA0C8" }, { "6A6F81", "74658E" }, { "494D5A", "5A4D72" },
                    { "000000", "21172B" }
                }
            },
            new PalettePreset
            {
                Id = "light-mint", Name = "Menta", Desc = "Cinza-claro com realces verdes",
                ForLight = true, Accent = "059669",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "F5FCF8" }, { "F7F7F8", "EDF7F1" }, { "EEEFF1", "E4F0E8" }, { "E6E7EA", "DCEAE0" },
                    { "D5D7DD", "C6D9CC" }, { "BCBEC8", "A9C2B1" }, { "6A6F81", "617B6B" }, { "494D5A", "4B6655" },
                    { "000000", "102318" }
                }
            },
            new PalettePreset
            {
                Id = "light-sand", Name = "Areia", Desc = "Tons naturais e destaque terracota",
                ForLight = true, Accent = "C2410C",
                LightMap = new Dictionary<string, string>
                {
                    { "FFFFFF", "FFFBF5" }, { "F7F7F8", "F8F1E7" }, { "EEEFF1", "EFE5D7" }, { "E6E7EA", "E8DCCB" },
                    { "D5D7DD", "D8C8B3" }, { "BCBEC8", "BBA68D" }, { "6A6F81", "806C58" }, { "494D5A", "655341" },
                    { "000000", "2C2117" }
                }
            },
            // --------------------------------------------------------------
            // Presets adicionais selecionados a partir de temas populares
            // da comunidade de editores (VS Code / Neovim).
            new PalettePreset
            {
                Id = "winter-dark-blue", Name = "Winter Is Coming — Azul", Desc = "Azul profundo e realces frios, variante Dark Blue",
                Accent = "82AAFF", Neutrals = new[] { "071629", "0B1E35", "102743", "17314F", "10243C", "1B395B", "24496C", "55718F", "83A0BA", "B3C5D6", "D7E4F0", "F4F8FC" },
                Extra = new Dictionary<string, string> { { "EB7973", "F07178" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "A5D6A7" }, { "FAE4AA", "C3E88D" }, { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "FCA86B" } }
            },
            new PalettePreset
            {
                Id = "winter-dark-black", Name = "Winter Is Coming — Preto", Desc = "Preto azulado com contraste alto, variante Dark Black",
                Accent = "7FB4FF", Neutrals = new[] { "080A10", "10141D", "181E2A", "202938", "151B26", "293448", "35435B", "56657E", "8595AA", "B8C5D6", "E0E8F2", "F7FAFF" },
                Extra = new Dictionary<string, string> { { "EB7973", "FF7B86" }, { "F2BA2A", "FFD580" }, { "8EE9B6", "A6E3A1" }, { "FAE4AA", "C3E88D" }, { "E75750", "FF7B86" }, { "DF281F", "FF7B86" }, { "F57630", "FFAD66" } }
            },
            new PalettePreset
            {
                Id = "poimandres", Name = "Poimandres", Desc = "Minimalista, azul-petróleo e ciano suave",
                Accent = "5DE4C7", Neutrals = new[] { "151820", "1B1E28", "222633", "2B3040", "202532", "30394B", "3B4960", "65738A", "929DB0", "BAC5D8", "D7E0EF", "EAF2FF" },
                Extra = new Dictionary<string, string> { { "EB7973", "D0679D" }, { "F2BA2A", "FFFAC2" }, { "8EE9B6", "5DE4C7" }, { "FAE4AA", "A6ACCD" }, { "E75750", "D0679D" }, { "DF281F", "D0679D" }, { "F57630", "F5A97F" } }
            },
            new PalettePreset
            {
                Id = "andromeda", Name = "Andromeda", Desc = "Roxo cósmico, coral e verde vibrante",
                Accent = "C74DED", Neutrals = new[] { "171820", "23262E", "2B2E38", "363A46", "282B35", "3D414E", "4B5060", "707789", "9AA3B3", "C4CBD6", "E0E6EF", "F4F7FB" },
                Extra = new Dictionary<string, string> { { "EB7973", "EE5D43" }, { "F2BA2A", "FFE66D" }, { "8EE9B6", "96E072" }, { "FAE4AA", "C74DED" }, { "E75750", "EE5D43" }, { "DF281F", "EE5D43" }, { "F57630", "FCA17D" } }
            },
            new PalettePreset
            {
                Id = "aura", Name = "Aura Dark", Desc = "Violeta profundo com acentos neon equilibrados",
                Accent = "A277FF", Neutrals = new[] { "100F16", "15141B", "1D1B25", "282531", "1B1924", "302C3B", "3B354B", "625B78", "928AA8", "C5BED6", "E2DFE9", "F7F4FB" },
                Extra = new Dictionary<string, string> { { "EB7973", "FF6767" }, { "F2BA2A", "FFCA85" }, { "8EE9B6", "61FFCA" }, { "FAE4AA", "A277FF" }, { "E75750", "FF6767" }, { "DF281F", "FF6767" }, { "F57630", "FFCA85" } }
            },
            new PalettePreset
            {
                Id = "material-darker-hc", Name = "Material Darker High Contrast", Desc = "Grafite denso e realces nítidos",
                Accent = "82AAFF", Neutrals = new[] { "080808", "101010", "1A1A1A", "242424", "141414", "2C2C2C", "383838", "626262", "929292", "C2C2C2", "E7E7E7", "FFFFFF" },
                Extra = new Dictionary<string, string> { { "EB7973", "FF5370" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "C3E88D" }, { "FAE4AA", "89DDFF" }, { "E75750", "FF5370" }, { "DF281F", "FF5370" }, { "F57630", "F78C6C" } }
            },
            new PalettePreset
            {
                Id = "material-ocean-high-contrast", Name = "Material Ocean High Contrast", Desc = "Azul-marinho com ciano e roxo de alto contraste",
                Accent = "80CBC4", Neutrals = new[] { "090D16", "0F111A", "171B26", "202634", "141925", "293346", "36465D", "596D88", "8EA2BD", "B8C7D9", "DCE6F2", "F4F7FC" },
                Extra = new Dictionary<string, string> { { "EB7973", "F07178" }, { "F2BA2A", "FFCB6B" }, { "8EE9B6", "C3E88D" }, { "FAE4AA", "C792EA" }, { "E75750", "F07178" }, { "DF281F", "F07178" }, { "F57630", "F78C6C" } }
            },
            new PalettePreset
            {
                Id = "everblush", Name = "Everblush", Desc = "Verde-musgo escuro com tons pastel naturais",
                Accent = "8CCF7E", Neutrals = new[] { "101719", "141B1E", "1C2528", "263236", "1B2427", "2D3A3D", "3A494D", "627579", "93A4A5", "BEC9C8", "DCE5E1", "F0F4F0" },
                Extra = new Dictionary<string, string> { { "EB7973", "E57474" }, { "F2BA2A", "E5C76B" }, { "8EE9B6", "8CCF7E" }, { "FAE4AA", "67B0E8" }, { "E75750", "E57474" }, { "DF281F", "E57474" }, { "F57630", "E5A66A" } }
            },
            new PalettePreset
            {
                Id = "gruvbox-material-dark", Name = "Gruvbox Material Dark", Desc = "Retrô quente, contraste médio e tons terrosos",
                Accent = "A9B665", Neutrals = new[] { "1D2021", "282828", "32302F", "3C3836", "2E2E2E", "45403D", "504945", "7C6F64", "A89984", "C5B8A5", "D4BE98", "EBDBB2" },
                Extra = new Dictionary<string, string> { { "EB7973", "EA6962" }, { "F2BA2A", "D8A657" }, { "8EE9B6", "A9B665" }, { "FAE4AA", "7DAEA3" }, { "E75750", "EA6962" }, { "DF281F", "EA6962" }, { "F57630", "E78A4E" } }
            },
            new PalettePreset
            {
                Id = "mellifluous", Name = "Mellifluous", Desc = "Pastéis discretos em fundo violeta acinzentado",
                Accent = "B4A1DB", Neutrals = new[] { "17161E", "201E29", "292634", "34303F", "262330", "3A3548", "494257", "716983", "9B92AC", "C4BDD1", "E1DCE9", "F5F1FA" },
                Extra = new Dictionary<string, string> { { "EB7973", "D98BA7" }, { "F2BA2A", "D6B879" }, { "8EE9B6", "A1C181" }, { "FAE4AA", "83B3C9" }, { "E75750", "D98BA7" }, { "DF281F", "D98BA7" }, { "F57630", "D6A078" } }
            },
            new PalettePreset
            {
                Id = "vscode-dark-modern", Name = "VS Code Dark Modern", Desc = "Neutro e familiar, com azul de interface",
                Accent = "007ACC", Neutrals = new[] { "181818", "1F1F1F", "252526", "2D2D30", "202020", "333337", "3C3C3C", "686868", "969696", "C4C4C4", "E5E5E5", "FFFFFF" },
                Extra = new Dictionary<string, string> { { "EB7973", "F48771" }, { "F2BA2A", "DCDCAA" }, { "8EE9B6", "4EC9B0" }, { "FAE4AA", "CE9178" }, { "E75750", "F48771" }, { "DF281F", "F48771" }, { "F57630", "D7BA7D" } }
            },
            new PalettePreset
            {
                Id = "tomorrow-night-blue", Name = "Tomorrow Night Blue", Desc = "Azul profundo com sintaxe clara e suave",
                Accent = "81A2BE", Neutrals = new[] { "00101B", "002451", "00346E", "004080", "002B5A", "164C78", "285B88", "5B7D9B", "89A7BF", "B6C7D8", "DDE7F0", "FFFFFF" },
                Extra = new Dictionary<string, string> { { "EB7973", "FF9DA4" }, { "F2BA2A", "FFCC66" }, { "8EE9B6", "D1F1A9" }, { "FAE4AA", "99FFFF" }, { "E75750", "FF9DA4" }, { "DF281F", "FF9DA4" }, { "F57630", "FFC58F" } }
            },
            // Variantes claras muito pedidas em listas de temas de editores.
            new PalettePreset
            {
                Id = "ayu-light", Name = "Ayu Light", Desc = "Claro luminoso com azul, verde e laranja",
                ForLight = true, Accent = "399EE6",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FAFAFA" }, { "F7F7F8", "F3F4F5" }, { "EEEFF1", "EAEBED" }, { "E6E7EA", "DFE2E5" }, { "D5D7DD", "CDD2D7" }, { "BCBEC8", "A9B0B8" }, { "6A6F81", "6C7680" }, { "494D5A", "515B66" }, { "000000", "5C6166" } },
                Extra = new Dictionary<string, string> { { "EB7973", "F07171" }, { "F2BA2A", "E6B450" }, { "8EE9B6", "86B300" }, { "FAE4AA", "55B4D4" }, { "E75750", "E65050" }, { "DF281F", "E65050" }, { "F57630", "FA8D3E" } }
            },
            new PalettePreset
            {
                Id = "rose-pine-dawn", Name = "Rosé Pine Dawn", Desc = "Tema claro rosado, elegante e acolhedor",
                ForLight = true, Accent = "907AA9",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FAF4ED" }, { "F7F7F8", "F2E9E1" }, { "EEEFF1", "E6DED4" }, { "E6E7EA", "DFDAD9" }, { "D5D7DD", "CECACD" }, { "BCBEC8", "9893A5" }, { "6A6F81", "797593" }, { "494D5A", "575279" }, { "000000", "575279" } },
                Extra = new Dictionary<string, string> { { "EB7973", "B4637A" }, { "F2BA2A", "EA9D34" }, { "8EE9B6", "56949F" }, { "FAE4AA", "907AA9" }, { "E75750", "B4637A" }, { "DF281F", "B4637A" }, { "F57630", "D7827E" } }
            },
            new PalettePreset
            {
                Id = "solarized-light", Name = "Solarized Light", Desc = "Marfim suave com azul-petróleo e dourado",
                ForLight = true, Accent = "268BD2",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FDF6E3" }, { "F7F7F8", "EEE8D5" }, { "EEEFF1", "E4DDC8" }, { "E6E7EA", "D5CFBA" }, { "D5D7DD", "C9C2AC" }, { "BCBEC8", "AFA78F" }, { "6A6F81", "839496" }, { "494D5A", "657B83" }, { "000000", "586E75" } },
                Extra = new Dictionary<string, string> { { "EB7973", "DC322F" }, { "F2BA2A", "B58900" }, { "8EE9B6", "859900" }, { "FAE4AA", "2AA198" }, { "E75750", "DC322F" }, { "DF281F", "DC322F" }, { "F57630", "CB4B16" } }
            },
            new PalettePreset
            {
                Id = "github-light", Name = "GitHub Light", Desc = "Branco limpo com cinza frio e azul",
                ForLight = true, Accent = "0969DA",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FFFFFF" }, { "F7F7F8", "F6F8FA" }, { "EEEFF1", "EAEEF2" }, { "E6E7EA", "D8DEE4" }, { "D5D7DD", "D0D7DE" }, { "BCBEC8", "AFB8C1" }, { "6A6F81", "656D76" }, { "494D5A", "57606A" }, { "000000", "24292F" } },
                Extra = new Dictionary<string, string> { { "EB7973", "CF222E" }, { "F2BA2A", "9A6700" }, { "8EE9B6", "1A7F37" }, { "FAE4AA", "0550AE" }, { "E75750", "CF222E" }, { "DF281F", "CF222E" }, { "F57630", "BC4C00" } }
            },
            new PalettePreset
            {
                Id = "night-owl-light", Name = "Light Owl", Desc = "Variante clara equilibrada da família Night Owl",
                ForLight = true, Accent = "4876D6",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FBFBFB" }, { "F7F7F8", "F0F0F0" }, { "EEEFF1", "E7E7E7" }, { "E6E7EA", "DADAE0" }, { "D5D7DD", "C9C9D1" }, { "BCBEC8", "A6A6B3" }, { "6A6F81", "77778A" }, { "494D5A", "57576C" }, { "000000", "403F53" } },
                Extra = new Dictionary<string, string> { { "EB7973", "D43D66" }, { "F2BA2A", "C5A332" }, { "8EE9B6", "08916A" }, { "FAE4AA", "2AA3A1" }, { "E75750", "D43D66" }, { "DF281F", "D43D66" }, { "F57630", "D9822B" } }
            },
            new PalettePreset
            {
                Id = "gruvbox-light", Name = "Gruvbox Light", Desc = "Papel creme com tons terrosos e retrô",
                ForLight = true, Accent = "076678",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FBF1C7" }, { "F7F7F8", "F9F5D7" }, { "EEEFF1", "F2E5BC" }, { "E6E7EA", "EBDBB2" }, { "D5D7DD", "D5C4A1" }, { "BCBEC8", "BDAE93" }, { "6A6F81", "928374" }, { "494D5A", "7C6F64" }, { "000000", "3C3836" } },
                Extra = new Dictionary<string, string> { { "EB7973", "9D0006" }, { "F2BA2A", "B57614" }, { "8EE9B6", "79740E" }, { "FAE4AA", "076678" }, { "E75750", "CC241D" }, { "DF281F", "CC241D" }, { "F57630", "AF3A03" } }
            },
            new PalettePreset
            {
                Id = "everforest-light", Name = "Everforest Light", Desc = "Claro natural com verde-oliva e fundo quente",
                ForLight = true, Accent = "8DA101",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FDF6E3" }, { "F7F7F8", "F4F0D9" }, { "EEEFF1", "EDEADA" }, { "E6E7EA", "E6E2CC" }, { "D5D7DD", "D3CFC0" }, { "BCBEC8", "B6B6A0" }, { "6A6F81", "939F91" }, { "494D5A", "829181" }, { "000000", "5C6A72" } },
                Extra = new Dictionary<string, string> { { "EB7973", "F85552" }, { "F2BA2A", "DFA000" }, { "8EE9B6", "8DA101" }, { "FAE4AA", "3A94C5" }, { "E75750", "F85552" }, { "DF281F", "F85552" }, { "F57630", "F57D26" } }
            },
            new PalettePreset
            {
                Id = "kanagawa-lotus", Name = "Kanagawa Lotus", Desc = "Papel japonês claro com azul índigo e vermelho",
                ForLight = true, Accent = "4D699B",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "F2ECBC" }, { "F7F7F8", "E7DDB0" }, { "EEEFF1", "DCD2A2" }, { "E6E7EA", "D5CEA3" }, { "D5D7DD", "C8C093" }, { "BCBEC8", "AFA889" }, { "6A6F81", "77725F" }, { "494D5A", "625E4C" }, { "000000", "545464" } },
                Extra = new Dictionary<string, string> { { "EB7973", "C84053" }, { "F2BA2A", "77713F" }, { "8EE9B6", "6F894E" }, { "FAE4AA", "4D699B" }, { "E75750", "C84053" }, { "DF281F", "C84053" }, { "F57630", "CC6D00" } }
            },
            new PalettePreset
            {
                Id = "one-light", Name = "Atom One Light", Desc = "Tema claro clássico com azul, vermelho e violeta",
                ForLight = true, Accent = "4078F2",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FAFAFA" }, { "F7F7F8", "F0F0F0" }, { "EEEFF1", "E5E5E6" }, { "E6E7EA", "DCDDE1" }, { "D5D7DD", "C8C9CE" }, { "BCBEC8", "A8A9B0" }, { "6A6F81", "85858D" }, { "494D5A", "696C77" }, { "000000", "383A42" } },
                Extra = new Dictionary<string, string> { { "EB7973", "E45649" }, { "F2BA2A", "C18401" }, { "8EE9B6", "50A14F" }, { "FAE4AA", "0184BC" }, { "E75750", "E45649" }, { "DF281F", "E45649" }, { "F57630", "CA7D37" } }
            },
            new PalettePreset
            {
                Id = "winter-light", Name = "Winter Is Coming — Claro", Desc = "Cinza-gelo, azul e contraste suave",
                ForLight = true, Accent = "2563EB",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "F8FAFC" }, { "F7F7F8", "EFF4F9" }, { "EEEFF1", "E3EAF2" }, { "E6E7EA", "D9E3ED" }, { "D5D7DD", "C6D4E2" }, { "BCBEC8", "A5B8CA" }, { "6A6F81", "647B91" }, { "494D5A", "52677D" }, { "000000", "243B53" } },
                Extra = new Dictionary<string, string> { { "EB7973", "D64545" }, { "F2BA2A", "B7791F" }, { "8EE9B6", "2F855A" }, { "FAE4AA", "2B6CB0" }, { "E75750", "D64545" }, { "DF281F", "D64545" }, { "F57630", "C05621" } }
            },
            new PalettePreset
            {
                Id = "tokyo-night-day", Name = "Tokyo Night Day", Desc = "Azul acinzentado claro com violeta e ciano",
                ForLight = true, Accent = "2E7DE9",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "E1E2E7" }, { "F7F7F8", "D5D6DB" }, { "EEEFF1", "C8C9D0" }, { "E6E7EA", "BFC0C8" }, { "D5D7DD", "A9ABB7" }, { "BCBEC8", "8C8FA1" }, { "6A6F81", "686A85" }, { "494D5A", "565A6E" }, { "000000", "343B58" } },
                Extra = new Dictionary<string, string> { { "EB7973", "F52A65" }, { "F2BA2A", "8C6C3E" }, { "8EE9B6", "587539" }, { "FAE4AA", "2E7DE9" }, { "E75750", "F52A65" }, { "DF281F", "F52A65" }, { "F57630", "B15C00" } }
            },
            new PalettePreset
            {
                Id = "material-lighter", Name = "Material Lighter", Desc = "Tema claro com cinza frio e roxo",
                ForLight = true, Accent = "7C4DFF",
                LightMap = new Dictionary<string, string> { { "FFFFFF", "FAFAFA" }, { "F7F7F8", "F0F0F0" }, { "EEEFF1", "E6E6E6" }, { "E6E7EA", "D6D6D6" }, { "D5D7DD", "C2C2C2" }, { "BCBEC8", "A6A6A6" }, { "6A6F81", "757575" }, { "494D5A", "616161" }, { "000000", "212121" } },
                Extra = new Dictionary<string, string> { { "EB7973", "E53935" }, { "F2BA2A", "FBC02D" }, { "8EE9B6", "7CB342" }, { "FAE4AA", "039BE5" }, { "E75750", "E53935" }, { "DF281F", "E53935" }, { "F57630", "FB8C00" } }
            },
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

        public static string NameForDescription(string description)
        {
            if (string.IsNullOrEmpty(description)) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Desc, description, StringComparison.Ordinal))
                    return All[i].Name;
            return null;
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
