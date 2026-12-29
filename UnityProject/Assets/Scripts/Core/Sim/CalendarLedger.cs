using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CalendarLedger
    {
        public const long StartUtc = 1799020800L; // Monday, 2027-01-04, 00:00 UTC
        public const int Rent = 180;
        public const int Operating = 60;
        public const int Monthly = Rent + Operating;
        public const int EnergyCost = 8;
        public const int StressCost = 6;
        public const int MaxDay = 1000002;
        public static readonly List<string> Periods = new List<string> { "weekend", "afterhours" };

        // Hooks wired in Issue #6-#8 / Kapı 2
        public static Func<Dictionary<string, object>, int> ScenarioMonthly = _ => 0;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        public static Dictionary<string, int> Date(int day)
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(StartUtc + (Math.Max(1, day) - 1L) * 86400L).UtcDateTime;
            return new Dictionary<string, int> { { "year", dt.Year }, { "month", dt.Month }, { "day", dt.Day } };
        }

        public static bool IsWeekend(int day) => MathHelpers.PosMod(day - 1, 7) >= 5;

        private static int MonthKey(int day)
        {
            var d = Date(day);
            return d["year"] * 100 + d["month"];
        }

        private static int Ordinal(int key) => (key / 100) * 12 + (key % 100) - 1;

        private static Dictionary<string, object> Initial(int day)
        {
            var month = MonthKey(day);
            return new Dictionary<string, object>
            {
                { "last_day", day }, { "baseline_month", month }, { "last_month", month },
                { "monthly_count", 0 }, { "monthly_total", 0 }, { "monthly_paid", 0 },
                { "debt", 0 }, { "overtime_total", 0 }, { "last_ot", new Dictionary<string, object>() }
            };
        }

        public static void Ensure(Dictionary<string, object> s, int day)
        {
            var office = s.GetDict("office");
            if (!s.ContainsKey("office")) s["office"] = office;
            if (!office.ContainsKey("calendar")) office["calendar"] = Initial(day);
        }

        private static Dictionary<string, object> Existing(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            if (office.ContainsKey("calendar")) return office.GetDict("calendar");
            return s.TryGetValue("calendar_archive", out var arch) && arch is Dictionary<string, object> ad
                ? ad
                : new Dictionary<string, object>();
        }

        private static int Spendable(Dictionary<string, object> s)
        {
            var reserve = s.GetDict("office").GetString("job", "") == "product" ? 180 : 0;
            return Math.Max(0, s.GetInt("cash", 0) - reserve);
        }

        public static int EnterDay(Dictionary<string, object> s, int day)
        {
            Ensure(s, day);
            var d = s.GetDict("office").GetDict("calendar");
            d["last_day"] = Math.Max(d.GetInt("last_day", 1), day);
            var next = MonthKey(day);
            var elapsed = Ordinal(next) - Ordinal(d.GetInt("last_month", next));
            if (elapsed <= 0) return 0;

            var studio = s.GetDict("studio");
            var scenMonthly = ScenarioMonthly(s.GetDict("scenario"));
            int charge;
            if (AreaRent.IsEmptyLot(studio))
            {
                var areaM = AreaRent.Metrics(studio, typeof(StudioLayout));
                var areaCharge = elapsed * areaM.GetInt("monthly_rent", 0);
                charge = areaCharge + elapsed * (Operating + scenMonthly);
                d["area_rent_total"] = d.GetInt("area_rent_total", 0) + areaCharge;
            }
            else
            {
                charge = elapsed * (Monthly + scenMonthly);
            }
            var paid = Math.Min(charge, Spendable(s));
            s["cash"] = s.GetInt("cash", 0) - paid;
            SimRecordCash(s, "calendar", paid);
            d["last_month"] = next;
            d["monthly_count"] = d.GetInt("monthly_count", 0) + elapsed;
            d["monthly_total"] = d.GetInt("monthly_total", 0) + charge;
            d["monthly_paid"] = d.GetInt("monthly_paid", 0) + paid;
            d["debt"] = d.GetInt("debt", 0) + (charge - paid);
            return charge;
        }

        public static int Collect(Dictionary<string, object> s, int received)
        {
            var d = Existing(s);
            if (received <= 0 || d.Count == 0) return 0;
            var paid = Math.Min(d.GetInt("debt", 0), Math.Min(received, Spendable(s)));
            if (paid <= 0) return 0;
            s["cash"] = s.GetInt("cash", 0) - paid;
            SimRecordCash(s, "calendar", paid);
            d["monthly_paid"] = d.GetInt("monthly_paid", 0) + paid;
            d["debt"] = d.GetInt("debt", 0) - paid;
            return paid;
        }

        public static bool Approved(Dictionary<string, object> s, int day, string period)
        {
            var row = s.GetDict("office").GetDict("calendar").GetDict("last_ot").GetDict(period);
            return row.GetInt("day", -1) == day;
        }

        public static Dictionary<string, object> QuoteOvertime(Dictionary<string, object> s, int day, string period = "weekend")
        {
            var wage = 0;
            var members = new List<object>();
            var studio = s.GetDict("studio");
            foreach (var person in SimEmployees(s))
            {
                if (person == null || person.Count == 0) continue;
                var pid = person.GetString("id", "");
                if (HybridDesk.ScheduledPerson(studio, pid)) continue;
                wage += person.GetInt("wage", 0);
                members.Add(pid);
            }
            var premium = period == "weekend" ? (int)Math.Ceiling(wage * 1.5) : (int)Math.Ceiling(wage * 0.5);
            var ledger = Existing(s);
            var current = day >= ledger.GetInt("last_day", 1) && MonthKey(day) == ledger.GetInt("last_month", MonthKey(day));
            var eligible = day >= 1 && day <= MaxDay && current && Periods.Contains(period) && ((period == "weekend") == IsWeekend(day));
            return new Dictionary<string, object>
            {
                { "day", day }, { "period", period }, { "premium", premium },
                { "energy", EnergyCost }, { "stress", StressCost },
                { "count", members.Count }, { "members", members },
                { "available", eligible && members.Count > 0 && !Approved(s, day, period) && premium <= Spendable(s) }
            };
        }

        public static bool ApproveOvertime(Dictionary<string, object> s, int day, string period = "weekend")
        {
            var quote = QuoteOvertime(s, day, period);
            if (!quote.GetBool("available", false)) return false;
            Ensure(s, day);
            var d = s.GetDict("office").GetDict("calendar");
            var lastOt = d.GetDict("last_ot");
            var previous = lastOt.GetDict(period);
            if (day <= previous.GetInt("day", 0)) return false;
            var fee = quote.GetInt("premium", 0);
            s["cash"] = s.GetInt("cash", 0) - fee;
            SimRecordCash(s, "overtime", fee);
            d["last_day"] = Math.Max(d.GetInt("last_day", 1), day);
            d["overtime_total"] = d.GetInt("overtime_total", 0) + fee;
            lastOt[period] = new Dictionary<string, object>
            {
                { "day", day }, { "premium", fee }, { "members", quote.GetList("members").Duplicate(false) }
            };
            d["last_ot"] = lastOt;
            return true;
        }

        public static Dictionary<string, object> Summary(Dictionary<string, object> s)
        {
            var d = Existing(s);
            var fee = ScenarioMonthly(s.GetDict("scenario"));
            var energyMult = MacroEconomy.EnergyMultiplier(s);
            var opEff = MathHelpers.IsEqualApprox(energyMult, 1.0) ? Operating : (int)Math.Round(Operating * energyMult);
            var studio = s.GetDict("studio");
            if (AreaRent.IsEmptyLot(studio))
            {
                var areaM = AreaRent.Metrics(studio, typeof(StudioLayout));
                var dynRent = areaM.GetInt("monthly_rent", 0);
                return new Dictionary<string, object>
                {
                    { "rent", dynRent }, { "wing_monthly", 0 }, { "operating", Operating },
                    { "operating_effective", opEff }, { "energy_multiplier", energyMult },
                    { "fixed_monthly", dynRent + Operating + fee }, { "scenario_monthly", fee },
                    { "monthly_count", d.GetInt("monthly_count", 0) }, { "monthly_total", d.GetInt("monthly_total", 0) },
                    { "monthly_paid", d.GetInt("monthly_paid", 0) }, { "debt", d.GetInt("debt", 0) },
                    { "overtime_total", d.GetInt("overtime_total", 0) }, { "last_month", d.GetInt("last_month", 0) },
                    { "empty_lot", true }, { "built_m2", areaM.GetInt("total_m2", 0) },
                    { "area_rate_per_m2", AreaRent.RatePerM2 }, { "prestige_total", areaM.GetInt("prestige_total", 0) }
                };
            }
            return new Dictionary<string, object>
            {
                { "rent", Rent }, { "wing_monthly", 0 }, { "operating", Operating },
                { "operating_effective", opEff }, { "energy_multiplier", energyMult },
                { "fixed_monthly", Monthly + fee }, { "scenario_monthly", fee },
                { "monthly_count", d.GetInt("monthly_count", 0) }, { "monthly_total", d.GetInt("monthly_total", 0) },
                { "monthly_paid", d.GetInt("monthly_paid", 0) }, { "debt", d.GetInt("debt", 0) },
                { "overtime_total", d.GetInt("overtime_total", 0) }, { "last_month", d.GetInt("last_month", 0) }
            };
        }

        private static bool Whole(object x, int limit)
        {
            if (x is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(x);
            return double.IsFinite(d) && d >= 0 && d <= limit && Math.Floor(d) == d;
        }

        public static bool Valid(object rawObj, int day, object studio = null, Dictionary<string, object> scenario = null)
        {
            scenario ??= new Dictionary<string, object>();
            var isEmptyLot = AreaRent.IsEmptyLot(studio);
            var hasAreaKey = rawObj is Dictionary<string, object> rd && rd.ContainsKey("area_rent_total");
            var expectedSize = (isEmptyLot && hasAreaKey) ? 10 : 9;
            if (rawObj is not Dictionary<string, object> raw || day < 1 || day > MaxDay || raw.Count != expectedSize) return false;
            if (isEmptyLot && hasAreaKey && !Whole(raw.GetOrDefault("area_rent_total"), int.MaxValue)) return false;
            if (!Whole(raw.GetOrDefault("last_day"), day) || raw.GetInt("last_day", 0) < 1) return false;
            foreach (var key in new[] { "baseline_month", "last_month", "monthly_count", "monthly_total", "monthly_paid", "debt", "overtime_total" })
            {
                if (!Whole(raw.GetOrDefault(key), int.MaxValue)) return false;
            }
            var first = raw.GetInt("baseline_month", 0);
            var last = raw.GetInt("last_month", 0);
            if (first < 202701 || last < first || last != MonthKey(raw.GetInt("last_day", 1))) return false;
            var fm = first % 100;
            var lm = last % 100;
            if (fm < 1 || fm > 12 || lm < 1 || lm > 12) return false;
            var scenMonthly = ScenarioMonthly(scenario);
            var expectedTotal = isEmptyLot
                ? raw.GetInt("monthly_count", 0) * (Operating + scenMonthly) + raw.GetInt("area_rent_total", 0)
                : raw.GetInt("monthly_count", 0) * (Monthly + scenMonthly);
            if (raw.GetInt("monthly_count", 0) != Ordinal(last) - Ordinal(first) || raw.GetInt("monthly_total", 0) != expectedTotal) return false;
            if (raw.GetInt("monthly_total", 0) != raw.GetInt("monthly_paid", 0) + raw.GetInt("debt", 0)) return false;
            if (raw.GetOrDefault("last_ot") is not Dictionary<string, object> lastOt) return false;
            var latestCost = 0;
            foreach (var kv in lastOt)
            {
                if (!Periods.Contains(kv.Key) || kv.Value is not Dictionary<string, object> row || row.Count != 3) return false;
                if (!Whole(row.GetOrDefault("day"), raw.GetInt("last_day", 1)) || row.GetInt("day", 0) < 1 || MonthKey(row.GetInt("day", 1)) < first) return false;
                if (IsWeekend(row.GetInt("day", 1)) != (kv.Key == "weekend")) return false;
                if (!Whole(row.GetOrDefault("premium"), int.MaxValue) || row.GetInt("premium", 0) <= 0) return false;
                if (row.GetOrDefault("members") is not List<object> members || members.Count == 0) return false;
                var seen = new HashSet<string>();
                foreach (var member in members)
                {
                    if (!Hiring.ValidId(member) || !seen.Add(member.ToString())) return false;
                }
                latestCost += row.GetInt("premium", 0);
            }
            var otTotal = raw.GetInt("overtime_total", 0);
            return latestCost <= otTotal && (latestCost > 0) == (otTotal > 0);
        }
    }
}
