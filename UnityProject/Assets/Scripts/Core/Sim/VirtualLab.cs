using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class VirtualLab
    {
        public const int Cost = 420;
        public const int Hours = 2;
        public const int SlaWindow = 3;
        public static readonly List<string> Experts = new List<string> { "virtual" };
        public static readonly List<int> Overhead = new List<int> { 1, 2, 8 };

        public static Dictionary<string, object> Start() => new Dictionary<string, object>
        {
            ["research"] = 0,
            ["mode"] = "research",
            ["vm"] = new Dictionary<string, object>(),
            ["served"] = new Dictionary<string, object>(),
            ["test"] = 0,
            ["pilot"] = 0,
            ["ready"] = false,
            ["spent"] = Cost,
            ["last"] = "",
        };

        public static List<int> Vector(string id, string kind)
        {
            var headroom = new List<int> { 0, 0, 0 };
            for (int h = 0; h < 24; h++)
            {
                var d = HostRoom.Demand(id, h);
                for (int k = 0; k < 3; k++)
                    headroom[k] = Math.Max(headroom[k], Convert.ToInt32(d[k]));
            }
            if (kind == "small") headroom[1] -= 1;
            if (kind == "large") headroom[0] += 3;
            return headroom;
        }

        public static string Fits(Dictionary<string, object> s, Dictionary<string, object> room, string id, string kind)
        {
            if (!room.GetDict("assign").ContainsKey(id) || (kind != "small" && kind != "fit" && kind != "large"))
                return "unknown";
            var req = Vector(id, kind);
            string[] vmErr = { "vm_cpu", "vm_ram", "vm_disk" };
            for (int h = 0; h < 24; h++)
            {
                var demand = HostRoom.Demand(id, h);
                for (int i = 0; i < 3; i++)
                    if (Convert.ToInt32(demand[i]) > req[i]) return vmErr[i];
            }
            var total = new List<int>(Overhead);
            foreach (var kv in s.GetDict("vm"))
            {
                if (kv.Key == id) continue;
                var d = Vector(kv.Key, kv.Value?.ToString() ?? "");
                for (int i = 0; i < 3; i++) total[i] += d[i];
            }
            var rackCap = HostRoom.HOSTS.GetList("rack");
            string[] hostErr = { "host_cpu", "host_ram", "host_disk" };
            for (int i = 0; i < 3; i++)
                if (total[i] + req[i] > Convert.ToInt32(rackCap[i])) return hostErr[i];
            return "";
        }

        public static string Reason(Dictionary<string, object> s, Dictionary<string, object> room, string a, int cash, Dictionary<string, object> plan, Dictionary<string, object> workers)
        {
            var p = a.Split('|');
            if (a == "lab_start")
            {
                if (!s.IsEmpty()) return "done";
                if (!room.GetBool("rack", false) || room.GetDict("assign").Count < 2) return "two_clients";
                if (!workers.ContainsKey("virtual")) return "vm_staff";
                return cash >= Cost ? "" : "cash";
            }
            if (s.IsEmpty()) return "lab_locked";
            string mode = s.GetString("mode", "research");
            if (a == "lab_publish")
            {
                if (!plan.IsEmpty()) return "busy";
                if (mode != "pilot" || s.GetInt("pilot", 0) < SlaWindow) return "pilot_window";
                return (room.GetString("fault", "") != "" || HostRoom.Zone(room, "rack").GetDouble("temp", 0.0) >= 28.0 || HostRoom.HostCooling(room, "rack") <= 0f)
                    ? "unsafe_room"
                    : "";
            }
            if (a == "lab_test" || a == "lab_pilot" || a == "lab_rollback")
            {
                if (!plan.IsEmpty()) return "busy";
                if (a == "lab_test")
                    return (mode == "research" && s.GetInt("research", 0) >= Hours && s.GetDict("vm").Count == 2 && room.GetString("fault", "") == "") ? "" : "lab_build";
                if (a == "lab_pilot")
                    return (mode == "lab" && s.GetInt("test", 0) >= SlaWindow && s.GetDict("vm").Count == 2 && room.GetString("fault", "") == "") ? "" : "lab_window";
                return (mode == "pilot" || mode == "ready") ? "" : "pilot_window";
            }
            if (p.Length == 3 && p[0] == "lab_vm")
            {
                if (mode != "research" || s.GetInt("research", 0) < Hours) return "lab_build";
                if (room.GetString("fault", "") != "") return "offline";
                return Fits(s, room, p[1], p[2]);
            }
            return "unknown";
        }

        public static void Apply(Dictionary<string, object> s, Dictionary<string, object> room, string a)
        {
            var p = a.Split('|');
            switch (a)
            {
                case "lab_test":
                    s["mode"] = "lab";
                    break;
                case "lab_pilot":
                {
                    s["mode"] = "pilot";
                    s["pilot"] = 0;
                    s["served"] = new Dictionary<string, object>();
                    s["last"] = "";
                    var assign = room.GetDict("assign");
                    foreach (var id in s.GetDict("vm").Keys)
                        assign[id] = "rack";
                    break;
                }
                case "lab_rollback":
                {
                    s["mode"] = "lab";
                    s["ready"] = false;
                    s["pilot"] = 0;
                    s["test"] = 0;
                    s["served"] = new Dictionary<string, object>();
                    s["last"] = "";
                    var assign = room.GetDict("assign");
                    foreach (var kv in s.GetDict("prior"))
                        assign[kv.Key] = kv.Value;
                    break;
                }
                case "lab_publish":
                    s["mode"] = "ready";
                    s["ready"] = true;
                    break;
                default:
                    s.GetDict("vm")[p[1]] = p[2];
                    break;
            }
        }

        public static void BeforeTick(Dictionary<string, object> s, Dictionary<string, object> room)
        {
            string mode = s.GetString("mode", "");
            if ((mode == "pilot" || mode == "ready") && room.GetString("fault", "") == "")
            {
                var zone = HostRoom.Zone(room, "rack");
                zone["temp"] = Math.Min(50.0, zone.GetDouble("temp", 0.0) + 0.8);
            }
        }

        public static void AfterTick(Dictionary<string, object> s, Dictionary<string, object> room)
        {
            string mode = s.GetString("mode", "");
            int hour = room.GetInt("hour", 0);
            if (mode == "lab")
            {
                bool labOk = room.GetString("fault", "") == "" && HostRoom.Zone(room, "rack").GetInt("hot", 0) < 2;
                var total = new List<int>(Overhead);
                var existing = HostRoom.Usage(room, "rack", hour);
                for (int i = 0; i < 3; i++) total[i] += Convert.ToInt32(existing[i]);
                foreach (var id in s.GetDict("vm").Keys)
                {
                    var used = HostRoom.Demand(id, hour);
                    for (int i = 0; i < 3; i++) total[i] += Convert.ToInt32(used[i]);
                }
                var rackCap = HostRoom.HOSTS.GetList("rack");
                for (int i = 0; i < 3; i++) labOk = labOk && total[i] <= Convert.ToInt32(rackCap[i]);
                s["test"] = labOk ? s.GetInt("test", 0) + 1 : 0;
                s["last"] = labOk ? "lab_ok" : "lab_load";
            }
            else if (mode == "pilot" || mode == "ready")
            {
                bool success = room.GetString("fault", "") == "" && HostRoom.Zone(room, "rack").GetInt("hot", 0) < 2;
                var vm = s.GetDict("vm");
                var served = s.GetDict("served");
                if (!s.ContainsKey("served")) s["served"] = served;
                foreach (var id in vm.Keys)
                {
                    string h = HostRoom.Health(room, id);
                    success = success && (h == "ok" || h == "warning");
                }
                foreach (var id in vm.Keys)
                {
                    string h = HostRoom.Health(room, id);
                    int add = (h == "ok" || h == "warning") ? 100 : (h == "slow" ? 50 : 0);
                    served[id] = served.GetInt(id, 0) + add;
                }
                if (mode == "pilot") s["pilot"] = success ? s.GetInt("pilot", 0) + 1 : 0;
                s["last"] = success ? "pilot_ok" : "pilot_failed";
            }
        }
    }
}
