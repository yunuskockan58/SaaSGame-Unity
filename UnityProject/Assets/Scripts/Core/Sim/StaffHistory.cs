using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class StaffHistory
    {
        public static readonly List<int> Periods = new List<int> { 21, 23, 26, 31, 34, 37, 41 };
        private static readonly string[] BridgeIds = { "hosting", "addons", "client1", "client2" };
        private static readonly int[] BridgePhases = { 12, 14, 16, 17 };
        private static readonly int[] BuildPeriods = { 21, 23, 26, 31, 34, 37 };

        public static Dictionary<string, object> FloorAt(Dictionary<string, object> studio, int revision)
        {
            var floor = StudioLayout.Seed();
            if (studio.GetBool("open_floor", false)) floor["open_floor"] = true;
            var log = studio.GetList("log");
            if (revision < 0 || revision > log.Count) return new Dictionary<string, object>();
            for (int i = 0; i < revision; i++)
            {
                if (log[i] is not Dictionary<string, object> a) return new Dictionary<string, object>();
                if (!StudioLayout.Apply(floor, a, 100000, a.GetInt("charge", 0) != 0))
                    return new Dictionary<string, object>();
            }
            return floor;
        }

        public static List<Dictionary<string, object>> Snapshot(List<Dictionary<string, object>> people, Dictionary<string, object> hires, int period, Dictionary<string, object> floor)
        {
            var stations = new Dictionary<string, string>();
            var items = floor.GetDict("items");
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> e) continue;
                string w = e.GetString("worker", "");
                if (w != "" && !StudioLayout.Computer(floor, kv.Key).IsEmpty())
                    stations[w] = kv.Key;
            }
            var outList = new List<Dictionary<string, object>>();
            AStarGrid2D grid = null;
            var entry = new Vector3(0f, 0f, 2.64f);
            foreach (var p in people)
            {
                if (p == null || p.Count == 0) continue;
                string pid = p.GetString("id", "");
                if (hires.GetInt(pid, 0) >= period) continue;
                string desk = stations.TryGetValue(pid, out var dk) ? dk : "";
                bool active = false;
                if (desk != "")
                {
                    if (grid == null) grid = StudioNavigation.MakeGrid(floor, entry);
                    var item = items.GetDict(desk);
                    if (StudioNavigation.Scoped(floor))
                    {
                        var sp = StudioNavigation.SeatSpot(floor, entry, item, false, grid);
                        active = float.IsFinite(sp.X) && float.IsFinite(sp.Y) && float.IsFinite(sp.Z);
                    }
                    else
                    {
                        var ap = StudioNavigation.Approach(floor, entry, StudioLayout.Footprint(item), grid);
                        active = float.IsFinite(ap.X) && float.IsFinite(ap.Y) && float.IsFinite(ap.Z);
                    }
                }
                double rate = MathHelpers.Snapped(p.GetDouble("rate", 1.0) * (active ? StudioLayout.Speed(floor, desk) : 1.0), 0.0001);
                outList.Add(new Dictionary<string, object>
                {
                    ["id"] = pid,
                    ["role"] = p.GetString("role", ""),
                    ["wage"] = p.GetInt("wage", 0),
                    ["rate"] = rate,
                    ["station"] = active,
                });
            }
            return outList;
        }

        public static Dictionary<int, List<Dictionary<string, object>>> History(Dictionary<string, object> s)
        {
            if (s.TryGetValue("staff_books", out var sbObj) && sbObj is not Dictionary<string, object>)
                return null;
            var books = s.GetDict("staff_books");
            if (books.Count > Periods.Count) return null;
            var result = new Dictionary<int, List<Dictionary<string, object>>>();
            var cache = new Dictionary<int, Dictionary<string, object>>();
            int last = -1;
            var roster = s.GetList("roster");
            bool roleBool = s.GetBool("role", false);
            bool staffBool = s.GetInt("staff", 0) > 0;
            var hr = s.GetDict("hr");
            var hires = s.GetDict("hires");
            var studio = s.GetDict("studio");
            int phase = s.GetInt("phase", 0);

            foreach (var period in Periods)
            {
                var people = Hiring.Members(roster, roleBool, staffBool, hr, period);
                string k = period.ToString();
                if (!books.TryGetValue(k, out var revObj)) continue;
                if (!StudioLayout.Integer(revObj, StudioLayout.MAX_LOG)) return null;
                int rev = Convert.ToInt32(revObj);
                if (rev < last || period > phase) return null;
                last = rev;
                if (!cache.ContainsKey(last))
                {
                    var fl = FloorAt(studio, last);
                    if (fl.IsEmpty()) return null;
                    cache[last] = fl;
                }
                result[period] = Snapshot(people, hires, period, cache[last]);
            }
            return result.Count == books.Count ? result : null;
        }

        public static bool ValidBridge(object bridgeObj, Dictionary<string, object> s)
        {
            if (bridgeObj is not Dictionary<string, object> bridge) return false;
            if (bridge.IsEmpty()) return true;
            int phase = s.GetInt("phase", 0);
            if (phase < 10 || bridge.Count != 3) return false;
            if (!StudioLayout.Integer(bridge.GetValueOrDefault("origin"), 245000000) || !StudioLayout.Integer(bridge.GetValueOrDefault("due"), 245000000))
                return false;
            if (!bridge.TryGetValue("closes", out var cObj) || cObj is not List<object> closes) return false;

            int due = bridge.GetInt("origin", 0);
            var ids = new List<string>();
            int[] expectedCounts = { s.GetInt("hosting_served", 0), 3, 1, 1 };
            foreach (var eObj in closes)
            {
                if (eObj is not List<object> e || e.Count != 4) return false;
                string eid = e[0]?.ToString() ?? "";
                int idx = Array.IndexOf(BridgeIds, eid);
                if (idx < 0 || ids.Contains(eid)) return false;
                if (!StudioLayout.Integer(e[1], 9) || !StudioLayout.Integer(e[2], 1000000) || !StudioLayout.Integer(e[3], 245000000)) return false;
                if (idx != ids.Count || phase < BridgePhases[idx]) return false;
                int e1 = Convert.ToInt32(e[1]);
                int e2 = Convert.ToInt32(e[2]);
                int e3 = Convert.ToInt32(e[3]);
                if (e1 != expectedCounts[idx]) return false;
                due += e1 * e2;
                if (e3 > due) return false;
                due -= e3;
                ids.Add(eid);
            }
            return bridge.GetInt("due", -1) == due;
        }

        public static int BuildCost(Dictionary<string, object> builds, int period)
        {
            int result = 0;
            foreach (var v in builds.Values)
            {
                if (v is List<object> row && row.Count >= 2 && Convert.ToInt32(row[0]) == period)
                    result += Convert.ToInt32(row[1]);
            }
            return result;
        }

        public static bool ValidBuilds(Dictionary<string, object> s, Dictionary<string, object> amounts = null)
        {
            amounts ??= new Dictionary<string, object>();
            if (s.TryGetValue("staff_builds", out var sbObj) && sbObj is not Dictionary<string, object>) return false;
            var builds = s.GetDict("staff_builds");
            if (builds.Count > 1200) return false;
            var layout = s.GetDict("studio").GetList("log");
            var staffBooks = s.GetDict("staff_books");
            int phase = s.GetInt("phase", 0);
            int latest = 0;

            for (int i = 0; i < layout.Count; i++)
            {
                string key = i.ToString();
                if (!builds.TryGetValue(key, out var rowObj)) continue;
                if (rowObj is not List<object> row || row.Count != 2) return false;
                if (layout[i] is not Dictionary<string, object> a) return false;
                if (!StudioLayout.Integer(row[0], 40)) return false;
                double absAmt;
                if (row[1] is int ri) absAmt = Math.Abs((double)ri);
                else if (row[1] is long rl) absAmt = Math.Abs((double)rl);
                else if (row[1] is double rd) absAmt = Math.Abs(rd);
                else if (row[1] is float rf) absAmt = Math.Abs((double)rf);
                else return false;
                if (!StudioLayout.Integer(absAmt, 100000)) return false;

                int r0 = Convert.ToInt32(row[0]);
                int r1 = Convert.ToInt32(row[1]);
                if (Array.IndexOf(BuildPeriods, r0) < 0 || r0 < latest || r0 >= phase) return false;
                string op = a.GetString("op", "");
                if (op == "put")
                {
                    if (!StudioLayout.StationPurchase(a.GetString("kind", "")) || r1 != StudioLayout.Amount(new Dictionary<string, object>(), a))
                        return false;
                }
                else if (op == "template_batch" || op == "place_blueprint" || op == "sell" || op == "upgrade" || op == "upgrade_desk" || op == "stock")
                {
                    if (!amounts.ContainsKey(key) || r1 != amounts.GetInt(key, int.MinValue)) return false;
                }
                else
                {
                    return false;
                }
                if (a.GetInt("charge", 0) != 0) return false;
                foreach (var kv in staffBooks)
                {
                    if (!int.TryParse(kv.Key, out int period)) continue;
                    int revision = Convert.ToInt32(kv.Value);
                    if ((period > r0) != (i < revision)) return false;
                }
                latest = r0;
            }
            foreach (var key in builds.Keys)
            {
                if (!int.TryParse(key, out int idx) || idx.ToString() != key || idx < 0 || idx >= layout.Count)
                    return false;
            }
            return true;
        }
    }
}
