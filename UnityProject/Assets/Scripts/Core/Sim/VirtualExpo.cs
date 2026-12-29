using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class VirtualExpo
    {
        private static Dictionary<string, object> _c;
        public static Dictionary<string, object> C
        {
            get
            {
                if (_c == null) _c = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/expo_catalog.json"));
                return _c;
            }
        }

        public static Dictionary<string, object> Begin(Dictionary<string, object> market)
        {
            bool closed = market.GetInt("period", 0) >= C.GetInt("cutoff_period", 0);
            return new Dictionary<string, object>
            {
                ["id"] = C.GetString("id", ""),
                ["decision"] = closed ? "skip" : "",
                ["result"] = closed ? "skipped" : "",
                ["settled"] = closed,
                ["announced"] = C.GetInt("announcement", 0),
                ["event"] = C.GetInt("event", 0),
                ["prepared"] = 0,
                ["evidence"] = new List<object>(),
                ["fee"] = 0,
                ["score"] = 0,
                ["competitor_score"] = C.GetDict("competitor").GetInt("score", 0),
                ["lead"] = false,
                ["issued"] = false,
            };
        }

        public static bool PrototypeReady(Dictionary<string, object> team)
        {
            var l = team.GetDict("lab");
            return l.GetInt("research", 0) >= VirtualLab.Hours
                && l.GetDict("vm").Count >= 2
                && l.GetInt("test", 0) >= VirtualLab.SlaWindow;
        }

        public static int Handbook(Dictionary<string, object> team)
        {
            var lab = team.GetDict("lab");
            if (lab.GetString("mode", "") != "ready" || !PrototypeReady(team)) return 0;
            int valid = 0;
            var all = new List<int>(VirtualLab.Overhead);
            foreach (var kv in lab.GetDict("vm"))
            {
                var quota = VirtualLab.Vector(kv.Key, kv.Value?.ToString() ?? "");
                for (int i = 0; i < 3; i++) all[i] += quota[i];
                valid += 1;
            }
            if (valid < 2) return 0;
            var rackCap = HostRoom.HOSTS.GetList("rack");
            for (int i = 0; i < 3; i++)
                if (all[i] > Convert.ToInt32(rackCap[i])) return 0;
            return 6 + Math.Min(2, valid);
        }

        public static string Reason(Dictionary<string, object> e, Dictionary<string, object> team, string a, int cash)
        {
            if (e.IsEmpty()) return "expo_locked";
            if (e.GetBool("settled", false) || team.GetDict("market").GetInt("period", 0) >= C.GetInt("cutoff_period", 0))
                return "expo_cutoff";
            if (e.GetString("decision", "") != "") return "expo_chosen";
            switch (a)
            {
                case "expo_skip": return "";
                case "expo_try":
                    if (!PrototypeReady(team)) return "expo_proto_needed";
                    return cash >= C.GetDict("prototype").GetInt("fee", 0) ? "" : "cash";
                case "expo_demo":
                    if (!PrototypeReady(team) || e.GetInt("prepared", 0) < C.GetDict("demo").GetInt("hours", 0) || Handbook(team) == 0)
                        return "expo_demo_needed";
                    return cash >= C.GetDict("demo").GetInt("fee", 0) ? "" : "cash";
            }
            return "unknown";
        }

        public static int Pick(Dictionary<string, object> e, string a)
        {
            switch (a)
            {
                case "expo_skip": e["decision"] = "skip"; break;
                case "expo_try":
                    e["decision"] = "prototype";
                    e["fee"] = C.GetDict("prototype").GetInt("fee", 0);
                    break;
                case "expo_demo":
                    e["decision"] = "demo";
                    e["fee"] = C.GetDict("demo").GetInt("fee", 0);
                    break;
            }
            return e.GetInt("fee", 0);
        }

        public static bool AllowedPrep(Dictionary<string, object> e, Dictionary<string, object> team)
        {
            return !e.IsEmpty()
                && !e.GetBool("settled", false)
                && e.GetString("decision", "") == ""
                && e.GetInt("prepared", 0) < C.GetDict("demo").GetInt("hours", 0)
                && team.GetDict("market").GetInt("period", 0) < C.GetInt("cutoff_period", 0)
                && Handbook(team) > 0;
        }

        public static bool Prepare(Dictionary<string, object> e, Dictionary<string, object> team)
        {
            if (!AllowedPrep(e, team)) return false;
            var market = team.GetDict("market");
            e["prepared"] = e.GetInt("prepared", 0) + 1;
            e.GetList("evidence").Add(new Dictionary<string, object>
            {
                ["period"] = market.GetInt("period", 0),
                ["hour"] = market.GetInt("hour", 0),
                ["synthetic"] = true,
                ["score"] = Handbook(team),
            });
            return true;
        }

        public static void Resolve(Dictionary<string, object> e, Dictionary<string, object> team)
        {
            if (e.GetBool("settled", false) || team.GetDict("market").GetInt("period", 0) < C.GetInt("cutoff_period", 0))
                return;
            e["settled"] = true;
            switch (e.GetString("decision", ""))
            {
                case "demo":
                {
                    var ev = e.GetList("evidence");
                    int lastScore = ev.Count > 0 && ev[ev.Count - 1] is Dictionary<string, object> d ? d.GetInt("score", 0) : 0;
                    int score = lastScore + 1;
                    e["score"] = score;
                    var demo = C.GetDict("demo");
                    bool verified = e.GetInt("prepared", 0) >= demo.GetInt("hours", 0) && score >= demo.GetInt("pass", 0);
                    string res = verified ? (score > e.GetInt("competitor_score", 0) ? "verified" : "outscored") : "limited";
                    e["result"] = res;
                    e["issued"] = res == "verified";
                    e["lead"] = res == "verified";
                    break;
                }
                case "prototype":
                    e["score"] = C.GetDict("prototype").GetInt("score", 0);
                    e["result"] = "limited";
                    break;
                default:
                    e["decision"] = "skip";
                    e["result"] = "skipped";
                    break;
            }
        }
    }
}
