using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;
using CloudDatacenter = SaaSGame.Core.Sim.CloudDatacenter;

namespace SaaSGame.Core.Sim
{
    public class ManagedServices
    {
        public const int DbFee = 150;
        public const int License = 35;
        public static readonly List<string> Names = new List<string> { "Meridyen Lojistik", "Kıyı Analitik", "Atlas Arşiv", "Kuzey Veri", "Vadi Teknoloji" };
        public static int MatureDayBonusPerSubscriber = 15;

        // Hooks for unmigrated resilience_ops.gd, modular_racks.gd, prepaid_contracts.gd, and sim methods
        public static Func<Dictionary<string, object>, int, int, int> ResilienceRegionSlaQueue = (_, _, q) => q;
        public static Func<Dictionary<string, object>, int, bool> ResilienceRegionFault = (_, _) => false;
        public static Func<Dictionary<string, object>, int, bool> ResilienceFailoverActive = (_, _) => false;
        public static Func<Dictionary<string, object>, string, Dictionary<string, object>> ModularRacksServiceHealth = (_, _) => new Dictionary<string, object>();
        public static Action<Dictionary<string, object>, string, int> PrepaidOnSlaBreach = (_, _, _) => { };
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> Blank() => new Dictionary<string, object>
        {
            ["schema"] = 1,
            ["mode"] = "team",
            ["customers"] = new List<object>(),
            ["sla"] = new Dictionary<string, object>(),
            ["decision_day"] = 0,
            ["mode_day"] = 0,
            ["pressure_day"] = 0,
            ["pressure"] = 0,
            ["credit_due"] = 0,
            ["last"] = new Dictionary<string, object>(),
        };

        private static Dictionary<string, object> Book(Dictionary<string, object> s) => s.GetDict("subscribers").GetDict("managed");

        private static Dictionary<string, object> Edit(Dictionary<string, object> s)
        {
            if (!s.ContainsKey("subscribers") || s["subscribers"] is not Dictionary<string, object> subs)
            {
                subs = new Dictionary<string, object>();
                s["subscribers"] = subs;
            }
            if (!subs.ContainsKey("managed") || subs["managed"] is not Dictionary<string, object> m)
            {
                m = Blank();
                subs["managed"] = m;
            }
            return m;
        }

        private static bool Available(Dictionary<string, object> s)
        {
            return s.GetBool("product", false) && s.GetInt("phase", 0) == 8 && (s.GetInt("feature", 0) >= 3 || s.GetInt("backup", 0) >= 1);
        }

        private static bool IsDay(Dictionary<string, object> s)
        {
            return s.GetBool("product", false)
                && s.GetInt("phase", 0) == 8
                && !s.GetDict("office").ContainsKey("night")
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);
        }

        private static bool Dawn(Dictionary<string, object> s)
        {
            if (!IsDay(s)) return false;
            var office = s.GetDict("office");
            return office.IsEmpty() ? s.GetInt("time", 8) == 8 : office.GetDouble("minute", 540.0) <= 570.00001;
        }

        private static int Cap(Dictionary<string, object> s) => CloudDatacenter.DbCapacity(s);

        public static int BookingQuote(Dictionary<string, object> row, int trust, int feature, string policy, int matureBonus)
        {
            int b = row.GetInt("daily_fee", 0);
            if (trust < 75) b = (int)Math.Round(b * 55.0 / 115.0);
            if (feature >= 6) b += matureBonus;
            int percent = policy == "accessible" ? 85 : (policy == "premium" ? 120 : 100);
            return (int)Math.Round(b * percent / 100.0);
        }

        private static int Fee(Dictionary<string, object> row, Dictionary<string, object> s, bool forecast)
        {
            int trust = s.GetInt("trust", 0);
            if (forecast) trust = Math.Max(0, trust - Math.Min(s.GetInt("queue", 0), 12));
            int matureBonus = s.GetInt("MATURE_DAY_BONUS_PER_SUBSCRIBER", MatureDayBonusPerSubscriber);
            return BookingQuote(row, trust, s.GetInt("feature", 0), s.GetDict("subscribers").GetString("policy", "balanced"), matureBonus);
        }

        private static Dictionary<string, object> Info(Dictionary<string, object> s, Dictionary<string, object> b, Dictionary<string, object> r, bool db, bool lead = false, bool forecast = true)
        {
            string rid = r.GetString("id", "");
            int fee = db ? DbFee : Fee(r, s, forecast);
            int premium = (int)Math.Round(fee * 1.25);
            bool sla = b.GetDict("sla").GetBool(rid, false) || (lead && db && rid.StartsWith("marketing-"));
            bool licensed = b.GetString("mode", "team") == "licensed";
            var last = b.GetDict("last");
            var night = s.GetDict("office").GetDict("night");
            string nightStatus = night.GetString("status", "running");
            bool observedFault = night.GetBool("fault", false) && (nightStatus == "waiting" || nightStatus == "ack");

            bool modularRisk = false;
            var modRacks = s.GetDict("modular_racks");
            bool useModular = !modRacks.IsEmpty();
            var svcHealth = new Dictionary<string, object>();
            if (useModular)
            {
                svcHealth = ModularRacksServiceHealth(s, db ? "managed_db" : "booking");
                modularRisk = svcHealth.GetBool("assigned", false) && !svcHealth.GetBool("healthy", false);
            }
            bool cloudRisk = (useModular && svcHealth.GetBool("assigned", false)) ? modularRisk : CloudDatacenter.ServiceRisk(s);
            int day = s.GetInt("day", 1);
            bool risk = cloudRisk
                || ResilienceRegionSlaQueue(s, day, s.GetInt("queue", 0)) >= 6
                || (ResilienceRegionFault(s, day) && !ResilienceFailoverActive(s, day));

            if (!night.IsEmpty())
            {
                risk = false;
                int policy = MathHelpers.Clampi(night.GetInt("policy", 1), 0, 2);
                int[] qMult = { 9, 2, 1 };
                int incidentQueue = 2 * qMult[policy];
                bool diverted = ResilienceFailoverActive(s, last.GetInt("day", 0));
                if (observedFault && (last.GetInt("backup", 1) == 0 || last.GetInt("queue_at_close", 0) >= 6 || (!diverted && (policy == 0 || last.GetInt("queue_at_close", 0) + incidentQueue >= 6))))
                {
                    foreach (var eObj in last.GetList("entries"))
                    {
                        if (eObj is Dictionary<string, object> e && e.GetString("id", "") == rid && e.GetBool("sla", false))
                            risk = true;
                    }
                }
            }

            int lastBreachDay = 0;
            foreach (var br in last.GetList("breaches"))
                if (br?.ToString() == rid) { lastBreachDay = last.GetInt("day", 0); break; }

            return new Dictionary<string, object>
            {
                ["id"] = rid,
                ["name"] = r.GetString("name", ""),
                ["kind"] = db ? "db" : "booking",
                ["sla"] = sla,
                ["risk"] = risk,
                ["last_breach_day"] = lastBreachDay,
                ["base"] = fee,
                ["gross"] = sla ? premium : fee,
                ["premium_gross"] = premium,
                ["license"] = (db && licensed) ? CloudDatacenter.LicenseRate(s, License, rid) : 0,
                ["pressure"] = db ? (licensed ? 1 : 2) : r.GetInt("support_load", 0),
                ["credit"] = (int)Math.Round(premium * 0.40),
                ["satisfaction"] = r.GetInt("satisfaction", 70),
                ["can_accept"] = lead && IsDay(s) && b.GetList("customers").Count < Cap(s),
                ["can_change_sla"] = !lead && IsDay(s) && (Dawn(s) || r.GetInt("joined_day", 0) == day),
            };
        }

        private static Dictionary<string, object> EligibleLead(Dictionary<string, object> s, Dictionary<string, object> b)
        {
            int d = s.GetInt("day", 1);
            if (!Available(s) || !IsDay(s) || d < 2 || b.GetInt("decision_day", 0) == d || (d >= 5 && !s.GetDict("subscribers").GetBool("free_continue", false)))
                return new Dictionary<string, object>();
            var names = new HashSet<string>();
            foreach (var obj in b.GetList("customers"))
                if (obj is Dictionary<string, object> r) names.Add(r.GetString("name", ""));
            var source = s.GetDict("subscribers").GetList("active");
            string name = "";
            if (d % 2 == 0)
            {
                foreach (var obj in source)
                {
                    if (obj is Dictionary<string, object> r)
                    {
                        string rn = r.GetString("name", "");
                        if (!names.Contains(rn)) { name = rn; break; }
                    }
                }
            }
            if (string.IsNullOrEmpty(name))
            {
                name = Names[MathHelpers.PosMod(d, Names.Count)];
                if (names.Contains(name)) name += " " + d;
            }
            return new Dictionary<string, object>
            {
                ["id"] = $"db-{d}",
                ["name"] = name,
                ["joined_day"] = d,
                ["satisfaction"] = 70,
            };
        }

        private static List<Dictionary<string, object>> Leads(Dictionary<string, object> s, Dictionary<string, object> b)
        {
            var ordinary = EligibleLead(s, b);
            var outList = ordinary.IsEmpty() ? new List<Dictionary<string, object>>() : new List<Dictionary<string, object>> { ordinary };
            int day = s.GetInt("day", 1);
            foreach (var m in MarketingSales.Offered(s, "db"))
            {
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = m.GetString("id", ""),
                    ["name"] = m.GetString("name", ""),
                    ["joined_day"] = day,
                    ["satisfaction"] = m.GetInt("satisfaction", 70),
                });
            }
            return outList;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var b = Book(s);
            var customers = new List<object>();
            foreach (var obj in s.GetDict("subscribers").GetList("active"))
            {
                if (obj is Dictionary<string, object> r)
                {
                    string plan = r.GetString("plan", "");
                    if (plan == "business" || plan == "pro") customers.Add(Info(s, b, r, false));
                }
            }
            foreach (var obj in b.GetList("customers"))
                if (obj is Dictionary<string, object> r) customers.Add(Info(s, b, r, true));
            var proposals = new List<object>();
            foreach (var lead in Leads(s, b))
                proposals.Add(Info(s, b, lead, true, true));

            int day = s.GetInt("day", 1);
            return new Dictionary<string, object>
            {
                ["available"] = Available(s),
                ["mode"] = b.GetString("mode", "team"),
                ["can_change_mode"] = Available(s) && Dawn(s) && b.GetInt("mode_day", 0) != day,
                ["leads"] = proposals,
                ["customers"] = customers,
                ["capacity"] = Cap(s),
                ["used"] = b.GetList("customers").Count,
                ["last"] = b.GetDict("last").Duplicate(true),
                ["credit_due"] = b.GetInt("credit_due", 0),
            };
        }

        public static bool SetMode(Dictionary<string, object> s, string mode)
        {
            int day = s.GetInt("day", 1);
            var cur = Book(s);
            if ((mode != "team" && mode != "licensed") || !Available(s) || !Dawn(s) || cur.GetInt("mode_day", 0) == day || cur.GetString("mode", "team") == mode)
                return false;
            var b = Edit(s);
            b["mode"] = mode;
            b["mode_day"] = day;
            if (b.GetInt("pressure_day", 0) == day)
            {
                int n = Pressure(s, b);
                s["queue"] = Math.Max(0, s.GetInt("queue", 0) + n - b.GetInt("pressure", 0));
                b["pressure"] = n;
            }
            return true;
        }

        public static bool Accept(Dictionary<string, object> s, string id)
        {
            if (Book(s).GetList("customers").Count >= Cap(s)) return false;
            foreach (var r in Leads(s, Book(s)))
            {
                if (r.GetString("id", "") != id) continue;
                var b = Edit(s);
                if (id.StartsWith("marketing-"))
                {
                    if (!MarketingSales.Consume(s, id, "accepted")) return false;
                    b.GetDict("sla")[id] = true;
                }
                else
                {
                    b["decision_day"] = s.GetInt("day", 1);
                }
                b.GetList("customers").Add(r);
                CloudDatacenter.Admit(s, "db", id);
                return true;
            }
            return false;
        }

        public static bool Decline(Dictionary<string, object> s, string id)
        {
            foreach (var r in Leads(s, Book(s)))
            {
                if (r.GetString("id", "") != id) continue;
                if (id.StartsWith("marketing-")) return MarketingSales.Consume(s, id, "declined");
                Edit(s)["decision_day"] = s.GetInt("day", 1);
                return true;
            }
            return false;
        }

        public static bool SetSla(Dictionary<string, object> s, string id, bool on)
        {
            foreach (var obj in Snapshot(s).GetList("customers"))
            {
                if (obj is Dictionary<string, object> row && row.GetString("id", "") == id && row.GetBool("can_change_sla", false) && row.GetBool("sla", false) != on)
                {
                    var b = Edit(s);
                    var sla = b.GetDict("sla");
                    if (on) sla[id] = true;
                    else sla.Remove(id);
                    return true;
                }
            }
            return false;
        }

        private static int Pressure(Dictionary<string, object> s, Dictionary<string, object> b)
        {
            int count = 0;
            int day = s.GetInt("day", 1);
            foreach (var obj in b.GetList("customers"))
                if (obj is Dictionary<string, object> r && r.GetInt("joined_day", 0) < day) count += 1;
            return count * (b.GetString("mode", "team") == "licensed" ? 1 : 2);
        }

        public static void StartDay(Dictionary<string, object> s)
        {
            var b = Book(s);
            int day = s.GetInt("day", 1);
            if (b.IsEmpty() || s.GetInt("phase", 0) != 8 || b.GetInt("pressure_day", 0) == day) return;
            b["pressure_day"] = day;
            int p = Pressure(s, b);
            b["pressure"] = p;
            s["queue"] = s.GetInt("queue", 0) + p;
        }

        private static bool Systems(Dictionary<string, object> s)
        {
            int d = s.GetInt("day", 1);
            if (CalendarLedger.IsWeekend(d) && !CalendarLedger.Approved(s, d, "weekend")) return false;
            var studio = s.GetDict("studio");
            foreach (var p in SimEmployees(s))
            {
                if (p.GetString("role", "") != "systems") continue;
                string pid = p.GetString("id", "");
                if (HybridDesk.ScheduledPerson(studio, pid) && HybridDesk.StationFor(studio, pid, d, 600.0) == "" && HybridDesk.StationFor(studio, pid, d, 900.0) == "")
                    continue;
                return true;
            }
            return false;
        }

        public static void PrepareClose(Dictionary<string, object> s)
        {
            var b = Book(s);
            int day = s.GetInt("day", 1);
            if (b.IsEmpty() || b.GetDict("last").GetInt("day", 0) >= day) return;
            var entries = new List<object>();
            foreach (var obj in b.GetList("customers"))
                if (obj is Dictionary<string, object> r && r.GetInt("joined_day", 0) < day)
                    entries.Add(Info(s, b, r, true, false, false));
            var sla = b.GetDict("sla");
            foreach (var obj in s.GetDict("subscribers").GetList("active"))
                if (obj is Dictionary<string, object> r && sla.GetBool(r.GetString("id", ""), false) && r.GetInt("joined_day", 0) < day)
                    entries.Add(Info(s, b, r, false, false, false));

            b["last"] = new Dictionary<string, object>
            {
                ["day"] = day,
                ["queue_at_close"] = ResilienceRegionSlaQueue(s, day, s.GetInt("queue", 0)),
                ["mode"] = b.GetString("mode", "team"),
                ["backup"] = s.GetInt("backup", 0),
                ["systems"] = Systems(s),
                ["settled"] = false,
                ["night_done"] = false,
                ["entries"] = entries,
                ["breaches"] = new List<object>(),
                ["managed_db"] = 0,
                ["license_cost"] = 0,
                ["booking_premium"] = 0,
                ["sla_credit"] = 0,
            };
        }

        private static void Post(Dictionary<string, object> s, string key, int n, bool income)
        {
            if (n <= 0) return;
            s["cash"] = s.GetInt("cash", 0) + (income ? n : -n);
            SimRecordCash(s, key, n);
        }

        public static void CollectDue(Dictionary<string, object> s)
        {
            var b = Book(s);
            if (b.IsEmpty()) return;
            int due = b.GetInt("credit_due", 0);
            int n = Math.Min(s.GetInt("cash", 0), due);
            Post(s, "sla_credit", n, false);
            b["credit_due"] = due - n;
        }

        private static void Breach(Dictionary<string, object> s, Dictionary<string, object> b, Dictionary<string, object> e)
        {
            var last = b.GetDict("last");
            string eid = e.GetString("id", "");
            if (!e.GetBool("sla", false)) return;
            var breaches = last.GetList("breaches");
            foreach (var br in breaches)
                if (br?.ToString() == eid) return;
            breaches.Add(eid);
            int amount = e.GetInt("credit", 0);
            b["credit_due"] = b.GetInt("credit_due", 0) + amount;
            last["sla_credit"] = last.GetInt("sla_credit", 0) + amount;
            s["trust"] = Math.Max(0, s.GetInt("trust", 0) - 3);
            string kind = e.GetString("kind", "");
            if (kind == "booking" && !s.GetDict("prepaid_contracts").IsEmpty())
                PrepaidOnSlaBreach(s, eid, last.GetInt("day", 0));

            IEnumerable<object> rows = kind == "db"
                ? b.GetList("customers")
                : s.GetDict("subscribers").GetList("active").Concat(s.GetDict("subscribers").GetList("churn"));
            foreach (var rObj in rows)
            {
                if (rObj is Dictionary<string, object> r && r.GetString("id", "") == eid)
                {
                    int sat = Math.Max(0, r.GetInt("satisfaction", 70) - 12);
                    r["satisfaction"] = sat;
                    if (kind == "booking" && sat < 45 && r.GetInt("risk_days", 0) == 0)
                    {
                        r["risk_days"] = 1;
                        r["reasons"] = new List<object> { "recovering" };
                        r["reason"] = "recovering";
                    }
                    break;
                }
            }
        }

        public static void CloseDay(Dictionary<string, object> s, int slaLoss = 0)
        {
            var b = Book(s);
            if (b.IsEmpty()) return;
            var last = b.GetDict("last");
            int day = s.GetInt("day", 1);
            if (last.IsEmpty() || last.GetInt("day", 0) != day || last.GetBool("settled", false)) return;
            last["settled"] = true;
            if (slaLoss > 0)
            {
                foreach (var cObj in b.GetList("customers"))
                    if (cObj is Dictionary<string, object> c && c.GetInt("joined_day", 0) < day)
                        c["satisfaction"] = Math.Max(0, c.GetInt("satisfaction", 70) - slaLoss);
            }
            foreach (var eObj in last.GetList("entries"))
            {
                if (eObj is not Dictionary<string, object> e) continue;
                if (e.GetString("kind", "") == "db")
                {
                    last["managed_db"] = last.GetInt("managed_db", 0) + e.GetInt("gross", 0);
                    last["license_cost"] = last.GetInt("license_cost", 0) + e.GetInt("license", 0);
                }
                else
                {
                    last["booking_premium"] = last.GetInt("booking_premium", 0) + e.GetInt("gross", 0) - e.GetInt("base", 0);
                }
            }
            Post(s, "managed_db", last.GetInt("managed_db", 0), true);
            Post(s, "subscriptions", last.GetInt("booking_premium", 0), true);
            Post(s, "license_cost", last.GetInt("license_cost", 0), false);

            bool queueOrRegion = last.GetInt("queue_at_close", 0) >= 6 || (ResilienceRegionFault(s, day) && !ResilienceFailoverActive(s, day));
            bool useModular = !s.GetDict("modular_racks").IsEmpty();
            bool globalCloudRisk = CloudDatacenter.ServiceRisk(s);
            foreach (var eObj in last.GetList("entries"))
            {
                if (eObj is not Dictionary<string, object> e) continue;
                bool svcRisk = globalCloudRisk;
                if (useModular)
                {
                    var sh = ModularRacksServiceHealth(s, e.GetString("kind", "") == "db" ? "managed_db" : "booking");
                    if (sh.GetBool("assigned", false)) svcRisk = !sh.GetBool("healthy", false);
                }
                if (svcRisk || queueOrRegion) Breach(s, b, e);
            }
            CollectDue(s);
        }

        public static void CloseNight(Dictionary<string, object> s, int serviceDay, bool fault, bool unattended, int overnightQueue = 0)
        {
            var b = Book(s);
            if (b.IsEmpty()) return;
            var last = b.GetDict("last");
            if (last.IsEmpty() || last.GetInt("day", 0) != serviceDay || !last.GetBool("settled", false) || last.GetBool("night_done", false)) return;
            last["night_done"] = true;
            bool diverted = fault && ResilienceFailoverActive(s, serviceDay);
            if (last.GetInt("queue_at_close", 0) + (diverted ? 0 : Math.Max(0, overnightQueue)) >= 6
                || (fault && (last.GetInt("backup", 0) == 0 || (unattended && !diverted))))
            {
                foreach (var eObj in last.GetList("entries"))
                    if (eObj is Dictionary<string, object> e) Breach(s, b, e);
            }
            CollectDue(s);
        }

        private static bool DbOn(Dictionary<string, object> last, int serviceDay)
        {
            if (last.GetInt("day", 0) != serviceDay) return false;
            foreach (var eObj in last.GetList("entries"))
                if (eObj is Dictionary<string, object> e && e.GetString("kind", "") == "db") return true;
            return false;
        }

        public static bool AdditionalFault(Dictionary<string, object> s, int serviceDay)
        {
            var last = Book(s).GetDict("last");
            return DbOn(last, serviceDay) && last.GetString("mode", "") == "team" && !last.GetBool("systems", false) && MathHelpers.PosMod(serviceDay, 3) == 0;
        }

        public static int LicensedRestoreHours(int baseHours) => Math.Max(1, baseHours - 1);

        public static int RestoreHours(Dictionary<string, object> s, int baseHours, int serviceDay = -1)
        {
            var last = Book(s).GetDict("last");
            if (serviceDay < 0) serviceDay = last.GetInt("day", 0);
            if (DbOn(last, serviceDay) && last.GetString("mode", "") == "licensed")
                return LicensedRestoreHours(baseHours);
            return baseHours;
        }

        private static bool Num(object v, int lo = 0, int hi = 1000000000)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && d >= lo && d <= hi && Math.Floor(d) == d;
            if (v is float f) return float.IsFinite(f) && f >= lo && f <= hi && MathF.Floor(f) == f;
            return false;
        }

        public static bool Valid(object bObj, Dictionary<string, object> subs, Dictionary<string, object> state)
        {
            if (bObj is not Dictionary<string, object> b || b.GetInt("schema", -1) != 1) return false;
            string mode = b.GetString("mode", "");
            if (mode != "team" && mode != "licensed") return false;
            int day = state.GetInt("day", 0);
            foreach (var key in new[] { "decision_day", "pressure_day", "mode_day" })
                if (!Num(b.GetValueOrDefault(key), 0, day)) return false;
            if (!Num(b.GetValueOrDefault("pressure")) || !Num(b.GetValueOrDefault("credit_due"))) return false;
            if (!b.TryGetValue("customers", out var cObj) || cObj is not List<object> customers) return false;
            if (!b.TryGetValue("sla", out var slaObj) || slaObj is not Dictionary<string, object> sla) return false;
            if (!b.TryGetValue("last", out var lastObj) || lastObj is not Dictionary<string, object> last) return false;

            var ids = new Dictionary<string, string>();
            foreach (var rObj in customers)
            {
                if (rObj is not Dictionary<string, object> r) return false;
                if (!Num(r.GetValueOrDefault("joined_day"), 2, day)) return false;
                int jDay = r.GetInt("joined_day");
                string rid = r.GetString("id", "");
                if (rid != $"db-{jDay}" && !MarketingSales.Matches(subs, r, "db")) return false;
                if (string.IsNullOrEmpty(r.GetString("name", "")) || !Num(r.GetValueOrDefault("satisfaction"), 0, 100) || ids.ContainsKey(rid)) return false;
                ids[rid] = "db";
            }

            int expectedPressure = 0;
            int pDay = b.GetInt("pressure_day");
            foreach (var rObj in customers)
                if (rObj is Dictionary<string, object> r && r.GetInt("joined_day") < pDay)
                    expectedPressure += mode == "licensed" ? 1 : 2;
            if (b.GetInt("pressure") != expectedPressure) return false;

            int closedDay = subs.GetInt("closed_day", 0);
            int maxCredit = closedDay * (customers.Count + subs.GetList("active").Count + subs.GetList("churn").Count) * 300;
            if (b.GetInt("credit_due") > maxCredit) return false;
            if (ids.Count > Math.Max(1, state.GetInt("capacity", 1) + state.GetInt("backup", 0)) && !CloudDatacenter.ValidCapacity(state, "db"))
                return false;

            foreach (var k in new[] { "active", "churn" })
            {
                foreach (var rObj in subs.GetList(k))
                {
                    if (rObj is Dictionary<string, object> r)
                    {
                        string plan = r.GetString("plan", "");
                        if (plan == "business" || plan == "pro") ids[r.GetString("id", "")] = "booking";
                    }
                }
            }
            foreach (var kv in sla)
            {
                if (!ids.ContainsKey(kv.Key) || kv.Value is not bool sb || !sb) return false;
            }
            if (last.IsEmpty()) return true;

            int minLastDay = state.GetDict("scenario").GetString("id", "") == "turnaround" ? 1 : 2;
            if (!Num(last.GetValueOrDefault("queue_at_close")) || !Num(last.GetValueOrDefault("day"), minLastDay, day)) return false;
            int lastDay = last.GetInt("day");
            string lastMode = last.GetString("mode", "");
            if (lastDay != closedDay || (lastMode != "team" && lastMode != "licensed") || !Num(last.GetValueOrDefault("backup"), 0, 2)) return false;
            foreach (var k in new[] { "systems", "settled", "night_done" })
                if (!last.TryGetValue(k, out var bv) || bv is not bool) return false;
            if (!last.GetBool("settled", false)) return false;
            if (!last.TryGetValue("entries", out var entriesObj) || entriesObj is not List<object> entries) return false;
            if (!last.TryGetValue("breaches", out var breachesObj) || breachesObj is not List<object> breaches) return false;

            var invoiced = new Dictionary<string, Dictionary<string, object>>();
            int dbSum = 0;
            int costSum = 0;
            int premiumSum = 0;
            int creditsSum = 0;
            foreach (var eObj in entries)
            {
                if (eObj is not Dictionary<string, object> e) return false;
                string eid = e.GetString("id", "");
                string kind = e.GetString("kind", "");
                if (!ids.TryGetValue(eid, out var expectedKind) || kind != expectedKind || invoiced.ContainsKey(eid)) return false;
                if (!e.TryGetValue("sla", out var sObj) || sObj is not bool eSla) return false;
                foreach (var field in new[] { "base", "gross", "license", "credit", "premium_gross", "pressure", "satisfaction" })
                    if (!Num(e.GetValueOrDefault(field))) return false;
                int eBase = e.GetInt("base");
                int ePremGross = e.GetInt("premium_gross");
                int eGross = e.GetInt("gross");
                int eCredit = e.GetInt("credit");
                int eLic = e.GetInt("license");
                if (ePremGross != (int)Math.Round(eBase * 1.25)
                    || eGross != (eSla ? ePremGross : eBase)
                    || eCredit != (int)Math.Round(ePremGross * 0.4))
                    return false;
                if (kind == "db")
                {
                    int expectedLic = lastMode == "licensed" ? CloudDatacenter.HistoricalLicense(subs, lastDay, License, eid) : 0;
                    if (eBase != DbFee || eLic != expectedLic) return false;
                    dbSum += eGross;
                    costSum += eLic;
                }
                else
                {
                    if (!eSla || eLic != 0) return false;
                    premiumSum += eGross - eBase;
                }
                invoiced[eid] = e;
            }
            foreach (var brObj in breaches)
            {
                string bid = brObj?.ToString() ?? "";
                if (!invoiced.TryGetValue(bid, out var inv) || !inv.GetBool("sla", false)) return false;
                creditsSum += inv.GetInt("credit");
                invoiced.Remove(bid);
            }
            return last.GetInt("managed_db", -1) == dbSum
                && last.GetInt("license_cost", -1) == costSum
                && last.GetInt("booking_premium", -1) == premiumSum
                && last.GetInt("sla_credit", -1) == creditsSum;
        }
    }
}
