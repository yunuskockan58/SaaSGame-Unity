using System;
using System.Collections.Generic;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class PrepaidContracts
    {
        public static readonly Dictionary<string, Dictionary<string, object>> Terms = new Dictionary<string, Dictionary<string, object>>
        {
            ["quarter"] = new Dictionary<string, object> { ["days"] = 10, ["discount_pct"] = 12, ["label_tr"] = "Dönemlik Peşin", ["label_en"] = "Quarterly Prepaid" },
            ["annual"] = new Dictionary<string, object> { ["days"] = 20, ["discount_pct"] = 22, ["label_tr"] = "Yıllık Peşin", ["label_en"] = "Annual Prepaid" },
        };
        public static readonly List<string> TermOrder = new List<string> { "quarter", "annual" };
        public const int MinSatisfaction = 60;
        public const int TrustPenalty = 6;
        public const int MaxHistory = 200;
        public const int MaxDay = 1000002;
        public const int MaxMoney = int.MaxValue;
        public static int MatureDayBonusPerSubscriber = 15;

        public static readonly List<string> ActiveKeys = new List<string>
        {
            "id", "name", "term", "daily_fee", "discount_pct", "start_day", "end_day",
            "total_days", "remaining_days", "paid_total", "signed_day", "last_settled_day",
        };
        public static readonly List<string> HistoryKeys = new List<string>
        {
            "id", "name", "term", "status", "daily_fee", "discount_pct", "start_day", "end_day",
            "total_days", "remaining_days", "paid_total", "signed_day", "closed_day", "refund_total", "refund_paid",
        };

        // Hook for sim object method (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        private static Dictionary<string, object> Read(Dictionary<string, object> s)
        {
            return s.TryGetValue("prepaid_contracts", out var obj) && obj is Dictionary<string, object> d
                ? d
                : new Dictionary<string, object>();
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var cur = Read(s);
            if (cur.IsEmpty())
            {
                cur = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["active"] = new Dictionary<string, object>(),
                    ["history"] = new List<object>(),
                    ["refund_due"] = 0,
                    ["total_income"] = 0,
                    ["total_refunded"] = 0,
                };
                s["prepaid_contracts"] = cur;
            }
            return cur;
        }

        public static int FirstWorkday(int day)
        {
            int d = Math.Max(1, day);
            while (CalendarLedger.IsWeekend(d)) d += 1;
            return d;
        }

        public static int AddWorkdaysFrom(int startDay, int totalDays)
        {
            int d = FirstWorkday(startDay);
            int left = Math.Max(0, totalDays - 1);
            while (left > 0)
            {
                d += 1;
                if (!CalendarLedger.IsWeekend(d)) left -= 1;
            }
            return d;
        }

        public static int PriceFor(int dailyFee, string term)
        {
            if (!Terms.TryGetValue(term, out var spec) || dailyFee <= 0) return 0;
            int days = spec.GetInt("days", 0);
            int keepPct = 100 - spec.GetInt("discount_pct", 0);
            return (int)Math.Round(dailyFee * days * keepPct / 100.0);
        }

        public static int RefundFor(int paidTotal, int remainingDays, int totalDays)
        {
            if (paidTotal <= 0 || remainingDays <= 0 || totalDays <= 0) return 0;
            return (int)Math.Ceiling((double)paidTotal * remainingDays / totalDays);
        }

        public static bool Available(Dictionary<string, object> s)
        {
            return s.GetBool("product", false)
                && s.GetInt("phase", 0) == 8
                && !s.GetDict("office").ContainsKey("night")
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);
        }

        private static int StartDayFor(Dictionary<string, object> row, int today)
        {
            string id = row.GetString("id", "");
            int joined = row.GetInt("joined_day", today);
            if (id.StartsWith("legacy-") || joined < today) return today;
            return joined + 1;
        }

        private static int DailyFee(Dictionary<string, object> s, Dictionary<string, object> row)
        {
            int bonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            return ManagedServices.BookingQuote(row, s.GetInt("trust", 0), s.GetInt("feature", 0), s.GetDict("subscribers").GetString("policy", "balanced"), bonus);
        }

        public static Dictionary<string, object> Quote(Dictionary<string, object> s, string subId, string term)
        {
            if (!TermOrder.Contains(term)) return new Dictionary<string, object>();
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8) return new Dictionary<string, object>();
            var book = Read(s);
            if (book.GetDict("active").ContainsKey(subId)) return new Dictionary<string, object>();

            Dictionary<string, object> target = null;
            foreach (var rObj in s.GetDict("subscribers").GetList("active"))
            {
                if (rObj is Dictionary<string, object> r && r.GetString("id", "") == subId)
                {
                    target = r;
                    break;
                }
            }
            if (target == null) return new Dictionary<string, object>();

            var spec = Terms[term];
            int fee = DailyFee(s, target);
            int totalDays = spec.GetInt("days", 0);
            int discountPct = spec.GetInt("discount_pct", 0);
            int listTotal = fee * totalDays;
            int paidTotal = PriceFor(fee, term);
            int today = s.GetInt("day", 1);
            int startDay = StartDayFor(target, today);
            int endDay = AddWorkdaysFrom(startDay, totalDays);
            int sat = target.GetInt("satisfaction", 0);
            bool avail = Available(s);
            bool eligible = avail && sat >= MinSatisfaction && fee > 0;
            string reason = "";
            if (!avail) reason = "phase";
            else if (sat < MinSatisfaction) reason = "satisfaction";
            else if (fee <= 0) reason = "fee";

            return new Dictionary<string, object>
            {
                ["id"] = subId,
                ["name"] = target.GetString("name", ""),
                ["term"] = term,
                ["label_tr"] = spec.GetString("label_tr", ""),
                ["label_en"] = spec.GetString("label_en", ""),
                ["daily_fee"] = fee,
                ["total_days"] = totalDays,
                ["discount_pct"] = discountPct,
                ["list_total"] = listTotal,
                ["discount_amount"] = listTotal - paidTotal,
                ["paid_total"] = paidTotal,
                ["start_day"] = startDay,
                ["end_day"] = endDay,
                ["refund_max"] = paidTotal,
                ["trust_penalty"] = TrustPenalty,
                ["satisfaction"] = sat,
                ["eligible"] = eligible,
                ["reason"] = reason,
            };
        }

        public static Dictionary<string, object> Sign(Dictionary<string, object> s, string subId, string term)
        {
            var q = Quote(s, subId, term);
            if (q.IsEmpty())
            {
                var book = Read(s);
                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["reason"] = book.GetDict("active").ContainsKey(subId) ? "active" : "invalid",
                };
            }
            if (!q.GetBool("eligible", false))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = q.GetString("reason", "") };

            var b = Ensure(s);
            int paid = q.GetInt("paid_total", 0);
            var entry = new Dictionary<string, object>
            {
                ["id"] = subId,
                ["name"] = q.GetString("name", ""),
                ["term"] = term,
                ["daily_fee"] = q.GetInt("daily_fee", 0),
                ["discount_pct"] = q.GetInt("discount_pct", 0),
                ["start_day"] = q.GetInt("start_day", 1),
                ["end_day"] = q.GetInt("end_day", 1),
                ["total_days"] = q.GetInt("total_days", 0),
                ["remaining_days"] = q.GetInt("total_days", 0),
                ["paid_total"] = paid,
                ["signed_day"] = s.GetInt("day", 1),
                ["last_settled_day"] = 0,
            };
            b.GetDict("active")[subId] = entry;
            b["total_income"] = b.GetInt("total_income", 0) + paid;
            s["cash"] = s.GetInt("cash", 0) + paid;
            SimRecordCash(s, "prepaid_income", paid);
            return new Dictionary<string, object> { ["ok"] = true, ["reason"] = "", ["data"] = entry.Duplicate(true) };
        }

        public static bool IsActiveFor(Dictionary<string, object> s, string subId)
        {
            var book = Read(s);
            return !book.IsEmpty() && book.GetDict("active").ContainsKey(subId);
        }

        public static bool IsCovered(Dictionary<string, object> s, string subId, int day)
        {
            var book = Read(s);
            if (book.IsEmpty()) return false;
            var active = book.GetDict("active");
            if (!active.TryGetValue(subId, out var cObj) || cObj is not Dictionary<string, object> c) return false;
            return day >= c.GetInt("start_day", MaxDay) && c.GetInt("remaining_days", 0) > 0;
        }

        public static int RemainingFor(Dictionary<string, object> s, string subId)
        {
            var book = Read(s);
            if (book.IsEmpty()) return 0;
            return book.GetDict("active").GetDict(subId).GetInt("remaining_days", 0);
        }

        private static void Archive(Dictionary<string, object> b, Dictionary<string, object> c, string status, int closedDay, int refundTotal, int refundPaid)
        {
            var rec = new Dictionary<string, object>
            {
                ["id"] = c.GetString("id", ""),
                ["name"] = c.GetString("name", ""),
                ["term"] = c.GetString("term", ""),
                ["status"] = status,
                ["daily_fee"] = c.GetInt("daily_fee", 0),
                ["discount_pct"] = c.GetInt("discount_pct", 0),
                ["start_day"] = c.GetInt("start_day", 1),
                ["end_day"] = c.GetInt("end_day", 1),
                ["total_days"] = c.GetInt("total_days", 0),
                ["remaining_days"] = c.GetInt("remaining_days", 0),
                ["paid_total"] = c.GetInt("paid_total", 0),
                ["signed_day"] = c.GetInt("signed_day", 1),
                ["closed_day"] = closedDay,
                ["refund_total"] = refundTotal,
                ["refund_paid"] = refundPaid,
            };
            var hist = b.GetList("history");
            if (hist.Count >= MaxHistory) hist.RemoveAt(0);
            hist.Add(rec);
        }

        public static bool ConsumeDay(Dictionary<string, object> s, string subId, int day)
        {
            var b = Read(s);
            if (b.IsEmpty()) return false;
            var active = b.GetDict("active");
            if (!active.ContainsKey(subId)) return false;
            var c = active.GetDict(subId);
            if (day < c.GetInt("start_day", 1) || day <= c.GetInt("last_settled_day", 0)) return false;
            if (CalendarLedger.IsWeekend(day)) return false;
            c["last_settled_day"] = day;
            int rem = Math.Max(0, c.GetInt("remaining_days", 0) - 1);
            c["remaining_days"] = rem;
            if (rem <= 0)
            {
                active.Remove(subId);
                Archive(b, c, "completed", day, 0, 0);
            }
            return true;
        }

        private static int TriggerRefund(Dictionary<string, object> s, string subId, string status, int day)
        {
            var b = Read(s);
            if (b.IsEmpty()) return 0;
            var active = b.GetDict("active");
            if (!active.ContainsKey(subId)) return 0;
            var c = active.GetDict(subId);
            active.Remove(subId);
            int refund = RefundFor(c.GetInt("paid_total", 0), c.GetInt("remaining_days", 0), c.GetInt("total_days", 0));
            int cash = s.GetInt("cash", 0);
            int paid = Math.Min(Math.Max(0, cash), refund);
            if (paid > 0)
            {
                s["cash"] = cash - paid;
                SimRecordCash(s, "prepaid_refund", paid);
            }
            int due = refund - paid;
            if (due > 0) b["refund_due"] = b.GetInt("refund_due", 0) + due;
            b["total_refunded"] = b.GetInt("total_refunded", 0) + paid;
            s["trust"] = Math.Max(0, s.GetInt("trust", 0) - TrustPenalty);
            Archive(b, c, status, day, refund, paid);
            return refund;
        }

        public static int OnChurn(Dictionary<string, object> s, string subId, int day) => TriggerRefund(s, subId, "churn", day);

        public static int OnSlaBreach(Dictionary<string, object> s, string subId, int day) => TriggerRefund(s, subId, "sla_breach", day);

        public static int CollectDue(Dictionary<string, object> s)
        {
            var b = Read(s);
            if (b.IsEmpty()) return 0;
            int due = b.GetInt("refund_due", 0);
            if (due <= 0) return 0;
            int cash = s.GetInt("cash", 0);
            int paid = Math.Min(Math.Max(0, cash), due);
            if (paid <= 0) return 0;
            s["cash"] = cash - paid;
            SimRecordCash(s, "prepaid_refund", paid);
            b["refund_due"] = due - paid;
            b["total_refunded"] = b.GetInt("total_refunded", 0) + paid;
            return paid;
        }

        public static int Liability(Dictionary<string, object> s)
        {
            var b = Read(s);
            if (b.IsEmpty()) return 0;
            int total = 0;
            foreach (var cObj in b.GetDict("active").Values)
                if (cObj is Dictionary<string, object> c)
                    total += RefundFor(c.GetInt("paid_total", 0), c.GetInt("remaining_days", 0), c.GetInt("total_days", 0));
            return total;
        }

        public static int RefundDue(Dictionary<string, object> s) => Read(s).GetInt("refund_due", 0);

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var b = Read(s);
            var activeMap = b.GetDict("active");
            var activeRows = new List<Dictionary<string, object>>();
            foreach (var kv in activeMap)
            {
                if (kv.Value is not Dictionary<string, object> c) continue;
                var spec = Terms[c.GetString("term", "quarter")];
                var row = c.Duplicate(true);
                int startDay = c.GetInt("start_day", 1);
                int endDay = c.GetInt("end_day", 1);
                row["refund_risk"] = RefundFor(c.GetInt("paid_total", 0), c.GetInt("remaining_days", 0), c.GetInt("total_days", 0));
                row["label_tr"] = spec.GetString("label_tr", "");
                row["label_en"] = spec.GetString("label_en", "");
                row["start_date_tr"] = OfficeClock.DateText(startDay, false);
                row["start_date_en"] = OfficeClock.DateText(startDay, true);
                row["end_date_tr"] = OfficeClock.DateText(endDay, false);
                row["end_date_en"] = OfficeClock.DateText(endDay, true);
                activeRows.Add(row);
            }
            activeRows.Sort((a, bb) =>
            {
                int cmp = a.GetInt("end_day", 0).CompareTo(bb.GetInt("end_day", 0));
                return cmp != 0 ? cmp : string.CompareOrdinal(a.GetString("id", ""), bb.GetString("id", ""));
            });

            var eligible = new List<object>();
            var ineligible = new List<object>();
            if (s.GetBool("product", false) && s.GetInt("phase", 0) == 8)
            {
                foreach (var rObj in s.GetDict("subscribers").GetList("active"))
                {
                    if (rObj is not Dictionary<string, object> r) continue;
                    string sid = r.GetString("id", "");
                    if (activeMap.ContainsKey(sid)) continue;
                    var qQuarter = Quote(s, sid, "quarter");
                    var qAnnual = Quote(s, sid, "annual");
                    int sat = r.GetInt("satisfaction", 0);
                    var item = new Dictionary<string, object>
                    {
                        ["id"] = sid,
                        ["name"] = r.GetString("name", ""),
                        ["plan"] = r.GetString("plan", "starter"),
                        ["satisfaction"] = sat,
                        ["daily_fee"] = qQuarter.GetInt("daily_fee", 0),
                        ["eligible"] = qQuarter.GetBool("eligible", false),
                        ["reason"] = qQuarter.GetString("reason", ""),
                        ["quarter"] = qQuarter,
                        ["annual"] = qAnnual,
                    };
                    if (sat >= MinSatisfaction) eligible.Add(item);
                    else ineligible.Add(item);
                }
            }

            var historyRows = new List<object>();
            var hist = b.GetList("history");
            for (int i = hist.Count - 1; i >= 0; i--)
                if (hist[i] is Dictionary<string, object> hd) historyRows.Add(hd.Duplicate(true));

            return new Dictionary<string, object>
            {
                ["available"] = Available(s),
                ["day"] = s.GetInt("day", 1),
                ["active"] = activeRows.Cast<object>().ToList(),
                ["eligible"] = eligible,
                ["ineligible"] = ineligible,
                ["history"] = historyRows,
                ["liability"] = Liability(s),
                ["refund_due"] = RefundDue(s),
                ["total_income"] = b.GetInt("total_income", 0),
                ["total_refunded"] = b.GetInt("total_refunded", 0),
                ["trust_penalty"] = TrustPenalty,
                ["min_satisfaction"] = MinSatisfaction,
            };
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> raw || raw.IsEmpty() || raw.Count != 6) return false;
            foreach (var k in new[] { "schema", "active", "history", "refund_due", "total_income", "total_refunded" })
                if (!raw.ContainsKey(k)) return false;
            if (!Whole(raw["schema"], 1, 1)) return false;
            if (!state.GetBool("product", false) || state.GetInt("phase", 0) < 8) return false;
            if (!Whole(raw["refund_due"], 0, MaxMoney) || !Whole(raw["total_income"], 0, MaxMoney) || !Whole(raw["total_refunded"], 0, MaxMoney))
                return false;
            if (raw["active"] is not Dictionary<string, object> active || raw["history"] is not List<object> history || history.Count > MaxHistory)
                return false;

            var subs = state.GetDict("subscribers");
            var activeIds = new HashSet<string>();
            var allIds = new HashSet<string>();
            var churnIds = new HashSet<string>();
            foreach (var rObj in subs.GetList("active"))
                if (rObj is Dictionary<string, object> r && r.TryGetValue("id", out var id) && id is string sid) { activeIds.Add(sid); allIds.Add(sid); }
            foreach (var rObj in subs.GetList("churn"))
                if (rObj is Dictionary<string, object> r && r.TryGetValue("id", out var id) && id is string sid) { churnIds.Add(sid); allIds.Add(sid); }

            int day = state.GetInt("day", MaxDay);
            int sumIncome = 0;
            int sumRefundTotal = 0;
            int sumRefundPaid = 0;

            foreach (var kv in active)
            {
                if (!activeIds.Contains(kv.Key) || kv.Value is not Dictionary<string, object> c || c.Count != ActiveKeys.Count)
                    return false;
                foreach (var k in ActiveKeys) if (!c.ContainsKey(k)) return false;
                if (c.GetString("id", "") != kv.Key || string.IsNullOrEmpty(c.GetString("name", ""))) return false;
                string term = c.GetString("term", "");
                if (!TermOrder.Contains(term)) return false;
                var spec = Terms[term];
                int specDays = spec.GetInt("days", 0);
                int specDisc = spec.GetInt("discount_pct", 0);
                if (!Whole(c["total_days"], specDays, specDays) || !Whole(c["discount_pct"], specDisc, specDisc) || !Whole(c["daily_fee"], 1, 10000))
                    return false;
                int expectedPaid = PriceFor(c.GetInt("daily_fee"), term);
                if (!Whole(c["paid_total"], expectedPaid, expectedPaid)) return false;
                if (!Whole(c["signed_day"], 1, day)) return false;
                int signedDay = c.GetInt("signed_day");
                if (!Whole(c["start_day"], signedDay, MaxDay)) return false;
                int startDay = c.GetInt("start_day");
                int expEnd = AddWorkdaysFrom(startDay, specDays);
                if (!Whole(c["end_day"], expEnd, expEnd)) return false;
                if (!Whole(c["remaining_days"], 1, specDays)) return false;
                if (!Whole(c["last_settled_day"], 0, day)) return false;
                int lsd = c.GetInt("last_settled_day");
                if (lsd > 0 && lsd < startDay) return false;
                sumIncome += expectedPaid;
            }

            var seenHistory = new HashSet<string>();
            foreach (var hObj in history)
            {
                if (hObj is not Dictionary<string, object> h || h.Count != HistoryKeys.Count) return false;
                foreach (var k in HistoryKeys) if (!h.ContainsKey(k)) return false;
                string hid = h.GetString("id", "");
                if (!allIds.Contains(hid) || string.IsNullOrEmpty(h.GetString("name", ""))) return false;
                string term = h.GetString("term", "");
                string status = h.GetString("status", "");
                if (!TermOrder.Contains(term) || (status != "completed" && status != "churn" && status != "sla_breach")) return false;
                var spec = Terms[term];
                int specDays = spec.GetInt("days", 0);
                int specDisc = spec.GetInt("discount_pct", 0);
                if (!Whole(h["total_days"], specDays, specDays) || !Whole(h["discount_pct"], specDisc, specDisc) || !Whole(h["daily_fee"], 1, 10000))
                    return false;
                int expectedPaid = PriceFor(h.GetInt("daily_fee"), term);
                if (!Whole(h["paid_total"], expectedPaid, expectedPaid)) return false;
                if (!Whole(h["signed_day"], 1, day)) return false;
                int signedDay = h.GetInt("signed_day");
                if (!Whole(h["start_day"], signedDay, MaxDay)) return false;
                int startDay = h.GetInt("start_day");
                int expEnd = AddWorkdaysFrom(startDay, specDays);
                if (!Whole(h["end_day"], expEnd, expEnd)) return false;
                if (!Whole(h["closed_day"], signedDay, day)) return false;
                int closedDay = h.GetInt("closed_day");
                if (!Whole(h["remaining_days"], 0, specDays)) return false;
                if (status == "completed")
                {
                    if (h.GetInt("remaining_days") != 0 || !Whole(h["refund_total"], 0, 0) || !Whole(h["refund_paid"], 0, 0))
                        return false;
                }
                else
                {
                    if (status == "churn" && !churnIds.Contains(hid)) return false;
                    int expRefund = RefundFor(expectedPaid, h.GetInt("remaining_days"), specDays);
                    if (!Whole(h["refund_total"], expRefund, expRefund) || !Whole(h["refund_paid"], 0, expRefund))
                        return false;
                }
                string hkey = $"{hid}|{startDay}|{closedDay}";
                if (!seenHistory.Add(hkey)) return false;
                sumIncome += expectedPaid;
                sumRefundTotal += h.GetInt("refund_total");
                sumRefundPaid += h.GetInt("refund_paid");
            }

            if (history.Count < MaxHistory)
            {
                if (raw.GetInt("total_income") != sumIncome) return false;
                if (raw.GetInt("total_refunded") < sumRefundPaid) return false;
                if (raw.GetInt("total_refunded") + raw.GetInt("refund_due") != sumRefundTotal) return false;
            }
            else if (raw.GetInt("total_income") < sumIncome || raw.GetInt("total_refunded") < sumRefundPaid)
            {
                return false;
            }
            return true;
        }
    }
}
