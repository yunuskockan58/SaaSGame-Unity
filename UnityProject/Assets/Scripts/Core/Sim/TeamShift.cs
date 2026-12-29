using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class TeamShift
    {
        private static Dictionary<string, object> _c;
        public static Dictionary<string, object> C
        {
            get
            {
                if (_c == null) _c = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/team_catalog.json"));
                return _c;
            }
        }

        public static Dictionary<string, object> Begin(Dictionary<string, object> room, bool sys, bool dev)
        {
            if (!room.GetBool("rack", false)) return new Dictionary<string, object>();
            var workers = new Dictionary<string, object>
            {
                ["owner"] = new Dictionary<string, object> { ["xp"] = 0 },
            };
            if (sys) workers["systems"] = new Dictionary<string, object> { ["xp"] = 0 };
            if (dev) workers["developer"] = new Dictionary<string, object> { ["xp"] = 0 };
            return new Dictionary<string, object>
            {
                ["base"] = room.Duplicate(true),
                ["staff"] = workers,
                ["hour"] = 0,
                ["plan"] = new Dictionary<string, object>(),
                ["progress"] = new Dictionary<string, object>(),
                ["done"] = new Dictionary<string, object>(),
                ["observations"] = new List<object>(),
                ["deployed"] = "",
                ["verified"] = "",
                ["procedure"] = false,
                ["spent"] = 0,
                ["last"] = new Dictionary<string, object>(),
                ["log"] = new List<object>(),
            };
        }

        public static Dictionary<string, object> Profile(Dictionary<string, object> s, string id)
        {
            string cat = s.GetDict("staff").GetDict(id).GetString("catalog", id);
            return C.GetDict("workers").GetDict(cat);
        }

        public static Dictionary<string, object> BusyPeople(Dictionary<string, object> s)
        {
            var busy = new Dictionary<string, object>();
            var staff = s.GetDict("staff");
            foreach (var id in s.GetDict("plan").Keys)
            {
                var w = staff.GetDict(id);
                if (w.ContainsKey("personal")) busy[w.GetString("personal", "")] = true;
                else if (!w.GetBool("new", false)) busy[id == "developer" ? "dev" : id] = true;
            }
            return busy;
        }

        public static void ReleasePerson(Dictionary<string, object> s, string who)
        {
            var staff = s.GetDict("staff");
            var plan = s.GetDict("plan");
            foreach (var id in staff.Keys.ToList())
            {
                var w = staff.GetDict(id);
                bool legacy = !w.GetBool("new", false) && !w.ContainsKey("personal") && (id == who || (id == "developer" && who == "dev"));
                if (w.GetString("personal", "") != who && !legacy) continue;
                if (plan.GetString(id, "") == "$ops") s.Remove("ops_plan");
                plan.Remove(id);
                staff.Remove(id);
            }
        }

        public static Dictionary<string, object> Projected(Dictionary<string, object> s, List<Dictionary<string, object>> members, Dictionary<string, object> studio)
        {
            var copy = s.Duplicate(false);
            var staffCopy = s.GetDict("staff").Duplicate(true);
            copy["staff"] = staffCopy;
            var desks = new Dictionary<string, double>();
            foreach (var kv in studio.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> item && item.ContainsKey("worker") && !StudioLayout.Computer(studio, kv.Key).IsEmpty())
                    desks[item.GetString("worker", "")] = StudioLayout.Speed(studio, kv.Key);
            }
            foreach (var m in members)
            {
                if (m == null || m.Count == 0) continue;
                string role = m.GetString("role", "");
                if (role == "sales") continue;
                string key = role == "dev" ? "developer" : role;
                string mId = m.GetString("id", "");
                string id = mId == role ? key : mId;
                if (staffCopy.GetDict(id).GetBool("new", false)) id = "office_" + id;
                var worker = staffCopy.ContainsKey(id)
                    ? staffCopy.GetDict(id)
                    : new Dictionary<string, object> { ["xp"] = 0 };
                worker["catalog"] = key;
                worker["personal"] = mId;
                worker["title"] = m.GetString("name", "");
                worker["wage"] = m.GetInt("wage", 0);
                worker["effort"] = (int)Math.Round(100.0 * m.GetDouble("rate", 1.0) * desks.GetValueOrDefault(mId, 0.0));
                staffCopy[id] = worker;
            }
            return copy;
        }

        public static bool Relevant(string a)
        {
            return a == "tick" || a.StartsWith("consult_tick|") || a.StartsWith("assign|") || a.StartsWith("ops|") || a.StartsWith("hire|");
        }

        public static bool ApplyLive(Dictionary<string, object> s, Dictionary<string, object> room, string a, int cash, bool legacyDb, Dictionary<string, object> goal, List<Dictionary<string, object>> members, Dictionary<string, object> studio, bool modern)
        {
            if (!modern || !Relevant(a)) return Apply(s, room, a, cash, legacyDb, goal);
            int before = s.GetInt("spent", 0) + room.GetInt("spent", 0) - s.GetDict("market").GetInt("revenue", 0);
            var draft = Projected(s, members, studio);
            var original = s.GetDict("staff");
            s["staff"] = draft["staff"];
            if (!Apply(s, room, a, cash, legacyDb, goal))
            {
                s["staff"] = original;
                return false;
            }
            var ch = s.GetDict("crew_history");
            if (!s.ContainsKey("crew_history")) s["crew_history"] = ch;
            ch[(s.GetList("log").Count - 1).ToString()] = studio.GetList("log").Count;

            if (a == "tick")
            {
                int eighths = s.GetInt("salary_eighths", 0);
                foreach (var m in members) eighths += m.GetInt("wage", 0);
                s["salary_eighths"] = eighths % 8;
                int due = s.GetInt("salary_debt", 0) + eighths / 8;
                int baseAfter = s.GetInt("spent", 0) + room.GetInt("spent", 0) - s.GetDict("market").GetInt("revenue", 0);
                int paid = Math.Min(due, Math.Max(0, cash - (baseAfter - before)));
                s["salary_debt"] = due - paid;
                s["salary_paid"] = s.GetInt("salary_paid", 0) + paid;
                s["spent"] = s.GetInt("spent", 0) + paid;
            }
            return true;
        }

        public static int SettleReceipt(Dictionary<string, object> s, int cash)
        {
            int paid = Math.Min(s.GetInt("salary_debt", 0), Math.Max(0, cash));
            if (paid > 0)
            {
                s["salary_debt"] = s.GetInt("salary_debt", 0) - paid;
                s["salary_paid"] = s.GetInt("salary_paid", 0) + paid;
                s["spent"] = s.GetInt("spent", 0) + paid;
            }
            return paid;
        }

        public static bool AdvanceLayout(Dictionary<string, object> layout, Dictionary<string, object> raw, object vObj)
        {
            if (vObj is not int && vObj is not long && vObj is not double && vObj is not float) return false;
            double vd = Convert.ToDouble(vObj);
            if (!double.IsFinite(vd) || vd != Math.Floor(vd)) return false;
            int v = (int)vd;
            var layoutLog = layout.GetList("log");
            var rawLog = raw.GetList("log");
            if (v < layoutLog.Count || v > rawLog.Count) return false;
            while (layoutLog.Count < v)
            {
                if (rawLog[layoutLog.Count] is not Dictionary<string, object> entry) return false;
                if (!StudioLayout.Apply(layout, entry, 100000, entry.GetInt("charge", 0) != 0)) return false;
            }
            return true;
        }

        public static int Contribution(Dictionary<string, object> s, string id, string job)
        {
            var staff = s.GetDict("staff");
            var tasks = C.GetDict("tasks");
            if (!staff.ContainsKey(id) || !tasks.ContainsKey(job)) return 0;
            var t = tasks.GetDict(job);
            string role = Profile(s, id).GetString("role", "");
            var member = staff.GetDict(id);
            int efficiency = member.GetInt("effort", 100);
            if (efficiency == 0) return 0;
            if (job == "restore" && s.GetBool("procedure", false) && role == "network") return 5;
            if (t.GetString("role", "") == role)
                return Math.Max(1, (int)Math.Round((5 + Math.Min(2, member.GetInt("xp", 0) / 3)) * efficiency / 100.0));
            return t.GetBool("critical", false) ? 0 : 1;
        }

        public static bool Night(Dictionary<string, object> room)
        {
            int h = MathHelpers.PosMod(room.GetInt("hour", 0), 24);
            return h < 8 || h >= 18;
        }

        public static int Rate(Dictionary<string, object> s, Dictionary<string, object> room, string id)
        {
            var prof = Profile(s, id);
            if (Night(room)) return prof.GetInt("night", 0);
            return s.GetDict("staff").GetDict(id).GetBool("new", false) ? prof.GetInt("day", 0) : 0;
        }

        public static int Reserved(Dictionary<string, object> s, Dictionary<string, object> room)
        {
            int wages = 0;
            foreach (var id in s.GetDict("plan").Keys)
                wages += Rate(s, room, id);
            if (s.ContainsKey("recovery"))
            {
                var rec = s.GetDict("recovery");
                wages += RecoveryOps.Recurring(rec);
                if (s.ContainsKey("ops_plan"))
                {
                    var p = s.GetString("ops_plan", "").Split('|');
                    wages += RecoveryOps.Price(rec, p[3]) + RecoveryOps.RecurringNew(p[3]);
                }
            }
            if (s.ContainsKey("market"))
                wages += ServiceMarket.Reserve(s.GetDict("market"), room);
            return wages;
        }

        public static string Reason(Dictionary<string, object> s, Dictionary<string, object> room, string a, int cash)
        {
            if (s.IsEmpty()) return "locked";
            bool scale = s.GetBool("continuing", false);
            if (a == "continue_operations") return scale ? "owned" : "";
            if (s.GetList("log").Count >= (scale ? 30000 : 1024) || s.GetInt("hour", 0) >= (scale ? 8760 : 168))
                return "limit";

            var p = a.Split('|');
            var plan = s.GetDict("plan");
            var staff = s.GetDict("staff");
            if (a == "expo_open") return (s.ContainsKey("market") && !s.ContainsKey("expo")) ? "" : "expo_locked";
            if (a.StartsWith("expo_"))
            {
                if (!plan.IsEmpty() || s.GetDict("market").GetString("pending", "") != "") return "busy";
                return VirtualExpo.Reason(s.GetDict("expo"), s, a, cash);
            }
            if (a == "market_open")
                return (!s.ContainsKey("market") && s.ContainsKey("recovery") && s.GetDict("lab").GetString("mode", "") == "ready" && plan.IsEmpty()) ? "" : "market_closed";
            if (a.StartsWith("market_"))
            {
                if (!plan.IsEmpty()) return "busy";
                return ServiceMarket.Reason(s.GetDict("market"), a, cash, s, room);
            }
            if (s.GetDict("market").GetString("pending", "") != "") return "market_pending";
            if (a == "ops_open")
                return (s.GetDict("lab").GetString("mode", "") == "ready" && !s.ContainsKey("recovery")) ? "" : "pilot_window";
            if (a == "lab_rollback" && s.ContainsKey("recovery")) return "ops_active";
            if (p.Length >= 4 && p[0] == "ops")
            {
                if (!s.ContainsKey("recovery")) return "ops_locked";
                if (!staff.ContainsKey(p[1]) || staff.GetDict(p[1]).GetInt("effort", 100) == 0) return "expert";
                if (plan.ContainsKey(p[1]) || s.ContainsKey("ops_plan")) return "busy";
                return RecoveryOps.Reason(s.GetDict("recovery"), s.GetDict("lab"), room, Profile(s, p[1]).GetString("role", ""), p, cash - Reserved(s, room) - Rate(s, room, p[1]) - RecoveryOps.RecurringNew(p[3]));
            }
            if (a.StartsWith("lab_"))
                return VirtualLab.Reason(s.GetDict("lab"), room, a, cash - Reserved(s, room), plan, staff);
            if (a == "tick" || a == "consult_tick|work" || a == "consult_tick|idle")
            {
                if (a.StartsWith("consult_tick|") && !s.ContainsKey("market")) return "unknown";
                if (a == "consult_tick|work" && plan.ContainsKey("owner")) return "busy";
                return cash < Reserved(s, room) ? "cash" : HostRoom.Reason(room, "hour", cash);
            }
            string labMode = s.GetDict("lab").GetString("mode", "");
            if (p.Length >= 2 && p[0] == "room" && (labMode == "pilot" || labMode == "ready") && p.Length == 3)
                return "vm_affinity";
            if (p.Length >= 2 && p[0] == "room")
                return (!plan.IsEmpty() || p[1] == "repair" || p[1] == "hour") ? "busy" : HostRoom.Reason(room, a.Substring("room|".Length), cash);
            if (p.Length == 2 && p[0] == "hire")
            {
                if ((p[1] != "systems" && p[1] != "developer" && p[1] != "network" && p[1] != "virtual") || staff.ContainsKey(p[1]))
                    return "unavailable";
                return cash < C.GetDict("workers").GetDict(p[1]).GetInt("hire", 0) + Reserved(s, room) ? "cash" : "";
            }
            if (p.Length == 2 && p[0] == "clear") return plan.ContainsKey(p[1]) ? "" : "unavailable";
            if (p.Length != 3 || p[0] != "assign" || !staff.ContainsKey(p[1]) || !C.GetDict("tasks").ContainsKey(p[2]))
                return "unavailable";
            if (plan.ContainsKey(p[1])) return "busy";
            if (p[2] == "expo_check" && (!VirtualExpo.AllowedPrep(s.GetDict("expo"), s) || plan.Values.Any(v => v?.ToString() == "expo_check")))
                return "expo_demo_needed";
            if (p[2] == "virt_rd" && (!s.ContainsKey("lab") || labMode != "research" || s.GetDict("lab").GetInt("research", 0) >= VirtualLab.Hours))
                return "lab_locked";
            if (p[2] == "virt_rd" && plan.Values.Any(v => v?.ToString() == "virt_rd")) return "busy";
            if (Contribution(s, p[1], p[2]) == 0) return "expert";
            if (p[2] == "document" && s.GetBool("procedure", false)) return "done";
            if (p[2] == "restore" && room.GetString("fault", "") != "rack") return "no_fault";
            bool hasRackClient = room.GetDict("assign").Values.Any(v => v?.ToString() == "rack");
            if ((p[2] == "validate" || p[2] == "deploy" || p[2] == "vm_support") && !hasRackClient) return "workload";
            if ((p[2] == "validate" || p[2] == "deploy" || p[2] == "vm_support") && room.GetString("fault", "") == "rack") return "offline";
            if (p[2] != "restore" && p[2] != "virt_rd" && p[2] != "vm_support" && p[2] != "expo_check" && s.GetDict("done").GetInt(p[2], 0) >= 1 && p[2] != "monitor")
                return "done";
            int cost = Rate(s, room, p[1]) + Reserved(s, room);
            return cash < cost ? "cash" : "";
        }

        public static bool Apply(Dictionary<string, object> s, Dictionary<string, object> room, string a, int cash, bool legacyDb = false, Dictionary<string, object> goal = null)
        {
            goal ??= new Dictionary<string, object>();
            if (Reason(s, room, a, cash) != "") return false;
            var p = a.Split('|');
            var plan = s.GetDict("plan");
            var staff = s.GetDict("staff");

            if (a == "continue_operations") s["continuing"] = true;
            else if (a == "expo_open") s["expo"] = VirtualExpo.Begin(s.GetDict("market"));
            else if (a.StartsWith("expo_")) s["spent"] = s.GetInt("spent", 0) + VirtualExpo.Pick(s.GetDict("expo"), a);
            else if (a == "market_open")
            {
                s["market"] = ServiceMarket.Begin(s, room, goal);
                s.GetDict("recovery")["market_enabled"] = true;
            }
            else if (a.StartsWith("market_")) s["spent"] = s.GetInt("spent", 0) + ServiceMarket.Apply(s.GetDict("market"), s, room, a);
            else if (a == "ops_open") s["recovery"] = RecoveryOps.Begin(s.GetDict("lab"), legacyDb);
            else if (p[0] == "ops")
            {
                plan[p[1]] = "$ops";
                s["ops_plan"] = a;
            }
            else if (a == "lab_start")
            {
                s["lab"] = VirtualLab.Start();
                s["spent"] = s.GetInt("spent", 0) + VirtualLab.Cost;
            }
            else if (a.StartsWith("lab_"))
            {
                if (a == "lab_pilot") s.GetDict("lab")["prior"] = room.GetDict("assign").Duplicate(false);
                VirtualLab.Apply(s.GetDict("lab"), room, a);
            }
            else if (p[0] == "room") HostRoom.Apply(room, a.Substring("room|".Length), cash);
            else if (p[0] == "hire")
            {
                staff[p[1]] = new Dictionary<string, object> { ["xp"] = 0, ["new"] = true };
                s["spent"] = s.GetInt("spent", 0) + C.GetDict("workers").GetDict(p[1]).GetInt("hire", 0);
            }
            else if (p[0] == "assign") plan[p[1]] = p[2];
            else if (p[0] == "clear")
            {
                if (plan.GetString(p[1], "") == "$ops") s.Remove("ops_plan");
                plan.Remove(p[1]);
            }
            else
            {
                var last = new Dictionary<string, object>();
                s["last"] = last;
                if (a.StartsWith("consult_tick|")) s["hybrid_ticks"] = s.GetInt("hybrid_ticks", 0) + 1;
                int marketCost0 = s.GetInt("spent", 0);
                var support0 = new Dictionary<string, object>();
                var targets = new Dictionary<string, int>();
                var tasks = C.GetDict("tasks");
                foreach (var kv in plan)
                {
                    string id = kv.Key;
                    string job = kv.Value?.ToString() ?? "";
                    var w = staff.GetDict(id);
                    if (w.GetInt("effort", 100) == 0) continue;
                    if (job == "$ops")
                    {
                        var operation = s.GetString("ops_plan", "").Split('|');
                        if (RecoveryOps.Reason(s.GetDict("recovery"), s.GetDict("lab"), room, Profile(s, id).GetString("role", ""), operation, cash) == "")
                        {
                            s["spent"] = s.GetInt("spent", 0) + RecoveryOps.Price(s.GetDict("recovery"), operation[3]);
                            RecoveryOps.Execute(s.GetDict("recovery"), room, operation);
                            w["xp"] = w.GetInt("xp", 0) + 1;
                            last[id] = 5;
                        }
                        s["spent"] = s.GetInt("spent", 0) + Rate(s, room, id);
                        continue;
                    }
                    int points = Contribution(s, id, job);
                    targets[job] = targets.GetValueOrDefault(job, 0) + points;
                    last[id] = points;
                    if (Profile(s, id).GetString("role", "") == tasks.GetDict(job).GetString("role", ""))
                        w["xp"] = w.GetInt("xp", 0) + 1;
                    s["spent"] = s.GetInt("spent", 0) + Rate(s, room, id);
                }

                var progress = s.GetDict("progress");
                var done = s.GetDict("done");
                foreach (var kv in targets)
                {
                    string job = kv.Key;
                    int nextProg = progress.GetInt(job, 0) + kv.Value;
                    progress[job] = nextProg;
                    if (nextProg >= tasks.GetDict(job).GetInt("target", 1))
                    {
                        done[job] = done.GetInt(job, 0) + 1;
                        progress[job] = 0;
                        if (job == "expo_check") VirtualExpo.Prepare(s.GetDict("expo"), s);
                        if (job == "virt_rd")
                        {
                            var lab = s.GetDict("lab");
                            lab["research"] = lab.GetInt("research", 0) + 1;
                        }
                        if (job == "restore") HostRoom.Apply(room, "repair", cash);
                        if (job == "document") s["procedure"] = true;
                        if (job == "monitor" || job == "vm_support")
                        {
                            s.GetList("observations").Add(new Dictionary<string, object>
                            {
                                ["hour"] = room.GetInt("hour", 0),
                                ["temp"] = HostRoom.Zone(room, "rack").GetDouble("temp", 22.0),
                                ["rack_offline"] = room.GetString("fault", "") == "rack",
                            });
                        }
                        if (job == "deploy" || job == "validate")
                        {
                            foreach (var akv in room.GetDict("assign"))
                            {
                                if (akv.Value?.ToString() == "rack")
                                {
                                    if (job == "deploy") s["deployed"] = akv.Key;
                                    else s["verified"] = akv.Key;
                                    break;
                                }
                            }
                        }
                    }
                }

                if (s.ContainsKey("lab")) VirtualLab.BeforeTick(s.GetDict("lab"), room);
                var prev = new Dictionary<string, object>();
                if (s.ContainsKey("recovery"))
                {
                    var rec = s.GetDict("recovery");
                    s["spent"] = s.GetInt("spent", 0) + RecoveryOps.Recurring(rec);
                    RecoveryOps.PreStep(rec, s.GetDict("lab"), room);
                    prev = room.GetDict("service").Duplicate(false);
                    if (s.ContainsKey("market"))
                    {
                        foreach (var rkv in rec.GetDict("data"))
                            if (rkv.Value is Dictionary<string, object> rd) support0[rkv.Key] = rd.GetInt("support", 0);
                    }
                }
                HostRoom.Apply(room, "hour", cash);
                if (s.ContainsKey("recovery"))
                {
                    RecoveryOps.PostStep(s.GetDict("recovery"), s.GetDict("lab"), room, prev);
                    if (s.ContainsKey("market"))
                    {
                        s["spent"] = s.GetInt("spent", 0) + ServiceMarket.After(s.GetDict("market"), s, room, prev, support0, s.GetInt("spent", 0) - marketCost0);
                        if (s.ContainsKey("expo")) VirtualExpo.Resolve(s.GetDict("expo"), s);
                    }
                }
                else if (s.ContainsKey("lab"))
                {
                    VirtualLab.AfterTick(s.GetDict("lab"), room);
                }
                s["hour"] = s.GetInt("hour", 0) + 1;
                plan.Clear();
                s.Remove("ops_plan");
            }
            s.GetList("log").Add(a);
            return true;
        }

        public static bool Valid(Dictionary<string, object> raw, Dictionary<string, object> room, Dictionary<string, object> goal, Dictionary<string, object> m, bool sys, bool dev, int start, int cash, bool legacyDb = false, List<Dictionary<string, object>> members = null, Dictionary<string, object> studio = null)
        {
            members ??= new List<Dictionary<string, object>>();
            studio ??= new Dictionary<string, object>();
            if (raw == null || !raw.TryGetValue("log", out var lObj) || lObj is not List<object> log) return false;
            if (log.Count > (raw.GetBool("continuing", false) ? 30000 : 1024)) return false;
            if (!raw.TryGetValue("base", out var bObj) || bObj is not Dictionary<string, object> rawBase) return false;
            var baseRoom = rawBase.Duplicate(true);
            if (!baseRoom.TryGetValue("spent", out var spentObj) || !(spentObj is int || spentObj is long || spentObj is double || spentObj is float))
                return false;
            double sd = Convert.ToDouble(spentObj);
            if (!double.IsFinite(sd) || sd < 0 || sd > start || sd != Math.Floor(sd)) return false;
            int baseSpent = (int)sd;
            if (!HostRoom.Valid(baseRoom, goal, m, start, start - baseSpent)) return false;

            var s = Begin(baseRoom, sys, dev);
            if (s.IsEmpty()) return false;
            var layout = StudioLayout.Seed();
            if (studio.GetBool("open_floor", false)) layout["open_floor"] = true;
            if (raw.TryGetValue("crew_history", out var chObj) && chObj is not Dictionary<string, object>) return false;
            var ch = raw.GetDict("crew_history");
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i] is not string a) return false;
                bool modern = ch.ContainsKey(i.ToString());
                if (modern && (members.Count == 0 || !AdvanceLayout(layout, studio, ch[i.ToString()]))) return false;
                int avail = start - baseRoom.GetInt("spent", 0) - s.GetInt("spent", 0) + s.GetDict("market").GetInt("revenue", 0);
                if (!ApplyLive(s, baseRoom, a, avail, legacyDb, goal, members, layout, modern)) return false;
            }
            return JsonHelper.Stringify(s) == JsonHelper.Stringify(raw)
                && JsonHelper.Stringify(baseRoom) == JsonHelper.Stringify(room)
                && cash == start - room.GetInt("spent", 0) - s.GetInt("spent", 0) + s.GetDict("market").GetInt("revenue", 0);
        }
    }
}
