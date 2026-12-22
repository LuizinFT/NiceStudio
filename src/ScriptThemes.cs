using System;
using System.Collections.Generic;
using System.Globalization;

namespace StudioChroma
{
    public sealed class ScriptColorInfo
    {
        public string Token;   // token name inside "Presets/<preset>/<Token>"
        public string Label;   // PT-BR label
        public string Group;   // filter group
        public string Hint;    // short explanation shown in the editor
        public string[] Aliases;
    }

    public sealed class ScriptScheme
    {
        public string Id;
        public string Name;
        public string Desc;
        public string[] Colors; // 49 colors in ScriptThemes.Tokens order; null = stock Roblox colors

        public string[] SwatchHexes()
        {
            if (Colors == null)
                return new[] { "#202227", "#EB7973", "#8EE9B6", "#F2BA2A", "#FAE4AA" };
            return new[]
            {
                ScriptThemes.ColorOf(this, "Background"),
                ScriptThemes.ColorOf(this, "Keyword"),
                ScriptThemes.ColorOf(this, "String"),
                ScriptThemes.ColorOf(this, "Number"),
                ScriptThemes.ColorOf(this, "FunctionName")
            };
        }
    }

    /// <summary>Script editor color catalog: the 49 tokens stored in Foundation*Theme.json under Presets/*,
    /// PT-BR labels, and ready-to-use color schemes mapped onto those tokens.</summary>
    public static class ScriptThemes
    {
        public const string DefaultSchemeId = "default";
        public const string TokenPrefix = "Presets/RobloxDefault/";
        public const string GroupAll = "Todos os tokens";

        public static readonly string[] PresetNames = { "RobloxDefault", "Extra1", "Extra2", "Custom" };

        // Ordem de leitura do código Luau: declaração, fluxo de controle, referências,
        // tipos/identificadores, operadores e literais; depois cores da interface do editor.
        // A resolução é feita pelo nome do token, então a ordem visual não altera os temas.
        public static readonly string[] Tokens =
        {
            // Elementos da linguagem Luau (na sequência em que aparecem normalmente no código).
            "Local", "Function", "FunctionName", "Keyword", "LuauKeyword", "Self",
            "Builtin", "Method", "Property", "Type", "Default",
            "Operator", "Bracket", "String", "Number", "Bool", "Nil", "Comment", "TODO",

            // Área de edição, seleção, navegação e depuração.
            "Background", "ActiveLine", "SelectionBackground", "SelectionText",
            "FindSelectionBackground", "MatchingWordBackground", "Whitespace", "Ruler",
            "IndentationRuler", "DebuggerCurrentLine", "DebuggerErrorLine", "DocViewCodeBackground",

            // Diagnósticos e revisão de código.
            "Warning", "Error", "Hint", "Info",
            "ReviewableChangeAddedText", "ReviewableChangeRemovedText",

            // Menus, sugestões e controles de IA do editor.
            "MenuPrimaryText", "MenuSecondaryText", "MenuSelectedText", "MenuBackground",
            "MenuSelectedBackground", "MenuScrollbarBackground", "MenuScrollbarHandle", "MenuBorder",
            "AICOOverlayText", "AICOOverlayButtonBackground", "AICOOverlayButtonBackgroundHover",
            "AICOOverlayButtonBackgroundPressed"
        };

        public static readonly string[] Groups =
        {
            GroupAll, "Sintaxe", "Literais", "Editor", "Menus e IA", "Avisos e diff"
        };

        private static readonly ScriptColorInfo[] Catalog =
        {
            Info("Default", "Texto padrão (nomes e variáveis)", "Sintaxe", "Identificadores, pontuação e texto sem destaque.", "texto padrao default variavel identificador"),
            Info("Operator", "Operadores (+, -, ==, ..)", "Sintaxe", "Símbolos de operação matemática, comparação e concatenação.", "operador operadores + - == .."),
            Info("Number", "Números", "Literais", "Valores numéricos como 10, 2.5 ou 0xFF.", "numero numeros valor"),
            Info("String", "Textos (strings)", "Literais", "Textos entre aspas simples, duplas ou crases.", "string texto textos aspas"),
            Info("Comment", "Comentários", "Sintaxe", "Linhas iniciadas por -- ou blocos --[[ ]] .", "comentario comentarios --"),
            Info("Keyword", "Palavras-chave", "Sintaxe", "if, then, else, end, for, in, do, while, return…", "palavra chave keyword if then else end for while return"),
            Info("Builtin", "Funções nativas", "Sintaxe", "print, require, pairs, ipairs, math, table, task…", "nativa builtin print require pairs"),
            Info("Method", "Métodos (:GetService, :FindFirstChild)", "Sintaxe", "Chamadas de método com dois-pontos.", "metodo metodo :GetService :FindFirstChild"),
            Info("Property", "Propriedades (.Parent, .Name)", "Sintaxe", "Campos e propriedades acessados com ponto.", "propriedade propriedades .Parent .Name"),
            Info("Nil", "nil", "Literais", "A palavra reservada nil.", "nil nulo"),
            Info("Bool", "Booleanos (true / false)", "Literais", "Valores true e false.", "bool booleano true false"),
            Info("Function", "Palavra-chave function", "Sintaxe", "A palavra usada para declarar funções.", "function funcao"),
            Info("Local", "Palavra-chave local", "Sintaxe", "A palavra usada para variáveis locais.", "local variavel"),
            Info("Self", "self", "Sintaxe", "Referência ao próprio objeto em métodos.", "self"),
            Info("LuauKeyword", "Palavras-chave do Luau", "Sintaxe", "type, export, continue e outros recursos do Luau.", "luau keyword type export continue"),
            Info("FunctionName", "Nome de função", "Sintaxe", "Nome de funções declaradas ou chamadas no código.", "funcao nome function name"),
            Info("TODO", "TODO / FIXME", "Sintaxe", "Comentários marcados como TODO ou FIXME.", "todo fixme pendencia"),
            Info("Background", "Fundo do editor", "Editor", "Cor de fundo da área de código.", "fundo background editor"),
            Info("SelectionText", "Texto selecionado", "Editor", "Cor do texto dentro de uma seleção.", "selecao texto selection text"),
            Info("SelectionBackground", "Fundo da seleção", "Editor", "Cor de fundo do trecho selecionado.", "selecao fundo selection background"),
            Info("FindSelectionBackground", "Fundo da busca (Ctrl+F)", "Editor", "Destaque das ocorrências encontradas pela busca.", "busca procurar find"),
            Info("MatchingWordBackground", "Palavra correspondente", "Editor", "Destaque da palavra igual sob o cursor.", "palavra correspondente matching word"),
            Info("Warning", "Aviso", "Avisos e diff", "Marca de aviso do editor e da análise de código.", "aviso warning"),
            Info("Error", "Erro", "Avisos e diff", "Marca de erro de sintaxe ou execução.", "erro error"),
            Info("Hint", "Dica (hint)", "Avisos e diff", "Sugestões e dicas exibidas no editor.", "dica hint"),
            Info("Info", "Informação", "Avisos e diff", "Destaque neutro de informações.", "info informacao"),
            Info("ActiveLine", "Linha atual", "Editor", "Fundo da linha onde o cursor está.", "linha atual active line"),
            Info("Whitespace", "Espaços em branco", "Editor", "Marcadores de espaço e tabulação.", "espaco whitespace tab"),
            Info("DebuggerCurrentLine", "Depurador: linha atual", "Editor", "Linha pausada durante a depuração.", "depurador debugger linha"),
            Info("DebuggerErrorLine", "Depurador: linha com erro", "Editor", "Linha que causou um erro na depuração.", "depurador debugger erro"),
            Info("Ruler", "Régua / margem", "Editor", "Linha guia de largura do editor.", "regua ruler margem"),
            Info("Bracket", "Colchetes e parênteses", "Sintaxe", "Pares de ( ) [ ] { } no código.", "colchete parenteses bracket"),
            Info("MenuPrimaryText", "Menu: texto principal", "Menus e IA", "Texto dos menus do editor de scripts.", "menu texto principal"),
            Info("MenuSecondaryText", "Menu: texto secundário", "Menus e IA", "Atalhos e textos de apoio dos menus.", "menu texto secundario"),
            Info("MenuSelectedText", "Menu: texto selecionado", "Menus e IA", "Texto do item de menu sob o mouse.", "menu selecionado texto"),
            Info("MenuBackground", "Menu: fundo", "Menus e IA", "Fundo dos menus do editor.", "menu fundo background"),
            Info("MenuSelectedBackground", "Menu: fundo selecionado", "Menus e IA", "Fundo do item de menu destacado.", "menu selecionado fundo"),
            Info("MenuScrollbarBackground", "Menu: barra de rolagem (fundo)", "Menus e IA", "Trilho da barra de rolagem dos menus.", "menu scroll barra fundo"),
            Info("MenuScrollbarHandle", "Menu: barra de rolagem (alça)", "Menus e IA", "Alça da barra de rolagem dos menus.", "menu scroll barra alca"),
            Info("MenuBorder", "Menu: borda", "Menus e IA", "Contorno dos menus.", "menu borda border"),
            Info("DocViewCodeBackground", "Fundo de documentos de código", "Editor", "Fundo de visualizações de código/diff.", "documento codigo fundo"),
            Info("AICOOverlayText", "Overlay de IA: texto", "Menus e IA", "Texto do painel flutuante de IA.", "ia ai overlay texto"),
            Info("AICOOverlayButtonBackground", "Overlay de IA: botão", "Menus e IA", "Fundo dos botões do painel de IA.", "ia ai overlay botao"),
            Info("AICOOverlayButtonBackgroundHover", "Overlay de IA: botão (hover)", "Menus e IA", "Botão do painel de IA sob o mouse.", "ia ai overlay botao hover"),
            Info("AICOOverlayButtonBackgroundPressed", "Overlay de IA: botão pressionado", "Menus e IA", "Botão do painel de IA pressionado.", "ia ai overlay botao pressionado"),
            Info("IndentationRuler", "Guia de indentação", "Editor", "Linhas verticais que marcam a indentação.", "indentacao guia indent"),
            Info("ReviewableChangeAddedText", "Diff: texto adicionado", "Avisos e diff", "Fundo de linhas adicionadas em revisões.", "diff adicionado added"),
            Info("ReviewableChangeRemovedText", "Diff: texto removido", "Avisos e diff", "Fundo de linhas removidas em revisões.", "diff removido removed"),
            Info("Type", "Tipos (anotações de tipo)", "Sintaxe", "Nomes de tipos em anotações do Luau.", "tipo tipos type anotacao")
        };

        private static ScriptColorInfo Info(string token, string label, string group, string hint, string aliases)
        {
            ScriptColorInfo i = new ScriptColorInfo();
            i.Token = token; i.Label = label; i.Group = group; i.Hint = hint;
            i.Aliases = (aliases ?? "").Split(' ');
            return i;
        }

        private static Dictionary<string, ScriptColorInfo> _byToken;
        public static Dictionary<string, ScriptColorInfo> ByToken
        {
            get
            {
                if (_byToken == null)
                {
                    _byToken = new Dictionary<string, ScriptColorInfo>(StringComparer.Ordinal);
                    foreach (ScriptColorInfo i in Catalog) _byToken[i.Token] = i;
                }
                return _byToken;
            }
        }

        public static ScriptColorInfo GetInfo(string token)
        {
            ScriptColorInfo i;
            return ByToken.TryGetValue(token ?? "", out i) ? i : null;
        }

        public static string TokenFromPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!path.StartsWith(TokenPrefix, StringComparison.Ordinal)) return null;
            string token = path.Substring(TokenPrefix.Length);
            return ByToken.ContainsKey(token) ? token : null;
        }

        // ------------------------------------------------------------ schemes

        public static readonly ScriptScheme[] All =
        {
            new ScriptScheme
            {
                Id = DefaultSchemeId, Name = "Roblox Padrão", Desc = "Cores originais do editor do Roblox Studio", Colors = null
            },
            Build("monokai", "Monokai", "Clássico escuro com verde, rosa e amarelo",
                "#272822", "#F8F8F2", "#3E3D32", "#49483E", "#F8F8F2",
                "#F92672", "#E6DB74", "#AE81FF", "#75715E", "#A6E22E", "#66D9EF", "#FD971F", "#66D9EF", "#F92672",
                "#FF4689", "#E6DB74", "#66D9EF"),
            Build("dracula", "Dracula", "Roxo, rosa e ciano sobre grafite",
                "#282A36", "#F8F8F2", "#44475A", "#44475A", "#F8F8F2",
                "#FF79C6", "#F1FA8C", "#BD93F9", "#6272A4", "#50FA7B", "#8BE9FD", "#F8F8F2", "#8BE9FD", "#FF79C6",
                "#FF5555", "#FFB86C", "#8BE9FD"),
            Build("one-dark", "One Dark", "Equilíbrio escuro do Atom / VS Code",
                "#282C34", "#ABB2BF", "#2C313C", "#3E4451", "#E6E6E6",
                "#C678DD", "#98C379", "#D19A66", "#5C6370", "#61AFEF", "#56B6C2", "#E06C75", "#E5C07B", "#56B6C2",
                "#E06C75", "#E5C07B", "#61AFEF"),
            Build("nord", "Nord", "Cinza-azulado nórdico e calmo",
                "#2E3440", "#D8DEE9", "#3B4252", "#434C5E", "#ECEFF4",
                "#81A1C1", "#A3BE8C", "#B48EAD", "#616E88", "#88C0D0", "#8FBCBB", "#D8DEE9", "#8FBCBB", "#81A1C1",
                "#BF616A", "#EBCB8B", "#88C0D0"),
            Build("tokyo-night", "Tokyo Night", "Azul noturno com neon suave",
                "#1A1B26", "#C0CAF5", "#292E42", "#33467C", "#C0CAF5",
                "#BB9AF7", "#9ECE6A", "#FF9E64", "#565F89", "#7AA2F7", "#2AC3DE", "#73DACA", "#2AC3DE", "#89DDFF",
                "#F7768E", "#E0AF68", "#7DCFFF"),
            Build("solarized-dark", "Solarized Dark", "Azul-petróleo com cores equilibradas",
                "#002B36", "#839496", "#073642", "#073642", "#93A1A1",
                "#859900", "#2AA198", "#D33682", "#586E75", "#268BD2", "#B58900", "#93A1A1", "#CB4B16", "#859900",
                "#DC322F", "#B58900", "#268BD2"),
            Build("solarized-light", "Solarized Light", "Claro e confortável para ambientes iluminados",
                "#FDF6E3", "#657B83", "#EEE8D5", "#E4DDC8", "#586E75",
                "#859900", "#2AA198", "#D33682", "#93A1A1", "#268BD2", "#B58900", "#657B83", "#CB4B16", "#859900",
                "#DC322F", "#B58900", "#268BD2"),
            Build("gruvbox", "Gruvbox Dark", "Quente e retrô, com tons terrosos",
                "#282828", "#EBDBB2", "#3C3836", "#504945", "#EBDBB2",
                "#FB4934", "#B8BB26", "#D3869B", "#928374", "#FABD2F", "#8EC07C", "#83A598", "#8EC07C", "#FE8019",
                "#FB4934", "#FABD2F", "#8EC07C"),
            Build("github-light", "GitHub Light", "Claro e limpo para ler e editar código",
                "#FFFFFF", "#24292F", "#F6F8FA", "#B6D7FF", "#24292F",
                "#CF222E", "#0A3069", "#0550AE", "#6E7781", "#8250DF", "#953800", "#0550AE", "#953800", "#CF222E",
                "#CF222E", "#9A6700", "#0969DA"),
            Build("catppuccin-mocha", "Catppuccin Mocha", "Pastel suave sobre fundo escuro",
                "#1E1E2E", "#CDD6F4", "#313244", "#45475A", "#CDD6F4",
                "#CBA6F7", "#A6E3A1", "#FAB387", "#6C7086", "#89B4FA", "#F9E2AF", "#94E2D5", "#89B4FA", "#89DCEB",
                "#F38BA8", "#F9E2AF", "#74C7EC"),
            Build("vscode-dark", "VS Code Dark+", "Azul e roxo característicos do VS Code",
                "#1E1E1E", "#D4D4D4", "#2A2D2E", "#264F78", "#FFFFFF",
                "#C586C0", "#CE9178", "#B5CEA8", "#6A9955", "#DCDCAA", "#4EC9B0", "#9CDCFE", "#4EC9B0", "#D4D4D4",
                "#F44747", "#CCA700", "#569CD6")
        };

        public static ScriptScheme Find(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase)) return All[i];
            return All[0];
        }

        // Builds the full 49-token table from the main colors of a scheme.
        private static ScriptScheme Build(string id, string name, string desc,
            string bg, string fg, string activeLine, string selectionBg, string selectionText,
            string keyword, string str, string number, string comment, string functionName,
            string builtin, string property, string type, string op,
            string error, string warning, string hint)
        {
            Dictionary<string, string> c = new Dictionary<string, string>(StringComparer.Ordinal);
            c["Default"] = fg;
            c["Operator"] = op;
            c["Number"] = number;
            c["String"] = str;
            c["Comment"] = comment;
            c["Keyword"] = keyword;
            c["Builtin"] = builtin;
            c["Method"] = functionName;
            c["Property"] = property;
            c["Nil"] = number;
            c["Bool"] = number;
            c["Function"] = keyword;
            c["Local"] = keyword;
            c["Self"] = keyword;
            c["LuauKeyword"] = keyword;
            c["FunctionName"] = functionName;
            c["TODO"] = comment;
            c["Background"] = bg;
            c["SelectionText"] = selectionText;
            c["SelectionBackground"] = selectionBg;
            c["FindSelectionBackground"] = MixHex(bg, number, 0.45);
            c["MatchingWordBackground"] = MixHex(activeLine, fg, 0.10);
            c["Warning"] = warning;
            c["Error"] = error;
            c["Hint"] = hint;
            c["Info"] = activeLine;
            c["ActiveLine"] = activeLine;
            c["Whitespace"] = comment;
            c["DebuggerCurrentLine"] = activeLine;
            c["DebuggerErrorLine"] = MixHex(bg, error, 0.35);
            c["Ruler"] = comment;
            c["Bracket"] = fg;
            c["MenuPrimaryText"] = fg;
            c["MenuSecondaryText"] = comment;
            c["MenuSelectedText"] = selectionText;
            c["MenuBackground"] = activeLine;
            c["MenuSelectedBackground"] = selectionBg;
            c["MenuScrollbarBackground"] = activeLine;
            c["MenuScrollbarHandle"] = MixHex(activeLine, fg, 0.35);
            c["MenuBorder"] = MixHex(activeLine, fg, 0.18);
            c["DocViewCodeBackground"] = activeLine;
            c["AICOOverlayText"] = fg;
            c["AICOOverlayButtonBackground"] = activeLine;
            c["AICOOverlayButtonBackgroundHover"] = MixHex(activeLine, fg, 0.14);
            c["AICOOverlayButtonBackgroundPressed"] = MixHex(activeLine, fg, 0.24);
            c["IndentationRuler"] = comment;
            c["ReviewableChangeAddedText"] = MixHex(bg, "#34D399", 0.28);
            c["ReviewableChangeRemovedText"] = MixHex(bg, "#F87171", 0.28);
            c["Type"] = type;

            ScriptScheme s = new ScriptScheme();
            s.Id = id; s.Name = name; s.Desc = desc;
            s.Colors = new string[Tokens.Length];
            for (int i = 0; i < Tokens.Length; i++)
            {
                string v;
                if (!c.TryGetValue(Tokens[i], out v) || v == null) v = fg;
                s.Colors[i] = v;
            }
            return s;
        }

        public static string ColorOf(ScriptScheme scheme, string token)
        {
            if (scheme == null || scheme.Colors == null) return null;
            for (int i = 0; i < Tokens.Length; i++)
                if (Tokens[i] == token) return scheme.Colors[i];
            return null;
        }

        public static Dictionary<string, string> MapOf(ScriptScheme scheme)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (scheme == null || scheme.Colors == null) return map;
            for (int i = 0; i < Tokens.Length; i++) map[Tokens[i]] = scheme.Colors[i];
            return map;
        }

        public static string MixHex(string a, string b, double t)
        {
            uint ca, cb;
            if (!ColorUtil.TryParse(a, out ca)) ca = 0xFF000000u;
            if (!ColorUtil.TryParse(b, out cb)) cb = 0xFFFFFFFFu;
            if (t < 0) t = 0; else if (t > 1) t = 1;
            int r = (int)Math.Round(ColorUtil.R(ca) + (ColorUtil.R(cb) - ColorUtil.R(ca)) * t);
            int g = (int)Math.Round(ColorUtil.G(ca) + (ColorUtil.G(cb) - ColorUtil.G(ca)) * t);
            int bl = (int)Math.Round(ColorUtil.B(ca) + (ColorUtil.B(cb) - ColorUtil.B(ca)) * t);
            return "#" + r.ToString("X2", CultureInfo.InvariantCulture) + g.ToString("X2", CultureInfo.InvariantCulture) + bl.ToString("X2", CultureInfo.InvariantCulture);
        }
    }
}
