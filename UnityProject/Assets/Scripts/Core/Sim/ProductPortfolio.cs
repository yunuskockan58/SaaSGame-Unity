using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class ProductPortfolio
    {
        public const string Source = "Data/products_catalog.json";
        public static readonly List<string> Ids = new List<string> { "booking", "logpulse", "payshield", "cloudvault" };
        public static readonly List<string> Extra = new List<string> { "logpulse", "payshield", "cloudvault" };

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };
        public static Action<Dictionary<string, object>, string, string> SimRetargetFeatureWork = (_, _, _) => { };

        private static Dictionary<string, Dictionary<string, object>> _defs = new Dictionary<string, Dictionary<string, object>>();

        public static Dictionary<string, object> Catalog()
        {
            if (_defs.Count == 0)
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (raw.GetInt("schema", -1) != 1 || !raw.ContainsKey("products"))
                    throw new InvalidOperationException("Invalid Data/products_catalog.json");
                foreach (var obj in raw.GetList("products"))
                {
                    if (obj is not Dictionary<string, object> item) continue;
                    string id = item.GetString("id", "");
                    if (!Ids.Contains(id) || _defs.ContainsKey(id) || item.GetInt("cpu", 0) <= 0 || item.GetInt("price", 0) <= 0)
                        throw new InvalidOperationException("Invalid product in Data/products_catalog.json");
                    _defs[id] = item;
                }
                if (_defs.Count != Ids.Count)
                    throw new InvalidOperationException("Missing products in Data/products_catalog.json");
            }
            var outDict = new Dictionary<string, object>();
            foreach (var kv in _defs) outDict[kv.Key] = kv.Value.Duplicate(true);
            return outDict;
        }

        private static Dictionary<string, object> Def(string id)
        {
            if (_defs.Count == 0) Catalog();
            return _defs.TryGetValue(id, out var d) ? d : new Dictionary<string, object>();
        }

        private static Dictionary<string, object> Read(Dictionary<string, object> s)
            => s.GetDict("subscribers").GetDict("product_portfolio");

        private static Dictionary<string, object> Write(Dictionary<string, object> s)
        {
            if (!s.TryGetValue("subscribers", out var subObj) || subObj is not Dictionary<string, object> subs)
            {
                subs = new Dictionary<string, object>();
                s["subscribers"] = subs;
            }
            if (!subs.TryGetValue("product_portfolio", out var ppObj) || ppObj is not Dictionary<string, object> pp)
            {
                pp = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["selected"] = "booking",
                    ["lines"] = new Dictionary<string, object>(),
                    ["reports"] = new Dictionary<string, object>(),
                    ["pending_ids"] = new List<object>(),
                    ["opened_day"] = 0,
                    ["closed_day"] = 0,
                };
                subs["product_portfolio"] = pp;
            }
            return pp;
        }

        private static Dictionary<string, object> Answer(bool ok, string reason = "")
            => new Dictionary<string, object> { ["ok"] = ok, ["reason"] = reason };

        public static string Selected(Dictionary<string, object> s) => Read(s).GetString("selected", "booking");

        public static int Feature(Dictionary<string, object> s, string id)
            => id == "booking" ? s.GetInt("feature", 0) : Read(s).GetDict("lines").GetDict(id).GetInt("feature", 0);

        public static int SavedFeature(Dictionary<string, object> state)
        {
            var b = state.GetDict("subscribers").GetDict("product_portfolio");
            string id = b.GetString("selected", "booking");
            return id == "booking" ? state.GetInt("feature", 0) : b.GetDict("lines").GetDict(id).GetInt("feature", 0);
        }

        private static string Version(int n) => n >= 6 ? "v2.0" : (n >= 3 ? "v1.5" : "v1.0");

        private static bool Live(Dictionary<string, object> s)
        {
            return s.GetBool("product", false)
                && s.GetInt("phase", 0) == 8
                && !s.GetDict("office").ContainsKey("night")
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);
        }

        private static bool SalesDay(Dictionary<string, object> s)
        {
            return Live(s) && (s.GetInt("day", 1) < 5 || s.GetDict("subscribers").GetBool("free_continue", false));
        }

        private static int Fee(Dictionary<string, object> s, string id)
        {
            var d = Def(id);
            return (id == "logpulse" && s.GetInt("feature", 0) < 3)
                ? d.GetInt("early_setup", 300)
                : d.GetInt("setup", 0);
        }

        private static string Gate(Dictionary<string, object> s, string id)
        {
            if (!Extra.Contains(id)) return "id";
            if (!SalesDay(s) || s.GetDict("subscribers").IsEmpty()) return "phase";
            var lines = Read(s).GetDict("lines");
            if (lines.ContainsKey(id)) return "active";
            if (id == "payshield" && s.GetInt("feature", 0) < 6 && Feature(s, "logpulse") < 3) return "prerequisite";
            if (id == "cloudvault" && s.GetInt("feature", 0) < 3 && !lines.ContainsKey("logpulse")) return "prerequisite";
            if (s.GetInt("cash", 0) < Fee(s, id)) return "funds";
            return "";
        }

        public static Dictionary<string, object> Activate(Dictionary<string, object> s, string id)
        {
            string why = Gate(s, id);
            if (why != "") return Answer(false, why);
            var b = Write(s);
            int day = s.GetInt("day", 1);
            var line = new Dictionary<string, object>
            {
                ["feature"] = 0,
                ["started"] = day,
                ["leads"] = new List<object>(),
                ["customers"] = new List<object>(),
                ["last_gross"] = 0,
            };
            b.GetDict("lines")[id] = line;
            int fee = Fee(s, id);
            s["cash"] = s.GetInt("cash", 0) - fee;
            SimRecordCash(s, "portfolio_setup", fee);
            line.GetList("leads").Add(Lead(id, day, 1, false));
            Release(s, id, 0);
            RivalDrama.React(s);
            return Answer(true);
        }

        public static Dictionary<string, object> Select(Dictionary<string, object> s, string id)
        {
            if (!Live(s)) return Answer(false, "phase");
            if (id != "booking" && !Read(s).GetDict("lines").ContainsKey(id)) return Answer(false, "inactive");
            string old = Selected(s);
            if (old == id) return Answer(true);
            SimRetargetFeatureWork(s, old, id);
            Write(s)["selected"] = id;
            return Answer(true);
        }

        public static Dictionary<string, object> AdvanceFeature(Dictionary<string, object> s, string id, int amount = 1)
        {
            if (!Live(s) || !Extra.Contains(id) || !Read(s).GetDict("lines").ContainsKey(id))
                return Answer(false, "inactive");
            var line = Read(s).GetDict("lines").GetDict(id);
            int old = line.GetInt("feature", 0);
            if (old >= 6 || amount <= 0) return Answer(false, "limit");
            int next = Math.Min(6, old + amount);
            line["feature"] = next;
            foreach (var threshold in new[] { 3, 6 })
                if (old < threshold && next >= threshold) Release(s, id, threshold);
            RivalDrama.React(s);
            return Answer(true);
        }

        public static void ObserveBooking(Dictionary<string, object> s, int before, bool wasActive = true)
        {
            if (!s.GetBool("product", false) || s.GetDict("subscribers").IsEmpty()) return;
            if (!wasActive)
            {
                Release(s, "booking", 0);
                return;
            }
            RivalDrama.React(s);
            if (Read(s).IsEmpty()) return;
            int feat = s.GetInt("feature", 0);
            foreach (var threshold in new[] { 3, 6 })
                if (before < threshold && feat >= threshold) Release(s, "booking", threshold);
        }

        public static Dictionary<string, object> Lead(string id, int day, int slot, bool organic)
        {
            var names = Def(id).GetList("names");
            string brand = names.Count > 0 ? names[MathHelpers.PosMod(day + slot - 2, names.Count)]?.ToString() ?? "" : "";
            return new Dictionary<string, object>
            {
                ["id"] = $"p-{id}-{day}-{slot}",
                ["name"] = $"{brand} · {day}/{slot}",
                ["organic"] = organic,
                ["day"] = day,
            };
        }

        private static double Temperature(Dictionary<string, object> s) => CloudDatacenter.PortfolioTemperature(s);

        private static bool HasSla(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            var managed = subs.GetDict("managed");
            var contracts = managed.GetDict("sla");
            foreach (var source in new[] { subs.GetList("active"), managed.GetList("customers") })
            {
                foreach (var obj in source)
                    if (obj is Dictionary<string, object> row && contracts.GetBool(row.GetString("id", ""), false))
                        return true;
            }
            return false;
        }

        private static bool Protected(Dictionary<string, object> s)
        {
            var r = s.GetDict("subscribers").GetDict("resilience");
            int day = s.GetInt("day", 1);
            return (r.GetBool("shield", false) && r.GetInt("shield_paid", 0) == day)
                || (r.GetBool("failover", false) && r.GetInt("failover_paid", 0) == day);
        }

        private static Dictionary<string, object> Comment(string tr, string en)
            => new Dictionary<string, object> { ["tr"] = tr, ["en"] = en };

        private static void Release(Dictionary<string, object> s, string id, int at)
        {
            var b = Write(s);
            string ver = Version(at);
            string key = $"{id}:{ver}";
            var reports = b.GetDict("reports");
            if (reports.ContainsKey(key)) return;

            double t = Temperature(s);
            int q = s.GetInt("queue", 0);
            int trust = s.GetInt("trust", 0);
            int score = (int)Math.Round(0.45 * MathHelpers.Clampi(trust, 0, 100))
                + MathHelpers.Clampi(28 - 3 * q, 0, 28)
                + (t < 34.0 ? 18 : (t < 38.0 ? 9 : 0))
                + (int)(at * 1.5);

            var comments = new List<object>();
            if (q <= 2)
                comments.Add(Comment("“Bir sorum olduğunda destek ekibine ulaşabiliyorum.”", "“When I have a question, I can still reach your support team.”"));
            else
                comments.Add(Comment($"“Sırada {q} talep var. Yeni özelliklerden önce bir yanıt bekliyorum.”", $"“There are {q} tickets in line. I want an answer before another feature.”"));

            int backup = s.GetInt("backup", 0);
            if (id == "payshield")
            {
                bool backed = backup > 0;
                bool resilient = Protected(s);
                bool contract = HasSla(s);
                score += (backed ? 3 : -14) + (resilient ? 3 : -12) + (contract ? 3 : -7);
                if (!backed)
                    comments.Add(Comment("“Kayıtlarımı geri alabileceğimden henüz emin değilim.”", "“I’m not sure you can recover my records yet.”"));
                else if (!resilient)
                    comments.Add(Comment("“Tek bölgede bir aksaklık olursa ödemelerim ne olacak?”", "“What happens to my payments if your region goes down?”"));
                else if (!contract)
                    comments.Add(Comment("“Hizmet seviyesini bir sözleşmede de görmek isterim.”", "“I’d like to see a service-level commitment in a contract too.”"));
                else
                    comments.Add(Comment("“Yedek, koruma ve hizmet taahhüdü bir arada; ödemelerimi buraya taşırım.”", "“Backup, protection and a real SLA together? I’d move my payments here.”"));
            }
            else
            {
                comments.Add(t < 34.0
                    ? Comment($"“Yoğun saatlerde de serin kalmanız içimi rahatlatıyor ({t:0.0} °C).”", $"“It’s reassuring to see you running cool at {t:0.0} °C.”")
                    : Comment($"“Sunucu odası {t:0.0} °C olmuş. Trafiğim arttığında yetişebilecek misiniz?”", $"“Your servers reached {t:0.0} °C. Will they keep up when our traffic grows?”"));
            }

            if (id == "cloudvault") score += backup < 1 ? -10 : 4;
            if (id != "payshield") score += (backup > 0 ? 2 : 0) + (Protected(s) ? 2 : 0);

            comments.Add(trust >= 80
                ? Comment("“Önceki işleriniz sayesinde bu sürümü ekibime önerebilirim.”", "“Your track record makes it easier to recommend this release to my team.”")
                : Comment("“Geçmeden önce birkaç sorunsuz hizmet günü daha görmek isterim.”", "“I’d like to see a few more reliable service days before switching.”"));

            score = MathHelpers.Clampi(score, 0, 100);
            bool bonus = score >= 80;
            int day = s.GetInt("day", 1);
            reports[key] = new Dictionary<string, object>
            {
                ["id"] = key,
                ["product"] = id,
                ["name"] = Def(id).GetString("name_en", ""),
                ["version"] = ver,
                ["score"] = score,
                ["day"] = day,
                ["comments"] = comments,
                ["bonus"] = bonus,
                ["organic_due"] = bonus ? day + 1 : 0,
                ["organic_id"] = "",
            };
            b.GetList("pending_ids").Add(key);
            if (bonus) s["trust"] = Math.Min(100, trust + 2);
        }

        public static Dictionary<string, object> Pending(Dictionary<string, object> s)
        {
            var b = Read(s);
            var pids = b.GetList("pending_ids");
            if (pids.IsEmpty()) return new Dictionary<string, object>();
            string key = pids[0]?.ToString() ?? "";
            return b.GetDict("reports").GetDict(key).Duplicate(true);
        }

        public static Dictionary<string, object> Acknowledge(Dictionary<string, object> s)
        {
            var b = Read(s);
            var pids = b.GetList("pending_ids");
            if (pids.IsEmpty()) return Answer(false, "empty");
            pids.RemoveAt(0);
            return Answer(true);
        }

        private static int Units(Dictionary<string, object> s, string factor)
        {
            int total = 0;
            var lines = Read(s).GetDict("lines");
            foreach (var kv in lines)
            {
                if (kv.Value is Dictionary<string, object> l)
                    total += l.GetList("customers").Count * Def(kv.Key).GetInt(factor, 0);
            }
            return total;
        }

        public static int LoadUnits(Dictionary<string, object> s) => Math.Max(0, Units(s, "cpu") + ProductStudio.LoadBonus(s));

        public static int HeatUnits(Dictionary<string, object> s) => Math.Max(0, Units(s, "heat") + ProductStudio.HeatBonus(s));

        public static Dictionary<string, object> Workload(Dictionary<string, object> s)
        {
            int capacity = 0;
            int heat = 0;
            int support = 0;
            int day = s.GetInt("day", 1);
            foreach (var kv in Read(s).GetDict("lines"))
            {
                if (kv.Value is not Dictionary<string, object> l) continue;
                var rows = l.GetList("customers");
                var cfg = Def(kv.Key);
                capacity += rows.Count * cfg.GetInt("cpu", 0);
                heat += rows.Count * cfg.GetInt("heat", 0);
                int cfgSup = cfg.GetInt("support", 0);
                foreach (var obj in rows)
                    if (obj is Dictionary<string, object> row && row.GetInt("joined", 0) < day) support += cfgSup;
            }
            if (!s.GetDict("product_studio").IsEmpty())
            {
                capacity = Math.Max(0, capacity + ProductStudio.LoadBonus(s));
                heat = Math.Max(0, heat + ProductStudio.HeatBonus(s));
            }
            return new Dictionary<string, object>
            {
                ["capacity"] = capacity,
                ["heat"] = heat,
                ["support"] = support,
            };
        }

        private static List<object> Warnings(Dictionary<string, object> s, string id)
        {
            var warnings = new List<object>();
            if (id == "payshield")
            {
                if (s.GetInt("backup", 0) < 1) warnings.Add("backup");
                if (!HasSla(s)) warnings.Add("sla");
                if (!Protected(s)) warnings.Add("protection");
            }
            if (id == "cloudvault" && s.GetInt("backup", 0) < 1) warnings.Add("backup");
            return warnings;
        }

        private static string ReasonLead(Dictionary<string, object> s, string id)
        {
            if (!SalesDay(s)) return "phase";
            if (CloudDatacenter.PortfolioFree(s) < Def(id).GetInt("cpu", 0)) return "capacity";
            return "";
        }

        public static Dictionary<string, object> Accept(Dictionary<string, object> s, string id, string leadId)
        {
            var lines = Read(s).GetDict("lines");
            if (!lines.ContainsKey(id)) return Answer(false, "inactive");
            var line = lines.GetDict(id);
            var leads = line.GetList("leads");
            int day = s.GetInt("day", 1);
            for (int i = 0; i < leads.Count; i++)
            {
                if (leads[i] is not Dictionary<string, object> offer) continue;
                if (offer.GetString("id", "") != leadId || offer.GetInt("day", 0) != day) continue;
                string reason = ReasonLead(s, id);
                if (reason != "") return Answer(false, reason);
                line.GetList("customers").Add(new Dictionary<string, object>
                {
                    ["id"] = offer.GetString("id", ""),
                    ["name"] = offer.GetString("name", ""),
                    ["joined"] = day,
                    ["satisfaction"] = 75,
                });
                leads.RemoveAt(i);
                return Answer(true);
            }
            return Answer(false, "missing");
        }

        public static Dictionary<string, object> Decline(Dictionary<string, object> s, string id, string leadId)
        {
            if (!SalesDay(s)) return Answer(false, "phase");
            var lines = Read(s).GetDict("lines");
            if (!lines.ContainsKey(id)) return Answer(false, "inactive");
            var offers = lines.GetDict(id).GetList("leads");
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i] is Dictionary<string, object> offer && offer.GetString("id", "") == leadId)
                {
                    offers.RemoveAt(i);
                    return Answer(true);
                }
            }
            return Answer(false, "missing");
        }

        public static bool OrganicBookingMatches(Dictionary<string, object> book, Dictionary<string, object> row)
        {
            string id = row.GetString("id", "");
            if (string.IsNullOrEmpty(id) || !id.StartsWith("organic-booking-")) return false;
            var raw = book.GetDict("product_portfolio");
            if (!raw.TryGetValue("reports", out var repObj) || repObj is not Dictionary<string, object> reports) return false;
            foreach (var rObj in reports.Values)
            {
                if (rObj is not Dictionary<string, object> r) return false;
                if (r.GetString("product", "") == "booking" && r.GetString("organic_id", "") == id && r.GetBool("bonus", false))
                {
                    int day = row.GetInt("joined_day", -1);
                    string ver = r.GetString("version", "");
                    return id.StartsWith($"organic-booking-{day}-")
                        && day >= r.GetInt("organic_due", int.MaxValue)
                        && row.GetString("plan", "") == "starter"
                        && row.GetString("name", "") == OrganicName(day, ver);
                }
            }
            return false;
        }

        private static string OrganicName(int day, string v) => $"Mimoza Klinik · {day} / {v}";

        public static void InheritBooking(Dictionary<string, object> s)
        {
            Write(s);
            OpenDay(s);
        }

        public static void OpenDay(Dictionary<string, object> s)
        {
            var b = Read(s);
            int day = s.GetInt("day", 1);
            if (b.IsEmpty() || !Live(s) || b.GetInt("opened_day", 0) >= day) return;
            b["opened_day"] = day;
            bool sales = SalesDay(s);
            foreach (var kv in b.GetDict("lines"))
            {
                if (kv.Value is not Dictionary<string, object> line) continue;
                if (line.GetInt("started", 0) != day)
                    line["leads"] = sales ? new List<object> { Lead(kv.Key, day, 1, false) } : new List<object>();
            }
            s["queue"] = s.GetInt("queue", 0) + Workload(s).GetInt("support", 0);
            if (!sales) return;

            var subs = s.GetDict("subscribers");
            var lines = b.GetDict("lines");
            foreach (var rObj in b.GetDict("reports").Values)
            {
                if (rObj is not Dictionary<string, object> r) continue;
                if (!r.GetBool("bonus", false) || r.GetString("organic_id", "") != "" || r.GetInt("organic_due", int.MaxValue) > day) continue;
                string id = r.GetString("product", "");
                if (id == "booking")
                {
                    string ver = r.GetString("version", "");
                    string rid = $"organic-booking-{day}-{ver}";
                    subs.GetList("leads").Add(new Dictionary<string, object>
                    {
                        ["id"] = rid,
                        ["name"] = OrganicName(day, ver),
                        ["plan"] = "starter",
                        ["daily_fee"] = 115,
                        ["support_load"] = 2,
                        ["min_version"] = "v1.0",
                        ["satisfaction"] = 70,
                        ["joined_day"] = day,
                        ["risk_days"] = 0,
                        ["reason"] = "",
                        ["reasons"] = new List<object>(),
                        ["expanded"] = false,
                    });
                    r["organic_id"] = rid;
                }
                else if (lines.ContainsKey(id))
                {
                    var line = lines.GetDict(id);
                    var leads = line.GetList("leads");
                    var lead = Lead(id, day, leads.Count + 1, true);
                    leads.Add(lead);
                    r["organic_id"] = lead.GetString("id", "");
                }
            }
        }

        public static int CloseDay(Dictionary<string, object> s, Dictionary<string, object> pressure = null)
        {
            var b = Read(s);
            int day = s.GetInt("day", 1);
            if (b.IsEmpty() || !s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || b.GetInt("closed_day", 0) >= day)
                return 0;
            if (pressure == null || pressure.IsEmpty()) pressure = RivalDrama.Pressure(s);
            b["closed_day"] = day;
            int total = 0;
            int trustCost = 0;
            var region = s.GetDict("subscribers").GetDict("resilience");
            bool diverted = region.GetBool("failover", false) && region.GetInt("failover_paid", 0) == day;
            bool outage = region.GetInt("region_day", 0) == day && !diverted;
            bool shieldOn = region.GetBool("shield", false) && region.GetInt("shield_paid", 0) == day;
            int backup = s.GetInt("backup", 0);
            int q = s.GetInt("queue", 0);
            double temp = Temperature(s);
            int slaLoss = pressure.GetInt("sla_loss", 0);
            int priceLoss = pressure.GetInt("price_loss", 0);

            foreach (var kv in b.GetDict("lines"))
            {
                string id = kv.Key;
                if (kv.Value is not Dictionary<string, object> line) continue;
                int amount = 0;
                if (id == "payshield")
                {
                    line["cover"] = new Dictionary<string, object>
                    {
                        ["day"] = day,
                        ["failover"] = diverted,
                        ["backup"] = backup,
                        ["shield"] = shieldOn,
                    };
                }
                var customers = line.GetList("customers");
                var copy = new List<object>(customers);
                int price = Def(id).GetInt("price", 0);
                foreach (var obj in copy)
                {
                    if (obj is not Dictionary<string, object> row || row.GetInt("joined", 0) >= day) continue;
                    int delta = 3;
                    if (temp >= 34.0) delta -= 5;
                    if (q > 3) delta -= 4;
                    if (id == "cloudvault" && backup < 1) delta -= 6;
                    if (id == "payshield")
                    {
                        if (backup < 1) delta -= 8;
                        if (!Protected(s)) delta -= 6;
                        if (!HasSla(s)) delta -= 4;
                        if (outage) { delta -= 18; line["outage_day"] = day; }
                        if (delta < 0) trustCost = Math.Max(trustCost, outage ? 5 : 1);
                    }
                    delta -= id == "payshield" ? slaLoss : priceLoss;
                    int sat = MathHelpers.Clampi(row.GetInt("satisfaction", 70) + delta, 0, 100);
                    row["satisfaction"] = sat;
                    if (sat < 25)
                    {
                        customers.Remove(obj);
                        continue;
                    }
                    amount += price;
                }
                line["last_gross"] = amount;
                total += amount;
            }
            if (trustCost > 0) s["trust"] = Math.Max(0, s.GetInt("trust", 0) - trustCost);
            if (total > 0)
            {
                s["cash"] = s.GetInt("cash", 0) + total;
                SimRecordCash(s, "portfolio_income", total);
            }
            return total;
        }

        public static void CloseNight(Dictionary<string, object> s, int serviceDay, bool fault)
        {
            var line = Read(s).GetDict("lines").GetDict("payshield");
            var coverage = line.GetDict("cover");
            if (!fault || coverage.IsEmpty() || coverage.GetInt("day", 0) != serviceDay || coverage.GetBool("failover", false) || line.GetInt("outage_day", 0) >= serviceDay)
                return;
            bool touched = false;
            int drop = coverage.GetInt("backup", 0) > 0 ? 14 : 20;
            foreach (var obj in line.GetList("customers"))
            {
                if (obj is not Dictionary<string, object> customer || customer.GetInt("joined", 0) >= serviceDay) continue;
                customer["satisfaction"] = Math.Max(0, customer.GetInt("satisfaction", 70) - drop);
                touched = true;
            }
            if (touched)
            {
                line["outage_day"] = serviceDay;
                s["trust"] = Math.Max(0, s.GetInt("trust", 0) - (coverage.GetInt("backup", 0) > 0 ? 4 : 6));
            }
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var b = Read(s);
            var subs = s.GetDict("subscribers");
            var lines = b.GetDict("lines");
            var outList = new List<object>();

            foreach (var id in Ids)
            {
                var row = Def(id).Duplicate(true);
                bool native = id == "booking";
                var line = lines.GetDict(id);
                bool active = native ? s.GetBool("product", false) : !line.IsEmpty();
                int feat = Feature(s, id);
                string reason = (native && active) ? "" : (native ? "phase" : Gate(s, id));
                var warnings = Warnings(s, id);
                var customers = (native ? subs.GetList("active") : line.GetList("customers"))
                    .Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();
                var leads = (native ? subs.GetList("leads") : line.GetList("leads"))
                    .Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();

                if (!native && active && leads.Count > 0)
                {
                    string lr = ReasonLead(s, id);
                    foreach (var lObj in leads)
                    {
                        if (lObj is Dictionary<string, object> ld)
                        {
                            ld["eligible"] = lr == "";
                            ld["reason"] = lr;
                            ld["warnings"] = new List<object>(warnings);
                        }
                    }
                }
                int sat = 0;
                foreach (var cObj in customers)
                    if (cObj is Dictionary<string, object> cd) sat += cd.GetInt("satisfaction", 70);

                row["name"] = row.GetString("name_en", "");
                row["setup"] = Fee(s, id);
                row["early_setup"] = id == "logpulse" && s.GetInt("feature", 0) < 3;
                row["active"] = active;
                row["feature"] = feat;
                row["version"] = active ? Version(feat) : "";
                row["reason"] = reason;
                row["eligible"] = !active && reason == "";
                row["warnings"] = warnings;
                row["customers"] = customers;
                row["leads"] = leads;
                row["gross"] = native ? subs.GetInt("last_gross", 0) : line.GetInt("last_gross", 0);
                row["subscribers"] = customers.Count;
                row["satisfaction"] = (int)Math.Round((double)sat / Math.Max(1, customers.Count));
                row.Remove("names");
                outList.Add(row);
            }
            return new Dictionary<string, object> { ["products"] = outList, ["selected"] = Selected(s) };
        }

        private static bool Integer(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        public static bool Valid(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> b || b.IsEmpty()) return false;
            if (b.GetInt("schema", -1) != 1 || !Ids.Contains(b.GetString("selected", ""))) return false;
            if (!b.TryGetValue("lines", out var lObj) || lObj is not Dictionary<string, object> lines) return false;
            if (!b.TryGetValue("reports", out var rObj) || rObj is not Dictionary<string, object> reports) return false;
            if (!b.TryGetValue("pending_ids", out var pObj) || pObj is not List<object> pendingIds) return false;
            if (!Integer(b.GetValueOrDefault("opened_day"), 0, 1000000) || !Integer(b.GetValueOrDefault("closed_day"), 0, 1000000)) return false;
            int openedDay = b.GetInt("opened_day");
            int closedDay = b.GetInt("closed_day");
            int today = state.GetInt("day", 1000000);
            if (openedDay > today || closedDay > today) return false;
            string sel = b.GetString("selected");
            if (sel != "booking" && !lines.ContainsKey(sel)) return false;

            foreach (var kv in lines)
            {
                string id = kv.Key;
                if (!Extra.Contains(id) || kv.Value is not Dictionary<string, object> l) return false;
                if (!Integer(l.GetValueOrDefault("feature"), 0, 6) || !Integer(l.GetValueOrDefault("started"), 1, today) || !Integer(l.GetValueOrDefault("last_gross"), 0, 1000000000))
                    return false;
                if (!l.TryGetValue("leads", out var lsObj) || lsObj is not List<object>) return false;
                if (!l.TryGetValue("customers", out var csObj) || csObj is not List<object>) return false;
                int started = l.GetInt("started");
                if (l.ContainsKey("outage_day") && (id != "payshield" || !Integer(l["outage_day"], started, closedDay))) return false;
                if (l.ContainsKey("cover"))
                {
                    if (id != "payshield" || l["cover"] is not Dictionary<string, object> cover) return false;
                    if (!Integer(cover.GetValueOrDefault("day"), started, closedDay) || !Integer(cover.GetValueOrDefault("backup"), 0, 2)) return false;
                    if (cover.GetValueOrDefault("failover") is not bool || cover.GetValueOrDefault("shield") is not bool) return false;
                }
                var seen = new HashSet<string>();
                foreach (var listKey in new[] { "leads", "customers" })
                {
                    foreach (var rowObj in l.GetList(listKey))
                    {
                        if (rowObj is not Dictionary<string, object> row) return false;
                        if (row.GetValueOrDefault("id") is not string rid || rid.Length == 0 || row.GetValueOrDefault("name") is not string rname || rname.Length == 0)
                            return false;
                        if (!seen.Add(rid)) return false;
                        object dObj = row.GetValueOrDefault(listKey == "leads" ? "day" : "joined");
                        if (!Integer(dObj, started, today)) return false;
                        int dVal = Convert.ToInt32(dObj);
                        string prefix = $"p-{id}-{dVal}-";
                        if (!rid.StartsWith(prefix)) return false;
                        string slotStr = rid.Substring(prefix.Length);
                        if (!int.TryParse(slotStr, out int slot) || slot < 1 || slot > 4 || slot.ToString() != slotStr) return false;
                        if (Lead(id, dVal, slot, false).GetString("name", "") != rname) return false;
                        if (listKey == "leads" && (row.GetValueOrDefault("organic") is not bool org || org != (slot > 1))) return false;
                        if (listKey == "customers" && !Integer(row.GetValueOrDefault("satisfaction"), 0, 100)) return false;
                    }
                }
            }

            var seenPending = new HashSet<string>();
            foreach (var keyObj in pendingIds)
            {
                if (keyObj is not string k || !seenPending.Add(k) || !reports.ContainsKey(k)) return false;
            }

            foreach (var kv in reports)
            {
                string key = kv.Key;
                if (kv.Value is not Dictionary<string, object> r) return false;
                string prod = r.GetString("product", "");
                string ver = r.GetString("version", "");
                if (!Ids.Contains(prod) || (ver != "v1.0" && ver != "v1.5" && ver != "v2.0")) return false;
                if (!Integer(r.GetValueOrDefault("score"), 0, 100) || !Integer(r.GetValueOrDefault("day"), 1, today)) return false;
                if (r.GetString("id", "") != key || key != $"{prod}:{ver}" || r.GetString("name", "") != Def(prod).GetString("name_en", "")) return false;
                if (prod != "booking" && !lines.ContainsKey(prod)) return false;
                int at = prod == "booking" ? state.GetInt("feature", 6) : lines.GetDict(prod).GetInt("feature", 0);
                int reqAt = ver == "v2.0" ? 6 : (ver == "v1.5" ? 3 : 0);
                if (at < reqAt) return false;
                int score = r.GetInt("score");
                int rDay = r.GetInt("day");
                if (!LaunchDay.Valid(r)) return false;
                if (r.GetValueOrDefault("bonus") is not bool bonus || bonus != (score >= 80)) return false;
                if (!Integer(r.GetValueOrDefault("organic_due"), 0, 1000001) || r.GetInt("organic_due") != (bonus ? rDay + 1 : 0)) return false;
                if (r.GetValueOrDefault("organic_id") is not string orgId || (!bonus && orgId != "")) return false;
                if (orgId != "")
                {
                    var fields = orgId.Split('-');
                    if (fields.Length != 4 || fields[1] != prod || !int.TryParse(fields[2], out int issued)) return false;
                    if (issued < r.GetInt("organic_due") || issued > openedDay || issued.ToString() != fields[2]) return false;
                    if (prod == "booking")
                    {
                        if (fields[0] != "organic" || fields[3] != ver) return false;
                    }
                    else
                    {
                        if (fields[0] != "p" || !int.TryParse(fields[3], out int sVal) || (sVal != 2 && sVal != 3 && sVal != 4)) return false;
                    }
                }
                if (!r.TryGetValue("comments", out var cObj) || cObj is not List<object> comments || comments.Count < 2 || comments.Count > 3) return false;
                foreach (var cmObj in comments)
                {
                    if (cmObj is not Dictionary<string, object> cm) return false;
                    if (cm.GetValueOrDefault("tr") is not string tr || tr.Length == 0 || cm.GetValueOrDefault("en") is not string en || en.Length == 0)
                        return false;
                }
            }
            return true;
        }
    }
}
