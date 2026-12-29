using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class VpsHosting
    {
        public static readonly List<string> Tiers = new List<string> { "micro", "standard", "dedicated" };
        public static readonly List<int> TierSlots = new List<int> { 1, 2, 3 };
        public static readonly List<int> TierHeat = new List<int> { 1, 2, 4 };
        public static readonly List<int> TierFee = new List<int> { 95, 185, 280 };
        public static readonly List<string> TierTr = new List<string> { "Mikro VPS", "Standart VPS", "Ayrılmış IaaS" };
        public static readonly List<string> TierEn = new List<string> { "Micro VPS", "Standard VPS", "Dedicated IaaS" };
        public static readonly List<string> TenantNames = new List<string>
        {
            "Kıyı Medya", "Martı Cloud", "Ada Analitik", "Rüzgar Bilişim",
            "Deniz Ticaret", "Sırta Yazılım", "Vadi Lojistik", "Yelken Dijital",
            "Kuzey Radyo", "Atlas Stüdyo",
        };
        public const int MaxTenants = 50;
        public const int MaxDeclined = 200;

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

        private static Dictionary<string, object> Answer(bool ok, string reason = "", Dictionary<string, object> data = null)
        {
            return new Dictionary<string, object>
            {
                ["ok"] = ok,
                ["reason"] = reason,
                ["data"] = data ?? new Dictionary<string, object>(),
            };
        }

        public static bool Available(Dictionary<string, object> s)
        {
            return s.GetInt("phase", 0) == 8
                && s.GetBool("product", false)
                && !s.GetDict("office").ContainsKey("night")
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);
        }

        private static Dictionary<string, object> Read(Dictionary<string, object> s) => s.GetDict("vps_hosting");

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var cur = Read(s);
            if (cur.IsEmpty())
            {
                cur = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["closed_day"] = 0,
                    ["last_gross"] = 0,
                    ["tenants"] = new List<object>(),
                    ["declined"] = new List<object>(),
                };
                s["vps_hosting"] = cur;
            }
            return cur;
        }

        public static Dictionary<string, object> Quote(int day, int slot)
        {
            if (day < 1 || day > 1000000 || slot < 0 || slot > 2) return new Dictionary<string, object>();
            string name = TenantNames[MathHelpers.PosMod(day * 3 + slot * 5, TenantNames.Count)];
            return new Dictionary<string, object>
            {
                ["id"] = $"vps-{day}-{slot}",
                ["slot"] = slot,
                ["tier"] = Tiers[slot],
                ["title_tr"] = TierTr[slot],
                ["title_en"] = TierEn[slot],
                ["name"] = $"{name} · {day}/{slot + 1}",
                ["slots"] = TierSlots[slot],
                ["heat"] = TierHeat[slot],
                ["daily_fee"] = TierFee[slot],
                ["day"] = day,
            };
        }

        public static Dictionary<string, object> ById(string id)
        {
            var parts = id.Split('-');
            if (parts.Length != 3 || parts[0] != "vps") return new Dictionary<string, object>();
            if (!int.TryParse(parts[1], out int d) || !int.TryParse(parts[2], out int slot)) return new Dictionary<string, object>();
            if (d.ToString() != parts[1] || slot.ToString() != parts[2]) return new Dictionary<string, object>();
            var q = Quote(d, slot);
            return q.GetString("id", "") == id ? q : new Dictionary<string, object>();
        }

        private static bool HasTenant(Dictionary<string, object> book, string id)
        {
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t && t.GetString("id", "") == id) return true;
            return false;
        }

        public static int LoadUnits(Dictionary<string, object> s)
        {
            var book = Read(s);
            if (book.IsEmpty()) return 0;
            int total = 0;
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t) total += t.GetInt("slots", 0);
            return total;
        }

        public static int HeatUnits(Dictionary<string, object> s)
        {
            var book = Read(s);
            if (book.IsEmpty()) return 0;
            int total = 0;
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t) total += t.GetInt("heat", 0);
            return total;
        }

        public static int DailyRevenue(Dictionary<string, object> s)
        {
            var book = Read(s);
            if (book.IsEmpty()) return 0;
            int total = 0;
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t) total += t.GetInt("daily_fee", 0);
            return total;
        }

        public static int BillableRevenue(Dictionary<string, object> s)
        {
            var book = Read(s);
            if (book.IsEmpty()) return 0;
            int today = s.GetInt("day", 1);
            int total = 0;
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t && t.GetInt("joined", today) < today)
                    total += t.GetInt("daily_fee", 0);
            return total;
        }

        public static int FreeSlots(Dictionary<string, object> s)
        {
            return Available(s) ? CloudDatacenter.VpsFreeSlots(s) : 0;
        }

        public static List<object> Offers(Dictionary<string, object> s)
        {
            var outList = new List<object>();
            if (!Available(s)) return outList;
            var book = Read(s);
            var declined = new HashSet<string>(book.GetList("declined").Select(x => x?.ToString() ?? ""));
            int today = s.GetInt("day", 1);
            int free = FreeSlots(s);
            var cloud = CloudDatacenter.Snapshot(s);
            bool hasRack = cloud.GetInt("racks", 0) > 0;
            for (int slot = 0; slot < 3; slot++)
            {
                var q = Quote(today, slot);
                string qid = q.GetString("id", "");
                if (declined.Contains(qid) || HasTenant(book, qid)) continue;
                string why = "";
                if (!hasRack) why = "no_rack";
                else if (free < q.GetInt("slots", 0)) why = "capacity";
                q["eligible"] = why == "";
                q["reason"] = why;
                outList.Add(q);
            }
            return outList;
        }

        public static List<object> Tenants(Dictionary<string, object> s)
        {
            return Read(s).GetList("tenants").Select(x => x is Dictionary<string, object> d ? (object)d.Duplicate(true) : x).ToList();
        }

        public static Dictionary<string, object> Accept(Dictionary<string, object> s, string offerId)
        {
            if (!Available(s)) return Answer(false, "phase");
            var q = ById(offerId);
            int day = s.GetInt("day", 1);
            if (q.IsEmpty() || q.GetInt("day", 0) != day) return Answer(false, "missing");
            var existing = Read(s);
            bool declined = existing.GetList("declined").Any(x => x?.ToString() == offerId);
            if (HasTenant(existing, offerId) || declined) return Answer(false, "used");
            if (existing.GetList("tenants").Count >= MaxTenants) return Answer(false, "limit");
            var cloud = CloudDatacenter.Snapshot(s);
            if (cloud.GetInt("racks", 0) <= 0) return Answer(false, "no_rack");
            if (FreeSlots(s) < q.GetInt("slots", 0)) return Answer(false, "capacity");
            var book = Ensure(s);
            var row = new Dictionary<string, object>
            {
                ["id"] = q.GetString("id", ""),
                ["tier"] = q.GetString("tier", ""),
                ["name"] = q.GetString("name", ""),
                ["slots"] = q.GetInt("slots", 0),
                ["heat"] = q.GetInt("heat", 0),
                ["daily_fee"] = q.GetInt("daily_fee", 0),
                ["joined"] = day,
            };
            book.GetList("tenants").Add(row);
            return Answer(true, "", row.Duplicate(true));
        }

        public static Dictionary<string, object> Decline(Dictionary<string, object> s, string offerId)
        {
            if (!Available(s)) return Answer(false, "phase");
            var q = ById(offerId);
            if (q.IsEmpty() || q.GetInt("day", 0) != s.GetInt("day", 1)) return Answer(false, "missing");
            var existing = Read(s);
            bool declined = existing.GetList("declined").Any(x => x?.ToString() == offerId);
            if (HasTenant(existing, offerId) || declined) return Answer(false, "used");
            var book = Ensure(s);
            var declList = book.GetList("declined");
            if (declList.Count >= MaxDeclined) declList.RemoveAt(0);
            declList.Add(offerId);
            return Answer(true);
        }

        public static Dictionary<string, object> Release(Dictionary<string, object> s, string tenantId)
        {
            if (!Available(s)) return Answer(false, "phase");
            var book = Read(s);
            if (book.IsEmpty()) return Answer(false, "missing");
            var list = book.GetList("tenants");
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is Dictionary<string, object> t && t.GetString("id", "") == tenantId)
                {
                    var removed = t.Duplicate(true);
                    list.RemoveAt(i);
                    return Answer(true, "", removed);
                }
            }
            return Answer(false, "missing");
        }

        public static int CloseDay(Dictionary<string, object> s)
        {
            var book = Read(s);
            if (book.IsEmpty() || !s.GetBool("product", false) || s.GetInt("phase", 0) != 8) return 0;
            int today = s.GetInt("day", 1);
            if (book.GetInt("closed_day", 0) >= today) return 0;
            book["closed_day"] = today;
            int total = 0;
            foreach (var obj in book.GetList("tenants"))
                if (obj is Dictionary<string, object> t && t.GetInt("joined", today) < today)
                    total += t.GetInt("daily_fee", 0);
            book["last_gross"] = total;
            if (total > 0)
            {
                s["cash"] = s.GetInt("cash", 0) + total;
                SimRecordCash(s, "vps_income", total);
            }
            return total;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var book = Read(s);
            var cloud = CloudDatacenter.Snapshot(s);
            int racks = cloud.GetInt("racks", 0);
            return new Dictionary<string, object>
            {
                ["available"] = Available(s),
                ["has_rack"] = racks > 0,
                ["racks"] = racks,
                ["temperature"] = cloud.GetDouble("temperature", 22.0),
                ["zone"] = cloud.GetString("zone", "cool"),
                ["nominal_capacity"] = cloud.GetInt("nominal_capacity", 0),
                ["local_capacity"] = cloud.GetInt("local_capacity", 0),
                ["used_slots"] = LoadUnits(s),
                ["heat_units"] = HeatUnits(s),
                ["free_slots"] = FreeSlots(s),
                ["daily_revenue"] = DailyRevenue(s),
                ["billable_today"] = BillableRevenue(s),
                ["last_gross"] = book.GetInt("last_gross", 0),
                ["offers"] = Offers(s),
                ["tenants"] = Tenants(s),
            };
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> raw || raw.IsEmpty() || raw.Count != 5) return false;
            foreach (var k in new[] { "schema", "closed_day", "last_gross", "tenants", "declined" })
                if (!raw.ContainsKey(k)) return false;
            if (raw.GetInt("schema", -1) != 1) return false;
            int today = state.GetInt("day", 1000000);
            if (!Whole(raw["closed_day"], 0, today) || !Whole(raw["last_gross"], 0, 1000000000)) return false;
            if (raw["tenants"] is not List<object> list || list.Count > MaxTenants) return false;
            if (raw["declined"] is not List<object> decl || decl.Count > MaxDeclined) return false;

            var seenDecl = new HashSet<string>();
            foreach (var didObj in decl)
            {
                if (didObj is not string did || !seenDecl.Add(did)) return false;
                var dq = ById(did);
                if (dq.IsEmpty() || dq.GetInt("day", 0) > today) return false;
            }
            var seenTenants = new HashSet<string>();
            foreach (var itemObj in list)
            {
                if (itemObj is not Dictionary<string, object> item || item.Count != 7) return false;
                if (item.GetValueOrDefault("id") is not string id || !seenTenants.Add(id) || seenDecl.Contains(id)) return false;
                var q = ById(id);
                if (q.IsEmpty() || q.GetInt("day", 0) > today) return false;
                int qDay = q.GetInt("day");
                if (!Whole(item.GetValueOrDefault("joined"), 1, today) || item.GetInt("joined") != qDay) return false;
                if (item.GetString("tier", "") != q.GetString("tier", "") || item.GetString("name", "") != q.GetString("name", "")) return false;
                if (!Whole(item.GetValueOrDefault("slots"), 1, 10) || item.GetInt("slots") != q.GetInt("slots")) return false;
                if (!Whole(item.GetValueOrDefault("heat"), 0, 20) || item.GetInt("heat") != q.GetInt("heat")) return false;
                if (!Whole(item.GetValueOrDefault("daily_fee"), 1, 10000) || item.GetInt("daily_fee") != q.GetInt("daily_fee")) return false;
            }
            return true;
        }
    }
}
