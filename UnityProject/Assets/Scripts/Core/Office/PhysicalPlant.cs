using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class PhysicalPlant
    {
        public static readonly StudioLayout L = JsonHelper.LoadFromFile<StudioLayout>("Data/scripts/office/studio_layout.json");
        private const string EMPTY = "-";

        public static string Bound(Dictionary<string, object> s, string host)
        {
            return ((Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>())).GetOrDefault(host, EMPTY).ToString();
        }

        public static string Snapshot(Dictionary<string, object> d, string a, string b, int index = -1)
        {
            var room = L.Rect((List<object>)d.GetOrDefault("room", new List<object>()));
            var cool = 0;
            var other = 0;
            foreach (var e in ((Dictionary<string, object>)d.GetOrDefault("items", new Dictionary<string, object>())).Values)
            {
                if (!room.Encloses(L.Footprint((Dictionary<string, object>)e)))
                    continue;
                if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "ac" && (bool)((Dictionary<string, object>)e).GetOrDefault("power", true) && !(bool)((Dictionary<string, object>)e).GetOrDefault("fault", false))
                    cool++;
                if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "pc")
                    other += 4;
                if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "coffee")
                    other += 1;
            }
            return $"plant:{(index < 0 ? ((List<object>)d.GetOrDefault("log", new List<object>())).Count : index)}:{a}:{b}:{room.Size.X}:{room.Size.Y}:{cool}:{other}";
        }

        public static bool ValidId(string id)
        {
            return id == EMPTY || (id.StartsWith("i") && int.TryParse(id.Substring(1), out int num) && num >= 1 && num <= L.MaxPlayerActions * (2 + L.Accessories.Count) && num.ToString() == id.Substring(1));
        }

        public static string Reason(Dictionary<string, object> s, string action)
        {
            var p = action.Split(':');
            if (p.Length != 8)
                return "unknown";
            for (int i = 1; i <= 7; i++)
            {
                if (!int.TryParse(p[i], out int num) || num < 0 || num > (i == 1 ? L.MaxLog : 1200) || num.ToString() != p[i])
                    return "unknown";
            }
            if (int.Parse(p[1]) < ((Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>())).GetInt("rev", 0))
                return "unknown";
            if (!ValidId(p[2]) || !ValidId(p[3]) || (p[2] != "-" && p[2] == p[3]))
                return "unknown";
            if (p[3] != "-" && !(bool)s.GetOrDefault("rack", false))
                return "rack_first";
            if (int.Parse(p[4]) < 3 || int.Parse(p[5]) < 3 || int.Parse(p[4]) > 13 || int.Parse(p[5]) > 10 || int.Parse(p[6]) > int.Parse(p[4]) * int.Parse(p[5]))
                return "unknown";
            return "";
        }

        public static void Apply(Dictionary<string, object> s, string action)
        {
            var p = action.Split(':');
            var old = (Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>());
            s["plant"] = new Dictionary<string, object>
            {
                { "annex", p[2] },
                { "rack", p[3] },
                { "rev", int.Parse(p[1]) },
                { "area", int.Parse(p[4]) * int.Parse(p[5]) },
                { "active_ac", int.Parse(p[6]) },
                { "other", int.Parse(p[7]) },
                { "temp", double.Parse(old.GetOrDefault("temp", 22.0).ToString()) },
                { "hot", old.GetInt("hot", 0) }
            };
        }

        public static bool Mounted(Dictionary<string, object> d, string id)
        {
            return id == EMPTY || (((Dictionary<string, object>)d.GetOrDefault("items", new Dictionary<string, object>())).GetOrDefault(id, new Dictionary<string, object>()).GetOrDefault("kind", "").ToString() == "rack" && L.ServerRoomEnclosing(d, L.Footprint((Dictionary<string, object>)d.GetOrDefault("items", new Dictionary<string, object>()).GetOrDefault(id, new Dictionary<string, object>()))).HasArea());
        }

        public static Dictionary<string, object> RoomMetrics(Dictionary<string, object> d, string roomId)
        {
            var rm = L.RoomById(d, roomId);
            var isFreeform = false;
            if (rm.Count == 0)
            {
                foreach (var fr in L.Walls.DetectRooms(d, L))
                {
                    if (fr.Id.ToString() == roomId)
                    {
                        rm = fr;
                        isFreeform = true;
                        break;
                    }
                }
            }
            if (rm.Count == 0)
                return new Dictionary<string, object>();

            var r = L.Rect(rm.Rect);
            var cellMap = (Dictionary<string, object>)rm.GetOrDefault("cell_map", new Dictionary<string, object>());
            var racks = 0;
            var activeAc = 0;
            var coolingUnits = 0.0;
            var other = 0;

            foreach (var e in ((Dictionary<string, object>)d.GetOrDefault("items", new Dictionary<string, object>())).Values)
            {
                var fp = L.Footprint((Dictionary<string, object>)e);
                var inside = true;
                if (isFreeform)
                {
                    for (int y = fp.Position.Y; y < fp.End.Y; y++)
                    {
                        for (int x = fp.Position.X; x < fp.End.X; x++)
                        {
                            if (!cellMap.ContainsKey($"{x},{y}"))
                            {
                                inside = false;
                                break;
                            }
                        }
                        if (!inside)
                            break;
                    }
                    if (!inside)
                        continue;
                }
                else if (!r.Encloses(fp))
                    continue;

                if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "rack" && (bool)((Dictionary<string, object>)e).GetOrDefault("power", true) && !(bool)((Dictionary<string, object>)e).GetOrDefault("fault", false))
                    racks++;
                else if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "ac" && (bool)((Dictionary<string, object>)e).GetOrDefault("power", true) && !(bool)((Dictionary<string, object>)e).GetOrDefault("fault", false))
                {
                    activeAc++;
                    coolingUnits += int.Parse(((Dictionary<string, object>)e).GetOrDefault("tier", 0).ToString()) >= 1 ? 1.75 : 1.0;
                }
                else if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "pc")
                    other += 4;
                else if (((Dictionary<string, object>)e).GetOrDefault("kind", "").ToString() == "coffee")
                    other += 1;
            }

            return new Dictionary<string, object>
            {
                { "id", rm.Id.ToString() },
                { "kind", rm.Kind.ToString() },
                { "area", rm.GetInt("area", r.GetArea()) },
                { "racks", racks },
                { "active_ac", activeAc },
                { "cooling_units", coolingUnits },
                { "cooling", 2.2 * coolingUnits },
                { "other", other }
            };
        }

        public static bool Matches(string action, Dictionary<string, object> d)
        {
            var p = action.Split(':');
            return p.Length == 8 && Mounted(d, p[2]) && Mounted(d, p[3]) && action == Snapshot(d, p[2], p[3]);
        }

        public static bool ValidHistory(Dictionary<string, object> s, Dictionary<string, object> d)
        {
            if (!s.ContainsKey("plant"))
                return true;
            if (!(d.GetOrDefault("log", new List<object>()) is List<object> log))
                return false;

            var replay = L.Seed();
            if ((bool)d.GetOrDefault("open_floor", false))
                replay.OpenFloor = true;

            foreach (var eventItem in (List<object>)s.GetOrDefault("log", new List<object>()))
            {
                if (!(eventItem is string eventStr) || !eventStr.StartsWith("plant:"))
                    continue;
                var p = eventStr.Split(':');
                if (p.Length != 8)
                    return false;
                var stop = int.Parse(p[1]);
                if (stop < replay.Log.Count || stop > log.Count)
                    return false;
                while (replay.Log.Count < stop)
                {
                    var a = (Dictionary<string, object>)log[replay.Log.Count];
                    if (!L.Apply(replay, a, 100000, int.Parse(a.GetOrDefault("charge", "0").ToString()) != 0))
                        return false;
                }
                if (!Matches(eventStr, replay))
                    return false;
            }

            var v = (Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>());
            if (v.GetOrDefault("annex", "").ToString() == "-" && v.GetOrDefault("rack", "").ToString() == "-")
                return true;
            return Mounted(d, v.GetOrDefault("annex", "").ToString()) && Mounted(d, v.GetOrDefault("rack", "").ToString()) && Snapshot(d, v.GetOrDefault("annex", "").ToString(), v.GetOrDefault("rack", "").ToString(), v.GetInt("rev", 0)) == Snapshot(replay, v.GetOrDefault("annex", "").ToString(), v.GetOrDefault("rack", "").ToString(), v.GetInt("rev", 0));
        }

        public static double Cooling(Dictionary<string, object> s)
        {
            return 2.2 * ((Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>())).GetInt("active_ac", 0);
        }

        public static void Advance(Dictionary<string, object> s, double heat)
        {
            var p = (Dictionary<string, object>)s.GetOrDefault("plant", new Dictionary<string, object>());
            var factor = MathHelpers.Clamp(16.0 / p.GetInt("area", 1), 0.24, 1.65);
            p["temp"] = MathHelpers.Clamp(double.Parse(p.GetOrDefault("temp", 22.0).ToString()) + factor * (heat + 0.1 * p.GetInt("other", 0) - Cooling(s) - 0.12 * (double.Parse(p.GetOrDefault("temp", 22.0).ToString()) - 22.0)), 19.0, 50.0);
            p["hot"] = double.Parse(p.GetOrDefault("temp", 22.0).ToString()) >= 28.0 ? p.GetInt("hot", 0) + 1 : p.GetInt("hot", 0);
        }
    }
}
