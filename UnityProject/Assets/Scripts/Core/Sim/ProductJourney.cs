using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Sim
{
    public class ProductJourney
    {
        public static int MatureDayBonusPerSubscriber = 15;

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, int> SimWageBalance = _ => 0;
        public static Func<Dictionary<string, object>, bool> SimHasSubscriptionExtension = _ => false;

        public static readonly Dictionary<string, string[]> Decisions = new Dictionary<string, string[]>
        {
            ["team"] = new[] { "Destek ile ürün geliştirme arasında zamanı paylaştır.", "Split work between support and product development." },
            ["team_extra"] = new[] { "Yeni aboneler yarın hizmete girer. Son ekip gününün destek yüküne hazırlan.", "New accounts start tomorrow. Prepare for the final team day’s support load." },
            ["team_choice"] = new[] { "SaaS günlerine ofiste devam et veya barındırmaya geç.", "Continue SaaS days in the office or move on to hosting." },
            ["team_close"] = new[] { "Son ekip gününü kapat; sonra bir hosting teklifi seç.", "Close the last team day, then choose a hosting offer." },
            ["hosting"] = new[] { "2 veya 9 günlük hosting sözleşmesi seç.", "Choose a 2-day or 9-day hosting contract." },
            ["addons"] = new[] { "Arşiv veya yönetilen veritabanı hizmetini değerlendir.", "Consider archive or managed database services." },
            ["portfolio"] = new[] { "Hangi müşteriye nasıl destek sözü vereceğini seç.", "Choose a customer and a support commitment." },
            ["week_or_move"] = new[] { "Mevcut kapasiteyle devam et veya taşımayı değerlendir.", "Keep the current capacity or consider a migration." },
            ["week_start"] = new[] { "Yeni haftada ekibin önceliğini belirle.", "Choose the team’s priority for the new week." },
            ["week"] = new[] { "Teslim, destek ve ürün işleri arasında süre paylaştır.", "Split work between delivery, support and product development." },
            ["growth"] = new[] { "Yeni müşteri yükünü mevcut kapasiteyle karşılaştır.", "Compare the new customer’s load with current capacity." },
            ["bottleneck"] = new[] { "Darboğazı bul: destek ekibi mi, fiziksel kapasite mi?", "Find the bottleneck: support staffing or physical capacity?" },
            ["site"] = new[] { "İkinci oda yatırımıyla dış kaynak maliyetini karşılaştır.", "Compare a second room with outsourced capacity." },
            ["rival"] = new[] { "Rakibin teklifini fiyat ve hizmet kanıtıyla karşılaştır.", "Compare the rival’s offer on price and service evidence." },
            ["goal"] = new[] { "Düzenli hizmet geliriyle giderleri karşılama yolunu seç.", "Choose how recurring service revenue will cover costs." },
            ["open"] = new[] { "Şirketin bir sonraki yatırımını ve hizmet odağını belirle.", "Choose the company’s next investment and service focus." },
            ["review"] = new[] { "Dönem sonucunu ve karşılanmayan koşulları incele.", "Review this period’s result and unmet conditions." },
        };

        public static string VersionForFeature(int points)
        {
            return points >= 6 ? "v2.0" : (points >= 3 ? "v1.5" : "v1.0");
        }

        public static Dictionary<string, object> Product(Dictionary<string, object> s)
        {
            if (!s.GetBool("product", false))
            {
                return new Dictionary<string, object>
                {
                    ["available"] = false,
                    ["version"] = "",
                    ["feature"] = 0,
                    ["next_version"] = "v1.0",
                    ["next_at"] = 0,
                    ["bonus_per_subscriber"] = 0,
                };
            }
            int n = MathHelpers.Clampi(s.GetInt("feature", 0), 0, 6);
            bool advanced = n >= 3;
            bool mature = n == 6;
            int bonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            return new Dictionary<string, object>
            {
                ["available"] = true,
                ["version"] = VersionForFeature(n),
                ["feature"] = n,
                ["next_version"] = mature ? "" : (advanced ? "v2.0" : "v1.5"),
                ["next_at"] = mature ? 0 : (advanced ? 6 : 3),
                ["bonus_per_subscriber"] = mature ? bonus : 0,
            };
        }

        public static string Label(Dictionary<string, object> p, string lang)
        {
            bool en = lang == "en";
            string ver = p.GetString("version", "");
            string rank = ver switch
            {
                "v1.0" => en ? "Core" : "Çekirdek",
                "v1.5" => en ? "Advanced" : "Gelişmiş",
                _ => en ? "Mature" : "Olgun Sürüm",
            };
            return $"{(en ? "Booking" : "Randevu")} {ver} · {rank} · {p.GetInt("feature", 0)}/6";
        }

        public static string NextBenefit(Dictionary<string, object> s, string lang)
        {
            var p = Product(s);
            bool en = lang == "en";
            int bonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            return p.GetString("version", "") switch
            {
                "v1.0" => en
                    ? $"3/6 → v1.5 · 6/6 → v2.0, +${bonus} base per subscriber/day"
                    : $"3/6 → v1.5 · 6/6 → v2.0, abone başına +${bonus}/gün baz",
                "v1.5" => en
                    ? $"6/6 → v2.0 adds ${bonus} to the daily base fee"
                    : $"6/6 → v2.0 ile günlük baz ücrete +${bonus}",
                "v2.0" => en
                    ? $"Team day bonus · +${p.GetInt("bonus_per_subscriber", 0)} base per subscriber/day"
                    : $"Ekip günü primi · Günlük baz ücrete +${p.GetInt("bonus_per_subscriber", 0)}",
                _ => "",
            };
        }

        public static Dictionary<string, object> Period(Dictionary<string, object> s)
        {
            int active = 0;
            foreach (var member in SimEmployees(s))
                if (member != null && member.Count > 0) active += 1;
            int feature = s.GetInt("feature", 0);
            bool hasProduct = s.GetBool("product", false);
            return new Dictionary<string, object>
            {
                ["phase"] = s.GetInt("phase", 0),
                ["cash"] = s.GetInt("cash", 0),
                ["staff"] = active,
                ["wages_due"] = SimWageBalance(s),
                ["calendar_due"] = CalendarLedger.Summary(s).GetInt("debt", 0),
                ["trust"] = s.GetInt("trust", 0),
                ["feature"] = feature,
                ["version"] = hasProduct ? VersionForFeature(feature) : "",
                ["occupancy"] = s.GetInt("load", 0),
                ["capacity"] = CloudDatacenter.BookingCapacity(s),
                ["decision"] = Decision(s),
            };
        }

        private static string Decision(Dictionary<string, object> s)
        {
            int phase = s.GetInt("phase", 0);
            int day = s.GetInt("day", 1);
            switch (phase)
            {
                case 8:
                    if (s.GetBool("product", false) && day >= 4) return "team_choice";
                    if (day == 4 && SimHasSubscriptionExtension(s)) return "team_extra";
                    return day >= 4 ? "team_close" : "team";
                case 9:
                case 10: return "hosting";
                case 12: return "addons";
                case 14: return "portfolio";
                case 17:
                {
                    var p = s.GetDict("portfolio");
                    return (OperationsCycle.IsActive(p) && p.GetInt("cap", 0) < 5) ? "week_or_move" : "week_start";
                }
                case 20: return "week_start";
                case 22:
                case 24: return "week";
                case 25: return "growth";
                case 29:
                {
                    var g = s.GetDict("growth");
                    return (g.GetBool("existing", false) && g.GetInt("prospect", 0) == 1) ? "bottleneck" : "review";
                }
                case 32:
                {
                    var bill = s.GetDict("operator").GetDict("bill");
                    return (bill.GetBool("old_retained", false) && bill.GetBool("new_retained", false)) ? "site" : "review";
                }
                case 35: return "rival";
                case 39: return "goal";
                case 43: return s.GetDict("goal").GetInt("status", 0) == 1 ? "open" : "review";
                default: return "";
            }
        }

        public static string DecisionText(Dictionary<string, object> s, string lang)
        {
            string key = Decision(s);
            if (key == "" || !Decisions.TryGetValue(key, out var pair)) return "";
            return pair[lang == "en" ? 1 : 0];
        }
    }
}
