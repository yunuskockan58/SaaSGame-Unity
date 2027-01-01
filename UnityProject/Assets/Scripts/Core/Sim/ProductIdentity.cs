using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// The player's own name, logo, purpose and target audience for the first product.
    /// The product keeps its internal id ("booking"); games without this record show the old name.
    /// </summary>
    public static class ProductIdentity
    {
        public const string Key = "product_identity";
        public const int NameLimit = 18;
        public const int IconCount = 12;
        public const int ColorCount = 8;
        public static readonly string[] Themes = { "salon", "table", "clinic", "gym" };
        public static readonly string[] Audiences = { "small", "growing", "corporate" };

        private static readonly Dictionary<string, string[]> Ideas = new Dictionary<string, string[]>
        {
            ["salon"] = new[] { "Makasla", "Sıra Sende", "Koltuk" },
            ["table"] = new[] { "Masam", "Sofra", "Yerin Hazır" },
            ["clinic"] = new[] { "Muayenem", "Hekimce", "Şifa Takvimi" },
            ["gym"] = new[] { "Formda", "Salonum", "Set Bitti" },
        };

        public static Dictionary<string, object> Read(Dictionary<string, object> s)
            => s != null && s.TryGetValue(Key, out var raw) && raw is Dictionary<string, object> d && d.Count > 0 ? d : null;

        public static bool Chosen(Dictionary<string, object> s) => Read(s) != null;

        public static string Name(Dictionary<string, object> s, bool en) => Read(s)?.GetString("name", "") ?? (en ? "Booking" : "Randevu");

        /// <summary>Puts the player's product name into a sentence written with the old name.</summary>
        public static string Fill(Dictionary<string, object> s, string text)
        {
            var own = Read(s);
            return own == null || text == null ? text : text.Replace(text.Contains("Randevu") ? "Randevu" : "Booking", own.GetString("name", ""));
        }

        public static string Suggest(string theme, int turn)
        {
            var ideas = Ideas.TryGetValue(theme ?? "", out var found) ? found : Ideas["salon"];
            return ideas[MathHelpers.PosMod(turn, ideas.Length)];
        }

        /// <summary>Trims, drops characters that would break labels and joins repeated spaces.</summary>
        public static string Clean(string name)
        {
            var kept = new string((name ?? "").Select(c => char.IsWhiteSpace(c) ? ' ' : c).Where(c => !char.IsControl(c) && "<>{}%".IndexOf(c) < 0).ToArray());
            kept = string.Join(" ", kept.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return kept.Length > NameLimit ? kept.Substring(0, NameLimit).TrimEnd() : kept;
        }

        public static bool Set(Dictionary<string, object> s, string name, int icon, int color, string theme, string audience)
        {
            var clean = Clean(name);
            var record = new Dictionary<string, object>
            {
                ["name"] = clean == "" ? Suggest(theme, 0) : clean,
                ["icon"] = icon,
                ["color"] = color,
                ["theme"] = theme,
                ["audience"] = audience,
            };
            if (s == null || !Valid(record)) return false;
            s[Key] = record;
            return true;
        }

        public static bool Valid(object raw)
        {
            return raw is Dictionary<string, object> d && d.Count == 5
                && d.GetValueOrDefault("name") is string name && name.Length > 0 && name == Clean(name)
                && InRange(d.GetValueOrDefault("icon"), IconCount) && InRange(d.GetValueOrDefault("color"), ColorCount)
                && d.GetValueOrDefault("theme") is string theme && Array.IndexOf(Themes, theme) >= 0
                && d.GetValueOrDefault("audience") is string audience && Array.IndexOf(Audiences, audience) >= 0;
        }

        private static bool InRange(object raw, int count)
        {
            if (raw is not (int or long or float or double)) return false;
            var n = Convert.ToDouble(raw);
            return n >= 0 && n < count && Math.Floor(n) == n;
        }
    }
}
