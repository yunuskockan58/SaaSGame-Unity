using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SaaSGame.Core;
using CloudDatacenter = SaaSGame.Core.Sim.CloudDatacenter;

namespace SaaSGame.Core.Office
{
    public class WorkstationConditions
    {
        // Hooks populated once sim/ (Issue #4-#8) is migrated.
        public static Func<int, int, Dictionary<string, object>> OfficeShiftTimes = (_, _) =>
            new Dictionary<string, object> { { "arrival", 540.0 }, { "departure", 1080.0 } };
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ =>
            new List<Dictionary<string, object>>();
        public static double MentorDistance = 3.0;
        public static double NoiseSensitiveFansMult = 1.35;

        /// <summary>Distance in grid cells at which a lamp stops helping the people around it.</summary>
        public const double FloorLampReach = 7.0;
        public const double WallLampReach = 5.0;
        public const double DecorReach = 7.0;

        /// <summary>Most that decoration and daylight can add to the comfort of a desk.</summary>
        public const double DecorBonus = 0.035;
        public const double WindowBonus = 0.01;
        public const double WindowBonusMax = 0.04;
        private static object _wallsSeen;

        public static readonly Vector3 ENTRY = new Vector3(0, 0, 2.64f);
        public static readonly double[] CHAIR = { 0.93, 0.81, 0.68 };
        public static readonly double[] MONITOR = { 1.04, 1.09, 1.15 };
        public static readonly double MEETING_SPEED = 1.08;
        public static readonly double MEETING_MORALE = 3.0;
        public static readonly Dictionary<string, object> NEUTRAL = new Dictionary<string, object>
        {
            { "desk_comfort", 1.0 },
            { "chair_fatigue", 1.0 },
            { "pc_speed", 1.0 },
            { "monitor_focus", 1.0 },
            { "noise", 0.0 },
            { "climate", 22.0 },
            { "complaint", "" },
            { "coffee_access", false },
            { "plant_lighting", 1.0 },
            { "net_speed", 1.0 },
            { "need_rate", 1.0 },
            { "next_change", 1080.0 },
            { "ops_kiosk_access", false },
            { "meeting_access", false },
            { "meeting_morale", 0.0 },
            { "meeting_speed", 1.0 }
        };

        private static readonly object _geoLock = new object();
        private static Dictionary<string, object> _items = new Dictionary<string, object>();
        private static List<object> _room = new List<object>();
        private static Dictionary<string, object> _rooms = new Dictionary<string, object>();
        private static Dictionary<string, object> _plots = new Dictionary<string, object>();
        private static int _flags = -1;
        private static Dictionary<string, object> _open = new Dictionary<string, object>();
        private static Dictionary<string, Dictionary<string, object>> _stations = new Dictionary<string, Dictionary<string, object>>();
        private static int _meetingState = -1;
        private static string _emptyRacks = "";

        /// <summary>Cabinets with nothing in them, as ";i4;i9;". They have no fans, so they make no noise.</summary>
        private static string EmptyRacks(Dictionary<string, object> s, Dictionary<string, object> items)
        {
            var ids = ";";
            foreach (var kv in items)
                if (kv.Value is Dictionary<string, object> e && e.GetString("kind") == "rack" && Sim.ModularRacks.FilledU(s, kv.Key) == 0)
                    ids += kv.Key + ";";
            return ids;
        }

        public static string Zone(Dictionary<string, object> d, Dictionary<string, object> item)
        {
            var f = StudioLayout.Footprint(item);
            var rm = StudioLayout.RoomEnclosing(d, f);
            if (rm != null && rm.ContainsKey("id"))
            {
                var rid = rm.GetString("id");
                return rid == "legacy" ? "plant" : $"room:{rid}";
            }
            if (StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("annex")).Encloses(f))
            {
                return "annex";
            }
            return "office";
        }

        private static Vector2 RectCenter(RectInt r)
            => new Vector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f);

        public static bool WithinMentorRange(Dictionary<string, object> d, string a, string b)
        {
            var items = d.GetDict("items");
            if (a == b || !items.ContainsKey(a) || !items.ContainsKey(b)) return false;
            var ia = items.GetDict(a);
            var ib = items.GetDict(b);
            if (Zone(d, ia) != Zone(d, ib)) return false;
            var first = RectCenter(StudioLayout.Footprint(ia));
            var second = RectCenter(StudioLayout.Footprint(ib));
            return first.DistanceTo(second) * StudioLayout.C.GetDouble("cell", 0.48) <= MentorDistance + 0.000001;
        }

        private static void SyncGeometry(Dictionary<string, object> d)
        {
            var flags = d.GetInt("scope", 0) + 2 * (d.GetBool("open_floor", false) ? 1 : 0) + 4 * (d.GetBool("annex_floor", false) ? 1 : 0);
            var items = d.GetDict("items");
            d.TryGetValue("walls", out var wallsNow);
            if (!ReferenceEquals(wallsNow, _wallsSeen))
            {
                _wallsSeen = wallsNow;
                _stations.Clear();
            }
            var room = d.GetList("room");
            var rooms = d.GetDict("rooms");
            var plots = d.GetDict("plots");
            if (_flags != flags || _room.Count != room.Count || _rooms.Count != rooms.Count || _plots.Count != plots.Count || _items.Count != items.Count
                || !JsonHelper.Stringify(_items).Equals(JsonHelper.Stringify(items)))
            {
                _flags = flags;
                _room = new List<object>(room);
                _rooms = new Dictionary<string, object>(rooms);
                _plots = new Dictionary<string, object>(plots);
                _items = new Dictionary<string, object>(items);
                _stations.Clear();
                _open = CloudDatacenter.OpenHardware(d);
                _meetingState = -1;
            }
        }

        private static bool OfficeMeeting(Dictionary<string, object> d)
        {
            if (_meetingState < 0)
            {
                _meetingState = 0;
                foreach (var raw in _items.Values)
                {
                    if (raw is not Dictionary<string, object> item || item.GetString("kind") != "meeting") continue;
                    if (StudioNavigation.ServiceSpot(d, ENTRY, item).IsFinite())
                    {
                        _meetingState = 1;
                        break;
                    }
                }
            }
            return _meetingState == 1;
        }

        public static bool MeetingAccess(Dictionary<string, object> d)
        {
            lock (_geoLock)
            {
                SyncGeometry(d);
                return OfficeMeeting(d);
            }
        }

        private static Dictionary<string, object> Environment(Dictionary<string, object> s, Dictionary<string, object> d, string id)
        {
            var emptyRacks = EmptyRacks(s, d.GetDict("items"));
            lock (_geoLock)
            {
                SyncGeometry(d);
                if (emptyRacks != _emptyRacks)
                {
                    _emptyRacks = emptyRacks;
                    _stations.Clear();
                }
                if (_stations.TryGetValue(id, out var cached)) return cached;
                return _BuildEnvironmentLocked(d, id);
            }
        }

        private static Dictionary<string, object> _BuildEnvironmentLocked(Dictionary<string, object> d, string id)
        {
            var items = d.GetDict("items");
            var desk = items.GetDict(id);
            var area = Zone(d, desk);
            var f = StudioLayout.Footprint(desk);
            var center = RectCenter(f);
            var plant = 0.0;
            var decor = 0.0;
            var sound = 0.0;
            var fans = 0.0;
            var roomRack = false;
            var head = false;
            var lamp = false;
            var areaLight = 0.0;
            var chair = CHAIR[MathHelpers.Clampi(desk.GetInt("tier", 0), 0, 2)];
            var screen = 1.0;
            var cpu = 1.0;
            var pcId = "";
            var coffeeItems = new List<Dictionary<string, object>>();
            var kioskPresent = false;
            var neighbors = new Dictionary<string, object>();
            var areaRm = area.StartsWith("room:") ? StudioLayout.RoomEnclosing(d, f) : null;
            var keys = new List<string>(items.Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                var e = items.GetDict(key);
                var kind = e.GetString("kind");
                if (e.GetString("desk") == id)
                {
                    var t = e.GetInt("tier", 0);
                    switch (kind)
                    {
                        case "chair": chair = CHAIR[MathHelpers.Clampi(t, 0, 2)]; break;
                        case "monitor": screen = MONITOR[MathHelpers.Clampi(t, 0, 2)]; break;
                        case "headset": head = true; break;
                        case "lamp": lamp = true; break;
                        case "pc":
                            cpu = CloudDatacenter.Rate("pc", t);
                            pcId = key;
                            break;
                    }
                }
                if (kind == "ops_kiosk") kioskPresent = true;
                if (kind == "coffee" && e.GetBool("power", true) && !e.GetBool("fault", false)) coffeeItems.Add(e);
                if (key != id && (kind == "painting" || kind == "rug" || kind == "bookshelf") && Zone(d, e) == area)
                {
                    decor += 0.5 * Math.Max(0.0, 1.0 - center.DistanceTo(RectCenter(StudioLayout.Footprint(e))) / DecorReach);
                    continue;
                }
                if (key == id || (kind != "floor_lamp" && kind != "wall_lamp" && kind != "plant" && kind != "decor_plant" && kind != "rack" && kind != "office_rack" && kind != "annex_rack" && kind != "annex_rack2" && kind != "desk"))
                    continue;
                if (Zone(d, e) != area) continue;
                var g = StudioLayout.Footprint(e);
                var distance = center.DistanceTo(RectCenter(g));
                var near = Math.Max(0.0, 1.0 - distance / 6.0);
                if (kind == "floor_lamp") areaLight += Math.Max(0.0, 1.0 - distance / FloorLampReach);
                else if (kind == "wall_lamp") areaLight += 0.6 * Math.Max(0.0, 1.0 - distance / WallLampReach);
                else if (kind == "plant" || kind == "decor_plant") plant = Math.Max(plant, near);
                else if (kind == "desk")
                {
                    if (near > 0) neighbors[key] = 0.20 * near;
                }
                else if (e.GetBool("power", true) && !e.GetBool("fault", false) && !_emptyRacks.Contains(";" + key + ";"))
                {
                    var unisolatedRack = kind == "rack" && (area == "office" || areaRm.GetString("kind") != "server");
                    if (unisolatedRack)
                    {
                        roomRack = true;
                        fans += 0.35 + 0.45 / (1.0 + distance / 4.0);
                    }
                    else sound += 0.72 * near;
                }
            }
            var coffee = false;
            var kioskAccess = false;
            if (kioskPresent || coffeeItems.Count > 0)
            {
                var start = StudioNavigation.SeatSpot(d, ENTRY, desk);
                if (start.IsFinite())
                {
                    if (kioskPresent) kioskAccess = StudioNavigation.AccessibleKiosk(d, start);
                    foreach (var machine in coffeeItems)
                    {
                        if (StudioNavigation.InteractionSpot(d, start, machine).IsFinite())
                        {
                            coffee = true;
                            break;
                        }
                    }
                }
            }
            var baseDict = new Dictionary<string, object>
            {
                { "desk", StudioLayout.Rate("desk", desk.GetInt("tier", 0)) },
                { "chair", chair },
                { "screen", screen },
                { "cpu", cpu },
                { "pc_id", pcId },
                { "plant", plant },
                { "decor", Math.Min(1.0, decor) },
                { "windows", d.GetDict("walls").Count == 0 ? 0 : StudioLayout.RoomEnclosing(d, f).GetInt("window_count", 0) },
                { "lamp", lamp },
                { "area_light", Math.Min(1.0, areaLight) },
                { "noise", sound },
                { "fans", head ? 0.0 : fans },
                { "room_rack", roomRack },
                { "isolation", head ? 0.32 : 1.0 },
                { "neighbors", neighbors },
                { "zone", area },
                { "coffee", coffee },
                { "ops_kiosk_access", kioskAccess },
                { "meeting", OfficeMeeting(d) }
            };
            _stations[id] = baseDict;
            return baseDict;
        }

        public static Dictionary<string, object> Attendance(Dictionary<string, object> d, string who, int day, int index, double minute, bool isHybrid)
        {
            var shift = new Dictionary<string, object>(OfficeShiftTimes(day, index));
            if (isHybrid)
            {
                if (minute < 720.0 && HybridDesk.StationFor(d, who, day, 780.0) == "")
                    shift["departure"] = 712.0;
                else if (minute >= 780.0)
                    shift["arrival"] = 780.0;
            }
            return shift;
        }

        public static Dictionary<string, object> Measure(Dictionary<string, object> s, string deskId, double minute = -1.0, string personality = "")
        {
            var d = s.GetDict("studio");
            var items = d.GetDict("items");
            if (deskId == "" || items.GetDict(deskId).GetString("kind") != "desk")
            {
                var output = new Dictionary<string, object>(NEUTRAL);
                if (MeetingAccess(d))
                {
                    output["meeting_access"] = true;
                    output["meeting_speed"] = MEETING_SPEED;
                    output["meeting_morale"] = MEETING_MORALE;
                }
                return output;
            }
            var b = Environment(s, d, deskId);
            var hosts = s.GetDict("hosts");
            var temp = 22.0;
            var openHw = _open.Count > 0 ? CloudDatacenter.OpenHardware(d, s) : CloudDatacenter.OpenHardware(d);
            var zone = b.GetString("zone");
            if (zone == "office") temp = CloudDatacenter.OfficeClimate(s, openHw);
            else if (zone == "technical") temp = CloudDatacenter.TechTemperature(s, CloudDatacenter.Row(s)) * 0.01;
            else if (zone == "plant") temp = hosts.GetDict("plant").GetDouble("temp", 22.0);
            else if (zone.StartsWith("room:"))
            {
                var rid = zone.Substring(5);
                var rm = StudioLayout.RoomEnclosing(d, StudioLayout.Footprint(items.GetDict(deskId)));
                if (rm.GetString("kind") == "server" && s.GetInt("phase", 0) == 8 && s.GetBool("product", false))
                    temp = CloudDatacenter.RoomTemperature(s, rid);
                else if (b.GetBool("room_rack", false) && openHw.Count > 0)
                    temp = CloudDatacenter.OfficeClimate(s, openHw);
                else
                    temp = 22.0;
            }
            else if (zone == "annex")
            {
                temp = hosts.GetDouble("temp", s.GetDict("management").GetDouble("temp", 22.0));
            }
            if (minute < 0) minute = s.GetDict("office").GetDouble("minute", 540.0);
            var noise = b.GetDouble("noise", 0.0);
            var next = minute < 960.0 ? 960.0 : (minute < 1020.0 ? 1020.0 : 1080.0);
            var neighbors = b.GetDict("neighbors");
            if (neighbors.Count > 0)
            {
                var roster = SimEmployees(s);
                var rows = s.GetDict("office").GetDict("crew").GetList("workers");
                var day = s.GetDict("office").GetInt("day", s.GetInt("day", 1));
                if (d.GetDict("desk_slots").Count > 0)
                {
                    foreach (var boundary in new[] { 720.0, 780.0, 1080.0 })
                    {
                        if (minute < boundary) { next = Math.Min(next, boundary); break; }
                    }
                }
                foreach (var id in neighbors.Keys)
                {
                    var occupant = HybridDesk.ActiveWorker(d, id, day, minute);
                    if (occupant == "") continue;
                    for (var i = 0; i < roster.Count; i++)
                    {
                        var e = roster[i];
                        if (e.GetString("id") != occupant) continue;
                        if (i < rows.Count && rows[i].GetString("duty", "auto") == "off") break;
                        var shift = Attendance(d, occupant, day, i, minute, HybridDesk.HasSlots(d, id));
                        var arrival = shift.GetDouble("arrival", 540.0);
                        var departure = shift.GetDouble("departure", 1080.0);
                        if (minute < arrival) next = Math.Min(next, arrival);
                        else if (minute < departure)
                        {
                            next = Math.Min(next, departure);
                            if (minute < 720.0 || minute >= 780.0) noise += neighbors.GetDouble(id, 0.0);
                            break;
                        }
                    }
                }
            }
            var ambient = Math.Min(1.0, noise);
            var fans = b.GetDouble("fans", 0.0);
            noise = Math.Min(1.0, noise + fans);
            if (personality == "noise_sensitive") noise += (noise - ambient) * (NoiseSensitiveFansMult - 1.0);
            noise *= b.GetDouble("isolation", 1.0);
            var cause = "";
            if ((zone == "office" || b.GetBool("room_rack", false)) && openHw.Count > 0)
            {
                var hot = temp >= 27.0;
                var loud = noise >= 0.35 && fans > 0;
                cause = loud ? (hot ? "both" : "noise") : (hot ? "heat" : "");
            }
            var shade = minute < 960.0 ? 0.0 : Math.Min(b.GetBool("lamp", false) ? 0.045 : 0.09, 0.09 - 0.08 * b.GetDouble("area_light", 0.0));
            var daylight = minute < 960.0 ? Math.Min(WindowBonusMax, WindowBonus * b.GetInt("windows", 0)) : 0.0;
            var livingLight = 1.0 + 0.065 * b.GetDouble("plant", 0.0) + DecorBonus * b.GetDouble("decor", 0.0) + daylight - shade;
            var thermal = MathHelpers.Clamp((Math.Max(0.0, temp - 24.0) + Math.Max(0.0, 20.0 - temp)) / 18.0, 0.0, 1.0);
            var pcMult = EquipmentMaintenance.PcFactor(s, b.GetString("pc_id"));
            var cpuEff = b.GetDouble("cpu", 1.0) * pcMult;
            var net = b.GetDouble("desk", 1.0) * cpuEff * b.GetDouble("screen", 1.0) * (1.0 - 0.12 * noise) * (1.0 - 0.18 * thermal) * livingLight;
            var need = b.GetDouble("chair", 1.0) / b.GetDouble("desk", 1.0) * (1.0 + 0.22 * noise + 0.32 * thermal) * (b.GetBool("coffee", false) ? 0.91 : 1.0) / livingLight;
            var meeting = b.GetBool("meeting", false);
            return new Dictionary<string, object>
            {
                { "desk_comfort", b["desk"] },
                { "chair_fatigue", b["chair"] },
                { "pc_speed", cpuEff },
                { "monitor_focus", b["screen"] },
                { "noise", noise },
                { "headset", b.GetDouble("isolation", 1.0) < 1.0 },
                { "climate", temp },
                { "complaint", cause },
                { "coffee_access", b["coffee"] },
                { "ops_kiosk_access", b["ops_kiosk_access"] },
                { "plant_lighting", livingLight },
                { "net_speed", net },
                { "need_rate", need },
                { "next_change", next },
                { "meeting_access", meeting },
                { "meeting_speed", meeting ? MEETING_SPEED : 1.0 },
                { "meeting_morale", meeting ? MEETING_MORALE : 0.0 }
            };
        }

        public static Dictionary<string, object> Exposure(Dictionary<string, object> s)
        {
            var studio = s.GetDict("studio");
            SyncGeometry(studio);
            var openHw = _open.Count > 0 ? CloudDatacenter.OpenHardware(studio, s) : CloudDatacenter.OpenHardware(studio);
            var affected = new Dictionary<string, object>();
            var output = new Dictionary<string, object>
            {
                { "climate", CloudDatacenter.OfficeClimate(s, openHw) },
                { "affected", affected },
                { "open", openHw.Count > 0 }
            };
            if (openHw.Count == 0) return output;
            var day = s.GetDict("office").GetInt("day", s.GetInt("day", 1));
            var minute = s.GetDict("office").GetDouble("minute", 540.0);
            var roster = SimEmployees(s);
            var rows = s.GetDict("office").GetDict("crew").GetList("workers");
            for (var i = 0; i < roster.Count; i++)
            {
                var e = roster[i];
                if (e.Count == 0) continue;
                var eid = e.GetString("id");
                var desk = HybridDesk.StationFor(studio, eid, day, minute);
                if (desk == "") continue;
                if (i < rows.Count)
                {
                    var w = rows[i];
                    if (w.GetString("duty", "auto") == "off" || w.GetString("mode") != "work" || w.GetString("goal") != "desk") continue;
                }
                var reading = Measure(s, desk, minute);
                if (reading.GetString("complaint") != "")
                {
                    affected[eid] = new Dictionary<string, object>
                    {
                        { "name", e.GetOrDefault("name", "") },
                        { "desk", desk },
                        { "cause", reading["complaint"] },
                        { "noise", reading["noise"] }
                    };
                }
            }
            return output;
        }

        public static int SalesInterval(string cause)
        {
            return cause == "both" ? 8 : (cause != "" ? 16 : 0);
        }
    }
}
