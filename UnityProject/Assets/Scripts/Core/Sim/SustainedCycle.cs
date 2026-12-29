using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class SustainedCycle
    {
        public static Dictionary<string, object> Begin(int cash, bool active, int queue, int progress, int cap, bool sys, bool dev, int fee, int term, int credit)
        {
            return new Dictionary<string, object>
            {
                { "seed_cash", cash }, { "seed_active", active }, { "seed_queue", queue },
                { "seed_progress", progress }, { "cap", cap }, { "systems", sys }, { "developer", dev },
                { "fee", fee }, { "term", term }, { "credit", credit },
                { "cash", cash }, { "active", active }, { "queue", queue }, { "progress", progress },
                { "arrears", 0 }, { "period", 1 }, { "hours", 0 },
                { "sys_used", false }, { "dev_used", false },
                { "orders", 0 }, { "maintenance", 0 },
                { "results", new List<object>() }, { "log", new List<object>() }
            };
        }

        public static bool Apply(Dictionary<string, object> s, int action)
        {
            var period = s.GetInt("period", 1);
            var results = s.GetList("results");
            if (action == 9)
            {
                if ((period != 1 && period != 2) || results.Count != period - 1) return false;
                s["period"] = period + 1;
                s["hours"] = 4;
                s["sys_used"] = false;
                s["dev_used"] = false;
                GuidedStaff.Reset(s);
                s["orders"] = 0;
                s["maintenance"] = 0;
                var active = s.GetBool("active", false);
                s["queue"] = s.GetInt("queue", 0) + (active ? 3 : 0) + (period == 2 && s.GetInt("progress", 0) < 5 && active ? 1 : 0);
            }
            else if (action == 8)
            {
                if ((period != 2 && period != 3) || results.Count != period - 2) return false;
                var demand = period == 2 ? 4 : 5;
                var delay = 1 + Math.Max(0, demand - s.GetInt("cap", 0) - s.GetInt("maintenance", 0)) + s.GetInt("queue", 0);
                var before = s.GetBool("active", false);
                var recurring = before ? s.GetInt("fee", 0) : 0;
                var credit = (before && delay > s.GetInt("term", 0)) ? s.GetInt("credit", 0) : 0;
                var retained = before && delay <= s.GetInt("term", 0);
                var project = s.GetInt("orders", 0) >= 3 ? (period == 2 ? 410 : 520) : 0;
                var legacy = (s.GetBool("systems", false) ? 105 : 0) + (s.GetBool("developer", false) ? 140 : 0);
                var wage = 5 * GuidedStaff.Wage(s, legacy);
                var available = s.GetInt("cash", 0) + recurring + project - credit;
                var due = wage + s.GetInt("arrears", 0);
                var paid = Math.Min(available, due);
                s["arrears"] = due - paid;
                s["cash"] = available - paid;
                s["active"] = retained;
                results.Add(new Dictionary<string, object>
                {
                    { "period", period }, { "invoice", recurring }, { "credit", credit },
                    { "project", project }, { "paid", paid }, { "wage", wage },
                    { "arrears", s["arrears"] }, { "delay", delay }, { "retained", retained },
                    { "had_client", before }
                });
            }
            else
            {
                var hasCrew = s.ContainsKey("crew_v1");
                if (action < 0 || (action > 7 && (!hasCrew || action < 100)) || (period != 2 && period != 3) || results.Count != period - 2)
                    return false;
                var task = action % 4;
                var expert = action >= 4;
                if ((task == 0 && s.GetInt("queue", 0) == 0)
                    || (task == 1 && s.GetInt("orders", 0) >= 3)
                    || (task == 2 && s.GetInt("progress", 0) >= 5)
                    || (task == 3 && s.GetInt("maintenance", 0) >= 2)) return false;
                var amount = expert ? 2 : 1;
                if (expert && hasCrew)
                {
                    amount = GuidedStaff.Spend(s, action >= 100 ? action : GuidedStaff.First(s, task), 2);
                    if (amount < 0) return false;
                }
                else if (expert)
                {
                    if (task == 0 || task == 3)
                    {
                        if (!s.GetBool("systems", false) || s.GetBool("sys_used", false)) return false;
                        s["sys_used"] = true;
                    }
                    else
                    {
                        if (!s.GetBool("developer", false) || s.GetBool("dev_used", false)) return false;
                        s["dev_used"] = true;
                    }
                }
                else
                {
                    if (s.GetInt("hours", 0) <= 0) return false;
                    s["hours"] = s.GetInt("hours", 0) - 1;
                }
                switch (task)
                {
                    case 0: s["queue"] = Math.Max(0, s.GetInt("queue", 0) - 2 * amount); break;
                    case 1: s["orders"] = Math.Min(3, s.GetInt("orders", 0) + amount); break;
                    case 2: s["progress"] = Math.Min(5, s.GetInt("progress", 0) + amount); break;
                    case 3: s["maintenance"] = Math.Min(2, s.GetInt("maintenance", 0) + amount); break;
                }
            }
            s.GetList("log").Add(action);
            return true;
        }

        public static bool Valid(Dictionary<string, object> s, Dictionary<string, object> expected, int phase, int cash)
        {
            if (phase <= 22) return s.Count == 0;
            if (!s.TryGetValue("log", out var logObj) || logObj is not List<object> log) return false;
            var maxLog = 26 + (expected.TryGetValue("crew_v1", out var cv) && cv is List<object> cvl ? cvl.Count * 2 : 0);
            if (log.Count > maxLog) return false;
            foreach (var val in log)
            {
                if (val is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(val);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(expected, (int)d)) return false;
            }
            if (expected.Count != s.Count || expected.GetInt("cash", 0) != cash) return false;
            var p = expected.GetInt("period", 1);
            var expRows = expected.GetList("results");
            var completed = expRows.Count == p - 1;
            if ((phase == 23 && completed) || (phase == 24 && (!completed || p != 2)) || (phase == 25 && (!completed || p != 3)))
                return false;
            foreach (var kv in expected)
            {
                if (!s.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key != "results" && kv.Key != "log" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            if (!s.TryGetValue("results", out var resObj) || resObj is not List<object> rows || rows.Count != expRows.Count) return false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not Dictionary<string, object> rr || expRows[i] is not Dictionary<string, object> er || rr.Count != er.Count)
                    return false;
                foreach (var kv in er)
                {
                    if (!rr.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value)) return false;
                }
            }
            return true;
        }
    }
}
