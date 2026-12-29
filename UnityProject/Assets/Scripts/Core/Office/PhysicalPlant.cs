using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class PhysicalPlant
    {
        private const string EMPTY = "-";

        public static string Bound(Dictionary<string, object> s, string host)
        {
            return s.GetDict("plant").GetOrDefault(host, EMPTY).ToString();
        }

        public static string Snapshot(Dictionary<string, object> d, string a, string b, int index = -1)
        {
            var room = StudioLayout.Rect(d.GetList("room"));
            var cool = 0;
            var other = 0;
            foreach (var raw in d.GetDict("items").Values)
            {
                if (raw is not Dictionary<string, object> e) continue;
                if (!room.Encloses(StudioLayout.Footprint(e))) continue;
                var kind = e.GetString("kind", "");
                if (kind == "ac" && e.GetBool("power", true) && !e.GetBool("fault", false)) cool++;
                if (kind == "pc") other += 4;
                if (kind == "coffee") other += 1;
            }
            return $"plant:{(index < 0 ? d.GetList("log").Count : index)}:{a}:{b}:{room.Size.X}:{room.Size.Y}:{cool}:{other}";
        }

        public static bool ValidId(string id)
        {
            return id == EMPTY || (id.StartsWith("i") && int.TryParse(id.Substring(1), out int num) && num >= 1 && num <= StudioLayout.MAX_PLAYER_ACTIONS * (2 + StudioLayout.ACCESSORIES.Count) && num.ToString() == id.Substring(1));
        }

        public static string Reason(Dictionary<string, object> s, string action)
        {
            var p = action.Split(':');
            if (p.Length != 8) return "unknown";
            for (int i = 1; i <= 7; i++)
            {
                if (i == 2 || i == 3) continue;
                if (!int.TryParse(p[i], out int num) || num < 0 || num > (i == 1 ? StudioLayout.MAX_LOG : 1200) || num.ToString() != p[i])
                    return "unknown";
            }
            if (int.Parse(p[1]) < s.GetDict("plant").GetInt("rev", 0)) return "unknown";
            if (!ValidId(p[2]) || !ValidId(p[3]) || (p[2] != "-" && p[2] == p[3])) return "unknown";
            if (p[3] != "-" && !s.GetBool("rack", false)) return "rack_first";
            if (int.Parse(p[4]) < 3 || int.Parse(p[5]) < 3 || int.Parse(p[4]) > 13 || int.Parse(p[5]) > 10 || int.Parse(p[6]) > int.Parse(p[4]) * int.Parse(p[5]))
                return "unknown";
            return "";
        }

        public static void Apply(Dictionary<string, object> s, string action)
        {
            var p = action.Split(':');
            var old = s.GetDict("plant");
            s["plant"] = new Dictionary<string, object>
            {
                { "annex", p[2] },
                { "rack", p[3] },
                { "rev", int.Parse(p[1]) },
                { "area", int.Parse(p[4]) * int.Parse(p[5]) },
                { "active_ac", int.Parse(p[6]) },
                { "other", int.Parse(p[7]) },
                { "temp", old.GetDouble("temp", 22.0) },
                { "hot", old.GetInt("hot", 0) }
            };
        }

        public static bool Mounted(Dictionary<string, object> d, string id)
        {
            if (id == EMPTY) return true;
            var item = d.GetDict("items").GetDict(id);
            return item.GetString("kind", "") == "rack" && StudioLayout.ServerRoomEnclosing(d, StudioLayout.Footprint(item)).HasArea();
        }

        public static Dictionary<string, object> RoomMetrics(Dictionary<string, object> d, string roomId)
        {
            var rm = StudioLayout.RoomById(d, roomId);
            var isFreeform = false;
            if (rm.Count == 0)
            {
                foreach (var fr in FreeformWalls.DetectRooms(d, typeof(StudioLayout)))
                {
                    if (fr.GetString("id", "") == roomId)
                    {
                        rm = fr;
                        isFreeform = true;
                        break;
                    }
                }
            }
            if (rm.Count == 0) return new Dictionary<string, object>();

            var r = StudioLayout.Rect(rm.GetList("rect"));
            var cellMapObj = rm.GetOrDefault("cell_map");
            var racks = 0;
            var activeAc = 0;
            var coolingUnits = 0.0;
            var other = 0;

            foreach (var raw in d.GetDict("items").Values)
            {
                if (raw is not Dictionary<string, object> e) continue;
                var fp = StudioLayout.Footprint(e);
                var inside = true;
                if (isFreeform)
                {
                    for (int y = fp.Position.Y; y < fp.End.Y; y++)
                    {
                        for (int x = fp.Position.X; x < fp.End.X; x++)
                        {
                            var has = cellMapObj is Dictionary<Int2, bool> cm ? cm.ContainsKey(new Int2(x, y))
                                : cellMapObj is Dictionary<string, object> cms && cms.ContainsKey($"{x},{y}");
                            if (!has) { inside = false; break; }
                        }
                        if (!inside) break;
                    }
                    if (!inside) continue;
                }
                else if (!r.Encloses(fp)) continue;

                var kind = e.GetString("kind", "");
                if (kind == "rack" && e.GetBool("power", true) && !e.GetBool("fault", false)) racks++;
                else if (kind == "ac" && e.GetBool("power", true) && !e.GetBool("fault", false))
                {
                    activeAc++;
                    coolingUnits += e.GetInt("tier", 0) >= 1 ? 1.75 : 1.0;
                }
                else if (kind == "pc") other += 4;
                else if (kind == "coffee") other += 1;
            }

            return new Dictionary<string, object>
            {
                { "id", rm.GetString("id", "") },
                { "kind", rm.GetString("kind", "") },
                { "area", rm.GetInt("area", r.Area) },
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
            if (!s.ContainsKey("plant")) return true;
            if (d.GetOrDefault("log") is not List<object> log) return false;

            var replay = StudioLayout.Seed();
            if (d.GetBool("open_floor", false)) replay["open_floor"] = true;

            foreach (var eventItem in s.GetList("log"))
            {
                if (eventItem is not string eventStr || !eventStr.StartsWith("plant:")) continue;
                var p = eventStr.Split(':');
                if (p.Length != 8) return false;
                var stop = int.Parse(p[1]);
                var replayLog = replay.GetList("log");
                if (stop < replayLog.Count || stop > log.Count) return false;
                while (replayLog.Count < stop)
                {
                    var a = log[replayLog.Count] as Dictionary<string, object>;
                    if (!StudioLayout.Apply(replay, a, 100000, a.GetInt("charge", 0) != 0)) return false;
                    replayLog = replay.GetList("log");
                }
                if (!Matches(eventStr, replay)) return false;
            }

            var v = s.GetDict("plant");
            var annex = v.GetString("annex", "");
            var rack = v.GetString("rack", "");
            if (annex == "-" && rack == "-") return true;
            return Mounted(d, annex) && Mounted(d, rack)
                && Snapshot(d, annex, rack, v.GetInt("rev", 0)) == Snapshot(replay, annex, rack, v.GetInt("rev", 0));
        }

        public static double Cooling(Dictionary<string, object> s)
        {
            return 2.2 * s.GetDict("plant").GetInt("active_ac", 0);
        }

        public static void Advance(Dictionary<string, object> s, double heat)
        {
            var p = s.GetDict("plant");
            var area = Math.Max(1, p.GetInt("area", 1));
            var curTemp = p.GetDouble("temp", 22.0);
            var factor = MathHelpers.Clamp(16.0 / area, 0.24, 1.65);
            var nextTemp = MathHelpers.Clamp(curTemp + factor * (heat + 0.1 * p.GetInt("other", 0) - Cooling(s) - 0.12 * (curTemp - 22.0)), 19.0, 50.0);
            p["temp"] = nextTemp;
            p["hot"] = nextTemp >= 28.0 ? p.GetInt("hot", 0) + 1 : p.GetInt("hot", 0);
        }
    }
}
