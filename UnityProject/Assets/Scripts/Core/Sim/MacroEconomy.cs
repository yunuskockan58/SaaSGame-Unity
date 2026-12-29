using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class MacroEconomy
    {
        public const string Source = "Data/macro_economy_catalog.json";
        public static readonly List<string> Climates = new List<string> { "normal", "boom", "recession", "energy_shock" };
        public const int MaxDay = 1000002;
        public const int MaxHistory = 40;

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        public static bool ValidCatalog(object raw)
        {
            if (raw is not Dictionary<string, object> dict || dict.GetInt("schema", 0) != 1) return false;
            if (!Whole(dict.GetOrDefault("first_shift_day"), 12, 100) || !Whole(dict.GetOrDefault("lead_signal_days"), 1, 7)) return false;
            if (dict.GetOrDefault("cycle_order") is not List<object> order || order.Count != 4) return false;
            if (dict.GetOrDefault("climates") is not Dictionary<string, object> climates || climates.Count != 4) return false;
            foreach (var cid in Climates)
            {
                if (!climates.TryGetValue(cid, out var cObj) || cObj is not Dictionary<string, object> c) return false;
                if (!Whole(c.GetOrDefault("duration"), 10, 15)) return false;
                if (!c.ContainsKey("demand_mult") || !c.ContainsKey("support_mult") || !c.ContainsKey("energy_mult")) return false;
                if (string.IsNullOrEmpty(c.GetString("label_tr", "")) || string.IsNullOrEmpty(c.GetString("label_en", ""))) return false;
            }
            return true;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(parsed)) throw new InvalidOperationException("Invalid Data/macro_economy_catalog.json");
                _cache = parsed;
            }
            return _cache;
        }

        public static Dictionary<string, object> Catalog() => Cfg().Duplicate(true);

        private static Dictionary<string, object> Initial()
        {
            return new Dictionary<string, object>
            {
                { "schema", 1 },
                { "climate", "normal" },
                { "cycle_day", 1 },
                { "cycle_start", 1 },
                { "cycle_end", 11 },
                { "last_day", 1 },
                { "history", new List<object>() }
            };
        }

        public static Dictionary<string, object> Seed() => Initial();

        public static bool ValidState(object raw)
        {
            if (raw is not Dictionary<string, object> dict) return false;
            if (dict.Count == 0) return true;
            if (dict.Count != 7 || !Whole(dict.GetOrDefault("schema"), 1, 1)) return false;
            if (!Climates.Contains(dict.GetString("climate", ""))) return false;
            if (!Whole(dict.GetOrDefault("cycle_day"), 1, 100)
                || !Whole(dict.GetOrDefault("cycle_start"), 1, MaxDay)
                || !Whole(dict.GetOrDefault("cycle_end"), 1, MaxDay)) return false;
            if (dict.GetInt("cycle_end", 0) < dict.GetInt("cycle_start", 0)) return false;
            if (!Whole(dict.GetOrDefault("last_day"), 1, MaxDay)) return false;
            if (dict.GetOrDefault("history") is not List<object> hist || hist.Count > MaxHistory) return false;
            foreach (var entry in hist)
            {
                if (entry is not Dictionary<string, object> ed || ed.Count != 3) return false;
                if (!Whole(ed.GetOrDefault("day"), 1, MaxDay)) return false;
                if (!Climates.Contains(ed.GetString("from", "")) || !Climates.Contains(ed.GetString("to", ""))) return false;
            }
            return true;
        }

        public static bool ValidSave(object raw, Dictionary<string, object> state = null) => ValidState(raw);

        public static int CivilDay(Dictionary<string, object> sim)
        {
            if (sim == null) return 1;
            var office = sim.GetDict("office");
            if (office.Count > 0) return Math.Max(1, office.GetInt("day", sim.GetInt("day", 1)));
            return Math.Max(1, sim.GetInt("day", 1));
        }

        public static Dictionary<string, object> ScheduleForDay(int day)
        {
            var cfg = Cfg();
            var d = Math.Max(1, day);
            var firstShift = cfg.GetInt("first_shift_day", 12);
            var lead = cfg.GetInt("lead_signal_days", 3);
            var order = cfg.GetList("cycle_order");
            var climates = cfg.GetDict("climates");
            if (d < firstShift)
            {
                var nextId = order[0].ToString();
                var daysUntil = firstShift - d;
                return new Dictionary<string, object>
                {
                    { "climate", "normal" },
                    { "cycle_start", 1 },
                    { "cycle_end", firstShift - 1 },
                    { "cycle_day", d },
                    { "cycle_length", firstShift - 1 },
                    { "next_climate", nextId },
                    { "next_start", firstShift },
                    { "days_until_shift", daysUntil },
                    { "forecast_active", daysUntil <= lead }
                };
            }
            var totalPeriod = 0;
            foreach (var cidObj in order) totalPeriod += climates.GetDict(cidObj.ToString()).GetInt("duration", 12);
            var offset = d - firstShift;
            var cycleIndex = offset / totalPeriod;
            var inPeriod = MathHelpers.PosMod(offset, totalPeriod);
            var cursor = 0;
            var chosenIdx = 0;
            var chosenStart = firstShift + cycleIndex * totalPeriod;
            var chosenDur = 12;
            for (int i = 0; i < order.Count; i++)
            {
                var cidStr = order[i].ToString();
                var dur = climates.GetDict(cidStr).GetInt("duration", 12);
                if (inPeriod < cursor + dur)
                {
                    chosenIdx = i;
                    chosenStart = firstShift + cycleIndex * totalPeriod + cursor;
                    chosenDur = dur;
                    break;
                }
                cursor += dur;
            }
            var cid = order[chosenIdx].ToString();
            var nextCid = order[(chosenIdx + 1) % order.Count].ToString();
            var cycleEnd = chosenStart + chosenDur - 1;
            var nextStart = cycleEnd + 1;
            var daysUntilShift = nextStart - d;
            return new Dictionary<string, object>
            {
                { "climate", cid },
                { "cycle_start", chosenStart },
                { "cycle_end", cycleEnd },
                { "cycle_day", d - chosenStart + 1 },
                { "cycle_length", chosenDur },
                { "next_climate", nextCid },
                { "next_start", nextStart },
                { "days_until_shift", daysUntilShift },
                { "forecast_active", daysUntilShift <= lead }
            };
        }

        public static string ClimateForDay(int day) => ScheduleForDay(day).GetString("climate", "normal");

        public static Dictionary<string, object> SyncDay(Dictionary<string, object> sim, int day = -1)
        {
            if (sim == null) return Snapshot(null, Math.Max(1, day));
            var d = day > 0 ? Math.Max(1, day) : CivilDay(sim);
            var cfg = Cfg();
            var firstShift = cfg.GetInt("first_shift_day", 12);
            var macro = sim.GetDict("macro_economy");
            if (d < firstShift && macro.Count == 0) return Snapshot(sim, d);
            if (macro.Count == 0)
            {
                macro = Initial();
                sim["macro_economy"] = macro;
            }
            var sched = ScheduleForDay(d);
            var prevClimate = macro.GetString("climate", "normal");
            var nextClimate = sched.GetString("climate", "normal");
            if (prevClimate != nextClimate)
            {
                var hist = macro.GetList("history");
                hist.Add(new Dictionary<string, object> { { "day", d }, { "from", prevClimate }, { "to", nextClimate } });
                while (hist.Count > MaxHistory) hist.RemoveAt(0);
                macro["history"] = hist;
            }
            macro["climate"] = nextClimate;
            macro["cycle_day"] = sched.GetInt("cycle_day", 1);
            macro["cycle_start"] = sched.GetInt("cycle_start", 1);
            macro["cycle_end"] = sched.GetInt("cycle_end", 11);
            macro["last_day"] = d;
            return Snapshot(sim, d);
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim, int overrideDay = -1)
        {
            var cfg = Cfg();
            var d = overrideDay > 0 ? Math.Max(1, overrideDay) : CivilDay(sim);
            var sched = ScheduleForDay(d);
            var cid = sched.GetString("climate", "normal");
            var nextId = sched.GetString("next_climate", "normal");
            var climates = cfg.GetDict("climates");
            var spec = climates.GetDict(cid);
            var nextSpec = climates.GetDict(nextId);
            var hist = sim != null ? sim.GetDict("macro_economy").GetList("history").Duplicate(true) : new List<object>();
            return new Dictionary<string, object>
            {
                { "day", d },
                { "climate", cid },
                { "is_normal", cid == "normal" },
                { "label_tr", spec.GetString("label_tr", "") },
                { "label_en", spec.GetString("label_en", "") },
                { "desc_tr", spec.GetString("desc_tr", "") },
                { "desc_en", spec.GetString("desc_en", "") },
                { "cycle_day", sched.GetInt("cycle_day", 1) },
                { "cycle_length", sched.GetInt("cycle_length", 11) },
                { "cycle_start", sched.GetInt("cycle_start", 1) },
                { "cycle_end", sched.GetInt("cycle_end", 11) },
                { "demand_multiplier", spec.GetDouble("demand_mult", 1.0) },
                { "support_multiplier", spec.GetDouble("support_mult", 1.0) },
                { "energy_multiplier", spec.GetDouble("energy_mult", 1.0) },
                { "recession_churn_penalty", spec.GetInt("recession_churn", 0) },
                { "forecast_active", sched.GetBool("forecast_active", false) },
                { "next_climate", nextId },
                { "next_label_tr", nextSpec.GetString("label_tr", "") },
                { "next_label_en", nextSpec.GetString("label_en", "") },
                { "next_start", sched.GetInt("next_start", 12) },
                { "days_until_shift", sched.GetInt("days_until_shift", 1) },
                { "history", hist }
            };
        }

        public static double DemandMultiplier(Dictionary<string, object> sim)
        {
            if (sim == null) return 1.0;
            var d = CivilDay(sim);
            if (d < Cfg().GetInt("first_shift_day", 12)) return 1.0;
            return Cfg().GetDict("climates").GetDict(ClimateForDay(d)).GetDouble("demand_mult", 1.0);
        }

        public static double SupportMultiplier(Dictionary<string, object> sim)
        {
            if (sim == null) return 1.0;
            var d = CivilDay(sim);
            if (d < Cfg().GetInt("first_shift_day", 12)) return 1.0;
            return Cfg().GetDict("climates").GetDict(ClimateForDay(d)).GetDouble("support_mult", 1.0);
        }

        public static double EnergyMultiplier(Dictionary<string, object> sim)
            => sim == null ? 1.0 : EnergyMultiplierAtDay(sim.GetOrDefault("macro_economy"), CivilDay(sim));

        public static double EnergyMultiplierAtDay(object macroState, int day)
            => day < Cfg().GetInt("first_shift_day", 12) ? 1.0 : Cfg().GetDict("climates").GetDict(ClimateForDay(day)).GetDouble("energy_mult", 1.0);

        public static int RecessionChurnPenalty(Dictionary<string, object> sim, string plan = "")
        {
            if (sim == null) return 0;
            var d = CivilDay(sim);
            if (d < Cfg().GetInt("first_shift_day", 12)) return 0;
            var spec = Cfg().GetDict("climates").GetDict(ClimateForDay(d));
            var planChurn = spec.GetDict("plan_churn");
            if (plan != "" && planChurn.ContainsKey(plan)) return planChurn.GetInt(plan, 0);
            return spec.GetInt("recession_churn", 0);
        }
    }
}
