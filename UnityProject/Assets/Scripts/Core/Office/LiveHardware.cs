using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Office
{
    public class LiveHardware
    {
        public static readonly Dictionary<string, object> Hosts = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/host_catalog.json"));
        public static readonly Dictionary<string, object> Plant = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/physical_plant.json"));
        public static readonly Dictionary<string, object> Layout = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/studio_layout.json"));
        public static readonly Dictionary<string, object> Clock = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/office_clock.json"));
        public static readonly Dictionary<string, object> Management = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/management_shift.json"));
        public static readonly Dictionary<string, object> Maintenance = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/equipment_maintenance.json"));

        public static Dictionary<string, object> DeskModes(Dictionary<string, object> sc)
        {
            var active = new Dictionary<string, object>();
            var s = (Dictionary<string, object>)sc["sim"];
            var at = (double)s.GetDict("office").GetDouble("minute", 540.0);
            if ((int)s["phase"] == 7 || ((int)s["phase"] <= 8 && (at >= (double)Clock.GetDict("close_for")(s) || (at >= 720 && at < 780))))
            {
                return active;
            }
            var job = s.GetDict("office").GetString("job", "");
            var funded = (int)s["phase"] > 8 || job != "product" || (double)s["cash"] >= 180;
            if ((bool)sc["working"] && !(bool)sc["getting_up"] && sc.GetString("working_desk", "") != "")
            {
                var hasJob = new List<string> { "client", "custom", "product", "contract" }.Contains(job) || ((int)s["phase"] == 8 && (((job == "support" && (int)s["queue"] > 0) || (job == "feature" && (int)Management.GetDict("CFG").GetInt("feature_points", 0) < 6))));
                if ((int)s["phase"] > 8)
                {
                    hasJob = !((Dictionary<string, object>)s.GetDict("continued").GetDict("project", new Dictionary<string, object>())).Keys.Count.Equals(0);
                }
                var hasTime = (int)s["phase"] > 8 || (job == "support" || job == "feature" ? (int)s["time"] > 0 : 60.0 * (double)s["time"] + (double)s.GetDict("office").GetDouble("owner_credit", 0.0) > 0.0);
                if (funded && hasJob && hasTime && (bool)Clock.GetDict("founder_station_free")(s, sc.GetString("working_desk", ""), at))
                {
                    active[sc.GetString("working_desk", "")] = (int)s["phase"] == 8 && job == "support" ? "support" : "project";
                }
            }
            if (sc["crew"] == null || (int)s["phase"] > 8)
            {
                return active;
            }
            var crew = (Dictionary<string, object>)sc["crew"];
            for (var i = 0; i < System.Math.Min((int)crew.GetList("records").Count, (int)crew.GetList("station_ids").Count); i++)
            {
                var desk = crew.GetList("station_ids")[i].ToString();
                var w = (Dictionary<string, object>)crew.GetList("records")[i];
                if (desk == "" || w.GetString("mode", "") != "work" || w.GetString("goal", "") != "desk")
                {
                    continue;
                }
                var task = (string)crew.GetDict("projected_task")(s, i);
                if (task == "support" || (task == "project" && funded))
                {
                    active[desk] = task;
                }
            }
            return active;
        }

        public static bool FanAudible(Dictionary<string, object> d, Dictionary<string, object> e, Vector3 listener)
        {
            var er = (Dictionary<string, object>)Layout.GetDict("room_enclosing")(d, Layout.GetDict("footprint")(e));
            var lr = (Dictionary<string, object>)Layout.GetDict("room_at")(d, Layout.GetDict("cell")(listener));
            return er.GetString("id", "").Equals(lr.GetString("id", ""));
        }

        public static Dictionary<string, object> CloudRackReading(Dictionary<string, object> s, Dictionary<string, object> layout, string id, Dictionary<string, object> cloud = null)
        {
            var outDict = new Dictionary<string, object> { { "mode", "off" }, { "online", false }, { "host", "" }, { "load", 0.0 }, { "temperature", 0.0 }, { "cooling_fault", false } };
            var e = (Dictionary<string, object>)layout.GetDict("items").GetDict(id);
            if (!(bool)e.GetOrDefault("power", true))
            {
                return outDict;
            }
            if ((bool)e.GetOrDefault("fault", false) || EquipmentMaintenance.IsItemFaulted(s, id, e))
            {
                outDict["mode"] = "fault";
                return outDict;
            }
            var Cloud = JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/cloud_datacenter.json"));
            if (cloud == null || cloud.Count == 0)
            {
                cloud = (Dictionary<string, object>)Cloud.GetDict("snapshot")(s);
            }
            cloud = (Dictionary<string, object>)Cloud.GetDict("equipment_reading")(layout, cloud, e);
            if (int.Parse(cloud.GetString("nominal_capacity", "0")) == 0)
            {
                return outDict;
            }
            var occupancy = (double)(int.Parse(cloud.GetString("local_booking", "0")) + int.Parse(cloud.GetString("local_db", "0"))) / int.Parse(cloud.GetString("nominal_capacity", "0"));
            var zoneStr = cloud.GetString("zone", "");
            var tempVal = double.Parse(cloud.GetString("temperature", "0.0"));
            var acCount = int.Parse(cloud.GetString("ac", "0"));
            if (!((int)s["phase"] == 8 && (bool)s["product"]) && Cloud.GetDict("location")(layout, e).Equals("open"))
            {
                var openHw = (Dictionary<string, object>)Cloud.GetDict("open_hardware")(layout, s);
                if (openHw.Count > 0)
                {
                    tempVal = (double)Cloud.GetDict("office_climate")(s, openHw);
                    zoneStr = tempVal >= 38.0 ? "hot" : (tempVal >= 34.0 ? "warm" : "cool");
                    acCount = int.Parse(openHw.GetString("open_ac", "0"));
                }
            }
            var tone = zoneStr == "hot" ? "fault" : (zoneStr == "warm" ? "warning" : "normal");
            if (s.ContainsKey("modular_racks") && ((Dictionary<string, object>)s["modular_racks"]).Count > 0)
            {
                var mrTel = (Dictionary<string, object>)JsonHelper.ParseDict(System.IO.File.ReadAllText("Data/modular_racks.json")).GetDict("rack_telemetry")(s, id);
                if (mrTel.Count > 0)
                {
                    if (mrTel.GetString("mode", "").Equals("fault"))
                    {
                        tone = "fault";
                    }
                    else if (mrTel.GetString("mode", "").Equals("warning") && tone.Equals("normal"))
                    {
                        tone = "warning";
                    }
                    tempVal = System.Math.Max(tempVal, double.Parse(mrTel.GetString("max_temp", "0.0")));
                }
            }
            return new Dictionary<string, object> { { "mode", tone }, { "online", true }, { "host", "cloud" }, { "load", MathHelpers.Clamp(occupancy, 0.0, 1.0) }, { "temperature", tempVal }, { "cooling_fault", zoneStr == "hot" && acCount == 0 } };
        }

        public static Dictionary<string, object> RackReading(Dictionary<string, object> s, Dictionary<string, object> layout, string id, Dictionary<string, object> cloud = null)
        {
            var outDict = new Dictionary<string, object> { { "mode", "off" }, { "online", false }, { "host", "" }, { "load", 0.0 }, { "temperature", 0.0 }, { "cooling_fault", false } };
            var h = (Dictionary<string, object>)s["hosts"];
            var kind = layout.GetDict("items").GetDict(id).GetString("kind", "");
            if (!new List<string> { "rack", "annex_rack", "annex_rack2" }.Contains(kind))
            {
                return outDict;
            }
            var logical = "";
            if (kind == "rack" && (int)s["phase"] == 8 && (bool)s["product"])
            {
                return CloudRackReading(s, layout, id, cloud);
            }
            if (kind == "rack")
            {
                foreach (var key in new List<string> { "annex", "rack" })
                {
                    if (Plant.GetDict("bound")(h, key).Equals(id))
                    {
                        logical = key;
                        break;
                    }
                }
            }
            else
            {
                logical = kind == "annex_rack2" ? "rack" : "annex";
                if (Plant.GetDict("bound")(h, logical) != "-")
                {
                    return outDict;
                }
                if (logical == "annex" && (int)Hosts.Zone(h, logical).GetDouble("room", 0) != 2)
                {
                    return outDict;
                }
            }
            if (logical == "")
            {
                if (kind == "rack" && ((bool)layout.GetOrDefault("empty_lot", false) || ((int)s["phase"] < 8 && !h.ContainsKey("assign"))))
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
                if (logical == "rack" && !(bool)h.GetOrDefault("rack", false))
                {
                    return outDict;
                }
                var zone = Hosts.Zone(h, logical);
                temp = zone.GetDouble("temp", 22.0);
                var usage = Hosts.Usage(h, logical, (int)h.GetOrDefault("hour", 0));
                var cap = (List<object>)Hosts.HOSTS[logical];
                for (var i = 0; i < 3; i++)
                {
                    ratio = System.Math.Max(ratio, (double)usage[i] / (double)cap[i]);
                }
                fault = h.GetString("fault", "").Equals(logical) || EquipmentMaintenance.IsItemFaulted(s, id, layout.GetDict("items").GetDict(id));
                if (kind == "rack")
                {
                    var room = (Dictionary<string, object>)Layout.GetDict("server_room_enclosing")(layout, Layout.GetDict("footprint")(layout.GetDict("items").GetDict(id)));
                    foreach (var entry in layout.GetDict("items").Values)
                    {
                        if (entry.GetString("kind", "").Equals("ac") && (bool)entry.GetOrDefault("fault", false) && room.GetDict("has_area")() && room.GetDict("encloses")(Layout.GetDict("footprint")(entry)))
                        {
                            coolingFault = true;
                            break;
                        }
                    }
                }
                else
                {
                    coolingFault = (bool)h.GetOrDefault("base_fault", false);
                }
                noCooling = Hosts.HostCooling(h, logical) <= 0.0;
            }
            else if (kind == "annex_rack" && ((Dictionary<string, object>)s["management"]).Count > 0)
            {
                var m = (Dictionary<string, object>)s["management"];
                temp = m.GetDouble("temp", 22.0);
                var slots = int.Parse(Management.GetDict("CFG").GetDict("equipment").GetDict(Management.GetDict("CFG").GetString("server", "")).GetString("slots", "0"));
                ratio = (double)(m.GetString("client", "").Equals("") ? 0 : 1) / (double)System.Math.Max(1, slots);
                coolingFault = m.GetString("mode", "").Equals("fault");
                noCooling = m.GetString("mode", "").Equals("fault") || m.GetString("mode", "").Equals("off");
            }
            else
            {
                return outDict;
            }
            var mode = "normal";
            if (fault || temp >= 33.0 || (coolingFault && noCooling))
            {
                mode = "fault";
            }
            else if (temp >= 28.0 || ratio >= 0.8 || coolingFault)
            {
                mode = "warning";
            }
            return new Dictionary<string, object> { { "mode", mode }, { "online", !fault }, { "host", logical }, { "load", MathHelpers.Clamp(ratio, 0.0, 1.0) }, { "temperature", temp }, { "cooling_fault", coolingFault } };
        }
    }
}
