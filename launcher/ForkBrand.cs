using System;
using System.Drawing;
using System.Text.RegularExpressions;

namespace MPFever
{
    /// <summary>Fork branding and extra Neo-Minimalist Bento (Midnight Cobalt) surface tokens.</summary>
    static class ForkBrand
    {
        public const string AppName = "SwiftFever";
        public const string Subtitle = "Performance-optimized multiplayer";
        public const string AuthorName = "Dan1el-19";
        public const string AuthorUrl = "https://github.com/Dan1el-19/SwiftFever";
        public const string BaseAuthorName = "dkdknight";
        public const string BaseAuthorUrl = "https://github.com/dkdknight/MPFever";

        static readonly Regex BrandPattern = new Regex(@"(?<![/\\])MPFever(?!\.exe\b|-x\.y\.z\.zip|\s+resync\b)", RegexOptions.Compiled);

        /// <summary>Rebrands user-facing localized text from MPFever to SwiftFever without altering lang.json keys,
        /// executable/archive/save names, URLs, or upstream Ko-fi/Discord notices.</summary>
        public static string Rebrand(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("MPFever", StringComparison.Ordinal) < 0) return text;
            if (text.IndexOf("ko-fi.com/knighthd", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("discord.gg/DfMxFUQZCR", StringComparison.OrdinalIgnoreCase) >= 0)
                return text;
            return BrandPattern.Replace(text, AppName);
        }

        public static readonly Color SurfaceElevated = Color.FromArgb(24, 32, 48); // #182030
        public static readonly Color LogBg = Color.FromArgb(13, 17, 26);         // #0D111A
        public static readonly Color SubtleBorder = Color.FromArgb(22, 30, 46);  // #161E2E
        public static readonly Color PillBg = Color.FromArgb(22, 29, 44);        // #161D2C
    }
}
