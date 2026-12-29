using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class AreaRent
    {
        public const int RatePerM2 = 2;

        public static bool IsEmptyLot(object studio)
            => studio is Dictionary<string, object> dict && dict.GetBool("empty_lot", false);

        public static Dictionary<string, object> Metrics(Dictionary<string, object> studio, object layoutCls)
        {
            var rooms = FreeformWalls.DetectRooms(studio, layoutCls);
            var totalM2 = 0;
            var isolatedM2 = 0;
            var prestigeTotal = 0;
            foreach (var rm in rooms)
            {
                var area = rm.GetInt("area", 0);
                totalM2 += area;
                if (rm.GetBool("is_isolated_tech", false))
                    isolatedM2 += area;
                prestigeTotal += rm.GetInt("prestige_score", 0);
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
            var spec = FreeformWalls.WallSpec(wallType);
            var before = Metrics(studio, layoutCls);
            var copy = new Dictionary<string, object>(studio);
            var wallsCopy = studio.GetDict("walls").Duplicate(true);
            var cost = spec.GetInt("cost", 25);
            var kind = spec.GetString("kind", "office");
            if (wallsCopy.TryGetValue(edgeKey, out var exObj) && exObj is Dictionary<string, object> existing)
            {
                var oldType = FreeformWalls.WallTypeFor(existing);
                var oldCost = FreeformWalls.WallSpec(oldType).GetInt("cost", 25);
                cost = Math.Max(0, cost - oldCost);
                existing["kind"] = kind;
                existing["type"] = wallType;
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
            var totalM2 = after.GetInt("total_m2", 0);
            var monthlyRent = after.GetInt("monthly_rent", 0);
            return new Dictionary<string, object>
            {
                { "cost", cost },
                { "area_delta", totalM2 - before.GetInt("total_m2", 0) },
                { "total_m2", totalM2 },
                { "monthly_rent", monthlyRent },
                { "monthly_delta", monthlyRent - before.GetInt("monthly_rent", 0) },
                { "sound_pct", (int)Math.Round(spec.GetDouble("sound_insulation", 0.25) * 100.0) },
                { "thermal_pct", (int)Math.Round(spec.GetDouble("thermal_insulation", 0.20) * 100.0) },
                { "prestige", spec.GetInt("prestige", 0) }
            };
        }
    }
}
