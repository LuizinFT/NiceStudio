using System;
using System.Globalization;

namespace StudioChroma
{
    /// <summary>Helpers for colors stored as "#RRGGBB" or "#AARRGGBB" (Qt ARGB order).</summary>
    public static class ColorUtil
    {
        public static bool IsEditableHex(string s)
        {
            if (string.IsNullOrEmpty(s) || s[0] != '#') return false;
            int n = s.Length - 1;
            if (n != 6 && n != 8) return false;
            for (int i = 1; i < s.Length; i++) if (!Uri.IsHexDigit(s[i])) return false;
            return true;
        }

        public static bool HasAlpha(string hex)
        {
            return hex != null && hex.Length == 9 && hex[0] == '#';
        }

        public static bool TryParse(string hex, out uint argb)
        {
            argb = 0;
            if (!IsEditableHex(hex)) return false;
            string h = hex.Substring(1);
            argb = uint.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (h.Length == 6) argb |= 0xFF000000u;
            return true;
        }

        public static string Format(uint argb, bool withAlpha)
        {
            if (withAlpha) return "#" + argb.ToString("X8", CultureInfo.InvariantCulture);
            return "#" + (argb & 0x00FFFFFFu).ToString("X6", CultureInfo.InvariantCulture);
        }

        public static int A(uint c) { return (int)((c >> 24) & 0xFF); }
        public static int R(uint c) { return (int)((c >> 16) & 0xFF); }
        public static int G(uint c) { return (int)((c >> 8) & 0xFF); }
        public static int B(uint c) { return (int)(c & 0xFF); }

        private static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

        public static uint Opaque(int r, int g, int b)
        {
            return 0xFF000000u | ((uint)Clamp(r) << 16) | ((uint)Clamp(g) << 8) | (uint)Clamp(b);
        }

        public static uint FromRgbKey(string key6)
        {
            uint v = uint.Parse(key6.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return 0xFF000000u | (v & 0x00FFFFFFu);
        }

        public static string RgbKey(uint argb)
        {
            return (argb & 0x00FFFFFFu).ToString("X6", CultureInfo.InvariantCulture);
        }

        /// <summary>Mixes RGB from a (t=0) to b (t=1), keeping alpha of a.</summary>
        public static uint Mix(uint a, uint b, double t)
        {
            if (t < 0) t = 0; else if (t > 1) t = 1;
            int r = (int)Math.Round(R(a) + (R(b) - R(a)) * t);
            int g = (int)Math.Round(G(a) + (G(b) - G(a)) * t);
            int bl = (int)Math.Round(B(a) + (B(b) - B(a)) * t);
            return ((uint)A(a) << 24) | ((uint)Clamp(r) << 16) | ((uint)Clamp(g) << 8) | (uint)Clamp(bl);
        }

        public static uint Lighten(uint c, double t)
        {
            uint m = Mix(0xFF000000u | (c & 0x00FFFFFFu), 0xFFFFFFFFu, t);
            return ((uint)A(c) << 24) | (m & 0x00FFFFFFu);
        }

        public static uint Darken(uint c, double t)
        {
            uint m = Mix(0xFF000000u | (c & 0x00FFFFFFu), 0xFF000000u, t);
            return ((uint)A(c) << 24) | (m & 0x00FFFFFFu);
        }

        private static bool IsHex(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (!Uri.IsHexDigit(s[i])) return false;
            return true;
        }

        /// <summary>Normalizes user input like "335fff" or "#335FFF" into "#335FFF" (or 8-digit if allowed).</summary>
        public static string NormalizeInput(string input, bool allowAlpha)
        {
            if (input == null) return null;
            string s = input.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length == 6 && IsHex(s)) return "#" + s.ToUpperInvariant();
            if (allowAlpha && s.Length == 8 && IsHex(s)) return "#" + s.ToUpperInvariant();
            return null;
        }
    }
}
