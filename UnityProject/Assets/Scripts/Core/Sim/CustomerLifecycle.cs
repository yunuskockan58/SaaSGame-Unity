using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class CustomerLifecycle
    {
        public static readonly List<Dictionary<string, object>> Customers = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object>
            {
                { "name", "Mahalle Stüdyosu" },
                { "fee", 210 },
                { "threshold", 4 },
                { "demand", new List<int> { 1, 3 } },
                { "sensitive", false }
            },
            new Dictionary<string, object>
            {
                { "name", "Merkez Klinik" },
                { "fee", 390 },
                { "threshold", 2 },
                { "demand", new List<int> { 2, 5 } },
                { "sensitive", true }
            }
        };

        public static Dictionary<string, object> Offer(int profile, bool priority)
        {
            var c = Customers[profile];
            return new Dictionary<string, object>
            {
                { "price", c.GetInt("fee", 0) + (priority ? 45 : 0) },
                { "limit", priority ? 2 : 5 },
                { "credit", priority ? 100 : 40 },
                { "name", c.GetString("name", "") }
            };
        }

        public static Dictionary<string, object> Preview(int profile, bool priority, int period, int cap, int queue, bool reserve)
        {
            var c = Customers[profile];
            var terms = Offer(profile, priority);
            var demandList = (List<int>)c["demand"];
            var demand = demandList[period];
            var overflow = Math.Max(0, demand - cap - (reserve ? 2 : 0));
            var delay = 1 + overflow * 2 + Math.Max(0, Math.Min(queue, 6) - (priority ? 2 : 0) - (reserve ? 2 : 0));
            var credit = delay > terms.GetInt("limit", 0) ? terms.GetInt("credit", 0) : 0;
            var stay = delay <= c.GetInt("threshold", 0) && (!c.GetBool("sensitive", false) || priority);
            var cost = (priority ? 65 : 0) + (reserve ? 95 : 0);
            var price = terms.GetInt("price", 0);
            return new Dictionary<string, object>
            {
                { "event", period + 1 },
                { "demand", demand },
                { "delay", delay },
                { "credit", credit },
                { "stay", stay },
                { "cost", cost },
                { "gross", price },
                { "net", price - cost - credit },
                { "reserve", reserve }
            };
        }

        private static bool IsWhole(object v)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d;
        }

        public static bool Valid(Dictionary<string, object> p, int phase)
        {
            if (phase < 15) return p.Count == 0;
            if (phase == 15) return p.Count == 0;
            if (p.Count != 5) return false;
            foreach (var k in new[] { "profile", "cap", "queue" })
            {
                if (!p.TryGetValue(k, out var val) || !IsWhole(val)) return false;
            }
            if (!p.TryGetValue("priority", out var prioObj) || prioObj is not bool priority) return false;
            if (!p.TryGetValue("records", out var recObj) || recObj is not List<object> rows) return false;
            var profile = p.GetInt("profile", -1);
            var cap = p.GetInt("cap", -1);
            var queue = p.GetInt("queue", -1);
            if ((profile != 0 && profile != 1) || cap < 1 || cap > 5 || queue < 0 || queue > 6) return false;
            if (phase == 16 && rows.Count > 1) return false;
            if (phase == 17 && rows.Count != 1 && rows.Count != 2) return false;
            if (rows.Count == 1 && (rows[0] is not Dictionary<string, object> r0 || r0.GetBool("stay", false) != (phase == 16)))
                return false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not Dictionary<string, object> row || !row.TryGetValue("reserve", out var resObj) || resObj is not bool reserve)
                    return false;
                var expected = Preview(profile, priority, i, cap, queue, reserve);
                if (row.Count != expected.Count) return false;
                foreach (var kv in expected)
                {
                    if (!row.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value))
                        return false;
                }
            }
            if (rows.Count == 2 && !((Dictionary<string, object>)rows[0]).GetBool("stay", false)) return false;
            return true;
        }
    }
}
