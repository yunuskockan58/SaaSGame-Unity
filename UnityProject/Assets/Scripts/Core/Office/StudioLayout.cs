using System;
using System.Collections.Generic;
using System.Numerics;

namespace SaaSGame.Core.Office
{
    public class StudioLayout
    {
        public static readonly Dictionary<string, object> C = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/studio_catalog.json"));
        public static readonly int MAX_PLAYER_ACTIONS = 1200;
        public static readonly int MAX_LOG = 1232;
        private static int _navRev = 0;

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
            copy["items"] = new Dictionary<string, object>((Dictionary<string, object>)source["items"]);
            copy["log"] = new List<object>((List<object>)source["log"]);

            foreach (var key in new List<string> { "depot", "asset_meta", "templates", "desk_slots", "rooms", "walls", "floors" })
            {
                if (source.ContainsKey(key))
                {
                    copy[key] = new Dictionary<string, object>((Dictionary<string, object>)source[key]);
                }
            }

            return copy;
        }

        public static Vector2Int Cell(Vector3 w)
        {
            return new Vector2Int(
                (int)Math.Floor((w.X - (float)C.GetDict("origin").GetInt("x")) / (float)C.GetDict("cell").GetInt("x")),
                (int)Math.Floor((w.Z - (float)C.GetDict("origin").GetInt("y")) / (float)C.GetDict("cell").GetInt("y"))
            );
        }

        public static Vector3 Ground(Vector2Int c)
        {
            return new Vector3(
                (float)C.GetDict("origin").GetInt("x") + c.X * (float)C.GetDict("cell").GetInt("x"),
                0,
                (float)C.GetDict("origin").GetInt("y") + c.Y * (float)C.GetDict("cell").GetInt("y")
            );
        }

        public static Vector2Int Two(List<object> a)
        {
            return new Vector2Int((int)(double)a[0], (int)(double)a[1]);
        }

        public static RectInt Rect(List<object> a)
        {
            return a.Count == 4 ? new RectInt(Two(a.GetRange(0, 2)), Two(a.GetRange(2, 2))) : new RectInt();
        }

        public static RectInt Bounds()
        {
            return new RectInt(Vector2Int.Zero, Two(C.GetDict("grid")));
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
                return Rect(C.GetDict("regions").GetDict("office")).Contains(c) || (d.GetBool("annex_floor", false) && Rect(C.GetDict("regions").GetDict("annex")).Contains(c));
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

        private static bool _RoomRectShape(object a)
        {
            if (!(a is List<object>) || ((List<object>)a).Count != 4)
            {
                return false;
            }
            for (int i = 0; i < 2; i++)
            {
                var v = ((List<object>)a)[i];
                if (!(v is int || v is double) || !double.IsFinite((double)v) || (int)(double)v != (double)v || Math.Abs((int)(double)v) > 64)
                {
                    return false;
                }
            }
            for (int i = 2; i < 4; i++)
            {
                var v = ((List<object>)a)[i];
                if (!(v is int || v is double) || !double.IsFinite((double)v) || (int)(double)v != (double)v || (int)(double)v < 1 || (int)(double)v > 64)
                {
                    return false;
                }
            }
            return true;
        }

        private static string _RoomFloorReason(Dictionary<string, object> d, RectInt r, string ignoreId = "", string side = "north")
        {
            if (Rect(C.GetDict("regions").GetDict("annex")).Intersects(r))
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
            if (!WorkFloor(d, dr) || !WorkFloor(d, outside) || Rect(C.GetDict("regions").GetDict("annex")).Contains(outside))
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
                if (rr.Intersects(r) || r.Contains(room_door_outside(rm)) || rr.Contains(outside))
                {
                    return "room_overlap";
                }
            }
            return "";
        }

        private static void _ReconcileEquipmentSupport(Dictionary<string, object> d)
        {
            if (((Dictionary<string, object>)d["items"]).Count == 0)
            {
                return;
            }
            foreach (var id in ((Dictionary<string, object>)d["items"]).Keys)
            {
                var item = ((Dictionary<string, object>)d["items"])[id];
                if (!new List<string> { "rack", "ac" }.Contains(item.GetString("kind", "")))
                {
                    continue;
                }
                var f = Footprint(item);
                var r = ServerRoomEnclosing(d, f);
                var needsPortable = (!r.area > 0 && !item.GetBool("portable_floor", false));
                var needsSupportChange = WallAc(item) && (WallAttached(item) != (r.area > 0 && f.Position.Y == r.Position.Y + r.Size.Y - 1));
                if (needsPortable || needsSupportChange)
                {
                    var converted = new Dictionary<string, object>(item);
                    SetupEquipment(d, converted, true, item);
                    ((Dictionary<string, object>)d["items"])[id] = converted;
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

        public static readonly List<string> ACCESSORIES = new List<string> { "chair", "monitor", "headset", "lamp" };

        public static bool MountedKind(string kind)
        {
            return kind == "pc" || ACCESSORIES.Contains(kind);
        }

        public static bool StationPurchase(string kind)
        {
            return new List<string> { "desk", "plant", "sofa", "snack", "meeting", "project_board", "ops_kiosk" }.Contains(kind) || MountedKind(kind);
        }

        public static bool WallAc(Dictionary<string, object> e)
        {
            return e.GetString("kind", "") == "ac" && (int)e.GetDouble("tier", 0) == 0;
        }

        public static bool WallAttached(Dictionary<string, object> e)
        {
            return WallAc(e) && !(bool)e.GetBool("open_support", false);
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
            var r = ServerRoomEnclosing(d, Footprint(e));
            if (WallAc(e) && (!r.area > 0 || !r.Encloses(Footprint(e)) || Footprint(e).Position.Y != r.Position.Y + r.Size.Y - 1))
            {
                e["open_support"] = true;
            }
            else
            {
                e.Remove("open_support");
            }
        }

        public static bool Solid(Dictionary<string, object> e)
        {
            return !MountedKind(e.GetString("kind", "")) && !WallAttached(e) && e.GetString("kind", "") != "decor_rug";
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
            var a = Rect(C.GetDict("regions").GetDict("annex"));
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
            var pos = at == null ? new List<object> { (int)(double)spec[1], (int)(double)spec[2] } : at;
            var e = new Dictionary<string, object>
            {
                { "kind", spec[0] },
                { "pos", new List<object> { (int)(double)pos[0], (int)(double)pos[1] } },
                { "rot", (int)(double)spec[3] },
                { "desk", "" },
                { "power", true },
                { "fault", false }
            };
            if (id == "legacy_pc")
            {
                if (!((Dictionary<string, object>)d["items"]).ContainsKey("legacy_desk"))
                {
                    return new Dictionary<string, object>();
                }
                e["pos"] = new List<object> { (int)(double)((Dictionary<string, object>)d["items"]["legacy_desk"])["pos"][0], (int)(double)((Dictionary<string, object>)d["items"]["legacy_desk"])["pos"][1] };
                e["rot"] = (int)(double)((Dictionary<string, object>)d["items"]["legacy_desk"])["rot"];
                e["desk"] = "legacy_desk";
                if (at != null && Two((List<object>)at) != Two((List<object>)e["pos"]))
                {
                    return new Dictionary<string, object>();
                }
            }
            return ItemReason(d, e, id) == "" ? e : new Dictionary<string, object>();
        }

        public static List<Vector2Int> OwnedPositions(Dictionary<string, object> d, string id)
        {
            if (id == "legacy_pc" && ((Dictionary<string, object>)d["items"]).ContainsKey("legacy_desk"))
            {
                return new List<Vector2Int> { Two((List<object>)((Dictionary<string, object>)d["items"])["legacy_desk"]["pos"]) };
            }
            var spec = (List<object>)C.GetDict("owned")[id];
            var area = Rect(C.GetDict("regions").ContainsKey(id) ? C.GetDict("regions").GetDict(id) : C.GetDict("regions").GetDict("office"));
            var cells = new List<Vector2Int>();
            for (int y = area.Position.Y; y < area.Position.Y + area.Size.Y; y++)
            {
                for (int x = area.Position.X; x < area.Position.X + area.Size.X; x++)
                {
                    cells.Add(new Vector2Int(x, y));
                }
            }
            var start = new Vector2Int((int)(double)spec[1], (int)(double)spec[2]);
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
            return tier == 0 ? (int)(double)asset["cost"] : (int)(double)asset.GetDict("upgrades")[tier - 1]["cost"];
        }

        public static double Rate(string kind, int tier = 0)
        {
            return tier == 0 ? 1.0 : (double)C.GetDict("assets").GetDict(kind).GetDict("upgrades")[tier - 1]["rate"];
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
                var t = (int)(double)d.GetDict("items").GetOrDefault(a.GetString("id", ""), new Dictionary<string, object>()).GetDouble("tier", 0);
                return t >= 0 && t < 2 ? Price("desk", t + 1) - Price("desk", t) : 0;
            }
            if (a.GetString("op", "") == "put")
            {
                var total = Price(a.GetString("kind", ""), (int)(double)a.GetOrDefault("tier", 0)) + (a.ContainsKey("pc_tier") ? Price("pc", (int)(double)a["pc_tier"]) : 0);
                foreach (var part in a.GetDict("parts"))
                {
                    total += Price(part.Key, (int)(double)part.Value);
                }
                return total;
            }
            if (a.GetString("op", "") == "room")
            {
                var q = Rect(a.GetList("rect"));
                var old = Rect(d.GetList("room"));
                return Math.Max(0, (q.Size.X + q.Size.Y - old.Size.X - old.Size.Y) * 2 * (int)(double)C.GetDict("room")["wall"]) + (d.GetList("room").Count > 0 ? 0 : (int)(double)C.GetDict("room")["door"]);
            }
            if (a.GetString("op", "") == "add_room")
            {
                var q = Rect(a.GetList("rect"));
                return (q.Size.X + q.Size.Y) * 2 * (int)(double)C.GetDict("room")["wall"] + (int)(double)C.GetDict("room")["door"];
            }
            if (a.GetString("op", "") == "resize_room")
            {
                var cur = RoomById(d, a.GetString("id", ""));
                var old = Rect(cur.GetList("rect"));
                var q = Rect(a.GetList("rect"));
                return Math.Max(0, (q.Size.X + q.Size.Y - old.Size.X - old.Size.Y) * 2 * (int)(double)C.GetDict("room")["wall"]);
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
                    var newCost = (int)(double)FreeformWalls.WallSpec(wtype).GetOrDefault("cost", C.GetDict("room")["wall"]);
                    if (existing != null)
                    {
                        var oldCost = (int)(double)FreeformWalls.WallSpec(FreeformWalls.WallTypeFor(existing)).GetOrDefault("cost", C.GetDict("room")["wall"]);
                        return Math.Max(0, newCost - oldCost);
                    }
                    return newCost;
                }
                if (existing != null)
                {
                    return 0;
                }
                return (int)(double)C.GetDict("room")["wall"];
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
                var newCostB = hasT ? (int)(double)FreeformWalls.WallSpec(wtypeB).GetOrDefault("cost", C.GetDict("room")["wall"]) : (int)(double)C.GetDict("room")["wall"];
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
                            var oldCostB = (int)(double)FreeformWalls.WallSpec(FreeformWalls.WallTypeFor(ex)).GetOrDefault("cost", C.GetDict("room")["wall"]);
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
                if (existing != null && (bool)existing.GetOrDefault("door", false))
                {
                    if (a.ContainsKey("door_type"))
                    {
                        var dt = a.GetString("door_type", "");
                        var newDCost = (int)(double)FreeformWalls.DoorSpec(dt).GetOrDefault("cost", C.GetDict("room")["door"]);
                        if (!(bool)existing.GetOrDefault("door", false))
                        {
                            return newDCost;
                        }
                        var oldDCost = (int)(double)FreeformWalls.DoorSpec(FreeformWalls.DoorTypeFor(existing)).GetOrDefault("cost", C.GetDict("room")["door"]);
                        return Math.Max(0, newDCost - oldDCost);
                    }
                    if (!(bool)existing.GetOrDefault("door", false))
                    {
                        return (int)(double)C.GetDict("room")["door"];
                    }
                }
                return 0;
            }
            if (a.GetString("op", "") == "set_wall_window")
            {
                var edgeKey = a.GetString("edge", "");
                var existing = d.GetDict("walls").GetDict(edgeKey);
                if (existing != null)
                {
                    var want = (bool)a.GetOrDefault("window", false);
                    var had = (bool)existing.GetOrDefault("window", false);
                    if (want && !had)
                    {
                        return FreeformWalls.WindowCost;
                    }
                    if (!want && had)
                    {
                        return -FreeformWalls.WindowRefund;
                    }
                }
                return 0;
            }
            if (a.GetString("op", "") == "set_floors")
            {
                var fid = a.GetString("floor", "");
                var fspec = FloorTiles.Spec(fid);
                if (fspec.Count == 0)
                {
                    return 0;
                }
                var unitCost = (int)(double)fspec.GetOrDefault("cost", 0);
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
                            refund = (int)(double)FloorTiles.Spec(curFid).GetOrDefault("cost", 0) / 2;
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
                        refundR += (int)(double)curSpec.GetOrDefault("cost", 0) / 2;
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
                return -(int)(double)bd.GetOrDefault("refund", 0);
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
                    refund += (int)(double)FloorTiles.Spec(curFid).GetOrDefault("cost", 0) / 2;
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
                refund += Price(it.GetString("kind", ""), (int)(double)it.GetOrDefault("tier", 0)) / 2;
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
                if (!(n is int || n is double) || !double.IsFinite((double)n) || (int)(double)n != (double)n || Math.Abs((int)(double)n) > 64)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool Integer(object v, int limit)
        {
            return (v is int || v is double) && (double)v >= 0 && (double)v <= limit && (int)(double)v == (double)v;
        }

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
                    if (Solid(e) && (f.Contains(entry) || (d.GetBool("annex_floor", false) && (f.Contains(new Vector2Int(10, -5)) || f.Contains(new Vector2Int(12, -5)))))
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
                if (!((Dictionary<string, object>)d["items"]).ContainsKey(e.GetString("desk", "")) || ((Dictionary<string, object>)d["items"])[e.GetString("desk", "")].GetString("kind", "") != "desk" || !Footprint(((Dictionary<string, object>)d["items"])[e.GetString("desk", "")]).Contains(f.Position))
                {
                    return "needs_desk";
                }
                foreach (var k in ((Dictionary<string, object>)d["items"]).Keys)
                {
                    if (k != id && ((Dictionary<string, object>)d["items"])[k].GetString("kind", "") == e.GetString("kind", "") && ((Dictionary<string, object>)d["items"])[k].GetString("desk", "") == e.GetString("desk", ""))
                    {
                        return "occupied";
                    }
                }
                return "";
            }
            if (isEmptyLot)
            {
                if (EquipmentRules.RequiresWallMount(e.GetString("kind", ""), (int)(double)e.GetOrDefault("tier", 0)) && !EquipmentRules.HasAdjacentWall(d, f.Position, f.Size))
                {
                    return "needs_wall";
                }
            }
            else
            {
                if (new List<string> { "rack", "ac" }.Contains(e.GetString("kind", "")) && !e.GetBool("portable_floor", false) && !srv.area > 0)
                {
                    return "needs_room";
                }
                if (WallAttached(e) && (!srv.area > 0 || f.Position.Y != srv.Position.Y + srv.Size.Y - 1))
                {
                    return "needs_wall";
                }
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
                if (!WallAttached(e))
                {
                    var opening = RoomDoor(rm);
                    var outside = RoomDoorOutside(rm);
                    if (f.Contains(opening) || f.Contains(outside))
                    {
                        return "doorway";
                    }
                }
            }
            foreach (var k in ((Dictionary<string, object>)d["items"]).Keys)
            {
                if (k == id)
                {
                    continue;
                }
                var o = ((Dictionary<string, object>)d["items"])[k];
                if (e.GetString("kind", "") == "ac" && o.GetString("kind", "") == "ac" && f.Intersects(Footprint(o)))
                {
                    return "occupied";
                }
                if ((e.GetBool("open_support", false) || o.GetBool("open_support", false)) && f.Intersects(Footprint(o)))
                {
                    return "occupied";
                }
                if (!WallAttached(e) && !WallAttached(o) && !MountedKind(o.GetString("kind", "")) && f.Intersects(Footprint(o)))
                {
                    if (e.GetString("kind", "") != "decor_rug" && o.GetString("kind", "") != "decor_rug" || e.GetString("kind", "") == o.GetString("kind", ""))
                    {
                        return "occupied";
                    }
                }
            }
            return "";
        }

        private static void _RoomState(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            d["room"] = new List<object> { (int)(double)a.GetList("rect")[0], (int)(double)a.GetList("rect")[1], (int)(double)a.GetList("rect")[2], (int)(double)a.GetList("rect")[3] };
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
            foreach (var id in ((Dictionary<string, object>)d["items"]).Keys)
            {
                var item = ((Dictionary<string, object>)d["items"])[id];
                if (!new List<string> { "rack", "ac" }.Contains(item.GetString("kind", "")))
                {
                    continue;
                }
                var f = Footprint(item);
                if ((!r.Encloses(f) && !item.GetBool("portable_floor", false)) || (WallAttached(item) && (!r.Encloses(f) || f.Position.Y != r.Position.Y + r.Size.Y - 1)))
                {
                    var converted = new Dictionary<string, object>(item);
                    SetupEquipment(d, converted, true, item);
                    ((Dictionary<string, object>)d["items"])[id] = converted;
                }
            }
        }

        public static Dictionary<string, object> Component(Dictionary<string, object> d, string id, string kind)
        {
            foreach (var item in ((Dictionary<string, object>)d["items"]).Values)
            {
                if (item.GetString("kind", "") == kind && item.GetString("desk", "") == id)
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
                    result[item.GetString("kind", "")] = (int)(double)item.GetOrDefault("tier", 0);
                }
            }
            return result;
        }

        public static int SeatTier(Dictionary<string, object> d, string id)
        {
            return MathHelpers.Clampi(Math.Max((int)(double)((Dictionary<string, object>)d["items"])[id].GetOrDefault("tier", 0), (int)(double)Component(d, id, "chair").GetOrDefault("tier", 0)), 0, 2);
        }

        public static double Speed(Dictionary<string, object> d, string id)
        {
            var pc = Computer(d, id);
            if (pc.Count == 0)
            {
                return 1.0;
            }
            return Rate("desk", (int)(double)((Dictionary<string, object>)d["items"])[id].GetOrDefault("tier", 0)) * Rate("pc", (int)(double)pc.GetOrDefault("tier", 0));
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var op = a.GetString("op", "");
            if (((List<object>)d["log"]).Count >= MAX_LOG)
            {
                return "layout_limit";
            }
            if (a.ContainsKey("freeform") && (!Integer(a["freeform"], 1) || (int)(double)a["freeform"] != 1 || !new List<string> { "room", "put", "move", "install" }.Contains(op)))
            {
                return "unknown";
            }
            if (op == "scope")
            {
                return !d.ContainsKey("scope") && a.GetBool("passive", false) is bool ? "" : "unknown";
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
                if (!(at is List<object>) || at.Count != 2 || !Integer(at[0], 15) || !(at[1] is int || at[1] is double) || !Integer(-(int)(double)at[1], 9))
                {
                    return "bounds";
                }
                return !OwnedEntry(d, key, at).Count > 0 ? "occupied" : "";
            }
            if (((List<object>)d["
