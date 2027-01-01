using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// After a bad launch the next good version wins customers back: trust and satisfaction return and part of the support line clears.
    /// The goal is read from the release history, so nothing extra is saved until it is reached. Missing it costs nothing.
    /// </summary>
    public static class Comeback
    {
        public const int Low = 55;
        public const int Target = 70;
        public const int Days = 10;
        public const int Trust = 3;
        public const int Satisfaction = 6;
        public const int Tickets = 4;

        public readonly struct Goal
        {
            public readonly string Product;
            public readonly int Score, DaysLeft;
            public Goal(string product, int score, int daysLeft) { Product = product; Score = score; DaysLeft = daysLeft; }
        }

        /// <summary>Bad launches of a product as (service day, score), oldest first: studio versions and finished big launches.</summary>
        private static IEnumerable<(int day, int score)> Bad(Dictionary<string, object> s, string product)
        {
            var list = s.GetDict("product_studio").GetList("history").OfType<Dictionary<string, object>>()
                .Where(r => r.GetString("product", "") == product).ToList();
            var book = s.GetDict("subscribers").GetDict("product_portfolio");
            var waiting = book.GetList("pending_ids").Select(k => k?.ToString()).ToList();
            list.AddRange(book.GetDict("reports").Where(kv => !waiting.Contains(kv.Key)).Select(kv => kv.Value).OfType<Dictionary<string, object>>()
                .Where(r => r.GetString("product", "") == product && LaunchDay.IsBig(r)));
            return list.Where(r => r.GetInt("score", 0) < Low).Select(r => (r.GetInt("day", 1), r.GetInt("score", 0))).OrderBy(r => r.Item1);
        }

        /// <summary>The open goal of a product, or null.</summary>
        public static Goal? Open(Dictionary<string, object> s, string product)
        {
            var bad = Bad(s, product).ToList();
            if (bad.Count == 0) return null;
            var (day, score) = bad[bad.Count - 1];
            var left = day + Days - s.GetInt("day", 1);
            if (left < 0) return null;
            var won = s.GetDict("product_studio").GetList("history").OfType<Dictionary<string, object>>()
                .Where(r => r.GetString("product", "") == product).ToList();
            var last = won.FindLastIndex(r => r.ContainsKey("recovered"));
            if (last >= 0 && won[last].GetInt("day", 0) >= day && !won.Skip(last + 1).Any(r => r.GetInt("score", 0) < Low)) return null;
            return new Goal(product, score, left);
        }

        /// <summary>The most urgent goal of the company, or null.</summary>
        public static Goal? Urgent(Dictionary<string, object> s)
            => ProductStudio.Products.Select(p => Open(s, p)).Where(g => g.HasValue).OrderBy(g => g.Value.DaysLeft).FirstOrDefault();

        /// <summary>Called with the open goal before the new version joins the history. Returns what goes into its record, or null.</summary>
        public static Dictionary<string, object> Settle(Dictionary<string, object> s, Goal? goal, int score)
        {
            if (!goal.HasValue || score < Target) return null;
            var tickets = Math.Min(Tickets, Math.Max(0, s.GetInt("queue", 0)));
            s["queue"] = s.GetInt("queue", 0) - tickets;
            s["trust"] = MathHelpers.Clampi(s.GetInt("trust", 0) + Trust, 0, 100);
            return new Dictionary<string, object> { ["score"] = goal.Value.Score, ["tickets"] = tickets };
        }

        /// <summary>A saved comeback needs a good score and, while the history still reaches back, the bad launch it answers.</summary>
        public static bool Valid(Dictionary<string, object> release, List<object> history, int index, bool whole, Dictionary<string, object> state)
        {
            if (!release.TryGetValue("recovered", out var raw)) return true;
            if (raw is not Dictionary<string, object> d || d.Count != 2 || release.GetInt("score", 0) < Target) return false;
            if (!Whole(d.GetValueOrDefault("score"), Low - 1) || !Whole(d.GetValueOrDefault("tickets"), Tickets)) return false;
            if (!whole) return true;
            var product = release.GetString("product", "");
            var rows = history.Take(index).Concat(state.GetDict("subscribers").GetDict("product_portfolio").GetDict("reports").Values);
            return rows.OfType<Dictionary<string, object>>().Any(r => r.GetString("product", "") == product && r.GetInt("score", 100) == d.GetInt("score")
                && r.GetInt("day", 0) <= release.GetInt("day", 0) && r.GetInt("day", 0) + Days >= release.GetInt("day", 0));
        }

        private static bool Whole(object raw, int high)
        {
            if (raw is not (int or long or float or double)) return false;
            var n = Convert.ToDouble(raw);
            return n >= 0 && n <= high && Math.Floor(n) == n;
        }
    }
}
