using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Office
{
    public class EquipmentRules
    {
        public static readonly string CatalogPath = "Data/studio_catalog.json";
        public static readonly List<string> GlassWallTypes = new List<string> { "office_glass", "office_half_glass" };
        public static readonly List<Int2> Directions = new List<Int2>
        {
            new Int2(-1, 0),
            new Int2(1, 0),
            new Int2(0, -1),
            new Int2(0, 1)
        };

        private static Dictionary<string, object> _catalogCache = new Dictionary<string, object>();

        private static Dictionary<string, object> Assets()
        {
            if (_catalogCache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(JsonHelper.ReadDataFile(CatalogPath));
                if (parsed is Dictionary<string, object>)
                {
                    _catalogCache = parsed;
                }
            }

            var assets = _catalogCache.GetOrDefault("assets", new Dictionary<string, object>());
            return assets as Dictionary<string, object>;
        }

        public static Dictionary<string, object> ItemSpec(string kind)
        {
            var assets = Assets();
            var spec = assets.GetOrDefault(kind, new Dictionary<string, object>());
            return spec as Dictionary<string, object>;
        }

        public static Dictionary<string, object> ItemBuff(string kind)
        {
            var b = ItemSpec(kind).GetOrDefault("buff", new Dictionary<string, object>());
            return b as Dictionary<string, object>;
        }

        public static bool RequiresWallMount(string kind, int tier = 0)
        {
            if (kind == "ac")
            {
                return tier == 0;
            }
            return ItemSpec(kind).GetString("mount", "") == "wall";
        }

        /// <summary>Wall a hanging item uses, as the direction from its cell to that wall. Prefers the wall behind the chosen rotation; walls with a door or a window do not count. Zero when there is none.</summary>
        public static Int2 WallSide(Dictionary<string, object> d, Dictionary<string, object> item)
        {
            var pos = StudioLayout.Footprint(item).Position;
            var cell = new Int2(pos.X, pos.Y);
            var walls = d.GetDict("walls");
            var rooms = StudioLayout.AllRooms(d);
            var rot = Math.Abs(item.GetInt("rot", 0)) % 4;
            var behind = new[] { new Int2(0, -1), new Int2(-1, 0), new Int2(0, 1), new Int2(1, 0) };
            for (var i = 0; i < 4; i++)
            {
                var dir = behind[(rot + i) % 4];
                var next = cell + dir;
                var edge = FreeformWalls.EdgeBetween(cell, next);
                if (edge != "" && walls.ContainsKey(edge))
                {
                    var wall = walls.GetDict(edge);
                    if (wall.GetBool("door", false) || wall.GetBool("window", false)) continue;
                    return dir;
                }
                var opening = false;
                foreach (var room in rooms)
                {
                    var rect = StudioLayout.Rect(room.GetList("rect"));
                    if (rect.Contains(cell) == rect.Contains(next)) continue;
                    Int2 door = StudioLayout.RoomDoor(room), outside = StudioLayout.RoomDoorOutside(room);
                    if ((cell != door || next != outside) && (cell != outside || next != door)) return dir;
                    opening = true;
                }
                if (opening) continue;
                if (!d.GetBool("empty_lot", false) && !StudioLayout.WorkFloor(d, next)) return dir;
            }
            return new Int2(0, 0);
        }

        /// <summary>True when something hangs on a wall that differs between the two layouts (wall gone, or a door or window in its place).</summary>
        public static bool HangingItemLosesWall(Dictionary<string, object> before, Dictionary<string, object> after)
        {
            foreach (var kv in after.GetDict("items"))
            {
                if (kv.Value is not Dictionary<string, object> item) continue;
                if (!StudioLayout.WallHung(item)) continue;
                if (WallSide(before, item) != WallSide(after, item)) return true;
            }
            return false;
        }

        private static bool InGlassEnclosedRoom(Dictionary<string, object> d, Rect2i f, object layoutCls)
        {
            if (layoutCls == null || !f.HasArea())
            {
                return false;
            }

            var rawWalls = d.GetOrDefault("walls", new Dictionary<string, object>());
            if (!(rawWalls is Dictionary<string, object>) || (rawWalls as Dictionary<string, object>).Count == 0)
            {
                return false;
            }

            var walls = rawWalls as Dictionary<string, object>;
            var rm = FreeformWalls.RoomEnclosing(d, f, layoutCls);
            if (rm.Count == 0)
            {
                return false;
            }

            var cm = rm.GetOrDefault("cell_map", new Dictionary<string, object>()) as Dictionary<string, object>;
            var cells = rm.GetOrDefault("cells", new List<object>()) as List<object>;

            foreach (var rawC in cells)
            {
                if (!(rawC is Int2))
                {
                    continue;
                }

                var cur = (Int2)rawC;
                foreach (var dir in Directions)
                {
                    var n = cur + dir;
                    if (cm.ContainsKey(n.ToString()))
                    {
                        continue;
                    }

                    var ek = FreeformWalls.EdgeKey(dir.ToString(), cur.X, cur.Y);
                    if (ek == "" || !walls.ContainsKey(ek))
                    {
                        continue;
                    }

                    var w = walls[ek] as Dictionary<string, object>;
                    if (GlassWallTypes.Contains(FreeformWalls.WallTypeFor(w)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static Dictionary<string, object> BuffSummary(Dictionary<string, object> d, object layoutCls = null)
        {
            int workPct = 0;
            int workCap = 24;
            int supportPct = 0;
            int supportCap = 20;
            int stressPct = 0;
            int stressCap = 12;
            int fatiguePct = 0;
            int fatigueCap = 12;
            int comfortBonus = 0;
            int prestigeBonus = 0;
            int breakPct = 0;
            int restPct = 0;

            var items = d.GetOrDefault("items", new Dictionary<string, object>()) as Dictionary<string, object>;
            if (items != null)
            {
                foreach (var key in items.Keys)
                {
                    var item = items[key];
                    if (!(item is Dictionary<string, object>))
                    {
                        continue;
                    }

                    var kind = (item as Dictionary<string, object>).GetString("kind", "");
                    var b = ItemBuff(kind);
                    if (b.Count == 0)
                    {
                        continue;
                    }

                    if (b.ContainsKey("work_speed_pct"))
                    {
                        workPct += b.GetInt("work_speed_pct", 0);
                        if (b.ContainsKey("cap_pct"))
                        {
                            workCap = b.GetInt("cap_pct", workCap);
                        }
                    }

                    if (b.ContainsKey("support_speed_pct"))
                    {
                        supportPct += b.GetInt("support_speed_pct", 0);
                        if (b.ContainsKey("cap_pct"))
                        {
                            supportCap = b.GetInt("cap_pct", supportCap);
                        }
                    }

                    if (b.ContainsKey("stress_relief_pct"))
                    {
                        stressPct += b.GetInt("stress_relief_pct", 0);
                        if (b.ContainsKey("cap_pct"))
                        {
                            stressCap = b.GetInt("cap_pct", stressCap);
                        }
                    }

                    if (b.ContainsKey("fatigue_relief_pct"))
                    {
                        fatiguePct += b.GetInt("fatigue_relief_pct", 0);
                        if (b.ContainsKey("cap_pct"))
                        {
                            fatigueCap = b.GetInt("cap_pct", fatigueCap);
                        }
                    }

                    if (b.ContainsKey("comfort"))
                    {
                        comfortBonus += b.GetInt("comfort", 0);
                    }

                    if (b.ContainsKey("prestige"))
                    {
                        prestigeBonus += b.GetInt("prestige", 0);
                        var glassBonus = b.GetInt("glass_bonus_prestige", 0);
                        if (glassBonus > 0 && kind == "meeting" && layoutCls != null)
                        {
                            var fpMethod = (layoutCls as Type)?.GetMethod("Footprint") ?? layoutCls.GetType().GetMethod("Footprint");
                            var fpTarget = layoutCls is Type ? null : layoutCls;
                            var rawF = fpMethod?.Invoke(fpTarget, new object[] { item });
                            if (rawF is Rect2i f && InGlassEnclosedRoom(d, f, layoutCls))
                            {
                                prestigeBonus += glassBonus;
                            }
                        }
                    }

                    if (b.ContainsKey("break_recovery_pct"))
                    {
                        breakPct += b.GetInt("break_recovery_pct", 0);
                    }

                    if (b.ContainsKey("rest_recovery_pct"))
                    {
                        restPct += b.GetInt("rest_recovery_pct", 0);
                    }
                }
            }

            workPct = (int)MathHelpers.Clamp(workPct, 0, workCap);
            supportPct = (int)MathHelpers.Clamp(supportPct, 0, supportCap);
            stressPct = (int)MathHelpers.Clamp(stressPct, 0, stressCap);
            fatiguePct = (int)MathHelpers.Clamp(fatiguePct, 0, fatigueCap);

            return new Dictionary<string, object>
            {
                { "work_speed_mult", 1.0 + (double)workPct / 100.0 },
                { "support_speed_mult", 1.0 + (double)supportPct / 100.0 },
                { "stress_relief_pct", stressPct },
                { "fatigue_relief_pct", fatiguePct },
                { "comfort_bonus", comfortBonus },
                { "prestige_bonus", prestigeBonus },
                { "break_recovery_pct", breakPct },
                { "rest_recovery_pct", restPct }
            };
        }

        public static string ItemBadgeTr(string kind, int tier = 0)
        {
            switch (kind)
            {
                case "ac":
                    return tier == 0 ? "Duvara Monte · Soğutma" : "Ayaklı · Soğutma";
                case "project_board":
                    return "İş Hızı +%8";
                case "ops_kiosk":
                    return "Destek +%10";
                case "plant":
                    return "Stres -%3 · Konfor";
                case "floor_lamp":
                    return "Akşam ışığı · Geniş alan";
                case "wall_lamp":
                    return "Akşam ışığı · Yakın çevre";
                case "painting":
                case "rug":
                case "bookshelf":
                    return "Dekor · Yakındaki masalar";
                case "kitchen":
                    return "Yemek · Açlığı hızlı giderir";
                case "toilet":
                    return "Tuvalet · Stresi azaltır";
                case "meeting":
                    return "Prestij +2";
                case "coffee":
                    return "Mola Toparlama +%15";
                case "snack":
                    return "Mola Toparlama +%15";
                case "sofa":
                    return "Dinlenme +%20";
                default:
                    return "";
            }
        }
    }
}
