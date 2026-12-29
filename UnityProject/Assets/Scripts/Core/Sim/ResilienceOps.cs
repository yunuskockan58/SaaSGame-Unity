using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class ResilienceOps
    {
        public const int Setup = 180;
        public const int Region = 55;
        public const int Shield = 40;
        public const int Optimized = 25;
        public const double DawnEnd = 570.0;
        public const double RegionMinute = 900.0;
        public static readonly List<string> Layers = new List<string> { "failover", "shield" };

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> Blank() => new Dictionary<string, object>
        {
            ["schema"] = 1,
            ["installed_day"] = 0,
            ["failover"] = false,
            ["shield"] = false,
            ["failover_change"] = 0,
            ["shield_change"] = 0,
            ["failover_paid"] = 0,
            ["shield_paid"] = 0,
            ["failover_lapsed"] = 0,
            ["shield_lapsed"] = 0,
            ["morale_day"] = 0,
            ["region_day"] = 0,
            ["region_remaining"] = 0,
        };

        private static Dictionary<string, object> Book(Dictionary<string, object> s) => s.GetDict("subscribers").GetDict("resilience");

        public static bool Enrolled(Dictionary<string, object> s) => s.GetDict("subscribers").ContainsKey("resilience");

        private static bool Live(Dictionary<string, object> s)
        {
            return s.GetBool("product", false)
                && s.GetInt("phase", 0) == 8
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);
        }

        private static int Civil(Dictionary<string, object> s) => s.GetDict("office").GetInt("day", s.GetInt("day", 1));

        private static bool Workday(Dictionary<string, object> s)
        {
            int d = Civil(s);
            return !CalendarLedger.IsWeekend(d) || CalendarLedger.Approved(s, d, "weekend");
        }

        public static bool NetworkActive(Dictionary<string, object> s, double atMinute = -1.0)
        {
            if (!Workday(s)) return false;
            int d = Civil(s);
            var studio = s.GetDict("studio");
            foreach (var p in SimEmployees(s))
            {
                if (p.GetString("role", "") != "network") continue;
                string pid = p.GetString("id", "");
                if (HybridDesk.ScheduledPerson(studio, pid))
                {
                    if (atMinute >= 0.0 && HybridDesk.StationFor(studio, pid, d, atMinute) == "") continue;
                    if (atMinute < 0.0 && HybridDesk.StationFor(studio, pid, d, 600.0) == "" && HybridDesk.StationFor(studio, pid, d, 900.0) == "") continue;
                }
                return true;
            }
            return false;
        }

        private static bool Opening(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            if (!Live(s) || office.ContainsKey("night") || !Workday(s)) return false;
            if (office.IsEmpty()) return s.GetInt("time", 8) == 8;
            double min = office.GetDouble("minute", 540.0);
            return min >= 540.0 && min <= DawnEnd + 0.00001;
        }

        private static int Daily(Dictionary<string, object> s, string kind)
        {
            return kind == "failover" ? Region : (NetworkActive(s) ? Optimized : Shield);
        }

        private static int Quote(Dictionary<string, object> s, string kind)
        {
            var b = Book(s);
            int setup = (kind == "failover" && b.GetInt("installed_day", 0) == 0) ? Setup : 0;
            return setup + (b.GetInt(kind + "_paid", 0) != s.GetInt("day", 1) ? Daily(s, kind) : 0);
        }

        private static string Reason(Dictionary<string, object> s, string kind)
        {
            if (!Live(s)) return "phase";
            if (s.GetDict("office").ContainsKey("night")) return "night";
            if (!Workday(s)) return "weekend";
            if (!Opening(s)) return "time";
            var b = Book(s);
            if (b.GetInt(kind + "_change", 0) == s.GetInt("day", 1)) return "used";
            if (!b.GetBool(kind, false) && s.GetInt("cash", 0) < Quote(s, kind)) return "cash";
            return "";
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var b = Book(s);
            int day = s.GetInt("day", 1);
            var outDict = new Dictionary<string, object>
            {
                ["available"] = s.GetBool("product", false) && s.GetInt("phase", 0) >= 8,
                ["enrolled"] = Enrolled(s),
                ["day"] = day,
                ["window"] = Opening(s),
                ["installed"] = b.GetInt("installed_day", 0) > 0,
                ["failover"] = b.GetBool("failover", false),
                ["shield"] = b.GetBool("shield", false),
                ["network"] = NetworkActive(s),
                ["setup"] = Setup,
                ["region_cost"] = Region,
                ["shield_cost"] = Daily(s, "shield"),
                ["warning"] = false,
                ["warning_day"] = 0,
            };
            foreach (var kind in Layers)
            {
                string reason = Reason(s, kind);
                outDict[kind + "_reason"] = reason;
                outDict["reason_" + kind] = reason;
                outDict["can_" + kind] = reason.Length == 0;
                outDict[kind + "_quote"] = b.GetBool(kind, false) ? 0 : Quote(s, kind);
                outDict[kind + "_lapsed"] = b.GetInt(kind + "_lapsed", 0) == day;
            }
            if (Live(s))
            {
                var w = CompanyEvents.TrafficWarning(s);
                if (!w.IsEmpty())
                {
                    outDict["warning"] = true;
                    outDict["warning_day"] = w.GetInt("day", 0);
                }
            }
            return outDict;
        }

        private static bool Pay(Dictionary<string, object> s, Dictionary<string, object> b, string kind)
        {
            int fee = Quote(s, kind);
            int cash = s.GetInt("cash", 0);
            if (cash < fee) return false;
            s["cash"] = cash - fee;
            if (fee > 0) SimRecordCash(s, kind == "failover" ? "region_cost" : "shield_cost", fee);
            int day = s.GetInt("day", 1);
            if (kind == "failover" && b.GetInt("installed_day", 0) == 0) b["installed_day"] = day;
            b[kind + "_paid"] = day;
            return true;
        }

        public static bool Toggle(Dictionary<string, object> s, string kind, bool on)
        {
            if (!Layers.Contains(kind) || Book(s).GetBool(kind, false) == on || Reason(s, kind).Length > 0)
                return false;
            if (!Enrolled(s))
            {
                if (!s.TryGetValue("subscribers", out var subObj) || subObj is not Dictionary<string, object> subs)
                {
                    subs = new Dictionary<string, object>();
                    s["subscribers"] = subs;
                }
                subs["resilience"] = Blank();
            }
            var b = Book(s);
            if (on && !Pay(s, b, kind)) return false;
            b[kind] = on;
            b[kind + "_change"] = s.GetInt("day", 1);
            return true;
        }

        public static void ProcessDay(Dictionary<string, object> s, bool force = false)
        {
            if (!Enrolled(s) || !Live(s) || s.GetDict("office").ContainsKey("night") || (!force && Opening(s)))
                return;
            var b = Book(s);
            int day = s.GetInt("day", 1);
            foreach (var kind in Layers)
            {
                if (!b.GetBool(kind, false) || b.GetInt(kind + "_paid", 0) == day) continue;
                if (!Workday(s))
                {
                    b[kind + "_paid"] = day;
                }
                else if (!Pay(s, b, kind))
                {
                    b[kind] = false;
                    b[kind + "_lapsed"] = day;
                }
            }
        }

        public static bool FailoverActive(Dictionary<string, object> s, int serviceDay)
        {
            var b = Book(s);
            return b.GetBool("failover", false) && b.GetInt("failover_paid", 0) == serviceDay;
        }

        public static bool ShieldActive(Dictionary<string, object> s, int serviceDay)
        {
            var b = Book(s);
            return b.GetBool("shield", false) && b.GetInt("shield_paid", 0) == serviceDay;
        }

        public static bool ProcessRegion(Dictionary<string, object> s, bool force = false)
        {
            var office = s.GetDict("office");
            int day = s.GetInt("day", 1);
            if (!Live(s) || !Enrolled(s) || office.ContainsKey("night") || !Workday(s) || MathHelpers.PosMod(day, 5) != 0)
                return false;
            if (!force && office.GetDouble("minute", 540.0) < RegionMinute) return false;
            var b = Book(s);
            if (b.GetInt("region_day", 0) == day) return false;
            ProcessDay(s, true);
            bool prot = FailoverActive(s, day);
            b["region_day"] = day;
            b["region_remaining"] = prot ? 2 : 0;
            s["queue"] = s.GetInt("queue", 0) + (prot ? 2 : 4);
            return true;
        }

        public static bool RegionFault(Dictionary<string, object> s, int day)
        {
            return day > 0 && Book(s).GetInt("region_day", 0) == day;
        }

        public static void TrackQueue(Dictionary<string, object> s, int before, int after)
        {
            if (after >= before || !RegionFault(s, s.GetInt("day", 1))) return;
            var b = Book(s);
            b["region_remaining"] = Math.Max(0, b.GetInt("region_remaining", 0) - (before - after));
        }

        public static int RegionSlaQueue(Dictionary<string, object> s, int serviceDay, int currentQueue)
        {
            if (!RegionFault(s, serviceDay) || !FailoverActive(s, serviceDay)) return currentQueue;
            return Math.Max(0, currentQueue - Book(s).GetInt("region_remaining", 0));
        }

        public static void RewardSla(Dictionary<string, object> s)
        {
            int day = s.GetInt("day", 1);
            if (!Enrolled(s) || !Workday(s) || !FailoverActive(s, day) || !NetworkActive(s)) return;
            var b = Book(s);
            if (b.GetInt("morale_day", 0) == day) return;
            b["morale_day"] = day;
            var subs = s.GetDict("subscribers");
            var m = subs.GetDict("managed");
            var plans = m.GetDict("sla");
            foreach (var rows in new[] { subs.GetList("active"), m.GetList("customers") })
            {
                foreach (var rObj in rows)
                {
                    if (rObj is not Dictionary<string, object> r) continue;
                    if (r.GetInt("joined_day", 0) >= day || !plans.GetBool(r.GetString("id", ""), false)) continue;
                    int sat = Math.Min(100, r.GetInt("satisfaction", 70) + 1);
                    r["satisfaction"] = sat;
                    if (r.ContainsKey("risk_days") && sat >= 45 && r.GetInt("risk_days", 0) > 0)
                    {
                        r["risk_days"] = 0;
                        r["reason"] = "";
                        r["reasons"] = new List<object>();
                    }
                }
            }
        }

        private static bool Whole(object v, int hi)
        {
            if (v is int i) return i >= 0 && i <= hi;
            if (v is long l) return l >= 0 && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= 0 && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= 0 && f <= hi;
            return false;
        }

        public static bool Valid(object bookObj, Dictionary<string, object> state)
        {
            if (bookObj is not Dictionary<string, object> book) return false;
            var template = Blank();
            if (book.Count != template.Count || !Whole(book.GetValueOrDefault("schema"), 1) || book.GetInt("schema", 0) != 1)
                return false;
            if (state.GetInt("phase", 0) < 8 || !state.GetBool("product", false)) return false;
            int d = state.GetInt("day", 0);
            foreach (var k in template.Keys)
            {
                if (k == "failover" || k == "shield")
                {
                    if (!book.TryGetValue(k, out var bv) || bv is not bool) return false;
                }
                else if (k != "schema" && !Whole(book.GetValueOrDefault(k), k == "region_remaining" ? 2 : d))
                {
                    return false;
                }
            }
            int installedDay = book.GetInt("installed_day", 0);
            int failoverPaid = book.GetInt("failover_paid", 0);
            if (installedDay == 0 && (book.GetBool("failover", false) || failoverPaid > 0)) return false;
            if (installedDay > failoverPaid) return false;
            if (Math.Max(book.GetInt("failover_change", 0), book.GetInt("shield_change", 0)) == 0) return false;
            foreach (var kind in Layers)
            {
                if (book.GetBool(kind, false) && book.GetInt(kind + "_paid", 0) <= 0) return false;
                if (book.GetInt(kind + "_lapsed", 0) > 0 && book.GetInt(kind + "_paid", 0) == 0) return false;
            }
            int regionDay = book.GetInt("region_day", 0);
            if (regionDay > 0 && MathHelpers.PosMod(regionDay, 5) != 0) return false;
            if (book.GetInt("region_remaining", 0) > 0 && (regionDay == 0 || installedDay == 0)) return false;
            if (book.GetInt("morale_day", 0) > failoverPaid) return false;
            return true;
        }
    }
}
