using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// The big launch: three decisions whose outcome depends on how well the company was prepared, never on luck.
    /// Everything is kept inside the waiting launch report, so an unfinished launch survives a save.
    /// </summary>
    public static class LaunchDay
    {
        public const string Key = "launch";
        public const int RentCost = 120;
        public const int TeamCost = 60;
        public static readonly string[] Moments = { "server", "bugs", "support" };

        private static readonly Dictionary<string, string[]> Choices = new Dictionary<string, string[]>
        {
            ["server"] = new[] { "rent", "queue", "hold" },
            ["bugs"] = new[] { "fix", "rollback", "announce" },
            ["support"] = new[] { "team", "founder", "auto" },
        };

        public readonly struct Effect
        {
            public readonly int Points, Cash, Trust, Queue;
            public Effect(int points, int cash = 0, int trust = 0, int queue = 0) { Points = points; Cash = cash; Trust = trust; Queue = queue; }
        }

        public static IReadOnlyList<string> Options(string moment) => Choices[moment];

        /// <summary>The very first product has its own small garage launch; every other version and product gets the big one.</summary>
        public static bool IsBig(Dictionary<string, object> report)
            => report != null && report.Count > 0 && !(report.GetString("product", "") == "booking" && report.GetString("version", "") == "v1.0");

        private static Dictionary<string, object> Live(Dictionary<string, object> s)
        {
            var book = s.GetDict("subscribers").GetDict("product_portfolio");
            var waiting = book.GetList("pending_ids");
            if (waiting.Count == 0) return null;
            var report = book.GetDict("reports").GetDict(waiting[0]?.ToString() ?? "");
            return IsBig(report) ? report : null;
        }

        // ---------------------------------------------------------------- preparation

        public static int OpenBugs(Dictionary<string, object> s, string product)
        {
            var history = s.GetDict("product_studio").GetList("history");
            for (var i = history.Count - 1; i >= 0; i--)
                if (history[i] is Dictionary<string, object> row && row.GetString("product", "") == product)
                    return row.GetDict("breakdown").GetInt("bugs_remaining", 0);
            return 0;
        }

        private static List<Dictionary<string, object>> Team(Dictionary<string, object> s) => new Shift(s).Employees().Where(p => p.Count > 0).ToList();
        public static bool HasDeveloper(Dictionary<string, object> s) => Team(s).Any(p => p.GetString("role", "") == "dev");
        public static bool HasTeam(Dictionary<string, object> s) => Team(s).Count > 0;
        public static int FreeSlots(Dictionary<string, object> s) => CloudDatacenter.PortfolioFree(s);
        public static double Temperature(Dictionary<string, object> s) => CloudDatacenter.PortfolioTemperature(s);

        private static bool Prepared(Dictionary<string, object> s, string moment, string product) => moment switch
        {
            "server" => FreeSlots(s) >= 2 && Temperature(s) < 34.0,
            "bugs" => HasDeveloper(s) && OpenBugs(s, product) == 0,
            _ => s.GetInt("queue", 0) <= 2,
        };

        /// <summary>Notes the preparation once. The launch is judged by it even if a decision changes the office meanwhile.</summary>
        public static bool Begin(Dictionary<string, object> s)
        {
            var report = Live(s);
            if (report == null) return false;
            if (report.ContainsKey(Key)) return true;
            var ready = new Dictionary<string, object>();
            foreach (var moment in Moments) ready[moment] = Prepared(s, moment, report.GetString("product", ""));
            report[Key] = new Dictionary<string, object>
            {
                ["base"] = report.GetInt("score", 0),
                ["ready"] = ready,
                ["picks"] = new Dictionary<string, object>(),
            };
            return true;
        }

        private static Dictionary<string, object> Record(Dictionary<string, object> s) => Live(s)?.GetDict(Key) ?? new Dictionary<string, object>();
        public static bool Ready(Dictionary<string, object> s, string moment) => Record(s).GetDict("ready").GetBool(moment, false);
        public static int Base(Dictionary<string, object> s) => Record(s).GetInt("base", 0);
        public static Dictionary<string, object> Pick(Dictionary<string, object> s, string moment) => Record(s).GetDict("picks").GetDict(moment);
        public static int Points(Dictionary<string, object> s) => Sum(Record(s));
        private static int Sum(Dictionary<string, object> record) => Moments.Sum(m => record.GetDict("picks").GetDict(m).GetInt("points", 0));

        /// <summary>The first question without an answer; empty when the launch is decided or has not begun.</summary>
        public static string Next(Dictionary<string, object> s)
        {
            var record = Record(s);
            return record.Count == 0 ? "" : Moments.FirstOrDefault(m => !record.GetDict("picks").ContainsKey(m)) ?? "";
        }

        // ---------------------------------------------------------------- decisions

        public static Effect Of(string option, bool ready) => option switch
        {
            "rent" => new Effect(4, cash: -RentCost),
            "queue" => new Effect(0, queue: 1),
            "hold" => ready ? new Effect(6) : new Effect(-8, trust: -2),
            "fix" => ready ? new Effect(6) : new Effect(-4, queue: 2),
            "rollback" => new Effect(0),
            "announce" => new Effect(3, queue: 1),
            "team" => new Effect(5, cash: -TeamCost),
            "founder" => ready ? new Effect(5) : new Effect(-3, queue: 1),
            _ => new Effect(0, queue: 1),
        };

        /// <summary>Why an option cannot be used: "cash", "backup", "team" or empty.</summary>
        public static string Blocked(Dictionary<string, object> s, string option)
        {
            if (s.GetInt("cash", 0) < -Of(option, true).Cash) return "cash";
            if (option == "rollback" && s.GetInt("backup", 0) < 1) return "backup";
            return option == "team" && !HasTeam(s) ? "team" : "";
        }

        /// <summary>What the team does when nobody decides: the cautious way, without spending money.</summary>
        public static string TeamChoice(Dictionary<string, object> s, string moment) => moment switch
        {
            "server" => "queue",
            "bugs" => Blocked(s, "rollback") == "" ? "rollback" : "announce",
            _ => "auto",
        };

        public static bool Decide(Dictionary<string, object> s, string option, bool byTeam = false)
        {
            var moment = Next(s);
            if (moment == "" || Array.IndexOf(Choices[moment], option) < 0 || Blocked(s, option) != "") return false;
            var report = Live(s);
            var record = report.GetDict(Key);
            var effect = Of(option, Ready(s, moment));
            if (effect.Cash < 0)
            {
                s["cash"] = s.GetInt("cash", 0) + effect.Cash;
                ProductPortfolio.SimRecordCash(s, "product", -effect.Cash);
            }
            s["trust"] = MathHelpers.Clampi(s.GetInt("trust", 0) + effect.Trust, 0, 100);
            s["queue"] = s.GetInt("queue", 0) + effect.Queue;
            record.GetDict("picks")[moment] = new Dictionary<string, object> { ["option"] = option, ["points"] = effect.Points, ["team"] = byTeam };
            if (Next(s) == "") Score(s, report, record);
            return true;
        }

        /// <summary>Preparation plus decisions. Crossing 80 points gives or takes back the same reward the preparation alone would have given.</summary>
        private static void Score(Dictionary<string, object> s, Dictionary<string, object> report, Dictionary<string, object> record)
        {
            var score = MathHelpers.Clampi(record.GetInt("base", 0) + Sum(record), 0, 100);
            var had = report.GetBool("bonus", false);
            var bonus = score >= 80;
            report["score"] = score;
            report["bonus"] = bonus;
            report["organic_due"] = bonus ? report.GetInt("day", 1) + 1 : 0;
            if (had != bonus) s["trust"] = MathHelpers.Clampi(s.GetInt("trust", 0) + (bonus ? 2 : -2), 0, 100);
        }

        // ---------------------------------------------------------------- saves

        /// <summary>Reports from before the big launch have no record and stay valid.</summary>
        public static bool Valid(Dictionary<string, object> report)
        {
            if (!report.TryGetValue(Key, out var raw)) return true;
            if (!IsBig(report) || raw is not Dictionary<string, object> d || d.Count != 3 || !Whole(d.GetValueOrDefault("base"), 0, 100)) return false;
            if (d.GetValueOrDefault("ready") is not Dictionary<string, object> ready || ready.Count != Moments.Length
                || d.GetValueOrDefault("picks") is not Dictionary<string, object> picks || picks.Count > Moments.Length) return false;
            for (var i = 0; i < Moments.Length; i++)
            {
                var moment = Moments[i];
                if (ready.GetValueOrDefault(moment) is not bool prepared) return false;
                if (picks.ContainsKey(moment) != i < picks.Count) return false;
                if (i >= picks.Count) continue;
                if (picks[moment] is not Dictionary<string, object> pick || pick.Count != 3 || pick.GetValueOrDefault("team") is not bool) return false;
                if (pick.GetValueOrDefault("option") is not string option || Array.IndexOf(Choices[moment], option) < 0) return false;
                if (!Whole(pick.GetValueOrDefault("points"), -100, 100) || pick.GetInt("points") != Of(option, prepared).Points) return false;
            }
            var expected = d.GetInt("base") + (picks.Count == Moments.Length ? Sum(d) : 0);
            return report.GetInt("score") == MathHelpers.Clampi(expected, 0, 100);
        }

        private static bool Whole(object raw, int low, int high)
        {
            if (raw is not (int or long or float or double)) return false;
            var n = Convert.ToDouble(raw);
            return n >= low && n <= high && Math.Floor(n) == n;
        }
    }
}
