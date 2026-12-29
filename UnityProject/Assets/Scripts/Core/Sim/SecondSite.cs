using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class SecondSite
    {
        public const string ClientId = "booking_rota_01";

        public static Dictionary<string, object> Begin(int cash, int debt, int queue, int horizon)
        {
            return new Dictionary<string, object>
            {
                { "cash", cash }, { "debt", debt }, { "queue", queue }, { "days", horizon },
                { "hours", 2 }, { "room", 0 }, { "location", "primary" }, { "pending", false },
                { "owned_spend", 0 }, { "closed", false },
                { "bill", new Dictionary<string, object>() }, { "log", new List<object>() }
            };
        }

        public static Dictionary<string, object> Quote(Dictionary<string, object> x, bool owned)
        {
            var days = x.GetInt("days", 0);
            var running = (owned ? 28 : 95) * days;
            var capital = owned ? 625 : 0;
            return new Dictionary<string, object>
            {
                { "revenue", 130 * days },
                { "running", running },
                { "capital", capital },
                { "net", (130 - (owned ? 28 : 95)) * days - capital }
            };
        }

        public static bool Apply(Dictionary<string, object> x, int action)
        {
            if (x.GetBool("closed", false)) return false;
            switch (action)
            {
                case 0:
                    if (x.GetInt("room", 0) != 0 || x.GetInt("cash", 0) < 440 || x.GetString("location", "") != "primary") return false;
                    x["room"] = 1;
                    x["cash"] = x.GetInt("cash", 0) - 440;
                    x["owned_spend"] = x.GetInt("owned_spend", 0) + 440;
                    break;
                case 1:
                    if (x.GetInt("room", 0) != 1 || x.GetInt("cash", 0) < 120 || x.GetInt("hours", 0) <= 0) return false;
                    x["room"] = 2;
                    x["hours"] = x.GetInt("hours", 0) - 1;
                    x["cash"] = x.GetInt("cash", 0) - 120;
                    x["owned_spend"] = x.GetInt("owned_spend", 0) + 120;
                    break;
                case 2:
                    if (x.GetInt("room", 0) != 2 || x.GetBool("pending", false) || x.GetInt("cash", 0) < 65 || x.GetString("location", "") != "primary") return false;
                    x["pending"] = true;
                    break;
                case 3:
                    if (!x.GetBool("pending", false) || x.GetInt("hours", 0) <= 0 || x.GetString("location", "") != "primary") return false;
                    x["cash"] = x.GetInt("cash", 0) - 65;
                    x["owned_spend"] = x.GetInt("owned_spend", 0) + 65;
                    x["hours"] = x.GetInt("hours", 0) - 1;
                    x["location"] = "annex";
                    x["pending"] = false;
                    break;
                case 4:
                    if (x.GetString("location", "") != "primary" || x.GetBool("pending", false) || x.GetInt("cash", 0) < 95 * x.GetInt("days", 0)) return false;
                    x["location"] = "vendor";
                    break;
                case 5:
                {
                    var loc = x.GetString("location", "");
                    if ((loc != "annex" && loc != "vendor") || x.GetBool("pending", false)) return false;
                    var own = loc == "annex";
                    var q = Quote(x, own);
                    var running = q.GetInt("running", 0);
                    var revenue = q.GetInt("revenue", 0);
                    if (x.GetInt("cash", 0) < running) return false;
                    x["cash"] = x.GetInt("cash", 0) + revenue - running;
                    var bill = new Dictionary<string, object>
                    {
                        { "customer", ClientId },
                        { "event", "site-contract-1" },
                        { "site", loc },
                        { "days", x.GetInt("days", 0) },
                        { "receipt", revenue },
                        { "running", running },
                        { "invested", x.GetInt("owned_spend", 0) },
                        { "net", revenue - running - x.GetInt("owned_spend", 0) },
                        { "debt", x.GetInt("debt", 0) },
                        { "queue", x.GetInt("queue", 0) }
                    };
                    if (x.TryGetValue("crew_v1", out var cv) && cv is List<object> crew)
                    {
                        var due = x.GetInt("debt", 0);
                        var wage = 0;
                        var days = x.GetInt("days", 0);
                        foreach (var e in crew)
                            wage += e.GetInt("wage", 0) * days;
                        var paid = Math.Min(x.GetInt("cash", 0), due + wage);
                        x["cash"] = x.GetInt("cash", 0) - paid;
                        x["debt"] = due + wage - paid;
                        bill["wage"] = wage;
                        bill["paid"] = paid;
                        bill["debt"] = x.GetInt("debt", 0);
                    }
                    x["bill"] = bill;
                    if (!own) x["location"] = "primary";
                    x["closed"] = true;
                    break;
                }
                default:
                    return false;
            }
            x.GetList("log").Add(action);
            return true;
        }

        public static bool Valid(Dictionary<string, object> x, Dictionary<string, object> baseState, int phase, int cash)
        {
            if (phase <= 33) return x.Count == 0;
            if (!x.TryGetValue("log", out var logObj) || logObj is not List<object> log || log.Count > 5) return false;
            foreach (var a in log)
            {
                if (a is not (int or long or float or double)) return false;
                var d = Convert.ToDouble(a);
                if (!double.IsFinite(d) || Math.Floor(d) != d || !Apply(baseState, (int)d)) return false;
            }
            if (x.Count != baseState.Count || baseState.GetInt("cash", 0) != cash || baseState.GetBool("closed", false) != (phase == 35))
                return false;
            foreach (var kv in baseState)
            {
                if (!x.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Key == "crew_v1" || kv.Key == "crew_used" || kv.Key == "crew_fraction")
                {
                    if (!GuidedStaff.Equal(actual, kv.Value)) return false;
                }
                else if (kv.Key != "log" && kv.Key != "bill" && !GuidedStaff.Equal(actual, kv.Value))
                {
                    return false;
                }
            }
            if (!x.TryGetValue("bill", out var billObj) || billObj is not Dictionary<string, object> xb) return false;
            var bb = baseState.GetDict("bill");
            if (xb.Count != bb.Count) return false;
            foreach (var kv in bb)
            {
                if (!xb.TryGetValue(kv.Key, out var actual) || !GuidedStaff.Equal(actual, kv.Value)) return false;
            }
            return true;
        }
    }
}
