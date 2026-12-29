using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class CompanyGoal
    {
        public static Dictionary<string, object> Seed(
            int cash, int debt, int queue, int cap, bool spare, bool inc, bool rota,
            int incFee, int rotaFee, string incId, bool proof, bool sys, bool dev)
        {
            return new Dictionary<string, object>
            {
                { "cash", cash }, { "debt", debt }, { "queue", queue }, { "cap", cap },
                { "spare", spare }, { "inc", inc }, { "rota", rota },
                { "inc_fee", incFee }, { "rota_fee", rotaFee }, { "inc_id", incId },
                { "proof", proof }, { "sys", sys }, { "dev", dev },
                { "mode", -1 }, { "period", 0 }, { "hours", 0 },
                { "maint", false }, { "sys_used", false }, { "side", false },
                { "streak", 0 }, { "misses", 0 }, { "status", 0 },
                { "records", new List<object>() }, { "log", new List<object>() }
            };
        }

        public static Dictionary<string, object> Forecast(Dictionary<string, object> c)
        {
            var premium = c.GetInt("mode", -1) == 1;
            var idx = Math.Min(2, Math.Max(0, c.GetInt("period", 0) - 1));
            var grossDemand = premium ? (new[] { 3, 4, 4 })[idx] : (new[] { 4, 5, 6 })[idx];
            var delay = 1 + Math.Max(0, grossDemand - c.GetInt("cap", 0) - (c.GetBool("maint", false) ? 1 : 0)) * 2
                + (int)Math.Floor(c.GetDouble("queue", 0.0) / 2.0);
            var legacy = (c.GetBool("sys", false) ? 105 : 0) + (c.GetBool("dev", false) ? 140 : 0);
            var wage = 5 * GuidedStaff.Wage(c, legacy);
            return new Dictionary<string, object>
            {
                { "demand", grossDemand },
                { "response", delay },
                { "wage", wage },
                { "upkeep", premium ? 80 : 35 }
            };
        }

        public static bool Apply(Dictionary<string, object> c, int a)
        {
            if (c.GetInt("status", 0) != 0) return false;
            var records = c.GetList("records");
            if (a == 0 || a == 1)
            {
                if (c.GetInt("mode", -1) >= 0) return false;
                if (a == 0 && (!c.GetBool("inc", false) || !c.GetBool("rota", false))) return false;
                if (a == 1 && !(c.GetBool("proof", false) && c.GetBool("spare", false) && c.GetBool("inc", false))) return false;
                c["mode"] = a;
                if (a == 1) c["rota"] = false;
            }
            else if (a == 2)
            {
                if (c.GetInt("mode", -1) < 0 || records.Count != c.GetInt("period", 0) || c.GetInt("period", 0) >= 3) return false;
                c["period"] = c.GetInt("period", 0) + 1;
                c["hours"] = 4;
                c["sys_used"] = false;
                GuidedStaff.Reset(c);
                c["maint"] = false;
                c["side"] = false;
                c["queue"] = c.GetInt("queue", 0) + (c.GetInt("mode", -1) == 1 ? 1 : 3);
            }
            else if (a == 3 || a == 4 || a == 5 || a == 6 || (c.ContainsKey("crew_v1") && a >= 100 && a % 4 == 0))
            {
                if (c.GetInt("period", 0) <= records.Count) return false;
                if (a == 3)
                {
                    if (c.GetInt("hours", 0) < 1 || c.GetInt("queue", 0) == 0) return false;
                    c["hours"] = c.GetInt("hours", 0) - 1;
                    c["queue"] = Math.Max(0, c.GetInt("queue", 0) - 2);
                }
                else if (a == 4 || a >= 100)
                {
                    if (c.GetInt("queue", 0) == 0) return false;
                    var output = 3;
                    if (c.ContainsKey("crew_v1"))
                    {
                        output = GuidedStaff.Spend(c, a >= 100 ? a : GuidedStaff.First(c, 0), 3);
                        if (output < 0) return false;
                    }
                    else
                    {
                        if (!c.GetBool("sys", false) || c.GetBool("sys_used", false)) return false;
                        c["sys_used"] = true;
                    }
                    c["queue"] = Math.Max(0, c.GetInt("queue", 0) - output);
                }
                else if (a == 5)
                {
                    if (c.GetInt("hours", 0) < 1 || c.GetBool("maint", false)) return false;
                    c["hours"] = c.GetInt("hours", 0) - 1;
                    c["maint"] = true;
                }
                else
                {
                    if (c.GetInt("hours", 0) < 2 || c.GetBool("side", false)) return false;
                    c["hours"] = c.GetInt("hours", 0) - 2;
                    c["side"] = true;
                }
            }
            else if (a == 7)
            {
                if (c.GetInt("period", 0) <= records.Count) return false;
                var q = Forecast(c);
                var premium = c.GetInt("mode", -1) == 1;
                var inc = c.GetBool("inc", false);
                var rota = c.GetBool("rota", false);
                var resp = q.GetInt("response", 0);
                var incBad = !inc || resp > 2 || (premium && !c.GetBool("maint", false));
                var rotaBad = !rota || resp > 3;
                var incGross = inc ? c.GetInt("inc_fee", 0) : 0;
                if (premium && !incBad) incGross += 365;
                var rotaGross = rota ? c.GetInt("rota_fee", 0) : 0;
                var credit = (incBad && inc ? 100 : 0) + (!premium && rotaBad && rota ? 75 : 0);
                var services = incGross + rotaGross - credit;
                var oneoff = c.GetBool("side", false) ? 180 : 0;
                var costs = q.GetInt("wage", 0) + q.GetInt("upkeep", 0);
                var due = costs + c.GetInt("debt", 0);
                var funds = c.GetInt("cash", 0) + services + oneoff;
                var paid = Math.Min(funds, due);
                c["cash"] = funds - paid;
                c["debt"] = due - paid;
                var holds = !incBad && (premium || !rotaBad);
                var passes = holds && services >= costs && c.GetInt("debt", 0) == 0;
                c["streak"] = passes ? c.GetInt("streak", 0) + 1 : 0;
                c["misses"] = holds ? 0 : c.GetInt("misses", 0) + 1;
                if (c.GetInt("misses", 0) >= 2)
                {
                    if (incBad) c["inc"] = false;
                    if (!premium && rotaBad) c["rota"] = false;
                }
                records.Add(new Dictionary<string, object>
                {
                    { "period", c.GetInt("period", 0) },
                    { "inc_id", c.GetString("inc_id", "") },
                    { "rota_id", "booking_rota_01" },
                    { "inc_gross", incGross },
                    { "rota_gross", rotaGross },
                    { "credit", credit },
                    { "oneoff", oneoff },
                    { "service", services },
                    { "costs", costs },
                    { "response", resp },
                    { "paid", paid },
                    { "debt", c.GetInt("debt", 0) },
                    { "cash", c.GetInt("cash", 0) },
                    { "holds", holds },
                    { "passes", passes }
                });
                if (c.GetInt("streak", 0) >= 2) c["status"] = 1;
                else if (c.GetInt("period", 0) == 3) c["status"] = 2;
            }
            else return false;
            c.GetList("log").Add(a);
            return true;
        }

        public static bool Valid(Dictionary<string, object> c, Dictionary<string, object> expected, int phase, int cash)
        {
            if (phase <= 40) return c.Count == 0;
            if (!c.TryGetValue("log", out var logObj) || logObj is not List<object> log) return false;
            var maxLog = 26 + 3 * (expected.TryGetValue("crew_v1", out var cv) && cv is List<object> cvl ? cvl.Count : 0);
            if (log.Count > maxLog) return false;
            foreach (var a in log)
            {
                if (a is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(a);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(expected, (int)d)) return false;
            }
            if (c.Count != expected.Count || expected.GetInt("cash", 0) != cash) return false;
            var expRec = expected.GetList("records");
            if (phase == 41 && (expected.GetInt("status", 0) != 0 || expected.GetInt("period", 0) <= expRec.Count)) return false;
            if (phase == 42 && (expected.GetInt("status", 0) != 0 || expected.GetInt("period", 0) != expRec.Count)) return false;
            if (phase == 43 && expected.GetInt("status", 0) == 0) return false;
            foreach (var kv in expected)
            {
                if (!c.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key != "records" && kv.Key != "log" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            if (!c.TryGetValue("records", out var recObj) || recObj is not List<object> cRec || cRec.Count != expRec.Count) return false;
            for (int i = 0; i < expRec.Count; i++)
            {
                if (cRec[i] is not Dictionary<string, object> cr || expRec[i] is not Dictionary<string, object> er || cr.Count != er.Count)
                    return false;
                foreach (var kv in er)
                {
                    if (!cr.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value))
                        return false;
                }
            }
            return true;
        }
    }
}
