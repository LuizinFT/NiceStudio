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

        public ThemeSettings For(string baseKind)
        {
            return baseKind == ThemeEngine.BaseLight ? Light : Dark;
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
                JNode lb = root.Get("LastBase");
                if (lb != null && lb.Kind == JKind.String && (lb.Str == ThemeEngine.BaseDark || lb.Str == ThemeEngine.BaseLight)) p.LastBase = lb.Str;
            }
            catch { }
            return p;
        }

        public void Save()
        {
            try
            {
                AppPaths.EnsureDir(AppPaths.LocalDir);
                JNode root = JNode.NewObject();
                root.Set("Dark", SettingsToNode(Dark));
                root.Set("Light", SettingsToNode(Light));
                root.Set("LastBase", JNode.String(LastBase ?? ThemeEngine.BaseDark));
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
            return s;
        }
    }
}
