using System;
using System.Collections.Generic;
using System.IO;

namespace StudioChroma
{
    public sealed class Profile
    {
        public ThemeSettings Dark = new ThemeSettings { Preset = Presets.DefaultId };
        public ThemeSettings Light = new ThemeSettings { Preset = Presets.DefaultLightId };
        public string LastBase = ThemeEngine.BaseDark;
        // Preferência pendente da aba Fontes (aplicada ao Studio só quando o usuário clicar em Aplicar).
        public string FontFamily = "Times New Roman";
        public string FontStyle = "Regular";
        public int FontScalePercent = 100;
        public string UiLanguage = "pt-BR";
        public string StudioLanguage = "";

        public ThemeSettings For(string baseKind)
        {
            return baseKind == ThemeEngine.BaseLight ? Light : Dark;
        }

        /// <summary>As cores do editor de scripts são compartilhadas pelos temas escuro e claro.
        /// Copia o esquema/ajustes de <paramref name="source"/> para o outro tema.</summary>
        public void SyncScriptColors(ThemeSettings source)
        {
            if (source == null) return;
            ThemeSettings other = ReferenceEquals(source, Dark) ? Light : Dark;
            if (other == null || ReferenceEquals(other, source)) return;
            other.ScriptScheme = source.ScriptScheme;
            other.ScriptOverrides = new Dictionary<string, string>(source.ScriptOverrides ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        }

        public static Profile Load()
        {
            Profile p = new Profile();
            try
            {
                if (!File.Exists(AppPaths.ProfileFile)) return p;
                JNode root = JNode.Parse(File.ReadAllText(AppPaths.ProfileFile));
                if (root == null || root.Kind != JKind.Object) return p;
                JNode d = root.Get("Dark"); if (d != null) p.Dark = ParseSettings(d, false);
                JNode l = root.Get("Light"); if (l != null) p.Light = ParseSettings(l, true);
                // Compatibilidade: se apenas um dos temas guardava as cores de script, usa-as para ambos.
                if ((p.Dark.ScriptScheme == ScriptThemes.DefaultSchemeId && p.Dark.ScriptOverrides.Count == 0) &&
                    (p.Light.ScriptScheme != ScriptThemes.DefaultSchemeId || p.Light.ScriptOverrides.Count > 0))
                    p.SyncScriptColors(p.Light);
                else
                    p.SyncScriptColors(p.Dark);
                JNode lb = root.Get("LastBase");
                if (lb != null && lb.Kind == JKind.String && (lb.Str == ThemeEngine.BaseDark || lb.Str == ThemeEngine.BaseLight)) p.LastBase = lb.Str;
                string ff = GetStr(root, "FontFamily");
                if (!string.IsNullOrWhiteSpace(ff)) p.FontFamily = ff;
                string fs = GetStr(root, "FontStyle");
                if (!string.IsNullOrWhiteSpace(fs) && FontStyles.IsValid(fs)) p.FontStyle = fs;
                JNode scale = root.Get("FontScalePercent");
                if (scale != null && scale.Kind == JKind.Number) { int parsedScale; if (int.TryParse(scale.RawNumber, out parsedScale)) p.FontScalePercent = Math.Max(75, Math.Min(150, parsedScale)); }
                string uiLang = GetStr(root, "UiLanguage"); if (!string.IsNullOrWhiteSpace(uiLang)) p.UiLanguage = uiLang;
                string studioLang = GetStr(root, "StudioLanguage"); if (studioLang != null) p.StudioLanguage = studioLang;
            }
            catch { }
            return p;
        }

        public void Save()
        {
            try
            {
                AppPaths.EnsureDir(AppPaths.LocalDir);
                SyncScriptColors(Dark);
                JNode root = JNode.NewObject();
                root.Set("Dark", SettingsToNode(Dark));
                root.Set("Light", SettingsToNode(Light));
                root.Set("LastBase", JNode.String(LastBase ?? ThemeEngine.BaseDark));
                root.Set("FontFamily", JNode.String(FontFamily ?? ""));
                root.Set("FontStyle", JNode.String(FontStyles.IsValid(FontStyle) ? FontStyle : FontStyles.Regular));
                root.Set("FontScalePercent", JNode.Number(Math.Max(75, Math.Min(150, FontScalePercent)).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                root.Set("UiLanguage", JNode.String(UiLanguage ?? "pt-BR"));
                root.Set("StudioLanguage", JNode.String(StudioLanguage ?? ""));
                AppPaths.AtomicWriteAllText(AppPaths.ProfileFile, root.ToJson());
            }
            catch { }
        }

        public static JNode SettingsToNode(ThemeSettings s)
        {
            JNode n = JNode.NewObject();
            n.Set("Preset", JNode.String(s.Preset ?? ""));
            n.Set("Accent", string.IsNullOrEmpty(s.Accent) ? JNode.Null() : JNode.String(s.Accent));
            JNode ov = JNode.NewObject();
            if (s.Overrides != null)
                foreach (KeyValuePair<string, string> kv in s.Overrides) ov.Set(kv.Key, JNode.String(kv.Value));
            n.Set("Overrides", ov);
            n.Set("ScriptScheme", JNode.String(string.IsNullOrEmpty(s.ScriptScheme) ? ScriptThemes.DefaultSchemeId : s.ScriptScheme));
            JNode sov = JNode.NewObject();
            if (s.ScriptOverrides != null)
                foreach (KeyValuePair<string, string> kv in s.ScriptOverrides) sov.Set(kv.Key, JNode.String(kv.Value));
            n.Set("ScriptOverrides", sov);
            return n;
        }

        private static string GetStr(JNode o, string key)
        {
            JNode n = o.Get(key);
            return n != null && n.Kind == JKind.String ? n.Str : null;
        }

        public static ThemeSettings ParseSettings(JNode n, bool forLight)
        {
            ThemeSettings s = new ThemeSettings();
            s.Preset = GetStr(n, "Preset") ?? Presets.DefaultIdFor(forLight);
            PalettePreset pr = Presets.Find(s.Preset, forLight);
            s.Preset = pr != null ? pr.Id : Presets.DefaultIdFor(forLight);
            string accent = GetStr(n, "Accent");
            s.Accent = accent != null ? Presets.NormalizeAccent(accent) : null;
            JNode ov = n.Get("Overrides");
            if (ov != null && ov.Kind == JKind.Object && ov.Props != null)
            {
                foreach (KeyValuePair<string, JNode> kv in ov.Props)
                {
                    if (kv.Value == null || kv.Value.Kind != JKind.String) continue;
                    if (kv.Key == "Name" || kv.Key.StartsWith("Paths", StringComparison.Ordinal)) continue;
                    string norm = ColorUtil.NormalizeInput(kv.Value.Str, true);
                    if (norm != null) s.Overrides[kv.Key] = norm;
                }
            }
            string scheme = GetStr(n, "ScriptScheme");
            ScriptScheme found = string.IsNullOrEmpty(scheme) ? null : ScriptThemes.Find(scheme);
            s.ScriptScheme = (found != null && string.Equals(found.Id, scheme, StringComparison.OrdinalIgnoreCase))
                ? found.Id : ScriptThemes.DefaultSchemeId;
            JNode sov = n.Get("ScriptOverrides");
            if (sov != null && sov.Kind == JKind.Object && sov.Props != null)
            {
                foreach (KeyValuePair<string, JNode> kv in sov.Props)
                {
                    if (kv.Value == null || kv.Value.Kind != JKind.String) continue;
                    string token = kv.Key.StartsWith("Presets/", StringComparison.Ordinal)
                        ? ScriptThemes.TokenFromPath(kv.Key) : kv.Key;
                    if (token == null || !ScriptThemes.ByToken.ContainsKey(token)) continue;
                    string norm = ColorUtil.NormalizeInput(kv.Value.Str, false);
                    if (norm != null) s.ScriptOverrides[token] = norm;
                }
            }
            return s;
        }
    }
}
