using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// What customers want from the next release: ten points over four qualities and three features.
    /// It follows from the chosen audience and purpose, and shifts a little after every release. Nothing is random,
    /// so a saved release can be checked again from its market text ("small:salon:0").
    /// </summary>
    public static class CustomerTaste
    {
        public const int ClueCount = 3;
        public const int FeatureLimit = 3;
        public const int InterviewHours = 1;

        // Points for ease, speed, security and efficiency. An audience gives nine, its purpose adds the tenth.
        private static readonly Dictionary<string, int[]> Base = new Dictionary<string, int[]>
        {
            ["small"] = new[] { 5, 2, 1, 1 },
            ["growing"] = new[] { 2, 4, 1, 2 },
            ["corporate"] = new[] { 1, 2, 5, 1 },
            ["booking"] = new[] { 4, 3, 1, 2 },
            ["logpulse"] = new[] { 1, 4, 1, 4 },
            ["payshield"] = new[] { 1, 2, 5, 2 },
            ["cloudvault"] = new[] { 1, 3, 4, 2 },
        };

        private static readonly Dictionary<string, string[]> Likes = new Dictionary<string, string[]>
        {
            ["small"] = new[] { "mobile_ui", "multi_lang", "two_factor", "live_reports", "auto_scale", "open_api" },
            ["growing"] = new[] { "live_reports", "open_api", "multi_lang", "auto_scale", "mobile_ui", "two_factor" },
            ["corporate"] = new[] { "two_factor", "open_api", "auto_scale", "multi_lang", "live_reports", "mobile_ui" },
            ["booking"] = new[] { "mobile_ui", "multi_lang", "open_api", "live_reports", "two_factor", "auto_scale" },
            ["logpulse"] = new[] { "live_reports", "auto_scale", "two_factor", "open_api", "multi_lang", "mobile_ui" },
            ["payshield"] = new[] { "two_factor", "open_api", "multi_lang", "live_reports", "mobile_ui", "auto_scale" },
            ["cloudvault"] = new[] { "two_factor", "auto_scale", "open_api", "mobile_ui", "live_reports", "multi_lang" },
        };

        private static string Audience(Dictionary<string, object> s) => ProductIdentity.Read(s)?.GetString("audience", "") ?? "";

        // ---------------------------------------------------------------- the market of a release

        public static string Market(Dictionary<string, object> s, string product)
        {
            var round = 0;
            foreach (var row in s.GetDict("product_studio").GetList("history").OfType<Dictionary<string, object>>())
                if (row.GetString("product", "") == product && Read(product, row.GetString("market", ""), out _, out _, out var past)) round = past + 1;
            var own = product == "booking" ? ProductIdentity.Read(s) : null;
            return $"{own?.GetString("audience", "") ?? ""}:{own?.GetString("theme", "") ?? ""}:{round}";
        }

        private static bool Read(string product, string market, out string taste, out int theme, out int round)
        {
            taste = product;
            theme = -1;
            round = 0;
            var parts = (market ?? "").Split(':');
            if (parts.Length != 3 || !Base.ContainsKey(product ?? "") || !int.TryParse(parts[2], out round) || round < 0 || round > 1000000 || round.ToString() != parts[2]) return false;
            if (parts[0] == "" && parts[1] == "") return true;
            theme = Array.IndexOf(ProductIdentity.Themes, parts[1]);
            taste = parts[0];
            return product == "booking" && theme >= 0 && Array.IndexOf(ProductIdentity.Audiences, parts[0]) >= 0;
        }

        public static bool Valid(string product, object market) => market is string text && Read(product, text, out _, out _, out _);

        /// <summary>The ten points customers would give, in the order of <see cref="ProductStudio.Axes"/>.</summary>
        public static int[] Points(string product, string market)
        {
            if (!Read(product, market, out var taste, out var theme, out var round)) return new[] { 3, 3, 2, 2 };
            var points = (int[])Base[taste].Clone();
            if (theme >= 0) points[theme] += 1;
            if (round == 0) return points;
            var from = Top(points);
            var others = Enumerable.Range(0, points.Length).Where(i => i != from).ToArray();
            var moved = Math.Min(points[from] - 1, 1 + round % 2);
            points[from] -= moved;
            points[others[round % others.Length]] += moved;
            return points;
        }

        public static string[] Wanted(string product, string market)
        {
            if (!Read(product, market, out var taste, out _, out var round)) return Array.Empty<string>();
            var list = Likes[taste];
            return new[] { list[0], list[1 + round % 5], list[1 + (round + 2) % 5] };
        }

        public static int Top(int[] points) => Array.IndexOf(points, points.Max());
        public static int Low(int[] points) => Array.LastIndexOf(points, points.Min());

        /// <summary>Wanted features carry a release; the rest are a small extra.</summary>
        public static int FeatureValue(string product, string market, IEnumerable<string> chosen)
        {
            var wanted = Wanted(product, market);
            return chosen.Sum(f => Array.IndexOf(wanted, f) >= 0 ? 10 : 3);
        }

        public static int BugPenalty(string market) => market.StartsWith("corporate:", StringComparison.Ordinal) ? 4 : 2;

        // ---------------------------------------------------------------- interviews

        public static int Clues(Dictionary<string, object> s, string product) => s.GetDict("product_studio").GetDict("clues").GetInt(product, 0);

        /// <summary>Whether the plan follows clue 0 (most important quality), 1 (two wanted features) or 2 (least important quality).</summary>
        public static bool Follows(string product, string market, int clue, Dictionary<string, object> weights, IReadOnlyCollection<string> chosen)
        {
            var points = Points(product, market);
            if (clue == 1) return Wanted(product, market).Skip(1).All(chosen.Contains);
            var axis = clue == 0 ? Top(points) : Low(points);
            var given = weights.GetInt(ProductStudio.Axes[axis], 0) / 10;
            return clue == 0 ? given >= points[axis] : given <= points[axis];
        }

        // ---------------------------------------------------------------- what the audience changes every day

        public static double Price(Dictionary<string, object> s) => Audience(s) switch { "small" => 0.9, "corporate" => 1.25, _ => 1.0 };

        public static int Support(Dictionary<string, object> s, int load) => Audience(s) switch
        {
            "small" => (int)Math.Ceiling(load * 1.25),
            "corporate" => (int)Math.Floor(load * 0.75),
            _ => load,
        };

        /// <summary>Small businesses decide quickly; a corporate customer turns up every other day.</summary>
        public static int Leads(Dictionary<string, object> s, int count, int day) => Audience(s) switch
        {
            "small" => Math.Min(3, count + 1),
            "corporate" => day % 2 == 0 ? Math.Min(1, count) : 0,
            _ => count,
        };
    }
}
