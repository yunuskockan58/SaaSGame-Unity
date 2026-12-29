using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CeoPolicies
    {
        public static readonly List<string> Keys = new List<string>
        {
            "auto_night_cover", "auto_burst", "auto_accept_leads", "auto_support_routing", "auto_maintenance"
        };
        public static readonly Dictionary<string, int> Cost = new Dictionary<string, int>
        {
            { "night_cover", -90 }, { "night_no_expert", 0 }, { "night_reserve", 0 }, { "night_blocked", 0 },
            { "burst", -45 }, { "burst_cash", 0 }, { "accept_booking", 0 }, { "accept_logpulse", 0 },
            { "accept_payshield", 0 }, { "lead_pay", -20 }, { "support_route", 0 }, { "maintenance", 0 },
            { "maintenance_cash", 0 }
        };
        public const int MaxEntries = 64;
        public const int MaintenanceReserve = 500;

        // Hooks wired in Issue #6-#8 / Kapı 2
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, string, List<Dictionary<string, object>>> MarketingOffered = (_, _) => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, string, bool, bool> BookingAccept = (_, _, _) => false;
        public static Func<Dictionary<string, object>, string, string, bool> ProductAccept = (_, _, _) => false;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> CloudSnapshot = _ => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, int> CloudPortfolioFree = _ => 0;
        public static Func<Dictionary<string, object>, int> CloudDbCapacity = _ => 0;
        public static Func<Dictionary<string, object>, bool> CloudRentAutomatic = _ => false;

        private static Dictionary<string, object> Blank() => new Dictionary<string, object>
        {
            { "schema", 1 }, { "auto_night_cover", false }, { "auto_burst", false },
            { "auto_accept_leads", false }, { "auto_support_routing", false }, { "auto_maintenance", false },
            { "team_lead_id", "" }, { "journal", new List<object>() },
            { "last_lead_pay", 0 }, { "last_night", 0 }, { "last_burst_notice", 0 },
            { "last_support_route", 0 }, { "last_maintenance", 0 }
        };

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var pol = s.GetDict("ceo_policies");
            return pol.Count == 0 ? Blank() : pol.Duplicate(true);
        }

        private static Dictionary<string, object> Write(Dictionary<string, object> s)
        {
            var pol = s.GetDict("ceo_policies");
            if (pol.Count == 0)
            {
                pol = Blank();
                s["ceo_policies"] = pol;
            }
            return pol;
        }

        public static bool SetPolicy(Dictionary<string, object> s, string key, bool on)
        {
            if (!Keys.Contains(key) || s.GetDict("ceo_policies").GetBool(key, false) == on) return false;
            Write(s)[key] = on;
            return true;
        }

        public static bool Eligible(Dictionary<string, object> person)
            => !string.IsNullOrEmpty(person.GetString("id", "")) && (person.GetInt("years", 0) >= 6 || person.GetInt("promotion", 0) > 0);

        public static string Leader(Dictionary<string, object> s) => s.GetDict("ceo_policies").GetString("team_lead_id", "");
        public static int LeadPremium(Dictionary<string, object> s) => Leader(s) != "" ? 20 : 0;

        public static bool AssignLead(Dictionary<string, object> s, string id)
        {
            if (id == Leader(s)) return false;
            if (id != "")
            {
                var found = false;
                foreach (var p in SimEmployees(s))
                {
                    if (p.GetString("id", "") == id && Eligible(p)) { found = true; break; }
                }
                if (!found) return false;
            }
            Write(s)["team_lead_id"] = id;
            return true;
        }

        public static void ClearOnDismiss(Dictionary<string, object> s, string id)
        {
            if (id != "" && Leader(s) == id) s.GetDict("ceo_policies")["team_lead_id"] = "";
        }

        private static int Day(Dictionary<string, object> s) => s.GetDict("office").GetInt("day", s.GetInt("day", 1));
        private static int Minute(Dictionary<string, object> s) => MathHelpers.Clampi((int)Math.Floor(s.GetDict("office").GetDouble("minute", 540.0) + 0.000001), 0, 2000);

        private static void Journal(Dictionary<string, object> s, int day, int minute, string code, string detail = "")
        {
            var entries = Write(s).GetList("journal");
            entries.Add(new Dictionary<string, object>
            {
                { "day", day }, { "minute", minute }, { "code", code },
                { "amount", Cost[code] }, { "detail", detail }
            });
            if (entries.Count > MaxEntries) entries.RemoveAt(0);
        }

        public static void RecordLeaderPay(Dictionary<string, object> s, int day)
        {
            var id = Leader(s);
            var pol = s.GetDict("ceo_policies");
            if (id == "" || pol.GetInt("last_lead_pay", 0) >= day) return;
            foreach (var p in SimEmployees(s))
            {
                if (p.GetString("id", "") == id)
                {
                    pol["last_lead_pay"] = day;
                    Journal(s, day, Minute(s), "lead_pay", p.GetString("name", ""));
                    return;
                }
            }
        }

        public static bool HasExpert(Dictionary<string, object> s)
        {
            foreach (var p in SimEmployees(s))
            {
                var role = p.GetString("role", "");
                if (role == "systems" || role == "network") return true;
            }
            return false;
        }

        public static int NightChoice(Dictionary<string, object> s, int manualMode)
        {
            if (!s.GetDict("ceo_policies").GetBool("auto_night_cover", false)) return manualMode;
            if (s.GetInt("cash", 0) < 500 || !HasExpert(s)) return manualMode;
            return 2;
        }

        public static void RecordNight(Dictionary<string, object> s, int day, int minute, int mode, int cashBefore, bool hasExpertBefore)
        {
            var pol = s.GetDict("ceo_policies");
            if (!pol.GetBool("auto_night_cover", false) || day <= pol.GetInt("last_night", 0)) return;
            pol["last_night"] = day;
            var code = "night_no_expert";
            if (hasExpertBefore) code = cashBefore < 500 ? "night_reserve" : (mode == 2 ? "night_cover" : "night_blocked");
            Journal(s, day, minute, code);
        }

        private static void Burst(Dictionary<string, object> s)
        {
            var x = CloudSnapshot(s);
            if (!x.GetBool("available", false) || x.GetBool("burst", false)) return;
            var b = x.GetInt("booking_load", 0) + x.GetInt("portfolio_load", 0);
            var db = x.GetInt("db_load", 0);
            var bookFree = CloudPortfolioFree(s);
            var dbFree = Math.Max(0, CloudDbCapacity(s) - db);
            var localLoad = x.GetInt("local_booking", 0) + x.GetInt("local_db", 0) + x.GetInt("local_portfolio", 0);
            if (!x.ContainsKey("local_portfolio") && x.GetInt("portfolio_load", 0) > 0)
                localLoad += Math.Min(Math.Max(0, x.GetInt("nominal_capacity", 0) - localLoad), x.GetInt("portfolio_load", 0));
            var pressure = (b > 0 && b * 10 >= (b + bookFree) * 9)
                || (db > 0 && db * 10 >= (db + dbFree) * 9)
                || (x.GetInt("local_capacity", 0) > 0 && localLoad * 10 >= x.GetInt("local_capacity", 0) * 9);
            if (!pressure && !(x.GetInt("racks", 0) > 0 && x.GetDouble("temperature", 0.0) >= 34.0)) return;
            var day = Day(s);
            var pol = s.GetDict("ceo_policies");
            if (s.GetInt("cash", 0) < 45)
            {
                if (pol.GetInt("last_burst_notice", 0) != day)
                {
                    pol["last_burst_notice"] = day;
                    Journal(s, day, Minute(s), "burst_cash");
                }
                return;
            }
            if (CloudRentAutomatic(s)) Journal(s, day, Minute(s), "burst");
        }

        private static void Accept(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            if (s.GetInt("trust", 0) < 80 || subs.Count == 0) return;
            var day = Day(s);
            var offers = new List<object>(subs.GetList("leads"));
            foreach (var mkt in MarketingOffered(s, "booking")) offers.Add(mkt);
            foreach (var raw in offers)
            {
                if (raw is not Dictionary<string, object> row) continue;
                if (BookingAccept(s, row.GetString("id", ""), false))
                    Journal(s, day, Minute(s), "accept_booking", row.GetString("name", ""));
            }
            var lines = subs.GetDict("product_portfolio").GetDict("lines");
            foreach (var id in new[] { "logpulse", "payshield" })
            {
                foreach (var raw in lines.GetDict(id).GetList("leads").Duplicate(false))
                {
                    if (raw is not Dictionary<string, object> row) continue;
                    if (ProductAccept(s, id, row.GetString("id", "")))
                        Journal(s, day, Minute(s), "accept_" + id, row.GetString("name", ""));
                }
            }
        }

        public static bool HasRoutingCapacity(Dictionary<string, object> s)
        {
            if (Leader(s) != "") return true;
            var roster = SimEmployees(s);
            if (roster.Count >= 2) return true;
            foreach (var p in roster)
            {
                var role = p.GetString("role", "");
                if (role == "support" || role == "systems" || p.GetInt("years", 0) >= 4 || p.GetInt("promotion", 0) > 0)
                    return true;
            }
            return false;
        }

        public static bool SupportRoutingActive(Dictionary<string, object> s)
            => s.GetInt("phase", 0) == 8 && s.GetDict("office").Count > 0
                && s.GetDict("ceo_policies").GetBool("auto_support_routing", false) && HasRoutingCapacity(s);

        private static void SupportRoute(Dictionary<string, object> s)
        {
            if (s.GetInt("queue", 0) < 4 || !HasRoutingCapacity(s)) return;
            var day = Day(s);
            var pol = s.GetDict("ceo_policies");
            if (pol.GetInt("last_support_route", 0) >= day) return;
            pol["last_support_route"] = day;
            Journal(s, day, Minute(s), "support_route", s.GetInt("queue", 0).ToString());
        }

        public static void RunMaintenance(Dictionary<string, object> s)
        {
            var pol = s.GetDict("ceo_policies");
            if (pol.Count == 0 || !pol.GetBool("auto_maintenance", false)) return;
            var day = Day(s);
            if (pol.GetInt("last_maintenance", 0) >= day) return;
            var list = EquipmentMaintenance.Devices(s);
            var spent = 0;
            var fixedCnt = 0;
            var blockedCash = false;
            var hasNeed = false;
            foreach (var q in list)
            {
                var status = q.GetString("status", "");
                if (status != "fault" && status != "worn") continue;
                hasNeed = true;
                if (!q.GetBool("can_act", false)) continue;
                var cost = q.GetInt("cost", 0);
                if (s.GetInt("cash", 0) - cost < MaintenanceReserve) { blockedCash = true; continue; }
                var res = EquipmentMaintenance.Perform(s, q.GetString("id", ""));
                if (res.GetBool("ok", false)) { spent += res.GetInt("cost", 0); fixedCnt++; }
            }
            if (!hasNeed) return;
            pol["last_maintenance"] = day;
            if (fixedCnt > 0)
            {
                var entries = Write(s).GetList("journal");
                entries.Add(new Dictionary<string, object>
                {
                    { "day", day }, { "minute", Minute(s) }, { "code", "maintenance" },
                    { "amount", -spent }, { "detail", fixedCnt.ToString() }
                });
                if (entries.Count > MaxEntries) entries.RemoveAt(0);
            }
            else if (blockedCash)
            {
                Journal(s, day, Minute(s), "maintenance_cash");
            }
        }

        public static void DayTick(Dictionary<string, object> s)
        {
            var pol = s.GetDict("ceo_policies");
            if (pol.Count == 0 || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false)
                || s.GetDict("office").ContainsKey("night")
                || s.GetDict("subscribers").GetInt("closed_day", 0) >= s.GetInt("day", 1)) return;
            if (pol.GetBool("auto_burst", false)) Burst(s);
            if (pol.GetBool("auto_accept_leads", false)) Accept(s);
            if (pol.GetBool("auto_support_routing", false)) SupportRoute(s);
            if (pol.GetBool("auto_maintenance", false)) RunMaintenance(s);
        }

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        public static bool Valid(object rawObj, Dictionary<string, object> state = null)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            if (raw.Count == 0) return true;
            if (raw.Count != Blank().Count || !Whole(raw.GetOrDefault("schema"), 1, 1)) return false;
            foreach (var key in Keys)
            {
                if (!raw.TryGetValue(key, out var kv) || kv is not bool) return false;
            }
            foreach (var key in new[] { "last_night", "last_lead_pay", "last_burst_notice", "last_support_route", "last_maintenance" })
            {
                if (!Whole(raw.GetOrDefault(key), 0, 1000000)) return false;
            }
            if (raw.GetOrDefault("team_lead_id") is not string leadId || leadId.Length > 64) return false;
            if (leadId != "" && state != null && state.Count > 0)
            {
                var found = false;
                foreach (var p in Hiring.Members(state.GetList("roster"), state.GetBool("role", false), state.GetInt("staff", 0) > 0, state.GetDict("hr")))
                {
                    if (p.GetString("id", "") == leadId && Eligible(p)) { found = true; break; }
                }
                if (!found) return false;
            }
            if (raw.GetOrDefault("journal") is not List<object> journal || journal.Count > MaxEntries) return false;
            foreach (var eObj in journal)
            {
                if (eObj is not Dictionary<string, object> e || e.Count != 5) return false;
                if (!Whole(e.GetOrDefault("day"), 1, 1000000) || !Whole(e.GetOrDefault("minute"), 0, 2000)) return false;
                if (e.GetOrDefault("code") is not string code || !Cost.TryGetValue(code, out var expectedAmt)) return false;
                if (code == "maintenance")
                {
                    if (!Whole(e.GetOrDefault("amount"), -100000, -1)) return false;
                }
                else if (!Whole(e.GetOrDefault("amount"), expectedAmt, expectedAmt)) return false;
                if (e.GetOrDefault("detail") is not string detail || detail.Length > 200) return false;
            }
            return true;
        }
    }
}
