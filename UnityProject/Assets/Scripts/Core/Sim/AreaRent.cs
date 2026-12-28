using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace SaaSGame.Core.Sim
{
    public class AreaRent
    {
        private const int RatePerM2 = 2;
        private static readonly FreeformWalls Walls = new FreeformWalls();

        public static bool IsEmptyLot(Dictionary<string, object> studio)
        {
            return studio.ContainsKey("empty_lot") && (bool)studio["empty_lot"];
        }

        public static Dictionary<string, object> Metrics(Dictionary<string, object> studio, object layoutCls)
        {
            var rooms = Walls.DetectRooms(studio, layoutCls);
            int totalM2 = 0;
            int isolatedM2 = 0;
            int prestigeTotal = 0;

            foreach (var room in rooms)
            {
                var area = Convert.ToInt32(room["area"]);
                totalM2 += area;
                if (room.ContainsKey("is_isolated_tech") && (bool)room["is_isolated_tech"])
                {
                    isolatedM2 += area;
                }
                prestigeTotal += Convert.ToInt32(room["prestige_score"]);
            }

            return new Dictionary<string, object>
            {
                { "empty_lot", IsEmptyLot(studio) },
                { "total_m2", totalM2 },
                { "isolated_m2", isolatedM2 },
                { "standard_m2", totalM2 - isolatedM2 },
                { "prestige_total", prestigeTotal },
                { "monthly_rent", totalM2 * RatePerM2 }
            };
        }

        public static Dictionary<string, object> PreviewAfterWall(Dictionary<string, object> studio, object layoutCls, string edgeKey, string wallType)
        {
            var spec = Walls.WallSpec(wallType);
            var before = Metrics(studio, layoutCls);
            var copy = new Dictionary<string, object>(studio);
            var wallsCopy = new Dictionary<string, object>(copy.ContainsKey("walls") ? copy["walls"] as Dictionary<string, object> : new Dictionary<string, object>());
            var existing = wallsCopy.ContainsKey(edgeKey) ? wallsCopy[edgeKey] : null;
            int cost = Convert.ToInt32(spec["cost"]);
            string kind = spec["kind"].ToString();

            if (existing != null)
            {
                var oldType = Walls.WallTypeFor(existing as Dictionary<string, object>);
                var oldCost = Convert.ToInt32(Walls.WallSpec(oldType)["cost"]);
                cost = Math.Max(0, cost - oldCost);
                wallsCopy[edgeKey] = new Dictionary<string, object>
                {
                    { "kind", kind },
                    { "type", wallType }
                };
            }
            else
            {
                wallsCopy[edgeKey] = new Dictionary<string, object>
                {
                    { "kind", kind },
                    { "type", wallType },
                    { "door", false }
                };
            }

            copy["walls"] = wallsCopy;
            var after = Metrics(copy, layoutCls);
            int totalM2 = Convert.ToInt32(after["total_m2"]);
            int monthlyRent = Convert.ToInt32(after["monthly_rent"]);

            return new Dictionary<string, object>
            {
                { "cost", cost },
                { "area_delta", totalM2 - Convert.ToInt32(before["total_m2"]) },
                { "total_m2", totalM2 },
                { "monthly_rent", monthlyRent },
                { "monthly_delta", monthlyRent - Convert.ToInt32(before["monthly_rent"]) },
                { "sound_pct", (int)Math.Round(Convert.ToDouble(spec["sound_insulation"]) * 100.0) },
                { "thermal_pct", (int)Math.Round(Convert.ToDouble(spec["thermal_insulation"]) * 100.0) },
                { "prestige", Convert.ToInt32(spec["prestige"]) }
            };
        }
    }

    // Assuming FreeformWalls class is defined elsewhere in the project
    public class FreeformWalls
    {
        public List<Dictionary<string, object>> DetectRooms(Dictionary<string, object> studio, object layoutCls)
        {
            // Implementation of DetectRooms method
            throw new NotImplementedException();
        }

        public Dictionary<string, object> WallSpec(string wallType)
        {
            // Implementation of WallSpec method
            throw new NotImplementedException();
        }

        public string WallTypeFor(Dictionary<string, object> wall)
        {
            // Implementation of WallTypeFor method
            throw new NotImplementedException();
        }
    }
}
