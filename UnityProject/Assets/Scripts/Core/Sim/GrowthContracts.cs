using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class GrowthContracts
    {
        public const string CandidateId = "booking_rota_01";

        public static Dictionary<string, object> Begin(
            int cash, int debt, bool active, int cap, int q, int product,
            bool staff, bool developer, int amount, int limit, int credit, int profile)
        {
            return new Dictionary<string, object>
            {
                { "cash", cash }, { "debt", debt }, { "existing", active }, { "cap", cap },
                { "queue", q }, { "product", product }, { "staff", staff }, { "developer", developer },
                { "amount", amount }, { "limit", limit }, { "credit", credit }, { "profile", profile },
                { "prospect", 0 }, { "period", 0 }, { "log", new List<object>() },
                { "records", new List<object>() }, { "left", 0 }, { "used_staff", false }, { "setup", 0 }
            };
        }

        public static Dictionary<string, object> Forecast(Dictionary<string, object> g, int action)
        {
            var existingLoad = g.GetBool("existing", false) ? (g.GetInt("profile", 0) == 1 ? 3 : 2) : 0;
            var add = g.GetInt("prospect", 0) == 1 || action == 0;
            var load = existingLoad + (add ? 2 : 0);
            var queue = g.GetInt("queue", 0) + (g.GetBool("existing", false) ? 2 : 0) + (add ? 1 : 0);
            var excess = Math.Max(0, load - g.GetInt("cap", 0));
            var delay = 1 + excess * 2 + (int)Math.Floor(queue / 2.0);
            var oldCredit = (g.GetBool("existing", false) && delay > g.GetInt("limit", 0)) ? g.GetInt("credit", 0) : 0;
            var newCredit = (add && delay > 3) ? 75 : 0;
            var cost = (action == 0 && g.GetInt("prospect", 0) == 0) ? 55 : 0;
            return new Dictionary<string, object>
            {
                { "load", load },
                { "queue", queue },
                { "delay", delay },
                { "old_credit", oldCredit },
                { "new_credit", newCredit },
                { "cost", cost }
            };
        }

        public static bool Apply(Dictionary<string, object> g, int action)
        {
            var records = g.GetList("records");
            if (action == 0 || action == 1 || action == 2)
            {
                if (g.GetInt("period", 0) >= 2 || g.GetInt("period", 0) != records.Count) return false;
                if (action == 0 && (g.GetInt("prospect", 0) != 0 || g.GetInt("cash", 0) < 55)) return false;
                if (action == 2 && g.GetInt("prospect", 0) != 0) return false;
                var forecastNow = Forecast(g, action);
                var setup = forecastNow.GetInt("cost", 0);
                g["setup"] = setup;
                g["cash"] = g.GetInt("cash", 0) - setup;
                if (action == 0) g["prospect"] = 1;
                if (action == 2) g["prospect"] = 2;
                g["period"] = g.GetInt("period", 0) + 1;
                g["left"] = 2;
                g["used_staff"] = false;
                GuidedStaff.Reset(g);
                g["queue"] = forecastNow.GetInt("queue", 0);
            }
            else if (action == 3 || action == 4 || (g.ContainsKey("crew_v1") && action >= 100 && action % 4 == 0))
            {
                if (g.GetInt("period", 0) <= records.Count || g.GetInt("queue", 0) <= 0) return false;
                if (action == 3 && g.GetInt("left", 0) <= 0) return false;
                var output = action == 3 ? 2 : 3;
                if (action != 3 && g.ContainsKey("crew_v1"))
                {
                    output = GuidedStaff.Spend(g, action >= 100 ? action : GuidedStaff.First(g, 0), 3);
                    if (output < 0) return false;
                }
                else if (action == 4 && (!g.GetBool("staff", false) || g.GetBool("used_staff", false))) return false;
                if (action == 3) g["left"] = g.GetInt("left", 0) - 1;
                else if (!g.ContainsKey("crew_v1")) g["used_staff"] = true;
                g["queue"] = Math.Max(0, g.GetInt("queue", 0) - output);
            }
            else if (action == 5)
            {
                if (g.GetInt("period", 0) <= records.Count) return false;
                var load = (g.GetBool("existing", false) ? (g.GetInt("profile", 0) == 1 ? 3 : 2) : 0) + (g.GetInt("prospect", 0) == 1 ? 2 : 0);
                var delay = 1 + Math.Max(0, load - g.GetInt("cap", 0)) * 2 + (int)Math.Floor(g.GetDouble("queue", 0.0) / 2.0);
                var oldInvoice = g.GetBool("existing", false) ? g.GetInt("amount", 0) : 0;
                var newInvoice = g.GetInt("prospect", 0) == 1 ? 260 : 0;
                var oldCredit = (oldInvoice > 0 && delay > g.GetInt("limit", 0)) ? g.GetInt("credit", 0) : 0;
                var newCredit = (newInvoice > 0 && delay > 3) ? 75 : 0;
                var legacy = (g.GetBool("staff", false) ? 105 : 0) + (g.GetBool("developer", false) ? 140 : 0);
                var totalDue = g.GetInt("debt", 0) + 5 * GuidedStaff.Wage(g, legacy);
                var available = g.GetInt("cash", 0) + oldInvoice + newInvoice - oldCredit - newCredit;
                var paid = Math.Min(available, totalDue);
                g["debt"] = totalDue - paid;
                g["cash"] = available - paid;
                g["existing"] = oldInvoice > 0 && oldCredit == 0;
                if (newInvoice > 0 && newCredit > 0) g["prospect"] = 3;
                records.Add(new Dictionary<string, object>
                {
                    { "period", g.GetInt("period", 0) },
                    { "old_id", g.GetInt("profile", 0) == 0 ? "booking_studio_01" : "booking_clinic_01" },
                    { "new_id", CandidateId },
                    { "old_invoice", oldInvoice },
                    { "new_invoice", newInvoice },
                    { "old_credit", oldCredit },
                    { "new_credit", newCredit },
                    { "old_retained", g.GetBool("existing", false) },
                    { "new_retained", g.GetInt("prospect", 0) == 1 },
                    { "load", load },
                    { "delay", delay },
                    { "setup", g.GetInt("setup", 0) },
                    { "paid", paid },
                    { "debt", g.GetInt("debt", 0) },
                    { "cash", g.GetInt("cash", 0) }
                });
            }
            else return false;
            g.GetList("log").Add(action);
            return true;
        }

        public static bool Valid(Dictionary<string, object> g, Dictionary<string, object> expected, int phase, int cash)
        {
            if (phase <= 25) return g.Count == 0;
            if (!g.TryGetValue("log", out var logObj) || logObj is not List<object> log) return false;
            var maxLog = 12 + 2 * (expected.TryGetValue("crew_v1", out var cv) && cv is List<object> cvl ? cvl.Count : 0);
            if (log.Count > maxLog) return false;
            foreach (var a in log)
            {
                if (a is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(a);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(expected, (int)d)) return false;
            }
            var expRec = expected.GetList("records");
            var count = expRec.Count;
            if (phase == 26 && expected.GetInt("period", 0) != count) return false;
            if (phase == 27 && expected.GetInt("period", 0) != count + 1) return false;
            if (phase == 28 && (count != 1 || expected.GetInt("period", 0) != 1)) return false;
            if (phase == 29 && count != 2) return false;
            if (expected.Count != g.Count || expected.GetInt("cash", 0) != cash) return false;
            foreach (var kv in expected)
            {
                if (!g.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key != "log" && kv.Key != "records" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            if (!g.TryGetValue("records", out var recObj) || recObj is not List<object> gRec || gRec.Count != count) return false;
            for (int i = 0; i < count; i++)
            {
                if (gRec[i] is not Dictionary<string, object> gr || expRec[i] is not Dictionary<string, object> er || gr.Count != er.Count)
                    return false;
                foreach (var kv in er)
                {
                    if (!gr.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value))
                        return false;
                }
            }
            return true;
        }
    }
}
