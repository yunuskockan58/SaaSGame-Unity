using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class StaffTraits
    {
        public static readonly List<string> Pool = new List<string> { "calm", "coffee_lover", "night_owl", "noise_sensitive", "meticulous" };
        public static readonly List<string> SalesPool = new List<string> { "coffee_lover", "night_owl", "calm", "noise_sensitive" };
        public static readonly Dictionary<string, int> Offset = new Dictionary<string, int>
        {
            { "systems", 0 }, { "dev", 2 }, { "support", 4 }, { "network", 1 }, { "sales", 3 }
        };
        public static Dictionary<string, object> Catalog = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/traits_catalog.json"));

        public static string ForCandidate(string role, int roundNo, int option, int years)
        {
            var off = Offset[role];
            var seedNo = off + roundNo * 2;
            if (years >= 6 && (roundNo + off) % 3 == 0) return "mentor";
            if (role == "sales") return SalesPool[(Offset["sales"] + roundNo + option) % SalesPool.Count];
            return Pool[(seedNo + option) % Pool.Count];
        }

        public static double TaskRate(string personality, string task, int stage = -1)
        {
            if (personality != "meticulous") return 1.0;
            var spec = Catalog.GetDict("meticulous");
            if (task == "support" || (task == "project" && stage == 4)) return spec.GetDouble("specialty", 1.0);
            return task == "project" ? spec.GetDouble("project", 1.0) : 1.0;
        }

        public static double Strain(string personality, double amount)
        {
            return personality == "calm" && amount > 0
                ? amount * Catalog.GetDict("calm").GetDouble("stress", 1.0)
                : amount;
        }

        public static void Penalty(Dictionary<string, object> needs, string personality, double energy, double stress, bool incident)
        {
            var factor = personality == "night_owl" ? Catalog.GetDict("night_owl").GetDouble("penalty", 1.0) : 1.0;
            needs["energy"] = Math.Max(0.0, needs.GetDouble("energy", 0.0) - energy * factor);
            needs["stress"] = Math.Min(100.0, needs.GetDouble("stress", 0.0) + (incident ? Strain(personality, stress) : stress) * factor);
        }
    }
}
