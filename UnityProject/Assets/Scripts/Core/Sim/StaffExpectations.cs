using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class StaffExpectations
    {
        public static readonly Dictionary<string, Dictionary<string, Dictionary<string, int>>> Profiles = new Dictionary<string, Dictionary<string, Dictionary<string, int>>>
        {
            ["sales"] = new Dictionary<string, Dictionary<string, int>>
            {
                ["junior"] = new Dictionary<string, int> { ["pc"] = 0, ["headset"] = 0 },
                ["mid"] = new Dictionary<string, int> { ["pc"] = 0, ["headset"] = 0, ["monitor"] = 0 },
                ["senior"] = new Dictionary<string, int> { ["pc"] = 1, ["monitor"] = 1, ["headset"] = 0 },
            },
            ["support"] = new Dictionary<string, Dictionary<string, int>>
            {
                ["junior"] = new Dictionary<string, int> { ["pc"] = 0, ["headset"] = 0 },
                ["mid"] = new Dictionary<string, int> { ["pc"] = 1, ["headset"] = 0, ["monitor"] = 1 },
                ["senior"] = new Dictionary<string, int> { ["pc"] = 1, ["headset"] = 0, ["monitor"] = 2 },
            },
            ["network"] = new Dictionary<string, Dictionary<string, int>>
            {
                ["junior"] = new Dictionary<string, int> { ["pc"] = 0, ["monitor"] = 0 },
                ["mid"] = new Dictionary<string, int> { ["pc"] = 1, ["monitor"] = 1, ["lamp"] = 0 },
                ["senior"] = new Dictionary<string, int> { ["pc"] = 2, ["monitor"] = 2, ["headset"] = 0 },
            },
            ["dev"] = new Dictionary<string, Dictionary<string, int>>
            {
                ["junior"] = new Dictionary<string, int> { ["pc"] = 0, ["monitor"] = 0 },
                ["mid"] = new Dictionary<string, int> { ["pc"] = 1, ["monitor"] = 1 },
                ["senior"] = new Dictionary<string, int> { ["pc"] = 2, ["monitor"] = 2, ["lamp"] = 0 },
            },
            ["systems"] = new Dictionary<string, Dictionary<string, int>>
            {
                ["junior"] = new Dictionary<string, int> { ["pc"] = 0, ["headset"] = 0 },
                ["mid"] = new Dictionary<string, int> { ["pc"] = 1, ["headset"] = 0 },
                ["senior"] = new Dictionary<string, int> { ["pc"] = 1, ["headset"] = 0, ["monitor"] = 1 },
            },
        };

        private static readonly string[] Bands = { "junior", "mid", "senior", "lead" };

        public static string Level(Dictionary<string, object> member)
        {
            int years = member.GetInt("years", 0);
            int band = years >= 7 ? 2 : (years >= 3 ? 1 : 0);
            int idx = MathHelpers.Clampi(band + member.GetInt("promotion", 0), 0, Bands.Length - 1);
            return Bands[idx];
        }

        public static Dictionary<string, int> Requirements(string role, string band)
        {
            var need = new Dictionary<string, int>();
            string lookup = band == "lead" ? "senior" : band;
            if (Profiles.TryGetValue(role, out var roleMap) && roleMap.TryGetValue(lookup, out var reqs))
            {
                foreach (var kv in reqs) need[kv.Key] = kv.Value;
            }
            if (band == "lead")
            {
                need["monitor"] = 2;
                need["lamp"] = 0;
            }
            return need;
        }

        public static Dictionary<string, object> Measure(Dictionary<string, object> sim, Dictionary<string, object> member, string deskId)
        {
            string band = Level(member);
            var need = Requirements(member.GetString("role", ""), band);
            var d = sim.GetDict("studio");
            var desk = d.GetDict("items").GetDict(deskId);
            var actual = new Dictionary<string, int>();
            if (desk.GetString("kind", "") == "desk")
            {
                actual = StudioLayout.Parts(d, deskId);
                var pc = StudioLayout.Computer(d, deskId);
                if (!pc.IsEmpty()) actual["pc"] = pc.GetInt("tier", 0);
            }
            var missing = new List<object>();
            double earned = 0.0;
            foreach (var kv in need)
            {
                int tier = kv.Value;
                int have = actual.TryGetValue(kv.Key, out int h) ? h : -1;
                earned += Math.Clamp((double)(have + 1) / (tier + 1), 0.0, 1.0);
                if (have < tier)
                    missing.Add(new Dictionary<string, object> { ["kind"] = kv.Key, ["tier"] = tier });
            }
            double coverage = need.Count > 0 ? earned / need.Count : 1.0;
            var needOut = new Dictionary<string, object>();
            foreach (var kv in need) needOut[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                ["required"] = needOut,
                ["missing"] = missing,
                ["coverage"] = coverage,
                ["level"] = band,
                ["satisfaction"] = 100.0 * coverage,
                ["factor"] = 0.94 + (1.02 - 0.94) * coverage,
            };
        }
    }
}
