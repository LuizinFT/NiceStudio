using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StudioChroma
{
    public enum JKind { Null, Bool, Number, String, Array, Object }

    /// <summary>Minimal JSON DOM that preserves key order and raw number formatting.</summary>
    public sealed class JNode
    {
        public JKind Kind;
        public bool BoolValue;
        public string Str;
        public string RawNumber;
        public List<JNode> Items;
        public List<KeyValuePair<string, JNode>> Props;

        public static JNode Null() { return new JNode { Kind = JKind.Null }; }
        public static JNode Bool(bool v) { return new JNode { Kind = JKind.Bool, BoolValue = v }; }
        public static JNode Number(string raw) { return new JNode { Kind = JKind.Number, RawNumber = raw }; }
        public static JNode String(string s) { return new JNode { Kind = JKind.String, Str = s ?? "" }; }
        public static JNode NewArray() { return new JNode { Kind = JKind.Array, Items = new List<JNode>() }; }
        public static JNode NewObject() { return new JNode { Kind = JKind.Object, Props = new List<KeyValuePair<string, JNode>>() }; }

        public JNode Get(string key)
        {
            if (Kind != JKind.Object || Props == null) return null;
            for (int i = 0; i < Props.Count; i++)
                if (Props[i].Key == key) return Props[i].Value;
            return null;
        }

        public void Set(string key, JNode value)
        {
            if (Kind != JKind.Object) throw new InvalidOperationException("Set() chamado em no que nao e objeto.");
            if (Props == null) Props = new List<KeyValuePair<string, JNode>>();
            for (int i = 0; i < Props.Count; i++)
            {
                if (Props[i].Key == key)
                {
                    Props[i] = new KeyValuePair<string, JNode>(key, value);
                    return;
                }
            }
            Props.Add(new KeyValuePair<string, JNode>(key, value));
        }

        public JNode Clone()
        {
            JNode c = new JNode { Kind = Kind, BoolValue = BoolValue, Str = Str, RawNumber = RawNumber };
            if (Items != null)
            {
                c.Items = new List<JNode>(Items.Count);
                for (int i = 0; i < Items.Count; i++) c.Items.Add(Items[i].Clone());
            }
            if (Props != null)
            {
                c.Props = new List<KeyValuePair<string, JNode>>(Props.Count);
                for (int i = 0; i < Props.Count; i++) c.Props.Add(new KeyValuePair<string, JNode>(Props[i].Key, Props[i].Value.Clone()));
            }
            return c;
        }

        public static JNode Parse(string text)
        {
            if (text == null) throw new FormatException("JSON vazio.");
            Parser p = new Parser(text);
            p.SkipWs();
            JNode v = p.ParseValue();
            p.SkipWs();
            if (p.Pos != text.Length) throw new FormatException("Conteudo extra apos o JSON na posicao " + p.Pos + ".");
            return v;
        }

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder(65536);
            Write(sb, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        private void Write(StringBuilder sb, int indent)
        {
            switch (Kind)
            {
                case JKind.Null: sb.Append("null"); break;
                case JKind.Bool: sb.Append(BoolValue ? "true" : "false"); break;
                case JKind.Number: sb.Append(RawNumber); break;
                case JKind.String: WriteString(sb, Str); break;
                case JKind.Array:
                    if (Items == null || Items.Count == 0) { sb.Append("[]"); break; }
                    sb.Append("[\n");
                    for (int i = 0; i < Items.Count; i++)
                    {
                        Indent(sb, indent + 1);
                        Items[i].Write(sb, indent + 1);
                        if (i < Items.Count - 1) sb.Append(',');
                        sb.Append('\n');
                    }
                    Indent(sb, indent);
                    sb.Append(']');
                    break;
                case JKind.Object:
                    if (Props == null || Props.Count == 0) { sb.Append("{}"); break; }
                    sb.Append("{\n");
                    for (int i = 0; i < Props.Count; i++)
                    {
                        Indent(sb, indent + 1);
                        WriteString(sb, Props[i].Key);
                        sb.Append(": ");
                        Props[i].Value.Write(sb, indent + 1);
                        if (i < Props.Count - 1) sb.Append(',');
                        sb.Append('\n');
                    }
                    Indent(sb, indent);
                    sb.Append('}');
                    break;
            }
        }

        private static void Indent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++) sb.Append("    ");
        }

        public static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (s != null)
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char ch = s[i];
                    switch (ch)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                            else sb.Append(ch);
                            break;
                    }
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _s;
            public int Pos;

            public Parser(string s) { _s = s; Pos = 0; }

            public void SkipWs()
            {
                while (Pos < _s.Length)
                {
                    char c = _s[Pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') Pos++;
                    else break;
                }
            }

            private FormatException Err(string msg)
            {
                return new FormatException(msg + " (posicao " + Pos + ")");
            }

            public JNode ParseValue()
            {
                if (Pos >= _s.Length) throw Err("Fim inesperado do JSON.");
                char c = _s[Pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return JNode.String(ParseString());
                if (c == 't') { Expect("true"); return JNode.Bool(true); }
                if (c == 'f') { Expect("false"); return JNode.Bool(false); }
                if (c == 'n') { Expect("null"); return JNode.Null(); }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw Err("Caractere inesperado '" + c + "'.");
            }

            private void Expect(string lit)
            {
                if (Pos + lit.Length > _s.Length || string.CompareOrdinal(_s, Pos, lit, 0, lit.Length) != 0) throw Err("Literal esperado: " + lit);
                Pos += lit.Length;
            }

            private JNode ParseObject()
            {
                JNode obj = JNode.NewObject();
                Pos++; // {
                SkipWs();
                if (Pos < _s.Length && _s[Pos] == '}') { Pos++; return obj; }
                while (true)
                {
                    SkipWs();
                    if (Pos >= _s.Length || _s[Pos] != '"') throw Err("Chave de objeto esperada.");
                    string key = ParseString();
                    SkipWs();
                    if (Pos >= _s.Length || _s[Pos] != ':') throw Err("':' esperado.");
                    Pos++;
                    SkipWs();
                    JNode val = ParseValue();
                    obj.Set(key, val);
                    SkipWs();
                    if (Pos >= _s.Length) throw Err("Objeto sem fechamento.");
                    char c = _s[Pos];
                    if (c == ',') { Pos++; continue; }
                    if (c == '}') { Pos++; break; }
                    throw Err("',' ou '}' esperado.");
                }
                return obj;
            }

            private JNode ParseArray()
            {
                JNode arr = JNode.NewArray();
                Pos++; // [
                SkipWs();
                if (Pos < _s.Length && _s[Pos] == ']') { Pos++; return arr; }
                while (true)
                {
                    SkipWs();
                    arr.Items.Add(ParseValue());
                    SkipWs();
                    if (Pos >= _s.Length) throw Err("Array sem fechamento.");
                    char c = _s[Pos];
                    if (c == ',') { Pos++; continue; }
                    if (c == ']') { Pos++; break; }
                    throw Err("',' ou ']' esperado.");
                }
                return arr;
            }

            private string ParseString()
            {
                Pos++; // opening quote
                StringBuilder sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= _s.Length) throw Err("String sem fechamento.");
                    char c = _s[Pos++];
                    if (c == '"') break;
                    if (c == '\\')
                    {
                        if (Pos >= _s.Length) throw Err("Escape incompleto.");
                        char e = _s[Pos++];
                        switch (e)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (Pos + 4 > _s.Length) throw Err("Escape \\u incompleto.");
                                sb.Append((char)ushort.Parse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                                Pos += 4;
                                break;
                            default: throw Err("Escape invalido.");
                        }
                    }
                    else sb.Append(c);
                }
                return sb.ToString();
            }

            private JNode ParseNumber()
            {
                int start = Pos;
                if (_s[Pos] == '-') Pos++;
                while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++;
                if (Pos < _s.Length && _s[Pos] == '.') { Pos++; while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++; }
                if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    Pos++;
                    if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-')) Pos++;
                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++;
                }
                return JNode.Number(_s.Substring(start, Pos - start));
            }
        }
    }

    /// <summary>Path helpers: paths use '/' and skip single-key array wrappers (e.g. Colors/Token/State).</summary>
    public static class ThemePath
    {
        public static JNode Resolve(JNode root, string path)
        {
            if (root == null || path == null) return null;
            if (path.Length == 0) return root;
            return ResolveFrom(root, path.Split('/'), 0);
        }

        private static JNode ResolveFrom(JNode node, string[] segs, int i)
        {
            if (i >= segs.Length) return node;
            if (node == null) return null;
            string seg = segs[i];
            if (node.Kind == JKind.Object)
            {
                JNode child = node.Get(seg);
                if (child == null) return null;
                return ResolveFrom(child, segs, i + 1);
            }
            if (node.Kind == JKind.Array && node.Items != null)
            {
                int idx;
                if (int.TryParse(seg, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx))
                {
                    if (idx >= 0 && idx < node.Items.Count) return ResolveFrom(node.Items[idx], segs, i + 1);
                    return null;
                }
                for (int k = 0; k < node.Items.Count; k++)
                {
                    JNode it = node.Items[k];
                    if (it != null && it.Kind == JKind.Object && it.Props != null && it.Props.Count == 1 && it.Props[0].Key == seg)
                        return ResolveFrom(it.Props[0].Value, segs, i + 1);
                }
                return null;
            }
            return null;
        }

        public static bool Set(JNode root, string path, string value)
        {
            if (root == null || string.IsNullOrEmpty(path)) return false;
            int slash = path.LastIndexOf('/');
            string parentPath = slash < 0 ? "" : path.Substring(0, slash);
            string key = slash < 0 ? path : path.Substring(slash + 1);
            JNode parent = Resolve(root, parentPath);
            if (parent == null || parent.Kind != JKind.Object) return false;
            if (parent.Get(key) == null) return false;
            parent.Set(key, JNode.String(value));
            return true;
        }

        /// <summary>Enumerates every leaf, calling onLeaf(path, node) for string leaves.</summary>
        public static void WalkStrings(JNode node, string path, Action<string, string> onString)
        {
            if (node == null) return;
            if (node.Kind == JKind.Object)
            {
                if (node.Props == null) return;
                for (int i = 0; i < node.Props.Count; i++)
                {
                    string np = path.Length == 0 ? node.Props[i].Key : path + "/" + node.Props[i].Key;
                    WalkStrings(node.Props[i].Value, np, onString);
                }
            }
            else if (node.Kind == JKind.Array)
            {
                if (node.Items == null) return;
                for (int i = 0; i < node.Items.Count; i++)
                {
                    JNode it = node.Items[i];
                    if (it != null && it.Kind == JKind.Object && it.Props != null && it.Props.Count == 1)
                        WalkStrings(it.Props[0].Value, path + "/" + it.Props[0].Key, onString);
                    else
                        WalkStrings(it, path + "/" + i.ToString(CultureInfo.InvariantCulture), onString);
                }
            }
            else if (node.Kind == JKind.String && onString != null)
            {
                onString(path, node.Str);
            }
        }
    }
}
