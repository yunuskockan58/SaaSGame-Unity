using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using CloudDatacenter = SaaSGame.Core.Sim.CloudDatacenter;

namespace SaaSGame.Core.Office
{
    public class LiveHardware
    {
        // Hooks populated once sim/ (Issue #4-#8) is migrated.
        public static Func<Dictionary<string, object>, double> ClockCloseFor = _ => 1080.0;
        public static Func<Dictionary<string, object>, string, double, bool> ClockFounderStationFree = (_, _, _) => true;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> OperationsSite = _ => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, string, Dictionary<string, object>> RackTelemetry = (_, _) => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, int, string> CrewProjectedTask = (_, _) => "";
        public static Func<Dictionary<string, object>, int> FeaturePoints = _ => 0;

        public static Dictionary<string, object> DeskModes(Dictionary<string, object> sc)
        {
            var active = new Dictionary<string, object>();
            var s = sc.GetDict("sim");
            var at = s.GetDict("office").GetDouble("minute", 540.0);
            var phase = s.GetInt("phase", 0);
            if (phase == 7 || (phase <= 8 && (at >= ClockCloseFor(s) || (at >= 720 && at < 780))))
            {
                return active;
            }
            var job = s.GetDict("office").GetString("job", "");
            var funded = phase > 8 || job != "product" || s.GetDouble("cash", 0.0) >= 180.0;
            var workingDesk = sc.GetString("working_desk", "");
            if (sc.GetBool("working", false) && !sc.GetBool("getting_up", false) && workingDesk != "")
            {
                var hasJob = job == "client" || job == "custom" || job == "product" || job == "contract"
                    || (phase == 8 && ((job == "support" && s.GetInt("queue", 0) > 0) || (job == "feature" && FeaturePoints(s) < 6)));
                if (phase > 8)
                {
                    hasJob = s.GetDict("continued").GetDict("project").Count > 0;
                }
                var hasTime = phase > 8 || (job == "support" || job == "feature"
                    ? s.GetInt("time", 0) > 0
                    : 60.0 * s.GetDouble("time", 0.0) + s.GetDict("office").GetDouble("owner_credit", 0.0) > 0.0);
                if (funded && hasJob && hasTime && ClockFounderStationFree(s, workingDesk, at))
                {
                    active[workingDesk] = (phase == 8 && job == "support") ? "support" : "project";
                }
            }
            if (!sc.TryGetValue("crew", out var crewObj) || crewObj is not Dictionary<string, object> crew || phase > 8)
            {
                return active;
            }
            var records = crew.GetList("records");
            var stationIds = crew.GetList("station_ids");
            var count = Math.Min(records.Count, stationIds.Count);
            for (var i = 0; i < count; i++)
            {
                var desk = stationIds[i]?.ToString() ?? "";
                var w = records[i] as Dictionary<string, object>;
                if (desk == "" || w.GetString("mode", "") != "work" || w.GetString("goal", "") != "desk")
                {
                    continue;
                }
                var task = CrewProjectedTask(s, i);
                if (task == "support" || (task == "project" && funded))
                {
                    active[desk] = task;
                }
            }
            return active;
        }

        public static bool FanAudible(Dictionary<string, object> d, Dictionary<string, object> e, Vector3 listener)
        {
            var er = StudioLayout.RoomEnclosing(d, StudioLayout.Footprint(e));
            var lr = StudioLayout.RoomAt(d, StudioLayout.Cell(listener));
            return er.GetString("id", "") == lr.GetString("id", "");
        }

        public static Dictionary<string, object> CloudRackReading(Dictionary<string, object> s, Dictionary<string, object> layout, string id, Dictionary<string, object> cloud = null)
        {
            var outDict = new Dictionary<string, object>
            {
                { "mode", "off" }, { "online", false }, { "host", "" },
                { "load", 0.0 }, { "temperature", 0.0 }, { "cooling_fault", false }
            };
            var e = layout.GetDict("items").GetDict(id);
            if (!e.GetBool("power", true)) return outDict;
            if (e.GetBool("fault", false) || EquipmentMaintenance.IsItemFaulted(s, id, e))
            {
                outDict["mode"] = "fault";
                return outDict;
            }
            if (Sim.ModularRacks.FilledU(s, id) == 0) return outDict;
            if (cloud == null || cloud.Count == 0) cloud = CloudDatacenter.Snapshot(s);
            cloud = CloudDatacenter.EquipmentReading(layout, cloud, e);
            var cap = cloud.GetInt("nominal_capacity", 0);
            if (cap == 0) return outDict;
            var occupancy = (double)(cloud.GetInt("local_booking", 0) + cloud.GetInt("local_db", 0)) / cap;
            var zoneStr = cloud.GetString("zone", "");
            var tempVal = cloud.GetDouble("temperature", 0.0);
            var acCount = cloud.GetInt("ac", 0);
            if (!(s.GetInt("phase", 0) == 8 && s.GetBool("product", false)) && CloudDatacenter.Location(layout, e) == "open")
            {
                var openHw = CloudDatacenter.OpenHardware(layout, s);
                if (openHw.Count > 0)
                {
                    tempVal = CloudDatacenter.OfficeClimate(s, openHw);
                    zoneStr = tempVal >= 38.0 ? "hot" : (tempVal >= 34.0 ? "warm" : "cool");
                    acCount = openHw.GetInt("open_ac", 0);
                }
            }
            var tone = zoneStr == "hot" ? "fault" : (zoneStr == "warm" ? "warning" : "normal");
            var mr = s.GetDict("modular_racks");
            if (mr.Count > 0)
            {
                var mrTel = RackTelemetry(s, id);
                if (mrTel.Count > 0)
                {
                    var mrMode = mrTel.GetString("mode", "");
                    if (mrMode == "fault") tone = "fault";
                    else if (mrMode == "warning" && tone == "normal") tone = "warning";
                    tempVal = Math.Max(tempVal, mrTel.GetDouble("max_temp", 0.0));
                }
            }
            return new Dictionary<string, object>
            {
                { "mode", tone }, { "online", true }, { "host", "cloud" },
                { "load", MathHelpers.Clamp(occupancy, 0.0, 1.0) },
                { "temperature", tempVal }, { "cooling_fault", zoneStr == "hot" && acCount == 0 }
            };
        }

        public static Dictionary<string, object> RackReading(Dictionary<string, object> s, Dictionary<string, object> layout, string id, Dictionary<string, object> cloud = null)
        {
            var outDict = new Dictionary<string, object>
            {
                { "mode", "off" }, { "online", false }, { "host", "" },
                { "load", 0.0 }, { "temperature", 0.0 }, { "cooling_fault", false }
            };
            var h = s.GetDict("hosts");
            var kind = layout.GetDict("items").GetDict(id).GetString("kind", "");
            if (kind != "rack" && kind != "annex_rack" && kind != "annex_rack2") return outDict;
            var logical = "";
            if (kind == "rack" && s.GetInt("phase", 0) == 8 && s.GetBool("product", false))
            {
                return CloudRackReading(s, layout, id, cloud);
            }
            if (kind == "rack")
            {
                foreach (var key in new[] { "annex", "rack" })
                {
                    if (PhysicalPlant.Bound(h, key) == id)
                    {
                        logical = key;
                        break;
                    }
                }
            }
            else
            {
                logical = kind == "annex_rack2" ? "rack" : "annex";
                if (PhysicalPlant.Bound(h, logical) != "-") return outDict;
                if (logical == "annex" && OperationsSite(s).GetInt("room", 0) != 2) return outDict;
            }
            if (logical == "")
            {
                if (kind == "rack" && (layout.GetBool("empty_lot", false) || (s.GetInt("phase", 0) < 8 && !h.ContainsKey("assign"))))
                {
                    return CloudRackReading(s, layout, id, cloud);
                }
                return outDict;
            }
            var temp = 0.0;
            var ratio = 0.0;
            var fault = false;
            var coolingFault = false;
            var noCooling = false;
            if (h.Count > 0 && h.ContainsKey("assign"))
            {
                if (logical == "rack" && !h.GetBool("rack", false)) return outDict;
                var zone = HostRoom.Zone(h, logical);
                temp = zone.GetDouble("temp", 22.0);
                var usage = HostRoom.Usage(h, logical, h.GetInt("hour", 0));
                var cap = HostRoom.HOSTS.TryGetValue(logical, out var capObj) ? capObj as List<object> : null;
                if (cap != null)
                {
                    for (var i = 0; i < Math.Min(3, Math.Min(usage.Count, cap.Count)); i++)
                    {
                        ratio = Math.Max(ratio, Convert.ToDouble(usage[i]) / Math.Max(1.0, Convert.ToDouble(cap[i])));
                    }
                }
                var items = layout.GetDict("items");
                var item = items.GetDict(id);
                fault = h.GetString("fault", "") == logical || EquipmentMaintenance.IsItemFaulted(s, id, item);
                if (kind == "rack")
                {
                    var room = StudioLayout.ServerRoomEnclosing(layout, StudioLayout.Footprint(item));
                    foreach (var rawEntry in items.Values)
                    {
                        if (rawEntry is Dictionary<string, object> entry && entry.GetString("kind", "") == "ac" && entry.GetBool("fault", false) && room.HasArea() && room.Encloses(StudioLayout.Footprint(entry)))
                        {
                            coolingFault = true;
                            break;
                        }
                    }
                }
                else
                {
                    coolingFault = h.GetBool("base_fault", false);
                }
                noCooling = HostRoom.HostCooling(h, logical) <= 0.0;
            }
            else if (kind == "annex_rack" && s.GetDict("management").Count > 0)
            {
                var m = s.GetDict("management");
                temp = m.GetDouble("temp", 22.0);
                var slots = Math.Max(1, m.GetInt("slots", 1));
                ratio = (m.GetString("client", "") != "" ? 1.0 : 0.0) / slots;
                var mMode = m.GetString("mode", "");
                coolingFault = mMode == "fault";
                noCooling = mMode == "fault" || mMode == "off";
            }
            else
            {
                return outDict;
            }
            var mode = "normal";
            if (fault || temp >= 33.0 || (coolingFault && noCooling)) mode = "fault";
            else if (temp >= 28.0 || ratio >= 0.8 || coolingFault) mode = "warning";
            return new Dictionary<string, object>
            {
                { "mode", mode }, { "online", !fault }, { "host", logical },
                { "load", MathHelpers.Clamp(ratio, 0.0, 1.0) },
                { "temperature", temp }, { "cooling_fault", coolingFault }
            };
        }
    }
}
