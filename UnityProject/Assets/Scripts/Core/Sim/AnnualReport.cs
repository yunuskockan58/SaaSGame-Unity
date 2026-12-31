using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class AnnualReport
    {
        public const double TaxRate = 0.15;
        public const int MinYear = 2027;
        public const int MaxYear = 5000;
        public const int MaxDay = 1000002;
        public const int MaxMoney = int.MaxValue;

        // Hooks wired to FinanceSummary / sim.record_cash in Issue #6-#8 / Kapı 2
        public static List<string> IncomeKeys = new List<string>();
        public static List<string> CostKeys = new List<string>();
        public static Func<Dictionary<string, object>, Dictionary<string, object>> FinanceDayTotals = _ =>
            new Dictionary<string, object> { { "income", 0 }, { "cost", 0 } };
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        public static readonly List<string> RootKeys = new List<string>
        {
            "current_year", "last_day", "income", "cost", "start_cash", "start_trust",
            "by_income_key", "tax_due", "last_closed_year", "pending_card", "history", "tax_days"
        };
        public static readonly List<string> EntryKeys = new List<string>
        {
            "year", "anniversary", "income", "cost", "net_profit", "tax", "tax_paid",
            "tax_due_added", "start_cash", "end_cash", "start_trust", "end_trust",
            "trust_delta", "best_income_key", "best_income_amount"
        };

        private static bool Whole(object v, long lo, long hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        public static int YearOfDay(int day) => CalendarLedger.Date(Math.Max(1, day))["year"];
        public static int AnniversaryOfYear(int year) => Math.Max(1, year - MinYear + 1);
        public static int CalcTax(int netProfit) => netProfit > 0 ? (int)Math.Round(netProfit * TaxRate, MidpointRounding.AwayFromZero) : 0;

        private static int Spendable(Dictionary<string, object> s)
        {
            var reserve = s.GetDict("office").GetString("job", "") == "product" ? 180 : 0;
            return Math.Max(0, s.GetInt("cash", 0) - reserve);
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s, int startYear, int startCash, int startTrust)
        {
            var d = s.GetDict("annual_report");
            if (d.Count == 0)
            {
                d = new Dictionary<string, object>
                {
                    { "current_year", MathHelpers.Clampi(startYear, MinYear, MaxYear) },
                    { "last_day", 0 }, { "income", 0 }, { "cost", 0 },
                    { "start_cash", MathHelpers.Clampi(startCash, 0, MaxMoney) },
                    { "start_trust", MathHelpers.Clampi(startTrust, 0, 100) },
                    { "by_income_key", new Dictionary<string, object>() },
                    { "tax_due", 0 }, { "last_closed_year", 0 }, { "pending_card", 0 },
                    { "history", new List<object>() }, { "tax_days", new Dictionary<string, object>() }
                };
                s["annual_report"] = d;
            }
            return d;
        }

        private static (string key, int amount) BestIncome(Dictionary<string, object> byIncome)
        {
            var bestKey = "";
            var bestAmt = 0;
            foreach (var k in IncomeKeys)
            {
                var amt = byIncome.GetInt(k, 0);
                if (amt > bestAmt) { bestAmt = amt; bestKey = k; }
            }
            return (bestKey, bestAmt);
        }

        public static int CollectDue(Dictionary<string, object> s, int maxAmount = -1, int dayOverride = 0)
        {
            var d = s.GetDict("annual_report");
            if (d.Count == 0 || s.GetDict("office").Count == 0 || s.GetInt("phase", 0) > 9) return 0;
            var due = d.GetInt("tax_due", 0);
            if (due <= 0) return 0;
            var cap = maxAmount < 0 ? due : Math.Min(due, maxAmount);
            if (cap <= 0) return 0;
            var paid = Math.Min(cap, Spendable(s));
            if (paid <= 0) return 0;
            var postDay = dayOverride > 0 ? dayOverride : Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));
            s["cash"] = s.GetInt("cash", 0) - paid;
            SimRecordCash(s, "tax_cost", paid);
            d["tax_due"] = due - paid;
            var tdays = d.GetDict("tax_days");
            var key = postDay.ToString();
            tdays[key] = tdays.GetInt(key, 0) + paid;
            d["tax_days"] = tdays;
            return paid;
        }

        public static Dictionary<string, object> RecordDayClose(Dictionary<string, object> s, int closedDay, int newDay = 0, Dictionary<string, object> entries = null)
        {
            if (closedDay < 1 || s.GetDict("office").Count == 0 || s.GetInt("phase", 0) > 9) return new Dictionary<string, object>();
            var nextDay = newDay > closedDay ? newDay : closedDay + 1;
            var source = (entries != null && entries.Count > 0) ? entries : s.GetDict("cash_days").GetDict("previous");
            var totals = FinanceDayTotals(source);
            var dayIncome = Math.Max(0, totals.GetInt("income", 0));
            var dayCost = Math.Max(0, totals.GetInt("cost", 0));
            var closedYear = YearOfDay(closedDay);
            var nextYear = YearOfDay(nextDay);
            var approxStartCash = Math.Max(0, s.GetInt("cash", 0) - (dayIncome - dayCost));
            var d = Ensure(s, closedYear, approxStartCash, s.GetInt("trust", 0));
            if (closedDay <= d.GetInt("last_day", 0)) return new Dictionary<string, object>();
            d["last_day"] = closedDay;
            d["income"] = (int)Math.Min((long)MaxMoney, (long)d.GetInt("income", 0) + dayIncome);
            d["cost"] = (int)Math.Min((long)MaxMoney, (long)d.GetInt("cost", 0) + dayCost);
            var byInc = d.GetDict("by_income_key");
            foreach (var k in IncomeKeys)
            {
                var amt = source.GetInt(k, 0);
                if (amt > 0) byInc[k] = (int)Math.Min((long)MaxMoney, (long)byInc.GetInt(k, 0) + amt);
            }
            d["by_income_key"] = byInc;
            if (nextYear <= closedYear || closedYear <= d.GetInt("last_closed_year", 0)) return new Dictionary<string, object>();

            CollectDue(s, -1, nextDay);
            var yearIncome = d.GetInt("income", 0);
            var yearCost = d.GetInt("cost", 0);
            var netProfit = yearIncome - yearCost;
            var tax = CalcTax(netProfit);
            var taxPaid = Math.Min(tax, Spendable(s));
            var taxDueAdded = tax - taxPaid;
            if (taxPaid > 0)
            {
                s["cash"] = s.GetInt("cash", 0) - taxPaid;
                SimRecordCash(s, "tax_cost", taxPaid);
                var tdays = d.GetDict("tax_days");
                var key = nextDay.ToString();
                tdays[key] = tdays.GetInt(key, 0) + taxPaid;
                d["tax_days"] = tdays;
            }
            d["tax_due"] = (int)Math.Min((long)MaxMoney, (long)d.GetInt("tax_due", 0) + taxDueAdded);
            var best = BestIncome(byInc);
            var startTrust = d.GetInt("start_trust", 0);
            var endTrust = MathHelpers.Clampi(s.GetInt("trust", 0), 0, 100);
            var entry = new Dictionary<string, object>
            {
                { "year", closedYear }, { "anniversary", AnniversaryOfYear(closedYear) },
                { "income", yearIncome }, { "cost", yearCost }, { "net_profit", netProfit },
                { "tax", tax }, { "tax_paid", taxPaid }, { "tax_due_added", taxDueAdded },
                { "start_cash", MathHelpers.Clampi(d.GetInt("start_cash", 0), 0, MaxMoney) },
                { "end_cash", MathHelpers.Clampi(s.GetInt("cash", 0), 0, MaxMoney) },
                { "start_trust", startTrust }, { "end_trust", endTrust },
                { "trust_delta", endTrust - startTrust },
                { "best_income_key", best.key }, { "best_income_amount", best.amount }
            };
            var hist = d.GetList("history");
            hist.Add(entry);
            d["history"] = hist;
            d["last_closed_year"] = closedYear;
            d["pending_card"] = closedYear;
            d["current_year"] = nextYear;
            d["income"] = 0;
            d["cost"] = 0;
            d["by_income_key"] = new Dictionary<string, object>();
            d["start_cash"] = MathHelpers.Clampi(s.GetInt("cash", 0), 0, MaxMoney);
            d["start_trust"] = endTrust;
            return entry;
        }

        public static int TaxDue(Dictionary<string, object> s) => Math.Max(0, s.GetDict("annual_report").GetInt("tax_due", 0));
        public static int PendingYear(Dictionary<string, object> s) => s.GetDict("annual_report").GetInt("pending_card", 0);
        public static List<object> History(Dictionary<string, object> s) => s.GetDict("annual_report").GetList("history");

        public static Dictionary<string, object> FindReport(Dictionary<string, object> s, int year)
        {
            foreach (var raw in History(s))
                if (raw is Dictionary<string, object> row && row.GetInt("year", 0) == year) return row;
            return new Dictionary<string, object>();
        }

        public static Dictionary<string, object> PendingReport(Dictionary<string, object> s)
        {
            var yr = PendingYear(s);
            return yr <= 0 ? new Dictionary<string, object>() : FindReport(s, yr);
        }

        public static bool DismissCard(Dictionary<string, object> s)
        {
            var d = s.GetDict("annual_report");
            if (d.Count == 0 || d.GetInt("pending_card", 0) == 0) return false;
            d["pending_card"] = 0;
            return true;
        }

        public static Dictionary<string, object> CurrentProgress(Dictionary<string, object> s)
        {
            var day = Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));
            var yr = YearOfDay(day);
            var d = s.GetDict("annual_report");
            if (d.Count == 0)
                return new Dictionary<string, object> { { "year", yr }, { "income", 0 }, { "cost", 0 }, { "net_profit", 0 }, { "tax_due", 0 }, { "history_count", 0 } };
            var inc = d.GetInt("income", 0);
            var cost = d.GetInt("cost", 0);
            return new Dictionary<string, object>
            {
                { "year", d.GetInt("current_year", yr) }, { "income", inc }, { "cost", cost },
                { "net_profit", inc - cost }, { "tax_due", d.GetInt("tax_due", 0) },
                { "history_count", History(s).Count }
            };
        }

        public static Dictionary<string, object> Normalize(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count == 0) return new Dictionary<string, object>();
            var byInc = new Dictionary<string, object>();
            foreach (var kv in raw.GetDict("by_income_key")) byInc[kv.Key] = Convert.ToInt32(kv.Value);
            var tdays = new Dictionary<string, object>();
            foreach (var kv in raw.GetDict("tax_days")) tdays[kv.Key] = Convert.ToInt32(kv.Value);
            var hist = new List<object>();
            foreach (var rowObj in raw.GetList("history"))
            {
                if (rowObj is not Dictionary<string, object> row) continue;
                var copy = new Dictionary<string, object>();
                foreach (var k in EntryKeys)
                    copy[k] = k == "best_income_key" ? row.GetString(k, "") : row.GetInt(k, 0);
                hist.Add(copy);
            }
            return new Dictionary<string, object>
            {
                { "current_year", raw.GetInt("current_year") }, { "last_day", raw.GetInt("last_day") },
                { "income", raw.GetInt("income") }, { "cost", raw.GetInt("cost") },
                { "start_cash", raw.GetInt("start_cash") }, { "start_trust", raw.GetInt("start_trust") },
                { "by_income_key", byInc }, { "tax_due", raw.GetInt("tax_due") },
                { "last_closed_year", raw.GetInt("last_closed_year") }, { "pending_card", raw.GetInt("pending_card") },
                { "history", hist }, { "tax_days", tdays }
            };
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count != RootKeys.Count) return false;
            foreach (var k in RootKeys) if (!raw.ContainsKey(k)) return false;
            if (!Whole(raw["current_year"], MinYear, MaxYear)) return false;
            var currentYear = raw.GetInt("current_year");
            var dayCeiling = MaxDay;
            var office = state?.GetDict("office");
            if (office != null && Whole(office.GetOrDefault("day"), 1, MaxDay))
            {
                dayCeiling = office.GetInt("day");
                if (currentYear != YearOfDay(dayCeiling)) return false;
            }
            if (!Whole(raw["last_day"], 0, dayCeiling)) return false;
            if (!Whole(raw["income"], 0, MaxMoney) || !Whole(raw["cost"], 0, MaxMoney)) return false;
            if (!Whole(raw["start_cash"], 0, MaxMoney) || !Whole(raw["start_trust"], 0, 100)) return false;
            if (!Whole(raw["tax_due"], 0, MaxMoney)) return false;
            if (!Whole(raw["last_closed_year"], 0, currentYear - 1) || !Whole(raw["pending_card"], 0, currentYear - 1)) return false;
            if (raw["by_income_key"] is not Dictionary<string, object> byInc) return false;
            long incSum = 0;
            foreach (var kv in byInc)
            {
                if (IncomeKeys.Count > 0 && !IncomeKeys.Contains(kv.Key)) return false;
                if (!Whole(kv.Value, 1, MaxMoney)) return false;
                incSum += Convert.ToInt64(kv.Value);
                if (incSum > MaxMoney) return false;
            }
            if (incSum != raw.GetInt("income")) return false;
            if (raw["history"] is not List<object> hist) return false;
            var prevYear = 0;
            long totalTax = 0;
            var seenYears = new HashSet<int>();
            foreach (var itemObj in hist)
            {
                if (itemObj is not Dictionary<string, object> item || item.Count != EntryKeys.Count) return false;
                foreach (var ek in EntryKeys) if (!item.ContainsKey(ek)) return false;
                if (!Whole(item["year"], MinYear, currentYear - 1)) return false;
                var yr = item.GetInt("year");
                if (yr <= prevYear) return false;
                prevYear = yr;
                seenYears.Add(yr);
                if (!Whole(item["anniversary"], 1, MaxYear) || item.GetInt("anniversary") != AnniversaryOfYear(yr)) return false;
                if (!Whole(item["income"], 0, MaxMoney) || !Whole(item["cost"], 0, MaxMoney)) return false;
                var inc = item.GetInt("income");
                var cost = item.GetInt("cost");
                if (!Whole(item["net_profit"], -MaxMoney, MaxMoney) || item.GetInt("net_profit") != inc - cost) return false;
                var expectedTax = CalcTax(item.GetInt("net_profit"));
                if (!Whole(item["tax"], 0, MaxMoney) || item.GetInt("tax") != expectedTax) return false;
                if (!Whole(item["tax_paid"], 0, expectedTax) || !Whole(item["tax_due_added"], 0, expectedTax)) return false;
                if (item.GetInt("tax_paid") + item.GetInt("tax_due_added") != expectedTax) return false;
                if (!Whole(item["start_cash"], 0, MaxMoney) || !Whole(item["end_cash"], 0, MaxMoney)) return false;
                if (!Whole(item["start_trust"], 0, 100) || !Whole(item["end_trust"], 0, 100)) return false;
                if (!Whole(item["trust_delta"], -100, 100) || item.GetInt("trust_delta") != item.GetInt("end_trust") - item.GetInt("start_trust")) return false;
                if (item["best_income_key"] is not string bestKey || !Whole(item["best_income_amount"], 0, inc)) return false;
                if (bestKey == "") { if (item.GetInt("best_income_amount") != 0) return false; }
                else if ((IncomeKeys.Count > 0 && !IncomeKeys.Contains(bestKey)) || item.GetInt("best_income_amount") <= 0) return false;
                totalTax += expectedTax;
                if (totalTax > MaxMoney) return false;
            }
            if (hist.Count == 0) { if (raw.GetInt("last_closed_year") != 0) return false; }
            else if (raw.GetInt("last_closed_year") != prevYear) return false;
            var pend = raw.GetInt("pending_card");
            if (pend != 0 && !seenYears.Contains(pend)) return false;
            if (raw["tax_days"] is not Dictionary<string, object> tdays) return false;
            long paidSum = 0;
            foreach (var kv in tdays)
            {
                if (!int.TryParse(kv.Key, out var dn) || dn.ToString() != kv.Key || dn < 1 || dn > dayCeiling) return false;
                if (!Whole(kv.Value, 1, MaxMoney)) return false;
                paidSum += Convert.ToInt64(kv.Value);
                if (paidSum > MaxMoney) return false;
            }
            return paidSum + raw.GetInt("tax_due") == totalTax;
        }
    }
}
