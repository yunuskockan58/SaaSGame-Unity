using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class MarketingSales
    {
        public const string Source = "Data/marketing_catalog.json";
        public static readonly List<string> Ids = new List<string> { "none", "content", "enterprise", "referral" };
        public static readonly List<string> Markets = new List<string> { "calm", "price_war", "reliability_push" };
        private static readonly int[] DefaultCosts = { 0, 35, 85, 25 };

        // Hooks for unmigrated rival_drama.gd, resilience_ops.gd, and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, bool> DramaLive = _ => false;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> DramaSnapshot = _ => new Dictionary<string, object>();
        public static Func<int, int> DramaWindow = _ => 0;
        public static Func<int, string> DramaRival = _ => "";
        public static Func<Dictionary<string, object>, int, bool> ResilienceFailoverActive = (_, _) => false;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _catalog = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && d == Math.Floor(d) && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && f == MathF.Floor(f) && f >= lo && f <= hi;
            return false;
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            if (raw.GetInt("schema", -1) != 1) return false;
            var mkts = raw.GetList("markets");
            if (mkts.Count != Markets.Count) return false;
            for (int i = 0; i < Markets.Count; i++)
                if (mkts[i]?.ToString() != Markets[i]) return false;
            if (raw.GetInt("sales_minutes", -1) != 30 || raw.GetInt("referral_satisfaction", -1) != 85) return false;
            if (!raw.TryGetValue("opportunity", out var termsObj) || termsObj is not Dictionary<string, object> terms) return false;
            if (terms.GetInt("cost", -1) != 75 || terms.GetInt("sales_cost", -1) != 60 || terms.GetInt("satisfaction", -1) != 90 || terms.GetInt("trust", -1) != 2) return false;
            var channels = raw.GetList("channels");
            if (channels.Count != Ids.Count) return false;
            for (int i = 0; i < Ids.Count; i++)
            {
                if (channels[i] is not Dictionary<string, object> c) return false;
                if (c.GetString("id", "") != Ids[i] || c.GetInt("cost", -1) != DefaultCosts[i]) return false;
            }
            return true;
        }

        public static Dictionary<string, object> Catalog()
        {
            if (_catalog.Count == 0 && JsonHelper.DataFileExists(Source))
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (ValidCatalog(raw)) _catalog = raw;
            }
            return _catalog.Duplicate(true);
        }

        public static int Price(string channel)
        {
            if (_catalog.Count == 0) Catalog();
            int idx = Ids.IndexOf(channel);
            if (idx < 0 || _catalog.Count == 0) return -1;
            var channels = _catalog.GetList("channels");
            if (idx >= channels.Count || channels[idx] is not Dictionary<string, object> c) return -1;
            return c.GetInt("cost", -1);
        }

        public static string Market(int day)
        {
            return Markets[MathHelpers.PosMod(day - 1, Markets.Count)];
        }

        public static bool Available(Dictionary<string, object> s)
        {
            return DramaLive(s);
        }

        private static Dictionary<string, object> View(Dictionary<string, object> s, int day)
        {
            return s.GetDict("subscribers").GetDict("marketing").GetDict("days").GetDict(day.ToString());
        }

        private static Dictionary<string, object> Edit(Dictionary<string, object> s)
        {
            if (!s.ContainsKey("subscribers") || s["subscribers"] is not Dictionary<string, object> subs)
            {
                subs = new Dictionary<string, object>();
                s["subscribers"] = subs;
            }
            if (!subs.ContainsKey("marketing") || subs["marketing"] is not Dictionary<string, object> mkt)
            {
                mkt = new Dictionary<string, object> { ["schema"] = 1, ["days"] = new Dictionary<string, object>() };
                subs["marketing"] = mkt;
            }
            if (!mkt.ContainsKey("days") || mkt["days"] is not Dictionary<string, object> days)
            {
                days = new Dictionary<string, object>();
                mkt["days"] = days;
            }
            string id = s.GetInt("day", 1).ToString();
            if (!days.ContainsKey(id) || days[id] is not Dictionary<string, object> entry)
            {
                entry = new Dictionary<string, object>
                {
                    ["channel"] = "none",
                    ["decided"] = false,
                    ["cost"] = 0,
                    ["ticks"] = 0,
                    ["workers"] = new Dictionary<string, object>(),
                    ["cash_day"] = 0,
                    ["leads"] = new List<object>(),
                };
                days[id] = entry;
            }
            return entry;
        }

        private static string Reason(Dictionary<string, object> s, string channel)
        {
            if (!Ids.Contains(channel) || !Available(s)) return "unavailable";
            if (View(s, s.GetInt("day", 1)).GetBool("decided", false)) return "decided";
            double minute = s.GetDict("office").GetDouble("minute", s.GetInt("time", 8) == 8 ? 540.0 : 600.0);
            if (minute < 540.0 || minute > 570.00001) return "time";
            int p = Price(channel);
            if (p < 0 || s.GetInt("cash", 0) < p) return "cash";
            if (channel == "enterprise")
            {
                string block = BankLoans.CreditBlockReason(s);
                if (block != "") return block;
            }
            return "";
        }

        private static bool HighSatisfaction(Dictionary<string, object> s)
        {
            var customers = s.GetDict("subscribers").GetList("active");
            if (customers.Count == 0) return false;
            int total = 0;
            foreach (var obj in customers)
                if (obj is Dictionary<string, object> r) total += r.GetInt("satisfaction", 0);
            return total >= 75 * customers.Count;
        }

        private static bool Quality(Dictionary<string, object> s, bool worked)
        {
            int day = s.GetInt("day", 1);
            string rival = Market(day);
            if (rival == "price_war" && s.GetDict("subscribers").GetString("policy", "balanced") == "premium" && s.GetInt("trust", 0) < 80 && !worked)
                return false;
            if (rival == "reliability_push" && !HighSatisfaction(s) && !(s.GetInt("backup", 0) >= 1 && ResilienceFailoverActive(s, day)))
                return false;
            return true;
        }

        private static List<Dictionary<string, object>> Proposal(Dictionary<string, object> s, string channel, string source, bool worked, int pendingCost = 0)
        {
            var outList = new List<Dictionary<string, object>>();
            if (!Available(s) || channel == "none") return outList;
            int cap = CloudDatacenter.BookingCapacity(s);
            int load = s.GetInt("load", 0);
            if (load > cap) return outList;
            bool full = load >= cap;
            if (full && (channel == "enterprise" || s.GetInt("cash", 0) - pendingCost < 120)) return outList;
            bool good = Quality(s, worked);
            int day = s.GetInt("day", 1);
            bool pressured = Market(day) == "price_war" && !good;
            if (pressured) return outList;
            int trust = s.GetInt("trust", 0);
            if (channel == "referral" && (trust < 75 || !HighSatisfaction(s))) return outList;
            if (channel == "enterprise" && (trust < 70 || !good)) return outList;

            string id = $"marketing-{day}-{source}";
            string plan = "starter";
            int feature = s.GetInt("feature", 0);
            if (good && worked && feature >= 3) plan = "business";
            if (good && (channel == "enterprise" || source == "sales") && feature >= 6) plan = "pro";
            bool dbReady = feature >= 3 || s.GetInt("backup", 0) >= 1;
            bool hasDbRoom = s.GetDict("subscribers").GetDict("managed").GetList("customers").Count < CloudDatacenter.DbCapacity(s);
            string tag = source == "sales" ? "B" : "A";
            if (channel != "enterprise" || plan == "pro")
            {
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = id,
                    ["kind"] = "booking",
                    ["plan"] = plan,
                    ["source"] = source,
                    ["name"] = $"Nova {day}{tag}",
                    ["status"] = "offered",
                    ["satisfaction"] = channel == "referral" ? 85 : 70,
                });
            }
            if ((channel == "enterprise" || source == "sales") && good && dbReady && hasDbRoom && trust >= 70)
            {
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = id + "-db",
                    ["kind"] = "db",
                    ["plan"] = "db",
                    ["source"] = source,
                    ["name"] = $"Arda Data {day}{tag}",
                    ["status"] = "offered",
                    ["satisfaction"] = 70,
                });
            }
            return outList;
        }

        public static bool Choose(Dictionary<string, object> s, string channel)
        {
            if (Reason(s, channel) != "") return false;
            var r = Edit(s);
            r["decided"] = true;
            r["channel"] = channel;
            int cost = Price(channel);
            r["cost"] = cost;
            if (cost > 0)
            {
                r["cash_day"] = s.GetDict("office").GetInt("day", 0);
                s["cash"] = s.GetInt("cash", 0) - cost;
                SimRecordCash(s, "marketing_cost", cost);
            }
            var leads = r.GetList("leads");
            foreach (var p in Proposal(s, channel, "campaign", r.GetInt("ticks", 0) > 0))
                leads.Add(p);
            return true;
        }

        public static Dictionary<string, object> Opportunity(Dictionary<string, object> s)
        {
            var info = DramaSnapshot(s).Duplicate(true);
            var terms = Catalog().GetDict("opportunity");
            var today = View(s, s.GetInt("day", 1));
            bool boughtToday = today.ContainsKey("opportunity");
            bool specialist = today.GetInt("ticks", 0) > 0;
            int cost = specialist ? terms.GetInt("sales_cost", 60) : terms.GetInt("cost", 75);
            info["bought_today"] = boughtToday;
            info["specialist"] = specialist;
            info["cost"] = cost;
            info["enabled"] = info.GetInt("window", 0) > 0 && !info.GetBool("claimed", false) && s.GetInt("cash", 0) >= cost;
            info["trust_gain"] = Math.Min(terms.GetInt("trust", 2), 100 - s.GetInt("trust", 0));
            return info;
        }

        private static Dictionary<string, object> OpportunityLead(int day, int slot, string plan)
        {
            string brand = plan != "db" ? (slot == 0 ? "Luna Klinik" : "Orion Spor") : "Orion Data";
            return new Dictionary<string, object>
            {
                ["id"] = $"marketing-{day}-opportunity-{slot}",
                ["kind"] = plan == "db" ? "db" : "booking",
                ["plan"] = plan,
                ["source"] = "opportunity",
                ["name"] = $"{brand} {day}",
                ["status"] = "offered",
                ["satisfaction"] = Catalog().GetDict("opportunity").GetInt("satisfaction", 90),
            };
        }

        public static bool Seize(Dictionary<string, object> s, int window)
        {
            var offer = Opportunity(s);
            if (!offer.GetBool("enabled", false) || window != offer.GetInt("window", -1)) return false;
            var r = Edit(s);
            int feature = s.GetInt("feature", 0);
            string plan = feature >= 6 ? "pro" : (feature >= 3 ? "business" : "starter");
            bool db = offer.GetString("outage", "") == "han"
                && (feature >= 3 || s.GetInt("backup", 0) > 0)
                && s.GetDict("subscribers").GetDict("managed").GetList("customers").Count < CloudDatacenter.DbCapacity(s);
            int cost = offer.GetInt("cost", 0);
            int trustGain = offer.GetInt("trust_gain", 0);
            r["opportunity"] = new Dictionary<string, object>
            {
                ["cost"] = cost,
                ["cash_day"] = s.GetDict("office").GetInt("day", 0),
                ["trust_gain"] = trustGain,
            };
            int day = s.GetInt("day", 1);
            var leads = r.GetList("leads");
            leads.Add(OpportunityLead(day, 0, plan));
            leads.Add(OpportunityLead(day, 1, db ? "db" : plan));
            s["cash"] = s.GetInt("cash", 0) - cost;
            SimRecordCash(s, "marketing_cost", cost);
            s["trust"] = s.GetInt("trust", 0) + trustGain;
            return true;
        }

        public static void SalesWork(Dictionary<string, object> s, string employeeId, double minutes)
        {
            if (!Available(s) || minutes <= 0.0 || !double.IsFinite(minutes)) return;
            int ticks = (int)Math.Round(minutes * 4.0);
            if (ticks <= 0 || !SimEmployees(s).Any(p => p.GetString("role", "") == "sales" && p.GetString("id", "") == employeeId))
                return;
            var r = Edit(s);
            int before = r.GetInt("ticks", 0);
            var workers = r.GetDict("workers");
            int previous = workers.GetInt(employeeId, 0);
            int earned = Math.Min(ticks, 3360 - previous);
            if (earned <= 0) return;
            workers[employeeId] = previous + earned;
            int after = before + earned;
            r["ticks"] = after;
            if (before < 120 && after >= 120)
            {
                var leads = r.GetList("leads");
                if (r.GetString("channel", "none") == "content" && Quality(s, true) && s.GetInt("feature", 0) >= 3)
                {
                    foreach (var itemObj in leads)
                    {
                        if (itemObj is Dictionary<string, object> item
                            && item.GetString("source", "") == "campaign"
                            && item.GetString("kind", "") == "booking"
                            && item.GetString("status", "") == "offered")
                        {
                            item["plan"] = "business";
                        }
                    }
                }
                foreach (var p in Proposal(s, "content", "sales", true))
                    leads.Add(p);
            }
        }

        public static int Retention(Dictionary<string, object> s)
        {
            int day = s.GetInt("day", 1);
            var r = View(s, day);
            if (r.IsEmpty() || (r.GetString("channel", "none") == "none" && r.GetInt("ticks", 0) == 0)
                || Market(day) != "price_war"
                || s.GetDict("subscribers").GetString("policy", "balanced") != "premium")
                return 0;
            return (r.GetInt("ticks", 0) >= 120 || s.GetInt("trust", 0) >= 80) ? 1 : -2;
        }

        public static List<Dictionary<string, object>> Offered(Dictionary<string, object> s, string kind)
        {
            var outList = new List<Dictionary<string, object>>();
            if (!Available(s)) return outList;
            foreach (var obj in View(s, s.GetInt("day", 1)).GetList("leads"))
            {
                if (obj is Dictionary<string, object> r && r.GetString("kind", "") == kind && r.GetString("status", "") == "offered")
                    outList.Add(r.Duplicate(true));
            }
            return outList;
        }

        public static bool Consume(Dictionary<string, object> s, string id, string status)
        {
            if (!Available(s) || (status != "accepted" && status != "declined")) return false;
            foreach (var obj in View(s, s.GetInt("day", 1)).GetList("leads"))
            {
                if (obj is Dictionary<string, object> r && r.GetString("id", "") == id && r.GetString("status", "") == "offered")
                {
                    r["status"] = status;
                    return true;
                }
            }
            return false;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            int d = s.GetInt("day", 1);
            var r = View(s, d);
            var prev = View(s, d - 1);
            int ticks = r.GetInt("ticks", 0);
            bool worked = ticks > 0;
            var options = new List<object>();
            foreach (var id in Ids)
            {
                string why = Reason(s, id);
                int p = Price(id);
                options.Add(new Dictionary<string, object>
                {
                    ["id"] = id,
                    ["cost"] = p,
                    ["enabled"] = why == "",
                    ["reason"] = why,
                    ["forecast_leads"] = Proposal(s, id, "campaign", worked, p).Count,
                });
            }
            return new Dictionary<string, object>
            {
                ["rivals"] = Opportunity(s),
                ["available"] = Available(s),
                ["day"] = d,
                ["channel"] = r.GetString("channel", "none"),
                ["market"] = Market(d),
                ["cost"] = r.GetInt("cost", 0),
                ["sales_minutes"] = ticks * 0.25,
                ["active_sales"] = worked,
                ["channels"] = options,
                ["leads"] = r.GetList("leads").Select(x => x is Dictionary<string, object> ld ? (object)ld.Duplicate(true) : x).ToList(),
                ["previous_day"] = prev.IsEmpty() ? 0 : d - 1,
                ["previous_leads"] = prev.GetList("leads").Select(x => x is Dictionary<string, object> ld ? (object)ld.Duplicate(true) : x).ToList(),
            };
        }

        public static bool Matches(Dictionary<string, object> book, Dictionary<string, object> row, string kind)
        {
            if (book == null || !book.TryGetValue("marketing", out var mktObj) || mktObj is not Dictionary<string, object> mkt) return false;
            if (!mkt.TryGetValue("days", out var daysObj) || daysObj is not Dictionary<string, object> days) return false;
            if (!days.TryGetValue(row.GetInt("joined_day", 0).ToString(), out var dayObj) || dayObj is not Dictionary<string, object> day) return false;
            if (!day.TryGetValue("leads", out var leadsObj) || leadsObj is not List<object> leads) return false;
            foreach (var mObj in leads)
            {
                if (mObj is Dictionary<string, object> m
                    && m.GetString("id", "") == row.GetString("id", "")
                    && m.GetString("status", "") == "accepted"
                    && m.GetString("kind", "") == kind
                    && m.GetString("name", "") == row.GetString("name", "")
                    && (kind == "db" || m.GetString("plan", "") == row.GetString("plan", "")))
                    return true;
            }
            return false;
        }

        public static bool ValidSave(object bObj, Dictionary<string, object> book, Dictionary<string, object> state)
        {
            if (bObj is not Dictionary<string, object> b || b.GetInt("schema", -1) != 1) return false;
            if (!b.TryGetValue("days", out var daysObj) || daysObj is not Dictionary<string, object> days || days.Count == 0) return false;

            var salesIds = new Dictionary<string, bool>();
            int nth = 0;
            foreach (var entryObj in state.GetList("roster"))
            {
                if (entryObj is List<object> entry && entry.Count == 2 && entry[0]?.ToString() == "sales")
                {
                    nth += 1;
                    salesIds[nth == 1 ? "sales" : $"sales_{nth}"] = true;
                }
            }

            int paidToday = 0;
            var windows = new Dictionary<int, bool>();
            int civil = state.GetDict("office").GetInt("day", 0);
            bool checkLedger = civil > 0 && state.GetInt("phase", 0) <= 9
                && state.GetDict("cash_days").TryGetValue("today", out var td) && td is Dictionary<string, object>;

            var accepted = new Dictionary<string, string>();
            foreach (var k in new[] { "active", "churn" })
            {
                foreach (var cObj in book.GetList(k))
                    if (cObj is Dictionary<string, object> c) accepted[c.GetString("id", "")] = "booking";
            }
            if (book.TryGetValue("managed", out var mgObj) && mgObj is not Dictionary<string, object>) return false;
            var managedCustomers = book.GetDict("managed").GetList("customers");
            if (book.GetDict("managed").TryGetValue("customers", out var mcObj) && mcObj is not List<object>) return false;
            foreach (var cObj in managedCustomers)
            {
                if (cObj is not Dictionary<string, object> c) return false;
                accepted[c.GetString("id", "")] = "db";
            }

            foreach (var kv in days)
            {
                string key = kv.Key;
                if (!int.TryParse(key, out int d) || d.ToString() != key) return false;
                if (d < 2 || d > book.GetInt("opened_day", 0) || d > state.GetInt("day", 0)) return false;
                if (kv.Value is not Dictionary<string, object> r) return false;
                string channel = r.GetString("channel", "");
                if (!Ids.Contains(channel) || !r.TryGetValue("decided", out var decObj) || decObj is not bool decided) return false;
                if (!Whole(r.GetValueOrDefault("ticks"), 0, 1000000) || !Whole(r.GetValueOrDefault("cost"), 0, 85)) return false;
                int cost = r.GetInt("cost");
                if (cost != Price(channel)) return false;
                if (!r.TryGetValue("workers", out var workersObj) || workersObj is not Dictionary<string, object> workers) return false;
                if (!Whole(r.GetValueOrDefault("cash_day"), 0, 1000000)) return false;

                int earned = 0;
                foreach (var wk in workers)
                {
                    if (!salesIds.ContainsKey(wk.Key) || !Whole(wk.Value, 1, 3360)) return false;
                    earned += Convert.ToInt32(wk.Value);
                }
                int ticks = r.GetInt("ticks");
                int cashDay = r.GetInt("cash_day");
                if (earned != ticks || (cost == 0 && cashDay != 0)) return false;
                if (cashDay == civil) paidToday += cost;

                bool bought = r.ContainsKey("opportunity");
                int start = DramaWindow(d);
                if (bought)
                {
                    if (r["opportunity"] is not Dictionary<string, object> payment) return false;
                    var terms = Catalog().GetDict("opportunity");
                    if (start == 0 || windows.ContainsKey(start)) return false;
                    if (!Whole(payment.GetValueOrDefault("cash_day"), 0, 1000000) || !Whole(payment.GetValueOrDefault("trust_gain"), 0, terms.GetInt("trust", 2))) return false;
                    int pCashDay = payment.GetInt("cash_day");
                    if (civil > 0 && (pCashDay < d || pCashDay > civil)) return false;
                    int pCost = payment.GetInt("cost", -1);
                    if (pCost != terms.GetInt("cost", 75) && (pCost != terms.GetInt("sales_cost", 60) || earned == 0)) return false;
                    if (pCashDay == civil) paidToday += pCost;
                    windows[start] = true;
                }

                if (!decided && (channel != "none" || (ticks == 0 && !bought))) return false;
                if (!r.TryGetValue("leads", out var leadsObj) || leadsObj is not List<object> leads || leads.Count > (bought ? 6 : 4)) return false;

                int bonus = 0;
                string firstPlan = "";
                var seen = new HashSet<string>();
                foreach (var mObj in leads)
                {
                    if (mObj is not Dictionary<string, object> m) return false;
                    string kind = m.GetString("kind", "");
                    string src = m.GetString("source", "");
                    string status = m.GetString("status", "");
                    if ((kind != "booking" && kind != "db")
                        || (src != "sales" && src != "campaign" && src != "opportunity")
                        || (status != "offered" && status != "accepted" && status != "declined"))
                        return false;

                    string mid = m.GetString("id", "");
                    if (src == "opportunity")
                    {
                        string plan = m.GetString("plan", "");
                        if (!bought || bonus >= 2 || (plan != "starter" && plan != "business" && plan != "pro" && plan != "db")) return false;
                        if (plan == "db" && (bonus != 1 || DramaRival(start) != "han")) return false;
                        if (bonus == 0) firstPlan = plan;
                        else if (plan != "db" && plan != firstPlan) return false;
                        var expected = OpportunityLead(d, bonus, plan);
                        expected["status"] = status;
                        foreach (var fk in expected.Keys)
                        {
                            if ((m.GetValueOrDefault(fk)?.ToString() ?? "") != (expected[fk]?.ToString() ?? ""))
                                return false;
                        }
                        if ((status == "accepted") != (accepted.GetValueOrDefault(mid) == kind)) return false;
                        bonus += 1;
                        continue;
                    }

                    if (src == "sales" && ticks < 120) return false;
                    if (src == "campaign" && (!decided || channel == "none")) return false;
                    bool db = kind == "db";
                    string id = $"marketing-{d}-{src}{(db ? "-db" : "")}";
                    if (mid != id || seen.Contains(id)) return false;
                    seen.Add(id);
                    string title = $"{(db ? "Arda Data" : "Nova")} {d}{(src == "sales" ? "B" : "A")}";
                    int expSat = (src == "campaign" && channel == "referral") ? 85 : 70;
                    if (m.GetString("name", "") != title || m.GetInt("satisfaction", -1) != expSat) return false;
                    string mPlan = m.GetString("plan", "");
                    if (db && (mPlan != "db" || (src == "campaign" && channel != "enterprise"))) return false;
                    if (!db && ((mPlan != "starter" && mPlan != "business" && mPlan != "pro")
                        || (src == "campaign" && ((channel == "enterprise" && mPlan != "pro") || (channel != "enterprise" && mPlan == "pro")))))
                        return false;
                    if ((status == "accepted") != (accepted.GetValueOrDefault(id) == kind)) return false;
                }
                if (bonus != (bought ? 2 : 0)) return false;
            }

            if (checkLedger && paidToday != state.GetDict("cash_days").GetDict("today").GetInt("marketing_cost", 0))
                return false;
            return true;
        }
    }
}
