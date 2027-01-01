using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class SaasSubscribers
    {
        public static readonly List<string> Policies = new List<string> { "accessible", "balanced", "premium" };
        public static readonly Dictionary<string, int> Price = new Dictionary<string, int> { ["starter"] = 115, ["business"] = 180, ["pro"] = 270 };
        public static readonly Dictionary<string, int> Support = new Dictionary<string, int> { ["starter"] = 2, ["business"] = 3, ["pro"] = 5 };
        public static readonly Dictionary<string, string> Version = new Dictionary<string, string> { ["starter"] = "v1.0", ["business"] = "v1.5", ["pro"] = "v2.0" };
        public static readonly List<string> Names = new List<string>
        {
            "Pera Diş Kliniği", "Vadi Veteriner", "Kuzey Fizyoterapi", "Atlas Kuaför",
            "Mavi Pilates", "Nehir Eczanesi", "Çınar Optik", "Ada Diyetisyen", "Fener Veteriner",
            "İnci Ağız Sağlığı", "Koru Fizik Tedavi", "Lale Güzellik", "Rota Spor", "Sahil Atölye",
            "Ihlamur Klinik", "Ekin Danışmanlık",
        };
        public const int SlotCost = 120;
        public const string ProductsSource = "Data/products_catalog.json";
        public static int MatureDayBonusPerSubscriber = 15;

        private static readonly HashSet<string> ValidReasonCodes = new HashSet<string>
        {
            "backlog", "trust", "version", "premium", "recovering", "undercut", "sla_pressure", "feature_pressure", "recession",
        };

        // Hooks for unmigrated modular_racks.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, bool> ModularRacksIsActive = _ => false;
        public static Func<Dictionary<string, object>, List<object>> ModularRacksAffectedServices = _ => new List<object>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _b2bCache = new Dictionary<string, object>();

        private static Dictionary<string, object> B2bCfg()
        {
            if (_b2bCache.Count == 0 && JsonHelper.DataFileExists(ProductsSource))
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(ProductsSource));
                if (raw.TryGetValue("b2b_contracts", out var bObj) && bObj is Dictionary<string, object> bc)
                    _b2bCache = bc;
            }
            return _b2bCache;
        }

        private static bool B2bSlaInfra(Dictionary<string, object> s)
        {
            int day = s.GetInt("day", 1);
            if (s.GetInt("backup", 0) > 0) return true;
            if (ResilienceOps.FailoverActive(s, day)) return true;
            if (ModularRacksIsActive(s)) return true;
            return s.GetInt("feature", 0) >= 3;
        }

        public static bool B2bEligible(Dictionary<string, object> s)
        {
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8) return false;
            var cfg = B2bCfg();
            if (cfg.IsEmpty()) return false;
            return s.GetInt("trust", 0) >= cfg.GetInt("min_trust", 70)
                && CloudDatacenter.BookingCapacity(s) >= cfg.GetInt("min_capacity", 8)
                && B2bSlaInfra(s);
        }

        private static string Ver(int feature) => ProductJourney.VersionForFeature(feature);

        private static Dictionary<string, object> Row(string id, string title, string plan, int joined)
        {
            return new Dictionary<string, object>
            {
                ["id"] = id,
                ["name"] = title,
                ["plan"] = plan,
                ["daily_fee"] = Price[plan],
                ["support_load"] = Support[plan],
                ["min_version"] = Version[plan],
                ["satisfaction"] = 70,
                ["joined_day"] = joined,
                ["risk_days"] = 0,
                ["reason"] = "",
                ["reasons"] = new List<object>(),
                ["expanded"] = false,
            };
        }

        private static Dictionary<string, object> Blank() => new Dictionary<string, object>
        {
            ["schema"] = 1,
            ["active"] = new List<object>(),
            ["leads"] = new List<object>(),
            ["churn"] = new List<object>(),
            ["policy"] = "balanced",
            ["opened_day"] = 0,
            ["closed_day"] = 0,
            ["last_gross"] = 0,
            ["baseline_capacity"] = 0,
            ["expansions"] = 0,
        };

        private static Dictionary<string, object> Legacy(Dictionary<string, object> s)
        {
            var book = Blank();
            if (!s.GetBool("product", false)) return book;
            book["baseline_capacity"] = s.GetInt("capacity", 0);
            var active = book.GetList("active");
            int load = s.GetInt("load", 0);
            for (int i = 0; i < load; i++)
                active.Add(Row($"legacy-{i + 1}", Names[MathHelpers.PosMod(i, Names.Count)], "starter", 1));
            return book;
        }

        public static void Ensure(Dictionary<string, object> s)
        {
            if (!s.GetBool("product", false)) return;
            var cur = s.GetDict("subscribers");
            int phase = s.GetInt("phase", 0);
            if (cur.IsEmpty())
            {
                s["subscribers"] = Legacy(s);
            }
            else if (cur.GetInt("opened_day", 0) == 0 && (phase == 3 || phase == 5 || phase == 6) && s.GetInt("load", 0) > cur.GetList("active").Count)
            {
                var updated = Legacy(s);
                if (cur.ContainsKey("product_portfolio")) updated["product_portfolio"] = cur["product_portfolio"];
                s["subscribers"] = updated;
            }
        }

        private static bool Eligible(Dictionary<string, object> row, int day)
        {
            return row.GetString("id", "").StartsWith("legacy-") || row.GetInt("joined_day", 0) < day;
        }

        private static int Quote(Dictionary<string, object> row, int trust, int feature, string policy, int matureBonus)
        {
            return ManagedServices.BookingQuote(row, trust, feature, policy, matureBonus);
        }

        public static int SupportLoad(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            var book = subs.IsEmpty() ? Legacy(s) : subs;
            int day = s.GetInt("day", 1);
            int total = 0;
            foreach (var obj in book.GetList("active"))
                if (obj is Dictionary<string, object> row && Eligible(row, day)) total += row.GetInt("support_load", 0);
            if (book.TryGetValue("b2b", out var bObj) && bObj is Dictionary<string, object> b2b)
            {
                foreach (var obj in b2b.GetList("active"))
                    if (obj is Dictionary<string, object> row && row.GetInt("joined_day", 1) < day) total += row.GetInt("support_load", 0);
            }
            double mult = MacroEconomy.SupportMultiplier(s);
            if (mult != 1.0 && total > 0)
                total = Math.Max(1, (int)Math.Round(total * mult));
            total = CustomerTaste.Support(s, total);
            if (!s.GetDict("product_studio").IsEmpty())
                total += ProductStudio.QualityProfile(s, "booking").GetInt("support_delta", 0);
            return total;
        }

        public static void OpenDay(Dictionary<string, object> s)
        {
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8) return;
            Ensure(s);
            var book = s.GetDict("subscribers");
            int day = s.GetInt("day", 1);
            if (book.GetInt("opened_day", 0) >= day) return;

            var earned = new List<object>();
            foreach (var obj in book.GetList("leads"))
            {
                if (obj is not Dictionary<string, object> offer) continue;
                string oid = offer.GetString("id", "");
                if (offer.GetInt("joined_day", 0) == day
                    && (oid.StartsWith("organic-booking-") || oid.StartsWith("studio-booking-") || oid.StartsWith("fair-booking-")))
                    earned.Add(offer);
            }
            book["opened_day"] = day;
            RivalDrama.React(s);
            book["leads"] = earned;
            if (day >= 5 && !book.GetBool("free_continue", false)) return;

            string policy = book.GetString("policy", "balanced");
            int trust = s.GetInt("trust", 0);
            int feature = s.GetInt("feature", 0);
            int seedValue = day * 41 + trust * 13 + feature * 7 + Policies.IndexOf(policy) * 3;
            int count = (policy == "accessible" || (policy == "balanced" && MathHelpers.PosMod(seedValue, 2) == 0)) ? 2 : 1;
            double dMult = MacroEconomy.DemandMultiplier(s);
            if (dMult > 1.0) count = MathHelpers.Clampi((int)Math.Ceiling(count * dMult), 1, 3);
            else if (dMult < 1.0) count = Math.Max(1, (int)Math.Floor(count * dMult));

            if (!s.GetDict("product_studio").IsEmpty())
            {
                int studioD = ProductStudio.QualityProfile(s, "booking").GetInt("demand_delta", 0);
                if (studioD != 0) count = Math.Max(0, count + studioD);
            }

            count = CustomerTaste.Leads(s, count, day);

            string version = Ver(feature);
            string top = version == "v1.0" ? "starter" : ((version == "v2.0" && trust >= 80) ? "pro" : "business");
            var used = new HashSet<string>();
            foreach (var key in new[] { "active", "churn" })
            {
                foreach (var obj in book.GetList(key))
                    if (obj is Dictionary<string, object> r) used.Add(r.GetString("name", ""));
            }

            for (int slot = 0; slot < count; slot++)
            {
                int index = MathHelpers.PosMod(seedValue + slot * 7, Names.Count);
                string title = Names[index];
                for (int n = 0; n < Names.Count; n++)
                {
                    title = Names[MathHelpers.PosMod(index + n, Names.Count)];
                    if (!used.Contains(title)) break;
                }
                if (used.Contains(title)) title = $"{title} · {day}-{slot + 1}";
                used.Add(title);
                string tier = slot == 0 ? top : (top == "pro" ? "business" : "starter");
                earned.Add(Row($"lead-{day}-{slot + 1}", title, tier, day));
            }

            if (B2bEligible(s))
            {
                var cfg = B2bCfg();
                if (!book.TryGetValue("b2b", out var bObj) || bObj is not Dictionary<string, object> b2b)
                {
                    b2b = new Dictionary<string, object>
                    {
                        ["active"] = new List<object>(),
                        ["leads"] = new List<object>(),
                        ["churn"] = new List<object>(),
                    };
                    book["b2b"] = b2b;
                }
                var b2bLeads = new List<object>();
                b2b["leads"] = b2bLeads;
                var b2bNames = cfg.GetList("names");
                var b2bActive = b2b.GetList("active");
                if (b2bNames.Count > 0 && b2bActive.Count < cfg.GetInt("max_active", 3))
                {
                    var taken = new HashSet<string>();
                    foreach (var obj in b2bActive) if (obj is Dictionary<string, object> ar) taken.Add(ar.GetString("name", ""));
                    foreach (var obj in b2b.GetList("churn")) if (obj is Dictionary<string, object> cr) taken.Add(cr.GetString("name", ""));
                    int idx = MathHelpers.PosMod(seedValue, b2bNames.Count);
                    string bname = b2bNames[idx]?.ToString() ?? "";
                    for (int n = 0; n < b2bNames.Count; n++)
                    {
                        bname = b2bNames[MathHelpers.PosMod(idx + n, b2bNames.Count)]?.ToString() ?? "";
                        if (!taken.Contains(bname)) break;
                    }
                    if (taken.Contains(bname)) bname = $"{bname} · {day}";
                    int seats = MathHelpers.Clampi(10 + MathHelpers.PosMod(seedValue, 5) * 5, cfg.GetInt("min_seats", 10), cfg.GetInt("max_seats", 30));
                    int fee = MathHelpers.Clampi(seats * 100 + (trust >= 85 ? 500 : 0), cfg.GetInt("min_daily_fee", 1500), cfg.GetInt("max_daily_fee", 3000));
                    b2bLeads.Add(new Dictionary<string, object>
                    {
                        ["id"] = $"b2b-{day}-1",
                        ["name"] = bname,
                        ["seats"] = seats,
                        ["daily_fee"] = fee,
                        ["support_load"] = (int)Math.Ceiling(seats / 5.0),
                        ["satisfaction"] = 80,
                        ["joined_day"] = day,
                        ["breach_days"] = 0,
                    });
                }
            }
        }

        public static bool SetPolicy(Dictionary<string, object> s, string policy)
        {
            if (s.GetDict("office").ContainsKey("night")) return false;
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || !Policies.Contains(policy)) return false;
            Ensure(s);
            var subs = s.GetDict("subscribers");
            if (subs.GetString("policy", "balanced") == policy) return false;
            subs["policy"] = policy;
            RivalDrama.React(s);
            return true;
        }

        private static int Index(Dictionary<string, object> book, string id)
        {
            var leads = book.GetList("leads");
            for (int i = 0; i < leads.Count; i++)
                if (leads[i] is Dictionary<string, object> l && l.GetString("id", "") == id) return i;
            return -1;
        }

        private static List<Dictionary<string, object>> MarketingRows(Dictionary<string, object> s)
        {
            var outList = new List<Dictionary<string, object>>();
            int day = s.GetInt("day", 1);
            foreach (var m in MarketingSales.Offered(s, "booking"))
            {
                var r = Row(m.GetString("id", ""), m.GetString("name", ""), m.GetString("plan", "starter"), day);
                r["satisfaction"] = m.GetInt("satisfaction", 70);
                outList.Add(r);
            }
            return outList;
        }

        public static bool Accept(Dictionary<string, object> s, string id, bool expand = false)
        {
            if (s.GetDict("office").ContainsKey("night")) return false;
            var book = s.GetDict("subscribers");
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || book.IsEmpty()) return false;
            int day = s.GetInt("day", 1);
            if (book.GetInt("opened_day", 0) != day) return false;

            int i = Index(book, id);
            var leads = book.GetList("leads");
            Dictionary<string, object> row = null;
            if (i >= 0) row = leads[i] as Dictionary<string, object>;
            else
            {
                foreach (var candidate in MarketingRows(s))
                    if (candidate.GetString("id", "") == id) { row = candidate; break; }
            }
            if (row == null) return false;
            if (day >= 5 && !book.GetBool("free_continue", false)) return false;

            int availableSlots = CloudDatacenter.BookingCapacity(s);
            var active = book.GetList("active");
            if (active.Count > availableSlots) return false;
            bool full = active.Count == availableSlots;
            if (full != expand || (expand && (s.GetInt("cash", 0) < SlotCost || !CloudDatacenter.CanExpandBooking(s))))
                return false;
            if (i < 0 && !MarketingSales.Consume(s, id, "accepted")) return false;
            if (expand)
            {
                s["cash"] = s.GetInt("cash", 0) - SlotCost;
                SimRecordCash(s, "product", SlotCost);
                s["capacity"] = s.GetInt("capacity", 0) + 1;
                book["expansions"] = book.GetInt("expansions", 0) + 1;
                row["expanded"] = true;
            }
            row["joined_day"] = day;
            if (i >= 0) leads.RemoveAt(i);
            active.Add(row);
            s["load"] = active.Count;
            CloudDatacenter.Admit(s, "booking", row.GetString("id", ""));
            RivalDrama.React(s);
            return true;
        }

        public static bool Decline(Dictionary<string, object> s, string id)
        {
            if (s.GetDict("office").ContainsKey("night")) return false;
            var book = s.GetDict("subscribers");
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || book.IsEmpty()) return false;
            if (book.GetInt("opened_day", 0) != s.GetInt("day", 1)) return false;
            int i = Index(book, id);
            if (i < 0)
            {
                foreach (var r in MarketingRows(s))
                    if (r.GetString("id", "") == id) return MarketingSales.Consume(s, id, "declined");
                return false;
            }
            book.GetList("leads").RemoveAt(i);
            return true;
        }

        public static bool AcceptB2b(Dictionary<string, object> s, string id)
        {
            if (s.GetDict("office").ContainsKey("night")) return false;
            var book = s.GetDict("subscribers");
            int day = s.GetInt("day", 1);
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || book.IsEmpty()) return false;
            if (book.GetInt("opened_day", 0) != day || !book.TryGetValue("b2b", out var bObj) || bObj is not Dictionary<string, object> b2b) return false;
            if (day >= 5 && !book.GetBool("free_continue", false)) return false;
            if (!B2bEligible(s)) return false;
            var cfg = B2bCfg();
            var b2bActive = b2b.GetList("active");
            if (b2bActive.Count >= cfg.GetInt("max_active", 3)) return false;
            var b2bLeads = b2b.GetList("leads");
            int idx = -1;
            for (int i = 0; i < b2bLeads.Count; i++)
                if (b2bLeads[i] is Dictionary<string, object> l && l.GetString("id", "") == id) { idx = i; break; }
            if (idx < 0) return false;
            var row = (Dictionary<string, object>)b2bLeads[idx];
            row["joined_day"] = day;
            b2bLeads.RemoveAt(idx);
            b2bActive.Add(row);
            RivalDrama.React(s);
            return true;
        }

        public static bool DeclineB2b(Dictionary<string, object> s, string id)
        {
            if (s.GetDict("office").ContainsKey("night")) return false;
            var book = s.GetDict("subscribers");
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || book.IsEmpty()) return false;
            if (book.GetInt("opened_day", 0) != s.GetInt("day", 1) || !book.TryGetValue("b2b", out var bObj) || bObj is not Dictionary<string, object> b2b) return false;
            var b2bLeads = b2b.GetList("leads");
            for (int i = 0; i < b2bLeads.Count; i++)
            {
                if (b2bLeads[i] is Dictionary<string, object> l && l.GetString("id", "") == id)
                {
                    b2bLeads.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        private static (int delta, List<object> reasons) Experience(Dictionary<string, object> row, int queue, int trust, int feature, string policy)
        {
            var reasons = new List<object>();
            int delta = queue == 0 ? 17 : (queue == 1 ? 12 : (queue <= 3 ? 4 : (queue < 8 ? -12 : -30)));
            if (queue > 3) reasons.Add("backlog");
            if (trust >= 80) delta += 4;
            else if (trust < 75) { delta -= 5; reasons.Add("trust"); }
            string minVer = row.GetString("min_version", "v1.0");
            int required = minVer == "v1.0" ? 0 : (minVer == "v1.5" ? 3 : 6);
            if (feature < required) { delta -= 8; reasons.Add("version"); }
            else delta += feature > required ? 2 : 1;
            if (policy == "accessible") delta += 4;
            else if (policy == "premium")
            {
                delta -= 4;
                if (queue >= 3) delta -= 4;
                reasons.Add("premium");
            }
            return (delta, reasons);
        }

        public static int Settle(Dictionary<string, object> s, Dictionary<string, object> pressure = null)
        {
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8) return 0;
            Ensure(s);
            var book = s.GetDict("subscribers");
            int day = s.GetInt("day", 1);
            if (book.GetInt("closed_day", 0) >= day) return 0;
            if (pressure == null || pressure.IsEmpty()) pressure = RivalDrama.Pressure(s);

            var keep = new List<object>();
            int gross = 0;
            double studioMult = CustomerTaste.Price(s) * (s.GetDict("product_studio").IsEmpty() ? 1.0 : ProductStudio.QualityProfile(s, "booking").GetDouble("revenue_mult", 1.0));
            bool hasPrepaid = !s.GetDict("prepaid_contracts").IsEmpty();
            string policy = book.GetString("policy", "balanced");
            int trust = s.GetInt("trust", 0);
            int feature = s.GetInt("feature", 0);
            int queue = s.GetInt("queue", 0);
            int matureBonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            int ret = MarketingSales.Retention(s);
            int priceLoss = pressure.GetInt("price_loss", 0);
            int slaLoss = pressure.GetInt("sla_loss", 0);
            int featLoss = pressure.GetInt("feature_loss", 0);
            var churn = book.GetList("churn");

            foreach (var obj in book.GetList("active"))
            {
                if (obj is not Dictionary<string, object> row) continue;
                if (!Eligible(row, day))
                {
                    keep.Add(row);
                    continue;
                }
                string rid = row.GetString("id", "");
                bool prepaidCovered = hasPrepaid && PrepaidContracts.IsCovered(s, rid, day);
                if (!prepaidCovered)
                {
                    int quoted = Quote(row, trust, feature, policy, matureBonus);
                    gross += studioMult == 1.0 ? quoted : (int)Math.Round(quoted * studioMult);
                }
                var (expDelta, expReasons) = Experience(row, queue, trust, feature, policy);
                int recPen = MacroEconomy.RecessionChurnPenalty(s, row.GetString("plan", ""));
                if (recPen > 0 && policy == "premium") recPen += 3;
                int sat = MathHelpers.Clampi(row.GetInt("satisfaction", 70) + expDelta + ret - priceLoss - slaLoss - featLoss - recPen, 0, 100);
                row["satisfaction"] = sat;
                if (priceLoss > 0) expReasons.Add("undercut");
                if (slaLoss > 0) expReasons.Add("sla_pressure");
                if (featLoss > 0) expReasons.Add("feature_pressure");
                if (recPen > 0) expReasons.Add("recession");

                if (sat < 45)
                {
                    row["risk_days"] = row.GetInt("risk_days", 0) + 1;
                    var finalReasons = expReasons.Count > 0 ? expReasons : new List<object> { "recovering" };
                    row["reasons"] = finalReasons;
                    row["reason"] = finalReasons[0]?.ToString() ?? "";
                }
                else
                {
                    row["risk_days"] = 0;
                    row["reason"] = "";
                    row["reasons"] = new List<object>();
                }
                if (row.GetInt("risk_days", 0) >= 2)
                {
                    row["day"] = day;
                    row["competitor"] = priceLoss > 0 ? "HızBulut" : ((policy == "premium" || slaLoss > 0) ? "BulutHan" : "");
                    churn.Add(row);
                    if (hasPrepaid) PrepaidContracts.OnChurn(s, rid, day);
                }
                else
                {
                    keep.Add(row);
                    if (hasPrepaid) PrepaidContracts.ConsumeDay(s, rid, day);
                }
            }
            book["active"] = keep;

            if (book.TryGetValue("b2b", out var bObj) && bObj is Dictionary<string, object> b2b)
            {
                var cfg = B2bCfg();
                var b2bKeep = new List<object>();
                var b2bChurn = b2b.GetList("churn");
                bool slaBroken = queue >= 4 || CloudDatacenter.ThermalRisk(s)
                    || (ModularRacksIsActive(s) && ModularRacksAffectedServices(s).Count > 0)
                    || s.GetInt("trust", 0) < 60;
                double refundRatio = cfg.GetDouble("sla_refund_ratio", 0.5);
                int slaTrustPen = cfg.GetInt("sla_trust_penalty", 8);

                foreach (var obj in b2b.GetList("active"))
                {
                    if (obj is not Dictionary<string, object> brow) continue;
                    if (brow.GetInt("joined_day", 0) >= day)
                    {
                        b2bKeep.Add(brow);
                        continue;
                    }
                    int bFee = brow.GetInt("daily_fee", 0);
                    gross += bFee;
                    if (slaBroken)
                    {
                        int refund = (int)Math.Round(bFee * refundRatio);
                        int cash = s.GetInt("cash", 0);
                        int paidRef = Math.Min(Math.Max(0, cash), refund);
                        if (paidRef > 0)
                        {
                            s["cash"] = cash - paidRef;
                            SimRecordCash(s, "sla", paidRef);
                        }
                        s["trust"] = Math.Max(0, s.GetInt("trust", 0) - slaTrustPen);
                        int bd = brow.GetInt("breach_days", 0) + 1;
                        brow["breach_days"] = bd;
                        brow["satisfaction"] = Math.Max(0, brow.GetInt("satisfaction", 80) - 25);
                        if (bd >= 2)
                        {
                            brow["day"] = day;
                            brow["reason"] = "sla_breach";
                            b2bChurn.Add(brow);
                        }
                        else
                        {
                            b2bKeep.Add(brow);
                        }
                    }
                    else
                    {
                        brow["breach_days"] = 0;
                        brow["satisfaction"] = Math.Min(100, brow.GetInt("satisfaction", 80) + 4);
                        b2bKeep.Add(brow);
                    }
                }
                b2b["active"] = b2bKeep;
            }

            book["closed_day"] = day;
            book["last_gross"] = gross;
            s["load"] = keep.Count;
            return gross;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            var book = subs.IsEmpty() ? Legacy(s) : subs;
            var outDict = book.Duplicate(true);
            var outLeads = outDict.GetList("leads");
            foreach (var m in MarketingRows(s)) outLeads.Add(m);

            int gross = 0;
            int nextGross = 0;
            int day = s.GetInt("day", 1);
            int forecastTrust = Math.Max(0, s.GetInt("trust", 0) - Math.Min(s.GetInt("queue", 0), 12));
            int feature = s.GetInt("feature", 0);
            string policy = book.GetString("policy", "balanced");
            int matureBonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            int satisfaction = 0;
            int risks = 0;
            bool hasPrepaid = !s.GetDict("prepaid_contracts").IsEmpty();
            double studioMult = CustomerTaste.Price(s) * (s.GetDict("product_studio").IsEmpty() ? 1.0 : ProductStudio.QualityProfile(s, "booking").GetDouble("revenue_mult", 1.0));
            var outActive = outDict.GetList("active");

            foreach (var obj in outActive)
            {
                if (obj is not Dictionary<string, object> row) continue;
                int quoted = Quote(row, forecastTrust, feature, policy, matureBonus);
                int fee = studioMult == 1.0 ? quoted : (int)Math.Round(quoted * studioMult);
                row["daily_fee"] = fee;
                string rid = row.GetString("id", "");
                bool rowCovered = hasPrepaid && PrepaidContracts.IsCovered(s, rid, day);
                if (hasPrepaid && PrepaidContracts.IsActiveFor(s, rid))
                {
                    row["prepaid"] = true;
                    row["prepaid_remaining"] = PrepaidContracts.RemainingFor(s, rid);
                }
                if (!rowCovered)
                {
                    nextGross += fee;
                    if (Eligible(row, day)) gross += fee;
                }
                satisfaction += row.GetInt("satisfaction", 70);
                if (row.GetInt("risk_days", 0) > 0) risks += 1;
            }
            foreach (var obj in outLeads)
                if (obj is Dictionary<string, object> row)
                    row["daily_fee"] = (int)Math.Round(Quote(row, forecastTrust, feature, policy, matureBonus) * CustomerTaste.Price(s));

            var b2bRaw = book.GetDict("b2b");
            var b2bActive = b2bRaw.GetList("active").Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();
            var b2bLeads = b2bRaw.GetList("leads").Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();
            var b2bChurn = b2bRaw.GetList("churn").Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();
            int b2bRev = 0;
            int b2bNextRev = 0;
            foreach (var obj in b2bActive)
            {
                if (obj is not Dictionary<string, object> brow) continue;
                int df = brow.GetInt("daily_fee", 0);
                b2bNextRev += df;
                if (brow.GetInt("joined_day", 1) < day) b2bRev += df;
            }

            bool canLive = s.GetBool("product", false) && s.GetInt("phase", 0) == 8 && !s.GetDict("office").ContainsKey("night") && (day < 5 || subs.GetBool("free_continue", false));
            outDict["available"] = s.GetBool("product", false);
            outDict["risk_count"] = risks;
            outDict["pending_count"] = outLeads.Count;
            outDict["occupancy"] = outActive.Count;
            outDict["capacity"] = CloudDatacenter.BookingCapacity(s);
            outDict["day"] = day;
            outDict["version"] = Ver(feature);
            outDict["average_satisfaction"] = (int)Math.Round((double)satisfaction / Math.Max(1, outActive.Count));
            outDict["can_accept_today"] = canLive;
            outDict["can_bill_tomorrow"] = canLive;
            outDict["forecast_trust"] = forecastTrust;
            outDict["daily_revenue"] = gross;
            outDict["next_daily_revenue"] = nextGross;
            outDict["support_load"] = SupportLoad(s);
            outDict["b2b"] = new Dictionary<string, object>
            {
                ["eligible"] = B2bEligible(s),
                ["active"] = b2bActive,
                ["leads"] = b2bLeads,
                ["churn"] = b2bChurn,
                ["daily_revenue"] = b2bRev,
                ["next_daily_revenue"] = b2bNextRev,
            };
            return outDict;
        }

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && d >= lo && d <= hi && d == Math.Floor(d);
            if (v is float f) return float.IsFinite(f) && f >= lo && f <= hi && f == MathF.Floor(f);
            return false;
        }

        public static bool Valid(Dictionary<string, object> book)
        {
            if (book == null) return false;
            bool freeCont = false;
            if (book.TryGetValue("free_continue", out var fcObj))
            {
                if (fcObj is not bool fc) return false;
                freeCont = fc;
            }
            int openedDay = book.GetInt("opened_day", 0);
            if (freeCont && openedDay < 5) return false;
            if (book.GetInt("schema", -1) != 1 || !Policies.Contains(book.GetString("policy", ""))) return false;
            foreach (var key in new[] { "opened_day", "closed_day", "last_gross", "baseline_capacity", "expansions" })
                if (!Whole(book.GetValueOrDefault(key), 0, 1000000)) return false;
            int closedDay = book.GetInt("closed_day", 0);
            if (closedDay > openedDay) return false;

            var seen = new HashSet<string>();
            int expanded = 0;
            foreach (var key in new[] { "active", "leads", "churn" })
            {
                if (!book.TryGetValue(key, out var listObj) || listObj is not List<object> list || list.Count > 1000) return false;
                int ordinaryLeads = 0;
                if (key == "leads" && openedDay >= 5 && !freeCont && list.Count > 0) return false;
                foreach (var rObj in list)
                {
                    if (rObj is not Dictionary<string, object> r) return false;
                    if (r.GetValueOrDefault("id") is not string rid || rid.Length == 0 || r.GetValueOrDefault("name") is not string rname || rname.Length == 0)
                        return false;
                    if (!seen.Add(rid)) return false;
                    if (key == "leads" && !rid.StartsWith("organic-booking-") && !rid.StartsWith("studio-booking-") && !rid.StartsWith("fair-booking-"))
                    {
                        ordinaryLeads += 1;
                        if (ordinaryLeads > 3) return false;
                    }
                    string plan = r.GetString("plan", "");
                    if (!Price.ContainsKey(plan)) return false;
                    if (r.GetInt("daily_fee", -1) != Price[plan] || r.GetInt("support_load", -1) != Support[plan] || r.GetString("min_version", "") != Version[plan])
                        return false;
                    if (!Whole(r.GetValueOrDefault("satisfaction"), 0, 100) || !Whole(r.GetValueOrDefault("joined_day"), 1, 1000000) || !Whole(r.GetValueOrDefault("risk_days"), 0, 2))
                        return false;
                    if (r.GetValueOrDefault("expanded") is not bool rExpanded || r.GetValueOrDefault("reason") is not string rReason || r.GetValueOrDefault("reasons") is not List<object> rReasons)
                        return false;
                    var seenReasons = new HashSet<string>();
                    foreach (var codeObj in rReasons)
                    {
                        if (codeObj is not string code || !ValidReasonCodes.Contains(code) || !seenReasons.Add(code)) return false;
                    }
                    int risk = r.GetInt("risk_days");
                    int sat = r.GetInt("satisfaction");
                    if (risk == 0 && (rReason != "" || rReasons.Count > 0)) return false;
                    if (risk > 0 && (sat >= 45 || rReasons.Count == 0 || rReason != (rReasons[0]?.ToString() ?? ""))) return false;
                    int joined = r.GetInt("joined_day");
                    if (key != "leads" && joined > Math.Max(1, openedDay)) return false;

                    if (rid.StartsWith("legacy-"))
                    {
                        if (key == "leads" || rExpanded || plan != "starter" || joined != 1) return false;
                        string[] originals = new[] { "legacy-1", "legacy-2" };
                        int oIdx = Array.IndexOf(originals, rid);
                        if (oIdx < 0 || rname != Names[oIdx]) return false;
                    }
                    else if (rid.StartsWith("organic-booking-"))
                    {
                        if (!book.TryGetValue("product_portfolio", out var pp) || pp is not Dictionary<string, object> || !ProductPortfolio.OrganicBookingMatches(book, r))
                            return false;
                    }
                    else if (rid.StartsWith("studio-booking-"))
                    {
                        if (rExpanded || plan != "starter") return false;
                    }
                    else if (rid.StartsWith("fair-booking-"))
                    {
                        if (rExpanded) return false;
                    }
                    else if (rid.StartsWith("marketing-"))
                    {
                        if (key == "leads" || !MarketingSales.Matches(book, r, "booking")) return false;
                    }
                    else
                    {
                        if (rid != $"lead-{joined}-1" && rid != $"lead-{joined}-2" && rid != $"lead-{joined}-3") return false;
                        if (key != "leads" && joined >= 5 && !freeCont) return false;
                    }

                    if (rExpanded) expanded += 1;
                    if (key == "churn")
                    {
                        string comp = r.GetString("competitor", "");
                        if (risk != 2 || !Whole(r.GetValueOrDefault("day"), joined, closedDay) || (comp != "" && comp != "BulutHan" && comp != "HızBulut"))
                            return false;
                    }
                    else if (risk >= 2) return false;
                    if (key == "leads" && (joined != openedDay || risk > 0 || rExpanded)) return false;
                }
            }
            return expanded == book.GetInt("expansions", -1);
        }

        public static bool HasExtension(Dictionary<string, object> book)
        {
            if (book.TryGetValue("managed", out var mObj) && mObj is Dictionary<string, object> managed
                && managed.TryGetValue("customers", out var mcObj) && mcObj is List<object> customers)
            {
                foreach (var rObj in customers)
                    if (rObj is Dictionary<string, object> row && row.GetInt("joined_day", 0) == 4) return true;
            }
            foreach (var key in new[] { "active", "churn" })
            {
                foreach (var rObj in book.GetList(key))
                {
                    if (rObj is not Dictionary<string, object> row || row.GetInt("joined_day", 0) != 4) continue;
                    string rid = row.GetString("id", "");
                    if (rid.StartsWith("lead-4-") || rid.StartsWith("marketing-4-") || rid.StartsWith("organic-booking-4-") || rid.StartsWith("studio-booking-4-") || rid.StartsWith("fair-booking-"))
                        return true;
                }
            }
            return false;
        }

        private static bool ValidB2b(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count != 3) return false;
            foreach (var k in new[] { "active", "leads", "churn" })
            {
                if (!raw.TryGetValue(k, out var lObj) || lObj is not List<object> list || list.Count > 20) return false;
                foreach (var rObj in list)
                {
                    if (rObj is not Dictionary<string, object> row) return false;
                    if (row.GetValueOrDefault("id") is not string rid || rid.Length == 0) return false;
                    if (row.GetValueOrDefault("name") is not string rname || rname.Length == 0) return false;
                    if (!Whole(row.GetValueOrDefault("seats"), 10, 30) || !Whole(row.GetValueOrDefault("daily_fee"), 1500, 3000)) return false;
                    if (!Whole(row.GetValueOrDefault("support_load"), 1, 20) || !Whole(row.GetValueOrDefault("satisfaction"), 0, 100)) return false;
                    if (!Whole(row.GetValueOrDefault("joined_day"), 1, 1000000) || !Whole(row.GetValueOrDefault("breach_days"), 0, 2)) return false;
                }
            }
            return true;
        }

        public static bool ValidSave(Dictionary<string, object> book, Dictionary<string, object> state)
        {
            if (book.ContainsKey("product_portfolio") && !ProductPortfolio.Valid(book["product_portfolio"], state)) return false;
            var studioData = state.GetDict("product_studio");
            var fairsData = state.GetDict("annual_fairs");
            foreach (var key in new[] { "active", "leads", "churn" })
            {
                foreach (var rObj in book.GetList(key))
                {
                    if (rObj is not Dictionary<string, object> row) continue;
                    string rid = row.GetString("id", "");
                    if (rid.StartsWith("studio-booking-") && !ProductStudio.MatchesBookingLead(studioData, row)) return false;
                    if (rid.StartsWith("fair-booking-") && !AnnualFairs.MatchesBookingLead(fairsData, row)) return false;
                }
            }
            if (!Valid(book) || !state.GetBool("product", false)) return false;
            if (book.ContainsKey("datacenter") && !CloudDatacenter.Valid(book["datacenter"], state)) return false;
            int openedDay = book.GetInt("opened_day", 0);
            if (book.ContainsKey("rival_drama") && !RivalDrama.Valid(book["rival_drama"], openedDay)) return false;
            if (book.ContainsKey("marketing") && !MarketingSales.ValidSave(book["marketing"], book, state)) return false;
            if (book.ContainsKey("resilience") && !ResilienceOps.Valid(book["resilience"], state)) return false;
            if (book.ContainsKey("managed") && !ManagedServices.Valid(book["managed"], book, state)) return false;
            if (book.ContainsKey("b2b") && !ValidB2b(book["b2b"])) return false;

            bool freeCont = book.GetBool("free_continue", false);
            int sDay = state.GetInt("day", 0);
            if (openedDay > sDay || (openedDay > 5 && !freeCont)) return false;
            if (openedDay == 5 && !freeCont && !HasExtension(book)) return false;
            if (state.GetInt("phase", 0) == 8 && (openedDay != sDay || book.GetInt("closed_day", 0) >= sDay)) return false;

            int sales = state.GetInt("sales", -1);
            if (sales != 0 && sales != 250 && sales != 410) return false;
            int original = sales == 0 ? 0 : (sales == 250 ? 1 : 2);
            if (book.GetInt("baseline_capacity", -1) != Math.Max(1, original)) return false;
            int initial = 0;
            foreach (var key in new[] { "active", "churn" })
                foreach (var rObj in book.GetList(key))
                    if (rObj is Dictionary<string, object> r && r.GetString("id", "").StartsWith("legacy-")) initial += 1;
            if (initial != original) return false;
            if (book.GetInt("closed_day", 0) == 0 && book.GetInt("last_gross", 0) != 0) return false;
            int cap = state.GetInt("capacity", -1);
            var activeList = book.GetList("active");
            return activeList.Count == state.GetInt("load", -1)
                && book.GetInt("baseline_capacity", 0) + book.GetInt("expansions", 0) == cap
                && (cap >= activeList.Count || CloudDatacenter.ValidCapacity(state, "booking"));
        }
    }
}
