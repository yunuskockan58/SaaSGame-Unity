using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class BankLoans
    {
        public const string Source = "Data/loans_catalog.json";
        public static readonly List<string> Ids = new List<string> { "emergency", "growth" };
        public const int MaxDay = 1000002;
        public const int MaxMoney = int.MaxValue;
        public const int LatePenaltyPct = 15;
        public const int LateTrustPenalty = 4;
        public const int DefaultStreak = 3;
        public const int DefaultTrustPenalty = 8;
        public const int DefaultBanWorkdays = 10;
        public const int EarlyPayoffFeePct = 4;
        public static readonly List<string> RequiredActiveKeys = new List<string>
        {
            "id", "gross", "fee", "net", "interest_pct", "total_repay", "total_installments",
            "daily", "paid_installments", "billed_installments", "remaining_total", "overdue",
            "penalties", "paid_total", "missed_streak", "defaulted", "taken_day"
        };

        // Hook wired to sim.record_cash
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _catalog = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.GetInt("schema", 0) != 1) return false;
            var rules = raw.GetDict("rules");
            if (rules.Count == 0) return false;
            if (rules.GetInt("max_active", -1) != 1) return false;
            if (rules.GetInt("late_penalty_pct", -1) != LatePenaltyPct) return false;
            if (rules.GetInt("late_trust_penalty", -1) != LateTrustPenalty) return false;
            if (rules.GetInt("default_streak", -1) != DefaultStreak) return false;
            if (rules.GetInt("default_trust_penalty", -1) != DefaultTrustPenalty) return false;
            if (rules.GetInt("default_ban_workdays", -1) != DefaultBanWorkdays) return false;
            if (rules.GetInt("early_payoff_fee_pct", -1) != EarlyPayoffFeePct) return false;
            if (raw.GetOrDefault("packages") is not List<object> packages || packages.Count != Ids.Count) return false;
            for (int i = 0; i < Ids.Count; i++)
            {
                if (packages[i] is not Dictionary<string, object> p || p.GetString("id", "") != Ids[i]) return false;
                if (!Whole(p.GetOrDefault("gross"), 1, MaxMoney) || !Whole(p.GetOrDefault("fee_pct"), 0, 50)
                    || !Whole(p.GetOrDefault("fee"), 0, MaxMoney) || !Whole(p.GetOrDefault("net"), 1, MaxMoney)) return false;
                if (!Whole(p.GetOrDefault("interest_pct"), 0, 200) || !Whole(p.GetOrDefault("total_repay"), 1, MaxMoney)) return false;
                if (!Whole(p.GetOrDefault("installments"), 1, 365) || !Whole(p.GetOrDefault("daily"), 1, MaxMoney)
                    || !Whole(p.GetOrDefault("min_trust"), 0, 100)) return false;
                var gross = p.GetInt("gross", 0);
                var fee = (int)Math.Ceiling(gross * (double)p.GetInt("fee_pct", 0) / 100.0);
                var total = (int)Math.Round(gross * (double)(100 + p.GetInt("interest_pct", 0)) / 100.0);
                var daily = (int)Math.Ceiling((double)total / p.GetInt("installments", 1));
                if (p.GetInt("fee", -1) != fee || p.GetInt("net", -1) != gross - fee || p.GetInt("total_repay", -1) != total || p.GetInt("daily", -1) != daily)
                    return false;
            }
            return true;
        }

        public static Dictionary<string, object> Catalog()
        {
            if (_catalog.Count == 0)
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(raw)) throw new InvalidOperationException("Invalid Data/loans_catalog.json");
                _catalog = raw;
            }
            return _catalog.Duplicate(true);
        }

        public static Dictionary<string, object> PackageInfo(string id)
        {
            if (_catalog.Count == 0) Catalog();
            foreach (var raw in _catalog.GetList("packages"))
            {
                if (raw is Dictionary<string, object> p && p.GetString("id", "") == id) return p.Duplicate(true);
            }
            return new Dictionary<string, object>();
        }

        public static List<object> Packages()
        {
            if (_catalog.Count == 0) Catalog();
            return _catalog.GetList("packages").Duplicate(true);
        }

        public static int CurrentDay(Dictionary<string, object> s) => Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));

        public static int AddWorkdays(int startDay, int count)
        {
            var d = Math.Max(1, startDay);
            var added = 0;
            while (added < count)
            {
                d++;
                if (!CalendarLedger.IsWeekend(d)) added++;
            }
            return d;
        }

        private static Dictionary<string, object> Book(Dictionary<string, object> s) => s.GetDict("bank_loans");
        private static Dictionary<string, object> Active(Dictionary<string, object> s) => Book(s).GetDict("active");

        public static bool HasActive(Dictionary<string, object> s) => Active(s).Count > 0;
        public static bool IsBanned(Dictionary<string, object> s)
        {
            var b = Book(s);
            return b.Count > 0 && CurrentDay(s) <= b.GetInt("ban_until_day", 0);
        }
        public static int BanUntilDay(Dictionary<string, object> s) => Book(s).GetInt("ban_until_day", 0);
        public static bool IsDefaulted(Dictionary<string, object> s) => Active(s).GetBool("defaulted", false);
        public static int OverdueBalance(Dictionary<string, object> s) => Active(s).GetInt("overdue", 0);

        public static int RemainingTotal(Dictionary<string, object> s)
        {
            var a = Active(s);
            return a.Count == 0 ? 0 : a.GetInt("remaining_total", 0) + a.GetInt("overdue", 0);
        }

        public static int DailyObligation(Dictionary<string, object> s)
        {
            var a = Active(s);
            if (a.Count == 0) return 0;
            var rem = a.GetInt("remaining_total", 0);
            return rem <= 0 ? 0 : Math.Min(a.GetInt("daily", 0), rem);
        }

        public static string CreditBlockReason(Dictionary<string, object> s)
        {
            if (Book(s).Count == 0) return "";
            if (OverdueBalance(s) > 0) return "loan_overdue";
            if (IsDefaulted(s) || IsBanned(s)) return "loan_default";
            return "";
        }

        public static string Reason(Dictionary<string, object> s, string id)
        {
            if (!Ids.Contains(id)) return "unknown";
            var pkg = PackageInfo(id);
            if (pkg.Count == 0) return "unknown";
            if (s.GetInt("phase", 0) > 8 || s.GetDict("office").Count == 0 || s.GetDict("office").ContainsKey("night")) return "unavailable";
            if (HasActive(s)) return "active_loan";
            if (IsBanned(s)) return "banned";
            if (s.GetInt("trust", 0) < pkg.GetInt("min_trust", 0)) return "trust";
            return "";
        }

        private static Dictionary<string, object> EnsureBook(Dictionary<string, object> s)
        {
            var b = s.GetDict("bank_loans");
            if (b.Count == 0)
            {
                b = new Dictionary<string, object>
                {
                    { "schema", 1 }, { "active", new Dictionary<string, object>() },
                    { "ban_until_day", 0 }, { "last_settled_day", 0 },
                    { "history_count", 0 }, { "defaults_count", 0 }
                };
                s["bank_loans"] = b;
            }
            return b;
        }

        public static bool Take(Dictionary<string, object> s, string id)
        {
            if (Reason(s, id) != "") return false;
            var pkg = PackageInfo(id);
            var b = EnsureBook(s);
            var gross = pkg.GetInt("gross", 0);
            var fee = pkg.GetInt("fee", 0);
            var net = pkg.GetInt("net", 0);
            s["cash"] = s.GetInt("cash", 0) + net;
            SimRecordCash(s, "loan_disbursement", gross);
            SimRecordCash(s, "loan_fee", fee);
            b["history_count"] = b.GetInt("history_count", 0) + 1;
            b["active"] = new Dictionary<string, object>
            {
                { "id", id }, { "gross", gross }, { "fee", fee }, { "net", net },
                { "interest_pct", pkg.GetInt("interest_pct", 0) }, { "total_repay", pkg.GetInt("total_repay", 0) },
                { "total_installments", pkg.GetInt("installments", 0) }, { "daily", pkg.GetInt("daily", 0) },
                { "paid_installments", 0 }, { "billed_installments", 0 },
                { "remaining_total", pkg.GetInt("total_repay", 0) }, { "overdue", 0 }, { "penalties", 0 },
                { "paid_total", 0 }, { "missed_streak", 0 }, { "defaulted", false },
                { "taken_day", CurrentDay(s) }
            };
            return true;
        }

        public static Dictionary<string, object> SettleDay(Dictionary<string, object> s, int closingDay)
        {
            var b = s.GetDict("bank_loans");
            if (b.Count == 0) return new Dictionary<string, object> { { "settled", false }, { "reason", "none" } };
            if (closingDay < 1 || CalendarLedger.IsWeekend(closingDay))
                return new Dictionary<string, object> { { "settled", false }, { "reason", "weekend" } };
            if (closingDay <= b.GetInt("last_settled_day", 0))
                return new Dictionary<string, object> { { "settled", false }, { "reason", "already_settled" } };
            b["last_settled_day"] = closingDay;
            var a = Active(s);
            if (a.Count == 0) return new Dictionary<string, object> { { "settled", false }, { "reason", "no_active" } };

            var dueToday = 0;
            var remTotal = a.GetInt("remaining_total", 0);
            if (remTotal > 0)
            {
                dueToday = Math.Min(a.GetInt("daily", 0), remTotal);
                a["remaining_total"] = remTotal - dueToday;
                a["billed_installments"] = a.GetInt("billed_installments", 0) + 1;
            }
            var overdue = a.GetInt("overdue", 0);
            var totalDue = overdue + dueToday;
            if (totalDue <= 0)
            {
                b["active"] = new Dictionary<string, object>();
                return new Dictionary<string, object> { { "settled", true }, { "paid", 0 }, { "closed", true }, { "missed", false }, { "defaulted", false } };
            }
            var reserve = s.GetDict("office").GetString("job", "") == "product" ? 180 : 0;
            var spendable = Math.Max(0, s.GetInt("cash", 0) - reserve);
            if (spendable >= totalDue)
            {
                s["cash"] = s.GetInt("cash", 0) - totalDue;
                SimRecordCash(s, "loan_payment", totalDue);
                a["paid_total"] = a.GetInt("paid_total", 0) + totalDue;
                a["paid_installments"] = a.GetInt("billed_installments", 0);
                a["overdue"] = 0;
                a["missed_streak"] = 0;
                var closed = a.GetInt("remaining_total", 0) == 0;
                if (closed) b["active"] = new Dictionary<string, object>();
                return new Dictionary<string, object> { { "settled", true }, { "paid", totalDue }, { "penalty", 0 }, { "missed", false }, { "defaulted", false }, { "closed", closed } };
            }
            var penaltyBase = dueToday > 0 ? dueToday : overdue;
            var penalty = (int)Math.Ceiling(penaltyBase * (double)LatePenaltyPct / 100.0);
            a["overdue"] = overdue + dueToday + penalty;
            a["penalties"] = a.GetInt("penalties", 0) + penalty;
            var streak = a.GetInt("missed_streak", 0) + 1;
            a["missed_streak"] = streak;
            s["trust"] = Math.Max(0, s.GetInt("trust", 0) - LateTrustPenalty);
            var justDefaulted = false;
            if (streak >= DefaultStreak && !a.GetBool("defaulted", false))
            {
                a["defaulted"] = true;
                justDefaulted = true;
                s["trust"] = Math.Max(0, s.GetInt("trust", 0) - DefaultTrustPenalty);
                b["defaults_count"] = b.GetInt("defaults_count", 0) + 1;
                b["ban_until_day"] = AddWorkdays(closingDay, DefaultBanWorkdays);
            }
            return new Dictionary<string, object> { { "settled", true }, { "paid", 0 }, { "penalty", penalty }, { "missed", true }, { "defaulted", justDefaulted }, { "closed", false } };
        }

        public static Dictionary<string, object> PayoffQuote(Dictionary<string, object> s)
        {
            var a = Active(s);
            if (a.Count == 0)
            {
                return new Dictionary<string, object>
                {
                    { "available", false }, { "reason", "no_active" }, { "remaining_installments", 0 },
                    { "remaining_principal", 0 }, { "overdue", 0 }, { "fee", 0 }, { "base", 0 }, { "total", 0 }
                };
            }
            var totalInst = Math.Max(1, a.GetInt("total_installments", 1));
            var remInst = Math.Max(0, totalInst - a.GetInt("billed_installments", 0));
            var remPrincipal = remInst > 0 ? (int)Math.Ceiling(a.GetInt("gross", 0) * (double)remInst / totalInst) : 0;
            var overdue = a.GetInt("overdue", 0);
            var baseAmt = remPrincipal + overdue;
            var fee = remPrincipal > 0 ? (int)Math.Ceiling(remPrincipal * (double)EarlyPayoffFeePct / 100.0) : 0;
            var total = baseAmt + fee;
            var why = "";
            if (s.GetInt("phase", 0) > 8 || s.GetDict("office").Count == 0 || s.GetDict("office").ContainsKey("night")) why = "unavailable";
            else if (s.GetInt("cash", 0) < total) why = "cash";
            return new Dictionary<string, object>
            {
                { "available", why == "" }, { "reason", why }, { "remaining_installments", remInst },
                { "remaining_principal", remPrincipal }, { "overdue", overdue }, { "base", baseAmt },
                { "fee", fee }, { "total", total }
            };
        }

        public static bool EarlyPayoff(Dictionary<string, object> s)
        {
            var q = PayoffQuote(s);
            if (!q.GetBool("available", false)) return false;
            s["cash"] = s.GetInt("cash", 0) - q.GetInt("total", 0);
            if (q.GetInt("base", 0) > 0) SimRecordCash(s, "loan_payment", q.GetInt("base", 0));
            if (q.GetInt("fee", 0) > 0) SimRecordCash(s, "loan_fee", q.GetInt("fee", 0));
            s.GetDict("bank_loans")["active"] = new Dictionary<string, object>();
            return true;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var b = Book(s);
            var a = Active(s);
            var day = CurrentDay(s);
            var banDay = b.GetInt("ban_until_day", 0);
            var banned = day <= banDay;
            var offers = new List<object>();
            foreach (var raw in Packages())
            {
                if (raw is not Dictionary<string, object> p) continue;
                var pid = p.GetString("id", "");
                var why = Reason(s, pid);
                var lastInst = p.GetInt("total_repay", 0) - p.GetInt("daily", 0) * (p.GetInt("installments", 0) - 1);
                offers.Add(new Dictionary<string, object>
                {
                    { "id", pid }, { "name_tr", p.GetString("name_tr", "") }, { "name_en", p.GetString("name_en", "") },
                    { "gross", p.GetInt("gross", 0) }, { "fee_pct", p.GetInt("fee_pct", 0) },
                    { "fee", p.GetInt("fee", 0) }, { "net", p.GetInt("net", 0) },
                    { "interest_pct", p.GetInt("interest_pct", 0) }, { "total_repay", p.GetInt("total_repay", 0) },
                    { "installments", p.GetInt("installments", 0) }, { "daily", p.GetInt("daily", 0) },
                    { "last_installment", lastInst }, { "min_trust", p.GetInt("min_trust", 0) },
                    { "enabled", why == "" }, { "reason", why }
                });
            }
            var activeView = new Dictionary<string, object>();
            if (a.Count > 0)
            {
                var remInst = Math.Max(0, a.GetInt("total_installments", 0) - a.GetInt("billed_installments", 0));
                var pkg = PackageInfo(a.GetString("id", ""));
                activeView = new Dictionary<string, object>
                {
                    { "id", a.GetString("id", "") },
                    { "name_tr", pkg.GetString("name_tr", a.GetString("id", "")) },
                    { "name_en", pkg.GetString("name_en", a.GetString("id", "")) },
                    { "gross", a.GetInt("gross", 0) }, { "total_repay", a.GetInt("total_repay", 0) },
                    { "total_installments", a.GetInt("total_installments", 0) }, { "daily", a.GetInt("daily", 0) },
                    { "next_due", DailyObligation(s) },
                    { "billed_installments", a.GetInt("billed_installments", 0) },
                    { "paid_installments", a.GetInt("paid_installments", 0) },
                    { "remaining_installments", remInst }, { "remaining_total", a.GetInt("remaining_total", 0) },
                    { "overdue", a.GetInt("overdue", 0) }, { "penalties", a.GetInt("penalties", 0) },
                    { "paid_total", a.GetInt("paid_total", 0) }, { "missed_streak", a.GetInt("missed_streak", 0) },
                    { "defaulted", a.GetBool("defaulted", false) }, { "taken_day", a.GetInt("taken_day", 1) }
                };
            }
            return new Dictionary<string, object>
            {
                { "offers", offers }, { "active", activeView }, { "payoff", PayoffQuote(s) },
                { "overdue", OverdueBalance(s) }, { "daily", DailyObligation(s) },
                { "remaining_total", RemainingTotal(s) }, { "defaulted", a.GetBool("defaulted", false) },
                { "banned", banned }, { "ban_until_day", banned ? banDay : 0 },
                { "block_reason", CreditBlockReason(s) },
                { "last_settled_day", b.GetInt("last_settled_day", 0) },
                { "history_count", b.GetInt("history_count", 0) },
                { "defaults_count", b.GetInt("defaults_count", 0) }
            };
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            if (raw.Count != 6 || raw.GetInt("schema", 0) != 1) return false;
            foreach (var k in new[] { "schema", "active", "ban_until_day", "last_settled_day", "history_count", "defaults_count" })
            {
                if (!raw.ContainsKey(k)) return false;
            }
            var current = state.GetDict("office").GetInt("day", state.GetDict("calendar").GetInt("last_day", state.GetInt("day", 1)));
            if (current < 1 || current > MaxDay) return false;
            if (!Whole(raw.GetOrDefault("ban_until_day"), 0, current + 16)) return false;
            if (!Whole(raw.GetOrDefault("last_settled_day"), 0, current)) return false;
            if (!Whole(raw.GetOrDefault("history_count"), 0, 100000) || !Whole(raw.GetOrDefault("defaults_count"), 0, 100000)) return false;
            if (raw.GetInt("defaults_count", 0) > raw.GetInt("history_count", 0)) return false;
            if (raw.GetInt("ban_until_day", 0) > 0 && raw.GetInt("defaults_count", 0) < 1) return false;
            if (raw.GetOrDefault("active") is not Dictionary<string, object> a) return false;
            if (raw.GetInt("history_count", 0) == 0 && a.Count > 0) return false;
            if (a.Count == 0) return true;
            if (a.Count != RequiredActiveKeys.Count) return false;
            foreach (var k in RequiredActiveKeys) if (!a.ContainsKey(k)) return false;
            var id = a.GetString("id", "");
            if (!Ids.Contains(id)) return false;
            var pkg = PackageInfo(id);
            if (pkg.Count == 0) return false;
            if (!Whole(a["gross"], 1, MaxMoney) || a.GetInt("gross", -1) != pkg.GetInt("gross", -2)) return false;
            if (!Whole(a["fee"], 0, MaxMoney) || a.GetInt("fee", -1) != pkg.GetInt("fee", -2)) return false;
            if (!Whole(a["net"], 1, MaxMoney) || a.GetInt("net", -1) != pkg.GetInt("net", -2)) return false;
            if (!Whole(a["interest_pct"], 0, 200) || a.GetInt("interest_pct", -1) != pkg.GetInt("interest_pct", -2)) return false;
            if (!Whole(a["total_repay"], 1, MaxMoney) || a.GetInt("total_repay", -1) != pkg.GetInt("total_repay", -2)) return false;
            if (!Whole(a["total_installments"], 1, 365) || a.GetInt("total_installments", -1) != pkg.GetInt("installments", -2)) return false;
            if (!Whole(a["daily"], 1, MaxMoney) || a.GetInt("daily", -1) != pkg.GetInt("daily", -2)) return false;
            var totalInst = a.GetInt("total_installments", 1);
            var billed = a.GetInt("billed_installments", 0);
            if (!Whole(a["billed_installments"], 0, totalInst) || !Whole(a["paid_installments"], 0, billed)) return false;
            if (!Whole(a["remaining_total"], 0, a.GetInt("total_repay", 0))) return false;
            var expectedRem = Math.Max(0, a.GetInt("total_repay", 0) - billed * a.GetInt("daily", 0));
            if (a.GetInt("remaining_total", -1) != expectedRem) return false;
            if (!Whole(a["overdue"], 0, MaxMoney) || !Whole(a["penalties"], 0, MaxMoney) || !Whole(a["paid_total"], 0, MaxMoney)) return false;
            var billedSum = a.GetInt("total_repay", 0) - a.GetInt("remaining_total", 0);
            if (billedSum + a.GetInt("penalties", 0) != a.GetInt("paid_total", 0) + a.GetInt("overdue", 0)) return false;
            if (!Whole(a["missed_streak"], 0, 10000) || a["defaulted"] is not bool defaulted) return false;
            if (!Whole(a["taken_day"], 1, current)) return false;
            var overdue = a.GetInt("overdue", 0);
            var streak = a.GetInt("missed_streak", 0);
            if (overdue == 0 && (a.GetInt("paid_installments", 0) != billed || streak != 0)) return false;
            if (overdue > 0 && (a.GetInt("paid_installments", 0) >= billed || streak < 1)) return false;
            if (streak >= DefaultStreak && (!defaulted || raw.GetInt("defaults_count", 0) < 1 || raw.GetInt("ban_until_day", 0) == 0)) return false;
            if (defaulted && (raw.GetInt("defaults_count", 0) < 1 || raw.GetInt("ban_until_day", 0) == 0)) return false;
            return true;
        }
    }
}
