using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class ManagementShift
    {
        public static Dictionary<string, object> Cfg = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/management_devices.json"));

        public static bool Eligible(int phase, Dictionary<string, object> goal, Dictionary<string, object> site)
        {
            return phase == 43
                && goal.GetInt("status", 0) == 1
                && goal.GetBool("inc", false)
                && site.GetInt("room", 0) == 2
                && site.GetString("location", "") == "annex";
        }

        public static Dictionary<string, object> Begin(Dictionary<string, object> goal, bool sys)
        {
            return new Dictionary<string, object>
            {
                { "room", Cfg.GetOrDefault("room") },
                { "device", Cfg.GetOrDefault("cooler") },
                { "host", Cfg.GetOrDefault("server") },
                { "client", goal.GetString("inc_id", "") },
                { "fee", goal.GetInt("inc_fee", 0) },
                { "tech", sys },
                { "cash0", goal.GetInt("cash", 0) },
                { "temp", Cfg.GetInt("ambient", 22) },
                { "elapsed", 0 },
                { "hot", 0 },
                { "mode", "normal" },
                { "founder", 0 },
                { "technician", 0 },
                { "affected", false },
                { "closed", false },
                { "log", new List<object>() }
            };
        }

        public static int Delta(Dictionary<string, object> s)
        {
            if (!s.GetBool("closed", false)) return 0;
            var fee = s.GetInt("fee", 0);
            var credit = Cfg.GetInt("credit", 0);
            return fee - Math.Min(credit, fee) * (s.GetBool("affected", false) ? 1 : 0);
        }

        public static bool Step(Dictionary<string, object> s, string a)
        {
            if (s.Count == 0 || s.GetBool("closed", false)) return false;
            var log = s.GetList("log");
            if (log.Count >= 20) return false;

            switch (a)
            {
                case "advance":
                case "founder":
                case "tech":
                case "off":
                case "on":
                {
                    var elapsed = s.GetInt("elapsed", 0);
                    if (elapsed >= Cfg.GetInt("hours", 0)) return false;
                    var mode = s.GetString("mode", "normal");
                    if (a == "founder" || a == "tech")
                    {
                        if (mode != "fault" || (a == "tech" && !s.GetBool("tech", false))) return false;
                        mode = "repaired";
                        s["founder"] = s.GetInt("founder", 0) + (a == "founder" ? 1 : 0);
                        s["technician"] = s.GetInt("technician", 0) + (a == "tech" ? 1 : 0);
                    }
                    if (a == "off")
                    {
                        if (mode != "normal" && mode != "repaired") return false;
                        mode = "off";
                    }
                    if (a == "on")
                    {
                        if (mode != "off") return false;
                        mode = (s.GetInt("founder", 0) + s.GetInt("technician", 0) > 0) ? "repaired" : "normal";
                    }
                    elapsed += 1;
                    s["elapsed"] = elapsed;
                    if (elapsed == 2) mode = "fault";
                    s["mode"] = mode;

                    var equipment = Cfg.GetDict("equipment");
                    var cooling = (mode == "normal" || mode == "repaired")
                        ? equipment.GetDict(s.GetString("device", "")).GetInt("cooling", 0)
                        : 0;
                    var server = equipment.GetDict(s.GetString("host", ""));
                    var loadUnits = Math.Min(server.GetInt("slots", 0), string.IsNullOrEmpty(s.GetString("client", "")) ? 0 : 1);
                    var heat = server.GetInt("idle_heat", 0) + loadUnits * server.GetInt("heat_per_active_service", 0);
                    var temp = Math.Max(Cfg.GetInt("ambient", 22), s.GetInt("temp", 22) + heat - cooling);
                    s["temp"] = temp;
                    var hot = temp >= Cfg.GetInt("limit", 30) ? s.GetInt("hot", 0) + 1 : 0;
                    s["hot"] = hot;
                    if (hot >= Cfg.GetInt("grace", 1)) s["affected"] = true;
                    break;
                }
                case "close":
                    if (s.GetInt("elapsed", 0) != Cfg.GetInt("hours", 0)) return false;
                    s["closed"] = true;
                    break;
                default:
                    return false;
            }
            log.Add(a);
            return true;
        }

        public static bool Valid(Dictionary<string, object> s, Dictionary<string, object> goal, bool sys, int cash)
        {
            if (!s.TryGetValue("log", out var logObj) || logObj is not List<object> log || log.Count > 20) return false;
            var d = Begin(goal, sys);
            foreach (var a in log)
            {
                if (a is not string aStr || !Step(d, aStr)) return false;
            }
            return Same(d, s, cash, goal);
        }

        private static bool Same(Dictionary<string, object> d, Dictionary<string, object> s, int cash, Dictionary<string, object> goal)
        {
            if (d.Count != s.Count) return false;
            foreach (var kv in d)
            {
                if (!s.TryGetValue(kv.Key, out var actual)) return false;
                if (kv.Value is int or long or float or double && actual is int or long or float or double)
                {
                    if (!MathHelpers.IsEqualApprox(Convert.ToDouble(kv.Value), Convert.ToDouble(actual), 1e-9))
                        return false;
                }
                else if (kv.Value is List<object> la && actual is List<object> lb)
                {
                    if (!GuidedStaff.Equal(la, lb)) return false;
                }
                else if (!Equals(kv.Value, actual))
                {
                    return false;
                }
            }
            return cash == goal.GetInt("cash", 0) + Delta(d);
        }
    }
}
