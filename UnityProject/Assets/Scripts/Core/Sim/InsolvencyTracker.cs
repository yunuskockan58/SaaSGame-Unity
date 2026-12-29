using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class InsolvencyTracker
    {
        public const int MaxDistressDays = 25;
        public const int YellowEnd = 10;
        public const int OrangeEnd = 20;
        public const int RecoveryDays = 2;
        public const int DistressLiquidityFloor = -500;
        public const double ResignStressThreshold = 55.0;
        public const int OrangeWarnDays = 3;
        public const int RedWarnDays = 2;
        public const int MaxDay = 1000002;
        public const int MaxMoney = int.MaxValue;
        public const int MaxSubs = 100000;
        public const int MaxResigned = 20;

        public static readonly List<string> CauseCodes = new List<string>
        {
            "unpaid_wages",
            "overdue_loan",
            "calendar_debt",
            "tax_arrears",
            "sla_arrears",
            "power_arrears",
            "prepaid_arrears",
            "staff_resignations",
        };

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, string, bool> SimResign = (_, _) => false;

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        private static Dictionary<string, object> Initial() => new Dictionary<string, object>
        {
            ["schema"] = 1,
            ["days_in_distress"] = 0,
            ["recovery_streak"] = 0,
            ["last_day"] = 0,
            ["recovered_day"] = 0,
            ["peak_cash"] = 0,
            ["peak_subscribers"] = 0,
            ["resignation_warnings"] = new Dictionary<string, object>(),
            ["resigned_names"] = new List<object>(),
            ["bankrupt"] = false,
            ["bankrupt_day"] = 0,
            ["causes"] = new List<object>(),
        };

        public static Dictionary<string, object> Seed() => Initial();

        public static bool ValidState(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            if (raw.Count == 0) return true;
            if (raw.Count != 12 || !Whole(raw.GetValueOrDefault("schema"), 1, 1)) return false;
            if (!Whole(raw.GetValueOrDefault("days_in_distress"), 0, MaxDistressDays)) return false;
            if (!Whole(raw.GetValueOrDefault("recovery_streak"), 0, RecoveryDays)) return false;
            if (!Whole(raw.GetValueOrDefault("last_day"), 0, MaxDay)) return false;
            if (!Whole(raw.GetValueOrDefault("recovered_day"), 0, MaxDay)) return false;
            if (!Whole(raw.GetValueOrDefault("peak_cash"), 0, MaxMoney)) return false;
            if (!Whole(raw.GetValueOrDefault("peak_subscribers"), 0, MaxSubs)) return false;
            if (!raw.TryGetValue("bankrupt", out var bObj) || bObj is not bool bankrupt) return false;
            if (!Whole(raw.GetValueOrDefault("bankrupt_day"), 0, MaxDay)) return false;
            if (bankrupt && raw.GetInt("days_in_distress", 0) < MaxDistressDays) return false;
            if (!bankrupt && raw.GetInt("bankrupt_day", 0) != 0) return false;

            if (!raw.TryGetValue("resignation_warnings", out var rwObj) || rwObj is not Dictionary<string, object> rw || rw.Count > 64)
                return false;
            foreach (var kv in rw)
            {
                if (!Hiring.ValidId(kv.Key) || !Whole(kv.Value, 1, 10)) return false;
            }

            if (!raw.TryGetValue("resigned_names", out var rnObj) || rnObj is not List<object> rn || rn.Count > MaxResigned)
                return false;
            foreach (var item in rn)
            {
                if (item is not string name || name.Length == 0 || name.Length > 80) return false;
            }

            if (!raw.TryGetValue("causes", out var cObj) || cObj is not List<object> causes || causes.Count > CauseCodes.Count)
                return false;
            var seen = new HashSet<string>();
            foreach (var c in causes)
            {
                if (c is not string cs || !CauseCodes.Contains(cs) || !seen.Add(cs)) return false;
            }
            return true;
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null) => ValidState(rawObj);

        private static Dictionary<string, object> State(Dictionary<string, object> sim)
        {
            if (sim == null || !sim.TryGetValue("insolvency", out var obj) || obj is not Dictionary<string, object> d)
                return new Dictionary<string, object>();
            return d;
        }

        public static string StageForDays(int days, bool bankrupt = false)
        {
            if (bankrupt) return "bankrupt";
            if (days <= 0) return "none";
            if (days <= YellowEnd) return "yellow";
            if (days <= OrangeEnd) return "orange";
            return "red";
        }

        public static string Stage(Dictionary<string, object> sim)
        {
            var st = State(sim);
            if (st.IsEmpty()) return "none";
            return StageForDays(st.GetInt("days_in_distress", 0), st.GetBool("bankrupt", false));
        }

        public static bool IsBankrupt(Dictionary<string, object> sim)
        {
            var st = State(sim);
            return !st.IsEmpty() && st.GetBool("bankrupt", false);
        }

        public static string ExpansionBlockReason(Dictionary<string, object> sim)
        {
            string tier = Stage(sim);
            return (tier == "orange" || tier == "red" || tier == "bankrupt") ? "insolvency_freeze" : "";
        }

        public static double StressBoost(Dictionary<string, object> sim)
        {
            return Stage(sim) switch
            {
                "yellow" => 12.0,
                "orange" => 22.0,
                "red" or "bankrupt" => 35.0,
                _ => 0.0,
            };
        }

        private static int CivilDay(Dictionary<string, object> sim)
        {
            if (sim == null) return 1;
            var office = sim.GetDict("office");
            if (!office.IsEmpty())
                return Math.Max(1, office.GetInt("day", sim.GetInt("day", 1)));
            return Math.Max(1, sim.GetInt("day", 1));
        }

        private static (int cash, int subscribers) HistoricalPeaks(Dictionary<string, object> sim)
        {
            int maxCash = Math.Max(0, sim.GetInt("cash", 0));
            int maxSubs = GrowthHistory.ActiveSubscribers(sim);
            if (sim.TryGetValue("growth_history", out var histObj) && histObj is List<object> hist)
            {
                foreach (var ptObj in hist)
                {
                    if (ptObj is Dictionary<string, object> pt)
                    {
                        maxCash = Math.Max(maxCash, pt.GetInt("cash", 0));
                        maxSubs = Math.Max(maxSubs, pt.GetInt("subscribers", 0));
                    }
                }
            }
            return (maxCash, maxSubs);
        }

        private static List<object> CollectCauses(Dictionary<string, object> health, List<object> resignedNames)
        {
            var outList = new List<object>();
            if (health.GetInt("wages_due", 0) > 0) outList.Add("unpaid_wages");
            if (health.GetInt("loan_overdue", 0) > 0 || health.GetBool("loan_default", false)) outList.Add("overdue_loan");
            if (health.GetInt("calendar_due", 0) > 0) outList.Add("calendar_debt");
            if (health.GetInt("tax_due", 0) > 0) outList.Add("tax_arrears");
            if (health.GetInt("sla_due", 0) > 0) outList.Add("sla_arrears");
            if (health.GetInt("power_due", 0) > 0) outList.Add("power_arrears");
            if (health.GetInt("prepaid_due", 0) > 0) outList.Add("prepaid_arrears");
            if (resignedNames.Count > 0) outList.Add("staff_resignations");
            return outList;
        }

        private static void ApplyDistressStress(Dictionary<string, object> sim, string tier)
        {
            if (sim == null) return;
            var office = sim.GetDict("office");
            if (office.IsEmpty()) return;
            double stressAdd = tier == "yellow" ? 4.0 : (tier == "orange" ? 7.0 : 11.0);
            var workers = office.GetDict("crew").GetList("workers");
            var people = SimEmployees(sim);
            int touched = 0;
            int count = Math.Min(workers.Count, people.Count);
            for (int i = 0; i < count; i++)
            {
                if (people[i] == null || people[i].Count == 0) continue;
                if (workers[i] is not Dictionary<string, object> w) continue;
                if (!w.TryGetValue("needs", out var nObj) || nObj is not Dictionary<string, object> needs)
                {
                    needs = CrewNeeds.Seed();
                    w["needs"] = needs;
                }
                needs["stress"] = MathHelpers.Clampf((float)(needs.GetDouble("stress", 20.0) + stressAdd), 0f, 100f);
                touched += 1;
            }
            if (touched == 0)
                office["founder_need"] = MathHelpers.Clampf((float)(office.GetDouble("founder_need", 0.0) + stressAdd), 0f, 100f);
        }

        private static double WorkerStress(Dictionary<string, object> sim, int slotIdx)
        {
            if (sim == null) return 20.0;
            var workers = sim.GetDict("office").GetDict("crew").GetList("workers");
            if (slotIdx >= 0 && slotIdx < workers.Count
                && workers[slotIdx] is Dictionary<string, object> w
                && w.TryGetValue("needs", out var nObj) && nObj is Dictionary<string, object> needs)
                return Math.Clamp(needs.GetDouble("stress", 20.0), 0.0, 100.0);
            return 20.0;
        }

        private static Dictionary<string, object> PickResignationCandidate(Dictionary<string, object> sim)
        {
            var people = SimEmployees(sim);
            string leadId = sim.GetDict("ceo_policies").GetString("lead_id", "");
            var nonKeyPool = new List<Dictionary<string, object>>();
            var fallbackPool = new List<Dictionary<string, object>>();

            for (int i = 0; i < people.Count; i++)
            {
                var e = people[i];
                if (e == null || e.Count == 0) continue;
                string eid = e.GetString("id", "");
                string role = e.GetString("role", "");
                bool isPromoted = e.GetInt("promotion", 0) > 0;
                bool isLead = leadId != "" && eid == leadId;
                if (isPromoted || isLead) continue;
                double stress = WorkerStress(sim, i);
                var entry = new Dictionary<string, object>
                {
                    ["id"] = eid,
                    ["name"] = e.GetString("name", eid),
                    ["role"] = role,
                    ["slot"] = i,
                    ["stress"] = stress,
                    ["skill"] = e.GetInt("skill", 70),
                };
                if (role == "support" || role == "sales" || role == "network") nonKeyPool.Add(entry);
                else fallbackPool.Add(entry);
            }

            var pool = nonKeyPool.Count > 0 ? nonKeyPool : fallbackPool;
            if (pool.Count == 0) return new Dictionary<string, object>();
            var best = pool[0];
            foreach (var item in pool)
            {
                double iStress = item.GetDouble("stress", 0.0);
                double bStress = best.GetDouble("stress", 0.0);
                if (iStress > bStress + 0.001)
                    best = item;
                else if (MathHelpers.IsEqualApprox(iStress, bStress) && item.GetInt("skill", 0) < best.GetInt("skill", 0))
                    best = item;
            }
            return best;
        }

        private static void PruneWarnings(Dictionary<string, object> sim, Dictionary<string, object> warnings)
        {
            var activeIds = new HashSet<string>();
            foreach (var e in SimEmployees(sim))
                if (e != null && e.Count > 0) activeIds.Add(e.GetString("id", ""));
            foreach (var k in warnings.Keys.ToList())
                if (!activeIds.Contains(k)) warnings.Remove(k);
        }

        private static void ProcessResignationRisk(Dictionary<string, object> sim, Dictionary<string, object> st, string tier, int wagesDue)
        {
            var warnings = st.GetDict("resignation_warnings");
            PruneWarnings(sim, warnings);
            if (wagesDue <= 0)
            {
                warnings.Clear();
                return;
            }
            var cand = PickResignationCandidate(sim);
            if (cand.IsEmpty()) return;
            double effectiveStress = cand.GetDouble("stress", 0.0) + StressBoost(sim);
            if (effectiveStress < ResignStressThreshold) return;

            string empId = cand.GetString("id", "");
            string empName = cand.GetString("name", "");
            int prevDays = warnings.GetInt(empId, 0);
            int requiredWarn = tier == "red" ? RedWarnDays : OrangeWarnDays;
            if (prevDays >= requiredWarn)
            {
                if (SimResign(sim, empId))
                {
                    warnings.Remove(empId);
                    var resigned = st.GetList("resigned_names");
                    resigned.Add(empName);
                    while (resigned.Count > MaxResigned) resigned.RemoveAt(0);
                    st["resigned_names"] = resigned;
                }
            }
            else
            {
                warnings[empId] = prevDays + 1;
            }
        }

        public static Dictionary<string, object> SyncDay(Dictionary<string, object> sim, int day = -1)
        {
            if (sim == null || sim.GetInt("phase", 0) > 9 || sim.GetDict("office").IsEmpty())
                return Snapshot(sim);
            int d = day > 0 ? Math.Max(1, day) : CivilDay(sim);
            bool hasBook = sim.TryGetValue("insolvency", out var invObj) && invObj is Dictionary<string, object> inv && !inv.IsEmpty();
            if (hasBook && ((Dictionary<string, object>)sim["insolvency"]).GetBool("bankrupt", false))
            {
                sim.GetDict("office")["speed"] = 0;
                return Snapshot(sim);
            }
            if (hasBook && d <= ((Dictionary<string, object>)sim["insolvency"]).GetInt("last_day", 0))
                return Snapshot(sim);

            var h = FinanceSummary.Health(sim);
            int cash = sim.GetInt("cash", 0);
            int debt = h.GetInt("debt", 0);
            int netLiq = cash - debt;
            bool inDistress = debt > 0 && (netLiq < DistressLiquidityFloor || cash == 0);
            bool healthyLiq = netLiq >= 0;
            bool isWeekend = CalendarLedger.IsWeekend(d);

            if (!hasBook)
            {
                if (!inDistress || isWeekend) return Snapshot(sim);
                var init = Initial();
                var (peakCash, peakSubs) = HistoricalPeaks(sim);
                init["peak_cash"] = peakCash;
                init["peak_subscribers"] = peakSubs;
                sim["insolvency"] = init;
            }

            var st = (Dictionary<string, object>)sim["insolvency"];
            st["peak_cash"] = Math.Max(st.GetInt("peak_cash", 0), cash);
            st["peak_subscribers"] = Math.Max(st.GetInt("peak_subscribers", 0), GrowthHistory.ActiveSubscribers(sim));
            st["last_day"] = d;
            if (isWeekend) return Snapshot(sim);

            if (inDistress)
            {
                st["recovery_streak"] = 0;
                int days = Math.Min(MaxDistressDays, st.GetInt("days_in_distress", 0) + 1);
                st["days_in_distress"] = days;
                string tier = StageForDays(days, false);
                ApplyDistressStress(sim, tier);
                if (tier == "orange") sim["trust"] = Math.Max(0, sim.GetInt("trust", 0) - 1);
                else if (tier == "red") sim["trust"] = Math.Max(0, sim.GetInt("trust", 0) - 2);
                if (tier == "orange" || tier == "red")
                    ProcessResignationRisk(sim, st, tier, h.GetInt("wages_due", 0));
                st["causes"] = CollectCauses(h, st.GetList("resigned_names"));
                if (days >= MaxDistressDays)
                {
                    st["bankrupt"] = true;
                    st["bankrupt_day"] = d;
                    sim.GetDict("office")["speed"] = 0;
                }
            }
            else if (healthyLiq)
            {
                PruneWarnings(sim, st.GetDict("resignation_warnings"));
                if (st.GetInt("days_in_distress", 0) > 0)
                {
                    int streak = Math.Min(RecoveryDays, st.GetInt("recovery_streak", 0) + 1);
                    st["recovery_streak"] = streak;
                    if (streak >= RecoveryDays)
                    {
                        st["days_in_distress"] = 0;
                        st["recovery_streak"] = 0;
                        st["recovered_day"] = d;
                        st["resignation_warnings"] = new Dictionary<string, object>();
                        st["causes"] = new List<object>();
                    }
                }
                else
                {
                    st["recovery_streak"] = 0;
                }
            }
            else
            {
                st["recovery_streak"] = 0;
                if (h.GetInt("wages_due", 0) == 0)
                    st["resignation_warnings"] = new Dictionary<string, object>();
            }
            return Snapshot(sim);
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim)
        {
            var st = State(sim);
            int days = st.GetInt("days_in_distress", 0);
            bool bankrupt = st.GetBool("bankrupt", false);
            string tier = StageForDays(days, bankrupt);
            int curDay = CivilDay(sim);
            var h = sim != null
                ? FinanceSummary.Health(sim)
                : new Dictionary<string, object> { ["cash"] = 0, ["debt"] = 0, ["wages_due"] = 0 };
            int cash = h.GetInt("cash", 0);
            int debt = h.GetInt("debt", 0);
            var warnings = !st.IsEmpty() ? st.GetDict("resignation_warnings").Duplicate(false) : new Dictionary<string, object>();
            var warnedNames = new List<object>();
            if (sim != null && !warnings.IsEmpty())
            {
                foreach (var e in SimEmployees(sim))
                    if (e != null && e.Count > 0 && warnings.ContainsKey(e.GetString("id", "")))
                        warnedNames.Add(e.GetString("name", ""));
            }
            int currentSubs = sim != null ? GrowthHistory.ActiveSubscribers(sim) : 0;
            int peakCash = !st.IsEmpty() ? st.GetInt("peak_cash", cash) : cash;
            int peakSubs = !st.IsEmpty() ? st.GetInt("peak_subscribers", currentSubs) : currentSubs;
            int recoveredDay = st.GetInt("recovered_day", 0);

            return new Dictionary<string, object>
            {
                ["active"] = days > 0 || bankrupt,
                ["stage"] = tier,
                ["days_in_distress"] = days,
                ["days_remaining"] = Math.Max(0, MaxDistressDays - days),
                ["max_days"] = MaxDistressDays,
                ["recovery_streak"] = st.GetInt("recovery_streak", 0),
                ["recovery_required"] = RecoveryDays,
                ["recovered_day"] = recoveredDay,
                ["just_recovered"] = recoveredDay == curDay && days == 0 && !bankrupt,
                ["bankrupt"] = bankrupt,
                ["bankrupt_day"] = st.GetInt("bankrupt_day", 0),
                ["expansion_locked"] = ExpansionBlockReason(sim) != "",
                ["stress_boost"] = StressBoost(sim),
                ["net_liquidity"] = cash - debt,
                ["debt"] = debt,
                ["wages_due"] = h.GetInt("wages_due", 0),
                ["peak_cash"] = peakCash,
                ["peak_subscribers"] = peakSubs,
                ["resignation_warnings"] = warnings,
                ["warned_names"] = warnedNames,
                ["resigned_names"] = !st.IsEmpty() ? new List<object>(st.GetList("resigned_names")) : new List<object>(),
                ["causes"] = !st.IsEmpty() ? new List<object>(st.GetList("causes")) : new List<object>(),
                ["day"] = curDay,
            };
        }

        public static Dictionary<string, object> Summary(Dictionary<string, object> sim)
        {
            var snap = Snapshot(sim);
            return new Dictionary<string, object>
            {
                ["day"] = snap.GetInt("day", 1),
                ["bankrupt"] = snap.GetBool("bankrupt", false),
                ["bankrupt_day"] = snap.GetInt("bankrupt_day", 0),
                ["stage"] = snap.GetString("stage", "none"),
                ["days_in_distress"] = snap.GetInt("days_in_distress", 0),
                ["days_remaining"] = snap.GetInt("days_remaining", MaxDistressDays),
                ["peak_cash"] = snap.GetInt("peak_cash", 0),
                ["peak_subscribers"] = snap.GetInt("peak_subscribers", 0),
                ["resigned_names"] = snap["resigned_names"],
                ["warned_names"] = snap["warned_names"],
                ["causes"] = snap["causes"],
                ["net_liquidity"] = snap.GetInt("net_liquidity", 0),
                ["debt"] = snap.GetInt("debt", 0),
            };
        }
    }
}
