using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class RivalRenewal
    {
        public static Dictionary<string, object> Begin(
            int cash, int debt, int archive, bool spare, int capacity, int queue,
            string incumbent, bool staff, bool dev)
        {
            return new Dictionary<string, object>
            {
                { "cash", cash }, { "debt", debt }, { "archive", archive },
                { "spare", spare }, { "capacity", capacity }, { "queue", queue },
                { "incumbent", incumbent }, { "staff", staff }, { "dev", dev },
                { "buyer", -1 }, { "mode", -1 },
                { "report", new Dictionary<string, object>() },
                { "bill", new Dictionary<string, object>() },
                { "log", new List<object>() }
            };
        }

        public static Dictionary<string, object> Forecast(Dictionary<string, object> r, int mode)
        {
            var s = mode == 1;
            var archive = r.GetInt("archive", 0);
            var lost = (new[] { 3, 1, 0 })[archive];
            return new Dictionary<string, object>
            {
                { "price", s ? 315 : 215 },
                { "response", 1 + (int)Math.Floor(r.GetDouble("queue", 0.0) / 2.0) },
                { "downtime", s ? 1 : 4 },
                { "restore", archive == 2 ? 1 : 2 },
                { "lost", lost },
                { "fee", s ? 80 : 0 },
                { "qualified", s ? (r.GetInt("capacity", 0) >= 5 && r.GetBool("spare", false) && r.GetInt("queue", 0) <= 2) : true }
            };
        }

        public static bool Apply(Dictionary<string, object> r, int a)
        {
            if (a == 0 || a == 1)
            {
                if (r.GetInt("buyer", -1) >= 0) return false;
                r["buyer"] = a;
            }
            else if (a == 2 || a == 3)
            {
                if (r.GetInt("buyer", -1) < 0 || r.GetInt("mode", -1) >= 0) return false;
                var q = Forecast(r, a - 2);
                var fee = q.GetInt("fee", 0);
                if (!q.GetBool("qualified", false) || r.GetInt("cash", 0) < fee) return false;
                r["mode"] = a - 2;
                r["cash"] = r.GetInt("cash", 0) - fee;
            }
            else if (a == 4)
            {
                if (r.GetInt("mode", -1) < 0 || r.GetDict("report").Count > 0) return false;
                r["report"] = Forecast(r, r.GetInt("mode", 0));
            }
            else if (a == 5)
            {
                var report = r.GetDict("report");
                if (report.Count == 0 || r.GetDict("bill").Count > 0) return false;
                var price = report.GetInt("price", 0);
                var buyer = r.GetInt("buyer", 0);
                var wins = buyer == 0
                    ? (price <= 240 && report.GetInt("downtime", 0) <= 4)
                    : (r.GetInt("mode", 0) == 1 && report.GetInt("response", 0) <= 2 && report.GetInt("downtime", 0) <= 1);
                if (!wins) price = 0;
                var legacy = (r.GetBool("staff", false) ? 105 : 0) + (r.GetBool("dev", false) ? 140 : 0);
                var wage = 5 * GuidedStaff.Wage(r, legacy);
                var due = wage + r.GetInt("debt", 0);
                var funds = r.GetInt("cash", 0) + price;
                var paid = Math.Min(funds, due);
                r["cash"] = funds - paid;
                r["debt"] = due - paid;
                r["bill"] = new Dictionary<string, object>
                {
                    { "event", "renewal-rival-1" },
                    { "client", buyer == 0 ? "booking_rota_01" : r.GetString("incumbent", "") },
                    { "won", wins },
                    { "invoice", price },
                    { "wage", wage },
                    { "paid", paid },
                    { "debt", r.GetInt("debt", 0) },
                    { "price_rival", buyer == 0 ? 240 : 300 },
                    { "response_rival", buyer == 0 ? 4 : 3 }
                };
            }
            else return false;
            r.GetList("log").Add(a);
            return true;
        }

        public static bool Same(Dictionary<string, object> x, Dictionary<string, object> y)
        {
            if (x.Count != y.Count) return false;
            foreach (var kv in y)
            {
                if (!x.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Value is Dictionary<string, object> yd)
                {
                    if (actual is not Dictionary<string, object> xd || !Same(xd, yd)) return false;
                }
                else if (kv.Key != "log" && !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            return true;
        }

        public static bool Valid(Dictionary<string, object> x, Dictionary<string, object> expected, int phase, int cash)
        {
            if (phase <= 36) return x.Count == 0;
            if (!x.TryGetValue("log", out var logObj) || logObj is not List<object> log || log.Count > 4) return false;
            foreach (var a in log)
            {
                if (a is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(a);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(expected, (int)d)) return false;
            }
            if (expected.GetInt("cash", 0) != cash) return false;
            if (phase == 37 && (expected.GetInt("buyer", -1) < 0 || expected.GetInt("mode", -1) >= 0)) return false;
            if (phase == 38 && (expected.GetInt("mode", -1) < 0 || expected.GetDict("bill").Count > 0)) return false;
            if (phase == 39 && expected.GetDict("bill").Count == 0) return false;
            return Same(x, expected);
        }
    }
}
