using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class FloorTiles
    {
        private const string SOURCE = "data/floor_catalog.json";
        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

        public static Dictionary<string, object> Catalog()
        {
            if (_cache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(JsonHelper.ReadDataFile(SOURCE));
                if (parsed is Dictionary<string, object>)
                {
                    _cache = parsed;
                }
            }
            return _cache;
        }

        public static List<string> Ids()
        {
            var outList = new List<string>();
            var types = Catalog().GetDict("types");
            if (types != null)
            {
                foreach (var key in types.Keys)
                {
                    outList.Add(key);
                }
            }
            return outList;
        }

        public static Dictionary<string, object> Spec(string floorId)
        {
            var types = Catalog().GetDict("types");
            if (types != null && types.ContainsKey(floorId))
            {
                return types[floorId] as Dictionary<string, object>;
            }
            return new Dictionary<string, object>();
        }

        public static string CellKey(Int2 c)
        {
            return $"{c.X},{c.Y}";
        }

        public static Int2 ParseKey(string k)
        {
            var parts = k.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y))
            {
                return new Int2(-9999, -9999);
            }
            return new Int2(x, y);
        }

        public static List<Int2> RectCells(Int2 a, Int2 b)
        {
            var outList = new List<Int2>();
            int x0 = Math.Min(a.X, b.X);
            int x1 = Math.Max(a.X, b.X);
            int y0 = Math.Min(a.Y, b.Y);
            int y1 = Math.Max(a.Y, b.Y);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    outList.Add(new Int2(x, y));
                }
            }
            return outList;
        }

        public static string FloorAt(Dictionary<string, object> d, Int2 c)
        {
            var floors = d.GetDict("floors");
            if (floors != null)
            {
                var k = CellKey(c);
                if (floors.ContainsKey(k))
                {
                    return floors[k].ToString();
                }
            }
            return "";
        }

        public static Dictionary<string, object> RoomFloorStats(Dictionary<string, object> d, List<object> cells)
        {
            int count = 0;
            double comfortSum = 0.0;
            int prestigeSum = 0;
            double noiseSum = 0.0;
            double heatSum = 0.0;
            foreach (var raw in cells)
            {
                Int2 c;
                if (raw is Int2)
                {
                    c = (Int2)raw;
                }
                else if (raw is List<object> && ((List<object>)raw).Count == 2)
                {
                    var list = (List<object>)raw;
                    if (int.TryParse(list[0].ToString(), out int x) && int.TryParse(list[1].ToString(), out int y))
                    {
                        c = new Int2(x, y);
                    }
                    else
                    {
                        continue;
                    }
                }
                else
                {
                    continue;
                }
                var fid = FloorAt(d, c);
                if (fid == "")
                {
                    continue;
                }
                var sp = Spec(fid);
                if (sp.Count == 0)
                {
                    continue;
                }
                count++;
                comfortSum += sp.GetDouble("comfort", 0.0);
                prestigeSum += sp.GetInt("prestige", 0);
                noiseSum += sp.GetDouble("noise_absorb", 0.0);
                heatSum += sp.GetDouble("heat_mod", 0.0);
            }
            if (count == 0)
            {
                return new Dictionary<string, object>
                {
                    { "comfort_avg", 0.0 },
                    { "prestige_sum", 0 },
                    { "noise_absorb_avg", 0.0 },
                    { "heat_mod_avg", 0.0 },
                    { "has_floor_count", 0 }
                };
            }
            return new Dictionary<string, object>
            {
                { "comfort_avg", comfortSum / count },
                { "prestige_sum", prestigeSum },
                { "noise_absorb_avg", noiseSum / count },
                { "heat_mod_avg", heatSum / count },
                { "has_floor_count", count }
            };
        }
    }
}
