using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CompanyEvents
    {
        public static readonly Dictionary<string, List<string>> Ids = new Dictionary<string, List<string>>
        {
            ["wave"] = new List<string> { "shielded", "intervene", "exposed" },
            ["traffic"] = new List<string> { "rent", "team", "expert" },
            ["audit"] = new List<string> { "pass", "prepare", "defer" },
            ["hardware"] = new List<string> { "buy", "skip" },
            ["rival"] = new List<string> { "loyalty", "hold" },
            ["energy"] = new List<string> { "pay", "save" },
            ["community"] = new List<string> { "speak", "focus" },
        };

        // Hooks for unmigrated resilience_ops.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, bool> ResilienceEnrolled = _ => false;
        public static Action<Dictionary<string, object>, bool> ResilienceProcessDay = (_, _) => { };
        public static Func<Dictionary<string, object>, int, bool> ResilienceShieldActive = (_, _) => false;
        public static Func<Dictionary<string, object>, double, bool> ResilienceNetworkActive = (_, _) => false;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> EventsBook(Dictionary<string, object> s)
        {
            if (!s.ContainsKey("company_events") || s["company_events"] is not Dictionary<string, object> d)
            {
                d = new Dictionary<string, object>();
                s["company_events"] = d;
            }
            return d;
        }

        public static bool Pending(Dictionary<string, object> s)
        {
            return !s.GetDict("company_events").GetDict("pending").IsEmpty();
        }

        public static List<string> Eligible(Dictionary<string, object> s)
        {
            var kinds = new List<string> { "hardware", "energy", "community" };
            if (s.GetBool("product", false))
            {
                kinds.Add("audit");
                if (s.GetInt("load", 0) > 0 && !s.GetDict("subscribers").GetList("active").IsEmpty())
                {
                    kinds.Add("traffic");
                    kinds.Add("rival");
                }
            }
            return kinds;
        }

        public static bool Due(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            int d = office.GetInt("day", 1);
            int phase = s.GetInt("phase", 0);
            bool validPhase = phase == 0 || phase == 1 || phase == 2 || phase == 3 || phase == 8;
            return validPhase && !office.ContainsKey("night") && d >= s.GetDict("company_events").GetInt("next", 2) && MathHelpers.PosMod(d - 1, 7) < 5 && !Pending(s);
        }

        public static Dictionary<string, object> TrafficWarning(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            if (s.GetInt("phase", 0) != 8 || !s.GetBool("product", false) || office.ContainsKey("night") || Pending(s))
                return new Dictionary<string, object>();
            int today = office.GetInt("day", s.GetInt("day", 1));
            int dueDay = Math.Max(today, s.GetDict("company_events").GetInt("next", 2));
            while (MathHelpers.PosMod(dueDay - 1, 7) >= 5) dueDay += 1;
            if (dueDay - today > 1 || dueDay < 2) return new Dictionary<string, object>();

            var history = s.GetDict("company_events").GetList("history");
            for (int i = Math.Max(0, history.Count - 2); i < history.Count; i++)
            {
                if (history[i] is Dictionary<string, object> h)
                {
                    string kind = h.GetString("kind", "");
                    if (kind == "traffic" || kind == "wave") return new Dictionary<string, object>();
                }
            }
            return new Dictionary<string, object>
            {
                ["day"] = dueDay,
                ["minute"] = 660,
                ["today"] = dueDay == today,
            };
        }

        public static bool Trigger(Dictionary<string, object> s)
        {
            if (!Due(s)) return false;
            var office = s.GetDict("office");
            var events = EventsBook(s);
            int d = office.GetInt("day", 1);
            var pool = Eligible(s);
            var hist = events.GetList("history");
            if (hist.Count > 0 && hist[hist.Count - 1] is Dictionary<string, object> lastH)
                pool.Remove(lastH.GetString("kind", ""));

            bool wave = false;
            if (ResilienceEnrolled(s) && s.GetInt("phase", 0) == 8 && s.GetBool("product", false))
            {
                wave = !TrafficWarning(s).IsEmpty();
                if (!wave) pool.Remove("traffic");
            }

            int index = MathHelpers.PosMod(d * 31 + s.GetInt("trust", 0) * 7 + s.GetInt("feature", 0) + s.GetInt("load", 0) * 17, pool.Count);
            events["pending"] = new Dictionary<string, object>
            {
                ["kind"] = wave ? "wave" : pool[index],
                ["day"] = d,
                ["resume"] = Math.Max(1, office.GetInt("speed", 1)),
            };
            if (wave) ResilienceProcessDay(s, true);
            office["speed"] = 0;

            int next = d;
            int steps = 2 + MathHelpers.PosMod(d + s.GetInt("trust", 0), 2);
            for (int i = 0; i < steps; i++)
            {
                next += 1;
                while (MathHelpers.PosMod(next - 1, 7) >= 5) next += 1;
            }
            events["next"] = next;
            return true;
        }

        public static List<Dictionary<string, object>> Choices(Dictionary<string, object> s)
        {
            if (!Pending(s)) return new List<Dictionary<string, object>>();
            string k = s.GetDict("company_events").GetDict("pending").GetString("kind", "");
            var outList = new List<Dictionary<string, object>>();
            if (k == "wave")
            {
                int day = s.GetInt("day", 1);
                string action = ResilienceShieldActive(s, day)
                    ? "shielded"
                    : (ResilienceNetworkActive(s, 660.0) ? "intervene" : "exposed");
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = action,
                    ["cash"] = 0,
                    ["enabled"] = true,
                    ["reason"] = "",
                });
                return outList;
            }

            if (!Ids.TryGetValue(k, out var ids)) return outList;
            int currentCash = s.GetInt("cash", 0);
            foreach (var id in ids)
            {
                int cash = 0;
                string reason = "";
                switch (id)
                {
                    case "rent": cash = -85; break;
                    case "expert":
                        if (!SimEmployees(s).Any(p => { var r = p.GetString("role", ""); return r == "systems" || r == "network"; }))
                            reason = "specialist";
                        break;
                    case "pass":
                        if (s.GetInt("backup", 0) < 1) continue;
                        cash = 180;
                        break;
                    case "prepare":
                        if (s.GetInt("backup", 0) >= 1) continue;
                        cash = -80;
                        break;
                    case "buy":
                        cash = -(int)Math.Round(StudioLayout.Price("monitor", 1) * 0.7);
                        break;
                    case "loyalty": cash = -60; break;
                    case "pay": cash = -45; break;
                    case "speak":
                        if (s.GetInt("time", 0) < 1) reason = "time";
                        break;
                }
                if (currentCash + cash < 0) reason = "cash";
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = id,
                    ["cash"] = cash,
                    ["enabled"] = reason == "",
                    ["reason"] = reason,
                });
            }
            return outList;
        }

        public static bool Resolve(Dictionary<string, object> s, string id)
        {
            if (!Pending(s)) return false;
            var events = EventsBook(s);
            var p = events.GetDict("pending");
            var office = s.GetDict("office");

            foreach (var opt in Choices(s))
            {
                if (opt.GetString("id", "") != id || !opt.GetBool("enabled", false)) continue;
                int cash = opt.GetInt("cash", 0);
                switch (id)
                {
                    case "exposed":
                        s["queue"] = s.GetInt("queue", 0) + 5;
                        s["trust"] = Math.Max(0, s.GetInt("trust", 0) - 3);
                        break;
                    case "shielded":
                    case "intervene":
                        break;
                    case "buy":
                    {
                        var studio = s.GetDict("studio");
                        var draft = StudioLayout.Draft(studio.IsEmpty() ? StudioLayout.Seed() : studio);
                        var op = new Dictionary<string, object>
                        {
                            ["op"] = "event_stock",
                            ["kind"] = "monitor",
                            ["tier"] = 1,
                            ["day"] = CompanyInventory.Day(s),
                        };
                        if (!StudioLayout.Apply(draft, op, s.GetInt("cash", 0))) return false;
                        s["studio"] = draft;
                        break;
                    }
                    case "rent":
                        s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 3);
                        break;
                    case "team":
                    {
                        s["queue"] = s.GetInt("queue", 0) + 3;
                        var people = SimEmployees(s);
                        var workers = office.GetDict("crew").GetList("workers");
                        for (int i = 0; i < workers.Count; i++)
                        {
                            if (workers[i] is not Dictionary<string, object> w) continue;
                            if (w.GetString("mode", "away") == "away") continue;
                            if (!w.ContainsKey("needs") || w["needs"] is not Dictionary<string, object> needs)
                            {
                                needs = CrewNeeds.Seed();
                                w["needs"] = needs;
                            }
                            string personality = i < people.Count ? people[i].GetString("trait", "") : "";
                            needs["stress"] = Math.Min(100.0, needs.GetDouble("stress", 20.0) + StaffTraits.Strain(personality, 6.0));
                        }
                        break;
                    }
                    case "expert":
                        s["queue"] = s.GetInt("queue", 0) + 1;
                        s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 2);
                        break;
                    case "pass":
                        s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 4);
                        break;
                    case "prepare":
                        s["backup"] = 1;
                        s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 2);
                        break;
                    case "defer":
                        s["trust"] = Math.Max(0, s.GetInt("trust", 0) - 3);
                        break;
                    case "loyalty":
                    case "hold":
                    {
                        var active = s.GetDict("subscribers").GetList("active");
                        foreach (var item in active)
                        {
                            if (item is not Dictionary<string, object> sub) continue;
                            int sat = MathHelpers.Clampi(sub.GetInt("satisfaction", 70) + (id == "loyalty" ? 6 : -5), 0, 100);
                            sub["satisfaction"] = sat;
                            if (sat >= 45 && sub.GetInt("risk_days", 0) > 0)
                            {
                                sub["risk_days"] = 0;
                                sub["reason"] = "";
                                sub["reasons"] = new List<object>();
                            }
                        }
                        if (id == "loyalty") s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 2);
                        break;
                    }
                    case "save":
                        events["power_day"] = p.GetInt("day", 1);
                        break;
                    case "speak":
                        s["time"] = s.GetInt("time", 0) - 1;
                        s["trust"] = Math.Min(100, s.GetInt("trust", 0) + 5);
                        break;
                }

                if (cash != 0)
                {
                    s["cash"] = s.GetInt("cash", 0) + cash;
                    string key = id == "buy" ? "equipment" : (cash > 0 ? "event_income" : "event_cost");
                    SimRecordCash(s, key, Math.Abs(cash));
                }

                var hist = events.GetList("history");
                if (!events.ContainsKey("history")) events["history"] = hist;
                hist.Add(new Dictionary<string, object>
                {
                    ["kind"] = p.GetString("kind", ""),
                    ["day"] = p.GetInt("day", 1),
                    ["choice"] = id,
                    ["cash"] = cash,
                });
                if (hist.Count > 12) hist.RemoveAt(0);
                office["speed"] = p.GetInt("resume", 1);
                events.Remove("pending");
                return true;
            }
            return false;
        }

        public static double SpeedFactor(Dictionary<string, object> s)
        {
            return s.GetDict("company_events").GetInt("power_day", -1) == s.GetDict("office").GetInt("day", 1) ? 0.94 : 1.0;
        }

        private static int HistoryCash(string choice)
        {
            return choice switch
            {
                "rent" => -85,
                "pass" => 180,
                "prepare" => -80,
                "buy" => -(int)Math.Round(StudioLayout.Price("monitor", 1) * 0.7),
                "loyalty" => -60,
                "pay" => -45,
                _ => 0,
            };
        }

        private static bool CanStoreWave(Dictionary<string, object> state)
        {
            return state.TryGetValue("subscribers", out var portfolio)
                && portfolio is Dictionary<string, object> pd
                && pd.TryGetValue("resilience", out var res)
                && res is Dictionary<string, object>;
        }

        public static bool ValidSave(Dictionary<string, object> book, Dictionary<string, object> state)
        {
            if (book == null || book.Count == 0) return true;
            foreach (var key in book.Keys)
            {
                if (key != "next" && key != "pending" && key != "history" && key != "power_day")
                    return false;
            }
            if (!CompanyInventory.IntOk(book.GetValueOrDefault("next"), 3, 1000010)) return false;
            int nextVal = book.GetInt("next");
            int prev = 0;

            var histObj = book.GetValueOrDefault("history", new List<object>());
            if (histObj is not List<object> hist || hist.Count > 12) return false;
            foreach (var hObj in hist)
            {
                if (hObj is not Dictionary<string, object> h || h.Count != 4) return false;
                string kind = h.GetString("kind", "");
                string choice = h.GetString("choice", "");
                if (!Ids.TryGetValue(kind, out var validChoices) || !validChoices.Contains(choice)) return false;
                if (!CompanyInventory.IntOk(h.GetValueOrDefault("day"), Math.Max(prev + 1, 2), nextVal - 1)) return false;
                if (!h.TryGetValue("cash", out var cashObj) || !(cashObj is int || cashObj is long || cashObj is double || cashObj is float)) return false;
                if (kind == "wave" && !CanStoreWave(state)) return false;
                if (Math.Abs(Convert.ToDouble(cashObj) - HistoryCash(choice)) > 1e-6) return false;
                int hDay = h.GetInt("day");
                if (MathHelpers.PosMod(hDay - 1, 7) >= 5) return false;
                prev = hDay;
            }

            if (book.ContainsKey("power_day") && !CompanyInventory.IntOk(book["power_day"], 2, nextVal - 1)) return false;

            if (book.ContainsKey("pending"))
            {
                if (book["pending"] is not Dictionary<string, object> p || p.Count != 3) return false;
                var o = state.GetDict("office");
                int phase = state.GetInt("phase", -1);
                if ((phase != 0 && phase != 1 && phase != 2 && phase != 3 && phase != 8) || o.ContainsKey("night")) return false;
                string kind = p.GetString("kind", "");
                if (!Ids.ContainsKey(kind)) return false;
                if (!CompanyInventory.IntOk(p.GetValueOrDefault("resume"), 1, 8)) return false;
                int resume = p.GetInt("resume");
                if (resume != 1 && resume != 2 && resume != 4 && resume != 8) return false;
                if (kind == "wave" && (phase != 8 || !CanStoreWave(state))) return false;
                if (!CompanyInventory.IntOk(p.GetValueOrDefault("day"), Math.Max(prev + 1, 2), nextVal - 1)) return false;
                if (p.GetInt("day") != o.GetInt("day", -1) || o.GetInt("speed", -1) != 0) return false;
            }
            return true;
        }
    }
}
