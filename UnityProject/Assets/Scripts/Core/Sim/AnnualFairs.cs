using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class AnnualFairs
    {
        public const string Source = "Data/fairs_catalog.json";
        public static readonly List<string> Tiers = new List<string> { "skip", "visit", "booth" };
        public static readonly List<string> LeadKinds = new List<string> { "booking", "db", "vps" };
        public static readonly List<string> LeadStatuses = new List<string> { "hot", "converted", "engaged", "cooled", "declined" };
        public const int LeadCoolDays = 5;
        public const int MaxDecisions = 400;
        public const int MaxLeads = 800;
        public const int MaxMoney = int.MaxValue;
        public const double BoothEnergyCost = 5.0;
        public const double BoothStressCost = 4.0;

        public static readonly List<string> BookingNames = new List<string>
        {
            "Ege Randevu", "Kuzey Klinik", "Marmara Sağlık", "Atılım Stüdyo",
            "Defne Optik", "Bosphorus Pilates", "Çamlıca Diş", "Pınar Fizyoterapi"
        };
        public static readonly List<string> DbNames = new List<string>
        {
            "Anadolu Veri A.Ş.", "Kıyı Finans DB", "Sektör Analitik", "Lojistik Bulut"
        };
        public static readonly List<string> VpsNames = new List<string>
        {
            "BulutKule Medya", "Martı Dijital", "Rüzgar Barındırma", "Atlas API"
        };
        public static readonly List<string> MonthTr = new List<string> { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
        public static readonly List<string> MonthEn = new List<string> { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        // Hooks wired to SaaSGame.Core.Sim.SaasSubscribers / sim host in Issue #6-#8 / Kapı 2
        public static Dictionary<string, int> SubscriberPrice = new Dictionary<string, int> { { "starter", 115 }, { "business", 240 }, { "pro", 450 } };
        public static Dictionary<string, int> SubscriberSupport = new Dictionary<string, int> { { "starter", 1 }, { "business", 2 }, { "pro", 4 } };
        public static Dictionary<string, int> SubscriberVersion = new Dictionary<string, int> { { "starter", 1 }, { "business", 2 }, { "pro", 3 } };
        public static Action<Dictionary<string, object>> SubscribersEnsure = _ => { };
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, string, int> SimCountRole = (_, _) => 0;
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        private static Dictionary<string, object> Answer(bool ok, string reason = "", Dictionary<string, object> data = null)
            => new Dictionary<string, object> { { "ok", ok }, { "reason", reason }, { "data", data ?? new Dictionary<string, object>() } };

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.GetInt("schema", 0) != 1) return false;
            if (!Whole(raw.GetOrDefault("upcoming_workdays"), 1, 60)) return false;
            var rawTiers = raw.GetList("tiers");
            if (rawTiers.Count != Tiers.Count) return false;
            for (int i = 0; i < Tiers.Count; i++) if (rawTiers[i]?.ToString() != Tiers[i]) return false;
            var fairs = raw.GetList("fairs");
            if (fairs.Count < 4) return false;
            var seenIds = new HashSet<string>();
            foreach (var fObj in fairs)
            {
                if (fObj is not Dictionary<string, object> f) return false;
                var fid = f.GetString("id", "");
                if (string.IsNullOrEmpty(fid) || !seenIds.Add(fid)) return false;
                if (!Whole(f.GetOrDefault("quarter"), 1, 4) || !Whole(f.GetOrDefault("month"), 1, 12)) return false;
                if (!Whole(f.GetOrDefault("start_day"), 1, 28) || !Whole(f.GetOrDefault("end_day"), f.GetInt("start_day", 1), 31)) return false;
                foreach (var tk in new[] { "name_tr", "name_en", "desc_tr", "desc_en" })
                    if (string.IsNullOrEmpty(f.GetString(tk, ""))) return false;
                var opts = f.GetDict("options");
                if (opts.Count != Tiers.Count) return false;
                foreach (var t in Tiers)
                {
                    var o = opts.GetDict(t);
                    if (o.Count == 0) return false;
                    foreach (var nk in new[] { "cost", "founder_hours", "trust_gain", "booking_leads", "db_leads", "vps_leads", "sat" })
                        if (!Whole(o.GetOrDefault(nk), 0, 10000)) return false;
                    var plan = o.GetString("lead_plan", "");
                    if (o.GetInt("booking_leads", 0) > 0 && plan != "starter" && plan != "business" && plan != "pro") return false;
                    if (o.GetInt("booking_leads", 0) == 0 && plan != "") return false;
                    if (t == "skip" && (o.GetInt("cost", 0) != 0 || o.GetInt("founder_hours", 0) != 0 || o.GetInt("trust_gain", 0) != 0
                        || o.GetInt("booking_leads", 0) != 0 || o.GetInt("db_leads", 0) != 0 || o.GetInt("vps_leads", 0) != 0)) return false;
                }
            }
            return true;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cache.Count == 0)
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(raw)) throw new InvalidOperationException("Invalid Data/fairs_catalog.json");
                _cache = raw;
            }
            return _cache;
        }

        public static Dictionary<string, object> Catalog() => Cfg().Duplicate(true);
        public static int UpcomingWindow() => Cfg().GetInt("upcoming_workdays", 10);

        public static Dictionary<string, object> FairDef(string fairId)
        {
            foreach (var raw in Cfg().GetList("fairs"))
                if (raw is Dictionary<string, object> f && f.GetString("id", "") == fairId) return f;
            return new Dictionary<string, object>();
        }

        public static List<string> FairIds()
        {
            var result = new List<string>();
            foreach (var raw in Cfg().GetList("fairs"))
                if (raw is Dictionary<string, object> f) result.Add(f.GetString("id", ""));
            return result;
        }

        private static int CivilDay(Dictionary<string, object> s) => Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));

        public static int CivilDayForDate(int year, int month, int day)
        {
            var unix = new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
            return (int)Math.Round((unix - CalendarLedger.StartUtc) / 86400.0) + 1;
        }

        public static int WorkdaysBetween(int fromDay, int toDay)
        {
            if (toDay <= fromDay) return 0;
            var count = 0;
            for (int d = fromDay + 1; d <= toDay; d++)
                if (!CalendarLedger.IsWeekend(d)) count++;
            return count;
        }

        public static string DateRangeText(int year, Dictionary<string, object> fair, bool en)
        {
            var m = MathHelpers.Clampi(fair.GetInt("month", 1), 1, 12) - 1;
            var monthName = (en ? MonthEn : MonthTr)[m];
            var sd = fair.GetInt("start_day", 1);
            var ed = fair.GetInt("end_day", 1);
            return en ? $"{monthName} {sd}–{ed}, {year}" : $"{sd}–{ed} {monthName} {year}";
        }

        private static string DecisionKey(int year, string fairId) => $"{year}:{fairId}";

        private static Dictionary<string, object> FindDecision(Dictionary<string, object> book, int year, string fairId)
        {
            var target = DecisionKey(year, fairId);
            foreach (var raw in book.GetList("decisions"))
                if (raw is Dictionary<string, object> rec && rec.GetString("key", "") == target) return rec;
            return new Dictionary<string, object>();
        }

        private static int FairIndex(string fairId)
        {
            var list = Cfg().GetList("fairs");
            for (int i = 0; i < list.Count; i++)
                if (list[i] is Dictionary<string, object> f && f.GetString("id", "") == fairId) return i;
            return 0;
        }

        public static string BookingLeadId(int year, string fairId, int idx) => $"fair-booking-{year}-{fairId}-{idx}";
        public static string BookingLeadName(int year, string fairId, int idx) => BookingNames[MathHelpers.PosMod(year * 3 + FairIndex(fairId) * 2 + idx, BookingNames.Count)];
        public static string PipelineLeadId(string kind, int year, string fairId, int idx) => $"fair-{kind}-{year}-{fairId}-{idx}";
        public static string PipelineLeadName(string kind, int year, string fairId, int idx)
        {
            var pool = kind == "db" ? DbNames : VpsNames;
            return pool[MathHelpers.PosMod(year * 5 + FairIndex(fairId) + idx, pool.Count)];
        }
        private static int EstDailyForKind(string kind) => kind == "db" ? 150 : 185;

        private static bool InFairWindow(int civilDay, int year, Dictionary<string, object> fair)
        {
            var d = CalendarLedger.Date(civilDay);
            return d["year"] == year && d["month"] == fair.GetInt("month", 0)
                && d["day"] >= fair.GetInt("start_day", 0) && d["day"] <= fair.GetInt("end_day", 0);
        }

        private static Dictionary<string, object> QuoteOptions(Dictionary<string, object> s, int year, Dictionary<string, object> fair, string status)
        {
            var outDict = new Dictionary<string, object>();
            var live = s.GetInt("phase", 0) == 8 && s.GetBool("product", false) && !s.GetDict("office").ContainsKey("night");
            var book = s.GetDict("annual_fairs");
            var already = FindDecision(book, year, fair.GetString("id", "")).Count > 0;
            var opts = fair.GetDict("options");
            foreach (var t in Tiers)
            {
                var spec = opts.GetDict(t);
                var cost = spec.GetInt("cost", 0);
                var hours = spec.GetInt("founder_hours", 0);
                var why = "";
                if (already) why = "decided";
                else if (!live) why = "phase";
                else if (status == "ended") why = "ended";
                else if (status != "active") why = "date";
                else if (cost > 0 && s.GetInt("cash", 0) < cost) why = "cash";
                else if (hours > 0 && s.GetInt("time", 0) < hours) why = "time";
                outDict[t] = new Dictionary<string, object>
                {
                    { "tier", t }, { "cost", cost }, { "founder_hours", hours },
                    { "trust_gain", spec.GetInt("trust_gain", 0) },
                    { "booking_leads", spec.GetInt("booking_leads", 0) },
                    { "db_leads", spec.GetInt("db_leads", 0) },
                    { "vps_leads", spec.GetInt("vps_leads", 0) },
                    { "lead_plan", spec.GetString("lead_plan", "") },
                    { "sat", spec.GetInt("sat", 0) },
                    { "eligible", why == "" }, { "reason", why }
                };
            }
            return outDict;
        }

        private static Dictionary<string, object> StatusForEntry(Dictionary<string, object> s, int year, Dictionary<string, object> fair, int civilDay, Dictionary<string, object> book)
        {
            var fid = fair.GetString("id", "");
            var startCd = CivilDayForDate(year, fair.GetInt("month", 1), fair.GetInt("start_day", 1));
            var endCd = CivilDayForDate(year, fair.GetInt("month", 1), fair.GetInt("end_day", 1));
            var decision = FindDecision(book, year, fid);
            var wdays = WorkdaysBetween(civilDay, startCd);
            var status = decision.Count > 0 ? "decided"
                : (civilDay >= startCd && civilDay <= endCd ? "active"
                : (civilDay < startCd ? (wdays <= UpcomingWindow() ? "upcoming" : "scheduled") : "ended"));
            return new Dictionary<string, object>
            {
                { "id", fid }, { "year", year }, { "quarter", fair.GetInt("quarter", 1) },
                { "month", fair.GetInt("month", 1) }, { "start_day", fair.GetInt("start_day", 1) },
                { "end_day", fair.GetInt("end_day", 1) }, { "start_civil", startCd }, { "end_civil", endCd },
                { "workdays_left", wdays }, { "days_left", Math.Max(0, startCd - civilDay) },
                { "name_tr", fair.GetString("name_tr", "") }, { "name_en", fair.GetString("name_en", "") },
                { "desc_tr", fair.GetString("desc_tr", "") }, { "desc_en", fair.GetString("desc_en", "") },
                { "status", status }, { "chosen_tier", decision.GetString("tier", "") },
                { "decision", decision.Count > 0 ? decision.Duplicate(true) : new Dictionary<string, object>() },
                { "options", QuoteOptions(s, year, fair, status) }
            };
        }

        public static string ReasonText(string reason, bool en) => reason switch
        {
            "decided" => en ? "Already decided" : "Karar verildi",
            "phase" => en ? "Live SaaS office required" : "Canlı SaaS ofisi gerekli",
            "ended" => en ? "Fair has ended" : "Fuar sona erdi",
            "date" => en ? "Outside fair dates" : "Tarih dışı",
            "cash" => en ? "Not enough cash" : "Kasa yetersiz",
            "time" => en ? "Not enough founder hours" : "Kurucu saati yetersiz",
            "sales_required" => en ? "Sales representative required to convert this lead" : "Bu fırsatı dönüştürmek için Satış çalışanı gerekli",
            "cooled" => en ? "Lead has cooled down" : "Fırsat soğudu",
            "used" => en ? "Lead already processed" : "Fırsat zaten işlendi",
            _ => ""
        };

        public static List<object> Schedule(Dictionary<string, object> s)
        {
            var cd = CivilDay(s);
            var year = CalendarLedger.Date(cd)["year"];
            var book = s.GetDict("annual_fairs");
            var result = new List<object>();
            foreach (var raw in Cfg().GetList("fairs"))
                if (raw is Dictionary<string, object> f) result.Add(StatusForEntry(s, year, f, cd, book));
            return result;
        }

        public static Dictionary<string, object> HudAlert(Dictionary<string, object> s)
        {
            if (s.GetInt("phase", 0) != 8 || !s.GetBool("product", false) || s.GetDict("office").ContainsKey("night"))
                return new Dictionary<string, object>();
            var items = Schedule(s);
            foreach (var raw in items)
                if (raw is Dictionary<string, object> entry && entry.GetString("status", "") == "active") return entry;
            foreach (var raw in items)
                if (raw is Dictionary<string, object> entry && entry.GetString("status", "") == "upcoming") return entry;
            return new Dictionary<string, object>();
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var book = s.GetDict("annual_fairs");
            if (book.Count == 0)
            {
                book = new Dictionary<string, object>
                {
                    { "schema", 1 }, { "decisions", new List<object>() },
                    { "leads", new List<object>() }, { "cost_days", new Dictionary<string, object>() }
                };
                s["annual_fairs"] = book;
            }
            return book;
        }

        private static void ApplyBoothFocusCost(Dictionary<string, object> s)
        {
            var workers = s.GetDict("office").GetDict("crew").GetList("workers");
            if (workers.Count == 0) return;
            var people = SimEmployees(s);
            var count = Math.Min(workers.Count, people.Count);
            for (int i = 0; i < count; i++)
            {
                if (people[i] == null || people[i].Count == 0) continue;
                if (workers[i] is not Dictionary<string, object> w || w.GetString("duty", "auto") == "off") continue;
                var needs = w.ContainsKey("needs") ? w.GetDict("needs").Duplicate(false) : CrewNeeds.Seed();
                needs["energy"] = Math.Floor(10000.0 * Math.Clamp(needs.GetDouble("energy", 82.0) - BoothEnergyCost, 0.0, 100.0) + 0.50000001) / 10000.0;
                needs["stress"] = Math.Floor(10000.0 * Math.Clamp(needs.GetDouble("stress", 22.0) + BoothStressCost, 0.0, 100.0) + 0.50000001) / 10000.0;
                w["needs"] = needs;
            }
        }

        public static Dictionary<string, object> Choose(Dictionary<string, object> s, string fairId, string tier)
        {
            if (!Tiers.Contains(tier)) return Answer(false, "tier");
            var fair = FairDef(fairId);
            if (fair.Count == 0) return Answer(false, "missing");
            if (s.GetInt("phase", 0) != 8 || !s.GetBool("product", false) || s.GetDict("office").ContainsKey("night")) return Answer(false, "phase");
            var cd = CivilDay(s);
            var year = CalendarLedger.Date(cd)["year"];
            var startCd = CivilDayForDate(year, fair.GetInt("month", 1), fair.GetInt("start_day", 1));
            var endCd = CivilDayForDate(year, fair.GetInt("month", 1), fair.GetInt("end_day", 1));
            if (FindDecision(s.GetDict("annual_fairs"), year, fairId).Count > 0) return Answer(false, "decided");
            if (cd > endCd) return Answer(false, "ended");
            if (cd < startCd) return Answer(false, "date");
            var spec = fair.GetDict("options").GetDict(tier);
            var cost = spec.GetInt("cost", 0);
            var hours = spec.GetInt("founder_hours", 0);
            if (cost > 0 && s.GetInt("cash", 0) < cost) return Answer(false, "cash");
            if (hours > 0 && s.GetInt("time", 0) < hours) return Answer(false, "time");

            var book = Ensure(s);
            var sday = s.GetInt("day", 1);
            var trustGain = 0;
            if (tier != "skip")
            {
                if (cost > 0)
                {
                    s["cash"] = s.GetInt("cash", 0) - cost;
                    SimRecordCash(s, "fair_cost", cost);
                    var costDays = book.GetDict("cost_days");
                    var dk = cd.ToString();
                    costDays[dk] = costDays.GetInt(dk, 0) + cost;
                    book["cost_days"] = costDays;
                }
                if (hours > 0) s["time"] = s.GetInt("time", 0) - hours;
                trustGain = Math.Min(spec.GetInt("trust_gain", 0), 100 - s.GetInt("trust", 0));
                s["trust"] = s.GetInt("trust", 0) + trustGain;
                if (tier == "booth") ApplyBoothFocusCost(s);
                var leads = book.GetList("leads");
                var bCount = spec.GetInt("booking_leads", 0);
                var bPlan = spec.GetString("lead_plan", "starter");
                var bSat = spec.GetInt("sat", 76);
                for (int idx = 1; idx <= bCount; idx++)
                {
                    leads.Add(new Dictionary<string, object>
                    {
                        { "id", BookingLeadId(year, fairId, idx) }, { "kind", "booking" }, { "fair_id", fairId },
                        { "year", year }, { "day", sday }, { "expires_day", sday + LeadCoolDays },
                        { "name", BookingLeadName(year, fairId, idx) }, { "plan", bPlan }, { "sat", bSat },
                        { "est_daily", SubscriberPrice.TryGetValue(bPlan, out var ep) ? ep : 115 }, { "status", "hot" }
                    });
                }
                foreach (var kind in new[] { "db", "vps" })
                {
                    var count = spec.GetInt(kind + "_leads", 0);
                    for (int idx = 1; idx <= count; idx++)
                    {
                        leads.Add(new Dictionary<string, object>
                        {
                            { "id", PipelineLeadId(kind, year, fairId, idx) }, { "kind", kind }, { "fair_id", fairId },
                            { "year", year }, { "day", sday }, { "expires_day", sday + LeadCoolDays },
                            { "name", PipelineLeadName(kind, year, fairId, idx) }, { "plan", "" }, { "sat", 0 },
                            { "est_daily", EstDailyForKind(kind) }, { "status", "hot" }
                        });
                    }
                }
            }
            var rec = new Dictionary<string, object>
            {
                { "key", DecisionKey(year, fairId) }, { "year", year }, { "fair_id", fairId }, { "tier", tier },
                { "cost", cost }, { "founder_hours", hours }, { "trust_gain", trustGain },
                { "day", sday }, { "civil_day", cd },
                { "booking_leads", spec.GetInt("booking_leads", 0) },
                { "db_leads", spec.GetInt("db_leads", 0) }, { "vps_leads", spec.GetInt("vps_leads", 0) }
            };
            book.GetList("decisions").Add(rec);
            return Answer(true, "", rec.Duplicate(true));
        }

        private static int FounderConvertedCount(Dictionary<string, object> s, int year, string fairId)
        {
            var count = 0;
            foreach (var raw in s.GetDict("annual_fairs").GetList("leads"))
            {
                if (raw is Dictionary<string, object> row && row.GetInt("year", 0) == year && row.GetString("fair_id", "") == fairId
                    && row.GetString("kind", "") == "booking" && row.GetString("status", "") == "converted") count++;
            }
            return count;
        }

        private static void PushBookingLead(Dictionary<string, object> s, Dictionary<string, object> row, string plan, int sat)
        {
            SubscribersEnsure(s);
            var lid = row.GetString("id", "");
            var subs = s.GetDict("subscribers");
            if (!s.ContainsKey("subscribers")) s["subscribers"] = subs;
            var leads = subs.GetList("leads");
            foreach (var ex in leads)
                if (ex is Dictionary<string, object> ed && ed.GetString("id", "") == lid) return;
            leads.Add(new Dictionary<string, object>
            {
                { "id", lid }, { "name", row.GetString("name", "") }, { "plan", plan },
                { "daily_fee", SubscriberPrice.TryGetValue(plan, out var p) ? p : 115 },
                { "support_load", SubscriberSupport.TryGetValue(plan, out var sup) ? sup : 1 },
                { "min_version", SubscriberVersion.TryGetValue(plan, out var ver) ? ver : 1 },
                { "satisfaction", sat }, { "joined_day", s.GetInt("day", 1) },
                { "risk_days", 0 }, { "reason", "" }, { "reasons", new List<object>() }, { "expanded", false }
            });
            subs["leads"] = leads;
        }

        public static Dictionary<string, object> SetLeadStatus(Dictionary<string, object> s, string leadId, string nextStatus)
        {
            if (nextStatus != "engaged" && nextStatus != "converted" && nextStatus != "declined") return Answer(false, "status");
            var book = s.GetDict("annual_fairs");
            if (book.Count == 0) return Answer(false, "missing");
            var salesCnt = SimCountRole(s, "sales");
            foreach (var raw in book.GetList("leads"))
            {
                if (raw is not Dictionary<string, object> row || row.GetString("id", "") != leadId) continue;
                var st = row.GetString("status", "");
                if (st == "cooled") return Answer(false, "cooled");
                if (st != "hot") return Answer(false, "used");
                if (nextStatus == "declined") { row["status"] = "declined"; return Answer(true, "", row.Duplicate(true)); }
                if (row.GetString("kind", "") == "booking")
                {
                    var plan = row.GetString("plan", "starter");
                    var sat = row.GetInt("sat", 76);
                    if (salesCnt <= 0)
                    {
                        if (plan == "pro" || FounderConvertedCount(s, row.GetInt("year", 0), row.GetString("fair_id", "")) >= 1)
                            return Answer(false, "sales_required");
                        plan = "starter";
                        sat = Math.Max(60, sat - 12);
                    }
                    PushBookingLead(s, row, plan, sat);
                    row["status"] = "converted";
                    return Answer(true, "", row.Duplicate(true));
                }
                if (salesCnt <= 0) return Answer(false, "sales_required");
                row["status"] = "engaged";
                return Answer(true, "", row.Duplicate(true));
            }
            return Answer(false, "missing");
        }

        public static void AdvanceDay(Dictionary<string, object> s)
        {
            var book = s.GetDict("annual_fairs");
            if (book.Count == 0) return;
            var sday = s.GetInt("day", 1);
            var leads = book.GetList("leads");
            foreach (var raw in leads)
            {
                if (raw is Dictionary<string, object> row && row.GetString("status", "") == "hot" && sday > row.GetInt("expires_day", sday))
                    row["status"] = "cooled";
            }
            var remaining = SimCountRole(s, "sales");
            if (remaining <= 0) return;
            foreach (var targetKind in new[] { "booking", "db", "vps" })
            {
                foreach (var raw in leads)
                {
                    if (remaining <= 0) return;
                    if (raw is not Dictionary<string, object> row) continue;
                    if (row.GetString("status", "") == "hot" && row.GetString("kind", "") == targetKind)
                    {
                        if (targetKind == "booking")
                        {
                            PushBookingLead(s, row, row.GetString("plan", "starter"), row.GetInt("sat", 76));
                            row["status"] = "converted";
                        }
                        else row["status"] = "engaged";
                        remaining--;
                    }
                }
            }
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var cd = CivilDay(s);
            var year = CalendarLedger.Date(cd)["year"];
            var book = s.GetDict("annual_fairs");
            var items = Schedule(s);
            var totalCost = 0;
            var totalLeads = 0;
            var decidedThisYear = 0;
            foreach (var raw in book.GetList("decisions"))
            {
                if (raw is not Dictionary<string, object> rec) continue;
                totalCost += rec.GetInt("cost", 0);
                totalLeads += rec.GetInt("booking_leads", 0) + rec.GetInt("db_leads", 0) + rec.GetInt("vps_leads", 0);
                if (rec.GetInt("year", 0) == year) decidedThisYear++;
            }
            var history = book.GetList("decisions").Duplicate(true);
            history.Reverse();
            var pipeline = book.GetList("leads").Duplicate(true);
            var bookingPending = new List<object>();
            foreach (var raw in s.GetDict("subscribers").GetList("leads"))
                if (raw is Dictionary<string, object> row && row.GetString("id", "").StartsWith("fair-booking-")) bookingPending.Add(row.Duplicate(true));
            var hotCount = 0;
            var convertedCount = 0;
            var cooledCount = 0;
            foreach (var raw in pipeline)
            {
                if (raw is not Dictionary<string, object> row) continue;
                switch (row.GetString("status", ""))
                {
                    case "hot": hotCount++; break;
                    case "converted":
                    case "engaged": convertedCount++; break;
                    case "cooled": cooledCount++; break;
                }
            }
            return new Dictionary<string, object>
            {
                { "civil_day", cd }, { "year", year }, { "schedule", items }, { "alert", HudAlert(s) },
                { "history", history }, { "pipeline_leads", pipeline }, { "booking_leads", bookingPending },
                { "total_cost", totalCost }, { "total_leads", totalLeads }, { "decided_this_year", decidedThisYear },
                { "sales_count", SimCountRole(s, "sales") }, { "hot_leads_count", hotCount },
                { "converted_count", convertedCount }, { "cooled_count", cooledCount }, { "service_day", s.GetInt("day", 1) }
            };
        }

        public static bool MatchesBookingLead(object fairsDataObj, Dictionary<string, object> row)
        {
            if (fairsDataObj is not Dictionary<string, object> fairsData || fairsData.Count == 0) return false;
            var id = row.GetString("id", "");
            if (!id.StartsWith("fair-booking-")) return false;
            var parts = id.Split('-');
            if (parts.Length != 5 || !int.TryParse(parts[2], out var year) || !int.TryParse(parts[4], out var idx)) return false;
            if (year.ToString() != parts[2] || idx.ToString() != parts[4] || idx < 1) return false;
            var fid = parts[3];
            var fair = FairDef(fid);
            if (fair.Count == 0) return false;
            var rec = FindDecision(fairsData, year, fid);
            if (rec.Count == 0) return false;
            var tier = rec.GetString("tier", "");
            if (tier != "visit" && tier != "booth") return false;
            var spec = fair.GetDict("options").GetDict(tier);
            if (idx > spec.GetInt("booking_leads", 0)) return false;
            var jday = row.GetInt("joined_day", -1);
            var rday = rec.GetInt("day", -2);
            if (jday < rday || jday > rday + LeadCoolDays) return false;
            var rplan = row.GetString("plan", "");
            if (rplan != spec.GetString("lead_plan", "") && rplan != "starter") return false;
            if (row.GetString("name", "") != BookingLeadName(year, fid, idx)) return false;
            foreach (var lr in fairsData.GetList("leads"))
                if (lr is Dictionary<string, object> ld && ld.GetString("id", "") == id && ld.GetString("kind", "") == "booking" && ld.GetString("status", "") == "converted")
                    return true;
            return false;
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count != 4 || raw.GetInt("schema", 0) != 1) return false;
            foreach (var k in new[] { "decisions", "leads", "cost_days" }) if (!raw.ContainsKey(k)) return false;
            if (raw["decisions"] is not List<object> decisions || decisions.Count > MaxDecisions) return false;
            if (raw["leads"] is not List<object> leads || leads.Count > MaxLeads) return false;
            if (raw["cost_days"] is not Dictionary<string, object> costDays) return false;
            var todayService = state?.GetInt("day", 1000000) ?? 1000000;
            var todayCivil = state?.GetDict("office").GetInt("day", state.GetInt("day", 1000000)) ?? 1000000;
            var maxYear = CalendarLedger.Date(Math.Max(1, todayCivil))["year"];
            var seenKeys = new HashSet<string>();
            var expectedCosts = new Dictionary<string, int>();
            var decByKey = new Dictionary<string, Dictionary<string, object>>();
            var dKeys = new[] { "key", "year", "fair_id", "tier", "cost", "founder_hours", "trust_gain", "day", "civil_day", "booking_leads", "db_leads", "vps_leads" };
            foreach (var recObj in decisions)
            {
                if (recObj is not Dictionary<string, object> rec || rec.Count != dKeys.Length) return false;
                foreach (var k in dKeys) if (!rec.ContainsKey(k)) return false;
                if (!Whole(rec["year"], 2027, maxYear)) return false;
                var fid = rec["fair_id"] as string;
                if (fid == null) return false;
                var fair = FairDef(fid);
                if (fair.Count == 0) return false;
                var year = rec.GetInt("year");
                var key = DecisionKey(year, fid);
                if (rec.GetString("key") != key || !seenKeys.Add(key)) return false;
                if (rec["tier"] is not string tier || !Tiers.Contains(tier)) return false;
                var spec = fair.GetDict("options").GetDict(tier);
                if (rec.GetInt("cost") != spec.GetInt("cost") || rec.GetInt("founder_hours") != spec.GetInt("founder_hours")) return false;
                if (!Whole(rec["trust_gain"], 0, spec.GetInt("trust_gain"))) return false;
                if (rec.GetInt("booking_leads") != spec.GetInt("booking_leads") || rec.GetInt("db_leads") != spec.GetInt("db_leads") || rec.GetInt("vps_leads") != spec.GetInt("vps_leads")) return false;
                if (!Whole(rec["day"], 1, todayService) || !Whole(rec["civil_day"], 1, todayCivil)) return false;
                if (!InFairWindow(rec.GetInt("civil_day"), year, fair)) return false;
                var cost = rec.GetInt("cost");
                if (cost > 0)
                {
                    var dk = rec.GetInt("civil_day").ToString();
                    expectedCosts[dk] = expectedCosts.TryGetValue(dk, out var prev) ? prev + cost : cost;
                }
                decByKey[key] = rec;
            }
            if (costDays.Count != expectedCosts.Count) return false;
            foreach (var kv in expectedCosts)
                if (!costDays.TryGetValue(kv.Key, out var actual) || !Whole(actual, 1, MaxMoney) || Convert.ToInt32(actual) != kv.Value) return false;

            var seenLeads = new HashSet<string>();
            var lKeys = new[] { "id", "kind", "fair_id", "year", "day", "expires_day", "name", "plan", "sat", "est_daily", "status" };
            foreach (var rowObj in leads)
            {
                if (rowObj is not Dictionary<string, object> row || row.Count != lKeys.Length) return false;
                foreach (var k in lKeys) if (!row.ContainsKey(k)) return false;
                if (row["kind"] is not string kind || !LeadKinds.Contains(kind)) return false;
                if (!Whole(row["year"], 2027, maxYear)) return false;
                var year = row.GetInt("year");
                var fid = row.GetString("fair_id");
                var key = DecisionKey(year, fid);
                if (!decByKey.TryGetValue(key, out var rec)) return false;
                if (row.GetInt("day") != rec.GetInt("day") || row.GetInt("expires_day") != rec.GetInt("day") + LeadCoolDays) return false;
                if (row["status"] is not string status || !LeadStatuses.Contains(status)) return false;
                var lid = row.GetString("id");
                if (!seenLeads.Add(lid)) return false;
                var fair = FairDef(fid);
                var spec = fair.GetDict("options").GetDict(rec.GetString("tier"));
                var maxCnt = rec.GetInt(kind + "_leads");
                var matchedIdx = -1;
                for (int idx = 1; idx <= maxCnt; idx++)
                {
                    var expectedId = kind == "booking" ? BookingLeadId(year, fid, idx) : PipelineLeadId(kind, year, fid, idx);
                    if (lid == expectedId) { matchedIdx = idx; break; }
                }
                if (matchedIdx < 1) return false;
                var expectedName = kind == "booking" ? BookingLeadName(year, fid, matchedIdx) : PipelineLeadName(kind, year, fid, matchedIdx);
                if (row.GetString("name") != expectedName) return false;
                if (kind == "booking")
                {
                    var lp = spec.GetString("lead_plan");
                    if (row.GetString("plan") != lp || row.GetInt("sat") != spec.GetInt("sat")) return false;
                    var expPrice = SubscriberPrice.TryGetValue(lp, out var pr) ? pr : 115;
                    if (!Whole(row["est_daily"], 1, 10000) || row.GetInt("est_daily") != expPrice) return false;
                }
                else
                {
                    if (row.GetString("plan") != "" || row.GetInt("sat") != 0) return false;
                    if (!Whole(row["est_daily"], 1, 10000) || row.GetInt("est_daily") != EstDailyForKind(kind)) return false;
                }
            }
            return true;
        }
    }
}
