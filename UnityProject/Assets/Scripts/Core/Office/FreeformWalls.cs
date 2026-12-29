using System;
using System.Collections.Generic;
using System.Numerics;

namespace SaaSGame.Core.Office
{
    public class FreeformWalls
    {
        public static readonly int MaxCoord = 64;
        public static readonly List<string> WallKinds = new List<string> { "server", "office" };
        public static readonly List<string> WallTypes = new List<string> { "office_std", "office_half_glass", "office_glass", "insulated_tech" };
        public static List<string> WALL_TYPES => WallTypes;
        public static readonly List<string> DoorTypes = new List<string> { "wood", "glass", "tech_steel" };
        public static List<string> DOOR_TYPES => DoorTypes;
        public static readonly int WindowCost = 25;
        public static readonly int WindowRefund = 12;
        public static readonly string CatalogPath = "Data/wall_catalog.json";

        private static Dictionary<string, object> _catalogCache = new Dictionary<string, object>();
        private static readonly object _cacheLock = new object();
        private static string _cacheKey = "";
        private static List<Dictionary<string, object>> _cacheRooms = new List<Dictionary<string, object>>();

        public static Dictionary<string, object> WallCatalog()
        {
            if (_catalogCache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(System.IO.File.ReadAllText(CatalogPath));
                if (parsed is Dictionary<string, object>)
                {
                    _catalogCache = parsed;
                }
            }
            return _catalogCache;
        }

        public static Dictionary<string, object> WallSpec(string wallType)
        {
            var types = WallCatalog().GetDict("types", new Dictionary<string, object>());
            if (types.TryGetValue(wallType, out var val) && val is Dictionary<string, object> d)
            {
                return d;
            }
            return types.GetDict("office_std", new Dictionary<string, object>());
        }

        public static Dictionary<string, object> DoorSpec(string doorType)
        {
            var dtypes = WallCatalog().GetDict("door_types", new Dictionary<string, object>());
            if (dtypes.TryGetValue(doorType, out var val) && val is Dictionary<string, object> d)
            {
                return d;
            }
            return dtypes.GetDict("wood", new Dictionary<string, object>());
        }

        public static string DoorTypeFor(Dictionary<string, object> wallDict)
        {
            var dt = wallDict.GetString("door_type", "");
            if (DoorTypes.Contains(dt))
            {
                return dt;
            }
            return "wood";
        }

        public static string WallTypeFor(Dictionary<string, object> wallDict)
        {
            var t = wallDict.GetString("type", "");
            if (WallTypes.Contains(t))
            {
                return t;
            }
            return wallDict.GetString("kind", "server") == "office" ? "office_std" : "insulated_tech";
        }

        public static string EdgeKey(string orient, int x, int y)
        {
            return $"{orient}:{x},{y}";
        }

        public static Dictionary<string, object> ParseEdge(string key)
        {
            if (key.Length < 5 || key[1] != ':')
            {
                return new Dictionary<string, object>();
            }
            var orient = key[0];
            if (orient != 'h' && orient != 'v')
            {
                return new Dictionary<string, object>();
            }
            var parts = key.Substring(2).Split(',');
            if (parts.Length != 2)
            {
                return new Dictionary<string, object>();
            }
            if (!int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y))
            {
                return new Dictionary<string, object>();
            }
            if (Math.Abs(x) > MaxCoord || Math.Abs(y) > MaxCoord)
            {
                return new Dictionary<string, object>();
            }
            if (EdgeKey(orient.ToString(), x, y) != key)
            {
                return new Dictionary<string, object>();
            }
            return new Dictionary<string, object> { { "orient", orient }, { "x", x }, { "y", y } };
        }

        public static List<Int2> EdgeEndpoints(string key)
        {
            var p = ParseEdge(key);
            if (p.Count == 0)
            {
                return new List<Int2>();
            }
            var x = p.GetInt("x");
            var y = p.GetInt("y");
            if (p.GetString("orient", "") == "h")
            {
                return new List<Int2> { new Int2(x, y), new Int2(x + 1, y) };
            }
            return new List<Int2> { new Int2(x, y), new Int2(x, y + 1) };
        }

        public static List<Int2> EdgeCells(string key)
        {
            var p = ParseEdge(key);
            if (p.Count == 0)
            {
                return new List<Int2>();
            }
            var x = p.GetInt("x");
            var y = p.GetInt("y");
            if (p.GetString("orient", "") == "h")
            {
                return new List<Int2> { new Int2(x, y - 1), new Int2(x, y) };
            }
            return new List<Int2> { new Int2(x - 1, y), new Int2(x, y) };
        }

        public static string EdgeBetween(Int2 a, Int2 b)
        {
            if (a.X == b.X && Math.Abs(a.Y - b.Y) == 1)
            {
                return EdgeKey("h", a.X, Math.Max(a.Y, b.Y));
            }
            if (a.Y == b.Y && Math.Abs(a.X - b.X) == 1)
            {
                return EdgeKey("v", Math.Max(a.X, b.X), a.Y);
            }
            return "";
        }

        public static string NearestEdge(Vector3 world, Vector2 origin, float cellSize)
        {
            if (!world.IsFinite() || cellSize <= 0.0)
            {
                return "";
            }
            var fx = (world.X - origin.X) / cellSize;
            var fy = (world.Z - origin.Y) / cellSize;
            var cx = (int)Math.Floor(fx);
            var cy = (int)Math.Floor(fy);
            var lx = fx - cx;
            var ly = fy - cy;
            var bestKey = EdgeKey("h", cx, cy);
            var bestD = ly;
            var dBottom = 1.0f - ly;
            if (dBottom < bestD)
            {
                bestD = dBottom;
                bestKey = EdgeKey("h", cx, cy + 1);
            }
            if (lx < bestD)
            {
                bestD = lx;
                bestKey = EdgeKey("v", cx, cy);
            }
            var dRight = 1.0 - lx;
            if (dRight < bestD)
            {
                bestKey = EdgeKey("v", cx + 1, cy);
            }
            return bestKey;
        }

        public static string NearestEdgeStable(Vector3 world, Vector2 origin, float cellSize, string prevEdge = "")
        {
            if (!world.IsFinite() || cellSize <= 0.0)
            {
                return "";
            }
            var fx = (world.X - origin.X) / cellSize;
            var fy = (world.Z - origin.Y) / cellSize;
            var cx = (int)Math.Floor(fx);
            var cy = (int)Math.Floor(fy);
            var lx = fx - cx;
            var ly = fy - cy;
            var hy = ly <= 0.5 ? cy : cy + 1;
            var hDist = ly <= 0.5 ? ly : 1.0 - ly;
            var hKey = EdgeKey("h", cx, hy);
            var vx = lx <= 0.5 ? cx : cx + 1;
            var vDist = lx <= 0.5 ? lx : 1.0 - lx;
            var vKey = EdgeKey("v", vx, cy);
            if (!string.IsNullOrEmpty(prevEdge))
            {
                var prev = ParseEdge(prevEdge);
                var prevOrient = prev.GetString("orient", "");
                if (prevOrient == "h")
                {
                    return hDist <= vDist + 0.12 ? hKey : vKey;
                }
                if (prevOrient == "v")
                {
                    return vDist <= hDist + 0.12 ? vKey : hKey;
                }
            }
            return vDist < hDist ? vKey : hKey;
        }

        public static List<string> DragLineEdges(Vector3 startWorld, Vector3 endWorld, Vector2 origin, float cellSize, string startEdge)
        {
            if (!startWorld.IsFinite() || !endWorld.IsFinite() || cellSize <= 0.0)
            {
                return ParseEdge(startEdge).Count > 0 ? new List<string> { startEdge } : new List<string>();
            }
            var dx = endWorld.X - startWorld.X;
            var dz = endWorld.Z - startWorld.Z;
            if (Math.Abs(dx) < cellSize * 0.35 && Math.Abs(dz) < cellSize * 0.35)
            {
                if (ParseEdge(startEdge).Count > 0)
                {
                    return new List<string> { startEdge };
                }
                var fallback = NearestEdge(startWorld, origin, cellSize);
                return !string.IsNullOrEmpty(fallback) ? new List<string> { fallback } : new List<string>();
            }
            var outEdges = new List<string>();
            if (Math.Abs(dx) >= Math.Abs(dz))
            {
                var gy = MathHelpers.Clampi((int)Math.Round((startWorld.Z - origin.Y) / cellSize), -MaxCoord, MaxCoord);
                var x0 = (int)Math.Floor((startWorld.X - origin.X) / cellSize);
                var x1 = (int)Math.Floor((endWorld.X - origin.X) / cellSize);
                var lo = MathHelpers.Clampi(Math.Min(x0, x1), -MaxCoord, MaxCoord);
                var hi = MathHelpers.Clampi(Math.Max(x0, x1), -MaxCoord, MaxCoord);
                for (var x = lo; x <= hi; x++)
                {
                    outEdges.Add(EdgeKey("h", x, gy));
                }
            }
            else
            {
                var gx = MathHelpers.Clampi((int)Math.Round((startWorld.X - origin.X) / cellSize), -MaxCoord, MaxCoord);
                var y0 = (int)Math.Floor((startWorld.Z - origin.Y) / cellSize);
                var y1 = (int)Math.Floor((endWorld.Z - origin.Y) / cellSize);
                var lo = MathHelpers.Clampi(Math.Min(y0, y1), -MaxCoord, MaxCoord);
                var hi = MathHelpers.Clampi(Math.Max(y0, y1), -MaxCoord, MaxCoord);
                for (var y = lo; y <= hi; y++)
                {
                    outEdges.Add(EdgeKey("v", gx, y));
                }
            }
            if (outEdges.Count == 0 && ParseEdge(startEdge).Count > 0)
            {
                return new List<string> { startEdge };
            }
            return outEdges;
        }

        public static List<string> BoxEdges(Int2 a, Int2 b)
        {
            var lo = new Int2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
            var hi = new Int2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            var outEdges = new List<string>();
            for (var x = lo.X; x <= hi.X; x++)
            {
                outEdges.Add(EdgeKey("h", x, lo.Y));
            }
            for (var x = lo.X; x <= hi.X; x++)
            {
                outEdges.Add(EdgeKey("h", x, hi.Y + 1));
            }
            for (var y = lo.Y; y <= hi.Y; y++)
            {
                outEdges.Add(EdgeKey("v", lo.X, y));
            }
            for (var y = lo.Y; y <= hi.Y; y++)
            {
                outEdges.Add(EdgeKey("v", hi.X + 1, y));
            }
            return outEdges;
        }

        public static List<string> WallsInRect(Dictionary<string, object> d, Int2 a, Int2 b)
        {
            var rawWalls = d.GetDict("walls", new Dictionary<string, object>());
            if (!(rawWalls is Dictionary<string, object>) || rawWalls.Count == 0)
            {
                return new List<string>();
            }
            var lo = new Int2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
            var hi = new Int2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            var sel = new Rect2i(lo, hi - lo + Int2.One);
            var outEdges = new List<string>();
            foreach (var k in rawWalls.Keys)
            {
                var ek = k;
                foreach (var c in EdgeCells(ek))
                {
                    if (sel.HasPoint(c))
                    {
                        outEdges.Add(ek);
                        break;
                    }
                }
            }
            outEdges.Sort();
            return outEdges;
        }

        public static List<string> EdgesAlongLine(string startKey, string endKey)
        {
            var a = ParseEdge(startKey);
            var b = ParseEdge(endKey);
            if (a.Count == 0)
            {
                return new List<string>();
            }
            if (b.Count == 0 || a.GetString("orient", "") != b.GetString("orient", ""))
            {
                return new List<string> { startKey };
            }
            var outEdges = new List<string>();
            if (a.GetString("orient", "") == "h" && a.GetInt("y") == b.GetInt("y"))
            {
                var lo = Math.Min(a.GetInt("x"), b.GetInt("x"));
                var hi = Math.Max(a.GetInt("x"), b.GetInt("x"));
                for (var x = lo; x <= hi; x++)
                {
                    outEdges.Add(EdgeKey("h", x, a.GetInt("y")));
                }
                return outEdges;
            }
            if (a.GetString("orient", "") == "v" && a.GetInt("x") == b.GetInt("x"))
            {
                var lo = Math.Min(a.GetInt("y"), b.GetInt("y"));
                var hi = Math.Max(a.GetInt("y"), b.GetInt("y"));
                for (var y = lo; y <= hi; y++)
                {
                    outEdges.Add(EdgeKey("v", a.GetInt("x"), y));
                }
                return outEdges;
            }
            return new List<string> { startKey };
        }

        private static Rect2i _WallsTightBbox(Dictionary<string, object> walls)
        {
            var hasAny = false;
            var minX = 0;
            var minY = 0;
            var maxX = 0;
            var maxY = 0;
            foreach (var k in walls.Keys)
            {
                var pts = EdgeEndpoints(k);
                if (pts.Count != 2)
                {
                    continue;
                }
                foreach (var p in pts)
                {
                    if (!hasAny)
                    {
                        minX = p.X;
                        maxX = p.X;
                        minY = p.Y;
                        maxY = p.Y;
                        hasAny = true;
                    }
                    else
                    {
                        minX = Math.Min(minX, p.X);
                        maxX = Math.Max(maxX, p.X);
                        minY = Math.Min(minY, p.Y);
                        maxY = Math.Max(maxY, p.Y);
                    }
                }
            }
            if (!hasAny)
            {
                return new Rect2i();
            }
            return new Rect2i(minX - 1, minY - 1, (maxX - minX) + 2, (maxY - minY) + 2);
        }

        public static List<Dictionary<string, object>> DetectRooms(Dictionary<string, object> d, object layoutCls)
        {
            var rawWalls = d.GetDict("walls", new Dictionary<string, object>());
            if (!(rawWalls is Dictionary<string, object>) || rawWalls.Count == 0)
            {
                return new List<Dictionary<string, object>>();
            }
            var walls = rawWalls;
            var cacheKey = $"{JsonHelper.Stringify(walls)},{d.GetBool("empty_lot", false)},{d.GetInt("scope", 0)},{d.GetBool("open_floor", false)},{d.GetBool("annex_floor", false)},{JsonHelper.Stringify(d.GetDict("wings", new Dictionary<string, object>()))},{JsonHelper.Stringify(d.GetDict("plots", new Dictionary<string, object>()))}";
            lock (_cacheLock)
            {
            if (cacheKey == _cacheKey)
            {
                return new List<Dictionary<string, object>>(_cacheRooms);
            }
            var bbox = _WallsTightBbox(walls);
            if (!bbox.HasArea())
            {
                _cacheKey = cacheKey;
                _cacheRooms = new List<Dictionary<string, object>>();
                return new List<Dictionary<string, object>>();
            }
            var walkable = new Dictionary<Int2, bool>();
            for (var y = bbox.Position.Y; y < bbox.End.Y; y++)
            {
                for (var x = bbox.Position.X; x < bbox.End.X; x++)
                {
                    var c = new Int2(x, y);
                    if (StudioLayout.WorkFloor(d, c))
                    {
                        walkable[c] = true;
                    }
                }
            }
            if (walkable.Count == 0)
            {
                _cacheKey = cacheKey;
                _cacheRooms = new List<Dictionary<string, object>>();
                return new List<Dictionary<string, object>>();
            }

            var dirs = new List<Int2> { Int2.Left, Int2.Right, Int2.Up, Int2.Down };
            var exterior = new Dictionary<Int2, bool>();
            var queue = new List<Int2>();
            foreach (var c in walkable.Keys)
            {
                foreach (var dir in dirs)
                {
                    var n = c + dir;
                    var ek = EdgeBetween(c, n);
                    if (!walls.ContainsKey(ek) && !walkable.ContainsKey(n))
                    {
                        exterior[c] = true;
                        queue.Add(c);
                        break;
                    }
                }
            }
            var head = 0;
            while (head < queue.Count)
            {
                var cur = queue[head];
                head++;
                foreach (var dir in dirs)
                {
                    var n = cur + dir;
                    if (!walkable.ContainsKey(n) || exterior.ContainsKey(n))
                    {
                        continue;
                    }
                    var ek = EdgeBetween(cur, n);
                    if (walls.ContainsKey(ek))
                    {
                        continue;
                    }
                    exterior[n] = true;
                    queue.Add(n);
                }
            }

            var visited = new Dictionary<Int2, bool>();
            var rooms = new List<Dictionary<string, object>>();
            for (var y = bbox.Position.Y; y < bbox.End.Y; y++)
            {
                for (var x = bbox.Position.X; x < bbox.End.X; x++)
                {
                    var start = new Int2(x, y);
                    if (!walkable.ContainsKey(start) || exterior.ContainsKey(start) || visited.ContainsKey(start))
                    {
                        continue;
                    }
                    var cells = new List<Int2>();
                    var cellMap = new Dictionary<Int2, bool>();
                    var compQ = new List<Int2> { start };
                    visited[start] = true;
                    var qIdx = 0;
                    while (qIdx < compQ.Count)
                    {
                        var cur = compQ[qIdx];
                        qIdx++;
                        cells.Add(cur);
                        cellMap[cur] = true;
                        foreach (var dir in dirs)
                        {
                            var n = cur + dir;
                            if (!walkable.ContainsKey(n) || exterior.ContainsKey(n) || visited.ContainsKey(n))
                            {
                                continue;
                            }
                            var ek = EdgeBetween(cur, n);
                            if (walls.ContainsKey(ek))
                            {
                                continue;
                            }
                            visited[n] = true;
                            compQ.Add(n);
                        }
                    }
                    if (cells.Count == 0)
                    {
                        continue;
                    }
                    cells.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
                    var seenEdges = new Dictionary<string, bool>();
                    var doorEdges = new List<string>();
                    var serverCnt = 0;
                    var officeCnt = 0;
                    var windowCnt = 0;
                    var soundSum = 0.0;
                    var thermalSum = 0.0;
                    var prestigeSum = 0;
                    var edgeCnt = 0;
                    foreach (var cur in cells)
                    {
                        foreach (var dir in dirs)
                        {
                            var n = cur + dir;
                            if (cellMap.ContainsKey(n))
                            {
                                continue;
                            }
                            var ek = EdgeBetween(cur, n);
                            if (string.IsNullOrEmpty(ek) || seenEdges.ContainsKey(ek) || !walls.ContainsKey(ek))
                            {
                                continue;
                            }
                            seenEdges[ek] = true;
                            var w = walls[ek] as Dictionary<string, object>;
                            var wtype = WallTypeFor(w);
                            var spec = WallSpec(wtype);
                            var isDoor = w.GetBool("door", false);
                            if (isDoor && w.ContainsKey("door_type") && DoorTypes.Contains(w.GetString("door_type", "")))
                            {
                                var dspec = DoorSpec(w.GetString("door_type", ""));
                                soundSum += dspec.GetDouble("sound_insulation", 0.25);
                                thermalSum += dspec.GetDouble("thermal_insulation", 0.20);
                                prestigeSum += dspec.GetInt("prestige", 0);
                            }
                            else
                            {
                                soundSum += spec.GetDouble("sound_insulation", 0.25);
                                thermalSum += spec.GetDouble("thermal_insulation", 0.20);
                                prestigeSum += spec.GetInt("prestige", 0);
                            }
                            edgeCnt++;
                            if (w.GetString("kind", spec.GetString("kind", "server")) == "office")
                            {
                                officeCnt++;
                            }
                            else
                            {
                                serverCnt++;
                            }
                            if (isDoor)
                            {
                                doorEdges.Add(ek);
                            }
                            else if (w.GetBool("window", false))
                            {
                                windowCnt++;
                            }
                        }
                    }
                    doorEdges.Sort();
                    var soundIns = edgeCnt > 0 ? soundSum / edgeCnt : 0.0;
                    var thermalIns = edgeCnt > 0 ? thermalSum / edgeCnt : 0.0;
                    var isIsolated = thermalIns >= 0.70 && soundIns >= 0.70;
                    var kind = isIsolated || serverCnt >= officeCnt ? "server" : "office";
                    var minCell = cells[0];
                    var minX = minCell.X;
                    var minY = minCell.Y;
                    var maxX = minCell.X;
                    var maxY = minCell.Y;
                    foreach (var cur in cells)
                    {
                        minX = Math.Min(minX, cur.X);
                        minY = Math.Min(minY, cur.Y);
                        maxX = Math.Max(maxX, cur.X);
                        maxY = Math.Max(maxY, cur.Y);
                    }
                    var bounds = new Rect2i(minX, minY, maxX - minX + 1, maxY - minY + 1);
                    rooms.Add(new Dictionary<string, object>
                    {
                        { "id", $"fw_{minCell.X}_{minCell.Y}" },
                        { "kind", kind },
                        { "cells", cells },
                        { "cell_map", cellMap },
                        { "rect", new List<int> { bounds.Position.X, bounds.Position.Y, bounds.Size.X, bounds.Size.Y } },
                        { "bounds", bounds },
                        { "area", cells.Count },
                        { "door_edges", doorEdges },
                        { "window_count", windowCnt },
                        { "daylight_bonus", Math.Min(windowCnt * 0.03, 0.12) },
                        { "sound_insulation", soundIns },
                        { "thermal_insulation", thermalIns },
                        { "prestige_score", prestigeSum },
                        { "is_isolated_tech", isIsolated },
                        { "freeform", true }
                    });
                }
            }
            _cacheKey = cacheKey;
            _cacheRooms = rooms;
            return new List<Dictionary<string, object>>(rooms);
            }
        }

        public static Dictionary<string, object> RoomAt(Dictionary<string, object> d, Int2 cell, object layoutCls)
        {
            foreach (var rm in DetectRooms(d, layoutCls))
            {
                if (rm.TryGetValue("cell_map", out var cmObj) && cmObj is Dictionary<Int2, bool> cm && cm.ContainsKey(cell))
                {
                    return rm;
                }
            }
            return new Dictionary<string, object>();
        }

        public static Dictionary<string, object> RoomEnclosing(Dictionary<string, object> d, Rect2i f, object layoutCls)
        {
            if (!f.HasArea())
            {
                return new Dictionary<string, object>();
            }
            foreach (var rm in DetectRooms(d, layoutCls))
            {
                var cm = rm.TryGetValue("cell_map", out var cmObj) && cmObj is Dictionary<Int2, bool> map ? map : new Dictionary<Int2, bool>();
                var allIn = true;
                for (var y = f.Position.Y; y < f.End.Y; y++)
                {
                    for (var x = f.Position.X; x < f.End.X; x++)
                    {
                        if (!cm.ContainsKey(new Int2(x, y)))
                        {
                            allIn = false;
                            break;
                        }
                    }
                    if (!allIn)
                    {
                        break;
                    }
                }
                if (allIn)
                {
                    return rm;
                }
            }
            return new Dictionary<string, object>();
        }

        public static Rect2i ServerRoomEnclosing(Dictionary<string, object> d, Rect2i f, object layoutCls)
        {
            var rm = RoomEnclosing(d, f, layoutCls);
            if (rm.Count > 0 && rm.GetString("kind", "server") == "server" && rm.TryGetValue("bounds", out var bObj) && bObj is Rect2i b)
            {
                return b;
            }
            return new Rect2i();
        }
    }
}
