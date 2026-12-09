// Bark Park - leaving emojis out of posts and names, for people who don't want them read out.

using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BarkPark
{
    public static class Emoji
    {
        /// <summary>The user's choice.</summary>
        public static bool Hide;

        static bool IsEmoji(int c)
        {
            return (c >= 0x1F000 && c <= 0x1FAFF) || (c >= 0x2600 && c <= 0x27BF) || (c >= 0x2B05 && c <= 0x2B55)
                || c == 0x231A || c == 0x231B || c == 0x2328 || c == 0x23CF || (c >= 0x23E9 && c <= 0x23F3) || (c >= 0x23F8 && c <= 0x23FA) || (c >= 0xE0020 && c <= 0xE007F)
                || c == 0xFE0F || c == 0xFE0E || c == 0x200D || c == 0x20E3 || c == 0x3030 || c == 0x303D || c == 0x3297 || c == 0x3299;
        }

        /// <summary>The words without emojis, if the user wants that; otherwise unchanged.</summary>
        /// <param name="custom">A server's own emojis, which arrive as names between colons.</param>
        public static string Clean(string text, IEnumerable<CustomEmoji> custom = null)
        {
            return Hide ? Strip(text, custom) : text;
        }

        public static string Strip(string text, IEnumerable<CustomEmoji> custom = null)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            var t = text;
            if (custom != null)
                foreach (var e in custom)
                    if (e != null && !string.IsNullOrEmpty(e.Shortcode)) t = t.Replace(":" + e.Shortcode + ":", "");
            var b = new StringBuilder(t.Length);
            for (int i = 0; i < t.Length; i++)
            {
                bool pair = char.IsHighSurrogate(t[i]) && i + 1 < t.Length && char.IsLowSurrogate(t[i + 1]);
                int c = pair ? char.ConvertToUtf32(t[i], t[i + 1]) : t[i];
                if (!IsEmoji(c)) { b.Append(t[i]); if (pair) b.Append(t[i + 1]); }
                if (pair) i++;
            }
            if (b.Length == text.Length) return text;
            // Tidy the gaps that were left behind.
            var left = Regex.Replace(b.ToString(), @"[ \t]{2,}", " ");
            left = Regex.Replace(left, @" +(?=[,.!?](\s|$))", "");
            left = Regex.Replace(left, @"(?m)^[ \t]+|[ \t]+(?=\r?$)", "");
            return left.Trim();
        }
    }
}
