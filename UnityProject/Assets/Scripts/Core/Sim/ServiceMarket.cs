using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class ServiceMarket
    {
        private static Dictionary<string, object> _c;
        public static Dictionary<string, object> C
        {
            get
            {
                if (_c == null) _c = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/market_catalog.json"));
                return _c;
            }
        }
        public const string Rota = "booking_rota_01";

        public static Dictionary<string, object> Begin(Dictionary<string, object> s, Dictionary<string, object> room, Dictionary<string, object> g)
        {
            var ac = new Dictionary<string, object>();
            var assign = room.GetDict("assign");
            string incId = g.GetString("inc_id", "");
            int incFee = g.GetInt("inc_fee", 0);
            int rotaFee = g.GetInt("rota_fee", 0);
            int termPeriods = C.GetInt("term_periods", 1);
            foreach (var id in s.GetDict("recovery").GetDict("data").Keys)
            {
                if (!assign.ContainsKey(id) || (id == Rota && !g.GetBool("rota", false) && id != incId)) continue;
                if (id != Rota && (!g.GetBool("inc", false) || incId != id)) continue;
                int fee = id == incId ? incFee : rotaFee;
                if (fee > 0)
                {
                    ac[id] = new Dictionary<string, object>
                    {
                        ["status"] = "active",
                        ["fee"] = fee,
                        ["offer"] = fee,
                        ["remaining"] = termPeriods,
                        ["service"] = 0,
                        ["cost"] = 0,
                        ["hours"] = 0,
                        ["earned"] = 0,
                        ["acc_cost"] = 0,
                        ["support"] = 0,
                        ["last"] = new Dictionary<string, object>(),
                    };
                }
            }
            return new Dictionary<string, object>
            {
                ["accounts"] = ac,
                ["period"] = 0,
                ["hour"] = 0,
                ["revenue"] = 0,
                ["goodwill"] = 0,
                ["pending"] = "",
                ["sales_paused"] = false,
                ["sunset"] = false,
                ["closed"] = false,
                ["retired"] = new Dictionary<string, object>(),
                ["operator_cost"] = 0,
            };
        }

        public static Dictionary<string, object> Q(Dictionary<string, object> s)
        {
            var quarters = C.GetList("quarters");
            int qp = Math.Max(1, C.GetInt("quarter_periods", 1));
            int idx = MathHelpers.PosMod(s.GetInt("period", 0) / qp, quarters.Count);
            return quarters[idx] as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        public static List<string> Active(Dictionary<string, object> s)
        {
            var a = new List<string>();
            foreach (var kv in s.GetDict("accounts"))
                if (kv.Value is Dictionary<string, object> acc && acc.GetString("status", "") == "active") a.Add(kv.Key);
            a.Sort(StringComparer.Ordinal);
            return a;
        }

        public static int Power(Dictionary<string, object> s, Dictionary<string, object> room)
        {
            var hosts = new HashSet<string>();
            var assign = room.GetDict("assign");
            foreach (var id in Active(s))
                hosts.Add(assign.GetString(id, ""));
            return (int)Math.Ceiling(hosts.Count * C.GetInt("energy_host", 0) * Q(s).GetDouble("power_index", 100.0) / 100.0);
        }

        public static int Reserve(Dictionary<string, object> s, Dictionary<string, object> room)
        {
            int count = Active(s).Count;
            int minHosts = (int)Math.Ceiling(Math.Min(2, count) * C.GetInt("energy_host", 0) * Q(s).GetDouble("power_index", 100.0) / 100.0);
            return Math.Max(Power(s, room), minHosts) + count * 3 * C.GetInt("support_unit", 0);
        }

        public static int Early(Dictionary<string, object> s, string id)
        {
            var a = s.GetDict("accounts").GetDict(id);
            return (int)Math.Ceiling(a.GetInt("fee", 0) * a.GetInt("remaining", 0) * C.GetDict("terms").GetDouble("early_per_remaining_percent", 0.0) / 100.0);
        }

        public static Dictionary<string, object> Lead(Dictionary<string, object> s)
        {
            var quarter = Q(s);
            int qp = Math.Max(1, C.GetInt("quarter_periods", 1));
            int discount = C.GetDict("terms").GetInt("trust_discount_per_point", 0);
            return new Dictionary<string, object>
            {
                ["id"] = $"lead_qa_{s.GetInt("period", 0) / qp}",
                ["fee"] = Math.Max(1, quarter.GetInt("rival_price", 0) - 15 + s.GetInt("goodwill", 0) * discount),
            };
        }

        public static string Reason(Dictionary<string, object> s, string a, int cash, Dictionary<string, object> team = null, Dictionary<string, object> room = null)
        {
            team ??= new Dictionary<string, object>();
            room ??= new Dictionary<string, object>();
            if (s.IsEmpty() || s.GetBool("closed", false)) return "market_closed";
            var p = a.Split('|');
            string pending = s.GetString("pending", "");
            if (a == "market_cancel") return pending != "" ? "" : "unknown";
            if (a == "market_confirm")
            {
                if (pending == "") return "unknown";
                return cash >= Early(s, pending) ? "" : "cash";
            }
            if (pending != "") return "market_pending";
            if (a == "market_close")
            {
                if (Active(s).Count > 0) return "active_terms";
                var ev = team.GetDict("expo");
                if (!ev.IsEmpty() && ev.GetInt("fee", 0) > 0 && !ev.GetBool("settled", false)) return "expo_paid_pending";
                return "";
            }
            if (a == "market_sunset" || a == "market_pause") return !s.GetBool("sunset", false) ? "" : "done";
            if (p[0] == "market_accept" || p[0] == "market_fair_accept")
            {
                if (s.GetBool("sales_paused", false)) return "sales_paused";
                int ph = Math.Max(1, C.GetInt("period_hours", 1));
                if (p.Length != 2 || MathHelpers.PosMod(s.GetInt("hour", 0), ph) != 0) return "term_boundary";
                var candidate = Lead(s);
                if (p[0] == "market_fair_accept")
                {
                    if (!team.GetDict("expo").GetBool("lead", false)) return "expo_no_lead";
                    var pilot = VirtualExpo.C.GetDict("pilot");
                    candidate = new Dictionary<string, object> { ["id"] = pilot.GetString("id", ""), ["fee"] = pilot.GetInt("fee", 0) };
                }
                string cid = candidate.GetString("id", "");
                if (s.GetDict("accounts").ContainsKey(cid)) return "taken";
                if (!HostRoom.HOSTS.ContainsKey(p[1]) || team.IsEmpty() || room.IsEmpty()) return "target";
                var view = team.GetDict("lab").Duplicate(true);
                view.GetDict("vm")[cid] = "fit";
                var inventory = team.GetDict("recovery").Duplicate(true);
                inventory.GetDict("data")[cid] = RecoveryOps.NewData();
                return RecoveryOps.Destination(inventory, view, room, cid, p[1]);
            }
            var accounts = s.GetDict("accounts");
            if (p.Length < 2 || !accounts.ContainsKey(p[1]) || accounts.GetDict(p[1]).GetString("status", "") != "active")
                return "unknown";
            if (p[0] == "market_request") return p.Length == 2 ? "" : "unknown";
            if (p[0] == "market_price" && p.Length == 3 && (p[2] == "low" || p[2] == "standard" || p[2] == "premium")) return "";
            return "unknown";
        }

        public static void Release(Dictionary<string, object> s, Dictionary<string, object> team, Dictionary<string, object> room, string id, string k)
        {
            var acc = s.GetDict("accounts").GetDict(id);
            acc["status"] = k;
            acc["remaining"] = 0;
            var recData = team.GetDict("recovery").GetDict("data");
            s.GetDict("retired")[id] = recData.GetDict(id).Duplicate(true);
            recData.Remove(id);
            team.GetDict("lab").GetDict("vm").Remove(id);
            room.GetDict("assign").Remove(id);
        }

        public static int Apply(Dictionary<string, object> s, Dictionary<string, object> team, Dictionary<string, object> room, string a)
        {
            var p = a.Split('|');
            switch (p[0])
            {
                case "market_request":
                    s["pending"] = p[1];
                    break;
                case "market_cancel":
                    s["pending"] = "";
                    break;
                case "market_confirm":
                {
                    string id = s.GetString("pending", "");
                    int fee = Early(s, id);
                    var terms = C.GetDict("terms");
                    s["goodwill"] = Math.Max(terms.GetInt("trust_floor", -10), s.GetInt("goodwill", 0) - terms.GetInt("early_reputation", 0));
                    var acc = s.GetDict("accounts").GetDict(id);
                    acc["last"] = new Dictionary<string, object>
                    {
                        ["period"] = s.GetInt("period", 0),
                        ["penalty"] = fee,
                        ["status"] = "cancelled",
                        ["forfeited_service"] = acc.GetInt("service", 0),
                    };
                    Release(s, team, room, id, "cancelled");
                    s["pending"] = "";
                    return fee;
                }
                case "market_accept":
                case "market_fair_accept":
                {
                    var candidate = Lead(s);
                    bool festival = p[0] == "market_fair_accept";
                    if (festival)
                    {
                        var pilot = VirtualExpo.C.GetDict("pilot");
                        candidate = new Dictionary<string, object> { ["id"] = pilot.GetString("id", ""), ["fee"] = pilot.GetInt("fee", 0) };
                        team.GetDict("expo")["lead"] = false;
                    }
                    string id = candidate.GetString("id", "");
                    int fee = candidate.GetInt("fee", 0);
                    var entry = new Dictionary<string, object>
                    {
                        ["status"] = "active",
                        ["fee"] = fee,
                        ["offer"] = fee,
                        ["remaining"] = festival ? 1 : C.GetInt("term_periods", 1),
                        ["service"] = 0,
                        ["cost"] = 0,
                        ["hours"] = 0,
                        ["earned"] = 0,
                        ["acc_cost"] = 0,
                        ["support"] = 0,
                        ["last"] = new Dictionary<string, object>(),
                    };
                    if (festival) entry["pilot"] = true;
                    s.GetDict("accounts")[id] = entry;
                    team.GetDict("recovery").GetDict("data")[id] = RecoveryOps.NewData();
                    team.GetDict("lab").GetDict("vm")[id] = "fit";
                    room.GetDict("assign")[id] = p[1];
                    break;
                }
                case "market_pause":
                    s["sales_paused"] = !s.GetBool("sales_paused", false);
                    break;
                case "market_sunset":
                    s["sales_paused"] = true;
                    s["sunset"] = true;
                    break;
                case "market_close":
                    s["closed"] = true;
                    s["sales_paused"] = true;
                    team.GetDict("lab")["ready"] = false;
                    team.GetDict("lab")["mode"] = "retired";
                    break;
                case "market_price":
                {
                    var a1 = s.GetDict("accounts").GetDict(p[1]);
                    int adj = p[2] == "low" ? -30 : (p[2] == "premium" ? 25 : 0);
                    a1["offer"] = Math.Max(1, a1.GetInt("fee", 0) + adj);
                    break;
                }
            }
            return 0;
        }

        public static void ClosePeriod(Dictionary<string, object> s, Dictionary<string, object> team, Dictionary<string, object> room)
        {
            var quarter = Q(s);
            var terms = C.GetDict("terms");
            var pilotCfg = VirtualExpo.C.GetDict("pilot");
            int periodHours = Math.Max(1, C.GetInt("period_hours", 1));
            int creditPct = terms.GetInt("credit_percent", 0);
            int entPremium = terms.GetInt("enterprise_premium", 0);
            int trustFloor = terms.GetInt("trust_floor", -10);
            int termPeriods = C.GetInt("term_periods", 1);
            bool successful = false;
            var accounts = s.GetDict("accounts");
            int curPeriod = s.GetInt("period", 0);
            bool sunset = s.GetBool("sunset", false);

            foreach (var id in Active(s))
            {
                var a = accounts.GetDict(id);
                int service = a.GetInt("service", 0);
                int hours = a.GetInt("hours", 0);
                int fee = a.GetInt("fee", 0);
                int offer = a.GetInt("offer", fee);
                int quality = (int)Math.Round((double)service / Math.Max(1, hours));
                int gross = (int)Math.Floor((double)fee * service / (periodHours * 100.0));
                if (quality < creditPct) gross = (int)Math.Floor(gross * 0.75);
                bool pilotFailed = a.GetBool("pilot", false) && quality < pilotCfg.GetInt("min_service", 0);
                if (pilotFailed) gross = 0;

                s["revenue"] = s.GetInt("revenue", 0) + gross;
                successful = successful || (gross > 0 && quality >= 90);
                a["earned"] = a.GetInt("earned", 0) + gross;
                int rem = a.GetInt("remaining", 0) - 1;
                a["remaining"] = rem;
                string result = "term_running";
                if (rem <= 0)
                {
                    bool preferService = id != Rota && quarter.GetString("demand", "") != "budget";
                    int priceCap = quarter.GetInt("rival_price", 0)
                        + ((id != Rota && !id.StartsWith("lead_")) ? entPremium : 0)
                        + (preferService ? 30 : 0)
                        + s.GetInt("goodwill", 0);
                    int minQuality = quarter.GetInt("rival_service", 0) - (preferService ? 0 : 12);
                    if (pilotFailed)
                    {
                        result = "pilot_failed";
                        s["goodwill"] = Math.Max(trustFloor, s.GetInt("goodwill", 0) - pilotCfg.GetInt("failure_reputation", 0));
                        Release(s, team, room, id, result);
                    }
                    else if (!sunset && offer <= priceCap && quality >= minQuality)
                    {
                        result = "renewed";
                        a["remaining"] = termPeriods;
                        a["fee"] = offer;
                        a.Remove("pilot");
                    }
                    else
                    {
                        result = sunset ? "ended" : "churned";
                        Release(s, team, room, id, result);
                    }
                }
                int cost = a.GetInt("cost", 0);
                a["last"] = new Dictionary<string, object>
                {
                    ["period"] = curPeriod,
                    ["income"] = gross,
                    ["cost"] = cost,
                    ["margin"] = gross - cost,
                    ["quality"] = quality,
                    ["status"] = result,
                };
                a["service"] = 0;
                a["cost"] = 0;
                a["hours"] = 0;
            }
            s["period"] = curPeriod + 1;
            if (successful) s["goodwill"] = Math.Min(0, s.GetInt("goodwill", 0) + 1);
        }

        public static int After(Dictionary<string, object> s, Dictionary<string, object> team, Dictionary<string, object> room, Dictionary<string, object> oldService, Dictionary<string, object> oldSupport, int baseCost)
        {
            var clients = Active(s);
            int ph = Math.Max(1, C.GetInt("period_hours", 1));
            int qp = Math.Max(1, C.GetInt("quarter_periods", 1));
            if (clients.Count == 0)
            {
                if (!s.GetBool("closed", false) || team.ContainsKey("expo"))
                {
                    int hNext = s.GetInt("hour", 0) + 1;
                    s["hour"] = hNext;
                    if (MathHelpers.PosMod(hNext, ph) == 0)
                    {
                        int pNext = s.GetInt("period", 0) + 1;
                        s["period"] = pNext;
                        if (MathHelpers.PosMod(pNext, qp) == 0)
                            s["goodwill"] = Math.Min(0, s.GetInt("goodwill", 0) + 1);
                    }
                }
                return 0;
            }
            int electricity = Power(s, room);
            int expense = electricity;
            int shared = electricity + baseCost;
            int supportUnit = C.GetInt("support_unit", 0);
            var accounts = s.GetDict("accounts");
            var roomService = room.GetDict("service");
            var recData = team.GetDict("recovery").GetDict("data");

            for (int i = 0; i < clients.Count; i++)
            {
                string id = clients[i];
                var a = accounts.GetDict(id);
                int added = roomService.GetInt(id, 0) - oldService.GetInt(id, 0);
                int support = recData.GetDict(id).GetInt("support", 0) - oldSupport.GetInt(id, 0);
                int direct = support * supportUnit;
                int allocated = (shared / clients.Count) + (i < (shared % clients.Count) ? 1 : 0) + direct;
                a["service"] = a.GetInt("service", 0) + added;
                a["hours"] = a.GetInt("hours", 0) + 1;
                a["support"] = a.GetInt("support", 0) + support;
                a["cost"] = a.GetInt("cost", 0) + allocated;
                a["acc_cost"] = a.GetInt("acc_cost", 0) + allocated;
                expense += direct;
            }
            s["operator_cost"] = s.GetInt("operator_cost", 0) + expense;
            int hAfter = s.GetInt("hour", 0) + 1;
            s["hour"] = hAfter;
            if (MathHelpers.PosMod(hAfter, ph) == 0)
                ClosePeriod(s, team, room);
            return expense;
        }
    }
}
