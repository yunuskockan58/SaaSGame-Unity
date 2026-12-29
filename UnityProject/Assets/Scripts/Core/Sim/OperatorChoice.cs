using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class OperatorChoice
    {
        public static Dictionary<string, object> Begin(
            int cash, int debt, int queue, int cap, int oldPrice, int oldLimit, int oldCredit,
            string oldId, bool sys, bool dev, int stress)
        {
            return new Dictionary<string, object>
            {
                { "stress", stress }, { "cash", cash }, { "debt", debt },
                { "queue", queue + (stress == 0 ? 8 : 0) },
                { "compute", cap }, { "link", stress == 0 ? cap : Math.Min(cap, 4) },
                { "old_price", oldPrice }, { "old_limit", oldLimit }, { "old_credit", oldCredit },
                { "old_id", oldId }, { "sys", sys }, { "dev", dev },
                { "hours", 2 }, { "sys_used", false }, { "hire", false }, { "hire_hours", 0 },
                { "link_bought", false }, { "link_live", false }, { "investment", 0 },
                { "closed", false }, { "bill", new Dictionary<string, object>() }, { "log", new List<object>() }
            };
        }

        public static Dictionary<string, object> Forecast(Dictionary<string, object> x)
        {
            var capacity = Math.Min(x.GetInt("link", 0), x.GetInt("compute", 0));
            var legacy = (x.GetBool("sys", false) ? 105 : 0) + (x.GetBool("dev", false) ? 140 : 0);
            return new Dictionary<string, object>
            {
                { "capacity", capacity },
                { "delay", 1 + Math.Max(0, 5 - capacity) * 2 + (int)Math.Floor(x.GetDouble("queue", 0.0) / 2.0) },
                { "wages", 5 * GuidedStaff.Wage(x, legacy) + (x.GetBool("hire", false) ? 120 : 0) },
                { "link_cost", x.GetBool("link_live", false) ? 30 : 0 }
            };
        }

        public static bool Apply(Dictionary<string, object> x, int action)
        {
            if (x.GetBool("closed", false)) return false;
            var branch = (x.ContainsKey("crew_v1") && action >= 100 && action % 4 == 0) ? 1 : action;
            switch (branch)
            {
                case 0:
                    if (x.GetInt("hours", 0) <= 0 || x.GetInt("queue", 0) <= 0) return false;
                    x["hours"] = x.GetInt("hours", 0) - 1;
                    x["queue"] = Math.Max(0, x.GetInt("queue", 0) - 2);
                    break;
                case 1:
                {
                    if (x.GetInt("queue", 0) <= 0) return false;
                    var output = 3;
                    if (x.ContainsKey("crew_v1"))
                    {
                        output = GuidedStaff.Spend(x, action >= 100 ? action : GuidedStaff.First(x, 0), 3);
                        if (output < 0) return false;
                    }
                    else
                    {
                        if (!x.GetBool("sys", false) || x.GetBool("sys_used", false)) return false;
                        x["sys_used"] = true;
                    }
                    x["queue"] = Math.Max(0, x.GetInt("queue", 0) - output);
                    break;
                }
                case 2:
                    if (x.GetBool("hire", false) || x.GetInt("cash", 0) < 125) return false;
                    x["hire"] = true;
                    x["hire_hours"] = 2;
                    x["cash"] = x.GetInt("cash", 0) - 125;
                    x["investment"] = x.GetInt("investment", 0) + 125;
                    break;
                case 3:
                    if (!x.GetBool("hire", false) || x.GetInt("hire_hours", 0) <= 0 || x.GetInt("queue", 0) <= 0) return false;
                    x["hire_hours"] = x.GetInt("hire_hours", 0) - 1;
                    x["queue"] = Math.Max(0, x.GetInt("queue", 0) - 3);
                    break;
                case 4:
                    if (x.GetBool("link_bought", false) || x.GetInt("cash", 0) < 165) return false;
                    x["link_bought"] = true;
                    x["cash"] = x.GetInt("cash", 0) - 165;
                    x["investment"] = x.GetInt("investment", 0) + 165;
                    break;
                case 5:
                    if (!x.GetBool("link_bought", false) || x.GetBool("link_live", false) || x.GetInt("hours", 0) <= 0) return false;
                    x["hours"] = x.GetInt("hours", 0) - 1;
                    x["link_live"] = true;
                    x["link"] = x.GetInt("link", 0) + 2;
                    break;
                case 6:
                {
                    var plan = Forecast(x);
                    var late = plan.GetInt("delay", 0);
                    var oldCredit = late > x.GetInt("old_limit", 0) ? x.GetInt("old_credit", 0) : 0;
                    var newCredit = late > 3 ? 75 : 0;
                    var oldPrice = x.GetInt("old_price", 0);
                    var receipts = oldPrice + 260 - oldCredit - newCredit;
                    var wages = plan.GetInt("wages", 0);
                    var linkCost = plan.GetInt("link_cost", 0);
                    var due = x.GetInt("debt", 0) + wages + linkCost;
                    var cash = x.GetInt("cash", 0);
                    var paid = Math.Min(cash + receipts, due);
                    x["cash"] = cash + receipts - paid;
                    x["debt"] = due - paid;
                    x["closed"] = true;
                    x["bill"] = new Dictionary<string, object>
                    {
                        { "id", "operations-post-growth-1" },
                        { "old_id", x.GetString("old_id", "") },
                        { "new_id", "booking_rota_01" },
                        { "old_invoice", oldPrice },
                        { "new_invoice", 260 },
                        { "old_credit", oldCredit },
                        { "new_credit", newCredit },
                        { "old_retained", oldCredit == 0 },
                        { "new_retained", newCredit == 0 },
                        { "delay", late },
                        { "wages", wages },
                        { "link_cost", linkCost },
                        { "paid", paid },
                        { "debt", x.GetInt("debt", 0) }
                    };
                    break;
                }
                default:
                    return false;
            }
            x.GetList("log").Add(action);
            return true;
        }

        public static bool Valid(Dictionary<string, object> x, Dictionary<string, object> expected, int phase, int cash)
        {
            if (phase <= 30) return x.Count == 0;
            if (!x.TryGetValue("log", out var logObj) || logObj is not List<object> log) return false;
            var maxLog = 11 + (expected.TryGetValue("crew_v1", out var cv) && cv is List<object> cvl ? cvl.Count : 0);
            if (log.Count > maxLog) return false;
            foreach (var a in log)
            {
                if (a is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(a);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(expected, (int)d)) return false;
            }
            if (x.Count != expected.Count || expected.GetInt("cash", 0) != cash || expected.GetBool("closed", false) != (phase == 32))
                return false;
            foreach (var kv in expected)
            {
                if (!x.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key != "log" && kv.Key != "bill" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            if (!x.TryGetValue("bill", out var billObj) || billObj is not Dictionary<string, object> xb) return false;
            var eb = expected.GetDict("bill");
            if (xb.Count != eb.Count) return false;
            foreach (var kv in eb)
            {
                if (!xb.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            return true;
        }
    }
}
