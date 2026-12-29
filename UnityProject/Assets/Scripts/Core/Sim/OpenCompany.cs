using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class OpenCompany
    {
        private static Dictionary<string, object> _cfg;
        public static Dictionary<string, object> Cfg
        {
            get
            {
                if (_cfg == null) _cfg = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/open_company_catalog.json"));
                return _cfg;
            }
        }

        public const string Rota = "booking_rota_01";
        public const string Prospect = "continuation_prospect_01";
        public const int MaxActions = 96000;

        // Hook for unmigrated team_shift.gd (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, int, int> TeamShiftSettleReceipt = (_, _) => 0;

        public static bool Eligible(int phase, Dictionary<string, object> g)
        {
            return phase == 43 && g.GetInt("status", 0) == 1;
        }

        public static Dictionary<string, object> Begin(Dictionary<string, object> g, Dictionary<string, object> site, bool sys, bool dev, List<object> origin = null)
        {
            origin ??= new List<object> { 0, 0 };
            var ids = new Dictionary<string, object>();
            string incId = g.GetString("inc_id", "");
            if (g.GetBool("inc", false))
                ids[incId] = new Dictionary<string, object> { ["fee"] = g.GetInt("inc_fee", 0), ["covered"] = false, ["misses"] = 0, ["active"] = true };
            if (g.GetBool("rota", false) && !ids.ContainsKey(Rota))
                ids[Rota] = new Dictionary<string, object> { ["fee"] = g.GetInt("rota_fee", 0), ["covered"] = false, ["misses"] = 0, ["active"] = true };
            bool imported = Convert.ToInt32(origin[0]) > 0;
            return new Dictionary<string, object>
            {
                ["period"] = 0,
                ["elapsed"] = 0,
                ["project"] = new Dictionary<string, object>(),
                ["clients"] = ids,
                ["incumbent"] = incId,
                ["annex"] = site.GetInt("room", 0) == 2 && site.GetString("location", "") == "annex",
                ["transferred"] = imported,
                ["imported"] = imported,
                ["origin"] = origin,
                ["sys"] = sys,
                ["dev"] = dev,
                ["earned"] = 0,
                ["spent"] = 0,
                ["hybrid_hours"] = 0,
                ["received"] = 0,
                ["completed"] = 0,
                ["debt"] = 0,
                ["last"] = new Dictionary<string, object>(),
                ["log"] = new List<object>(),
            };
        }

        public static int Delta(Dictionary<string, object> s) => s.GetInt("earned", 0) - s.GetInt("spent", 0);

        public static void CarryStaff(Dictionary<string, object> s, List<Dictionary<string, object>> employees, Dictionary<string, object> hires)
        {
            for (int i = 2; i < employees.Count; i++)
            {
                var person = employees[i];
                if (person == null || person.Count == 0) continue;
                if (hires.GetInt(person.GetString("id", ""), 0) == 43) continue;
                string role = person.GetString("role", "");
                int contract = role == "systems" ? Cfg.GetInt("systems", 0) : Cfg.GetInt("developer", 0);
                if (role == "support" || role == "network" || role == "sales")
                    contract = (int)Math.Ceiling(person.GetInt("wage", 0) / 2.0);
                s["extra_wages"] = s.GetInt("extra_wages", 0) + contract;
            }
        }

        public static int Overhead(Dictionary<string, object> s)
        {
            return Cfg.GetInt("office", 0)
                + (s.GetBool("sys", false) ? Cfg.GetInt("systems", 0) : 0)
                + (s.GetBool("dev", false) ? Cfg.GetInt("developer", 0) : 0)
                + s.GetInt("extra_wages", 0);
        }

        public static bool Tick(string a)
        {
            return a == "work" || a == "idle" || a == "hybrid_work" || a == "hybrid_idle" || a.StartsWith("support|");
        }

        public static void AdvanceEmployees(Dictionary<string, object> s, List<Dictionary<string, object>> members, Dictionary<string, object> studio, Dictionary<string, object> busy, Action<string> worked = null)
        {
            var desks = new Dictionary<string, double>();
            var ids = new Dictionary<string, string>();
            var items = studio.GetDict("items");
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> d) continue;
                if (d.ContainsKey("worker") && d.GetString("kind", "") == "desk" && !StudioLayout.Computer(studio, kv.Key).IsEmpty())
                {
                    string w = d.GetString("worker", "");
                    desks[w] = StudioLayout.Speed(studio, kv.Key);
                    ids[w] = kv.Key;
                }
            }
            var ordered = members.Where(m => m != null && m.Count > 0).OrderBy(m => m.GetString("id", ""), StringComparer.Ordinal).ToList();
            var duties = s.GetDict("duties");
            var project = s.GetDict("project");
            var clients = s.GetDict("clients");
            bool transferred = s.GetBool("transferred", false);

            foreach (var person in ordered)
            {
                string id = person.GetString("id", "");
                string role = person.GetString("role", "");
                s["wage_eighths"] = s.GetInt("wage_eighths", 0) + person.GetInt("wage", 0);
                if (role == "sales" || !desks.ContainsKey(id) || busy.ContainsKey(id) || busy.ContainsKey(id == "dev" ? "developer" : id))
                    continue;
                string job = duties.GetString(id, role == "dev" ? "project" : "support");
                int units = (int)Math.Round(100.0 * person.GetDouble("rate", 1.0) * desks[id] * (((job == "project") == (role == "dev")) ? 1.0 : 0.2));
                if (job == "project" && !project.IsEmpty() && project.GetInt("left", 0) > 0)
                {
                    worked?.Invoke(ids[id]);
                    int points = project.GetInt("staff_points", 0) + units;
                    project["left"] = Math.Max(0, project.GetInt("left", 0) - points / 100);
                    project["staff_points"] = points % 100;
                }
                else if (job == "support" && !transferred)
                {
                    foreach (var cObj in clients.Values)
                    {
                        if (cObj is not Dictionary<string, object> client) continue;
                        if (!client.GetBool("active", false) || client.GetBool("covered", false)) continue;
                        worked?.Invoke(ids[id]);
                        int pts = client.GetInt("staff_points", 0) + units;
                        client["staff_points"] = pts;
                        if (pts >= 100) client["covered"] = true;
                        break;
                    }
                }
            }
        }

        public static Dictionary<string, object> Offer(Dictionary<string, object> s)
        {
            var projects = Cfg.GetList("projects");
            if (projects.Count == 0) return new Dictionary<string, object>();
            return projects[MathHelpers.PosMod(s.GetInt("period", 0), projects.Count)] as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        public static Dictionary<string, object> ViewSite(Dictionary<string, object> s, Dictionary<string, object> original)
        {
            if (!s.GetBool("annex", false)) return original;
            var outDict = original.Duplicate(false);
            outDict["room"] = 2;
            outDict["location"] = "annex";
            return outDict;
        }

        public static Dictionary<string, object> ViewGoal(Dictionary<string, object> s, Dictionary<string, object> g)
        {
            if (s.IsEmpty() || s.GetBool("imported", false)) return g;
            var outDict = g.Duplicate(false);
            var clients = s.GetDict("clients");
            string incId = g.GetString("inc_id", "");
            outDict["inc"] = g.GetBool("inc", false) && clients.GetDict(incId).GetBool("active", false);
            outDict["rota"] = g.GetBool("rota", false) && clients.GetDict(Rota).GetBool("active", false);
            if (!outDict.GetBool("inc", false) && clients.GetDict(Prospect).GetBool("active", false))
            {
                outDict["inc"] = true;
                outDict["inc_id"] = Prospect;
                outDict["inc_fee"] = clients.GetDict(Prospect).GetInt("fee", 0);
            }
            return outDict;
        }

        public static string Reason(Dictionary<string, object> s, string a, int cash)
        {
            if (s.IsEmpty()) return "open_locked";
            if (s.GetList("log").Count >= MaxActions) return "open_window";
            if (a.StartsWith("duty|"))
            {
                var t = a.Split('|');
                if (t.Length != 3 || !Hiring.ValidId(t[1])) return "unknown";
                string roleBase = t[1].Split('_')[0];
                if (roleBase == "sales" && t[2] != "standby") return "unknown";
                return (t[2] == "support" || t[2] == "project" || t[2] == "standby") ? "" : "unknown";
            }
            if (a.StartsWith("hr|"))
            {
                var p = a.Split('|');
                if (p.Length != 3 || (p[1] != "promote" && p[1] != "dismiss") || !Hiring.ValidId(p[2])) return "unknown";
                return s.GetInt("elapsed", 0) == 0 ? "" : "boundary";
            }
            if (a.StartsWith("hire_person|"))
            {
                var parts = a.Split('|');
                if (parts.Length != 3 || !Hiring.ValidId(parts[1]) || !int.TryParse(parts[2], out _)) return "unknown";
                string rk = parts[1].Split('_')[0];
                return cash >= Hiring.Fees.GetValueOrDefault(rk, 0) ? "" : "cash";
            }
            if (a == "extra_systems" || a == "extra_dev")
            {
                bool has = a == "extra_systems" ? s.GetBool("sys", false) : s.GetBool("dev", false);
                if (!has) return "unknown";
                string rk = a.Substring("extra_".Length);
                return cash >= Hiring.Fees.GetValueOrDefault(rk, 0) ? "" : "cash";
            }
            if (a == "hire_systems" || a == "hire_dev")
            {
                bool has = a == "hire_systems" ? s.GetBool("sys", false) : s.GetBool("dev", false);
                if (has) return "owned";
                string rk = a.Substring("hire_".Length);
                return cash >= Hiring.Fees.GetValueOrDefault(rk, 0) ? "" : "cash";
            }
            if (a.StartsWith("studio|"))
            {
                var parts = a.Split('|');
                if (parts.Length != 3 || !int.TryParse(parts[1], out int p1) || !int.TryParse(parts[2], out int p2) || p1 < 0 || p2 == 0 || Math.Abs(p2) > 100000)
                    return "unknown";
                return cash >= p2 ? "" : "cash";
            }
            var project = s.GetDict("project");
            int elapsed = s.GetInt("elapsed", 0);
            int hours = Cfg.GetInt("hours", 4);
            if (a == "annex")
            {
                if (s.GetBool("annex", false)) return "owned";
                if (s.GetInt("completed", 0) < 1) return "proof";
                if (!project.IsEmpty() || elapsed != 0) return "boundary";
                return cash >= Cfg.GetInt("annex", 0) ? "" : "cash";
            }
            if (a == "onboard")
            {
                if (s.GetBool("transferred", false) || s.GetDict("clients").ContainsKey(Prospect) || s.GetInt("completed", 0) < 2 || s.GetDict("clients").GetDict(s.GetString("incumbent", "")).GetBool("active", false))
                    return "prospect_needed";
                if (elapsed != 0 || !project.IsEmpty()) return "boundary";
                return cash >= Cfg.GetInt("prospect_cost", 0) ? "" : "cash";
            }
            if (a == "handoff")
            {
                if (!s.GetBool("annex", false)) return "room_needed";
                if (s.GetBool("transferred", false)) return "owned";
                if (!project.IsEmpty() || elapsed != 0) return "boundary";
                return cash >= Cfg.GetInt("handoff", 0) ? "" : "cash";
            }
            if (a == "cancel") return project.IsEmpty() ? "project_needed" : "";
            if (a == "accept" || a == "accept_small")
            {
                if (!project.IsEmpty()) return "busy";
                if (elapsed != 0) return "boundary";
                if (s.GetInt("debt", 0) > 0 && a == "accept") return "arrears";
                return (a == "accept_small" || cash >= Offer(s).GetInt("cost", 0)) ? "" : "cash";
            }
            if (a == "work" || a == "hybrid_work")
                return (!project.IsEmpty() && project.GetInt("left", 0) > 0 && elapsed < hours) ? "" : "project_needed";
            if (a == "close") return elapsed == hours ? "" : "idle";
            if (a == "idle" || a == "hybrid_idle") return elapsed < hours ? "" : "boundary";
            if (a.StartsWith("support|"))
            {
                string id = a.Substring("support|".Length);
                var c = s.GetDict("clients").GetDict(id);
                if (s.GetBool("transferred", false) || !c.GetBool("active", false) || c.GetBool("covered", false))
                    return "support_closed";
                return elapsed < hours ? "" : "boundary";
            }
            return "unknown";
        }

        public static bool Apply(Dictionary<string, object> s, string a, int cash, int tier = 0, int index = 0, List<Dictionary<string, object>> members = null, Dictionary<string, object> studio = null, bool personal = false, Dictionary<string, object> busy = null, Action<string> worked = null)
        {
            members ??= new List<Dictionary<string, object>>();
            studio ??= new Dictionary<string, object>();
            busy ??= new Dictionary<string, object>();
            if (Reason(s, a, cash) != "") return false;
            if (Tick(a) && s.GetInt("elapsed", 0) != 0 && !s.ContainsKey("wage_eighths")) personal = false;

            var record = new List<object> { a, tier, index, cash };
            if (personal && (Tick(a) || a.StartsWith("duty|")))
            {
                record.Add(studio.GetList("log").Count);
                if (a.StartsWith("duty|"))
                {
                    var p = a.Split('|');
                    if (!members.Any(m => m.GetString("id", "") == p[1])) return false;
                    var duties = s.GetDict("duties");
                    if (!s.ContainsKey("duties")) s["duties"] = duties;
                    duties[p[1]] = p[2];
                }
            }
            if (a.StartsWith("duty|") && !personal) return false;

            if (a.StartsWith("hr|"))
            {
                var cmd = a.Split('|');
                var present = members.Where(p => p.GetString("id", "") == cmd[2]).ToList();
                if (present.Count != 1) return false;
                var person = present[0];
                if (cmd[1] == "promote" && person.GetInt("promotion", 0) != 0) return false;
                if (cmd[1] == "dismiss")
                {
                    int wage = person.GetInt("wage", 0);
                    if (cash < wage) return false;
                    s["spent"] = s.GetInt("spent", 0) + wage;
                    if (s.ContainsKey("duties")) s.GetDict("duties").Remove(person.GetString("id", ""));
                    string pRole = person.GetString("role", "");
                    string pId = person.GetString("id", "");
                    bool hasOthers = members.Any(p => p.GetString("role", "") == pRole && p.GetString("id", "") != pId);
                    if (pRole == "systems") s["sys"] = hasOthers;
                    if (pRole == "dev") s["dev"] = hasOthers;
                }
                s["wage_eighths"] = s.GetInt("wage_eighths", 0);
            }

            if (a.StartsWith("hire_person|"))
            {
                var parts = a.Split('|');
                string roleKey = parts[1].Split('_')[0];
                s["spent"] = s.GetInt("spent", 0) + Hiring.Fees.GetValueOrDefault(roleKey, 0);
                if (roleKey == "systems") s["sys"] = true;
                if (roleKey == "dev") s["dev"] = true;
                s["extra_wages"] = s.GetInt("extra_wages", 0) + (int)Math.Ceiling(int.Parse(parts[2]) / 2.0);
            }

            switch (a)
            {
                case "extra_systems":
                case "extra_dev":
                {
                    string rk = a.Substring("extra_".Length);
                    s["spent"] = s.GetInt("spent", 0) + Hiring.Fees.GetValueOrDefault(rk, 0);
                    s["extra_wages"] = s.GetInt("extra_wages", 0) + Cfg.GetInt(a == "extra_systems" ? "systems" : "developer", 0);
                    break;
                }
                case "hire_systems":
                case "hire_dev":
                {
                    string rk = a.Substring("hire_".Length);
                    s["spent"] = s.GetInt("spent", 0) + Hiring.Fees.GetValueOrDefault(rk, 0);
                    if (a == "hire_systems") s["sys"] = true;
                    else s["dev"] = true;
                    break;
                }
                case "annex":
                    s["annex"] = true;
                    s["spent"] = s.GetInt("spent", 0) + Cfg.GetInt("annex", 0);
                    break;
                case "handoff":
                    s["transferred"] = true;
                    s["spent"] = s.GetInt("spent", 0) + Cfg.GetInt("handoff", 0);
                    break;
                case "onboard":
                    s.GetDict("clients")[Prospect] = new Dictionary<string, object> { ["fee"] = Cfg.GetInt("prospect_fee", 0), ["covered"] = false, ["misses"] = 0, ["active"] = true };
                    s["spent"] = s.GetInt("spent", 0) + Cfg.GetInt("prospect_cost", 0);
                    break;
                case "cancel":
                {
                    var proj = s.GetDict("project");
                    int charge = (int)Math.Ceiling(proj.GetInt("fee", 0) / 5.0);
                    int actual = Math.Min(cash, charge);
                    s["spent"] = s.GetInt("spent", 0) + actual;
                    s["last"] = new Dictionary<string, object>
                    {
                        ["job"] = "cancelled",
                        ["unpaid"] = actual < charge,
                        ["project"] = 0,
                        ["service"] = 0,
                        ["outflow"] = actual,
                        ["debt"] = s.GetInt("debt", 0),
                        ["period"] = s.GetInt("period", 0),
                    };
                    s["project"] = new Dictionary<string, object>();
                    break;
                }
                case "accept":
                case "accept_small":
                {
                    var o = a == "accept_small" ? Cfg.GetDict("small") : Offer(s);
                    s["project"] = new Dictionary<string, object>
                    {
                        ["id"] = o.GetString("id", ""),
                        ["left"] = o.GetInt("hours", 0),
                        ["fee"] = o.GetInt("fee", 0),
                        ["late"] = o.GetInt("late", 0),
                    };
                    s["spent"] = s.GetInt("spent", 0) + o.GetInt("cost", 0);
                    break;
                }
                case "work":
                case "hybrid_work":
                {
                    var proj = s.GetDict("project");
                    proj["left"] = proj.GetInt("left", 0) - 1;
                    s["elapsed"] = s.GetInt("elapsed", 0) + 1;
                    s["hybrid_hours"] = s.GetInt("hybrid_hours", 0) + (a == "hybrid_work" ? 1 : 0);
                    break;
                }
                case "idle":
                case "hybrid_idle":
                    s["elapsed"] = s.GetInt("elapsed", 0) + 1;
                    s["hybrid_hours"] = s.GetInt("hybrid_hours", 0) + (a == "hybrid_idle" ? 1 : 0);
                    break;
                case "close":
                {
                    int receipts = 0;
                    int penalty = 0;
                    string job = "none";
                    var proj = s.GetDict("project");
                    if (!proj.IsEmpty())
                    {
                        if (proj.GetInt("left", 0) <= 0)
                        {
                            receipts = proj.GetInt("fee", 0);
                            s["completed"] = s.GetInt("completed", 0) + 1;
                            job = "delivered";
                        }
                        else
                        {
                            penalty = proj.GetInt("late", 0);
                            job = "late";
                        }
                    }
                    int services = 0;
                    int vendor = 0;
                    if (!s.GetBool("transferred", false))
                    {
                        int vpc = Cfg.GetInt("vendor_per_client", 0);
                        int credit = Cfg.GetInt("support_credit", 0);
                        foreach (var cObj in s.GetDict("clients").Values)
                        {
                            if (cObj is not Dictionary<string, object> c || !c.GetBool("active", false)) continue;
                            vendor += vpc;
                            if (c.GetBool("covered", false))
                            {
                                services += c.GetInt("fee", 0);
                                c["misses"] = 0;
                            }
                            else
                            {
                                services += Math.Max(0, c.GetInt("fee", 0) - credit);
                                int misses = c.GetInt("misses", 0) + 1;
                                c["misses"] = misses;
                                if (misses >= 2) c["active"] = false;
                            }
                            c["covered"] = false;
                            c.Remove("staff_points");
                        }
                    }
                    int overheadNow = Overhead(s);
                    if (s.ContainsKey("wage_eighths"))
                    {
                        int accrued = s.GetInt("wage_eighths", 0);
                        overheadNow = Cfg.GetInt("office", 0) + accrued / 8;
                        s["wage_eighths"] = accrued % 8;
                    }
                    int operating = overheadNow + vendor + penalty + s.GetInt("debt", 0);
                    int paid = Math.Min(operating, Math.Max(0, cash + receipts + services));
                    int newDebt = operating - paid;
                    s["debt"] = newDebt;
                    s["spent"] = s.GetInt("spent", 0) + paid;
                    s["earned"] = s.GetInt("earned", 0) + receipts + services;
                    s["received"] = s.GetInt("received", 0) + receipts;
                    int period = s.GetInt("period", 0) + 1;
                    s["period"] = period;
                    s["last"] = new Dictionary<string, object>
                    {
                        ["job"] = job,
                        ["project"] = receipts,
                        ["service"] = services,
                        ["outflow"] = paid,
                        ["debt"] = newDebt,
                        ["period"] = period,
                    };
                    s["project"] = new Dictionary<string, object>();
                    s["elapsed"] = 0;
                    break;
                }
                default:
                    if (a.StartsWith("studio|"))
                    {
                        int net = int.Parse(a.Split('|')[2]);
                        if (net < 0) s["earned"] = s.GetInt("earned", 0) - net;
                        else s["spent"] = s.GetInt("spent", 0) + net;
                    }
                    else if (a.StartsWith("support|"))
                    {
                        string id = a.Substring("support|".Length);
                        s.GetDict("clients").GetDict(id)["covered"] = true;
                        s["elapsed"] = s.GetInt("elapsed", 0) + 1;
                    }
                    break;
            }

            if (personal && Tick(a))
                AdvanceEmployees(s, members, studio, a.StartsWith("hybrid_") ? busy : new Dictionary<string, object>(), worked);
            s.GetList("log").Add(record);
            return true;
        }

        public static int SettleTechnicalReceipt(Dictionary<string, object> company, Dictionary<string, object> team, int funds)
        {
            int paid = TeamShiftSettleReceipt(team, funds);
            if (paid > 0)
            {
                var log = company.GetList("log");
                if (log.Count > 0 && log[log.Count - 1] is List<object> lastRec)
                    lastRec.Add("salary_receipt");
                var last = company.GetDict("last");
                last["prior_salary_paid"] = paid;
                last["outflow"] = last.GetInt("outflow", 0) + paid;
            }
            return paid;
        }
    }
}
