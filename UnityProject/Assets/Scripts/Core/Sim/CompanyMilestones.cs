using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class CompanyMilestones
    {
        public const string Source = "Data/milestones_catalog.json";
        public static readonly List<string> Routes = new List<string> { "shop", "jobs", "team", "subscribers", "managed", "infrastructure", "finance", "goals" };
        public static readonly List<string> Metrics = new List<string>
        {
            "station", "invoice", "staff", "product", "subscribers", "saas_paid", "version",
            "specialists", "market", "sla", "db", "backup", "healthy", "failover",
            "shield_or_network", "trust", "clean_close",
        };

        // Hooks for unmigrated resilience_ops.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, int, bool> ResilienceFailoverActive = (_, _) => false;
        public static Func<Dictionary<string, object>, int, bool> ResilienceShieldActive = (_, _) => false;
        public static Func<Dictionary<string, object>, bool> ResilienceNetworkActive = _ => false;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, int> SimWageBalance = _ => 0;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> SimLastSubscriptionReceipt = _ => new Dictionary<string, object>();

        private static readonly object _catalogLock = new object();
        private static List<Dictionary<string, object>> _levels = new List<Dictionary<string, object>>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && d == Math.Floor(d) && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && f == MathF.Floor(f) && f >= lo && f <= hi;
            return false;
        }

        private static bool Strings(Dictionary<string, object> row, string[] keys)
        {
            foreach (var k in keys)
            {
                if (!row.TryGetValue(k, out var val) || val is not string s || string.IsNullOrWhiteSpace(s))
                    return false;
            }
            return true;
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || !Whole(raw.GetValueOrDefault("schema"), 1, 1))
                return false;
            if (!raw.TryGetValue("levels", out var lvObj) || lvObj is not List<object> levels || levels.Count == 0)
                return false;

            var seen = new HashSet<string>();
            for (int index = 0; index < levels.Count; index++)
            {
                if (levels[index] is not Dictionary<string, object> row) return false;
                if (!Strings(row, new[] { "id", "title_tr", "title_en", "summary_tr", "summary_en", "route" })) return false;
                string rid = row.GetString("id", "");
                string route = row.GetString("route", "");
                if (!seen.Add(rid) || !Routes.Contains(route)) return false;
                if (!Whole(row.GetValueOrDefault("tier"), index + 1, index + 1) || !Whole(row.GetValueOrDefault("order"), index + 1, index + 1)) return false;
                if (!row.TryGetValue("requirements", out var reqObj) || reqObj is not List<object> reqs || reqs.Count == 0) return false;

                var metrics = new HashSet<string>();
                foreach (var rObj in reqs)
                {
                    if (rObj is not Dictionary<string, object> r) return false;
                    if (!Strings(r, new[] { "id", "label_tr", "label_en", "route" })) return false;
                    string mid = r.GetString("id", "");
                    string rRoute = r.GetString("route", "");
                    if (!Metrics.Contains(mid) || !metrics.Add(mid) || !Routes.Contains(rRoute)) return false;
                    if (!Whole(r.GetValueOrDefault("target"), 1, 1000000)) return false;
                }
            }
            return true;
        }

        private static List<Dictionary<string, object>> Catalog()
        {
            lock (_catalogLock)
            {
                if (_levels.Count == 0 && JsonHelper.DataFileExists(Source))
                {
                    var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                    if (!ValidCatalog(raw))
                    {
                        return new List<Dictionary<string, object>>();
                    }
                    var loaded = new List<Dictionary<string, object>>();
                    foreach (var obj in raw.GetList("levels"))
                        if (obj is Dictionary<string, object> d) loaded.Add(d);
                    _levels = loaded;
                }
                return _levels;
            }
        }

        public static int CivilDay(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            var posted = office.ContainsKey("calendar") && office["calendar"] is Dictionary<string, object> cal
                ? cal
                : s.GetDict("calendar_archive");
            return Math.Max(1, posted.GetInt("last_day", office.GetInt("day", s.GetInt("day", 1))));
        }

        private static Dictionary<string, object> Facts(Dictionary<string, object> s, bool serviceClose = false)
        {
            int people = 0;
            foreach (var p in SimEmployees(s))
                if (p != null && p.Count > 0) people += 1;

            var subs = s.GetDict("subscribers");
            var active = subs.GetList("active");
            var db = subs.GetDict("managed");
            var customers = db.GetList("customers");
            var slaMap = db.GetDict("sla");
            int sla = 0;
            foreach (var obj in active.Concat(customers))
                if (obj is Dictionary<string, object> r && slaMap.GetBool(r.GetString("id", ""), false)) sla += 1;

            var last = db.GetDict("last");
            bool slaBilled = false;
            foreach (var obj in last.GetList("entries"))
                if (obj is Dictionary<string, object> r && r.GetBool("sla", false) && r.GetInt("gross", 0) > 0) slaBilled = true;

            int closedDay = last.GetInt("day", 0);
            int day = s.GetInt("day", 1);
            bool settled = last.GetBool("settled", false) && closedDay > 0 && closedDay == subs.GetInt("closed_day", 0);
            var office = s.GetDict("office");
            bool safeClose = settled && slaBilled && last.GetList("breaches").IsEmpty()
                && (closedDay == day || closedDay == day - 1)
                && (!office.ContainsKey("night") || last.GetBool("night_done", false));

            bool certified = serviceClose || s.GetDict("milestones").Count == Catalog().Count;
            safeClose = safeClose && certified
                && ResilienceFailoverActive(s, closedDay)
                && (ResilienceShieldActive(s, closedDay) || ResilienceNetworkActive(s));

            int coveredDay = serviceClose ? closedDay : day;
            int debt = SimWageBalance(s) + CalendarLedger.Summary(s).GetInt("debt", 0) + db.GetInt("credit_due", 0);
            var hist = office.GetDict("history");
            bool product = s.GetBool("product", false);
            int n = !subs.IsEmpty() ? active.Count : (product ? s.GetInt("load", 0) : 0);
            bool paidSaas = s.GetInt("sales", 0) > 0 || SimLastSubscriptionReceipt(s).GetInt("amount", 0) > 0;
            bool rackDb = customers.Count > 0 || s.GetBool("managed_db", false);
            int backup = s.GetInt("backup", 0);

            return new Dictionary<string, object>
            {
                ["station"] = FounderGuide.ReachableDesks(s.GetDict("studio")).Count > 0 ? 1 : 0,
                ["invoice"] = (s.GetInt("invoice", 0) > 0 || (hist.GetInt("clients", 0) > 0 && hist.GetInt("revenue", 0) > 0)) ? 1 : 0,
                ["staff"] = people,
                ["product"] = product ? 1 : 0,
                ["subscribers"] = n,
                ["saas_paid"] = paidSaas ? 1 : 0,
                ["version"] = product ? s.GetInt("feature", 0) : 0,
                ["specialists"] = people,
                ["market"] = n,
                ["db_backup"] = rackDb && backup > 0,
                ["sla"] = sla,
                ["db"] = rackDb ? 1 : 0,
                ["backup"] = backup,
                ["healthy"] = (s.GetInt("cash", 0) > 0 && debt == 0) ? 1 : 0,
                ["failover"] = (coveredDay > 0 && ResilienceFailoverActive(s, coveredDay)) ? 1 : 0,
                ["shield_or_network"] = ((coveredDay > 0 && ResilienceShieldActive(s, coveredDay)) || ResilienceNetworkActive(s)) ? 1 : 0,
                ["trust"] = s.GetInt("trust", 0),
                ["clean_close"] = safeClose ? 1 : 0,
            };
        }

        private static bool Met(Dictionary<string, object> f, Dictionary<string, object> r)
        {
            string id = r.GetString("id", "");
            return f.GetInt(id, 0) >= r.GetInt("target", 1) || (id == "market" && f.GetBool("db_backup", false));
        }

        public static List<string> Advance(Dictionary<string, object> s, bool allowClean = false)
        {
            var newIds = new List<string>();
            var catalog = Catalog();
            if (!s.TryGetValue("milestones", out var mObj) || mObj is not Dictionary<string, object> milestones)
            {
                milestones = new Dictionary<string, object>();
                s["milestones"] = milestones;
            }
            if (milestones.Count >= catalog.Count) return newIds;
            var facts = Facts(s, allowClean);
            if (!allowClean) facts["clean_close"] = 0;

            for (int index = milestones.Count; index < catalog.Count; index++)
            {
                var level = catalog[index];
                foreach (var rObj in level.GetList("requirements"))
                {
                    if (rObj is Dictionary<string, object> r && !Met(facts, r))
                        return newIds;
                }
                string lid = level.GetString("id", "");
                milestones[lid] = CivilDay(s);
                newIds.Add(lid);
            }
            return newIds;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s, string lang = "tr")
        {
            bool en = lang == "en";
            string suffix = en ? "_en" : "_tr";
            var f = Facts(s);
            var levels = new List<object>();
            var next = new Dictionary<string, object>();
            int tier = 0;
            string title = en ? "Unranked" : "Henüz rütbe yok";
            var milestones = s.GetDict("milestones");

            foreach (var level in Catalog())
            {
                var reqs = new List<object>();
                var missing = new List<string>();
                double sum = 0.0;
                string route = level.GetString("route", "");
                foreach (var rObj in level.GetList("requirements"))
                {
                    if (rObj is not Dictionary<string, object> r) continue;
                    string rid = r.GetString("id", "");
                    int count = f.GetInt(rid, 0);
                    int target = r.GetInt("target", 1);
                    bool met = Met(f, r);
                    string label = r.GetString("label" + suffix, "");
                    string text = $"{label}: {count}/{target}";
                    if (rid == "market")
                    {
                        bool dbb = f.GetBool("db_backup", false);
                        text = en
                            ? $"Subscribers {count}/{target} or backed-up DB: {(dbb ? "On" : "Off")}"
                            : $"Abone {count}/{target} veya yedekli DB: {(dbb ? "Açık" : "Kapalı")}";
                    }
                    reqs.Add(new Dictionary<string, object>
                    {
                        ["id"] = rid,
                        ["label"] = label,
                        ["text"] = text,
                        ["current"] = count,
                        ["target"] = target,
                        ["met"] = met,
                        ["route"] = r.GetString("route", ""),
                    });
                    sum += met ? 1.0 : Math.Clamp((double)count / target, 0.0, 1.0);
                    if (!met)
                    {
                        if (missing.Count == 0) route = r.GetString("route", "");
                        missing.Add(text);
                    }
                }
                string lid = level.GetString("id", "");
                int day = milestones.GetInt(lid, 0);
                var row = new Dictionary<string, object>
                {
                    ["id"] = lid,
                    ["tier"] = level.GetInt("tier", 0),
                    ["title"] = level.GetString("title" + suffix, ""),
                    ["summary"] = level.GetString("summary" + suffix, ""),
                    ["route"] = route,
                    ["earned"] = day > 0,
                    ["day"] = day,
                    ["progress"] = day > 0 ? 1.0 : (reqs.Count > 0 ? sum / reqs.Count : 0.0),
                    ["requirements"] = reqs,
                    ["remaining"] = string.Join(" · ", missing),
                };
                levels.Add(row);
                if (day > 0)
                {
                    tier = row.GetInt("tier", 0);
                    title = row.GetString("title", title);
                }
                else if (next.IsEmpty())
                {
                    next = row;
                }
            }

            return new Dictionary<string, object>
            {
                ["tier"] = tier,
                ["title"] = title,
                ["next"] = next,
                ["levels"] = levels,
                ["complete"] = levels.Count > 0 && next.IsEmpty(),
            };
        }

        public static bool ValidSave(object historyObj, Dictionary<string, object> state)
        {
            if (historyObj is not Dictionary<string, object> history) return false;
            var rows = Catalog();
            if (rows.Count == 0 || history.Count > rows.Count) return false;
            if (state.TryGetValue("office", out var offObj) && offObj is not Dictionary<string, object>) return false;
            if (state.TryGetValue("calendar", out var calObj) && calObj is not Dictionary<string, object>) return false;

            var office = state.GetDict("office");
            var calendar = state.GetDict("calendar");
            object serviceDay = state.GetValueOrDefault("day", 1);
            object localDay = office.GetValueOrDefault("day", serviceDay);
            object archivedDay = calendar.GetValueOrDefault("last_day", 0);
            if (!Whole(serviceDay, 1, 1000000) || !Whole(localDay, 1, 1000000) || !Whole(archivedDay, 0, 1000000)) return false;
            if (office.TryGetValue("calendar", out var pObj) && pObj is not Dictionary<string, object>) return false;
            var posted = office.GetDict("calendar");
            object postedDay = posted.GetValueOrDefault("last_day", 0);
            if (!Whole(postedDay, 0, 1000000)) return false;

            int upper = Math.Max(Convert.ToInt32(localDay), Math.Max(Convert.ToInt32(postedDay), Convert.ToInt32(archivedDay)));
            int previous = 1;
            for (int index = 0; index < history.Count; index++)
            {
                var row = rows[index];
                string rid = row.GetString("id", "");
                if (!history.TryGetValue(rid, out var val) || !Whole(val, previous, upper)) return false;
                previous = Convert.ToInt32(val);
            }

            if (history.Count >= 2 && (!state.GetBool("product", false) || !Whole(state.GetValueOrDefault("sales"), 1, 1000000000))) return false;
            if (history.Count >= 3 && !Whole(state.GetValueOrDefault("feature"), 3, 6)) return false;
            if (history.Count >= 4 && !Whole(state.GetValueOrDefault("feature"), 6, 6)) return false;
            return true;
        }
    }
}
