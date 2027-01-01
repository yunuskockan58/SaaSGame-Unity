using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class StudioNavigation
    {
        public static readonly double STEP = 0.24;
        private static readonly Vector3 INF = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        public static Vector3 P(Int2 v)
        {
            return new Vector3(v.X * (float)STEP, 0, v.Y * (float)STEP);
        }

        public static Int2 G(Vector3 v)
        {
            return new Int2((int)Math.Round(v.X / STEP), (int)Math.Round(v.Z / STEP));
        }

        public static bool Scoped(Dictionary<string, object> d)
        {
            return d.GetOrDefault<int>("scope", 0) == 1;
        }

        public static bool AnnexOpen(Dictionary<string, object> d, bool annex = false)
        {
            return annex || d.GetOrDefault<bool>("annex_floor", false);
        }

        public static bool Interior(Vector3 b, bool annex)
        {
            if (b.X < -3.10 || b.Z > 8.85) return false;
            if (b.Z >= 2.94) return b.X <= 4.25;
            if (b.X <= 3.40) return b.Z >= -2.60;
            if (!annex) return false;
            if (b.X < 3.76) return b.Z >= -0.39 && b.Z <= 0.86;
            return b.X <= 6.36 && b.Z >= -2.27 && b.Z <= 1.62;
        }

        public static bool EmptyLotSpace(Dictionary<string, object> d, Vector3 b)
        {
            if (!d.GetOrDefault<bool>("empty_lot", false)) return false;
            var lo = StudioLayout.Ground(new Vector2(StudioLayout.EMPTY_LOT_RECT.Position.X, StudioLayout.EMPTY_LOT_RECT.Position.Y));
            var hi = StudioLayout.Ground(new Vector2(StudioLayout.EMPTY_LOT_RECT.End.X, StudioLayout.EMPTY_LOT_RECT.End.Y));
            return b.X >= lo.X - 0.15 && b.X <= hi.X + 0.15 && b.Z >= lo.Z - 0.15 && b.Z <= hi.Z + 0.15;
        }

        /// <summary>Whether a persisted actor position is legal: the classic studio/annex bounds or anywhere on an empty lot.</summary>
        public static bool SavedPoint(Dictionary<string, object> d, double x, double z)
        {
            if (!double.IsFinite(x) || !double.IsFinite(z)) return false;
            var point = new Vector3((float)x, 0f, (float)z);
            if (d != null && EmptyLotSpace(d, point)) return true;
            if (x < -3.1 || x > 6.36 || z < -2.6 || z > 8.85) return false;
            return x <= 4.25 || Interior(point, true);
        }

        public static bool Open(Dictionary<string, object> d, Vector3 a, Vector3 b, bool annex = false)
        {
            if (!a.IsFinite() || !b.IsFinite()) return false;
            if (Scoped(d) || d.GetOrDefault<bool>("empty_lot", false))
            {
                var extra = AnnexOpen(d, annex);
                var count = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / 0.11));
                var last = a;
                for (int i = 1; i <= count; i++)
                {
                    var point = Vector3.Lerp(a, b, (float)i / count);
                    if ((!Interior(point, extra) && !EmptyLotSpace(d, point)) || StudioLayout.Obstructed(d, last, point)) return false;
                    last = point;
                }
                return true;
            }
            var vacant = d.GetOrDefault<bool>("open_floor", false);
            if (b.Z < ((vacant && b.X < -0.60) ? -2.60f : -0.46f) && (!annex || b.X < 3.75f || b.Z < -2.27f)) return false;
            if (b.Z > 8.85f || b.X < -3.10f) return false;
            if (b.X > ((annex && b.Z < 1.65f) ? 6.36f : ((b.Z < 2.94f) ? 3.08f : 4.25f))) return false;
            if (b.Z < 2.85)
            {
                if (!vacant && b.X > -2.05 && b.X < -1.02 && b.Z > 0.09 && b.Z < 1.04 && a.DistanceTo(b) > 0.01)
                {
                    if (!(a.X > -2.05 && a.X < -1.02 && a.Z > 0.09 && a.Z < 1.04)) return false;
                }
                if (!vacant && b.X > 1.83 && b.X < 3.01 && b.Z > 0.96 && b.Z < 2.08) return false;
                if (annex && ((a.X < 3.61 && b.X >= 3.61) || (a.X >= 3.61 && b.X < 3.61)) && (b.Z < -0.39 || b.Z > 0.86)) return false;
            }
            return !StudioLayout.Obstructed(d, a, b);
        }

        public static void Block(AStarGrid2D grid, float x, float z, float right, float bottom)
        {
            var lo = new Int2((int)Math.Floor(x / STEP) + 1, (int)Math.Floor(z / STEP) + 1);
            var hi = new Int2((int)Math.Ceiling(right / STEP), (int)Math.Ceiling(bottom / STEP));
            if (hi.X > lo.X && hi.Y > lo.Y) grid.FillSolidRegion(new Rect2i(lo, new Int2(hi.X - lo.X, hi.Y - lo.Y)), true);
        }

        public static List<List<object>> WallRuns(Rect2i r, object doorCell = null, string doorSide = "north")
        {
            if (!r.HasArea()) return new List<List<object>>();
            var a = StudioLayout.Ground(new Vector2(r.Position.X, r.Position.Y));
            var b = StudioLayout.Ground(new Vector2(r.End.X, r.End.Y));
            var side = StudioLayout.DOOR_SIDES.Contains(doorSide) ? doorSide : "north";
            var dc = doorCell is Int2 dci ? dci : (Int2)StudioLayout.DoorForSide(r, side);
            var door = StudioLayout.Ground(new Vector2(dc.X, dc.Y));
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.48);
            switch (side)
            {
                case "south":
                    return new List<List<object>>
                    {
                        new List<object> { new Vector3(a.X, 0, b.Z), new Vector3(door.X, 0, b.Z), "entry_left" },
                        new List<object> { new Vector3(door.X + cs, 0, b.Z), b, "entry_right" },
                        new List<object> { a, new Vector3(a.X, 0, b.Z), "left" },
                        new List<object> { new Vector3(b.X, 0, a.Z), b, "right" },
                        new List<object> { a, new Vector3(b.X, 0, a.Z), "back" }
                    };
                case "west":
                    return new List<List<object>>
                    {
                        new List<object> { a, new Vector3(a.X, 0, door.Z), "entry_top" },
                        new List<object> { new Vector3(a.X, 0, door.Z + cs), new Vector3(a.X, 0, b.Z), "entry_bottom" },
                        new List<object> { new Vector3(b.X, 0, a.Z), b, "back" },
                        new List<object> { a, new Vector3(b.X, 0, a.Z), "top" },
                        new List<object> { new Vector3(a.X, 0, b.Z), b, "bottom" }
                    };
                case "east":
                    return new List<List<object>>
                    {
                        new List<object> { new Vector3(b.X, 0, a.Z), new Vector3(b.X, 0, door.Z), "entry_top" },
                        new List<object> { new Vector3(b.X, 0, door.Z + cs), b, "entry_bottom" },
                        new List<object> { a, new Vector3(a.X, 0, b.Z), "back" },
                        new List<object> { a, new Vector3(b.X, 0, a.Z), "top" },
                        new List<object> { new Vector3(a.X, 0, b.Z), b, "bottom" }
                    };
                default:
                    return new List<List<object>>
                    {
                        new List<object> { a, door, "entry_left" },
                        new List<object> { new Vector3(door.X + 1, door.Y, door.Z), new Vector3(b.X, 0, a.Z), "entry_right" },
                        new List<object> { a, new Vector3(a.X, 0, b.Z), "left" },
                        new List<object> { new Vector3(b.X, 0, a.Z), b, "right" },
                        new List<object> { new Vector3(a.X, 0, b.Z), b, "back" }
                    };
            }
        }

        private static readonly object _compLock = new object();
        private static string _gridCacheKey = "";
        private static AStarGrid2D _gridCacheVal = null;
        private static List<int> _compCache = new List<int>();
        private static Rect2i _compRegion = new Rect2i();
        private static AStarGrid2D _compGrid = null;

        private static void _EnsureComponents(AStarGrid2D grid)
        {
            if (grid == null) return;
            lock (_compLock)
            {
                _EnsureComponentsLocked(grid);
            }
        }

        private static void _EnsureComponentsLocked(AStarGrid2D grid)
        {
            if (grid == null) return;
            var r = grid.Region;
            var w = r.Size.X;
            var h = r.Size.Y;
            var n = w * h;
            if (_compGrid == grid && _compRegion.Equals(r) && _compCache.Count == n) return;
            _compGrid = grid;
            _compRegion = r;
            if (n <= 0)
            {
                _compCache.Clear();
                return;
            }
            var comp = new List<int>(new int[n]);
            var queue = new List<int>(new int[n]);
            var ox = r.Position.X;
            var oy = r.Position.Y;
            var cid = 0;
            for (int y = 0; y < h; y++)
            {
                var rowOff = y * w;
                for (int x = 0; x < w; x++)
                {
                    var idx = rowOff + x;
                    if (comp[idx] != 0) continue;
                    if (grid.IsPointSolid(new Int2(ox + x, oy + y)))
                    {
                        comp[idx] = -1;
                        continue;
                    }
                    cid++;
                    comp[idx] = cid;
                    var head = 0;
                    var tail = 1;
                    queue[head] = idx;
                    while (head < tail)
                    {
                        var cur = queue[head];
                        head++;
                        var cx = cur % w;
                        var cy = cur / w;
                        if (cx > 0)
                        {
                            var ni = cur - 1;
                            if (comp[ni] == 0)
                            {
                                if (grid.IsPointSolid(new Int2(ox + cx - 1, oy + cy))) comp[ni] = -1;
                                else { comp[ni] = cid; queue[tail] = ni; tail++; }
                            }
                        }
                        if (cx + 1 < w)
                        {
                            var ni = cur + 1;
                            if (comp[ni] == 0)
                            {
                                if (grid.IsPointSolid(new Int2(ox + cx + 1, oy + cy))) comp[ni] = -1;
                                else { comp[ni] = cid; queue[tail] = ni; tail++; }
                            }
                        }
                        if (cy > 0)
                        {
                            var ni = cur - w;
                            if (comp[ni] == 0)
                            {
                                if (grid.IsPointSolid(new Int2(ox + cx, oy + cy - 1))) comp[ni] = -1;
                                else { comp[ni] = cid; queue[tail] = ni; tail++; }
                            }
                        }
                        if (cy + 1 < h)
                        {
                            var ni = cur + w;
                            if (comp[ni] == 0)
                            {
                                if (grid.IsPointSolid(new Int2(ox + cx, oy + cy + 1))) comp[ni] = -1;
                                else { comp[ni] = cid; queue[tail] = ni; tail++; }
                            }
                        }
                    }
                }
            }
            _compCache = comp;
        }

        private static int _ComponentOf(AStarGrid2D grid, Vector3 pos)
        {
            if (grid == null || !pos.IsFinite()) return -1;
            lock (_compLock)
            {
                _EnsureComponentsLocked(grid);
                var cell = G(pos);
                if (!_compRegion.HasPoint(cell)) return -1;
                var w = _compRegion.Size.X;
                return _compCache[(cell.Y - _compRegion.Position.Y) * w + (cell.X - _compRegion.Position.X)];
            }
        }

        public static bool SameComponent(AStarGrid2D grid, Vector3 aPos, Vector3 bPos)
        {
            var ca = _ComponentOf(grid, aPos);
            if (ca <= 0) return false;
            var cb = _ComponentOf(grid, bPos);
            return cb > 0 && ca == cb;
        }

        private static bool _SameComponentOrAnchor(Dictionary<string, object> d, AStarGrid2D grid, Vector3 aPos, Vector3 bPos, bool annex)
        {
            if (grid == null || !aPos.IsFinite() || !bPos.IsFinite()) return false;
            lock (_compLock)
            {
                _EnsureComponentsLocked(grid);
                var cellA = G(aPos);
                var ca = _compRegion.HasPoint(cellA) ? _compCache[(cellA.Y - _compRegion.Position.Y) * _compRegion.Size.X + (cellA.X - _compRegion.Position.X)] : -1;
                var cellB = G(bPos);
                var cb = _compRegion.HasPoint(cellB) ? _compCache[(cellB.Y - _compRegion.Position.Y) * _compRegion.Size.X + (cellB.X - _compRegion.Position.X)] : -1;
                if (ca > 0 && cb > 0) return ca == cb;
                if (!Scoped(d)) return false;
                var aCids = new List<int>();
                if (ca > 0) aCids.Add(ca);
                else
                {
                    foreach (var node in _Anchors(d, aPos, grid, annex))
                    {
                        if (!_compRegion.HasPoint(node)) continue;
                        var c = _compCache[(node.Y - _compRegion.Position.Y) * _compRegion.Size.X + (node.X - _compRegion.Position.X)];
                        if (c > 0 && !aCids.Contains(c)) aCids.Add(c);
                    }
                }
                if (aCids.Count == 0) return false;
                if (cb > 0) return aCids.Contains(cb);
                foreach (var node in _Anchors(d, bPos, grid, annex))
                {
                    if (!_compRegion.HasPoint(node)) continue;
                    var c = _compCache[(node.Y - _compRegion.Position.Y) * _compRegion.Size.X + (node.X - _compRegion.Position.X)];
                    if (c > 0 && aCids.Contains(c)) return true;
                }
                return false;
            }
        }

        public static AStarGrid2D MakeGrid(Dictionary<string, object> d, Vector3 start = default, bool annex = false)
        {
            var vacant = d.GetOrDefault<bool>("open_floor", false);
            var isEmptyLot = d.GetOrDefault<bool>("empty_lot", false);
            var legacyInChair = (!vacant && !Scoped(d) && !isEmptyLot && start.X > -2.05 && start.X < -1.02 && start.Z > 0.09 && start.Z < 1.04);
            var wallsVal = d.GetOrDefault<Dictionary<string, object>>("walls", new Dictionary<string, object>());
            var wallsCnt = wallsVal.Count;
            var itemsVal = d.GetOrDefault<Dictionary<string, object>>("items", new Dictionary<string, object>());
            var itemsCnt = itemsVal.Count;
            var roomsVal = d.GetOrDefault<object>("rooms", new List<object>());
            var roomsCnt = roomsVal is Dictionary<string, object> ? ((Dictionary<string, object>)roomsVal).Count : (roomsVal is List<object> ? ((List<object>)roomsVal).Count : 0);
            var logVal = d.GetOrDefault<List<object>>("log", new List<object>());
            var logCnt = logVal.Count;
            var cacheKey = $"{StudioLayout.NavRev}|{d.GetOrDefault<int>("next", 1)}|{logCnt}|{wallsCnt}|{itemsCnt}|{roomsCnt}|{JsonHelper.Stringify(d.GetOrDefault<object>("room", new List<object>()), false)}|{d.GetOrDefault<string>("room_door_side", "")}|{isEmptyLot}|{d.GetOrDefault<int>("scope", 0)}|{d.GetOrDefault<bool>("annex_floor", false)}|{vacant}|{annex}|{legacyInChair}";
            if (cacheKey == _gridCacheKey && _gridCacheVal != null) return _gridCacheVal;
            var grid = new AStarGrid2D();
            grid.Region = Scoped(d) ? new Rect2i(-12, -10, 39, 47) : new Rect2i(-12, -10, 30, 47);
            var expanded = isEmptyLot;
            if (expanded)
            {
                var r = grid.Region;
                var el = StudioLayout.EMPTY_LOT_RECT;
                r = r.Expand(G(StudioLayout.Ground(new Vector2(el.Position.X, el.Position.Y))) - new Int2(1, 1)).Expand(G(StudioLayout.Ground(new Vector2(el.End.X, el.End.Y))) + new Int2(1, 1));
                grid.Region = r;
            }
            grid.DiagonalMode = AStarDiagonalMode.Never;
            grid.Update();
            if (expanded)
            {
                var extra = AnnexOpen(d, annex);
                for (int x = grid.Region.Position.X; x < grid.Region.End.X; x++)
                {
                    for (int y = grid.Region.Position.Y; y < grid.Region.End.Y; y++)
                    {
                        var v = new Int2(x, y);
                        var pt = P(v);
                        if (!Interior(pt, extra) && !EmptyLotSpace(d, pt)) grid.SetPointSolid(v);
                    }
                }
            }
            else if (Scoped(d))
            {
                if (!AnnexOpen(d, annex)) Block(grid, 3.40f, -3, 7, 2.94f);
                else
                {
                    Block(grid, 3.40f, -3, 3.76f, -0.39f);
                    Block(grid, 3.40f, 0.86f, 3.76f, 2.94f);
                    Block(grid, 3.76f, -3, 7, -2.27f);
                    Block(grid, 3.76f, 1.62f, 7, 2.94f);
                }
                Block(grid, 4.25f, 2.939f, 7, 9);
            }
            else
            {
                Block(grid, !vacant ? -4 : -0.6f, -3, 5, -0.46f);
                Block(grid, 3.08f, -3, 5, 2.94f);
            }
            if (!vacant && !Scoped(d) && !isEmptyLot)
            {
                if (!(start.X > -2.05 && start.X < -1.02 && start.Z > 0.09 && start.Z < 1.04))
                {
                    Block(grid, -2.05f, 0.09f, -1.02f, 1.04f);
                }
                Block(grid, 1.83f, 0.96f, 3.01f, 2.08f);
            }
            foreach (var rm in StudioLayout.AllRooms(d))
            {
                var room = StudioLayout.Rect(rm.GetList("rect"));
                var side = StudioLayout.RoomDoorSide(rm);
                foreach (var run in WallRuns(room, StudioLayout.RoomDoor(rm), side))
                {
                    var a = (Vector3)run[0];
                    var b = (Vector3)run[1];
                    var tag = (string)run[2];
                    var left = tag == "entry_right" ? 0.12f : 0.13f;
                    var right = tag == "entry_left" ? 0.12f : 0.13f;
                    var top = tag == "entry_bottom" ? 0.12f : 0.13f;
                    var bottom = tag == "entry_top" ? 0.12f : 0.13f;
                    Block(grid, a.X - left, a.Z - top, b.X + right, b.Z + bottom);
                }
            }
            var freeWalls = d.GetOrDefault<Dictionary<string, object>>("walls", new Dictionary<string, object>());
            if (freeWalls.Count > 0)
            {
                foreach (var edgeKey in freeWalls.Keys)
                {
                    var w = freeWalls[edgeKey];
                    if (w.GetOrDefault<bool>("door", false)) continue;
                    var pts = FreeformWalls.EdgeEndpoints(edgeKey);
                    if (pts.Count != 2) continue;
                    var a = StudioLayout.Ground(new Vector2(pts[0].X, pts[0].Y));
                    var b = StudioLayout.Ground(new Vector2(pts[1].X, pts[1].Y));
                    Block(grid, Math.Min(a.X, b.X) - 0.13f, Math.Min(a.Z, b.Z) - 0.13f, Math.Max(a.X, b.X) + 0.13f, Math.Max(a.Z, b.Z) + 0.13f);
                }
            }
            foreach (var raw in d.GetOrDefault<Dictionary<string, object>>("items", new Dictionary<string, object>()).Values)
            {
                if (raw is not Dictionary<string, object> e || !StudioLayout.Solid(e)) continue;
                var f = StudioLayout.Footprint(e);
                var lo = StudioLayout.Ground(new Vector2(f.Position.X, f.Position.Y));
                var hi = StudioLayout.Ground(new Vector2(f.End.X, f.End.Y));
                Block(grid, lo.X - 0.14f, lo.Z - 0.14f, hi.X + 0.14f, hi.Z + 0.14f);
            }
            _gridCacheKey = cacheKey;
            _gridCacheVal = grid;
            _compGrid = null;
            _EnsureComponents(grid);
            return grid;
        }

        public static bool Reachable(AStarGrid2D grid, Vector3 start, Vector3 target)
        {
            if (!SameComponent(grid, start, target)) return false;
            return grid.IsInBoundsV(G(start)) && grid.IsInBoundsV(G(target)) && grid.GetIdPath(G(start), G(target)).Count > 0;
        }

        public static bool RoomEntryReachable(Dictionary<string, object> d, Vector3 entry, AStarGrid2D grid)
        {
            var rooms = StudioLayout.AllRooms(d);
            if (rooms.Count == 0) return true;
            var isScoped = Scoped(d);
            foreach (var rm in rooms)
            {
                var room = StudioLayout.Rect(rm.GetList("rect"));
                if (!room.HasArea()) continue;
                var side = StudioLayout.RoomDoorSide(rm);
                var outward = new Vector2(StudioLayout.DoorOutward(side).X, StudioLayout.DoorOutward(side).Y);
                var doorway = new Vector2(StudioLayout.RoomDoor(rm).X, StudioLayout.RoomDoor(rm).Y);
                if (rm.GetString("id") == "legacy")
                {
                    if (side == "north" && Reachable(grid, entry, StudioLayout.Ground(new Vector2(doorway.X + 0.50f, doorway.Y + 1.40f)))) continue;
                    var okLegacy = false;
                    var history = d.GetOrDefault<List<object>>("log", new List<object>());
                    for (int i = history.Count - 1; i >= 0; i--)
                    {
                        var command = history[i] as Dictionary<string, object>;
                        if (command.GetOrDefault<string>("op", "") != "room" && command.GetOrDefault<string>("op", "") != "resize_room" && command.GetOrDefault<string>("op", "") != "rotate_room_door") continue;
                        if (command.GetOrDefault<string>("op", "") == "room" && !command.ContainsKey("freeform")) break;
                        var threshold = StudioLayout.Ground(new Vector2(doorway.X + 0.5f, doorway.Y + 0.5f));
                        okLegacy = isScoped ? _CanReach(d, entry, threshold, grid) : Reachable(grid, entry, threshold);
                        break;
                    }
                    if (!okLegacy) return false;
                }
                else
                {
                    var threshold = StudioLayout.Ground(new Vector2(doorway.X + 0.5f, doorway.Y + 0.5f));
                    var approachPt = StudioLayout.Ground(new Vector2(doorway.X + 0.5f, doorway.Y + 0.5f) + outward);
                    var okIn = isScoped ? _CanReach(d, entry, threshold, grid) : Reachable(grid, entry, threshold);
                    var okOut = isScoped ? _CanReach(d, entry, approachPt, grid) : Reachable(grid, entry, approachPt);
                    if (!okIn || !okOut) return false;
                }
            }
            return true;
        }

        private static Vector3 _EmptyLotEntry(Dictionary<string, object> d, AStarGrid2D grid, Vector3 fallback)
        {
            if (Open(d, fallback, fallback) && _CanReach(d, fallback, fallback, grid)) return fallback;
            foreach (var cand in new List<Vector3>
            {
                new Vector3(0, 0, 12.0f),
                new Vector3(-8.0f, 0, 12.0f),
                new Vector3(8.0f, 0, 12.0f),
                new Vector3(0, 0, -8.0f),
                new Vector3(-8.0f, 0, -8.0f),
                new Vector3(8.0f, 0, -8.0f),
                new Vector3(-12.0f, 0, 0.0f),
                new Vector3(12.0f, 0, 0.0f)
            })
            {
                if (Open(d, cand, cand) && _CanReach(d, cand, cand, grid)) return cand;
            }
            var el = StudioLayout.EMPTY_LOT_RECT;
            for (int x = el.Position.X + 1; x < el.End.X - 1; x++)
            {
                foreach (var y in new List<int> { el.Position.Y + 1, el.End.Y - 2 })
                {
                    var pt = StudioLayout.Ground(new Vector2(x + 0.5f, y + 0.5f));
                    if (Open(d, pt, pt) && _CanReach(d, pt, pt, grid)) return pt;
                }
            }
            return fallback;
        }

        public static string Certified(Dictionary<string, object> d)
        {
            var entry = new Vector3(0, 0, 2.64f);
            var grid = MakeGrid(d);
            if (d.GetOrDefault<bool>("empty_lot", false)) entry = _EmptyLotEntry(d, grid, entry);
            if (Scoped(d) && (!Open(d, entry, entry) || !_CanReach(d, entry, entry, grid))) return "no_door_route";
            if (!RoomEntryReachable(d, entry, grid)) return "no_door_route";
            if (Scoped(d))
            {
                if (AnnexOpen(d) && !_CanReach(d, entry, new Vector3(3.84f, 0, 0.24f), grid)) return "no_door_route";
                foreach (var raw in d.GetOrDefault<Dictionary<string, object>>("items", new Dictionary<string, object>()).Values)
                {
                    if (raw is not Dictionary<string, object> e) continue;
                    if (e.GetOrDefault<string>("kind", "") == "desk" && !SeatSpot(d, entry, e, false, grid).IsFinite()) return "no_desk_route";
                    if (ServiceKind(e.GetOrDefault<string>("kind", "")) && !ServiceSpot(d, entry, e, false, grid).IsFinite()) return "no_facility_route";
                }
                return "";
            }
            foreach (var raw in d.GetOrDefault<Dictionary<string, object>>("items", new Dictionary<string, object>()).Values)
            {
                if (raw is not Dictionary<string, object> e) continue;
                if (e.GetOrDefault<string>("kind", "") == "project_board" || e.GetOrDefault<string>("kind", "") == "ops_kiosk")
                {
                    if (!ServiceSpot(d, entry, e, false, grid).IsFinite()) return "no_facility_route";
                }
                if (SocialKind(e.GetOrDefault<string>("kind", "")))
                {
                    if (!ServiceSpot(d, entry, e, false, grid).IsFinite()) return "no_facility_route";
                }
                if (e.GetOrDefault<string>("kind", "") != "desk") continue;
                var f = StudioLayout.Footprint(e);
                if (Approach(d, entry, f, grid) == INF) return "no_desk_route";
            }
            return "";
        }

        public static Vector3 Approach(Dictionary<string, object> d, Vector3 entry, Rect2i f, AStarGrid2D grid = null)
        {
            if (grid == null) grid = MakeGrid(d, entry);
            var mid = new Vector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f);
            var attempts = new List<Vector2>
            {
                new Vector2(mid.X, f.End.Y + 0.65f),
                new Vector2(mid.X, f.Position.Y - 0.65f),
                new Vector2(f.End.X + 0.65f, mid.Y),
                new Vector2(f.Position.X - 0.65f, mid.Y)
            };
            foreach (var spot in attempts)
            {
                var p1 = StudioLayout.Ground(new Vector2(spot.X, spot.Y));
                if (Open(d, p1, p1) && Reachable(grid, entry, p1)) return p1;
            }
            return INF;
        }

        public static List<Vector3> Route(Dictionary<string, object> d, Vector3 start, Vector3 target, bool annex = false)
        {
            if (!start.IsFinite() || !target.IsFinite()) return new List<Vector3>();
            if (Scoped(d)) return _ScopedRoute(d, start, target, MakeGrid(d, start, annex), annex);
            var s = G(start);
            var t = G(target);
            if (!annex)
            {
                var grid = MakeGrid(d, start);
                if (!grid.IsInBoundsV(s) || !grid.IsInBoundsV(t)) return new List<Vector3>();
                var result = new List<Vector3>();
                var last = start;
                foreach (var cell in grid.GetIdPath(s, t))
                {
                    if (cell == s) continue;
                    var next = P(cell);
                    if (!Open(d, last, next)) return SmoothPath(d, start, FallbackRoute(d, start, target, annex), annex);
                    result.Add(next);
                    last = next;
                }
                return SmoothPath(d, start, result, annex);
            }
            return SmoothPath(d, start, FallbackRoute(d, start, target, annex), annex);
        }

        private static List<Vector3> FallbackRoute(Dictionary<string, object> d, Vector3 start, Vector3 target, bool annex)
        {
            if (!annex || Scoped(d) || d.GetOrDefault<bool>("empty_lot", false))
            {
                var grid = MakeGrid(d, start, annex);
                if (!_SameComponentOrAnchor(d, grid, start, target, annex)) return new List<Vector3>();
            }
            var s = G(start);
            var t = G(target);
            var q = new List<Int2> { s };
            var previous = new Dictionary<Int2, Int2> { { s, s } };
            var cur = 0;
            while (cur < q.Count && cur < 2300)
            {
                var a = q[cur];
                cur++;
                if (a == t)
                {
                    var trail = new List<Vector3>();
                    while (a != s)
                    {
                        trail.Insert(0, P(a));
                        a = previous[a];
                    }
                    return trail;
                }
                foreach (var step in new List<Int2> { new Int2(1, 0), new Int2(-1, 0), new Int2(0, 1), new Int2(0, -1) })
                {
                    var b = a + step;
                    if (!previous.ContainsKey(b) && Open(d, a == s ? start : P(a), P(b), annex))
                    {
                        previous[b] = a;
                        q.Add(b);
                    }
                }
            }
            return new List<Vector3>();
        }

        public static List<Vector3> InteractionPath(Dictionary<string, object> d, Vector3 start, Vector3 target, bool annex = false)
        {
            if (!start.IsFinite() || !target.IsFinite() || !Open(d, target, target, annex)) return new List<Vector3>();
            var path = Route(d, start, target, annex);
            if (path.Count == 0 && (Scoped(d) || G(start) != G(target))) return new List<Vector3>();
            var last = path.Count == 0 ? start : path[path.Count - 1];
            if (!Open(d, last, target, annex)) return new List<Vector3>();
            if (path.Count == 0 || !last.EqualsApprox(target)) path.Add(target);
            return path;
        }

        public static Vector3 InteractionSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false)
        {
            var f = StudioLayout.Footprint(item);
            var mid = new Vector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f);
            foreach (var side in new List<Vector2>
            {
                new Vector2(mid.X, f.End.Y + 0.65f),
                new Vector2(mid.X, f.Position.Y - 0.65f),
                new Vector2(f.End.X + 0.65f, mid.Y),
                new Vector2(f.Position.X - 0.65f, mid.Y)
            })
            {
                var spot = StudioLayout.Ground(new Vector2(side.X, side.Y));
                if (Scoped(d) && !_SameZone(d, item, spot)) continue;
                if (InteractionPath(d, start, spot, annex).Count > 0) return spot;
            }
            return INF;
        }

        private static List<Int2> _Anchors(Dictionary<string, object> d, Vector3 spot, AStarGrid2D grid, bool annex)
        {
            var outList = new List<Int2>();
            if (!spot.IsFinite() || !Open(d, spot, spot, annex)) return outList;
            var near = G(spot);
            foreach (var offset in new List<Int2>
            {
                Int2.Zero,
                new Int2(0, -1),
                new Int2(0, 1),
                new Int2(-1, 0),
                new Int2(1, 0),
                new Int2(-1, -1),
                new Int2(1, -1),
                new Int2(-1, 1),
                new Int2(1, 1)
            })
            {
                var node = near + offset;
                if (!grid.IsInBoundsV(node) || grid.IsPointSolid(node)) continue;
                var q = P(node);
                if (q.DistanceTo(spot) > 0.35f || !Open(d, spot, q, annex) || !Open(d, q, spot, annex)) continue;
                outList.Add(node);
                if (offset == Int2.Zero) return outList;
            }
            return outList;
        }

        private static bool _CanReach(Dictionary<string, object> d, Vector3 from, Vector3 to, AStarGrid2D grid, bool annex = false)
        {
            var starts = _Anchors(d, from, grid, annex);
            foreach (var end in _Anchors(d, to, grid, annex))
            {
                foreach (var begin in starts)
                {
                    if (begin == end || grid.GetIdPath(begin, end).Count > 0) return true;
                }
            }
            return false;
        }

        private static List<Vector3> _ScopedRoute(Dictionary<string, object> d, Vector3 start, Vector3 target, AStarGrid2D grid, bool annex)
        {
            var starts = _Anchors(d, start, grid, annex);
            var ends = _Anchors(d, target, grid, annex);
            foreach (var begin in starts)
            {
                foreach (var end in ends)
                {
                    var nodes = grid.GetIdPath(begin, end);
                    if (nodes.Count == 0) continue;
                    var points = new List<Vector3>();
                    var last = start;
                    var clear = true;
                    foreach (var node in nodes)
                    {
                        var point = P(node);
                        if (point.EqualsApprox(last)) continue;
                        if (!Open(d, last, point, annex)) { clear = false; break; }
                        points.Add(point);
                        last = point;
                    }
                    if (!clear || !Open(d, last, target, annex)) continue;
                    if (points.Count == 0 || !last.EqualsApprox(target)) points.Add(target);
                    return SmoothPath(d, start, points, annex);
                }
            }
            return new List<Vector3>();
        }

        public static List<Vector3> SmoothPath(Dictionary<string, object> d, Vector3 start, List<Vector3> rawPoints, bool annex = false)
        {
            if (rawPoints.Count <= 1) return new List<Vector3>(rawPoints);
            var pulled = new List<Vector3>();
            var anchor = start;
            var idx = 0;
            while (idx < rawPoints.Count)
            {
                var picked = -1;
                for (int j = rawPoints.Count - 1; j > idx - 1; j--)
                {
                    if (Open(d, anchor, rawPoints[j], annex))
                    {
                        picked = j;
                        break;
                    }
                }
                if (picked < 0) return new List<Vector3>(rawPoints);
                var nextPt = rawPoints[picked];
                if (!nextPt.EqualsApprox(anchor))
                {
                    pulled.Add(nextPt);
                    anchor = nextPt;
                }
                idx = picked + 1;
            }
            if (pulled.Count == 0) return new List<Vector3> { rawPoints[rawPoints.Count - 1] };
            if (pulled.Count < 2) return pulled;
            var smoothed = new List<Vector3>();
            var prevPt = start;
            for (int i = 0; i < pulled.Count; i++)
            {
                var cur = pulled[i];
                if (i == pulled.Count - 1)
                {
                    if (!prevPt.EqualsApprox(cur)) smoothed.Add(cur);
                    break;
                }
                var nxt = pulled[i + 1];
                var vIn = prevPt - cur;
                var vOut = nxt - cur;
                var lenIn = vIn.Length();
                var lenOut = vOut.Length();
                var placed = false;
                if (lenIn >= 0.20f && lenOut >= 0.20f)
                {
                    var dIn = vIn / lenIn;
                    var dOut = vOut / lenOut;
                    if (Vector3.Dot(dIn, dOut) > -0.96f)
                    {
                        foreach (var sf in new List<float> { 1.0f, 0.5f })
                        {
                            var scaleF = sf;
                            var r = Math.Min(0.32f, Math.Min(lenIn, lenOut) * 0.36f) * scaleF;
                            if (r < 0.08f) continue;
                            var pIn = cur + dIn * r;
                            var pOut = cur + dOut * r;
                            var q1 = Vector3.Lerp(Vector3.Lerp(pIn, cur, 0.34f), Vector3.Lerp(cur, pOut, 0.34f), 0.34f);
                            var q2 = Vector3.Lerp(Vector3.Lerp(pIn, cur, 0.66f), Vector3.Lerp(cur, pOut, 0.66f), 0.66f);
                            if (Open(d, prevPt, pIn, annex)
                                && Open(d, pIn, q1, annex)
                                && Open(d, q1, q2, annex)
                                && Open(d, q2, pOut, annex)
                                && Open(d, pOut, nxt, annex))
                            {
                                if (!prevPt.EqualsApprox(pIn)) smoothed.Add(pIn);
                                smoothed.Add(q1);
                                smoothed.Add(q2);
                                smoothed.Add(pOut);
                                prevPt = pOut;
                                placed = true;
                                break;
                            }
                        }
                    }
                }
                if (!placed)
                {
                    if (!prevPt.EqualsApprox(cur)) smoothed.Add(cur);
                    prevPt = cur;
                }
            }
            var check = start;
            foreach (var pt in smoothed)
            {
                if (!Open(d, check, pt, annex)) return pulled;
                check = pt;
            }
            return smoothed;
        }

        private static bool _OutsideEmptyLotMargin(Dictionary<string, object> d, Vector3 pt, float margin)
        {
            if (!d.GetOrDefault<bool>("empty_lot", false)) return false;
            var minPt = StudioLayout.Ground(new Vector2(StudioLayout.EMPTY_LOT_RECT.Position.X, StudioLayout.EMPTY_LOT_RECT.Position.Y));
            var maxPt = StudioLayout.Ground(new Vector2(StudioLayout.EMPTY_LOT_RECT.End.X, StudioLayout.EMPTY_LOT_RECT.End.Y));
            return pt.X < minPt.X - margin || pt.X > maxPt.X + margin || pt.Z < minPt.Z - margin || pt.Z > maxPt.Z + margin;
        }

        public static List<Vector3> ClickWalkPath(Dictionary<string, object> d, Vector3 start, Vector3 target, bool annex = false, float maxRadius = 1.25f)
        {
            if (!start.IsFinite() || !target.IsFinite()) return new List<Vector3>();
            var flatTarget = new Vector3(target.X, 0, target.Z);
            if (_OutsideEmptyLotMargin(d, flatTarget, maxRadius)) return new List<Vector3>();
            var grid = MakeGrid(d, start, annex);
            if (Open(d, flatTarget, flatTarget, annex))
            {
                if (!_SameComponentOrAnchor(d, grid, start, flatTarget, annex)) return new List<Vector3>();
                return InteractionPath(d, start, flatTarget, annex);
            }
            var step = 0.18f;
            var rings = Math.Max(1, (int)Math.Ceiling(maxRadius / step));
            for (int ring = 1; ring <= rings; ring++)
            {
                var radius = Math.Min(maxRadius, ring * step);
                var samples = Math.Max(8, ring * 8);
                var best = INF;
                var bestDist = float.PositiveInfinity;
                for (int k = 0; k < samples; k++)
                {
                    var ang = (Math.PI * 2.0) * k / samples;
                    var candidate = new Vector3(flatTarget.X + (float)Math.Cos(ang) * radius, 0, flatTarget.Z + (float)Math.Sin(ang) * radius);
                    if (!Open(d, candidate, candidate, annex)) continue;
                    if (!_SameComponentOrAnchor(d, grid, start, candidate, annex)) continue;
                    var dist = candidate.DistanceTo(flatTarget);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = candidate;
                    }
                }
                if (best.IsFinite())
                {
                    return InteractionPath(d, start, best, annex);
                }
            }
            return new List<Vector3>();
        }

        public static Vector3 NearestWalkable(Dictionary<string, object> d, Vector3 start, Vector3 target, bool annex = false, float maxRadius = 1.25f)
        {
            var path = ClickWalkPath(d, start, target, annex, maxRadius);
            return path.Count > 0 ? path[path.Count - 1] : INF;
        }

        public static Vector3 LookAheadPoint(Vector3 pos, List<object> points, float dist = 0.65f)
        {
            if (points.Count == 0) return pos;
            var cur = pos;
            var left = Math.Max(0.05f, dist);
            var last = pos;
            foreach (var raw in points)
            {
                var next = raw is Vector3 ? (Vector3)raw : new Vector3(((Vector2)raw).X, 0, ((Vector2)raw).Y);
                var seg = cur.DistanceTo(next);
                if (seg >= left && seg > 0.0001f)
                {
                    return Vector3.Lerp(cur, next, left / seg);
                }
                left -= seg;
                cur = next;
                last = next;
            }
            return last;
        }

        private static Vector2 _Face(Dictionary<string, object> item)
        {
            var sides = new List<Vector2> { new Vector2(0, 1), new Vector2(1, 0), new Vector2(0, -1), new Vector2(-1, 0) };
            return sides[Math.Abs(item.GetOrDefault<int>("rot", 0)) % 4];
        }

        private static Vector2 _FromWall(Dictionary<string, object> d, Dictionary<string, object> item)
        {
            var wall = EquipmentRules.WallSide(d, item);
            return new Vector2(-wall.X, -wall.Y);
        }

        private static Vector3 _SidePoint(Dictionary<string, object> item, Vector2 direction)
        {
            var f = StudioLayout.Footprint(item);
            var half = new Vector2(f.Size.X * 0.5f, f.Size.Y * 0.5f);
            return StudioLayout.Ground(new Vector2(f.Position.X + half.X + direction.X * (half.X + 0.65f), f.Position.Y + half.Y + direction.Y * (half.Y + 0.65f)));
        }

        private static bool _SameZone(Dictionary<string, object> d, Dictionary<string, object> item, Vector3 point)
        {
            var f = StudioLayout.Footprint(item);
            var center = StudioLayout.Ground(new Vector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f));
            var itemRm = StudioLayout.RoomEnclosing(d, f);
            var ptRm = StudioLayout.RoomAt(d, StudioLayout.Cell(point));
            if (itemRm.GetOrDefault<string>("id", "") != ptRm.GetOrDefault<string>("id", "")) return false;
            if (d.GetOrDefault<bool>("empty_lot", false)) return true;
            return (center.X > 3.60f && center.Y < 2.94f) == (point.X > 3.60f && point.Y < 2.94f);
        }

        public static Vector3 SeatSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false, AStarGrid2D grid = null)
        {
            if (!Scoped(d)) return InteractionSpot(d, start, item, annex);
            if (grid == null) grid = MakeGrid(d, start, annex);
            var side = _Face(item);
            var target = _SidePoint(item, side);
            if (_SameZone(d, item, target) && _CanReach(d, start, target, grid, annex)) return target;
            var f = StudioLayout.Footprint(item);
            var half = new Vector2(f.Size.X * 0.5f, f.Size.Y * 0.5f);
            var centerCell = new Vector2(f.Position.X + half.X, f.Position.Y + half.Y);
            var perp = new Vector2(-side.Y, side.X);
            foreach (var fwd in new List<float> { 0.48f, 0.65f })
            {
                foreach (var lat in new List<float> { 0.0f, 0.22f, -0.22f })
                {
                    if (fwd == 0.65f && lat == 0.0f) continue;
                    target = StudioLayout.Ground(new Vector2(centerCell.X + side.X * (half.X + fwd) + perp.X * lat, centerCell.Y + side.Y * (half.Y + fwd) + perp.Y * lat));
                    if (_SameZone(d, item, target) && _CanReach(d, start, target, grid, annex)) return target;
                }
            }
            if (item.GetOrDefault<bool>("front_legacy", false))
            {
                foreach (var other in new List<Vector2> { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0) })
                {
                    if (other == side) continue;
                    target = _SidePoint(item, other);
                    if (_SameZone(d, item, target) && _CanReach(d, start, target, grid, annex)) return target;
                }
            }
            return INF;
        }

        public static bool SocialKind(string kind)
        {
            return kind == "sofa" || kind == "snack" || kind == "meeting" || kind == "kitchen" || kind == "toilet";
        }

        /// <summary>What a person goes to this item for: a kitchen is a better place to get a snack.</summary>
        public static string SocialGoal(string kind) => kind == "kitchen" ? "snack" : kind;

        public static float SocialHeading(Dictionary<string, object> item)
        {
            var dir = _Face(item);
            if (item.GetOrDefault<string>("kind", "") != "sofa") dir = -dir;
            return (float)Math.Atan2(dir.X, dir.Y);
        }

        public static Vector3 SocialSeatAnchor(Dictionary<string, object> item)
        {
            var f = StudioLayout.Footprint(item);
            var dir = _Face(item);
            return StudioLayout.Ground(new Vector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f)) + new Vector3(dir.X * 0.185f, 0, dir.Y * 0.185f);
        }

        public static Vector3 SocialSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false, AStarGrid2D grid = null)
        {
            if (!start.IsFinite() || !SocialKind(item.GetOrDefault<string>("kind", ""))) return INF;
            if (grid == null) grid = MakeGrid(d, start, annex);
            var forward = _Face(item);
            for (int step = item.GetOrDefault<string>("kind", "") == "meeting" ? 4 : 1; step > 0; step--)
            {
                var point = _SidePoint(item, forward);
                forward = new Vector2(forward.Y, -forward.X);
                if (!_SameZone(d, item, point)) continue;
                if (Scoped(d))
                {
                    if (_CanReach(d, start, point, grid, annex)) return point;
                }
                else if (InteractionPath(d, start, point, annex).Count > 0) return point;
            }
            return INF;
        }

        public static Vector3 BoardSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false, AStarGrid2D grid = null)
        {
            if (item.GetOrDefault<string>("kind", "") != "project_board") return INF;
            return _FrontSpot(d, start, item, annex, grid);
        }

        public static Vector3 KioskSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false, AStarGrid2D grid = null)
        {
            if (item.GetOrDefault<string>("kind", "") != "ops_kiosk") return INF;
            return _FrontSpot(d, start, item, annex, grid);
        }

        private static Vector3 _FrontSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex, AStarGrid2D grid)
        {
            if (!start.IsFinite()) return INF;
            var spot = _SidePoint(item, _Face(item));
            if (!_SameZone(d, item, spot)) return INF;
            if (Scoped(d))
            {
                if (grid == null) grid = MakeGrid(d, start, annex);
                if (_CanReach(d, start, spot, grid, annex)) return spot;
            }
            else if (InteractionPath(d, start, spot, annex).Count > 0) return spot;
            return INF;
        }

        public static bool AccessibleBoard(Dictionary<string, object> layout)
        {
            return _AccessibleFront(layout, "project_board", new Vector3(0, 0, 2.64f));
        }

        public static bool AccessibleKiosk(Dictionary<string, object> layout, Vector3 start = default)
        {
            return _AccessibleFront(layout, "ops_kiosk", start == default ? new Vector3(0, 0, 2.64f) : start);
        }

        private static bool _AccessibleFront(Dictionary<string, object> layout, string kind, Vector3 start)
        {
            if (!start.IsFinite()) return false;
            AStarGrid2D grid = null;
            foreach (var raw in layout.GetOrDefault<Dictionary<string, object>>("items", new Dictionary<string, object>()).Values)
            {
                if (raw is not Dictionary<string, object> item) continue;
                if (item.GetOrDefault<string>("kind", "") != kind) continue;
                if (grid == null) grid = MakeGrid(layout, start);
                if (_FrontSpot(layout, start, item, false, grid).IsFinite()) return true;
            }
            return false;
        }

        public static bool ServiceKind(string kind)
        {
            return kind == "project_board" || kind == "ops_kiosk" || SocialKind(kind) || kind == "rack" || kind == "ac" || kind == "office_rack" || kind == "office_unit" || kind == "office_cooler" || kind == "annex_rack" || kind == "annex_cooler" || kind == "annex_extra" || kind == "annex_rack2";
        }

        public static Vector3 ServiceSpot(Dictionary<string, object> d, Vector3 start, Dictionary<string, object> item, bool annex = false, AStarGrid2D grid = null)
        {
            if (item.GetOrDefault<string>("kind", "") == "project_board") return BoardSpot(d, start, item, annex, grid);
            if (item.GetOrDefault<string>("kind", "") == "ops_kiosk") return KioskSpot(d, start, item, annex, grid);
            if (SocialKind(item.GetOrDefault<string>("kind", ""))) return SocialSpot(d, start, item, annex, grid);
            if (!Scoped(d)) return InteractionSpot(d, start, item, annex);
            if (grid == null) grid = MakeGrid(d, start, annex);
            var preferred = StudioLayout.WallAc(item) ? _FromWall(d, item) : _Face(item);
            foreach (var direction in new List<Vector2> { preferred, new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
            {
                var point = _SidePoint(item, direction);
                if (!_SameZone(d, item, point)) continue;
                if (_CanReach(d, start, point, grid, annex)) return point;
            }
            return INF;
        }
    }
}
