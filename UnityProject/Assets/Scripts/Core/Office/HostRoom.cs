using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class HostRoom
    {
        public static readonly Dictionary<string, object> C = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/host_catalog.json"));
        public static readonly Dictionary<string, object> HOSTS = new Dictionary<string, object>
        {
            { "annex", C.GetDict("annex").GetList("capacity") },
            { "rack", C.GetDict("rack").GetList("capacity") }
        };

        public const int MAX_HOURS = 8760; // Bounded replay of up to one operating year.
        public const int MAX_ACTIONS = 30000;
        public const string ROTA = "booking_rota_01";

        public static readonly Dictionary<string, object> PRICE = new Dictionary<string, object>
        {
            { "rack", C.GetDict("rack").GetInt("cost") },
            { "wall", C.GetDict("wall").GetInt("cost") },
            { "tower", C.GetDict("tower").GetInt("cost") }
        };

        public static Dictionary<string, object> Seed(Dictionary<string, object> goal, Dictionary<string, object> m)
        {
            if (!m.GetBool("closed", false) || !goal.GetBool("inc", false))
                return new Dictionary<string, object>();

            var loads = new Dictionary<string, object> { { goal.GetString("inc_id"), "annex" } };
            if (goal.GetBool("rota") && goal.GetString("inc_id") != ROTA)
                loads[ROTA] = "annex";
            if (loads.ContainsKey(ROTA))
                loads[ROTA] = "pending";

            return new Dictionary<string, object>
            {
                { "assign", loads },
                { "rack", false },
                { "fault", "" },
                { "extra", "" },
                { "base_fault", m.GetString("mode", "normal") == "fault" },
                { "base_on", new List<string> { "normal", "repaired" }.Contains(m.GetString("mode", "normal")) },
                { "service", new Dictionary<string, object>() },
                { "hour", 0 },
                { "temp", Convert.ToDouble(m["temp"]) },
                { "hot", 0 },
                { "spent", 0 },
                { "log", new List<object>() }
            };
        }

        public static List<object> Demand(string id, int h)
        {
            var profile = C.ContainsKey(ROTA) && id == ROTA ? C.GetDict(ROTA) : C.GetDict("incumbent");
            return (h % 24 >= profile.GetInt("peak_from") && h % 24 < profile.GetInt("peak_until")) ? profile.GetList("peak") : profile.GetList("off_peak");
        }

        public static List<object> Usage(Dictionary<string, object> s, string host, int h)
        {
            var outList = new List<object> { 0, 0, 0 };
            foreach (var id in s.GetDict("assign").Keys)
            {
                if (s.GetDict("assign").GetString(id) == host)
                {
                    var req = Demand(id, h);
                    for (int i = 0; i < 3; i++)
                        outList[i] = Convert.ToInt32(outList[i]) + Convert.ToInt32(req[i]);
                }
            }
            return outList;
        }

        public static double Heat(Dictionary<string, object> s, bool constructed = false)
        {
            var sum = 0.0;
            foreach (var id in HOSTS.Keys)
            {
                if ((id == "rack" && !(bool)s["rack"]) || s.GetString("fault") == id || (PhysicalPlant.Bound(s, id) != "-") != constructed)
                    continue;
                var u = Usage(s, id, s.GetInt("hour", 0));
                sum += 0.65 + 0.57 * Convert.ToDouble(u[0]) + 0.17 * Convert.ToDouble(u[1]) + 0.004 * Convert.ToDouble(u[2]);
            }
            return sum;
        }

        public static string Health(Dictionary<string, object> s, string id)
        {
            var dest = s.GetDict("assign").GetOrDefault(id, "pending");
            if (dest == "pending")
                return "external";
            if (dest == s.GetString("fault"))
                return "offline";
            var hot = Convert.ToInt32(Zone(s, dest)["hot"]);
            if (hot >= 2)
                return "slow";
            return hot > 0 ? "warning" : "ok";
        }

        public static Dictionary<string, object> Zone(Dictionary<string, object> s, string host)
        {
            return PhysicalPlant.Bound(s, host) != "-" ? s.GetDict("plant") : s;
        }

        public static float HostCooling(Dictionary<string, object> s, string host)
        {
            return PhysicalPlant.Bound(s, host) != "-" ? (float)PhysicalPlant.Cooling(s) : Cooling(s);
        }

        public static float Cooling(Dictionary<string, object> s)
        {
            return (float)((s.GetBool("base_on") ? Convert.ToDouble(C.GetDict("primary_wall").GetInt("cooling")) : 0.0) +
                   (s.GetString("extra") != "" ? Convert.ToDouble(C.GetDict(s.GetString("extra")).GetInt("cooling")) : 0.0));
        }

        public static string Reason(Dictionary<string, object> s, string a, int cash)
        {
            if (s.Count == 0)
                return "locked";
            if (s.GetList("log").Count >= MAX_ACTIONS)
                return "limit";
            if (new List<string> { "hour", "base_repair" }.Contains(a) && s.GetInt("hour", 0) >= MAX_HOURS)
                return "limit";
            if (a.StartsWith("plant:"))
                return PhysicalPlant.Reason(s, a);
            if (a == "base_repair")
                return (bool)s["base_fault"] ? "" : "owned";
            if (a == "wall_test" && (bool)s["base_fault"])
                return "repair_first";
            if (new List<string> { "hour", "wall_test" }.Contains(a))
                return "";
            if (new List<string> { "isolate", "repair" }.Contains(a))
            {
                if (!(bool)s["rack"])
                    return "rack_first";
                return (a == "isolate" && s.GetString("fault") == "") || (a == "repair" && s.GetString("fault") == "rack") ? "" : "owned";
            }
            if (PRICE.ContainsKey(a))
            {
                if (a == "rack" && (bool)s["rack"])
                    return "owned";
                if (a == "rack" && s.GetDict("assign").Count < 2 && s.GetInt("hour", 0) < 8)
                    return "demand_gate";
                if (a != "rack" && !(bool)s["rack"])
                    return "rack_first";
                if (a != "rack" && s.GetString("extra") != "")
                    return "space";
                if (cash < Convert.ToInt32(PRICE[a]))
                    return "cash";
                return "";
            }
            var bits = a.Split('|');
            if (bits.Length != 2 || !s.GetDict("assign").ContainsKey(bits[0]) || !HOSTS.ContainsKey(bits[1]))
                return "unknown";
            if (bits[1] == "rack" && !(bool)s["rack"])
                return "rack_first";
            if (s.GetDict("assign").GetString(bits[0]) == bits[1])
                return "owned";
            if (s.GetString("fault") == bits[1])
                return "offline";
            for (int h = 0; h < 24; h++)
            {
                var used = Usage(s, bits[1], h);
                var need = Demand(bits[0], h);
                for (int i = 0; i < 3; i++)
                {
                    if (Convert.ToInt32(used[i]) + Convert.ToInt32(need[i]) > Convert.ToInt32(((List<object>)HOSTS[bits[1]])[i]))
                        return new List<string> { "cpu", "ram", "disk" }[i];
                }
            }
            return "";
        }

        public static bool Apply(Dictionary<string, object> s, string a, int cash)
        {
            if (Reason(s, a, cash) != "")
                return false;
            if (a.StartsWith("plant:"))
                PhysicalPlant.Apply(s, a);
            else if (new List<string> { "hour", "base_repair" }.Contains(a))
            {
                if (a == "base_repair")
                {
                    s["base_fault"] = false;
                    s["base_on"] = true;
                }
                s["temp"] = MathHelpers.Clamp(Convert.ToDouble(s["temp"]) + Heat(s) - Cooling(s) - 0.12 * (Convert.ToDouble(s["temp"]) - 22), 19, 50);
                s["hot"] = Convert.ToInt32(s["temp"]) >= 28 ? Convert.ToInt32(s["hot"]) + 1 : Convert.ToInt32(s["hot"]);
                if (s.ContainsKey("plant"))
                    PhysicalPlant.Advance(s, Heat(s, true));
                foreach (var id in s.GetDict("assign").Keys)
                {
                    if (s.GetDict("assign").GetString(id) == "pending")
                        continue;
                    var state = Health(s, id);
                    s.GetDict("service")[id] = Convert.ToInt32(s.GetDict("service").GetOrDefault(id, 0)) + (state == "offline" ? 0 : state == "slow" ? 50 : 100);
                }
                s["hour"] = Convert.ToInt32(s["hour"]) + 1;
            }
            else if (a == "wall_test")
                s["base_on"] = !(bool)s["base_on"];
            else if (a == "isolate")
                s["fault"] = "rack";
            else if (a == "repair")
                s["fault"] = "";
            else if (PRICE.ContainsKey(a))
            {
                s["spent"] = Convert.ToInt32(s["spent"]) + Convert.ToInt32(PRICE[a]);
                if (a == "rack")
                    s["rack"] = true;
                else
                    s["extra"] = a;
            }
            else
            {
                var b = a.Split('|');
                s.GetDict("assign")[b[0]] = b[1];
            }
            if (a == "hour" && s.GetList("log").Count > 0 && (s.GetList("log")[s.GetList("log").Count - 1] is double || s.GetList("log")[s.GetList("log").Count - 1] is int))
                s.GetList("log")[s.GetList("log").Count - 1] = Convert.ToInt32(s.GetList("log")[s.GetList("log").Count - 1]) + 1;
            else
                s.GetList("log").Add(a == "hour" ? 1 : a);
            return true;
        }

        public static bool Valid(Dictionary<string, object> raw, Dictionary<string, object> g, Dictionary<string, object> m, int start, int cash)
        {
            if (!(raw["log"] is List<object>) || ((List<object>)raw["log"]).Count > MAX_ACTIONS)
                return false;
            var expanded = 0;
            var s = Seed(g, m);
            if (s.Count == 0)
                return false;
            foreach (var item in (List<object>)raw["log"])
            {
                if (item is double || item is int)
                {
                    var value = Convert.ToInt32(item);
                    if (value < 1 || value > MAX_HOURS || value != Convert.ToInt32(item))
                        return false;
                    expanded += value;
                    if (expanded > MAX_HOURS)
                        return false;
                    for (int j = 0; j < value; j++)
                    {
                        if (!Apply(s, "hour", start - Convert.ToInt32(s["spent"])))
                            return false;
                    }
                }
                else if (!(item is string) || !Apply(s, (string)item, start - Convert.ToInt32(s["spent"])))
                    return false;
                else if ((string)item == "base_repair")
                {
                    expanded++;
                    if (expanded > MAX_HOURS)
                        return false;
                }
            }
            return JsonHelper.Stringify(s) == JsonHelper.Stringify(raw) && start - Convert.ToInt32(s["spent"]) == cash;
        }
    }
}
