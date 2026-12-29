using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class OperationsCycle
    {
        public static bool IsActive(Dictionary<string, object> p)
        {
            if (p == null || p.Count == 0) return false;
            var records = p.GetList("records");
            return records.Count == 2 && records[1] is Dictionary<string, object> r1 && r1.GetBool("stay", false);
        }

        public static Dictionary<string, object> CutoverQuote(Dictionary<string, object> p, int mode)
        {
            var cap = p.GetInt("cap", 0);
            if (!IsActive(p) || (mode != 0 && mode != 1 && mode != 2) || cap >= 5)
                return new Dictionary<string, object>();
            var profile = p.GetInt("profile", 0);
            var demandList = (List<int>)CustomerLifecycle.Customers[profile]["demand"];
            var peak = demandList[1];
            var over = Math.Max(0, peak - cap);
            var length = (new[] { 1 + 2 * over, 1 + Math.Min(over, 1), 1 })[mode];
            var terms = CustomerLifecycle.Offer(profile, p.GetBool("priority", false));
            return new Dictionary<string, object>
            {
                { "mode", mode },
                { "old", cap },
                { "target", 5 },
                { "work", (new[] { 1, 3, 4 })[mode] },
                { "price", (new[] { 45, 110, 165 })[mode] },
                { "outage", length },
                { "credit", length > terms.GetInt("limit", 0) ? terms.GetInt("credit", 0) : 0 }
            };
        }

        private static bool IsWhole(object v)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d;
        }

        public static bool MigrationValid(Dictionary<string, object> m, Dictionary<string, object> p, int phase)
        {
            if (phase <= 18) return m.Count == 0;
            if (m.Count == 0) return phase >= 20;
            if (!IsActive(p) || !m.TryGetValue("mode", out var modeObj) || !IsWhole(modeObj)) return false;
            var q = CutoverQuote(p, m.GetInt("mode", -1));
            if (q.Count == 0 || m.Count != q.Count + 2) return false;
            foreach (var kv in q)
            {
                if (!m.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value))
                    return false;
            }
            if (!m.TryGetValue("done", out var doneObj) || doneObj is not bool done) return false;
            if (!m.TryGetValue("left", out var leftObj) || !IsWhole(leftObj)) return false;
            var left = m.GetInt("left", -1);
            return phase == 19 ? (!done && left > 0 && left <= q.GetInt("work", 0)) : (done && left == 0);
        }

        public static Dictionary<string, object> WeekInitial(int kind, int cap, int carry, int q, bool sys, bool dev, int money)
        {
            return new Dictionary<string, object>
            {
                { "kind", kind }, { "cap", cap }, { "carry", carry }, { "initial_queue", q },
                { "systems", sys }, { "developer", dev }, { "initial_cash", money }, { "cash", money },
                { "day", 1 }, { "hours", carry }, { "queue", q + (kind == 0 ? 6 : 1) },
                { "enterprise", 0 }, { "release", 0 }, { "maintenance", 0 },
                { "sys_used", false }, { "dev_used", false },
                { "wages", 0 }, { "delivery_paid", 0 }, { "product_paid", 0 }, { "renewal_paid", 0 },
                { "release_early", false }, { "closed", false }, { "log", new List<object>() }
            };
        }

        public static bool WeekApply(Dictionary<string, object> w, int action)
        {
            if (w.GetBool("closed", false) || action < 0 || (action > 8 && (!w.ContainsKey("crew_v1") || action < 100)))
                return false;
            if (action == 8)
            {
                var legacy = (w.GetBool("systems", false) ? 105 : 0) + (w.GetBool("developer", false) ? 140 : 0);
                var wage = GuidedStaff.Wage(w, legacy);
                var enterprisePay = 0;
                var productPay = 0;
                var renewalPay = 0;
                var day = w.GetInt("day", 1);
                var kind = w.GetInt("kind", 0);
                if (day == 5)
                {
                    if (w.GetInt("enterprise", 0) >= 5) enterprisePay = kind == 0 ? 510 : 350;
                    var early = w.GetBool("release_early", false);
                    if (w.GetInt("release", 0) >= 5) productPay = kind == 0 ? 210 : (early ? 680 : 390);
                    if (w.GetInt("queue", 0) <= 2 && w.GetInt("maintenance", 0) >= 3)
                        renewalPay = Math.Min(w.GetInt("cap", 0), kind == 0 ? 5 : 2) * 150;
                }
                var receipts = enterprisePay + productPay + renewalPay;
                var due = wage + w.GetInt("salary_due", 0);
                var cash = w.GetInt("cash", 0);
                var paid = Math.Min(due, cash + receipts);
                if (paid < due && !w.ContainsKey("crew_v1")) return false;
                if (w.ContainsKey("crew_v1")) w["salary_due"] = due - paid;
                w["cash"] = cash + receipts - paid;
                w["wages"] = w.GetInt("wages", 0) + paid;
                if (day <= 2 && w.GetInt("release", 0) >= 5) w["release_early"] = true;
                if (day == 5)
                {
                    w["delivery_paid"] = enterprisePay;
                    w["product_paid"] = productPay;
                    w["renewal_paid"] = renewalPay;
                    w["closed"] = true;
                }
                else
                {
                    w["day"] = day + 1;
                    w["hours"] = 4;
                    w["queue"] = w.GetInt("queue", 0) + (kind == 0 ? 2 : 0);
                    w["sys_used"] = false;
                    w["dev_used"] = false;
                    GuidedStaff.Reset(w);
                }
                w.GetList("log").Add(action);
                return true;
            }
            var task = action % 4;
            var source = action / 4;
            var specialist = source >= 1;
            var hasCrew = w.ContainsKey("crew_v1");
            if (specialist && !hasCrew && (task == 0 || task == 3) && (!w.GetBool("systems", false) || w.GetBool("sys_used", false))) return false;
            if (specialist && !hasCrew && (task == 1 || task == 2) && (!w.GetBool("developer", false) || w.GetBool("dev_used", false))) return false;
            if (!specialist && w.GetInt("hours", 0) == 0) return false;
            if ((task == 0 && w.GetInt("queue", 0) == 0)
                || (task == 1 && w.GetInt("enterprise", 0) >= 5)
                || (task == 2 && w.GetInt("release", 0) >= 5)
                || (task == 3 && w.GetInt("maintenance", 0) >= 3)) return false;
            var effort = specialist ? 3 : 1;
            if (specialist && hasCrew)
            {
                effort = GuidedStaff.Spend(w, action >= 100 ? action : GuidedStaff.First(w, task), 3);
                if (effort < 0) return false;
            }
            else if (specialist)
            {
                if (task == 0 || task == 3) w["sys_used"] = true;
                else w["dev_used"] = true;
            }
            else
            {
                w["hours"] = w.GetInt("hours", 0) - 1;
            }
            switch (task)
            {
                case 0: w["queue"] = Math.Max(0, w.GetInt("queue", 0) - effort); break;
                case 1: w["enterprise"] = Math.Min(5, w.GetInt("enterprise", 0) + effort); break;
                case 2: w["release"] = Math.Min(5, w.GetInt("release", 0) + effort); break;
                case 3: w["maintenance"] = Math.Min(3, w.GetInt("maintenance", 0) + effort); break;
            }
            w.GetList("log").Add(action);
            return true;
        }

        public static bool WeekValid(
            Dictionary<string, object> w, int phase, int cash, int cap, bool sys, bool dev,
            List<object> members = null, int debt = 0)
        {
            if (phase < 21) return w.Count == 0;
            foreach (var field in new[] { "kind", "cap", "carry", "initial_queue", "initial_cash" })
            {
                if (!w.TryGetValue(field, out var fv) || !IsWhole(fv)) return false;
            }
            var kind = w.GetInt("kind", -1);
            var carry = w.GetInt("carry", -1);
            var initQ = w.GetInt("initial_queue", -1);
            var initCash = w.GetInt("initial_cash", -1);
            if ((kind != 0 && kind != 1) || w.GetInt("cap", -1) != cap || carry < 0 || carry > 8 || initQ < 0 || initQ > 6 || initCash < 0 || initCash > 1000000)
                return false;
            var maxLog = 45 + (members == null ? 0 : members.Count * 5);
            if (!w.TryGetValue("log", out var logObj) || logObj is not List<object> log || log.Count > maxLog) return false;
            var replay = WeekInitial(kind, cap, carry, initQ, sys, dev, initCash);
            if (members != null) GuidedStaff.Attach(replay, members, debt);
            foreach (var a in log)
            {
                if (!IsWhole(a) || !WeekApply(replay, Convert.ToInt32(a))) return false;
            }
            if (w.Count != replay.Count || replay.GetInt("cash", 0) != cash || replay.GetBool("closed", false) != (phase == 22))
                return false;
            foreach (var kv in replay)
            {
                if (!w.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key != "log" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            return true;
        }
    }
}
