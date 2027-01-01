using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class StartingScenarios
    {
        public static readonly List<string> Ids = new List<string> { "garage", "turnaround", "accelerator" };
        public const string Source = "Data/scenarios_catalog.json";

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>> SimEnsureLayoutScope = _ => { };
        public static Func<Dictionary<string, object>, string, int, bool> SimRecruit = (_, _, _) => false;
        public static Func<Dictionary<string, object>, Dictionary<string, object>, bool> SimStudioAction = (_, _) => false;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, int, int> SimOfferFee = (_, sel) => sel == 1 ? 720 : 480;

        private static Dictionary<string, object> _catalog = new Dictionary<string, object>();

        public static Dictionary<string, object> Entry(string id)
        {
            if (_catalog.Count == 0)
                _catalog = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
            return _catalog.GetDict(id).Duplicate(true);
        }

        public static string Identity(Dictionary<string, object> s)
        {
            return s.GetDict("scenario").GetString("id", "garage");
        }

        public static int Monthly(Dictionary<string, object> record)
        {
            return record.GetString("id", "") == "accelerator" ? Entry("accelerator").GetInt("monthly", 0) : 0;
        }

        public static bool Start(Dictionary<string, object> s, Dictionary<string, object> profile, string id)
        {
            if (!Ids.Contains(id) || profile == null || profile.IsEmpty()) return false;
            if (!s.GetDict("founder").IsEmpty() || !s.GetDict("scenario").IsEmpty()) return false;
            if (s.GetInt("phase", 0) != 0 || s.GetInt("day", 1) != 1) return false;

            var config = Entry(id);
            s["founder"] = profile.Duplicate(true);
            var studio = StudioLayout.Seed();
            studio["open_floor"] = true;
            s["studio"] = studio;
            s["cash"] = config.GetInt("cash", 0);
            if (id == "garage") return true;

            s["scenario"] = new Dictionary<string, object> { ["id"] = id };
            if (id == "turnaround")
            {
                s["selected"] = 0;
                s["invoice"] = SimOfferFee(s, 0);
                s["sales"] = 410;
                s["phase"] = 8;
                s["product"] = true;
                s["trust"] = config.GetInt("trust", 0);
                s["queue"] = config.GetInt("backlog", 0);
                int subsCount = config.GetInt("subscribers", 0);
                s["capacity"] = subsCount;
                s["load"] = subsCount;
                s["office"] = new Dictionary<string, object>();
                OfficeClock.Ensure(s);
                SimEnsureLayoutScope(s);
                SaasSubscribers.OpenDay(s);
                int sat = config.GetInt("satisfaction", 50);
                foreach (var cObj in s.GetDict("subscribers").GetList("active"))
                    if (cObj is Dictionary<string, object> customer) customer["satisfaction"] = sat;
                ProductPortfolio.InheritBooking(s);
                string role = config.GetString("role", "");
                if (!SimRecruit(s, role, config.GetInt("candidate", 0))) return false;
                string desk = $"i{s.GetDict("studio").GetInt("next", 1)}";
                if (!SimStudioAction(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = config.GetList("desk"), ["pc_tier"] = 0, ["rot"] = 0 })) return false;
                if (!SimStudioAction(s, new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = role })) return false;
                if (!SimStudioAction(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = config.GetList("rack"), ["rot"] = 1 })) return false;
                ModularRacks.StockOldCabinets(s);
                s["cash"] = config.GetInt("cash", 0);
                s["cash_days"] = new Dictionary<string, object> { ["today"] = new Dictionary<string, object>() };
                s["headline"] = "Kriz Devralma";
            }
            return true;
        }

        public static bool StartEmptyLot(Dictionary<string, object> s, Dictionary<string, object> profile)
        {
            if (!Start(s, profile, "garage")) return false;
            s.GetDict("studio")["empty_lot"] = true;
            return true;
        }

        public static bool Active(Dictionary<string, object> s)
        {
            var sc = s.GetDict("scenario");
            return !sc.IsEmpty() && !sc.ContainsKey("result");
        }

        public static bool Pending(Dictionary<string, object> s)
        {
            var sc = s.GetDict("scenario");
            return sc.ContainsKey("result") && !sc.GetBool("acknowledged", false);
        }

        public static bool Acknowledge(Dictionary<string, object> s)
        {
            if (!Pending(s)) return false;
            s.GetDict("scenario")["acknowledged"] = true;
            return true;
        }

        public static int Elapsed(string id, int days)
        {
            if (id != "turnaround") return days;
            return (int)Math.Floor(days / 7.0) * 5 + Math.Min(5, MathHelpers.PosMod(days, 7));
        }

        public static Dictionary<string, object> Metrics(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            var lines = subs.GetDict("product_portfolio").GetDict("lines");
            int total = subs.GetList("active").Count + subs.GetDict("managed").GetList("customers").Count;
            int version = s.GetInt("feature", 0);
            foreach (var lObj in lines.Values)
            {
                if (lObj is not Dictionary<string, object> line) continue;
                total += line.GetList("customers").Count;
                version = Math.Max(version, line.GetInt("feature", 0));
            }
            int debt = FinanceSummary.Health(s).GetInt("debt", 0);
            int staff = SimEmployees(s).Count(p => p != null && p.Count > 0);
            return new Dictionary<string, object>
            {
                ["trust"] = s.GetInt("trust", 0),
                ["cash"] = s.GetInt("cash", 0),
                ["debt"] = debt,
                ["staff"] = staff,
                ["subscribers"] = total,
                ["products"] = ((s.GetBool("product", false) && s.GetInt("phase", 0) >= 8) ? 1 : 0) + lines.Count,
                ["feature"] = version,
            };
        }

        public static bool Won(string id, Dictionary<string, object> m)
        {
            if (m.GetInt("trust", 0) < 80 || m.GetInt("debt", 0) != 0 || m.GetInt("cash", 0) <= 0) return false;
            if (id == "turnaround") return m.GetInt("subscribers", 0) >= 3;
            return id == "accelerator"
                && m.GetInt("staff", 0) >= 3
                && (m.GetInt("products", 0) >= 2 || (m.GetInt("feature", 0) >= 6 && m.GetInt("subscribers", 0) >= 5));
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            string id = Identity(s);
            int day = s.GetDict("office").GetInt("day", s.GetInt("day", 1));
            var result = s.GetDict("scenario").GetDict("result");
            int left = Math.Max(0, Entry(id).GetInt("days", 0) - Elapsed(id, day - 1));
            return new Dictionary<string, object>
            {
                ["id"] = id,
                ["day"] = day,
                ["left"] = left,
                ["metrics"] = Metrics(s),
                ["result"] = result.Duplicate(true),
            };
        }

        public static bool Evaluate(Dictionary<string, object> s, bool closing = false)
        {
            if (!Active(s)) return false;
            string id = Identity(s);
            int day = s.GetDict("office").GetInt("day", s.GetInt("day", 1));
            var m = Metrics(s);
            bool success = Won(id, m);
            if (!success && (!closing || Elapsed(id, day) < Entry(id).GetInt("days", 0))) return false;
            s.GetDict("scenario")["result"] = new Dictionary<string, object>
            {
                ["status"] = success ? "win" : "timeout",
                ["day"] = day,
                ["metrics"] = m,
            };
            return true;
        }

        public static bool Valid(object recordObj, Dictionary<string, object> state)
        {
            if (recordObj is not Dictionary<string, object> record) return false;
            string id = record.GetString("id", "");
            if (id != "turnaround" && id != "accelerator") return false;
            if (!state.ContainsKey("founder") || !state.ContainsKey("studio") || !state.ContainsKey("day")) return false;
            if (id == "turnaround" && (!state.GetBool("product", false) || !state.ContainsKey("subscribers") || !state.ContainsKey("roster"))) return false;
            bool hasResult = record.ContainsKey("result");
            bool hasAck = record.ContainsKey("acknowledged");
            if (record.Count != 1 + (hasResult ? 1 : 0) + (hasAck ? 1 : 0)) return false;

            var office = state.GetDict("office");
            var cal = state.GetDict("calendar");
            object current = office.ContainsKey("day") ? office["day"] : (cal.ContainsKey("last_day") ? cal["last_day"] : state["day"]);
            if (!Number(current)) return false;
            int today = Convert.ToInt32(current);
            if (today < 1 || today > 1000000) return false;
            int limit = Entry(id).GetInt("days", 0);
            if (!hasResult) return !hasAck && Elapsed(id, today - 1) < limit;
            if (hasAck && record["acknowledged"] is not bool ackVal) return false;
            if (hasAck && !(bool)record["acknowledged"]) return false;
            if (record["result"] is not Dictionary<string, object> r || r.Count != 3) return false;
            string status = r.GetString("status", "");
            if ((status != "win" && status != "timeout") || r.GetValueOrDefault("metrics") is not Dictionary<string, object> m) return false;
            if (!Number(r.GetValueOrDefault("day"))) return false;
            int rDay = Convert.ToInt32(r["day"]);
            if (rDay < 1 || rDay > today || Elapsed(id, rDay) > limit) return false;
            if (m.Count != 7) return false;
            foreach (var key in new[] { "trust", "cash", "debt", "staff", "subscribers", "products", "feature" })
                if (!Number(m.GetValueOrDefault(key))) return false;
            if (m.GetInt("trust", 0) > 100 || m.GetInt("products", 0) > ProductPortfolio.Ids.Count || m.GetInt("feature", 0) > 6) return false;
            if (status == "timeout" && Elapsed(id, rDay) < limit) return false;
            return (status == "win") == Won(id, m);
        }

        private static bool Number(object v)
        {
            if (v is int i) return i >= 0;
            if (v is long l) return l >= 0;
            if (v is double d) return double.IsFinite(d) && d >= 0 && d == Math.Floor(d);
            if (v is float f) return float.IsFinite(f) && f >= 0 && f == MathF.Floor(f);
            return false;
        }
    }
}
