using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// Waiting before a release: bugs melt away and interested customers line up, while wages go on.
    /// Part of the line joins on release day, as far as the servers have room; the rest keeps waiting for the next version.
    /// </summary>
    public static class ReleasePlan
    {
        public const int MaxDays = 4;
        public const int MaxWaiting = 99;
        public const int MaxJoining = 4;
        private static readonly double[] BugsKept = { 1.0, 0.5, 0.2, 0.1, 0.0 };

        public static int BugsLeft(int bugs, int days) => (int)Math.Floor(bugs * BugsKept[days] + 1e-9);
        public static int CareBonus(int full, int days) => days == 1 ? full / 2 : full;

        /// <summary>New people in line per day, by reason. Reasons that add nothing are left out.</summary>
        public static List<(string reason, int people)> Interest(Dictionary<string, object> s)
        {
            var list = new List<(string, int)>
            {
                ("audience", (ProductIdentity.Read(s)?.GetString("audience", "") ?? "") switch { "small" => 3, "corporate" => 1, _ => 2 }),
            };
            if (s.GetInt("trust", 0) >= 80) list.Add(("trust", 1));
            var day = s.GetInt("day", 1);
            var ads = s.GetDict("subscribers").GetDict("marketing").GetDict("days");
            if (new[] { day, day - 1 }.Any(d => ads.GetDict(d.ToString()).GetString("channel", "none") != "none")) list.Add(("ads", 2));
            var today = s.GetDict("office").GetInt("day", day);
            var fair = s.GetDict("annual_fairs").GetList("decisions").OfType<Dictionary<string, object>>()
                .Where(f => f.GetInt("civil_day", 0) > today - 7)
                .Select(f => f.GetString("tier", "") switch { "booth" => 4, "visit" => 2, _ => 0 }).DefaultIfEmpty(0).Max();
            if (fair > 0) list.Add(("fair", fair));
            return list;
        }

        public static int Waiting(Dictionary<string, object> s, string product) => s.GetDict("product_studio").GetDict("waiting").GetInt(product, 0);

        /// <summary>How many of the line want to join after seeing the release.</summary>
        public static int Eager(int waiting, int score)
            => Math.Min(MaxJoining, score >= 80 ? (waiting + 1) / 2 : score >= 55 ? (waiting + 3) / 4 : 0);

        /// <summary>Those without room stay; of the others, half lose interest.</summary>
        public static int Stay(int waiting, int eager, int joined) => eager - joined + (waiting - eager) / 2;

        public static int Room(Dictionary<string, object> s, string product)
            => CloudDatacenter.PortfolioFree(s) / (product == "booking" ? 1 : Math.Max(1, ProductPortfolio.Catalog().GetDict(product).GetInt("cpu", 1)));

        /// <summary>Nobody releases on a weekend.</summary>
        public static bool Open(Dictionary<string, object> s, int days)
            => days >= 0 && days <= MaxDays && (days == 0 || !CalendarLedger.IsWeekend(s.GetDict("office").GetInt("day", s.GetInt("day", 1)) + days));
    }
}
