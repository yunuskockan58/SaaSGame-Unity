using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Sim
{
    public class FinanceSummary
    {
        public static readonly List<string> Income = new List<string>
        {
            "consulting", "subscriptions", "resale", "event_income", "managed_db",
            "portfolio_income", "vps_income", "loan_disbursement", "prepaid_income",
        };
        public static readonly List<string> Costs = new List<string>
        {
            "payroll", "equipment", "staff", "product", "calendar", "cancel", "cover",
            "overtime", "event_cost", "license_cost", "sla_credit", "region_cost",
            "shield_cost", "marketing_cost", "cloud_burst", "plant_power", "portfolio_setup",
            "loan_payment", "loan_fee", "prepaid_refund", "maintenance_cost", "fair_cost",
            "tech_upgrade", "studio_cost", "tax_cost", "crisis_mitigation",
        };

        // Hooks for unmigrated resilience_ops.gd, prepaid_contracts.gd, and sim methods
        public static Func<Dictionary<string, object>, Dictionary<string, object>> ResilienceSnapshot = _ => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, int> PrepaidLiability = _ => 0;
        public static Func<Dictionary<string, object>, int> PrepaidRefundDue = _ => 0;
        public static Func<Dictionary<string, object>, int> SimDailyWages = _ => 0;
        public static Func<Dictionary<string, object>, int> SimWageBalance = _ => 0;

        public static bool Valid(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || !raw.ContainsKey("today")) return false;
            foreach (var kv in raw)
            {
                if ((kv.Key != "today" && kv.Key != "previous") || kv.Value is not Dictionary<string, object> bucket)
                    return false;
                foreach (var entry in bucket)
                {
                    if (entry.Key == "partial")
                    {
                        if (entry.Value is not bool) return false;
                        continue;
                    }
                    if (!Income.Contains(entry.Key) && !Costs.Contains(entry.Key)) return false;
                    if (entry.Value is int i)
                    {
                        if (i < 0) return false;
                    }
                    else if (entry.Value is long l)
                    {
                        if (l < 0 || l > int.MaxValue) return false;
                    }
                    else if (entry.Value is double d)
                    {
                        if (!double.IsFinite(d) || d < 0 || d > int.MaxValue || d != Math.Floor(d)) return false;
                    }
                    else if (entry.Value is float f)
                    {
                        if (!float.IsFinite(f) || f < 0 || f > int.MaxValue || f != MathF.Floor(f)) return false;
                    }
                    else
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static Dictionary<string, object> DayTotals(Dictionary<string, object> entries)
        {
            int income = 0;
            int cost = 0;
            foreach (var key in Income) income += entries.GetInt(key, 0);
            foreach (var key in Costs) cost += entries.GetInt(key, 0);
            return new Dictionary<string, object>
            {
                ["income"] = income,
                ["cost"] = cost,
                ["net"] = income - cost,
            };
        }

        public static Dictionary<string, object> Day(Dictionary<string, object> s, bool previous = false)
        {
            var entries = s.GetDict("cash_days").GetDict(previous ? "previous" : "today");
            var totals = DayTotals(entries);
            return new Dictionary<string, object>
            {
                ["income"] = totals.GetInt("income", 0),
                ["cost"] = totals.GetInt("cost", 0),
                ["net"] = totals.GetInt("net", 0),
                ["entries"] = entries.Duplicate(false),
                ["partial"] = entries.GetBool("partial", false),
                ["day"] = s.GetDict("office").GetInt("day", s.GetInt("day", 1)) - (previous ? 1 : 0),
            };
        }

        public static Dictionary<string, object> Health(Dictionary<string, object> s)
        {
            var calendar = CalendarLedger.Summary(s);
            int fixedMonthly = calendar.GetInt("fixed_monthly", 0);
            double fixedDaily = (fixedMonthly % 30 == 0) ? (fixedMonthly / 30) : (fixedMonthly / 30.0);
            int wages = SimDailyWages(s);
            var subs = s.GetDict("subscribers");
            var managed = subs.GetDict("managed");
            int phase = s.GetInt("phase", 0);
            bool product = s.GetBool("product", false);
            var cloud = (phase == 8 && product) ? CloudDatacenter.Snapshot(s) : new Dictionary<string, object>();

            int licenses = 0;
            if (phase == 8 && managed.GetString("mode", "team") == "licensed")
                licenses = ManagedServices.License * managed.GetList("customers").Count - cloud.GetInt("savings", 0);

            int protection = 0;
            if (phase == 8 && product && subs.ContainsKey("resilience"))
            {
                var plan = ResilienceSnapshot(s);
                if (plan.GetBool("available", false))
                    protection = (plan.GetBool("failover", false) ? plan.GetInt("region_cost", 0) : 0)
                        + (plan.GetBool("shield", false) ? plan.GetInt("shield_cost", 0) : 0);
            }

            int plantPower = cloud.GetInt("power_cost", 0);
            int loanDaily = BankLoans.DailyObligation(s);
            int loanOverdue = BankLoans.OverdueBalance(s);
            double burn = wages + fixedDaily + licenses + protection + plantPower + loanDaily;
            int payrollDue = SimWageBalance(s);
            int slaDue = managed.GetInt("credit_due", 0);
            int powerDue = subs.GetDict("datacenter").GetInt("due", 0);
            int prepaidLiability = PrepaidLiability(s);
            int prepaidDue = PrepaidRefundDue(s);
            int taxDue = Math.Max(0, s.GetDict("annual_report").GetInt("tax_due", 0));
            int calendarDue = calendar.GetInt("debt", 0);
            int debt = payrollDue + calendarDue + slaDue + powerDue + loanOverdue + prepaidDue + taxDue;
            int reserve = s.GetDict("office").GetString("job", "") == "product" ? 180 : 0;
            int cash = s.GetInt("cash", 0);
            int free = Math.Max(0, cash - reserve - debt);
            var macroSnap = MacroEconomy.Snapshot(s);
            bool crisisOn = CrisisDirector.IsActive(s);

            return new Dictionary<string, object>
            {
                ["scenario_monthly"] = calendar.GetInt("scenario_monthly", 0),
                ["burn"] = (fixedMonthly % 30 == 0) ? (object)(int)burn : burn,
                ["licenses"] = licenses,
                ["protection"] = protection,
                ["plant_power"] = plantPower,
                ["loan_daily"] = loanDaily,
                ["loan_overdue"] = loanOverdue,
                ["loan_remaining"] = BankLoans.RemainingTotal(s),
                ["loan_default"] = BankLoans.IsBanned(s) || BankLoans.IsDefaulted(s),
                ["wages"] = wages,
                ["fixed"] = (fixedMonthly % 30 == 0) ? (object)(fixedMonthly / 30) : fixedDaily,
                ["cash"] = cash,
                ["free"] = free,
                ["reserve"] = reserve,
                ["power_due"] = powerDue,
                ["sla_due"] = slaDue,
                ["wages_due"] = payrollDue,
                ["calendar_due"] = calendarDue,
                ["prepaid_liability"] = prepaidLiability,
                ["prepaid_due"] = prepaidDue,
                ["tax_due"] = taxDue,
                ["debt"] = debt,
                ["macro_climate"] = macroSnap.GetString("climate", "normal"),
                ["energy_multiplier"] = macroSnap.GetDouble("energy_multiplier", 1.0),
                ["crisis_active"] = crisisOn,
                ["runway"] = burn > 0 ? (int)Math.Floor(free / burn) : -1,
                ["alert"] = debt > 0 ? "debt" : (free < 3 * burn ? "critical" : ""),
            };
        }
    }
}
