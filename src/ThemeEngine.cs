using System;
using System.Collections.Generic;
using System.Globalization;

namespace StudioChroma
{
    public sealed class TokenInfo
    {
        public string Path;        // e.g. "Colors/MainBackground/Default" or "Ribbon/background"
        public string Group;       // friendly group name
        public string Label;       // friendly label (PT-BR)
        public string TokenName;   // e.g. "Button" (for sibling navigation)
        public string StateName;   // e.g. "Default"
        public string StockHex;    // "#RRGGBB" or "#AARRGGBB" (valid colors only)
        public bool HasAlpha;
        public string SearchText;  // lowercase, precomputed
        public bool IsCurated;
        public int DocOrder;
    }

    public sealed class ThemeSettings
    {
        public string Preset = Presets.DefaultId;
        public string Accent;      // null/empty = default accent of the preset
        public Dictionary<string, string> Overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        // Script editor colors (compartilhadas entre tema escuro e claro).
        public string ScriptScheme = ScriptThemes.DefaultSchemeId;
        public Dictionary<string, string> ScriptOverrides = new Dictionary<string, string>(StringComparer.Ordinal);

        public ThemeSettings Clone()
        {
            ThemeSettings c = new ThemeSettings();
            c.Preset = Preset;
            c.Accent = Accent;
            c.Overrides = new Dictionary<string, string>(Overrides, StringComparer.Ordinal);
            c.ScriptScheme = string.IsNullOrEmpty(ScriptScheme) ? ScriptThemes.DefaultSchemeId : ScriptScheme;
            c.ScriptOverrides = new Dictionary<string, string>(ScriptOverrides, StringComparer.Ordinal);
            return c;
        }

        public bool IsStock
        {
            get
            {
                return string.IsNullOrEmpty(Accent)
                    && (Overrides == null || Overrides.Count == 0)
                    && Preset == Presets.DefaultId
                    && (string.IsNullOrEmpty(ScriptScheme) || ScriptScheme == ScriptThemes.DefaultSchemeId)
                    && (ScriptOverrides == null || ScriptOverrides.Count == 0);
            }
        }
    }

    public static class ThemeEngine
    {
        public const string BaseDark = "Dark";
        public const string BaseLight = "Light";

        public static readonly string[] GroupOrder =
        {
            "Principais", "Ribbon e abas", "Fundos e painéis", "Botões e campos", "Textos",
            "Tela inicial", "Editor de código (realce)", "Editor de código e diff", "Controles",
            "Janelas e importação", "Barras de rolagem", "Design tokens (RDL)", "Outros"
        };

        // Curated (main) tokens: path -> PT-BR label. Order here is the display order in "Principais".
        private static readonly string[][] Curated =
        {
            new[] { "Colors/MainBackground/Default", "Fundo principal" },
            new[] { "Colors/Titlebar/Default", "Barra de título" },
            new[] { "Ribbon/background", "Ribbon: faixa de fundo" },
            new[] { "Colors/RibbonTab/Default", "Abas do ribbon" },
            new[] { "Colors/RibbonTab/Selected", "Aba do ribbon selecionada" },
            new[] { "Colors/RibbonTab/Hover", "Aba do ribbon (hover)" },
            new[] { "Colors/RibbonTabTopBar/Default", "Linha de destaque da aba" },
            new[] { "Colors/RibbonButton/Default", "Botões do ribbon" },
            new[] { "Colors/RibbonButton/Hover", "Botão do ribbon (hover)" },
            new[] { "Colors/RibbonButton/Selected", "Botão do ribbon selecionado" },
            new[] { "Colors/RibbonButton/Pressed", "Botão do ribbon pressionado" },
            new[] { "Ribbon/button-hover", "Ribbon: botão (hover) alternativo" },
            new[] { "Ribbon/tabText", "Ribbon: texto da aba" },
            new[] { "Ribbon/tabText-selected", "Ribbon: texto da aba ativa" },
            new[] { "Colors/Button/Default", "Botões em geral" },
            new[] { "Colors/Button/Hover", "Botões (hover)" },
            new[] { "Colors/Button/Pressed", "Botões (pressionado)" },
            new[] { "Colors/Button/Selected", "Botões (selecionado)" },
            new[] { "Colors/MainButton/Default", "Botão principal" },
            new[] { "Colors/MainButton/Hover", "Botão principal (hover)" },
            new[] { "Colors/MainButton/Pressed", "Botão principal (pressionado)" },
            new[] { "Colors/TabBar/Default", "Barra de abas de documentos" },
            new[] { "Colors/Tab/Default", "Aba de documento" },
            new[] { "Colors/Tab/Selected", "Aba de documento selecionada" },
            new[] { "Colors/Tab/Hover", "Aba de documento (hover)" },
            new[] { "Colors/Dropdown/Default", "Menus suspensos" },
            new[] { "Colors/Tooltip/Default", "Dicas (tooltip)" },
            new[] { "Menu/background", "Menu: fundo" },
            new[] { "Menu/itemHover", "Menu: item (hover)" },
            new[] { "Colors/StatusBar/Default", "Barra de status" },
            new[] { "Colors/Notification/Default", "Notificações" },
            new[] { "Colors/Item/Default", "Itens de lista" },
            new[] { "Colors/Item/Selected", "Item de lista selecionado" },
            new[] { "Colors/Item/Hover", "Item de lista (hover)" },
            new[] { "Colors/TableItem/Default", "Linhas de tabela" },
            new[] { "Colors/TableItem/Selected", "Linha de tabela selecionada" },
            new[] { "Colors/HeaderSection/Default", "Cabeçalho de seção (Propriedades)" },
            new[] { "Colors/InputFieldBackground/Default", "Campo de texto (fundo)" },
            new[] { "Colors/InputFieldBorder/Default", "Campo de texto (borda)" },
            new[] { "Colors/InputFieldBorder/Selected", "Campo de texto focado (borda)" },
            new[] { "Colors/CheckedFieldIndicator/Default", "Indicador de caixa marcada" },
            new[] { "Colors/ScrollBar/Default", "Alça da barra de rolagem" },
            new[] { "Colors/ScrollBarBackground/Default", "Fundo da barra de rolagem" },
            new[] { "Colors/ViewPortBackground/Default", "Fundo ao redor do viewport 3D" },
            new[] { "Colors/MainText/Default", "Texto principal" },
            new[] { "Colors/SubText/Default", "Subtexto" },
            new[] { "Colors/DimmedText/Default", "Texto apagado" },
            new[] { "Colors/BrightText/Default", "Texto em destaque" },
            new[] { "Colors/LinkText/Default", "Links" },
            new[] { "Colors/ErrorText/Default", "Texto de erro" },
            new[] { "Colors/WarningText/Default", "Texto de aviso" },
            new[] { "Colors/Separator/Default", "Separadores" },
            new[] { "Colors/Border/Default", "Bordas" },
            new[] { "Colors/ScriptSideWidget/Default", "Painel lateral do script" },
            new[] { "Colors/ColorPickerFrame/Default", "Seletor de cores" },
            new[] { "StartPage/Page/background", "Tela inicial: fundo" },
            new[] { "StartPage/Sidebar/background", "Tela inicial: barra lateral" },
            new[] { "StartPage/Sidebar/buttonSelected", "Tela inicial: item lateral ativo" },
            new[] { "StartPage/GameWidget/background", "Tela inicial: cartão de projeto" },
            new[] { "StartPage/GameWidget/backgroundSelected", "Tela inicial: cartão em foco" },
            new[] { "StartPage/SearchWidget/text", "Tela inicial: busca" },
            new[] { "StartPage/LoginPage/background", "Tela inicial: fundo do login" },
            new[] { "StartPage/LoginPage/loginButton", "Tela inicial: botão de login" },
            new[] { "Presets/RobloxDefault/Background", "Script: fundo do editor" },
            new[] { "Presets/RobloxDefault/ActiveLine", "Script: linha atual" },
            new[] { "Presets/RobloxDefault/SelectionBackground", "Script: fundo da seleção" },
            new[] { "Presets/RobloxDefault/Keyword", "Script: palavra-chave" },
            new[] { "Presets/RobloxDefault/String", "Script: texto (string)" },
            new[] { "Presets/RobloxDefault/Number", "Script: número" },
            new[] { "Presets/RobloxDefault/Comment", "Script: comentário" },
            new[] { "Presets/RobloxDefault/Builtin", "Script: função nativa" },
            new[] { "Presets/RobloxDefault/Method", "Script: método" },
            new[] { "Presets/RobloxDefault/Property", "Script: propriedade" },
            new[] { "Presets/RobloxDefault/Default", "Script: texto padrão" }
        };

        private static Dictionary<string, string> _curatedMap;

        private static Dictionary<string, string> CuratedMap()
        {
            if (_curatedMap == null)
            {
                Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < Curated.Length; i++) m[Curated[i][0]] = Curated[i][1];
                _curatedMap = m;
            }
            return _curatedMap;
        }

        public static List<TokenInfo> Enumerate(JNode stock)
        {
            List<TokenInfo> list = new List<TokenInfo>();
            if (stock == null) return list;
            Dictionary<string, string> curated = CuratedMap();
            ThemePath.WalkStrings(stock, "", delegate(string path, string val)
            {
                if (path == "Name") return;
                if (path == "Paths" || path.StartsWith("Paths/", StringComparison.Ordinal)) return;
                if (!ColorUtil.IsEditableHex(val)) return;
                TokenInfo t = new TokenInfo();
                t.Path = path;
                t.StockHex = val;
                t.HasAlpha = val.Length == 9;
                string label;
                if (curated.TryGetValue(path, out label))
                {
                    t.IsCurated = true;
                    t.Label = label;
                    t.Group = "Principais";
                }
                else
                {
                    t.Label = path;
                    t.Group = GroupFor(path);
                }
                // token + state names (for sibling state chips)
                int ls = path.LastIndexOf('/');
                t.StateName = ls >= 0 ? path.Substring(ls + 1) : "";
                string parent = ls > 0 ? path.Substring(0, ls) : "";
                int lp = parent.LastIndexOf('/');
                t.TokenName = lp >= 0 ? parent.Substring(lp + 1) : parent;
                t.SearchText = (t.Label + " " + path + " " + t.Group).ToLowerInvariant();
                t.DocOrder = list.Count;
                list.Add(t);
            });
            // Order: curated tokens first (in curated order), then the rest in document order.
            Dictionary<string, int> curatedIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Curated.Length; i++) curatedIndex[Curated[i][0]] = i;
            list.Sort(delegate(TokenInfo a, TokenInfo b)
            {
                int ia, ib;
                bool ca = curatedIndex.TryGetValue(a.Path, out ia);
                bool cb = curatedIndex.TryGetValue(b.Path, out ib);
                if (ca && cb) return ia.CompareTo(ib);
                if (ca != cb) return ca ? -1 : 1;
                return a.DocOrder.CompareTo(b.DocOrder);
            });
            return list;
        }

        private static string GroupFor(string path)
        {
            if (path.StartsWith("Colors/", StringComparison.Ordinal))
            {
                string token = path.Substring(7);
                int s = token.IndexOf('/');
                if (s >= 0) token = token.Substring(0, s);
                if (token.StartsWith("Ribbon", StringComparison.Ordinal) || token == "TabBar" || token == "Tab" || token == "Titlebar" || token.StartsWith("FilterButton", StringComparison.Ordinal) || token == "Separator") return "Ribbon e abas";
                if (token == "MainBackground" || token == "Dropdown" || token == "Tooltip" || token == "Notification" || token == "StatusBar" || token == "ViewPortBackground" || token == "ColorPickerFrame" || token == "ScriptSideWidget" || token == "Border" || token == "Shadow" || token == "Light" || token == "Dark" || token == "Mid" || token == "Midlight" || token == "DropShadow" || token == "CurrentMarker" || token.StartsWith("Emulator", StringComparison.Ordinal) || token.StartsWith("CategoryItem", StringComparison.Ordinal)) return "Fundos e painéis";
                if (token.StartsWith("Diff", StringComparison.Ordinal) || token == "BreakpointMarker" || token == "ChatModeratedMessageColor" || token.StartsWith("ReviewableChange", StringComparison.Ordinal)) return "Editor de código e diff";
                if (token.StartsWith("Chat", StringComparison.Ordinal)) return "Textos";
                if (token.StartsWith("InputField", StringComparison.Ordinal) || token.StartsWith("CheckedField", StringComparison.Ordinal) || token.StartsWith("ToggleButton", StringComparison.Ordinal) || token.StartsWith("Dialog", StringComparison.Ordinal) || token == "Button" || token == "MainButton" || token == "ButtonBorder" || token.StartsWith("FontFamilyPicker", StringComparison.Ordinal) || token.StartsWith("InfoBar", StringComparison.Ordinal)) return "Botões e campos";
                if (token.IndexOf("Text", StringComparison.Ordinal) >= 0 || token == "AttributeCog" || token == "LinkText") return "Textos";
                if (token == "Item" || token.StartsWith("TableItem", StringComparison.Ordinal) || token.StartsWith("GameSettings", StringComparison.Ordinal) || token.StartsWith("HeaderSection", StringComparison.Ordinal)) return "Fundos e painéis";
                return "Outros";
            }
            if (path.StartsWith("StartPage/", StringComparison.Ordinal)) return "Tela inicial";
            if (path.StartsWith("Presets/", StringComparison.Ordinal)) return "Editor de código (realce)";
            if (path.StartsWith("Ribbon/", StringComparison.Ordinal)) return "Ribbon e abas";
            if (path.StartsWith("Scrollbar/", StringComparison.Ordinal) || path.StartsWith("Package/ScrollBar", StringComparison.Ordinal)) return "Barras de rolagem";
            if (path.StartsWith("Combobox/", StringComparison.Ordinal) || path.StartsWith("Checkbox/", StringComparison.Ordinal) || path.StartsWith("Menu/", StringComparison.Ordinal) || path.StartsWith("ToastNotification/", StringComparison.Ordinal) || path.StartsWith("SecondaryButton/", StringComparison.Ordinal)) return "Controles";
            if (path.StartsWith("Package/", StringComparison.Ordinal) || path.StartsWith("BulkImport/", StringComparison.Ordinal) || path.StartsWith("Merge/", StringComparison.Ordinal) || path.StartsWith("FlagEditor/", StringComparison.Ordinal) || path.StartsWith("InsertObjectWindow/", StringComparison.Ordinal) || path.StartsWith("CommonStyle/", StringComparison.Ordinal)) return "Janelas e importação";
            if (path.StartsWith("Action/", StringComparison.Ordinal) || path.StartsWith("Background/", StringComparison.Ordinal) || path.StartsWith("Error/", StringComparison.Ordinal) || path.StartsWith("Foreground/", StringComparison.Ordinal) || path.StartsWith("Other/", StringComparison.Ordinal) || path.StartsWith("Primary/", StringComparison.Ordinal) || path.StartsWith("Secondary/", StringComparison.Ordinal) || path.StartsWith("Success/", StringComparison.Ordinal) || path.StartsWith("Text/", StringComparison.Ordinal) || path.StartsWith("Warning/", StringComparison.Ordinal) || path.StartsWith("Semantic/", StringComparison.Ordinal) || path.StartsWith("AlertBackground/", StringComparison.Ordinal) || path.StartsWith("Onboarding", StringComparison.Ordinal) || path.StartsWith("Rdl", StringComparison.Ordinal)) return "Design tokens (RDL)";
            return "Outros";
        }

        /// <summary>Builds the final theme JSON from stock + settings. effectiveStockHex is filled with (token path -> final hex).</summary>
        public static JNode Build(JNode stock, bool forLight, ThemeSettings s, out Dictionary<string, string> finalHexByPath)
        {
            JNode root = stock.Clone();
            PalettePreset preset = Presets.Find(s.Preset, forLight);
            Dictionary<string, string> map = Presets.BuildMap(preset, forLight, s.Accent);

            ThemePath.WalkStrings(stock, "", delegate(string path, string val)
            {
                if (path == "Name") return;
                if (path == "Paths" || path.StartsWith("Paths/", StringComparison.Ordinal)) return;
                // Presets/* são as cores do editor de scripts: tratadas pelo ScriptThemes abaixo.
                if (path.StartsWith("Presets/", StringComparison.Ordinal)) return;
                if (!ColorUtil.IsEditableHex(val)) return;
                string mapped = Presets.TransformHex(val, map);
                if (!ReferenceEquals(mapped, val) && mapped != val)
                    ThemePath.Set(root, path, mapped);
            });

            // Esquema de cores do editor de scripts: replica nos 4 presets internos do Foundation.
            ScriptScheme scheme = ScriptThemes.Find(s.ScriptScheme);
            if (scheme != null && scheme.Colors != null)
            {
                for (int p = 0; p < ScriptThemes.PresetNames.Length; p++)
                {
                    string presetPrefix = "Presets/" + ScriptThemes.PresetNames[p] + "/";
                    for (int i = 0; i < ScriptThemes.Tokens.Length && i < scheme.Colors.Length; i++)
                    {
                        if (!ColorUtil.IsEditableHex(scheme.Colors[i])) continue;
                        JNode cur = ThemePath.Resolve(root, presetPrefix + ScriptThemes.Tokens[i]);
                        if (cur == null || cur.Kind != JKind.String || !ColorUtil.IsEditableHex(cur.Str)) continue;
                        ThemePath.Set(root, presetPrefix + ScriptThemes.Tokens[i], scheme.Colors[i]);
                    }
                }
            }

            // Ajustes individuais do usuário para as cores do editor de scripts.
            if (s.ScriptOverrides != null)
            {
                foreach (KeyValuePair<string, string> kv in s.ScriptOverrides)
                {
                    if (string.IsNullOrEmpty(kv.Key)) continue;
                    string token = kv.Key.StartsWith("Presets/", StringComparison.Ordinal)
                        ? ScriptThemes.TokenFromPath(kv.Key)
                        : kv.Key;
                    if (token == null || !ScriptThemes.ByToken.ContainsKey(token)) continue;
                    JNode stockTok = ThemePath.Resolve(stock, ScriptThemes.TokenPrefix + token);
                    if (stockTok == null || stockTok.Kind != JKind.String || !ColorUtil.IsEditableHex(stockTok.Str)) continue;
                    string norm = NormalizeOverrideHex(stockTok.Str, kv.Value);
                    if (norm == null) continue;
                    for (int p = 0; p < ScriptThemes.PresetNames.Length; p++)
                    {
                        string path = "Presets/" + ScriptThemes.PresetNames[p] + "/" + token;
                        JNode cur = ThemePath.Resolve(root, path);
                        if (cur == null || cur.Kind != JKind.String || !ColorUtil.IsEditableHex(cur.Str)) continue;
                        ThemePath.Set(root, path, norm);
                    }
                }
            }

            if (s.Overrides != null)
            {
                foreach (KeyValuePair<string, string> kv in s.Overrides)
                {
                    if (kv.Key == "Name" || kv.Key.StartsWith("Paths", StringComparison.Ordinal)) continue;
                    string finalHex = NormalizeOverride(root, kv.Key, kv.Value);
                    if (finalHex != null) ThemePath.Set(root, kv.Key, finalHex);
                }
            }

            // Final hex for every token (used by UI + previews)
            Dictionary<string, string> finals = new Dictionary<string, string>(StringComparer.Ordinal);
            JNode r = root;
            ThemePath.WalkStrings(stock, "", delegate(string path, string val)
            {
                if (path == "Name" || path == "Paths" || path.StartsWith("Paths/", StringComparison.Ordinal)) return;
                if (!ColorUtil.IsEditableHex(val)) return;
                JNode cur = ThemePath.Resolve(r, path);
                finals[path] = (cur != null && cur.Kind == JKind.String) ? cur.Str : val;
            });
            finalHexByPath = finals;
            return root;
        }

        /// <summary>Validates an override hex against the stock token format and returns its normalized form (or null).</summary>
        private static string NormalizeOverride(JNode root, string path, string input)
        {
            JNode cur = ThemePath.Resolve(root, path);
            if (cur == null || cur.Kind != JKind.String || !ColorUtil.IsEditableHex(cur.Str)) return null;
            bool tokenAlpha = cur.Str.Length == 9;
            string norm = ColorUtil.NormalizeInput(input, tokenAlpha);
            if (norm == null) return null;
            if (tokenAlpha && norm.Length == 7) norm = "#FF" + norm.Substring(1); // opaque alpha
            return norm;
        }

        public static string NormalizeOverrideHex(string stockHex, string input)
        {
            if (!ColorUtil.IsEditableHex(stockHex)) return null; // invalid stock values (e.g. "#00000") are never editable
            bool tokenAlpha = stockHex.Length == 9;
            string norm = ColorUtil.NormalizeInput(input, tokenAlpha);
            if (norm == null) return null;
            if (tokenAlpha && norm.Length == 7) norm = "#FF" + norm.Substring(1);
            return norm;
        }

        public static bool IsModified(TokenInfo t, ThemeSettings s, string currentHex)
        {
            if (currentHex == null) return false;
            return !string.Equals(currentHex, t.StockHex, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Tries to interpret an arbitrary imported JSON as a full Roblox theme (Colors array present).
        /// Returns overrides relative to stock, or null if the document does not look like one.</summary>
        public static Dictionary<string, string> DiffImportedTheme(JNode stock, JNode imported)
        {
            if (stock == null || imported == null || imported.Kind != JKind.Object) return null;
            if (imported.Get("Colors") == null && imported.Get("Name") == null) return null;
            Dictionary<string, string> overrides = new Dictionary<string, string>(StringComparer.Ordinal);
            ThemePath.WalkStrings(imported, "", delegate(string path, string val)
            {
                if (path == "Name" || path == "Paths" || path.StartsWith("Paths/", StringComparison.Ordinal)) return;
                if (!ColorUtil.IsEditableHex(val)) return;
                JNode cur = ThemePath.Resolve(stock, path);
                if (cur == null || cur.Kind != JKind.String || !ColorUtil.IsEditableHex(cur.Str)) return;
                string norm = NormalizeOverrideHex(cur.Str, val);
                if (norm == null) return;
                if (!string.Equals(norm, cur.Str, StringComparison.OrdinalIgnoreCase)) overrides[path] = norm;
                else overrides.Remove(path);
            });
            return overrides;
        }
    }
}
