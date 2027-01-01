using System;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using CoreVec2 = System.Numerics.Vector2;

namespace SaaSGame.Office
{
    /// <summary>Places inside the player's own rooms where people without work can stand about.</summary>
    public sealed class IdleSpots
    {
        private readonly List<(Vector3 at, float facing)> _windows = new List<(Vector3, float)>();
        private readonly List<Vector3> _floor = new List<Vector3>();

        public bool Any => _floor.Count > 0;

        private static Vector3 Middle(Int2 cell)
        {
            var p = StudioLayout.Ground(new CoreVec2(cell.X + 0.5f, cell.Y + 0.5f));
            return new Vector3(p.X, 0f, p.Z);
        }

        public static IdleSpots In(Dictionary<string, object> layout)
        {
            var spots = new IdleSpots();
            if (layout == null || layout.Count == 0) return spots;
            var cells = StudioScene.RoomCells(layout);
            if (cells.Count == 0) return spots;
            var grid = StudioNavigation.MakeGrid(layout);
            bool Free(Int2 cell)
            {
                var p = StudioLayout.Ground(new CoreVec2(cell.X + 0.5f, cell.Y + 0.5f));
                var v = StudioNavigation.G(p);
                return cells.Contains(cell) && grid.IsInBoundsV(v) && !grid.IsPointSolid(v);
            }

            var doorways = new HashSet<Int2>();
            foreach (var kv in layout.GetDict("walls"))
            {
                if (!(kv.Value is Dictionary<string, object> wall)) continue;
                var sides = FreeformWalls.EdgeCells(kv.Key);
                if (sides.Count != 2) continue;
                if (wall.GetBool("door", false)) foreach (var c in sides) doorways.Add(c);
                if (!wall.GetBool("window", false)) continue;
                for (var s = 0; s < 2; s++)
                {
                    var outside = sides[1 - s] - sides[s];
                    foreach (var cell in new[] { sides[s], sides[s] - outside })
                    {
                        if (!Free(cell)) continue;
                        spots._windows.Add((Middle(cell), Mathf.Atan2(outside.X, outside.Y)));
                        break;
                    }
                }
            }
            foreach (var cell in cells)
                if (Free(cell) && !doorways.Contains(cell)) spots._floor.Add(Middle(cell));
            return spots;
        }

        /// <summary>Good places for a goal, best first. Facing is NaN when any direction will do.</summary>
        public List<(Vector3 at, float facing)> For(string goal, int seed, List<Vector3> taken, List<Vector3> company)
        {
            var dice = new System.Random(seed);
            var found = new List<(Vector3 at, float facing)>();
            bool Roomy(Vector3 p) => !taken.Exists(t => Vector3.Distance(t, p) < 0.7f);
            void Draw(List<(Vector3, float)> from, int most)
            {
                var pool = new List<(Vector3 at, float facing)>(from);
                while (pool.Count > 0 && most-- > 0)
                {
                    var i = dice.Next(pool.Count);
                    found.Add(pool[i]);
                    pool.RemoveAt(i);
                }
            }
            if (goal == "window") Draw(_windows.FindAll(w => Roomy(w.at)), 2);
            if (goal == "aisle")
            {
                // Next to a colleague who is also free: close enough to talk.
                var beside = new List<(Vector3, float)>();
                foreach (var p in _floor)
                    foreach (var mate in company)
                    {
                        var d = Vector3.Distance(p, mate);
                        if (d < 0.8f || d > 1.35f || !Roomy(p)) continue;
                        beside.Add((p, Mathf.Atan2(mate.x - p.x, mate.z - p.z)));
                        break;
                    }
                Draw(beside, 2);
            }
            var rest = new List<(Vector3, float)>();
            foreach (var p in _floor) if (Roomy(p)) rest.Add((p, float.NaN));
            Draw(rest, 4);
            return found;
        }
    }
}
