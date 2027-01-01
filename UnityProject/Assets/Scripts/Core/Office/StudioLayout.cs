using System;
using System.Collections.Generic;
using System.Numerics;

namespace SaaSGame.Core.Office
{
    public class StudioLayout
    {
        public static readonly Dictionary<string, object> C = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/studio_catalog.json"));
        public static readonly RectInt EMPTY_LOT_RECT = new RectInt(-20, -20, 52, 46);
        public static readonly int MAX_PLAYER_ACTIONS = 1200;
        public static readonly int MAX_LOG = 1232;
        private static int _navRev = 0;
        public static int NavRev { get => _navRev; set => _navRev = value; }

        public static bool WingPos(Dictionary<string, object> d, object pos)
            => pos is List<object> p && p.Count == 2 && d.GetInt("scope", 0) == 1 && WorkFloor(d, Two(p));

        public static bool PlotPos(Dictionary<string, object> d, object pos)
            => pos is List<object> p && p.Count == 2 && d.GetBool("empty_lot", false) && EMPTY_LOT_RECT.Contains(Two(p));

        public static Dictionary<string, object> Seed()
        {
            return new Dictionary<string, object>
            {
                { "room", new List<object>() },
                { "items", new Dictionary<string, object>() },
                { "next", 1 },
                { "log", new List<object>() }
            };
        }

        public static Dictionary<string, object> Draft(Dictionary<string, object> source)
        {
            var copy = new Dictionary<string, object>(source);
            copy["items"] = DeepCopyDict((Dictionary<string, object>)source["items"]);
            copy["log"] = new List<object>((List<object>)source["log"]);

            foreach (var key in new List<string> { "depot", "asset_meta", "templates", "desk_slots", "rooms", "walls", "floors" })
            {
                if (source.ContainsKey(key) && source[key] is Dictionary<string, object> sub)
                {
                    copy[key] = DeepCopyDict(sub);
                }
            }

            return copy;
        }

        public static Vector2Int Cell(Vector3 w)
        {
            var origin = C.GetList("origin");
            var ox = origin.Count > 0 ? Convert.ToDouble(origin[0]) : 0.0;
            var oy = origin.Count > 1 ? Convert.ToDouble(origin[1]) : 0.0;
            var cs = C.GetDouble("cell", 0.48);
            return new Vector2Int((int)Math.Floor((w.X - ox) / cs), (int)Math.Floor((w.Z - oy) / cs));
        }

        public static Vector3 Ground(Vector2Int c) => Ground(new Vector2(c.X, c.Y));

        public static Vector3 Ground(Vector2 c)
        {
            var origin = C.GetList("origin");
            var ox = origin.Count > 0 ? Convert.ToSingle(origin[0]) : 0f;
            var oy = origin.Count > 1 ? Convert.ToSingle(origin[1]) : 0f;
            var cs = (float)C.GetDouble("cell", 0.48);
            return new Vector3(ox + c.X * cs, 0f, oy + c.Y * cs);
        }

        public static Vector2Int Two(List<object> a)
        {
            return new Vector2Int(Convert.ToInt32(a[0]), Convert.ToInt32(a[1]));
        }

        public static RectInt Rect(List<object> a)
        {
            return a.Count == 4 ? new RectInt(Two(a.GetRange(0, 2)), Two(a.GetRange(2, 2))) : new RectInt();
        }

        public static RectInt Bounds()
        {
            return new RectInt(Vector2Int.Zero, Two(C.GetList("grid")));
        }

        public static bool WorkFloor(Dictionary<string, object> d, Vector2Int c)
        {
            if (d.GetBool("empty_lot", false))
            {
                return EMPTY_LOT_RECT.Contains(c);
            }
            if (Bounds().Contains(c))
            {
                return true;
            }
            if (d.GetInt("scope", 0) == 1)
            {
                return Rect(C.GetDict("regions").GetList("office")).Contains(c) || (d.GetBool("annex_floor", false) && Rect(C.GetDict("regions").GetList("annex")).Contains(c));
            }
            if (!d.GetBool("open_floor", false))
            {
                return false;
            }
            return new RectInt(new Vector2Int(0, -9), new Vector2Int(4, 9)).Contains(c) || new RectInt(new Vector2Int(9, -4), new Vector2Int(2, 4)).Contains(c);
        }

        public static Vector2Int Door(RectInt r)
        {
            return new Vector2Int(r.Position.X + r.Size.X / 2, r.Position.Y);
        }

        public static readonly List<string> DOOR_SIDES = new List<string> { "north", "east", "south", "west" };

        public static Vector2Int DoorOutward(string side)
        {
            switch (side)
            {
                case "east": return new Vector2Int(1, 0);
                case "south": return new Vector2Int(0, 1);
                case "west": return new Vector2Int(-1, 0);
                default: return new Vector2Int(0, -1);
            }
        }

        public static Vector2Int DoorForSide(RectInt r, string side = "north")
        {
            switch (side)
            {
                case "east": return new Vector2Int(r.Position.X + r.Size.X - 1, r.Position.Y + r.Size.Y / 2);
                case "south": return new Vector2Int(r.Position.X + r.Size.X / 2, r.Position.Y + r.Size.Y - 1);
                case "west": return new Vector2Int(r.Position.X, r.Position.Y + r.Size.Y / 2);
                default: return new Vector2Int(r.Position.X + r.Size.X / 2, r.Position.Y);
            }
        }

        public static string RoomDoorSide(Dictionary<string, object> rm)
        {
            var s = rm.GetString("door_side", "");
            if (DOOR_SIDES.Contains(s))
            {
                return s;
            }
            var r = Rect(rm.GetList("rect"));
            var dp = rm.GetList("door");
            if (r.area > 0 && dp != null && dp.Count == 2)
            {
                var dr = Two(dp);
                if (dr.X == r.Position.X + r.Size.X - 1 && dr.Y > r.Position.Y && dr.Y < r.Position.Y + r.Size.Y - 1)
                {
                    return "east";
                }
                if (dr.Y == r.Position.Y + r.Size.Y - 1)
                {
                    return "south";
                }
                if (dr.X == r.Position.X && dr.Y > r.Position.Y && dr.Y < r.Position.Y + r.Size.Y - 1)
                {
                    return "west";
                }
            }
            return "north";
        }

        public static Vector2Int RoomDoorOutside(Dictionary<string, object> rm)
        {
            return RoomDoor(rm) + DoorOutward(RoomDoorSide(rm));
        }

        private static string _ActionDoorSide(Dictionary<string, object> a, string fallback = "north")
        {
            if (a.ContainsKey("door_side"))
            {
                var s = a.GetString("door_side", "");
                return DOOR_SIDES.Contains(s) ? s : "";
            }
            return fallback;
        }

        public static readonly List<string> ROOM_KINDS = new List<string> { "server", "office" };

        public static Vector2Int RoomDoor(Dictionary<string, object> rm)
        {
            var dp = rm.GetList("door");
            if (dp != null && dp.Count == 2)
            {
                return Two(dp);
            }
            var s = rm.GetString("door_side", "north");
            return DoorForSide(Rect(rm.GetList("rect")), DOOR_SIDES.Contains(s) ? s : "north");
        }

        private static Dictionary<string, object> _NormalizeRoom(Dictionary<string, object> raw, string fallbackId = "")
        {
            var r = Rect(raw.GetList("rect"));
            if (r.area <= 0)
            {
                return new Dictionary<string, object>();
            }
            var id = raw.GetString("id", fallbackId);
            var kind = raw.GetString("kind", "server");
            if (!ROOM_KINDS.Contains(kind))
            {
                kind = "server";
            }
            var dr = RoomDoor(raw);
            var output = new Dictionary<string, object>
            {
                { "id", id },
                { "kind", kind },
                { "rect", new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y } },
                { "door", new List<object> { dr.X, dr.Y } }
            };
            var s = RoomDoorSide(raw);
            if (s != "north")
            {
                output["door_side"] = s;
            }
            return output;
        }

        public static List<Dictionary<string, object>> AllRooms(Dictionary<string, object> d)
        {
            var output = new List<Dictionary<string, object>>();
            var seen = new Dictionary<string, bool>();
            var legacy = Rect(d.GetList("room"));
            if (legacy.area > 0)
            {
                var lside = d.GetString("room_door_side", "north");
                if (!DOOR_SIDES.Contains(lside))
                {
                    lside = "north";
                }
                var ldr = DoorForSide(legacy, lside);
                var lrm = new Dictionary<string, object>
                {
                    { "id", "legacy" },
                    { "kind", "server" },
                    { "rect", new List<object> { legacy.Position.X, legacy.Position.Y, legacy.Size.X, legacy.Size.Y } },
                    { "door", new List<object> { ldr.X, ldr.Y } }
                };
                if (lside != "north")
                {
                    lrm["door_side"] = lside;
                }
                output.Add(lrm);
                seen["legacy"] = true;
            }
            var rawRooms = d.GetDict("rooms");
            if (rawRooms != null)
            {
                var keys = new List<string>(rawRooms.Keys);
                keys.Sort();
                foreach (var k in keys)
                {
                    var entry = rawRooms.GetDict(k);
                    if (entry == null)
                    {
                        continue;
                    }
                    var norm = _NormalizeRoom(entry, k);
                    if (norm.Count > 0 && !seen.ContainsKey(norm.GetString("id", "")))
                    {
                        output.Add(norm);
                        seen[norm.GetString("id", "")] = true;
                    }
                }
            }
            else if (d.ContainsKey("rooms") && d["rooms"] is List<object> rawRoomsList)
            {
                for (int i = 0; i < rawRoomsList.Count; i++)
                {
                    var entry = rawRoomsList[i] as Dictionary<string, object>;
                    if (entry == null)
                    {
                        continue;
                    }
                    var norm = _NormalizeRoom(entry, $"r{i + 1}");
                    if (norm.Count > 0 && !seen.ContainsKey(norm.GetString("id", "")))
                    {
                        output.Add(norm);
                        seen[norm.GetString("id", "")] = true;
                    }
                }
            }
            return output;
        }

        public static Dictionary<string, object> RoomById(Dictionary<string, object> d, string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return new Dictionary<string, object>();
            }
            foreach (var rm in AllRooms(d))
            {
                if (rm.GetString("id", "") == id)
                {
                    return rm;
                }
            }
            return new Dictionary<string, object>();
        }

        public static Dictionary<string, object> RoomAt(Dictionary<string, object> d, Vector2Int c)
        {
            foreach (var rm in AllRooms(d))
            {
                if (Rect(rm.GetList("rect")).Contains(c))
                {
                    return rm;
                }
            }
            return FreeformWalls.RoomAt(d, c, typeof(StudioLayout));
        }

        public static Dictionary<string, object> RoomEnclosing(Dictionary<string, object> d, RectInt f)
        {
            foreach (var rm in AllRooms(d))
            {
                if (Rect(rm.GetList("rect")).Encloses(f))
                {
                    return rm;
                }
            }
            return FreeformWalls.RoomEnclosing(d, f, typeof(StudioLayout));
        }

        public static List<Dictionary<string, object>> ServerRooms(Dictionary<string, object> d)
        {
            var output = new List<Dictionary<string, object>>();
            foreach (var rm in AllRooms(d))
            {
                if (rm.GetString("kind", "") == "server")
                {
                    output.Add(rm);
                }
            }
            return output;
        }

        public static RectInt ServerRoomEnclosing(Dictionary<string, object> d, RectInt f)
        {
            foreach (var rm in ServerRooms(d))
            {
                var rr = Rect(rm.GetList("rect"));
                if (rr.Encloses(f))
                {
                    return rr;
                }
            }
            return FreeformWalls.ServerRoomEnclosing(d, f, typeof(StudioLayout));
        }

        public static bool IsRoomRectShape(object a) => _RoomRectShape(a);

        private static bool _RoomRectShape(object a)
        {
            if (!(a is List<object>) || ((List<object>)a).Count != 4)
            {
                return false;
            }
            for (int i = 0; i < 2; i++)
            {
                var v = ((List<object>)a)[i];
                if (!(v is int || v is long || v is float || v is double) || !double.IsFinite(Convert.ToDouble(v)) || Math.Floor(Convert.ToDouble(v)) != Convert.ToDouble(v) || Math.Abs(Convert.ToInt32(v)) > 64)
                {
                    return false;
                }
            }
            for (int i = 2; i < 4; i++)
            {
                var v = ((List<object>)a)[i];
                if (!(v is int || v is long || v is float || v is double) || !double.IsFinite(Convert.ToDouble(v)) || Math.Floor(Convert.ToDouble(v)) != Convert.ToDouble(v) || Convert.ToInt32(v) < 1 || Convert.ToInt32(v) > 64)
                {
                    return false;
                }
            }
            return true;
        }

        private static string _RoomFloorReason(Dictionary<string, object> d, RectInt r, string ignoreId = "", string side = "north")
        {
            if (Rect(C.GetDict("regions").GetList("annex")).Intersects(r))
            {
                return "bounds";
            }
            for (int y = r.Position.Y; y < r.Position.Y + r.Size.Y; y++)
            {
                for (int x = r.Position.X; x < r.Position.X + r.Size.X; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!WorkFloor(d, c))
                    {
                        return "bounds";
                    }
                }
            }
            var dr = DoorForSide(r, side);
            var outside = dr + DoorOutward(side);
            if (!WorkFloor(d, dr) || !WorkFloor(d, outside) || Rect(C.GetDict("regions").GetList("annex")).Contains(outside))
            {
                return "doorway";
            }
            foreach (var rm in AllRooms(d))
            {
                if (rm.GetString("id", "") == ignoreId)
                {
                    continue;
                }
                var rr = Rect(rm.GetList("rect"));
                if (rr.Intersects(r) || r.Contains(RoomDoorOutside(rm)) || rr.Contains(outside))
                {
                    return "room_overlap";
                }
            }
            return "";
        }

        private static void _ReconcileEquipmentSupport(Dictionary<string, object> d)
        {
            var items = d.GetDict("items");
            if (items.Count == 0)
            {
                return;
            }
            foreach (var id in new List<string>(items.Keys))
            {
                var item = items.GetDict(id);
                if (!new List<string> { "rack", "ac" }.Contains(item.GetString("kind", "")))
                {
                    continue;
                }
                var f = Footprint(item);
                var r = ServerRoomEnclosing(d, f);
                if (r.area <= 0 && !item.GetBool("portable_floor", false))
                {
                    var converted = new Dictionary<string, object>(item);
                    SetupEquipment(d, converted, true, item);
                    items[id] = converted;
                }
            }
        }

        public static RectInt Footprint(Dictionary<string, object> e)
        {
            var span = Two(C.GetDict("assets").GetDict(e.GetString("kind", "")).GetList("span"));
            if ((int)e.GetDouble("rot", 0) % 2 != 0)
            {
                span = new Vector2Int(span.Y, span.X);
            }
            return new RectInt(Two(e.GetList("pos")), span);
        }

        /// <summary>Wall pieces a window order is about: one "edge", or several "edges" for a wide window.</summary>
        public static List<string> WindowEdges(Dictionary<string, object> a)
        {
            var edges = new List<string>();
            if (a.ContainsKey("edges"))
                foreach (var raw in a.GetList("edges")) edges.Add(raw?.ToString() ?? "");
            else edges.Add(a.GetString("edge", ""));
            return edges;
        }

        public static readonly List<string> ACCESSORIES = new List<string> { "chair", "monitor", "headset", "lamp" };
        public static List<string> Accessories => ACCESSORIES;

        public static bool MountedKind(string kind)
        {
            return kind == "pc" || ACCESSORIES.Contains(kind);
        }

        public static bool StationPurchase(string kind)
        {
            return new List<string> { "desk", "plant", "floor_lamp", "wall_lamp", "sofa", "snack", "meeting", "project_board", "ops_kiosk", "painting", "rug", "bookshelf", "kitchen", "toilet" }.Contains(kind) || MountedKind(kind);
        }

        /// <summary>Hangs on a wall and leaves the floor below free.</summary>
        public static bool WallPiece(Dictionary<string, object> e)
        {
            var kind = e.GetString("kind", "");
            return kind == "wall_lamp" || kind == "painting";
        }

        /// <summary>Lies flat: people walk over it and other items stand on it.</summary>
        public static bool FloorCovering(string kind) => kind == "rug" || kind == "decor_rug";

        public static bool WallAc(Dictionary<string, object> e)
        {
            return e.GetString("kind", "") == "ac" && (int)e.GetDouble("tier", 0) == 0;
        }

        private static bool HasWall(Dictionary<string, object> d, Dictionary<string, object> e)
        {
            var side = EquipmentRules.WallSide(d, e);
            return side.X != 0 || side.Y != 0;
        }

        /// <summary>Hangs on a wall: the floor below stays free and it cannot exist without that wall.</summary>
        public static bool WallHung(Dictionary<string, object> e)
        {
            return WallAc(e) || WallPiece(e);
        }

        public static void SetupEquipment(Dictionary<string, object> d, Dictionary<string, object> e, bool freeform, Dictionary<string, object> prior = null)
        {
            if (!new List<string> { "rack", "ac" }.Contains(e.GetString("kind", "")))
            {
                return;
            }
            if (!freeform && !prior.GetBool("portable_floor", false))
            {
                return;
            }
            e["portable_floor"] = true;
        }

        public static bool Solid(Dictionary<string, object> e)
        {
            return !MountedKind(e.GetString("kind", "")) && !WallHung(e) && !FloorCovering(e.GetString("kind", ""));
        }

        public static bool Owned(string id)
        {
            return C.GetDict("owned").ContainsKey(id);
        }

        public static bool AnnexItem(string id)
        {
            return id.StartsWith("annex_");
        }

        public static bool LocationOk(Dictionary<string, object> d, Dictionary<string, object> e, string id)
        {
            var f = Footprint(e);
            for (int y = f.Position.Y; y < f.Position.Y + f.Size.Y; y++)
            {
                for (int x = f.Position.X; x < f.Position.X + f.Size.X; x++)
                {
                    if (!WorkFloor(d, new Vector2Int(x, y)))
                    {
                        return false;
                    }
                }
            }
            var a = Rect(C.GetDict("regions").GetList("annex"));
            if (AnnexItem(id))
            {
                return d.GetBool("annex_floor", false) && a.Encloses(f);
            }
            if (a.Intersects(f) && e.GetString("kind", "").StartsWith("office_"))
            {
                return false;
            }
            if (e.GetString("kind", "").StartsWith("office_"))
            {
                foreach (var rm in ServerRooms(d))
                {
                    if (Rect(rm.GetList("rect")).Intersects(f))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static Dictionary<string, object> OwnedEntry(Dictionary<string, object> d, string id, object at = null)
        {
            var spec = (List<object>)C.GetDict("owned")[id];
            var pos = at is List<object> atList ? atList : new List<object> { Convert.ToInt32(spec[1]), Convert.ToInt32(spec[2]) };
            var e = new Dictionary<string, object>
            {
                { "kind", spec[0] },
                { "pos", new List<object> { Convert.ToInt32(pos[0]), Convert.ToInt32(pos[1]) } },
                { "rot", Convert.ToInt32(spec[3]) },
                { "desk", "" },
                { "power", true },
                { "fault", false }
            };
            if (id == "legacy_pc")
            {
                var items = d.GetDict("items");
                if (!items.ContainsKey("legacy_desk"))
                {
                    return new Dictionary<string, object>();
                }
                var deskPos = items.GetDict("legacy_desk").GetList("pos");
                e["pos"] = new List<object> { Convert.ToInt32(deskPos[0]), Convert.ToInt32(deskPos[1]) };
                e["rot"] = items.GetDict("legacy_desk").GetInt("rot", 0);
                e["desk"] = "legacy_desk";
                if (at is List<object> atL && Two(atL) != Two(deskPos))
                {
                    return new Dictionary<string, object>();
                }
            }
            return ItemReason(d, e, id) == "" ? e : new Dictionary<string, object>();
        }

        public static List<Vector2Int> OwnedPositions(Dictionary<string, object> d, string id)
        {
            var items = d.GetDict("items");
            if (id == "legacy_pc" && items.ContainsKey("legacy_desk"))
            {
                return new List<Vector2Int> { Two(items.GetDict("legacy_desk").GetList("pos")) };
            }
            var spec = (List<object>)C.GetDict("owned")[id];
            var regions = C.GetDict("regions");
            var area = Rect(regions.ContainsKey(id) ? regions.GetList(id) : regions.GetList("office"));
            var cells = new List<Vector2Int>();
            for (int y = area.Position.Y; y < area.Position.Y + area.Size.Y; y++)
            {
                for (int x = area.Position.X; x < area.Position.X + area.Size.X; x++)
                {
                    cells.Add(new Vector2Int(x, y));
                }
            }
            var start = new Vector2Int(Convert.ToInt32(spec[1]), Convert.ToInt32(spec[2]));
            cells.Sort((a, b) =>
            {
                var da = a.DistanceSquaredTo(start);
                var db = b.DistanceSquaredTo(start);
                return da < db ? -1 : da > db ? 1 : a.Y < b.Y ? -1 : a.Y > b.Y ? 1 : a.X < b.X ? -1 : 1;
            });
            return cells;
        }

        public static int Price(string kind, int tier = 0)
        {
            var asset = C.GetDict("assets").GetDict(kind);
            return tier == 0 ? asset.GetInt("cost", 0) : asset.GetList("upgrades")[tier - 1].GetInt("cost", 0);
        }

        public static double Rate(string kind, int tier = 0)
        {
            return tier == 0 ? 1.0 : C.GetDict("assets").GetDict(kind).GetList("upgrades")[tier - 1].GetDouble("rate", 1.0);
        }

        public static int Amount(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (StationTemplates.IsOp(a.GetString("op", "")))
            {
                return StationTemplates.Amount(d, a);
            }
            if (CompanyInventory.IsOp(a.GetString("op", "")))
            {
                return CompanyInventory.Amount(d, a);
            }
            if (a.GetString("op", "") == "upgrade_desk")
            {
                var t = Convert.ToInt32(d.GetDict("items").GetOrDefault(a.GetString("id", ""), new Dictionary<string, object>()).GetDouble("tier", 0));
                return t >= 0 && t < 2 ? Price("desk", t + 1) - Price("desk", t) : 0;
            }
            if (a.GetString("op", "") == "put")
            {
                var total = Price(a.GetString("kind", ""), Convert.ToInt32(a.GetOrDefault("tier", 0))) + (a.ContainsKey("pc_tier") ? Price("pc", Convert.ToInt32(a["pc_tier"])) : 0);
                foreach (var part in a.GetDict("parts"))
                {
                    total += Price(part.Key, Convert.ToInt32(part.Value));
                }
                return total;
            }
            if (a.GetString("op", "") == "room")
            {
                var q = Rect(a.GetList("rect"));
                var old = Rect(d.GetList("room"));
                return Math.Max(0, (q.Size.X + q.Size.Y - old.Size.X - old.Size.Y) * 2 * Convert.ToInt32(C.GetDict("room")["wall"])) + (d.GetList("room").Count > 0 ? 0 : Convert.ToInt32(C.GetDict("room")["door"]));
            }
            if (a.GetString("op", "") == "add_room")
            {
                var q = Rect(a.GetList("rect"));
                return (q.Size.X + q.Size.Y) * 2 * Convert.ToInt32(C.GetDict("room")["wall"]) + Convert.ToInt32(C.GetDict("room")["door"]);
            }
            if (a.GetString("op", "") == "resize_room")
            {
                var cur = RoomById(d, a.GetString("id", ""));
                var old = Rect(cur.GetList("rect"));
                var q = Rect(a.GetList("rect"));
                return Math.Max(0, (q.Size.X + q.Size.Y - old.Size.X - old.Size.Y) * 2 * Convert.ToInt32(C.GetDict("room")["wall"]));
            }
            if (a.GetString("op", "") == "remove_room")
            {
                return 0;
            }
            if (a.GetString("op", "") == "rotate_room_door")
            {
                return 0;
            }
            if (a.GetString("op", "") == "add_wall")
            {
                var edgeKey = a.GetString("edge", "");
                var existing = d.GetDict("walls").GetDict(edgeKey);
                if (a.ContainsKey("type"))
                {
                    var wtype = a.GetString("type", "");
                    var newCost = Convert.ToInt32(FreeformWalls.WallSpec(wtype).GetOrDefault("cost", C.GetDict("room")["wall"]));
                    if (existing != null)
                    {
                        var oldCost = Convert.ToInt32(FreeformWalls.WallSpec(FreeformWalls.WallTypeFor(existing)).GetOrDefault("cost", C.GetDict("room")["wall"]));
                        return Math.Max(0, newCost - oldCost);
                    }
                    return newCost;
                }
                if (existing != null)
                {
                    return 0;
                }
                return Convert.ToInt32(C.GetDict("room")["wall"]);
            }
            if (a.GetString("op", "") == "add_walls")
            {
                var rawEdges = a.GetList("edges");
                if (!(rawEdges is List<object>))
                {
                    return 0;
                }
                var seenW = new Dictionary<string, bool>();
                var totalW = 0;
                var hasT = a.ContainsKey("type");
                var wtypeB = a.GetString("type", "");
                var newCostB = hasT ? Convert.ToInt32(FreeformWalls.WallSpec(wtypeB).GetOrDefault("cost", C.GetDict("room")["wall"])) : Convert.ToInt32(C.GetDict("room")["wall"]);
                var wallsD = d.GetDict("walls") ?? new Dictionary<string, object>();
                foreach (var rawE in rawEdges)
                {
                    var ek = rawE.ToString();
                    if (seenW.ContainsKey(ek))
                    {
                        continue;
                    }
                    seenW[ek] = true;
                    var ex = wallsD.GetDict(ek);
                    if (hasT)
                    {
                        if (ex != null)
                        {
                            if (FreeformWalls.WallTypeFor(ex) == wtypeB)
                            {
                                continue;
                            }
                            var oldCostB = Convert.ToInt32(FreeformWalls.WallSpec(FreeformWalls.WallTypeFor(ex)).GetOrDefault("cost", C.GetDict("room")["wall"]));
                            totalW += Math.Max(0, newCostB - oldCostB);
                        }
                        else
                        {
                            totalW += newCostB;
                        }
                    }
                    else
                    {
                        if (ex != null)
                        {
                            continue;
                        }
                        totalW += newCostB;
                    }
                }
                return totalW;
            }
            if (a.GetString("op", "") == "remove_wall" || a.GetString("op", "") == "remove_walls")
            {
                return 0;
            }
            if (a.GetString("op", "") == "set_wall_door")
            {
                var edgeKey = a.GetString("edge", "");
                var existing = d.GetDict("walls").GetDict(edgeKey);
                if (existing != null && a.GetBool("door", false))
                {
                    if (a.ContainsKey("door_type"))
                    {
                        var dt = a.GetString("door_type", "");
                        var newDCost = Convert.ToInt32(FreeformWalls.DoorSpec(dt).GetOrDefault("cost", C.GetDict("room")["door"]));
                        if (!(bool)existing.GetOrDefault("door", false))
                        {
                            return newDCost;
                        }
                        var oldDCost = Convert.ToInt32(FreeformWalls.DoorSpec(FreeformWalls.DoorTypeFor(existing)).GetOrDefault("cost", C.GetDict("room")["door"]));
                        return Math.Max(0, newDCost - oldDCost);
                    }
                    if (!(bool)existing.GetOrDefault("door", false))
                    {
                        return Convert.ToInt32(C.GetDict("room")["door"]);
                    }
                }
                return 0;
            }
            if (a.GetString("op", "") == "set_wall_window")
            {
                var want = a.GetBool("window", false);
                var total = 0;
                foreach (var edgeKey in WindowEdges(a))
                {
                    if (d.GetDict("walls").GetDict(edgeKey).GetBool("window", false) == want) continue;
                    total += want ? FreeformWalls.WindowCost : -FreeformWalls.WindowRefund;
                }
                return total;
            }
            if (a.GetString("op", "") == "set_floors")
            {
                var fid = a.GetString("floor", "");
                var fspec = FloorTiles.Spec(fid);
                if (fspec.Count == 0)
                {
                    return 0;
                }
                var unitCost = Convert.ToInt32(fspec.GetOrDefault("cost", 0));
                var seenF = new Dictionary<string, bool>();
                var totalF = 0;
                var rawCells = a.GetList("cells");
                if (!(rawCells is List<object>))
                {
                    return 0;
                }
                foreach (var rawC in rawCells)
                {
                    if (!_FloorCellShape(rawC))
                    {
                        continue;
                    }
                    var cc = Two((List<object>)rawC);
                    var ck = FloorTiles.CellKey(cc);
                    if (seenF.ContainsKey(ck))
                    {
                        continue;
                    }
                    seenF[ck] = true;
                    var curFid = FloorTiles.FloorAt(d, cc);
                    if (curFid != fid)
                    {
                        var refund = 0;
                        if (curFid != "")
                        {
                            refund = Convert.ToInt32(FloorTiles.Spec(curFid).GetOrDefault("cost", 0)) / 2;
                        }
                        totalF += unitCost - refund;
                    }
                }
                return totalF;
            }
            if (a.GetString("op", "") == "remove_floors")
            {
                var seenR = new Dictionary<string, bool>();
                var refundR = 0;
                var rawCellsR = a.GetList("cells");
                if (!(rawCellsR is List<object>))
                {
                    return 0;
                }
                foreach (var rawC in rawCellsR)
                {
                    if (!_FloorCellShape(rawC))
                    {
                        continue;
                    }
                    var cc = Two((List<object>)rawC);
                    var ck = FloorTiles.CellKey(cc);
                    if (seenR.ContainsKey(ck))
                    {
                        continue;
                    }
                    seenR[ck] = true;
                    var curFid = FloorTiles.FloorAt(d, cc);
                    if (curFid != "")
                    {
                        var curSpec = FloorTiles.Spec(curFid);
                        refundR += Convert.ToInt32(curSpec.GetOrDefault("cost", 0)) / 2;
                    }
                }
                return -refundR;
            }
            if (a.GetString("op", "") == "bulldoze")
            {
                var bd = _BulldozeSummary(d, a);
                if (bd.GetString("reason", "") != "")
                {
                    return 0;
                }
                return -Convert.ToInt32(bd.GetOrDefault("refund", 0));
            }
            return 0;
        }

        private static Dictionary<string, object> _BulldozeSummary(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var wallsOut = new List<string>();
            var seenW = new Dictionary<string, bool>();
            var wallsD = d.GetDict("walls") ?? new Dictionary<string, object>();
            var rawW = a.GetList("walls");
            if (!(rawW is List<object>))
            {
                return new Dictionary<string, object> { { "reason", "unknown" } };
            }
            foreach (var rawE in rawW)
            {
                if (!(rawE is string))
                {
                    return new Dictionary<string, object> { { "reason", "unknown" } };
                }
                var ek = rawE.ToString();
                if (FreeformWalls.ParseEdge(ek).Count == 0)
                {
                    return new Dictionary<string, object> { { "reason", "unknown" } };
                }
                if (seenW.ContainsKey(ek))
                {
                    continue;
                }
                seenW[ek] = true;
                if (wallsD.ContainsKey(ek))
                {
                    wallsOut.Add(ek);
                }
            }
            var floorsOut = new List<List<object>>();
            var seenF = new Dictionary<string, bool>();
            var rawF = a.GetList("floors");
            if (!(rawF is List<object>))
            {
                return new Dictionary<string, object> { { "reason", "bounds" } };
            }
            var refund = 0;
            foreach (var rawC in rawF)
            {
                if (!_FloorCellShape(rawC))
                {
                    return new Dictionary<string, object> { { "reason", "bounds" } };
                }
                var cc = Two((List<object>)rawC);
                if (!WorkFloor(d, cc))
                {
                    return new Dictionary<string, object> { { "reason", "bounds" } };
                }
                var ck = FloorTiles.CellKey(cc);
                if (seenF.ContainsKey(ck))
                {
                    continue;
                }
                seenF[ck] = true;
                var curFid = FloorTiles.FloorAt(d, cc);
                if (curFid != "")
                {
                    floorsOut.Add(new List<object> { cc.X, cc.Y });
                    refund += Convert.ToInt32(FloorTiles.Spec(curFid).GetOrDefault("cost", 0)) / 2;
                }
            }
            var itemsOut = new List<string>();
            var seenI = new Dictionary<string, bool>();
            var rawI = a.GetList("items");
            if (!(rawI is List<object>))
            {
                return new Dictionary<string, object> { { "reason", "unknown" } };
            }
            foreach (var rawId in rawI)
            {
                if (!(rawId is string))
                {
                    return new Dictionary<string, object> { { "reason", "unknown" } };
                }
                var id = rawId.ToString();
                if (seenI.ContainsKey(id))
                {
                    continue;
                }
                seenI[id] = true;
                if (Owned(id))
                {
                    return new Dictionary<string, object> { { "reason", "owned_fixture" } };
                }
                if (!((Dictionary<string, object>)d["items"]).ContainsKey(id))
                {
                    return new Dictionary<string, object> { { "reason", "unknown" } };
                }
                var it = ((Dictionary<string, object>)d["items"])[id];
                if (it.GetString("kind", "") == "pc" && HybridDesk.Reserved(d, it.GetString("desk", "")))
                {
                    return new Dictionary<string, object> { { "reason", "unassign" } };
                }
                if (it.GetString("kind", "") == "desk" && HybridDesk.Reserved(d, id))
                {
                    return new Dictionary<string, object> { { "reason", "unassign" } };
                }
                itemsOut.Add(id);
            }
            foreach (var id in itemsOut)
            {
                var it = ((Dictionary<string, object>)d["items"])[id];
                if (it.GetString("kind", "") == "desk")
                {
                    foreach (var subId in ((Dictionary<string, object>)d["items"]).Keys)
                    {
                        if (((Dictionary<string, object>)d["items"])[subId].GetString("desk", "") == id && !seenI.ContainsKey(subId))
                        {
                            if (((Dictionary<string, object>)d["items"])[subId].GetString("kind", "") == "pc")
                            {
                                return new Dictionary<string, object> { { "reason", "detach_pc" } };
                            }
                            if (ACCESSORIES.Contains(((Dictionary<string, object>)d["items"])[subId].GetString("kind", "")))
                            {
                                return new Dictionary<string, object> { { "reason", "detach_part" } };
                            }
                        }
                    }
                }
                refund += Price(it.GetString("kind", ""), Convert.ToInt32(it.GetOrDefault("tier", 0))) / 2;
            }
            if (wallsOut.Count == 0 && floorsOut.Count == 0 && itemsOut.Count == 0)
            {
                return new Dictionary<string, object> { { "reason", "same" } };
            }
            return new Dictionary<string, object>
            {
                { "reason", "" },
                { "walls", wallsOut },
                { "floors", floorsOut },
                { "items", itemsOut },
                { "refund", refund }
            };
        }

        private static bool _FloorCellShape(object v)
        {
            if (!(v is List<object>) || ((List<object>)v).Count != 2)
            {
                return false;
            }
            foreach (var n in (List<object>)v)
            {
                if (!(n is int || n is long || n is float || n is double) || !double.IsFinite(Convert.ToDouble(n)) || Math.Floor(Convert.ToDouble(n)) != Convert.ToDouble(n) || Math.Abs(Convert.ToInt32(n)) > 64)
                {
                    return false;
                }
            }
            return true;
        }

        public static bool Integer(object v, int limit)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && d >= 0 && d <= limit && Math.Floor(d) == d;
        }

        public static bool IsShape(object a, int n) => Shape(a, n);

        private static bool Shape(object a, int n)
        {
            if (!(a is List<object>) || ((List<object>)a).Count != n)
            {
                return false;
            }
            foreach (var p in (List<object>)a)
            {
                if (!Integer(p, 20))
                {
                    return false;
                }
            }
            return true;
        }

        public static string ItemReason(Dictionary<string, object> d, Dictionary<string, object> e, string id = "")
        {
            var f = Footprint(e);
            var srv = ServerRoomEnclosing(d, f);
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (d.GetInt("scope", 0) == 1)
            {
                if (!LocationOk(d, e, id))
                {
                    return "bounds";
                }
                if (!isEmptyLot)
                {
                    var entry = Cell(new Vector3(0, 0, 2.64f));
                    if (Solid(e) && (f.Contains(entry) || (d.GetBool("annex_floor", false) && (f.Contains(new Vector2Int(10, -5)) || f.Contains(new Vector2Int(12, -5))))))
                    {
                        return "doorway";
                    }
                }
            }
            else if (!WorkFloor(d, f.Position) || !WorkFloor(d, f.Position + new Vector2Int(1, 1) - Vector2Int.One))
            {
                return "bounds";
            }
            if (MountedKind(e.GetString("kind", "")))
            {
                var items = d.GetDict("items");
                var deskId = e.GetString("desk", "");
                if (!items.ContainsKey(deskId) || items.GetDict(deskId).GetString("kind", "") != "desk" || !Footprint(items.GetDict(deskId)).Contains(f.Position))
                {
                    return "needs_desk";
                }
                foreach (var k in items.Keys)
                {
                    var o = items.GetDict(k);
                    if (k != id && o.GetString("kind", "") == e.GetString("kind", "") && o.GetString("desk", "") == deskId)
                    {
                        return "occupied";
                    }
                }
                return "";
            }
            if (WallPiece(e))
            {
                var wall = EquipmentRules.WallSide(d, e);
                if (wall.X == 0 && wall.Y == 0) return "needs_wall";
                foreach (var kv in d.GetDict("items"))
                {
                    var o = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    if (kv.Key != id && (WallPiece(o) || WallAc(o)) && f.Intersects(Footprint(o))) return "occupied";
                }
                return "";
            }
            if (!isEmptyLot)
            {
                if (new List<string> { "rack", "ac" }.Contains(e.GetString("kind", "")) && !e.GetBool("portable_floor", false) && srv.area <= 0)
                {
                    return "needs_room";
                }
            }
            if (WallAc(e) && !HasWall(d, e))
            {
                return "needs_wall";
            }
            foreach (var rm in AllRooms(d))
            {
                var rr = Rect(rm.GetList("rect"));
                if (rr.area <= 0)
                {
                    continue;
                }
                if (rr.Intersects(f) && !rr.Encloses(f))
                {
                    return "wall_cross";
                }
                if (!WallAc(e) && !FloorCovering(e.GetString("kind", "")))
                {
                    var opening = RoomDoor(rm);
                    var outside = RoomDoorOutside(rm);
                    if (f.Contains(opening) || f.Contains(outside))
                    {
                        return "doorway";
                    }
                }
            }
            var allItems = d.GetDict("items");
            foreach (var k in allItems.Keys)
            {
                if (k == id)
                {
                    continue;
                }
                var o = allItems.GetDict(k);
                if (WallPiece(o))
                {
                    if (WallAc(e) && f.Intersects(Footprint(o))) return "occupied";
                    continue;
                }
                if (e.GetString("kind", "") == "ac" && o.GetString("kind", "") == "ac" && f.Intersects(Footprint(o)))
                {
                    return "occupied";
                }
                if (!WallAc(e) && !WallAc(o) && !MountedKind(o.GetString("kind", "")) && f.Intersects(Footprint(o)))
                {
                    if (FloorCovering(e.GetString("kind", "")) == FloorCovering(o.GetString("kind", "")))
                    {
                        return "occupied";
                    }
                }
            }
            return "";
        }

        private static void _RoomState(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var rectList = a.GetList("rect");
            d["room"] = new List<object> { Convert.ToInt32(rectList[0]), Convert.ToInt32(rectList[1]), Convert.ToInt32(rectList[2]), Convert.ToInt32(rectList[3]) };
            if (a.ContainsKey("door_side"))
            {
                var s = a.GetString("door_side", "north");
                if (DOOR_SIDES.Contains(s) && s != "north")
                {
                    d["room_door_side"] = s;
                }
                else
                {
                    d.Remove("room_door_side");
                }
            }
            if (!a.ContainsKey("freeform"))
            {
                return;
            }
            var r = Rect(d.GetList("room"));
            var items = d.GetDict("items");
            foreach (var id in new List<string>(items.Keys))
            {
                var item = items.GetDict(id);
                if (!new List<string> { "rack", "ac" }.Contains(item.GetString("kind", "")))
                {
                    continue;
                }
                var f = Footprint(item);
                if (!r.Encloses(f) && !item.GetBool("portable_floor", false))
                {
                    var converted = new Dictionary<string, object>(item);
                    SetupEquipment(d, converted, true, item);
                    items[id] = converted;
                }
            }
        }

        public static Dictionary<string, object> Component(Dictionary<string, object> d, string id, string kind)
        {
            foreach (var raw in d.GetDict("items").Values)
            {
                if (raw is Dictionary<string, object> item && item.GetString("kind", "") == kind && item.GetString("desk", "") == id)
                {
                    return item;
                }
            }
            return new Dictionary<string, object>();
        }

        public static Dictionary<string, object> Computer(Dictionary<string, object> d, string id)
        {
            return Component(d, id, "pc");
        }

        public static Dictionary<string, int> Parts(Dictionary<string, object> d, string id)
        {
            var result = new Dictionary<string, int>();
            foreach (var item in ((Dictionary<string, object>)d["items"]).Values)
            {
                if (ACCESSORIES.Contains(item.GetString("kind", "")) && item.GetString("desk", "") == id)
                {
                    result[item.GetString("kind", "")] = Convert.ToInt32(item.GetOrDefault("tier", 0));
                }
            }
            return result;
        }

        public static int SeatTier(Dictionary<string, object> d, string id)
        {
            return MathHelpers.Clampi(Math.Max(Convert.ToInt32(((Dictionary<string, object>)d["items"])[id].GetOrDefault("tier", 0)), Convert.ToInt32(Component(d, id, "chair").GetOrDefault("tier", 0))), 0, 2);
        }

        public static double Speed(Dictionary<string, object> d, string id)
        {
            var pc = Computer(d, id);
            if (pc.Count == 0)
            {
                return 1.0;
            }
            return Rate("desk", Convert.ToInt32(((Dictionary<string, object>)d["items"])[id].GetOrDefault("tier", 0))) * Rate("pc", Convert.ToInt32(pc.GetOrDefault("tier", 0)));
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var op = a.GetString("op", "");
            if (((List<object>)d["log"]).Count >= MAX_LOG)
            {
                return "layout_limit";
            }
            if (a.ContainsKey("freeform") && (!Integer(a["freeform"], 1) || Convert.ToInt32(a["freeform"]) != 1 || !new List<string> { "room", "put", "move", "install" }.Contains(op)))
            {
                return "unknown";
            }
            if (op == "scope")
            {
                return !d.ContainsKey("scope") && (!a.ContainsKey("passive") || a["passive"] is bool) ? "" : "unknown";
            }
            if (op == "annex_floor")
            {
                return d.GetInt("scope", 0) == 1 && d.GetBool("annex_floor", false) ? "" : "unknown";
            }
            if (op == "own")
            {
                var key = a.GetString("id", "");
                if (!Owned(key) || d.GetInt("scope", 0) != 1 || ((Dictionary<string, object>)d["items"]).ContainsKey(key))
                {
                    return "unknown";
                }
                var at = a.GetList("at");
                if (!(at is List<object>) || at.Count != 2 || !Integer(at[0], 15) || !(at[1] is int || at[1] is long || at[1] is float || at[1] is double) || !Integer(-Convert.ToInt32(at[1]), 9))
                {
                    return "bounds";
                }
                return OwnedEntry(d, key, at).Count == 0 ? "occupied" : "";
            }
            if (((List<object>)d["log"]).Count - d.GetInt("system_ops", 0) >= MAX_PLAYER_ACTIONS)
            {
                return "layout_limit";
            }
            if (a.ContainsKey("day") && (!Integer(a["day"], 1000001) || (int)Convert.ToDouble(a["day"]) < 1))
            {
                return "unknown";
            }
            if (op == HybridDesk.OP)
            {
                var why = HybridDesk.Reason(d, a);
                if (!string.IsNullOrEmpty(why)) return why;
                return Computer(d, a.GetString("id", "")).Count == 0 ? "needs_desk" : "";
            }
            if (op == "upgrade_desk")
            {
                var idVal = a.GetOrDefault("id");
                var items = d.GetDict("items");
                if (idVal is not string idStr || !items.TryGetValue(idStr, out var rawItem) || rawItem is not Dictionary<string, object> itemDict || itemDict.GetString("kind", "") != "desk")
                    return "needs_desk";
                var dayObj = a.GetOrDefault("day", 1);
                if (!Integer(dayObj, CompanyInventory.MAX_DAY) || (int)Convert.ToDouble(dayObj) < 1)
                    return "unknown";
                var dayInt = (int)Convert.ToDouble(dayObj);
                var legacyObj = a.GetOrDefault("legacy_day", 1);
                if (!Integer(legacyObj, dayInt) || (int)Convert.ToDouble(legacyObj) < 1)
                    return "unknown";
                if (itemDict.GetInt("tier", 0) >= 2)
                    return "tier_upgrade";
                return Amount(d, a) <= cash ? "" : "cash";
            }
            if (StationTemplates.IsOp(op)) return StationTemplates.Reason(d, a, cash);
            if (CompanyInventory.IsOp(op)) return CompanyInventory.Reason(d, a, cash);
            if (a.ContainsKey("pc_tier") && (op != "put" || a.GetString("kind", "") != "desk" || !Integer(a["pc_tier"], 2)))
                return "unknown";
            if (a.ContainsKey("parts"))
            {
                if (op != "put" || a.GetString("kind", "") != "desk" || !a.ContainsKey("pc_tier") || a["parts"] is not Dictionary<string, object> partsDict)
                    return "unknown";
                foreach (var kv in partsDict)
                {
                    if (!ACCESSORIES.Contains(kv.Key)) return "unknown";
                    var maxUp = C.GetDict("assets").GetDict(kv.Key).GetList("upgrades").Count;
                    if (!Integer(kv.Value, maxUp)) return "unknown";
                }
            }
            if (op == "room")
            {
                if (!Shape(a.GetOrDefault("rect"), 4)) return "bounds";
                var r = Rect(a.GetList("rect"));
                var minRoom = C.GetDict("room").GetInt("min", 2);
                if (r.Size.X < minRoom || r.Size.Y < minRoom) return "small";
                if (!Bounds().Encloses(r)) return "bounds";
                var oldSide = d.GetString("room_door_side", "north");
                var side = _ActionDoorSide(a, oldSide);
                if (string.IsNullOrEmpty(side)) return "unknown";
                if (Rect(d.GetList("room")) == r && side == oldSide) return "same";
                var legacyOut = DoorForSide(r, side) + DoorOutward(side);
                foreach (var rm in AllRooms(d))
                {
                    if (rm.GetString("id", "") == "legacy") continue;
                    var rr = Rect(rm.GetList("rect"));
                    if (rr.Intersects(r)) return "room_overlap";
                    if (r.Contains(RoomDoorOutside(rm)) || rr.Contains(legacyOut)) return "doorway";
                }
                var candidate = new Dictionary<string, object>(d);
                candidate["items"] = new Dictionary<string, object>(d.GetDict("items"));
                _RoomState(candidate, a);
                var oldRect = Rect(d.GetList("room"));
                foreach (var kv in candidate.GetDict("items"))
                {
                    var item = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var kind = item.GetString("kind", "");
                    if (a.ContainsKey("freeform") && kind != "rack" && kind != "ac" && r.Intersects(Footprint(item)) && !oldRect.Encloses(Footprint(item)))
                        return "room_occupied";
                    var why = ItemReason(candidate, item, kv.Key);
                    if (!string.IsNullOrEmpty(why)) return why == "needs_wall" ? "wall_item" : why;
                }
            }
            else if (op == "add_room")
            {
                var kind = a.GetString("kind", "");
                if (!ROOM_KINDS.Contains(kind)) return "unknown";
                var side = _ActionDoorSide(a, "north");
                if (string.IsNullOrEmpty(side)) return "unknown";
                if (!_RoomRectShape(a.GetOrDefault("rect"))) return "bounds";
                var r = Rect(a.GetList("rect"));
                var minRoom = C.GetDict("room").GetInt("min", 2);
                if (r.Size.X < minRoom || r.Size.Y < minRoom) return "small";
                var fwhy = _RoomFloorReason(d, r, "", side);
                if (!string.IsNullOrEmpty(fwhy)) return fwhy;
                var candidate = Draft(d);
                var rid = $"r{candidate.GetInt("next", 1)}";
                var dr = DoorForSide(r, side);
                var roomsMap = DeepCopyDict(candidate.GetDict("rooms"));
                var entry = new Dictionary<string, object>
                {
                    { "id", rid },
                    { "kind", kind },
                    { "rect", new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y } },
                    { "door", new List<object> { dr.X, dr.Y } },
                };
                if (side != "north") entry["door_side"] = side;
                roomsMap[rid] = entry;
                candidate["rooms"] = roomsMap;
                _ReconcileEquipmentSupport(candidate);
                foreach (var kv in candidate.GetDict("items"))
                {
                    var item = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var ikind = item.GetString("kind", "");
                    if (kind == "server" && ikind != "rack" && ikind != "ac" && r.Intersects(Footprint(item))) return "room_occupied";
                    if (kind == "office" && (ikind == "rack" || ikind == "ac") && r.Intersects(Footprint(item))) return "room_occupied";
                    var why = ItemReason(candidate, item, kv.Key);
                    if (!string.IsNullOrEmpty(why)) return why == "needs_wall" ? "wall_item" : why;
                }
            }
            else if (op == "resize_room")
            {
                var rid = a.GetString("id", "");
                var existing = RoomById(d, rid);
                if (existing.Count == 0) return "unknown";
                var oldSide = RoomDoorSide(existing);
                var side = _ActionDoorSide(a, oldSide);
                if (string.IsNullOrEmpty(side)) return "unknown";
                if (!_RoomRectShape(a.GetOrDefault("rect"))) return "bounds";
                var r = Rect(a.GetList("rect"));
                var minRoom = C.GetDict("room").GetInt("min", 2);
                if (r.Size.X < minRoom || r.Size.Y < minRoom) return "small";
                if (rid == "legacy" && !Bounds().Encloses(r)) return "bounds";
                var oldR = Rect(existing.GetList("rect"));
                if (oldR == r && side == oldSide) return "same";
                var fwhy = _RoomFloorReason(d, r, rid, side);
                if (!string.IsNullOrEmpty(fwhy)) return fwhy;
                var candidate = Draft(d);
                var dr = DoorForSide(r, side);
                if (rid == "legacy")
                {
                    candidate["room"] = new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
                    if (side == "north") candidate.Remove("room_door_side");
                    else candidate["room_door_side"] = side;
                }
                else
                {
                    var roomsMap = DeepCopyDict(candidate.GetDict("rooms"));
                    var entry = DeepCopyDict(roomsMap.GetDict(rid));
                    entry["rect"] = new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
                    entry["door"] = new List<object> { dr.X, dr.Y };
                    if (side == "north") entry.Remove("door_side");
                    else entry["door_side"] = side;
                    roomsMap[rid] = entry;
                    candidate["rooms"] = roomsMap;
                }
                _ReconcileEquipmentSupport(candidate);
                var kind = existing.GetString("kind", "");
                foreach (var kv in candidate.GetDict("items"))
                {
                    var item = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var ikind = item.GetString("kind", "");
                    var fp = Footprint(item);
                    if (kind == "server" && ikind != "rack" && ikind != "ac" && r.Intersects(fp) && !oldR.Encloses(fp)) return "room_occupied";
                    if (kind == "office" && (ikind == "rack" || ikind == "ac") && r.Intersects(fp) && !oldR.Encloses(fp)) return "room_occupied";
                    var why = ItemReason(candidate, item, kv.Key);
                    if (!string.IsNullOrEmpty(why)) return why == "needs_wall" ? "wall_item" : why;
                }
            }
            else if (op == "rotate_room_door")
            {
                var rid = a.GetString("id", "");
                var existing = RoomById(d, rid);
                if (existing.Count == 0) return "unknown";
                var side = a.GetString("door_side", "");
                if (!DOOR_SIDES.Contains(side)) return "unknown";
                if (side == RoomDoorSide(existing)) return "same";
                var r = Rect(existing.GetList("rect"));
                var fwhy = _RoomFloorReason(d, r, rid, side);
                if (!string.IsNullOrEmpty(fwhy)) return fwhy;
                var candidate = Draft(d);
                var dr = DoorForSide(r, side);
                if (rid == "legacy")
                {
                    if (side == "north") candidate.Remove("room_door_side");
                    else candidate["room_door_side"] = side;
                }
                else
                {
                    var roomsMap = DeepCopyDict(candidate.GetDict("rooms"));
                    var entry = DeepCopyDict(roomsMap.GetDict(rid));
                    entry["door"] = new List<object> { dr.X, dr.Y };
                    if (side == "north") entry.Remove("door_side");
                    else entry["door_side"] = side;
                    roomsMap[rid] = entry;
                    candidate["rooms"] = roomsMap;
                }
                foreach (var kv in candidate.GetDict("items"))
                {
                    var item = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var why = ItemReason(candidate, item, kv.Key);
                    if (!string.IsNullOrEmpty(why)) return why == "needs_wall" ? "wall_item" : why;
                }
            }
            else if (op == "remove_room")
            {
                var rid = a.GetString("id", "");
                if (RoomById(d, rid).Count == 0) return "unknown";
                var candidate = Draft(d);
                if (rid == "legacy")
                {
                    candidate["room"] = new List<object>();
                }
                else
                {
                    var roomsMap = DeepCopyDict(candidate.GetDict("rooms"));
                    roomsMap.Remove(rid);
                    if (roomsMap.Count == 0) candidate.Remove("rooms");
                    else candidate["rooms"] = roomsMap;
                }
                _ReconcileEquipmentSupport(candidate);
                foreach (var kv in candidate.GetDict("items"))
                {
                    var item = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var why = ItemReason(candidate, item, kv.Key);
                    if (!string.IsNullOrEmpty(why)) return why == "needs_wall" ? "wall_item" : why;
                }
            }
            else if (op == "add_wall")
            {
                var edgeKey = a.GetString("edge", "");
                var hasType = a.ContainsKey("type");
                var wtype = a.GetString("type", "");
                var defaultKind = hasType ? FreeformWalls.WallSpec(wtype).GetString("kind", "server") : "server";
                var kind = a.GetString("kind", defaultKind);
                if (FreeformWalls.ParseEdge(edgeKey).Count == 0 || !ROOM_KINDS.Contains(kind)) return "unknown";
                if (hasType && !FreeformWalls.WALL_TYPES.Contains(wtype)) return "unknown";
                var adj = FreeformWalls.EdgeCells(edgeKey);
                var touchesFloor = false;
                foreach (var c in adj)
                {
                    if (WorkFloor(d, c)) { touchesFloor = true; break; }
                }
                if (!touchesFloor) return "bounds";
                var wallsD = d.GetDict("walls");
                if (wallsD.TryGetValue(edgeKey, out var exRaw) && exRaw is Dictionary<string, object> exDict)
                {
                    if (hasType)
                    {
                        if (FreeformWalls.WallTypeFor(exDict) == wtype) return "same";
                    }
                    else if (exDict.GetString("kind", "server") == kind) return "same";
                }
            }
            else if (op == "add_walls")
            {
                if (a.GetOrDefault("edges") is not List<object> rawEdges || rawEdges.Count == 0) return "unknown";
                var hasType = a.ContainsKey("type");
                var wtype = a.GetString("type", "");
                var defaultKind = hasType ? FreeformWalls.WallSpec(wtype).GetString("kind", "server") : "server";
                var kind = a.GetString("kind", defaultKind);
                if (!ROOM_KINDS.Contains(kind)) return "unknown";
                if (hasType && !FreeformWalls.WALL_TYPES.Contains(wtype)) return "unknown";
                var wallsD = d.GetDict("walls");
                var changedAny = false;
                foreach (var rawE in rawEdges)
                {
                    if (rawE is not string ek) return "unknown";
                    if (FreeformWalls.ParseEdge(ek).Count == 0) return "unknown";
                    var adj = FreeformWalls.EdgeCells(ek);
                    var touchesFloor = false;
                    foreach (var c in adj)
                    {
                        if (WorkFloor(d, c)) { touchesFloor = true; break; }
                    }
                    if (!touchesFloor) return "bounds";
                    if (wallsD.TryGetValue(ek, out var exRaw) && exRaw is Dictionary<string, object> exDict)
                    {
                        if (hasType)
                        {
                            if (FreeformWalls.WallTypeFor(exDict) != wtype) changedAny = true;
                        }
                        else if (exDict.GetString("kind", "server") != kind) changedAny = true;
                    }
                    else
                    {
                        changedAny = true;
                    }
                }
                if (!changedAny) return "same";
            }
            else if (op == "remove_wall")
            {
                var edgeKey = a.GetString("edge", "");
                if (!d.GetDict("walls").ContainsKey(edgeKey)) return "unknown";
            }
            else if (op == "remove_walls")
            {
                if (a.GetOrDefault("edges") is not List<object> rawEdgesR || rawEdgesR.Count == 0) return "unknown";
                var wallsDr = d.GetDict("walls");
                if (wallsDr.Count == 0) return "unknown";
                var foundAny = false;
                foreach (var rawE in rawEdgesR)
                {
                    if (rawE is not string ek) return "unknown";
                    if (FreeformWalls.ParseEdge(ek).Count == 0) return "unknown";
                    if (wallsDr.ContainsKey(ek)) foundAny = true;
                }
                if (!foundAny) return "unknown";
            }
            else if (op == "set_wall_door")
            {
                var edgeKey = a.GetString("edge", "");
                if (a.GetOrDefault("door") is not bool doorVal) return "unknown";
                var wallsD = d.GetDict("walls");
                if (!wallsD.TryGetValue(edgeKey, out var exRaw) || exRaw is not Dictionary<string, object> existing) return "unknown";
                if (a.ContainsKey("door_type"))
                {
                    var dt = a.GetString("door_type", "");
                    if (!FreeformWalls.DOOR_TYPES.Contains(dt)) return "unknown";
                    if (existing.GetBool("door", false) == doorVal && (!doorVal || existing.GetString("door_type", "") == dt))
                        return "same";
                }
                else if (existing.GetBool("door", false) == doorVal) return "same";
            }
            else if (op == "set_wall_window")
            {
                if (a.GetOrDefault("window") is not bool winVal) return "unknown";
                var wallsD = d.GetDict("walls");
                var edges = WindowEdges(a);
                if (edges.Count == 0 || edges.Count > 24 || new HashSet<string>(edges).Count != edges.Count) return "unknown";
                var changes = false;
                foreach (var edgeKey in edges)
                {
                    if (!wallsD.TryGetValue(edgeKey, out var exRaw) || exRaw is not Dictionary<string, object> existing) return "unknown";
                    if (existing.GetBool("door", false)) return "occupied";
                    changes |= existing.GetBool("window", false) != winVal;
                }
                if (!changes) return "same";
            }
            else if (op == "set_floors")
            {
                var fid = a.GetString("floor", "");
                if (FloorTiles.Spec(fid).Count == 0) return "unknown";
                if (a.GetOrDefault("cells") is not List<object> rawCells || rawCells.Count == 0) return "bounds";
                var changedAny = false;
                foreach (var rawC in rawCells)
                {
                    if (!_FloorCellShape(rawC)) return "bounds";
                    var cc = Two((List<object>)rawC);
                    if (!WorkFloor(d, cc)) return "bounds";
                    if (FloorTiles.FloorAt(d, cc) != fid) changedAny = true;
                }
                if (!changedAny) return "same";
            }
            else if (op == "remove_floors")
            {
                if (a.GetOrDefault("cells") is not List<object> rawCellsR || rawCellsR.Count == 0) return "bounds";
                var removedAny = false;
                foreach (var rawC in rawCellsR)
                {
                    if (!_FloorCellShape(rawC)) return "bounds";
                    var cc = Two((List<object>)rawC);
                    if (!WorkFloor(d, cc)) return "bounds";
                    if (!string.IsNullOrEmpty(FloorTiles.FloorAt(d, cc))) removedAny = true;
                }
                if (!removedAny) return "same";
            }
            else if (op == "put" || op == "move")
            {
                var posObj = a.GetOrDefault("pos");
                if (!Shape(posObj, 2) && !(d.GetBool("empty_lot", false) && _FloorCellShape(posObj)))
                {
                    if ((!d.GetBool("open_floor", false) && d.GetInt("scope", 0) != 1)
                        || posObj is not List<object> p || p.Count != 2
                        || !Integer(p[0], d.GetInt("scope", 0) == 1 ? 15 : 10)
                        || !IsNumber(p[1]) || !Integer(-Convert.ToDouble(p[1]), 9))
                    {
                        return "bounds";
                    }
                }
                if (!Integer(a.GetOrDefault("rot"), 3)) return "bounds";
                if (op == "put" && a.ContainsKey("id")) return "unknown";
                var items = d.GetDict("items");
                var idStr = a.GetString("id", "");
                if (op == "move" && !items.ContainsKey(idStr)) return "unknown";
                var kind = op == "move" ? items.GetDict(idStr).GetString("kind", "") : a.GetString("kind", "");
                var assets = C.GetDict("assets");
                if (!assets.ContainsKey(kind)) return "unknown";
                if (op == "put" && assets.GetDict(kind).GetBool("owned_only", false)) return "owned_fixture";
                if (op == "move" && idStr == "legacy_pc" && a.GetString("desk", "") != "legacy_desk") return "detach_pc";
                if (op == "put" && !Integer(a.GetOrDefault("tier", 0), assets.GetDict(kind).GetList("upgrades").Count)) return "unknown";
                if (op == "move" && a.ContainsKey("tier")) return "unknown";
                if (op == "move" && kind == "pc" && items.GetDict(idStr).GetString("desk", "") != a.GetString("desk", "") && HybridDesk.Reserved(d, items.GetDict(idStr).GetString("desk", "")))
                    return "unassign";
                var level = op == "move" ? items.GetDict(idStr).GetInt("tier", 0) : a.GetInt("tier", 0);
                var entry = new Dictionary<string, object>
                {
                    { "kind", kind },
                    { "tier", level },
                    { "pos", a.GetOrDefault("pos") },
                    { "rot", a.GetOrDefault("rot") },
                    { "desk", a.GetString("desk", "") },
                };
                if (EquipmentRules.RequiresWallMount(kind, level) && !HasWall(d, entry)) return "needs_wall";
                var prior = items.TryGetValue(idStr, out var priorRaw) && priorRaw is Dictionary<string, object> pd ? pd : new Dictionary<string, object>();
                SetupEquipment(d, entry, a.ContainsKey("freeform"), prior);
                var why = ItemReason(d, entry, idStr);
                if (!string.IsNullOrEmpty(why)) return why;
            }
            else if (op == "assign")
            {
                var idStr = a.GetString("id", "");
                var items = d.GetDict("items");
                if (!items.ContainsKey(idStr) || items.GetDict(idStr).GetString("kind", "") != "desk" || Computer(d, idStr).Count == 0)
                    return "needs_desk";
                var workerObj = a.GetOrDefault("worker");
                var workerStr = workerObj?.ToString() ?? "";
                if (workerStr != "" && !HiringValidId(workerObj)) return "unknown";
                var conflict = HybridDesk.FulltimeReason(d, idStr, workerStr);
                if (!string.IsNullOrEmpty(conflict)) return conflict;
                if (items.GetDict(idStr).GetString("worker", "") == workerStr) return "same";
            }
            else if (op == "remove")
            {
                var idStr = a.GetString("id", "");
                if (Owned(idStr)) return "owned_fixture";
                var items = d.GetDict("items");
                if (!items.ContainsKey(idStr)) return "unknown";
                var item = items.GetDict(idStr);
                if (item.GetString("kind", "") == "pc" && HybridDesk.Reserved(d, item.GetString("desk", ""))) return "unassign";
                foreach (var kv in items)
                {
                    var other = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    if (other.GetString("desk", "") == idStr)
                    {
                        var okind = other.GetString("kind", "");
                        if (okind == "pc") return "detach_pc";
                        if (StationTemplates.PARTS.Contains(okind)) return "detach_part";
                    }
                }
            }
            else if (op == "bulldoze")
            {
                var bdWhy = _BulldozeSummary(d, a).GetString("reason", "");
                if (!string.IsNullOrEmpty(bdWhy)) return bdWhy;
            }
            else if (op == "power" || op == "fault")
            {
                var device = a.GetString("id", "");
                var items = d.GetDict("items");
                if (!items.ContainsKey(device)) return "needs_wall";
                var dkind = items.GetDict(device).GetString("kind", "");
                if (dkind != "ac" && dkind != "rack") return "needs_wall";
            }
            else
            {
                return "unknown";
            }
            if (op == "remove_wall" || op == "remove_walls" || op == "set_wall_door" || op == "set_wall_window" || op == "bulldoze")
            {
                if (EquipmentRules.HangingItemLosesWall(d, _WithWallChange(d, a))) return "wall_item";
            }
            return Amount(d, a) <= cash ? "" : "cash";
        }

        private static Dictionary<string, object> _WithWallChange(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var after = new Dictionary<string, object>(d);
            var walls = DeepCopyDict(d.GetDict("walls"));
            var items = new Dictionary<string, object>(d.GetDict("items"));
            switch (a.GetString("op", ""))
            {
                case "remove_wall":
                    walls.Remove(a.GetString("edge", ""));
                    break;
                case "remove_walls":
                    foreach (var e in a.GetList("edges")) walls.Remove(e.ToString());
                    break;
                case "set_wall_door":
                    walls.GetDict(a.GetString("edge", ""))["door"] = a.GetBool("door", false);
                    break;
                case "set_wall_window":
                    foreach (var e in WindowEdges(a)) walls.GetDict(e)["window"] = a.GetBool("window", false);
                    break;
                case "bulldoze":
                    foreach (var e in a.GetList("walls")) walls.Remove(e.ToString());
                    foreach (var id in a.GetList("items")) items.Remove(id.ToString());
                    break;
            }
            after["walls"] = walls;
            after["items"] = items;
            return after;
        }

        private static readonly HashSet<string> _hiringRoles = new HashSet<string> { "systems", "dev", "support", "network", "sales" };

        public static Func<object, bool> HiringValidId = id =>
        {
            if (id is not string s) return false;
            if (_hiringRoles.Contains(s)) return true;
            var parts = s.Split('_');
            return parts.Length == 2 && _hiringRoles.Contains(parts[0]) && int.TryParse(parts[1], out var n) && n >= 2 && n.ToString() == parts[1];
        };

        private static bool IsNumber(object v) => v is int || v is long || v is float || v is double || v is decimal;

        private static Dictionary<string, object> DeepCopyDict(Dictionary<string, object> src)
        {
            return JsonHelper.ParseDict(JsonHelper.Stringify(src));
        }

        public static Vector2Int MountedPosition(Dictionary<string, object> pc, Dictionary<string, object> desk, Dictionary<string, object> move)
        {
            var old = Footprint(desk);
            var target = Footprint(new Dictionary<string, object>
            {
                { "kind", "desk" },
                { "rot", move.GetOrDefault("rot", 0) },
                { "pos", move.GetOrDefault("pos", new List<object> { 0, 0 }) },
            });
            var offset = (Two(pc.GetList("pos")) - old.Position) * 2 + Vector2Int.One - old.Size;
            var steps = MathHelpers.PosMod(move.GetInt("rot", 0) - desk.GetInt("rot", 0), 4);
            for (int i = 0; i < steps; i++)
            {
                offset = new Vector2Int(offset.Y, -offset.X);
            }
            return target.Position + (target.Size + offset - Vector2Int.One) / 2;
        }

        public static bool Apply(Dictionary<string, object> d, Dictionary<string, object> a, int cash, bool ledger = false)
        {
            if (!string.IsNullOrEmpty(Reason(d, a, cash))) return false;
            var cost = Amount(d, a);
            var firstNew = d.GetInt("next", 1);
            var op = a.GetString("op", "");
            var items = d.GetDict("items");
            if (!d.ContainsKey("items")) d["items"] = items;

            switch (op)
            {
                case "scope":
                    d["scope"] = 1;
                    d["system_ops"] = 1;
                    if (a.GetBool("passive", false)) d["passive"] = true;
                    foreach (var val in items.Values)
                    {
                        if (val is Dictionary<string, object> e && e.GetString("kind", "") == "desk")
                            e["front_legacy"] = true;
                    }
                    break;
                case "annex_floor":
                    d["annex_floor"] = true;
                    d["system_ops"] = d.GetInt("system_ops", 0) + 1;
                    break;
                case "own":
                    items[a.GetString("id", "")] = OwnedEntry(d, a.GetString("id", ""), a.GetList("at"));
                    d["system_ops"] = d.GetInt("system_ops", 0) + 1;
                    break;
                case "room":
                    _RoomState(d, a);
                    break;
                case "add_room":
                {
                    var rid = $"r{d.GetInt("next", 1)}";
                    d["next"] = d.GetInt("next", 1) + 1;
                    var r = Rect(a.GetList("rect"));
                    var side = _ActionDoorSide(a, "north");
                    var dr = DoorForSide(r, side);
                    var roomsMap = DeepCopyDict(d.GetDict("rooms"));
                    var entry = new Dictionary<string, object>
                    {
                        { "id", rid },
                        { "kind", a.GetString("kind", "server") },
                        { "rect", new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y } },
                        { "door", new List<object> { dr.X, dr.Y } },
                    };
                    if (side != "north") entry["door_side"] = side;
                    roomsMap[rid] = entry;
                    d["rooms"] = roomsMap;
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "resize_room":
                {
                    var rid = a.GetString("id", "");
                    var r = Rect(a.GetList("rect"));
                    var existing = RoomById(d, rid);
                    var side = _ActionDoorSide(a, RoomDoorSide(existing));
                    var dr = DoorForSide(r, side);
                    if (rid == "legacy")
                    {
                        d["room"] = new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
                        if (side == "north") d.Remove("room_door_side");
                        else d["room_door_side"] = side;
                    }
                    else
                    {
                        var roomsMap = DeepCopyDict(d.GetDict("rooms"));
                        var entry = DeepCopyDict(roomsMap.GetDict(rid));
                        entry["rect"] = new List<object> { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
                        entry["door"] = new List<object> { dr.X, dr.Y };
                        if (side == "north") entry.Remove("door_side");
                        else entry["door_side"] = side;
                        roomsMap[rid] = entry;
                        d["rooms"] = roomsMap;
                    }
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "rotate_room_door":
                {
                    var rid = a.GetString("id", "");
                    var side = a.GetString("door_side", "north");
                    var existing = RoomById(d, rid);
                    var r = Rect(existing.GetList("rect"));
                    var dr = DoorForSide(r, side);
                    if (rid == "legacy")
                    {
                        if (side == "north") d.Remove("room_door_side");
                        else d["room_door_side"] = side;
                    }
                    else
                    {
                        var roomsMap = DeepCopyDict(d.GetDict("rooms"));
                        var entry = DeepCopyDict(roomsMap.GetDict(rid));
                        entry["door"] = new List<object> { dr.X, dr.Y };
                        if (side == "north") entry.Remove("door_side");
                        else entry["door_side"] = side;
                        roomsMap[rid] = entry;
                        d["rooms"] = roomsMap;
                    }
                    break;
                }
                case "remove_room":
                {
                    var rid = a.GetString("id", "");
                    if (rid == "legacy")
                    {
                        d["room"] = new List<object>();
                        d.Remove("room_door_side");
                    }
                    else
                    {
                        var roomsMap = DeepCopyDict(d.GetDict("rooms"));
                        roomsMap.Remove(rid);
                        if (roomsMap.Count == 0) d.Remove("rooms");
                        else d["rooms"] = roomsMap;
                    }
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "add_wall":
                {
                    var edgeKey = a.GetString("edge", "");
                    var wallsMap = DeepCopyDict(d.GetDict("walls"));
                    if (a.ContainsKey("type"))
                    {
                        var wtype = a.GetString("type", "");
                        var specKind = FreeformWalls.WallSpec(wtype).GetString("kind", "office");
                        if (wallsMap.TryGetValue(edgeKey, out var ex) && ex is Dictionary<string, object> exDict)
                        {
                            exDict["kind"] = specKind;
                            exDict["type"] = wtype;
                        }
                        else
                        {
                            wallsMap[edgeKey] = new Dictionary<string, object> { { "kind", specKind }, { "type", wtype }, { "door", false } };
                        }
                    }
                    else
                    {
                        var kind = a.GetString("kind", "server");
                        if (wallsMap.TryGetValue(edgeKey, out var ex) && ex is Dictionary<string, object> exDict)
                        {
                            exDict["kind"] = kind;
                        }
                        else
                        {
                            wallsMap[edgeKey] = new Dictionary<string, object> { { "kind", kind }, { "door", false } };
                        }
                    }
                    d["walls"] = wallsMap;
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "add_walls":
                {
                    var wallsMapB = DeepCopyDict(d.GetDict("walls"));
                    var hasTB = a.ContainsKey("type");
                    var wtypeB = a.GetString("type", "");
                    var specKindB = hasTB ? FreeformWalls.WallSpec(wtypeB).GetString("kind", "office") : a.GetString("kind", "server");
                    foreach (var rawE in a.GetList("edges"))
                    {
                        var ek = rawE?.ToString() ?? "";
                        if (hasTB)
                        {
                            if (wallsMapB.TryGetValue(ek, out var ex) && ex is Dictionary<string, object> exDict)
                            {
                                exDict["kind"] = specKindB;
                                exDict["type"] = wtypeB;
                            }
                            else
                            {
                                wallsMapB[ek] = new Dictionary<string, object> { { "kind", specKindB }, { "type", wtypeB }, { "door", false } };
                            }
                        }
                        else
                        {
                            if (wallsMapB.TryGetValue(ek, out var ex) && ex is Dictionary<string, object> exDict)
                            {
                                exDict["kind"] = specKindB;
                            }
                            else
                            {
                                wallsMapB[ek] = new Dictionary<string, object> { { "kind", specKindB }, { "door", false } };
                            }
                        }
                    }
                    d["walls"] = wallsMapB;
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "remove_wall":
                {
                    var edgeKey = a.GetString("edge", "");
                    var wallsMap = DeepCopyDict(d.GetDict("walls"));
                    wallsMap.Remove(edgeKey);
                    if (wallsMap.Count == 0) d.Remove("walls");
                    else d["walls"] = wallsMap;
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "remove_walls":
                {
                    var wallsMapRb = DeepCopyDict(d.GetDict("walls"));
                    foreach (var rawE in a.GetList("edges"))
                        wallsMapRb.Remove(rawE?.ToString() ?? "");
                    if (wallsMapRb.Count == 0) d.Remove("walls");
                    else d["walls"] = wallsMapRb;
                    _ReconcileEquipmentSupport(d);
                    break;
                }
                case "set_wall_door":
                {
                    var edgeKey = a.GetString("edge", "");
                    var wallsMap = DeepCopyDict(d.GetDict("walls"));
                    var entry = wallsMap.GetDict(edgeKey);
                    var doorVal = a.GetBool("door", false);
                    entry["door"] = doorVal;
                    if (doorVal)
                    {
                        if (a.ContainsKey("door_type")) entry["door_type"] = a.GetString("door_type", "");
                        entry.Remove("window");
                    }
                    else
                    {
                        entry.Remove("door_type");
                    }
                    wallsMap[edgeKey] = entry;
                    d["walls"] = wallsMap;
                    break;
                }
                case "set_wall_window":
                {
                    var wallsMap = DeepCopyDict(d.GetDict("walls"));
                    foreach (var edgeKey in WindowEdges(a))
                    {
                        var entry = wallsMap.GetDict(edgeKey);
                        if (a.GetBool("window", false)) entry["window"] = true;
                        else entry.Remove("window");
                        wallsMap[edgeKey] = entry;
                    }
                    d["walls"] = wallsMap;
                    break;
                }
                case "set_floors":
                {
                    var fid = a.GetString("floor", "");
                    var floorsMap = DeepCopyDict(d.GetDict("floors"));
                    foreach (var rawC in a.GetList("cells"))
                        floorsMap[FloorTiles.CellKey(Two((List<object>)rawC))] = fid;
                    d["floors"] = floorsMap;
                    break;
                }
                case "remove_floors":
                {
                    var floorsMapR = DeepCopyDict(d.GetDict("floors"));
                    foreach (var rawC in a.GetList("cells"))
                        floorsMapR.Remove(FloorTiles.CellKey(Two((List<object>)rawC)));
                    if (floorsMapR.Count == 0) d.Remove("floors");
                    else d["floors"] = floorsMapR;
                    break;
                }
                case "put":
                case "move":
                {
                    var id = op == "move" ? a.GetString("id", "") : $"i{d.GetInt("next", 1)}";
                    var existing = op == "move" ? items.GetDict(id) : new Dictionary<string, object>();
                    var kind = op == "move" ? existing.GetString("kind", "") : a.GetString("kind", "");
                    var worker = op == "move" ? existing.GetString("worker", "") : "";
                    var tier = op == "move" ? existing.GetInt("tier", 0) : a.GetInt("tier", 0);
                    if (op == "move" && kind == "desk")
                    {
                        foreach (var val in items.Values)
                        {
                            if (val is not Dictionary<string, object> pc) continue;
                            if (!MountedKind(pc.GetString("kind", "")) || pc.GetString("desk", "") != id) continue;
                            var pos = MountedPosition(pc, existing, a);
                            pc["pos"] = new List<object> { pos.X, pos.Y };
                            pc["rot"] = MathHelpers.PosMod(pc.GetInt("rot", 0) + a.GetInt("rot", 0) - existing.GetInt("rot", 0), 4);
                        }
                    }
                    var prior = items.TryGetValue(id, out var priorRaw) && priorRaw is Dictionary<string, object> pd ? pd : new Dictionary<string, object>();
                    var newItem = new Dictionary<string, object>
                    {
                        { "kind", kind },
                        { "pos", new List<object>(a.GetList("pos")) },
                        { "rot", a.GetInt("rot", 0) },
                        { "desk", (MountedKind(kind) || !d.ContainsKey("scope")) ? a.GetString("desk", "") : "" },
                        { "power", op == "move" ? existing.GetBool("power", true) : true },
                        { "fault", op == "move" ? existing.GetBool("fault", false) : false },
                    };
                    if (tier > 0) newItem["tier"] = tier;
                    SetupEquipment(d, newItem, a.ContainsKey("freeform"), prior);
                    if (!string.IsNullOrEmpty(worker)) newItem["worker"] = worker;
                    items[id] = newItem;
                    if (op == "put") d["next"] = d.GetInt("next", 1) + 1;
                    if (a.ContainsKey("pc_tier"))
                    {
                        var pcId = $"i{d.GetInt("next", 1)}";
                        var pcItem = new Dictionary<string, object>
                        {
                            { "kind", "pc" },
                            { "pos", new List<object>(a.GetList("pos")) },
                            { "rot", a.GetInt("rot", 0) },
                            { "desk", id },
                            { "power", true },
                            { "fault", false },
                        };
                        var pcTier = a.GetInt("pc_tier", 0);
                        if (pcTier > 0) pcItem["tier"] = pcTier;
                        items[pcId] = pcItem;
                        d["next"] = d.GetInt("next", 1) + 1;
                        var parts = a.GetDict("parts");
                        foreach (var part in ACCESSORIES)
                        {
                            if (!parts.ContainsKey(part)) continue;
                            var addon = new Dictionary<string, object>
                            {
                                { "kind", part },
                                { "pos", new List<object>(a.GetList("pos")) },
                                { "rot", a.GetInt("rot", 0) },
                                { "desk", id },
                                { "power", true },
                                { "fault", false },
                            };
                            var partTier = parts.GetInt(part, 0);
                            if (partTier > 0) addon["tier"] = partTier;
                            items[$"i{d.GetInt("next", 1)}"] = addon;
                            d["next"] = d.GetInt("next", 1) + 1;
                        }
                    }
                    break;
                }
                case "reserve_slot":
                    HybridDesk.Mutate(d, a);
                    break;
                case "assign":
                {
                    var id = a.GetString("id", "");
                    var worker = a.GetString("worker", "");
                    if (worker == "")
                    {
                        items.GetDict(id).Remove("worker");
                    }
                    else
                    {
                        foreach (var val in items.Values)
                        {
                            if (val is Dictionary<string, object> item && item.GetString("worker", "") == worker)
                                item.Remove("worker");
                        }
                        items.GetDict(id)["worker"] = worker;
                    }
                    break;
                }
                case "upgrade_desk":
                {
                    var id = a.GetString("id", "");
                    if (CompanyInventory.Portable(d, id))
                    {
                        var basis = CompanyInventory._Origin(d, id, a.GetInt("legacy_day", a.GetInt("day", 1)));
                        CompanyInventory.RegisterNew(d, id, basis.GetInt("purchase_price", 0), basis.GetInt("acquired_day", 1));
                        var meta = d.GetDict("asset_meta");
                        meta.GetDict(id)["purchase_price"] = basis.GetInt("purchase_price", 0) + cost;
                        d["asset_meta"] = meta;
                    }
                    var item = items.GetDict(id);
                    item["tier"] = item.GetInt("tier", 0) + 1;
                    break;
                }
                case "remove":
                {
                    var id = a.GetString("id", "");
                    if (items.GetDict(id).GetString("kind", "") == "desk")
                    {
                        var toRemove = new List<string>();
                        foreach (var kv in items)
                        {
                            if (kv.Value is Dictionary<string, object> ch && ch.GetString("kind", "") == "chair" && ch.GetString("desk", "") == id)
                                toRemove.Add(kv.Key);
                        }
                        foreach (var key in toRemove)
                        {
                            items.Remove(key);
                            CompanyInventory.Forget(d, key);
                        }
                    }
                    items.Remove(id);
                    CompanyInventory.Forget(d, id);
                    break;
                }
                case "bulldoze":
                {
                    var bdApp = _BulldozeSummary(d, a);
                    var bdWalls = bdApp.GetList("walls");
                    if (bdWalls.Count > 0)
                    {
                        var wallsBd = DeepCopyDict(d.GetDict("walls"));
                        foreach (var ek in bdWalls) wallsBd.Remove(ek?.ToString() ?? "");
                        if (wallsBd.Count == 0) d.Remove("walls");
                        else d["walls"] = wallsBd;
                    }
                    var bdFloors = bdApp.GetList("floors");
                    if (bdFloors.Count > 0)
                    {
                        var floorsBd = DeepCopyDict(d.GetDict("floors"));
                        foreach (var fc in bdFloors) floorsBd.Remove(FloorTiles.CellKey(Two((List<object>)fc)));
                        if (floorsBd.Count == 0) d.Remove("floors");
                        else d["floors"] = floorsBd;
                    }
                    var bdItems = bdApp.GetList("items");
                    foreach (var idObj in bdItems)
                    {
                        var id = idObj?.ToString() ?? "";
                        if (items.ContainsKey(id) && items.GetDict(id).GetString("kind", "") == "desk")
                        {
                            var toRemove = new List<string>();
                            foreach (var kv in items)
                            {
                                if (kv.Value is Dictionary<string, object> ch && ch.GetString("kind", "") == "chair" && ch.GetString("desk", "") == id)
                                    toRemove.Add(kv.Key);
                            }
                            foreach (var key in toRemove)
                            {
                                items.Remove(key);
                                CompanyInventory.Forget(d, key);
                            }
                        }
                    }
                    foreach (var idObj in bdItems)
                    {
                        var id = idObj?.ToString() ?? "";
                        if (items.ContainsKey(id))
                        {
                            items.Remove(id);
                            CompanyInventory.Forget(d, id);
                        }
                    }
                    if (bdWalls.Count > 0) _ReconcileEquipmentSupport(d);
                    break;
                }
                case "power":
                {
                    var item = items.GetDict(a.GetString("id", ""));
                    item["power"] = !item.GetBool("power", true);
                    break;
                }
                case "fault":
                {
                    var item = items.GetDict(a.GetString("id", ""));
                    item["fault"] = !item.GetBool("fault", false);
                    break;
                }
                default:
                    if (StationTemplates.IsOp(op)) StationTemplates.Mutate(d, a);
                    else if (CompanyInventory.IsOp(op)) CompanyInventory.Mutate(d, a);
                    break;
            }

            if (a.ContainsKey("day") && (op == "put" || op == "template_batch" || op == "place_blueprint"))
            {
                var nextInt = d.GetInt("next", 1);
                var dayInt = a.GetInt("day", 1);
                for (int serial = firstNew; serial < nextInt; serial++)
                {
                    var key = $"i{serial}";
                    var item = items.GetDict(key);
                    CompanyInventory.RegisterNew(d, key, Price(item.GetString("kind", ""), item.GetInt("tier", 0)), dayInt);
                }
            }
            if (op != "scope" && op != "own" && op != "annex_floor")
                d.Remove("passive");
            var record = DeepCopyDict(a);
            record["charge"] = ledger ? cost : 0;
            d.GetList("log").Add(record);
            _navRev++;
            return true;
        }

        private static object _CanonicalSort(object v)
        {
            if (v is Dictionary<string, object> dict)
            {
                var sorted = new SortedDictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in dict)
                    sorted[kv.Key] = _CanonicalSort(kv.Value);
                return sorted;
            }
            if (v is List<object> list)
            {
                var copy = new List<object>(list.Count);
                foreach (var item in list)
                    copy.Add(_CanonicalSort(item));
                return copy;
            }
            return v;
        }

        public static bool PayloadEqual(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            return JsonHelper.Stringify(_CanonicalSort(a)) == JsonHelper.Stringify(_CanonicalSort(b));
        }

        public static Dictionary<string, object> Validate(Dictionary<string, object> raw)
        {
            if (raw.GetOrDefault("log") is not List<object> rawLog || rawLog.Count > MAX_LOG)
                return new Dictionary<string, object>();
            var d = Seed();
            if (raw.GetBool("open_floor", false)) d["open_floor"] = true;
            if (raw.GetBool("empty_lot", false)) d["empty_lot"] = true;
            var charges = new Dictionary<string, object>();
            var early = 0;
            var amounts = new Dictionary<string, object>();
            foreach (var rawA in rawLog)
            {
                if (rawA is not Dictionary<string, object> a) return new Dictionary<string, object>();
                var chargeObj = a.GetOrDefault("charge");
                if (!IsNumber(chargeObj) || !Integer(Math.Abs(Convert.ToDouble(chargeObj)), 1000000))
                    return new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(Reason(d, a, 1000000))) return new Dictionary<string, object>();
                var cost = Amount(d, a);
                var idxKey = d.GetList("log").Count.ToString();
                if (cost != 0) amounts[idxKey] = cost;
                var chargeInt = (int)Convert.ToDouble(chargeObj);
                if (chargeInt != 0)
                {
                    if (chargeInt != cost) return new Dictionary<string, object>();
                    charges[idxKey] = cost;
                }
                else
                {
                    early += cost;
                }
                if (!Apply(d, a, 1000000, chargeInt != 0)) return new Dictionary<string, object>();
            }
            if (!PayloadEqual(d, raw)) return new Dictionary<string, object>();
            return new Dictionary<string, object>
            {
                { "charges", charges },
                { "early", early },
                { "amounts", amounts },
            };
        }

        public static bool Obstructed(Dictionary<string, object> d, Vector3 a, Vector3 b)
        {
            foreach (var val in d.GetDict("items").Values)
            {
                if (val is not Dictionary<string, object> e || !Solid(e)) continue;
                var f = Footprint(e);
                var lo = Ground(f.Position);
                var hi = Ground(f.End);
                if (b.X > lo.X - 0.14f && b.X < hi.X + 0.14f && b.Z > lo.Z - 0.14f && b.Z < hi.Z + 0.14f)
                    return true;
            }
            var cs = (float)C.GetDouble("cell", 0.48);
            foreach (var rm in AllRooms(d))
            {
                var r = Rect(rm.GetList("rect"));
                if (r.Area <= 0) continue;
                var p = Ground(r.Position);
                var q = Ground(r.End);
                var side = RoomDoorSide(rm);
                var dr = Ground(RoomDoor(rm));
                if (b.Z >= p.Z - 0.13f && b.Z <= q.Z + 0.13f)
                {
                    if (Math.Abs(b.X - p.X) < 0.13f || (a.X - p.X) * (b.X - p.X) < 0)
                        if (side != "west" || b.Z < dr.Z + 0.12f || b.Z > dr.Z + cs - 0.12f) return true;
                    if (Math.Abs(b.X - q.X) < 0.13f || (a.X - q.X) * (b.X - q.X) < 0)
                        if (side != "east" || b.Z < dr.Z + 0.12f || b.Z > dr.Z + cs - 0.12f) return true;
                }
                if (b.X >= p.X - 0.13f && b.X <= q.X + 0.13f)
                {
                    if (Math.Abs(b.Z - q.Z) < 0.13f || (a.Z - q.Z) * (b.Z - q.Z) < 0)
                        if (side != "south" || b.X < dr.X + 0.12f || b.X > dr.X + cs - 0.12f) return true;
                    if (Math.Abs(b.Z - p.Z) < 0.13f || (a.Z - p.Z) * (b.Z - p.Z) < 0)
                        if (side != "north" || b.X < dr.X + 0.12f || b.X > dr.X + cs - 0.12f) return true;
                }
            }
            var wd = d.GetDict("walls");
            if (wd.Count > 0)
            {
                var ca = Cell(a);
                var cb = Cell(b);
                var loX = Math.Min(ca.X, cb.X) - 1;
                var hiX = Math.Max(ca.X, cb.X) + 1;
                var loY = Math.Min(ca.Y, cb.Y) - 1;
                var hiY = Math.Max(ca.Y, cb.Y) + 1;
                var origin = C.GetList("origin");
                var ox = origin.Count > 0 ? Convert.ToSingle(origin[0]) : 0f;
                var oy = origin.Count > 1 ? Convert.ToSingle(origin[1]) : 0f;
                for (int y = loY; y <= hiY; y++)
                {
                    var wz = oy + y * cs;
                    var zHit = Math.Abs(b.Z - wz) < 0.13f || (a.Z - wz) * (b.Z - wz) < 0;
                    for (int x = loX; x <= hiX; x++)
                    {
                        var wx = ox + x * cs;
                        if (zHit)
                        {
                            var hk = $"h:{x},{y}";
                            if (wd.ContainsKey(hk) && !wd.GetDict(hk).GetBool("door", false))
                            {
                                var xLo = wd.GetDict($"h:{x - 1},{y}").GetBool("door", false) ? wx + 0.02f : wx - 0.13f;
                                var xHi = wd.GetDict($"h:{x + 1},{y}").GetBool("door", false) ? wx + cs - 0.02f : wx + cs + 0.13f;
                                if (b.X >= xLo && b.X <= xHi) return true;
                            }
                        }
                        if (Math.Abs(b.X - wx) < 0.13f || (a.X - wx) * (b.X - wx) < 0)
                        {
                            var vk = $"v:{x},{y}";
                            if (wd.ContainsKey(vk) && !wd.GetDict(vk).GetBool("door", false))
                            {
                                var zLo = wd.GetDict($"v:{x},{y - 1}").GetBool("door", false) ? wz + 0.02f : wz - 0.13f;
                                var zHi = wd.GetDict($"v:{x},{y + 1}").GetBool("door", false) ? wz + cs - 0.02f : wz + cs + 0.13f;
                                if (b.Z >= zLo && b.Z <= zHi) return true;
                            }
                        }
                    }
                }
            }
            return false;
        }
    }
}
