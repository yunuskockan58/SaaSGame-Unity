using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CrisisDirector
    {
        public const string Source = "Data/macro_economy_catalog.json";
        public static readonly List<string> CrisisIds = new List<string> { "ddos_siege", "heatwave_grid", "key_burnout" };
        public static readonly List<string> MitigationIds = new List<string>
        {
            "", "shield_mitigate", "emergency_scrub", "ups_prep", "emergency_cooling",
            "retention_package", "paid_rest", "hold_firm",
        };
        public static readonly List<string> Outcomes = new List<string> { "survived", "mitigated", "retained", "departed", "morale_hit" };
        public const int MaxDay = 1000002;
        public const int MaxHistory = 40;

        // Hooks for unmigrated resilience_ops.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, int, bool> ResilienceShieldActive = (_, _) => false;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, string, bool> SimDismiss = (_, _) => false;
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!parsed.ContainsKey("crises") || !parsed.ContainsKey("crisis_schedule"))
                    throw new InvalidOperationException("Invalid crises in Data/macro_economy_catalog.json");
                _cache = parsed;
            }
            return _cache;
        }

        private static Dictionary<string, object> Initial() => new Dictionary<string, object>
        {
            ["schema"] = 1,
            ["active"] = new Dictionary<string, object>(),
            ["last_day"] = 0,
            ["history"] = new List<object>(),
            ["mitigation_days"] = new Dictionary<string, object>(),
        };

        public static Dictionary<string, object> Seed() => Initial();

        public static bool ValidState(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            if (raw.Count == 0) return true;
            if (raw.Count != 5 || !Whole(raw.GetValueOrDefault("schema"), 1, 1)) return false;
            if (!Whole(raw.GetValueOrDefault("last_day"), 0, MaxDay)) return false;

            if (!raw.TryGetValue("active", out var actObj) || actObj is not Dictionary<string, object> act) return false;
            if (act.Count > 0)
            {
                if (act.Count != 10) return false;
                if (!CrisisIds.Contains(act.GetString("id", ""))) return false;
                if (!Whole(act.GetValueOrDefault("start_day"), 12, MaxDay) || !Whole(act.GetValueOrDefault("duration"), 2, 3)) return false;
                if (!Whole(act.GetValueOrDefault("day_index"), 1, act.GetInt("duration", 3))) return false;
                if (!Whole(act.GetValueOrDefault("last_applied_day"), 12, MaxDay)) return false;
                if (!MitigationIds.Contains(act.GetString("mitigation", ""))) return false;
                if (!Whole(act.GetValueOrDefault("mitigated_day"), 0, MaxDay)) return false;
                if (!act.TryGetValue("target_id", out var tid) || tid is not string) return false;
                if (!act.TryGetValue("target_name", out var tname) || tname is not string) return false;
                if (!Whole(act.GetValueOrDefault("escalation"), 0, 3)) return false;
            }

            if (!raw.TryGetValue("history", out var histObj) || histObj is not List<object> hist || hist.Count > MaxHistory) return false;
            foreach (var recObj in hist)
            {
                if (recObj is not Dictionary<string, object> rec || rec.Count != 5) return false;
                if (!CrisisIds.Contains(rec.GetString("id", ""))) return false;
                if (!Whole(rec.GetValueOrDefault("start_day"), 12, MaxDay) || !Whole(rec.GetValueOrDefault("end_day"), 12, MaxDay)) return false;
                if (!MitigationIds.Contains(rec.GetString("mitigation", ""))) return false;
                if (!Outcomes.Contains(rec.GetString("outcome", ""))) return false;
            }

            if (!raw.TryGetValue("mitigation_days", out var mdObj) || mdObj is not Dictionary<string, object> md || md.Count > 500) return false;
            foreach (var kv in md)
            {
                if (!int.TryParse(kv.Key, out int dk) || dk.ToString() != kv.Key || dk < 12 || dk > MaxDay) return false;
                if (!Whole(kv.Value, 0, 1000000)) return false;
            }
            return true;
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            if (!ValidState(rawObj)) return false;
            if (state != null && state.TryGetValue("cash_days", out var cdObj) && cdObj is Dictionary<string, object> cashDays)
            {
                int civil = state.GetDict("office").GetInt("day", 0);
                var md = (rawObj is Dictionary<string, object> raw) ? raw.GetDict("mitigation_days") : new Dictionary<string, object>();
                foreach (var bucket in new[] { "today", "previous" })
                {
                    int spent = cashDays.GetDict(bucket).GetInt("crisis_mitigation", 0);
                    if (spent == 0) continue;
                    if (rawObj is not Dictionary<string, object> r || r.Count == 0) return false;
                    int dNum = bucket == "today" ? civil : civil - 1;
                    if (dNum < 12 || spent != md.GetInt(dNum.ToString(), 0)) return false;
                }
            }
            return true;
        }

        public static Dictionary<string, object> ActiveCrisis(Dictionary<string, object> sim)
        {
            if (sim == null) return new Dictionary<string, object>();
            return sim.GetDict("crisis_director").GetDict("active");
        }

        public static bool IsActive(Dictionary<string, object> sim, string id = "")
        {
            var act = ActiveCrisis(sim);
            if (act.IsEmpty()) return false;
            return id == "" || act.GetString("id", "") == id;
        }

        public static double HeatwaveAmbientOffset(Dictionary<string, object> sim)
        {
            if (!IsActive(sim, "heatwave_grid")) return 0.0;
            var act = ActiveCrisis(sim);
            var spec = Cfg().GetDict("crises").GetDict("heatwave_grid");
            string mit = act.GetString("mitigation", "");
            if (mit == "emergency_cooling") return spec.GetDouble("mitigated_offset_c", 0.0);
            if (mit == "ups_prep") return spec.GetDouble("ups_offset_c", 0.0);
            return spec.GetDouble("ambient_offset_c", 0.0);
        }

        public static double ProductivityMultiplier(Dictionary<string, object> sim, string workerId = "")
        {
            if (!IsActive(sim, "key_burnout")) return 1.0;
            var act = ActiveCrisis(sim);
            string targetId = act.GetString("target_id", "");
            if (workerId != "" && targetId != "" && targetId != "founder" && workerId != targetId) return 1.0;
            if (workerId == "founder" && targetId != "founder") return 1.0;
            var spec = Cfg().GetDict("crises").GetDict("key_burnout");
            string mit = act.GetString("mitigation", "");
            if (mit == "retention_package") return 1.0;
            if (mit == "paid_rest") return act.GetInt("day_index", 1) == 1 ? spec.GetDouble("rest_mult", 1.0) : 1.0;
            return spec.GetDouble("slowdown_mult", 1.0);
        }

        private static bool HasShieldOrSpecialist(Dictionary<string, object> sim)
        {
            if (sim == null) return false;
            if (ShieldAlreadyPaid(sim)) return true;
            foreach (var p in SimEmployees(sim))
            {
                string role = p.GetString("role", "");
                if (role == "network" || role == "systems") return true;
            }
            return false;
        }

        private static bool ShieldAlreadyPaid(Dictionary<string, object> sim)
        {
            if (sim == null) return false;
            var res = sim.GetDict("subscribers").GetDict("resilience");
            return res.GetBool("shield", false) || ResilienceShieldActive(sim, sim.GetInt("day", 1));
        }

        private static bool HasUps(Dictionary<string, object> sim)
        {
            if (sim == null) return false;
            var racks = sim.GetDict("modular_racks").GetDict("racks");
            if (racks.IsEmpty()) return false;
            foreach (var rackObj in racks.Values)
            {
                if (rackObj is not Dictionary<string, object> rackData) continue;
                foreach (var modObj in rackData.GetDict("modules").Values)
                {
                    if (modObj is Dictionary<string, object> m
                        && m.GetString("type", "") == "ups_2u"
                        && m.GetBool("power", true)
                        && !m.GetBool("fault", false))
                        return true;
                }
            }
            return false;
        }

        private static bool PlantWellMaintained(Dictionary<string, object> sim)
        {
            if (sim == null) return false;
            var items = sim.GetDict("studio").GetDict("items");
            if (items.IsEmpty()) return false;
            int tracked = 0;
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> item) continue;
                string kind = item.GetString("kind", "");
                if (kind != "rack" && kind != "ac") continue;
                tracked += 1;
                if (EquipmentMaintenance.IsItemFaulted(sim, kv.Key, item) || EquipmentMaintenance.Condition(sim, kv.Key) < 75.0)
                    return false;
            }
            return tracked > 0;
        }

        private static Dictionary<string, object> PickBurnoutTarget(Dictionary<string, object> sim)
        {
            Dictionary<string, object> best = null;
            if (sim != null)
            {
                foreach (var p in SimEmployees(sim))
                {
                    if (p == null || p.Count == 0) continue;
                    if (best == null || p.GetInt("wage", 0) > best.GetInt("wage", 0))
                        best = p;
                }
            }
            if (best != null)
            {
                return new Dictionary<string, object>
                {
                    ["id"] = best.GetString("id", ""),
                    ["name"] = best.GetString("name", ""),
                };
            }
            string fname = sim?.GetDict("founder").GetString("name", "Kurucu") ?? "Kurucu";
            return new Dictionary<string, object> { ["id"] = "founder", ["name"] = fname };
        }

        private static void ApplyTeamStress(Dictionary<string, object> sim, double stressAdd, string targetId = "")
        {
            if (sim == null) return;
            var office = sim.GetDict("office");
            if (office.IsEmpty()) return;
            var workers = office.GetDict("crew").GetList("workers");
            var people = SimEmployees(sim);
            int touched = 0;
            int count = Math.Min(workers.Count, people.Count);
            for (int i = 0; i < count; i++)
            {
                if (people[i] == null || people[i].Count == 0) continue;
                if (targetId != "" && targetId != "founder" && people[i].GetString("id", "") != targetId) continue;
                if (workers[i] is not Dictionary<string, object> w) continue;
                if (!w.TryGetValue("needs", out var nObj) || nObj is not Dictionary<string, object> needs)
                {
                    needs = CrewNeeds.Seed();
                    w["needs"] = needs;
                }
                needs["stress"] = MathHelpers.Clampf((float)(needs.GetDouble("stress", 20.0) + stressAdd), 0f, 100f);
                touched += 1;
            }
            if (touched == 0 || targetId == "founder")
                office["founder_need"] = MathHelpers.Clampf((float)(office.GetDouble("founder_need", 0.0) + stressAdd), 0f, 100f);
        }

        private static void RelieveTargetStress(Dictionary<string, object> sim, string targetId, double stressRelief, double energyGain)
        {
            if (sim == null) return;
            var office = sim.GetDict("office");
            if (office.IsEmpty()) return;
            if (targetId == "founder")
            {
                office["founder_need"] = MathHelpers.Clampf((float)(office.GetDouble("founder_need", 0.0) - stressRelief), 0f, 100f);
                return;
            }
            var workers = office.GetDict("crew").GetList("workers");
            var people = SimEmployees(sim);
            int count = Math.Min(workers.Count, people.Count);
            for (int i = 0; i < count; i++)
            {
                if (people[i] == null || people[i].Count == 0 || people[i].GetString("id", "") != targetId) continue;
                if (workers[i] is not Dictionary<string, object> w) continue;
                if (!w.TryGetValue("needs", out var nObj) || nObj is not Dictionary<string, object> needs)
                {
                    needs = CrewNeeds.Seed();
                    w["needs"] = needs;
                }
                needs["stress"] = MathHelpers.Clampf((float)(needs.GetDouble("stress", 20.0) - stressRelief), 0f, 100f);
                needs["energy"] = MathHelpers.Clampf((float)(needs.GetDouble("energy", 80.0) + energyGain), 0f, 100f);
                return;
            }
        }

        private static void ApplyDailyEffects(Dictionary<string, object> sim, Dictionary<string, object> act)
        {
            string cid = act.GetString("id", "");
            int idx = MathHelpers.Clampi(act.GetInt("day_index", 1) - 1, 0, 2);
            string mit = act.GetString("mitigation", "");
            var cfg = Cfg().GetDict("crises");

            switch (cid)
            {
                case "ddos_siege":
                {
                    var spec = cfg.GetDict("ddos_siege");
                    bool shielded = mit == "shield_mitigate" || mit == "emergency_scrub" || ShieldAlreadyPaid(sim);
                    if (shielded)
                    {
                        sim["queue"] = sim.GetInt("queue", 0) + spec.GetInt("mitigated_queue", 0);
                        ApplyTeamStress(sim, spec.GetDouble("mitigated_stress", 0.0));
                        act["escalation"] = 0;
                    }
                    else
                    {
                        int qAdd = Convert.ToInt32(spec.GetList("queue_daily")[idx]);
                        double sAdd = Convert.ToDouble(spec.GetList("stress_daily")[idx]);
                        int tDrop = Convert.ToInt32(spec.GetList("trust_daily")[idx]);
                        int pDrop = Convert.ToInt32(spec.GetList("prepaid_sat_daily")[idx]);
                        sim["queue"] = sim.GetInt("queue", 0) + qAdd;
                        ApplyTeamStress(sim, sAdd);
                        sim["trust"] = Math.Max(0, sim.GetInt("trust", 0) - tDrop);

                        var active = sim.GetDict("subscribers").GetList("active");
                        var prepaidActive = sim.GetDict("prepaid_contracts").GetDict("active");
                        foreach (var rObj in active)
                        {
                            if (rObj is not Dictionary<string, object> row) continue;
                            string subId = row.GetString("id", "");
                            int hit = prepaidActive.ContainsKey(subId) ? pDrop : Math.Max(1, pDrop / 2);
                            row["satisfaction"] = MathHelpers.Clampi(row.GetInt("satisfaction", 70) - hit, 0, 100);
                        }
                        act["escalation"] = idx + 1;
                    }
                    break;
                }
                case "heatwave_grid":
                {
                    var spec = cfg.GetDict("heatwave_grid");
                    double baseWear = Convert.ToDouble(spec.GetList("wear_minutes_daily")[idx]);
                    bool mitigated = mit == "ups_prep" || mit == "emergency_cooling";
                    bool hasUps = HasUps(sim);
                    double wear = mitigated ? baseWear * spec.GetDouble("mitigated_wear_factor", 0.25) : (hasUps ? baseWear * 0.5 : baseWear);
                    var items = sim.GetDict("studio").GetDict("items");
                    foreach (var kv in items)
                    {
                        if (kv.Value is not Dictionary<string, object> item) continue;
                        string kind = item.GetString("kind", "");
                        if (kind != "rack" && kind != "ac") continue;
                        if (!CompanyInventory.PlayerId(kv.Key)) continue;
                        CompanyInventory.Credit(sim, kv.Key, wear);
                    }
                    act["escalation"] = mitigated ? 0 : idx + 1;
                    break;
                }
                case "key_burnout":
                {
                    string targetId = act.GetString("target_id", "founder");
                    if (mit == "retention_package" || mit == "paid_rest")
                    {
                        act["escalation"] = 0;
                    }
                    else
                    {
                        if (act.GetInt("day_index", 1) == 1)
                            ApplyTeamStress(sim, 12.0, targetId);
                        act["escalation"] = act.GetInt("day_index", 1);
                    }
                    break;
                }
            }
        }

        private static void ResolveCrisis(Dictionary<string, object> sim, Dictionary<string, object> act, int endDay)
        {
            string cid = act.GetString("id", "");
            string mit = act.GetString("mitigation", "");
            string outcome = (mit != "" && mit != "hold_firm") ? "mitigated" : "survived";
            if (cid == "key_burnout")
            {
                var spec = Cfg().GetDict("crises").GetDict("key_burnout");
                if (mit == "retention_package" || mit == "paid_rest")
                {
                    outcome = "retained";
                }
                else
                {
                    sim["trust"] = Math.Max(0, sim.GetInt("trust", 0) - spec.GetInt("hold_trust_hit", 0));
                    ApplyTeamStress(sim, spec.GetDouble("hold_stress_hit", 0.0));
                    string targetId = act.GetString("target_id", "founder");
                    if (targetId != "" && targetId != "founder" && SimDismiss(sim, targetId))
                    {
                        outcome = "departed";
                    }
                    else
                    {
                        ApplyTeamStress(sim, 10.0, targetId);
                        outcome = "morale_hit";
                    }
                }
            }
            var cd = (Dictionary<string, object>)sim["crisis_director"];
            var hist = cd.GetList("history");
            hist.Add(new Dictionary<string, object>
            {
                ["id"] = cid,
                ["start_day"] = act.GetInt("start_day", endDay),
                ["end_day"] = endDay,
                ["mitigation"] = mit,
                ["outcome"] = outcome,
            });
            while (hist.Count > MaxHistory) hist.RemoveAt(0);
            cd["history"] = hist;
            cd["active"] = new Dictionary<string, object>();
        }

        public static bool TriggerCrisis(Dictionary<string, object> sim, string crisisId, int day = -1)
        {
            if (sim == null || !CrisisIds.Contains(crisisId)) return false;
            int d = day > 0 ? Math.Max(1, day) : MacroEconomy.CivilDay(sim);
            var spec = Cfg().GetDict("crises").GetDict(crisisId);
            if (d < spec.GetInt("min_day", 12)) return false;

            if (!sim.TryGetValue("crisis_director", out var cdObj) || cdObj is not Dictionary<string, object> cd || cd.IsEmpty())
            {
                cd = Initial();
                sim["crisis_director"] = cd;
            }
            if (!cd.GetDict("active").IsEmpty()) return false;

            var target = crisisId == "key_burnout"
                ? PickBurnoutTarget(sim)
                : new Dictionary<string, object> { ["id"] = "", ["name"] = "" };

            var act = new Dictionary<string, object>
            {
                ["id"] = crisisId,
                ["start_day"] = d,
                ["duration"] = spec.GetInt("duration", 2),
                ["day_index"] = 1,
                ["last_applied_day"] = d,
                ["mitigation"] = "",
                ["mitigated_day"] = 0,
                ["target_id"] = target.GetString("id", ""),
                ["target_name"] = target.GetString("name", ""),
                ["escalation"] = 1,
            };
            cd["active"] = act;
            cd["last_day"] = Math.Max(cd.GetInt("last_day", 0), d);
            ApplyDailyEffects(sim, act);
            return true;
        }

        public static Dictionary<string, object> SyncDay(Dictionary<string, object> sim, int day = -1)
        {
            if (sim == null) return Snapshot(null);
            int d = day > 0 ? Math.Max(1, day) : MacroEconomy.CivilDay(sim);
            if (d < 12) return Snapshot(sim);

            bool hasBook = sim.TryGetValue("crisis_director", out var cdObj) && cdObj is Dictionary<string, object> cd && !cd.IsEmpty();
            if (hasBook)
            {
                var book = (Dictionary<string, object>)sim["crisis_director"];
                var act = book.GetDict("active");
                if (!act.IsEmpty())
                {
                    while (act.GetInt("last_applied_day", d) < d)
                    {
                        int nextD = act.GetInt("last_applied_day", d) + 1;
                        if (act.GetInt("day_index", 1) >= act.GetInt("duration", 2))
                        {
                            ResolveCrisis(sim, act, nextD - 1);
                            book["last_day"] = Math.Max(book.GetInt("last_day", 0), nextD - 1);
                            break;
                        }
                        act["day_index"] = act.GetInt("day_index", 1) + 1;
                        act["last_applied_day"] = nextD;
                        book["last_day"] = Math.Max(book.GetInt("last_day", 0), nextD);
                        ApplyDailyEffects(sim, act);
                    }
                }
            }

            var sched = Cfg().GetDict("crisis_schedule");
            int firstDay = sched.GetInt("first_crisis_day", 14);
            int interval = sched.GetInt("interval_days", 10);
            var order = sched.GetList("order");
            if (sim.GetInt("phase", 0) == 8 && sim.GetBool("product", false) && d >= firstDay && MathHelpers.PosMod(d - firstDay, interval) == 0)
            {
                int lastSeen = hasBook ? ((Dictionary<string, object>)sim["crisis_director"]).GetInt("last_day", 0) : 0;
                if (lastSeen < d && ActiveCrisis(sim).IsEmpty() && order.Count > 0)
                {
                    int idx = MathHelpers.PosMod((d - firstDay) / interval, order.Count);
                    TriggerCrisis(sim, order[idx]?.ToString() ?? "", d);
                }
            }
            return Snapshot(sim);
        }

        public static List<Dictionary<string, object>> MitigationOptions(Dictionary<string, object> sim)
        {
            var act = ActiveCrisis(sim);
            var outList = new List<Dictionary<string, object>>();
            if (act.IsEmpty()) return outList;

            string cid = act.GetString("id", "");
            string currentMit = act.GetString("mitigation", "");
            var mits = Cfg().GetDict("crises").GetDict(cid).GetDict("mitigations");
            int cash = sim?.GetInt("cash", 0) ?? 0;

            foreach (var kv in mits)
            {
                string optId = kv.Key;
                if (kv.Value is not Dictionary<string, object> m) continue;
                int cost = m.GetInt("cost", 0);
                bool enabled = true;
                string reason = "";
                if (currentMit != "" && currentMit != "hold_firm")
                {
                    enabled = false;
                    reason = "already_mitigated";
                }
                else if (currentMit == optId)
                {
                    enabled = false;
                    reason = "chosen";
                }
                if (enabled)
                {
                    if (optId == "shield_mitigate")
                    {
                        if (ShieldAlreadyPaid(sim)) cost = 0;
                        else if (!HasShieldOrSpecialist(sim))
                        {
                            enabled = false;
                            reason = "requires_shield";
                        }
                    }
                    else if (optId == "ups_prep")
                    {
                        if (!HasUps(sim) && !PlantWellMaintained(sim))
                        {
                            enabled = false;
                            reason = "requires_ups";
                        }
                    }
                }
                if (enabled && cost > 0 && cash < cost)
                {
                    enabled = false;
                    reason = "cash";
                }
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = optId,
                    ["cost"] = cost,
                    ["label_tr"] = m.GetString("label_tr", ""),
                    ["label_en"] = m.GetString("label_en", ""),
                    ["desc_tr"] = m.GetString("desc_tr", ""),
                    ["desc_en"] = m.GetString("desc_en", ""),
                    ["enabled"] = enabled,
                    ["reason"] = reason,
                    ["chosen"] = currentMit == optId,
                });
            }
            return outList;
        }

        public static Dictionary<string, object> ApplyMitigation(Dictionary<string, object> sim, string optionId)
        {
            var act = ActiveCrisis(sim);
            if (act.IsEmpty())
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "no_crisis" };

            Dictionary<string, object> selected = null;
            foreach (var opt in MitigationOptions(sim))
            {
                if (opt.GetString("id", "") == optionId) { selected = opt; break; }
            }
            if (selected == null)
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "invalid" };
            if (!selected.GetBool("enabled", false))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = selected.GetString("reason", "") };

            int cost = selected.GetInt("cost", 0);
            int d = MacroEconomy.CivilDay(sim);
            if (cost > 0)
            {
                sim["cash"] = sim.GetInt("cash", 0) - cost;
                SimRecordCash(sim, "crisis_mitigation", cost);
                var cd = (Dictionary<string, object>)sim["crisis_director"];
                var md = cd.GetDict("mitigation_days");
                string dk = d.ToString();
                md[dk] = md.GetInt(dk, 0) + cost;
                cd["mitigation_days"] = md;
            }
            act["mitigation"] = optionId;
            act["mitigated_day"] = d;
            if (optionId != "hold_firm") act["escalation"] = 0;
            if (act.GetString("id", "") == "key_burnout")
            {
                string targetId = act.GetString("target_id", "founder");
                if (optionId == "retention_package") RelieveTargetStress(sim, targetId, 25.0, 20.0);
                else if (optionId == "paid_rest") RelieveTargetStress(sim, targetId, 18.0, 15.0);
            }
            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["cost"] = cost,
                ["option"] = optionId,
                ["crisis"] = act.GetString("id", ""),
            };
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim)
        {
            var act = ActiveCrisis(sim);
            bool hasAct = !act.IsEmpty();
            var viewAct = new Dictionary<string, object>();
            if (hasAct)
            {
                string cid = act.GetString("id", "");
                var spec = Cfg().GetDict("crises").GetDict(cid);
                viewAct = act.Duplicate(true);
                viewAct["label_tr"] = spec.GetString("label_tr", "");
                viewAct["label_en"] = spec.GetString("label_en", "");
                viewAct["desc_tr"] = spec.GetString("desc_tr", "");
                viewAct["desc_en"] = spec.GetString("desc_en", "");
                string mit = act.GetString("mitigation", "");
                viewAct["mitigated"] = mit != "" && mit != "hold_firm";
            }
            var hist = new List<object>();
            if (sim != null)
            {
                foreach (var obj in sim.GetDict("crisis_director").GetList("history"))
                    hist.Add(obj is Dictionary<string, object> hd ? (object)hd.Duplicate(true) : obj);
            }
            return new Dictionary<string, object>
            {
                ["has_active"] = hasAct,
                ["active"] = viewAct,
                ["options"] = hasAct ? MitigationOptions(sim) : new List<Dictionary<string, object>>(),
                ["history"] = hist,
                ["heatwave_offset"] = HeatwaveAmbientOffset(sim),
                ["productivity_mult"] = ProductivityMultiplier(sim),
            };
        }
    }
}
