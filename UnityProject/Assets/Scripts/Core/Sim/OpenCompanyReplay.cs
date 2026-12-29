using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class OpenCompanyReplay
    {
        public const int MaxPoints = 75000;

        // Hooks for unmigrated team_shift.gd (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>, string> TeamReleasePerson = (_, _) => { };
        public static Func<Dictionary<string, object>, bool, bool, Dictionary<string, object>> TeamBegin = (_, _, _) => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, Dictionary<string, object>, int, bool> TeamAdvanceLayout = (_, _, _) => false;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> TeamBusyPeople = _ => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, Dictionary<string, object>, string, int, bool, Dictionary<string, object>, List<Dictionary<string, object>>, Dictionary<string, object>, bool, bool> TeamApplyLive = (_, _, _, _, _, _, _, _, _) => false;

        public static int CountHosts(List<object> log)
        {
            int count = 0;
            foreach (var item in log)
            {
                if (item is int i) count += i;
                else if (item is long l) count += (int)l;
                else if (item is double d) count += (int)d;
                else if (item is float f) count += (int)f;
                else count += 1;
            }
            return count;
        }

        public static bool Same(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            return JsonHelper.Stringify(a) == JsonHelper.Stringify(b);
        }

        public static bool Whole(object v, int maxValue)
        {
            if (v is int i) return i >= 0 && i <= maxValue;
            if (v is long l) return l >= 0 && l <= maxValue;
            if (v is double d) return double.IsFinite(d) && d >= 0 && d <= maxValue && d == Math.Floor(d);
            if (v is float f) return float.IsFinite(f) && f >= 0 && f <= maxValue && f == MathF.Floor(f);
            return false;
        }

        public static bool Point(object aObj)
        {
            return aObj is List<object> a && a.Count == 2 && Whole(a[0], 3) && Whole(a[1], MaxPoints);
        }

        public static int ActualCash(Dictionary<string, object> x)
        {
            return x.GetInt("legacy", 0) + OpenCompany.Delta(x.GetDict("company")) - x.GetInt("calendar_paid", 0);
        }

        public static void CollectCalendar(Dictionary<string, object> x, int before)
        {
            if (!x.ContainsKey("calendar_due")) return;
            int funds = ActualCash(x);
            int calPaid = x.GetInt("calendar_paid", 0);
            int calDue = x.GetInt("calendar_due", 0);
            x["calendar_paid"] = calPaid + Math.Min(calDue - calPaid, Math.Min(Math.Max(0, funds - before), Math.Max(0, funds)));
        }

        public static int Compare(int a0, int a1, int b0, int b1)
        {
            return a0 == b0 ? (a1 - b1) : (a0 - b0);
        }

        private static List<Dictionary<string, object>> GetPeople(Dictionary<string, object> x, string key)
        {
            return x.TryGetValue(key, out var v) && v is List<Dictionary<string, object>> list
                ? list
                : new List<Dictionary<string, object>>();
        }

        public static bool At(Dictionary<string, object> x, int tier, int index, string hybrid = "")
        {
            var raw = x.GetDict("raw");
            var company = x.GetDict("company");
            if (company.IsEmpty())
            {
                var origin = raw.GetList("origin");
                int o0 = Convert.ToInt32(origin[0]);
                int o1 = Convert.ToInt32(origin[1]);
                int rel = Compare(o0, o1, tier, index);
                if (rel < 0) return false;
                if (rel == 0)
                {
                    company = OpenCompany.Begin(x.GetDict("goal"), x.GetDict("site"), x.GetBool("sys", false), x.GetBool("dev", false), new List<object> { tier, index });
                    OpenCompany.CarryStaff(company, GetPeople(x, "employees"), x.GetDict("hires"));
                    x["company"] = company;
                }
            }

            var log = raw.GetList("log");
            var studioCharges = x.GetDict("studio_charges");
            var layout = x.GetDict("layout");
            var layoutHistory = x.GetList("layout_history");
            var active = GetPeople(x, "active");
            var employees = GetPeople(x, "employees");
            var hr = x.GetDict("hr");
            var hires = x.GetDict("hires");

            int cursor = x.GetInt("cursor", 0);
            while (cursor < log.Count)
            {
                if (log[cursor] is not List<object> item || (item.Count != 4 && item.Count != 5)) return false;
                if (item[0] is not string a || !Point(new List<object> { item[1], item[2] }) || !Whole(item[3], 1000000000)) return false;
                int rel = Compare(Convert.ToInt32(item[1]), Convert.ToInt32(item[2]), tier, index);
                if (rel > 0) { x["cursor"] = cursor; return hybrid == ""; }
                if (rel < 0 || company.IsEmpty()) { x["cursor"] = cursor; return false; }

                if (a.StartsWith("studio|"))
                {
                    var parts = a.Split('|');
                    if (parts.Length != 3 || !studioCharges.ContainsKey(parts[1]) || Convert.ToInt32(parts[2]) != studioCharges.GetInt(parts[1], int.MinValue))
                        return false;
                    studioCharges.Remove(parts[1]);
                }
                if ((hybrid != "" && a != hybrid) || (a.StartsWith("hybrid_") && a != hybrid)) return false;
                if ((a == "work" || a == "idle") && tier == 3 && x.GetBool("has_market", false)) return false;
                if (a == "handoff" && !OpenCompany.ViewGoal(company, x.GetDict("goal")).GetBool("inc", false)) return false;
                if ((a == "work" || a == "idle") && x.GetBool("upkeep_active", false)) return false;

                int funds = ActualCash(x);
                bool receipt = item.Count == 5 && item[4] is string s4 && s4 == "salary_receipt";
                if (receipt && (a != "close" || tier != 3 || !x.ContainsKey("tech"))) return false;
                bool modern = item.Count == 5 && !receipt;
                if (modern)
                {
                    if (!(OpenCompany.Tick(a) || a.StartsWith("duty|")) || !Whole(item[4], layoutHistory.Count)) return false;
                    int targetRev = Convert.ToInt32(item[4]);
                    var layoutLog = layout.GetList("log");
                    if (targetRev < layoutLog.Count) return false;
                    while (layoutLog.Count < targetRev)
                    {
                        int n = layoutLog.Count;
                        if (layoutHistory[n] is not Dictionary<string, object> entry) return false;
                        if (entry.GetInt("charge", 0) != 0 && studioCharges.ContainsKey(n.ToString())) return false;
                        if (!StudioLayout.Apply(layout, entry, 100000, entry.GetInt("charge", 0) != 0)) return false;
                    }
                }

                if (funds != Convert.ToInt32(item[3])) return false;
                if (!OpenCompany.Apply(company, a, funds, tier, index, active, layout, modern, x.GetDict("busy"))) return false;
                if (receipt)
                {
                    int paid = OpenCompany.SettleTechnicalReceipt(company, x.GetDict("tech"), ActualCash(x));
                    if (paid <= 0) return false;
                    x["legacy"] = x.GetInt("legacy", 0) - paid;
                }
                CollectCalendar(x, funds);

                if (a.StartsWith("hr|"))
                {
                    var cmd = a.Split('|');
                    string who = cmd[2];
                    var row = hr.GetDict(who);
                    var matching = active.Where(p => p.GetString("id", "") == who).ToList();
                    if (matching.Count != 1) return false;
                    var current = matching[0];
                    if (cmd[1] == "promote")
                    {
                        if (row.GetInt("promotion_book", 0) != 43) return false;
                        var raised = current.Duplicate(false);
                        raised["promotion"] = 1;
                        raised["wage"] = Hiring.PromotedWage(current.GetInt("wage", 0));
                        raised["rate"] = Hiring.PromotedRate(current.GetDouble("rate", 1.0));
                        int idx = active.IndexOf(current);
                        active[idx] = raised;
                    }
                    else
                    {
                        if (row.GetInt("exit_book", 0) != 43 || row.GetInt("severance", -1) != current.GetInt("wage", 0)) return false;
                        active.Remove(current);
                        if (x.ContainsKey("tech")) TeamReleasePerson(x.GetDict("tech"), who);
                    }
                    x["sys"] = company.GetBool("sys", false);
                    x["dev"] = company.GetBool("dev", false);
                }

                if (a.StartsWith("hire_person|"))
                {
                    var newHire = a.Split('|');
                    var people = employees.Where(p => p.GetString("id", "") == newHire[1]).ToList();
                    if (people.Count != 1 || active.Contains(people[0]) || hires.GetInt(newHire[1], 0) != 43 || int.Parse(newHire[2]) != people[0].GetInt("wage", 0))
                        return false;
                    active.Add(people[0]);
                    x["sys"] = company.GetBool("sys", false);
                    x["dev"] = company.GetBool("dev", false);
                }

                if (a == "hire_systems" || a == "extra_systems" || a == "hire_dev" || a == "extra_dev")
                {
                    string key = a.Split('_')[1];
                    foreach (var person in employees)
                    {
                        if (person.GetString("role", "") == key && !active.Contains(person))
                        {
                            active.Add(person);
                            break;
                        }
                    }
                }
                if (a == "hire_systems") x["sys"] = true;
                if (a == "hire_dev") x["dev"] = true;
                hybrid = "";
                cursor += 1;
            }
            x["cursor"] = cursor;
            return hybrid == "";
        }

        public static bool Valid(Dictionary<string, object> s, Dictionary<string, object> charges = null)
        {
            charges ??= new Dictionary<string, object>();
            if (!s.TryGetValue("continued", out var rawObj) || rawObj is not Dictionary<string, object> raw) return false;
            if (!raw.TryGetValue("log", out var rlogObj) || rlogObj is not List<object> rlog || rlog.Count > OpenCompany.MaxActions || !Point(raw.GetValueOrDefault("origin")))
                return false;
            var goal = s.GetDict("goal");
            if (!OpenCompany.Eligible(s.GetInt("phase", 0), goal)) return false;

            var hr = s.GetDict("hr");
            var hires = s.GetDict("hires");
            var roster = s.GetList("roster");
            bool roleBool = s.GetBool("role", false);
            bool staffBool = s.GetInt("staff", 0) > 0;
            var employees = Hiring.Members(roster, roleBool, staffBool, hr, 43);
            var finalPeople = Hiring.Members(roster, roleBool, staffBool, hr);
            var active = employees.Where(e => e != null && e.Count > 0 && hires.GetInt(e.GetString("id", ""), 0) != 43).ToList();

            var layout = StudioLayout.Seed();
            var studio = s.GetDict("studio");
            if (studio.GetBool("open_floor", false)) layout["open_floor"] = true;
            var layoutHistory = studio.GetList("log");

            int closedCharge = s.GetDict("calendar_collections").GetInt("41", 0) + Hiring.Severances(hr, 41);
            var x = new Dictionary<string, object>
            {
                ["raw"] = raw,
                ["company"] = new Dictionary<string, object>(),
                ["cursor"] = 0,
                ["goal"] = goal,
                ["site"] = s.GetDict("site"),
                ["sys"] = Hiring.Present(s, "systems", 43),
                ["dev"] = Hiring.Present(s, "dev", 43),
                ["legacy"] = goal.GetInt("cash", 0) - Hiring.Cost(hires, 41) - closedCharge,
                ["upkeep_active"] = false,
                ["has_market"] = false,
                ["studio_charges"] = charges.Duplicate(false),
                ["calendar_paid"] = 0,
                ["calendar_due"] = s.GetDict("calendar").GetInt("debt", 0) + s.GetDict("calendar_collections").GetInt("43", 0),
                ["employees"] = employees,
                ["final_people"] = finalPeople,
                ["hr"] = hr,
                ["hires"] = hires,
                ["active"] = active,
                ["layout"] = layout,
                ["layout_history"] = layoutHistory,
            };

            if (!At(x, 0, 0)) return false;
            if (!s.ContainsKey("management"))
                return !s.ContainsKey("hosts") && !s.ContainsKey("team") && Finish(x, s);

            if (s["management"] is not Dictionary<string, object> mgmt || !mgmt.TryGetValue("log", out var mLogObj) || mLogObj is not List<object> mLog || mLog.Count > 20)
                return false;
            var company = x.GetDict("company");
            var liveGoal = OpenCompany.ViewGoal(company, goal);
            if (!company.IsEmpty() && !company.GetBool("transferred", false)) return false;
            if (!ManagementShift.Eligible(s.GetInt("phase", 0), liveGoal, OpenCompany.ViewSite(company, s.GetDict("site")))) return false;
            var m = ManagementShift.Begin(liveGoal, x.GetBool("sys", false));
            x["upkeep_active"] = true;
            if (!At(x, 1, 0)) return false;

            for (int i = 0; i < mLog.Count; i++)
            {
                int before = ActualCash(x);
                if (mLog[i] is not string a || !ManagementShift.Step(m, a)) return false;
                x["upkeep_active"] = !m.GetBool("closed", false);
                x["legacy"] = goal.GetInt("cash", 0) - Hiring.Cost(hires, 41) - closedCharge + ManagementShift.Delta(m);
                CollectCalendar(x, before);
                if (!At(x, 1, i + 1)) return false;
            }
            if (!Same(m, mgmt)) return false;
            if (!s.ContainsKey("hosts")) return !s.ContainsKey("team") && Finish(x, s);
            if (!m.GetBool("closed", false) || s["hosts"] is not Dictionary<string, object> hosts) return false;

            Dictionary<string, object> baseDict = hosts;
            Dictionary<string, object> sTeam = null;
            if (s.ContainsKey("team"))
            {
                if (s["team"] is not Dictionary<string, object> td || td["base"] is not Dictionary<string, object> tb || td["log"] is not List<object> tl || tl.Count > 30000)
                    return false;
                sTeam = td;
                baseDict = tb;
            }
            if (!baseDict.TryGetValue("log", out var bLogObj) || bLogObj is not List<object> bLog || bLog.Count > HostRoom.MAX_ACTIONS)
                return false;

            var room = HostRoom.Seed(liveGoal, m);
            int allotted = x.GetInt("legacy", 0);
            int idx = 0;
            if (!At(x, 2, idx)) return false;
            foreach (var item in bLog)
            {
                bool numeric = item is int || item is long || item is double || item is float;
                if (numeric && (!Whole(item, HostRoom.MAX_HOURS) || Convert.ToInt32(item) == 0)) return false;
                if (!numeric && item is not string) return false;
                int reps = numeric ? Convert.ToInt32(item) : 1;
                string act = numeric ? "hour" : (string)item;
                for (int i = 0; i < reps; i++)
                {
                    if (idx >= MaxPoints || !HostRoom.Apply(room, act, ActualCash(x))) return false;
                    idx += 1;
                    x["legacy"] = allotted - room.GetInt("spent", 0);
                    if (!At(x, 2, idx)) return false;
                }
            }
            if (!Same(room, baseDict)) return false;
            if (sTeam == null) return Finish(x, s);

            var team = TeamBegin(room, x.GetBool("sys", false), x.GetBool("dev", false));
            if (team.IsEmpty()) return false;
            x["tech"] = team;
            if (!At(x, 3, 0)) return false;
            var tLog = sTeam.GetList("log");
            var studioCharges = x.GetDict("studio_charges");
            for (int i = 0; i < tLog.Count; i++)
            {
                if (tLog[i] is not string a) return false;
                if (sTeam.TryGetValue("crew_history", out var chObj) && chObj is not Dictionary<string, object>) return false;
                var crewHistory = sTeam.GetDict("crew_history");
                bool modern = crewHistory.ContainsKey(i.ToString());
                if (modern)
                {
                    var revObj = crewHistory[i.ToString()];
                    if (!Whole(revObj, layoutHistory.Count)) return false;
                    int rev = Convert.ToInt32(revObj);
                    for (int j = layout.GetList("log").Count; j < rev; j++)
                        if (studioCharges.ContainsKey(j.ToString())) return false;
                    if (!TeamAdvanceLayout(layout, studio, rev)) return false;
                }
                x["busy"] = TeamBusyPeople(team);
                int funds = ActualCash(x);
                if (!TeamApplyLive(team, room, a, funds, s.GetBool("managed_db", false), liveGoal, active, layout, modern))
                    return false;
                x["legacy"] = allotted - room.GetInt("spent", 0) - team.GetInt("spent", 0) + team.GetDict("market").GetInt("revenue", 0);
                CollectCalendar(x, funds);
                x["has_market"] = team.ContainsKey("market");
                string hyb = a.StartsWith("consult_tick|") ? "hybrid_" + a.Substring("consult_tick|".Length) : "";
                if (!At(x, 3, i + 1, hyb)) return false;
            }
            return Same(team, sTeam) && Same(room, hosts) && Finish(x, s);
        }

        public static bool Finish(Dictionary<string, object> x, Dictionary<string, object> s)
        {
            if (x.GetBool("sys", false) != s.GetBool("role", false) || x.GetBool("dev", false) != (s.GetInt("staff", 0) > 0))
                return false;
            var active = GetPeople(x, "active");
            if (!x.GetDict("hr").IsEmpty())
            {
                var ending = GetPeople(x, "final_people").Where(p => p != null && p.Count > 0).ToList();
                if (ending.Count != active.Count) return false;
                foreach (var p in ending)
                {
                    string pid = p.GetString("id", "");
                    if (!active.Any(a => a.GetString("id", "") == pid && JsonHelper.Stringify(a) == JsonHelper.Stringify(p)))
                        return false;
                }
            }
            return x.GetInt("calendar_paid", 0) == s.GetDict("calendar_collections").GetInt("43", 0)
                && x.GetDict("studio_charges").IsEmpty()
                && !x.GetDict("company").IsEmpty()
                && x.GetInt("cursor", 0) == x.GetDict("raw").GetList("log").Count
                && ActualCash(x) == s.GetInt("cash", 0)
                && Same(x.GetDict("company"), s.GetDict("continued"));
        }
    }
}
