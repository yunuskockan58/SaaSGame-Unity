using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Sim
{
    public class RivalDrama
    {
        public const int First = 3;
        public const int Interval = 5;
        public const int Days = 2;

        // Hooks for unmigrated tech_evolution.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, string, string> TechAdoptedGen = (_, _) => "gen1";
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };
        public static Func<Dictionary<string, object>, string, bool> SimResign = (_, _) => false;

        public static int Window(int day)
        {
            if (day < First) return 0;
            int offset = MathHelpers.PosMod(day - First, Interval);
            return offset < Days ? day - offset : 0;
        }

        public static string Rival(int start)
        {
            if (start == 0) return "";
            return MathHelpers.PosMod(start - First, 3 * Interval) == Interval ? "han" : "swift";
        }

        public static bool Live(Dictionary<string, object> s)
        {
            int day = s.GetInt("day", 1);
            var subs = s.GetDict("subscribers");
            return day >= 2
                && s.GetBool("product", false)
                && s.GetInt("phase", 0) == 8
                && !s.GetDict("office").ContainsKey("night")
                && subs.GetInt("opened_day", 0) == day
                && subs.GetInt("closed_day", 0) < day
                && (day < 5 || subs.GetBool("free_continue", false));
        }

        private static Dictionary<string, object> AtRiskWorker(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            if (office.IsEmpty()) return new Dictionary<string, object>();
            var workers = office.GetList("workers");
            var emps = SimEmployees(s);
            if (workers.Count == 0 || emps.Count == 0) return new Dictionary<string, object>();

            var best = new Dictionary<string, object>();
            double bestScore = -1.0;
            int count = Math.Min(workers.Count, emps.Count);
            for (int i = 0; i < count; i++)
            {
                if (workers[i] is not Dictionary<string, object> w) continue;
                var e = emps[i];
                if (e == null || e.Count == 0) continue;
                var needs = w.GetDict("needs");
                double stress = needs.GetDouble("stress", 22.0);
                double morale = needs.GetDouble("motivation", 65.0);
                if (stress >= 60.0 || morale <= 45.0)
                {
                    double score = stress + (65.0 - morale);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        string eid = e.GetString("id", "");
                        string role = e.GetString("role", "");
                        int wage = e.GetInt("wage", 80);
                        best = new Dictionary<string, object>
                        {
                            ["emp_id"] = eid,
                            ["emp_name"] = e.GetString("name", eid),
                            ["rival"] = (role == "systems" || role == "dev") ? "han" : "swift",
                            ["raise"] = Math.Max(20, (int)Math.Round(wage * 0.25)),
                        };
                    }
                }
            }
            return best;
        }

        public static void React(Dictionary<string, object> s)
        {
            if (!Live(s)) return;
            var book = s.GetDict("subscribers");
            var dates = book.GetDict("rival_drama");
            var lines = book.GetDict("product_portfolio").GetDict("lines");
            int d = s.GetInt("day", 1);
            int activeCount = book.GetList("active").Count;
            bool activeMovesOn = activeCount >= 3 || d >= 12;

            if (!dates.ContainsKey("price") && ((book.GetString("policy", "balanced") == "premium" && activeCount >= 3) || (activeMovesOn && d >= 4 && MathHelpers.PosMod(d, 6) == 2)))
                dates["price"] = d;
            if (!dates.ContainsKey("sla") && (s.GetInt("feature", 0) >= 6 || lines.ContainsKey("payshield") || lines.GetDict("logpulse").GetInt("feature", 0) >= 6))
                dates["sla"] = d;
            if (!dates.ContainsKey("feature") && activeMovesOn && d >= 3 && (MathHelpers.PosMod(d, 7) == 4 || (s.GetInt("feature", 0) < 6 && MathHelpers.PosMod(d, 5) == 0)))
                dates["feature"] = d;
            if (!dates.ContainsKey("poach") && d >= 3)
            {
                var cand = AtRiskWorker(s);
                if (!cand.IsEmpty())
                {
                    dates["poach"] = new Dictionary<string, object>
                    {
                        ["day"] = d,
                        ["emp_id"] = cand.GetString("emp_id", ""),
                        ["emp_name"] = cand.GetString("emp_name", ""),
                        ["rival"] = cand.GetString("rival", "swift"),
                        ["raise"] = cand.GetInt("raise", 20),
                        ["status"] = "pending",
                    };
                }
            }
            if (!dates.IsEmpty()) book["rival_drama"] = dates;
        }

        public static Dictionary<string, object> ResolvePoach(Dictionary<string, object> s, string decision)
        {
            if (!Live(s) || (decision != "raise" && decision != "decline"))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "unavailable" };

            var dates = s.GetDict("subscribers").GetDict("rival_drama");
            if (!dates.TryGetValue("poach", out var pObj) || pObj is not Dictionary<string, object> poach || poach.GetString("status", "") != "pending")
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "no_poach" };

            string eid = poach.GetString("emp_id", "");
            if (decision == "raise")
            {
                int cost = poach.GetInt("raise", 0) * 2;
                int cash = s.GetInt("cash", 0);
                if (cash < cost)
                    return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "cash", ["cost"] = cost };

                s["cash"] = cash - cost;
                SimRecordCash(s, "staff", cost);
                var emps = SimEmployees(s);
                var workers = s.GetDict("office").GetList("workers");
                int count = Math.Min(emps.Count, workers.Count);
                for (int i = 0; i < count; i++)
                {
                    if (emps[i].GetString("id", "") == eid
                        && workers[i] is Dictionary<string, object> w
                        && w.TryGetValue("needs", out var nObj) && nObj is Dictionary<string, object> n)
                    {
                        n["stress"] = Math.Max(0.0, n.GetDouble("stress", 22.0) - 15.0);
                        n["motivation"] = Math.Min(100.0, n.GetDouble("motivation", 65.0) + 15.0);
                        break;
                    }
                }
                poach["status"] = "retained";
                return new Dictionary<string, object>
                {
                    ["ok"] = true,
                    ["status"] = "retained",
                    ["cost"] = cost,
                    ["emp_name"] = poach.GetString("emp_name", ""),
                };
            }

            poach["status"] = "departed";
            SimResign(s, eid);
            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["status"] = "departed",
                ["emp_name"] = poach.GetString("emp_name", ""),
            };
        }

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && d == Math.Floor(d) && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && f == MathF.Floor(f) && f >= lo && f <= hi;
            return false;
        }

        public static bool Valid(object rawObj, int opened)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count == 0) return false;
            foreach (var kv in raw)
            {
                string key = kv.Key;
                if (key != "price" && key != "sla" && key != "feature" && key != "poach") return false;
                if (key == "poach")
                {
                    if (kv.Value is not Dictionary<string, object> p || p.Count != 6) return false;
                    if (!Whole(p.GetValueOrDefault("day"), 2, opened)) return false;
                    if (!p.TryGetValue("emp_id", out var eid) || eid is not string) return false;
                    if (!p.TryGetValue("emp_name", out var en) || en is not string) return false;
                    string rival = p.GetString("rival", "");
                    string status = p.GetString("status", "");
                    if ((rival != "swift" && rival != "han") || (status != "pending" && status != "retained" && status != "departed")) return false;
                    if (!Whole(p.GetValueOrDefault("raise"), 1, 1000)) return false;
                    continue;
                }
                if (!Whole(kv.Value, 2, opened)) return false;
            }
            return true;
        }

        private static int Remaining(Dictionary<string, object> dates, string key, int day)
        {
            if (!dates.ContainsKey(key)) return 0;
            return Math.Max(0, dates.GetInt(key, 0) + Days - day);
        }

        public static Dictionary<string, object> Pressure(Dictionary<string, object> s)
        {
            int d = s.GetInt("day", 1);
            var subs = s.GetDict("subscribers");
            var dates = Live(s) ? subs.GetDict("rival_drama") : new Dictionary<string, object>();
            int priceDays = Remaining(dates, "price", d);
            int slaDays = Remaining(dates, "sla", d);
            int featureDays = Remaining(dates, "feature", d);
            bool prot = s.GetInt("trust", 0) >= 80 && (s.GetInt("backup", 0) > 0 || ResilienceOps.FailoverActive(s, d) || ResilienceOps.ShieldActive(s, d));
            string policy = subs.GetString("policy", "balanced");
            int priceLoss = 0;
            if (priceDays > 0)
                priceLoss = policy == "premium" ? 5 : (policy == "balanced" ? 1 : 0);
            bool featureProtected = s.GetInt("feature", 0) >= 6
                || (s.TryGetValue("tech_evolution", out var teObj) && teObj is Dictionary<string, object> && TechAdoptedGen(s, "cloud") != "gen1");
            int featureLoss = (featureDays > 0 && !featureProtected) ? 2 : 0;
            var poach = dates.TryGetValue("poach", out var poObj) && poObj is Dictionary<string, object> pd
                ? pd.Duplicate(true)
                : new Dictionary<string, object>();

            return new Dictionary<string, object>
            {
                ["price_days"] = priceDays,
                ["sla_days"] = slaDays,
                ["feature_days"] = featureDays,
                ["price_loss"] = priceLoss,
                ["sla_loss"] = (slaDays > 0 && !prot) ? 3 : 0,
                ["feature_loss"] = featureLoss,
                ["poach"] = poach,
            };
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var outDict = Pressure(s);
            int day = s.GetInt("day", 1);
            int start = Live(s) ? Window(day) : 0;
            outDict["window"] = start;
            outDict["outage"] = Rival(start);
            outDict["days"] = start > 0 ? start + Days - day : 0;
            bool claimed = false;
            if (start > 0)
            {
                var days = s.GetDict("subscribers").GetDict("marketing").GetDict("days");
                for (int d = start; d <= day; d++)
                {
                    if (days.GetDict(d.ToString()).ContainsKey("opportunity"))
                        claimed = true;
                }
            }
            outDict["claimed"] = claimed;
            return outDict;
        }
    }
}
