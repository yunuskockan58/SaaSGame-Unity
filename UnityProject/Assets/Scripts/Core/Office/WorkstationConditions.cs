using System.Collections.Generic;
using System.Numerics;

namespace SaaSGame.Core.Office
{
    public class WorkstationConditions
    {
        public static readonly Dictionary<string, object> Traits = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/sim/staff_traits.json");
        public static readonly Dictionary<string, object> L = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/office/studio_layout.json");
        public static readonly Dictionary<string, object> N = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/office/studio_navigation.json");
        public static readonly Dictionary<string, object> Hybrid = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/office/hybrid_desk.json");
        public static readonly Dictionary<string, object> Cloud = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/sim/cloud_datacenter.json");
        public static readonly Dictionary<string, object> Maintenance = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/sim/equipment_maintenance.json");
        public static readonly Dictionary<string, object> Schedule = JsonHelper.LoadFromFile<Dictionary<string, object>>("Data/sim/office_schedule.json");

        public static readonly Vector3 ENTRY = new Vector3(0, 0, 2.64);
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

        private static Dictionary<string, Dictionary<string, object>> _items = new Dictionary<string, Dictionary<string, object>>();
        private static List<object> _room = new List<object>();
        private static Dictionary<string, object> _rooms = new Dictionary<string, object>();
        private static Dictionary<string, object> _plots = new Dictionary<string, object>();
        private static int _flags = -1;
        private static Dictionary<string, object> _open = new Dictionary<string, object>();
        private static Dictionary<string, Dictionary<string, object>> _stations = new Dictionary<string, Dictionary<string, object>>();
        private static int _meetingState = -1;

        public static string Zone(Dictionary<string, object> d, Dictionary<string, object> item)
        {
            var f = StudioLayout.Footprint(item);
            var rm = StudioLayout.RoomEnclosing(d, f);
            if (rm != null && rm.ContainsKey("id"))
            {
                return rm["id"].ToString() == "legacy" ? "plant" : $"room:{rm["id"]}";
            }
            if (StudioLayout.Rect(StudioLayout.C.Regions["annex"]).Encloses(f))
            {
                return "annex";
            }
            return "office";
        }

        public static bool WithinMentorRange(Dictionary<string, object> d, string a, string b)
        {
            if (a == b || !d.GetDict("items").ContainsKey(a) || !d.GetDict("items").ContainsKey(b))
            {
                return false;
            }
            if (Zone(d, d.GetDict("items")[a]) != Zone(d, d.GetDict("items")[b]))
            {
                return false;
            }
            var first = StudioLayout.Rect(StudioLayout.Footprint(d.GetDict("items")[a])).center;
            var second = StudioLayout.Rect(StudioLayout.Footprint(d.GetDict("items")[b])).center;
            return first.DistanceTo(second) * StudioLayout.C.Cell <= Traits.GetDict("catalog").GetDouble("mentor", "distance") + 0.000001;
        }

        private static void SyncGeometry(Dictionary<string, object> d)
        {
            var flags = (int)d.GetOrDefault("scope", 0) + 2 * (d.GetBool("open_floor", false) ? 1 : 0) + 4 * (d.GetBool("annex_floor", false) ? 1 : 0);
            var items = d.GetDict("items");
            var room = d.GetList("room");
            var rooms = d.GetDict("rooms");
            var plots = d.GetDict("plots");
            if (_flags != flags || !_room.SequenceEqual(room) || !_rooms.SequenceEqual(rooms) || !_plots.SequenceEqual(plots) || !_items.SequenceEqual(items))
            {
                _flags = flags;
                _room = new List<object>(room);
                _rooms = new Dictionary<string, object>(rooms);
                _plots = new Dictionary<string, object>(plots);
                _items = new Dictionary<string, Dictionary<string, object>>(items);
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
                foreach (var item in _items.Values)
                {
                    if (item.GetOrDefault("kind", "").ToString() != "meeting")
                    {
                        continue;
                    }
                    if (StudioNavigation.ServiceSpot(d, ENTRY, item).IsFinite)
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
            SyncGeometry(d);
            return OfficeMeeting(d);
        }

        private static Dictionary<string, object> Environment(Dictionary<string, object> d, string id)
        {
            SyncGeometry(d);
            if (_stations.ContainsKey(id))
            {
                return _stations[id];
            }
            var desk = d.GetDict("items")[id];
            var area = Zone(d, desk);
            var f = StudioLayout.Footprint(desk);
            var center = new Vector2(f.GetDict("position").GetX(), f.GetDict("position").GetY()) + new Vector2(f.GetDict("size").GetX(), f.GetDict("size").GetY()) * 0.5f;
            var plant = 0.0;
            var sound = 0.0;
            var fans = 0.0;
            var roomRack = false;
            var head = false;
            var lamp = false;
            var chair = CHAIR[MathHelpers.Clampi((int)desk.GetOrDefault("tier", 0), 0, 2)];
            var screen = 1.0;
            var cpu = 1.0;
            var pcId = "";
            var coffeeItems = new List<object>();
            var kioskPresent = false;
            var neighbors = new Dictionary<string, double>();
            var areaRm = area.StartsWith("room:") ? StudioLayout.RoomEnclosing(d, f) : null;
            var keys = new List<string>(d.GetDict("items").Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                var e = d.GetDict("items")[key];
                var kind = e.GetOrDefault("kind", "").ToString();
                if (e.GetOrDefault("desk", "").ToString() == id)
                {
                    var t = (int)e.GetOrDefault("tier", 0);
                    switch (kind)
                    {
                        case "monitor":
                            screen = MONITOR[MathHelpers.Clampi(t, 0, 2)];
                            break;
                        case "headset":
                            head = true;
                            break;
                        case "lamp":
                            lamp = true;
                            break;
                        case "pc":
                            cpu = CloudDatacenter.Rate("pc", t);
                            pcId = key;
                            break;
                    }
                }
                if (kind == "ops_kiosk")
                {
                    kioskPresent = true;
                }
                if (kind == "coffee" && e.GetBool("power", true) && !e.GetBool("fault", false))
                {
                    coffeeItems.Add(e);
                }
                if (key == id || !new List<string> { "plant", "decor_plant", "rack", "office_rack", "annex_rack", "annex_rack2", "desk" }.Contains(kind))
                {
                    continue;
                }
                if (Zone(d, e) != area)
                {
                    continue;
                }
                var g = StudioLayout.Footprint(e);
                var distance = center.DistanceTo(new Vector2(g.GetDict("position").GetX(), g.GetDict("position").GetY()) + new Vector2(g.GetDict("size").GetX(), g.GetDict("size").GetY()) * 0.5f);
                var near = MathHelpers.Maxf(0.0, 1.0 - distance / 6.0);
                if (kind == "plant" || kind == "decor_plant")
                {
                    plant = MathHelpers.Maxf(plant, near);
                }
                else if (kind == "desk")
                {
                    if (near > 0)
                    {
                        neighbors[key] = 0.20 * near;
                    }
                }
                else if (e.GetBool("power", true) && !e.GetBool("fault", false))
                {
                    var unisolatedRack = kind == "rack" && (area == "office" || areaRm.GetOrDefault("kind", "").ToString() != "server");
                    if (unisolatedRack)
                    {
                        roomRack = true;
                        fans += 0.35 + 0.45 / (1.0 + distance / 4.0);
                    }
                    else
                    {
                        sound += 0.72 * near;
                    }
                }
            }
            var coffee = false;
            var kioskAccess = false;
            if (kioskPresent || coffeeItems.Count > 0)
            {
                var start = StudioNavigation.SeatSpot(d, ENTRY, desk);
                if (start.IsFinite)
                {
                    if (kioskPresent)
                    {
                        kioskAccess = StudioNavigation.AccessibleKiosk(d, start);
                    }
                    foreach (var machine in coffeeItems)
                    {
                        if (StudioNavigation.InteractionSpot(d, start, machine).IsFinite)
                        {
                            coffee = true;
                            break;
                        }
                    }
                }
            }
            var baseDict = new Dictionary<string, object>
            {
                { "desk", StudioLayout.Rate("desk", (int)desk.GetOrDefault("tier", 0)) },
                { "chair", chair },
                { "screen", screen },
                { "cpu", cpu },
                { "pc_id", pcId },
                { "plant", plant },
                { "lamp", lamp },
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
            var shift = OfficeSchedule.ShiftTimes(day, index);
            if (isHybrid)
            {
                if (minute < 720.0 && HybridDesk.StationFor(d, who, day, 780.0) == "")
                {
                    shift.Departure = 712;
                }
                else if (minute >= 780.0)
                {
                    shift.Arrival = 780;
                }
            }
            return shift.ToDictionary();
        }

        public static Dictionary<string, object> Measure(Dictionary<string, object> s, string deskId, double minute = -1.0, string personality = "")
        {
            var d = s.GetDict("studio");
            if (deskId == "" || d.GetDict("items").GetDict(deskId).GetOrDefault("kind", "").ToString() != "desk")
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
            var b = Environment(d, deskId);
            var hosts = s.GetDict("hosts");
            var temp = 22.0;
            var openHw = _open.Count > 0 ? CloudDatacenter.OpenHardware(d, s) : CloudDatacenter.OpenHardware(d);
            if (b["zone"].ToString() == "office")
            {
                temp = CloudDatacenter.OfficeClimate(s, openHw);
            }
            else if (b["zone"].ToString() == "technical")
            {
                temp = CloudDatacenter.TechTemperature(s, CloudDatacenter.Row(s)) * 0.01;
            }
            else if (b["zone"].ToString() == "plant")
            {
                temp = (double)hosts.GetDict("plant").GetOrDefault("temp", 22.0);
            }
            else if (b["zone"].ToString().StartsWith("room:"))
            {
                var rid = b["zone"].ToString().Substring(5);
                var rm = StudioLayout.RoomEnclosing(d, StudioLayout.Footprint(d.GetDict("items")[deskId]));
                if (rm.GetOrDefault("kind", "").ToString() == "server" && (int)s["phase"] == 8 && (bool)s["product"])
                {
                    temp = CloudDatacenter.RoomTemperature(s, rid);
                }
                else if ((bool)b.GetOrDefault("room_rack", false) && openHw.Count > 0)
                {
                    temp = CloudDatacenter.OfficeClimate(s, openHw);
                }
                else
                {
                    temp = 22.0;
                }
            }
            else if (b["zone"].ToString() == "annex")
            {
                temp = (double)hosts.GetOrDefault("temp", s.GetDict("management").GetOrDefault("temp", 22.0));
            }
            if (minute < 0)
            {
                minute = (double)s.GetDict("office").GetOrDefault("minute", 540.0);
            }
            var noise = (double)b["noise"];
            var next = minute < 960.0 ? 960.0 : (minute < 1020.0 ? 1020.0 : 1080.0);
            if (b.GetDict("neighbors").Count > 0)
            {
                var roster = s.Employees();
                var rows = s.GetDict("office").GetDict("crew").GetList("workers");
                var day = (int)s.GetDict("office").GetOrDefault("day", s["day"]);
                if (d.GetDict("desk_slots").Count > 0)
                {
                    foreach (var boundary in new double[] { 720.0, 780.0, 1080.0 })
                    {
                        if (minute < boundary)
                        {
                            next = MathHelpers.Minf(next, boundary);
                            break;
                        }
                    }
                }
                foreach (var id in b.GetDict("neighbors").Keys)
                {
                    var occupant = HybridDesk.ActiveWorker(d, id, day, minute);
                    if (occupant == "")
                    {
                        continue;
                    }
                    for (var i = 0; i < roster.Count; i++)
                    {
                        var e = roster[i];
                        if (e.GetOrDefault("id", "").ToString() != occupant)
                        {
                            continue;
                        }
                        if (i < rows.Count && rows[i].GetOrDefault("duty", "auto").ToString() == "off")
                        {
                            break;
                        }
                        var shift = Attendance(d, occupant, day, i, minute, HybridDesk.HasSlots(d, id));
                        if (minute < shift["arrival"])
                        {
                            next = MathHelpers.Minf(next, (double)shift["arrival"]);
                        }
                        else if (minute < shift["departure"])
                        {
                            next = MathHelpers.Minf(next, (double)shift["departure"]);
                            if (minute < 720.0 || minute >= 780.0)
                            {
                                noise += (double)b.GetDict("neighbors")[id];
                            }
                            break;
                        }
                    }
                }
            }
            var ambient = MathHelpers.Minf(1.0, noise);
            noise = MathHelpers.Minf(1.0, noise + (double)b["fans"]);
            if (personality == "noise_sensitive")
            {
                noise += (noise - ambient) * ((double)Traits.GetDict("catalog").GetDict("noise_sensitive").GetOrDefault("fans", 1.0) - 1.0);
            }
            noise *= (double)b["isolation"];
            var cause = "";
            if ((b["zone"].ToString() == "office" || (bool)b.GetOrDefault("room_rack", false)) && openHw.Count > 0)
            {
                var hot = temp >= 27.0;
                var loud = noise >= 0.35 && (double)b["fans"] > 0;
                cause = loud ? (hot ? "both" : "noise") : (hot ? "heat" : "");
            }
            var shade = minute < 960.0 ? 0.0 : (b["lamp"] ? 0.09 : (minute >= 1020.0 ? 0.045 : 0.045));
            var livingLight = 1.0 + 0.065 * (double)b["plant"] - shade;
            var thermal = MathHelpers.Clampf((MathHelpers.Maxf(0.0, temp - 24.0) + MathHelpers.Maxf(0.0, 20.0 - temp)) / 18.0, 0.0, 1.0);
            var pcMult = EquipmentMaintenance.PcFactor(s, b["pc_id"].ToString());
            var cpuEff = (double)b["cpu"] * pcMult;
            var net = (double)b["desk"] * cpuEff * (double)b["screen"] * (1.0 - 0.12 * noise) * (1.0 - 0.18 * thermal) * livingLight;
            var need = (double)b["chair"] / (double)b["desk"] * (1.0 + 0.22 * noise + 0.32 * thermal) * (b["coffee"] ? 0.91 : 1.0) / livingLight;
            return new Dictionary<string, object>
            {
                { "desk_comfort", b["desk"] },
                { "chair_fatigue", b["chair"] },
                { "pc_speed", cpuEff },
                { "monitor_focus", b["screen"] },
                { "noise", noise },
                { "headset", (double)b["isolation"] < 1.0 },
                { "climate", temp },
                { "complaint", cause },
                { "coffee_access", b["coffee"] },
                { "ops_kiosk_access", b["ops_kiosk_access"] },
                { "plant_lighting", livingLight },
                { "net_speed", net },
                { "need_rate", need },
                { "next_change", next },
                { "meeting_access", b["meeting"] },
                { "meeting_speed", (bool)b["meeting"] ? MEETING_SPEED : 1.0 },
                { "meeting_morale", (bool)b["meeting"] ? MEETING_MORALE : 0.0 }
            };
        }

        public static Dictionary<string, object> Exposure(Dictionary<string, object> s)
        {
            SyncGeometry(s.GetDict("studio"));
            var openHw = _open.Count > 0 ? CloudDatacenter.OpenHardware(s.GetDict("studio"), s) : CloudDatacenter.OpenHardware(s.GetDict("studio"));
            var output = new Dictionary<string, object>
            {
                { "climate", CloudDatacenter.OfficeClimate(s, openHw) },
                { "affected", new Dictionary<string, object>() },
                { "open", openHw.Count > 0 }
            };
            if (!(bool)output["open"])
            {
                return output;
            }
            var day = (int)s.GetDict("office").GetOrDefault("day", s["day"]);
            var minute = (double)s.GetDict("office").GetOrDefault("minute", 540.0);
            var roster = s.Employees();
            var rows = s.GetDict("office").GetDict("crew").GetList("workers");
            for (var i = 0; i < roster.Count; i++)
            {
                var e = roster[i];
                if (e.Count == 0)
                {
                    continue;
                }
                var desk = HybridDesk.StationFor(s.GetDict("studio"), e.GetOrDefault("id", "").ToString(), day, minute);
                if (desk == "")
                {
                    continue;
                }
                if (i < rows.Count)
                {
                    var w = rows[i];
                    if (w.GetOrDefault("duty", "auto").ToString() == "off" || w.GetOrDefault("mode", "").ToString() != "work" || w.GetOrDefault("goal", "").ToString() != "desk")
                    {
                        continue;
                    }
                }
                var reading = Measure(s, desk, minute);
                if (reading["complaint"].ToString() != "")
                {
                    output.GetDict("affected")[e.GetOrDefault("id", "").ToString()] = new Dictionary<string, object>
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
