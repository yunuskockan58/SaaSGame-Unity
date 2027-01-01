using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CloudDatacenter
    {
        public const string Source = "Data/datacenter_catalog.json";

        // Hooks wired to Issue #6-#8 modules / Kapı 2
        public static Func<object, bool> ModularRacksValidCatalog = _ => true;
        public static Func<Dictionary<string, object>, string, Dictionary<string, object>> ModularRacksGenMults = (_, _) =>
            new Dictionary<string, object> { { "heat_mult", 1.0 }, { "power_mult", 1.0 }, { "has_legacy", true } };
        public static Func<Dictionary<string, object>, int, string> TechHardwareGenForRack = (_, _) => "gen1";
        public static Func<string, double> TechHeatMultForGen = _ => 1.0;
        public static Func<string, double> TechPowerMultForGen = _ => 1.0;
        public static Func<Dictionary<string, object>, int> ProductPortfolioLoadUnits = _ => 0;
        public static Func<Dictionary<string, object>, double> ProductPortfolioHeatUnits = _ => 0.0;
        public static Func<Dictionary<string, object>, int> VpsLoadUnits = _ => 0;
        public static Func<Dictionary<string, object>, double> VpsHeatUnits = _ => 0.0;
        public static Func<Dictionary<string, object>, double> CrisisHeatwaveAmbientOffset = _ => 0.0;
        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _data = new Dictionary<string, object>();
        private static string _accessKey = "";
        private static Dictionary<string, bool> _acAccess = new Dictionary<string, bool>();

        private static bool Whole(object v, long lo, long hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || (raw.Count != 6 && raw.Count != 7)
                || raw.GetInt("schema", 0) != 1 || raw.GetInt("local_license_discount", 0) != 15) return false;
            if (raw.Count == 7 && (!raw.ContainsKey("modular") || !ModularRacksValidCatalog(raw["modular"]))) return false;
            if (raw.GetOrDefault("racks") is not List<object> racks || racks.Count != 2
                || raw.GetOrDefault("coolers") is not List<object> coolers || coolers.Count != 2) return false;
            for (int i = 0; i < 2; i++)
            {
                if (racks[i] is not Dictionary<string, object> r || r.Count != 4
                    || r.GetString("mesh") != EquipmentCatalog.RACK[i].GetString("id")
                    || r.GetInt("slots", -1) != (i == 0 ? 3 : 6)
                    || r.GetInt("daily_power", -1) != EquipmentCatalog.RACK[i].GetInt("daily", -2)
                    || !MathHelpers.IsEqualApprox(r.GetDouble("idle_heat", -1), i == 0 ? 0.80 : 1.10)) return false;
                if (coolers[i] is not Dictionary<string, object> c || c.Count != 3
                    || c.GetString("mesh") != EquipmentCatalog.COOLER[i].GetString("id")
                    || c.GetInt("daily_power", -1) != EquipmentCatalog.COOLER[i].GetInt("daily", -2)
                    || !MathHelpers.IsEqualApprox(c.GetDouble("wall_units", -1), i == 0 ? 1.0 : 1.75)) return false;
            }
            var burst = raw.GetDict("burst");
            if (burst.Count != 4 || burst.GetInt("cost") != 45 || burst.GetInt("slots") != 3
                || burst.GetInt("start") != 540 || burst.GetInt("end") != 570) return false;
            var therm = raw.GetDict("thermal");
            if (therm.Count != 7 || !MathHelpers.IsEqualApprox(therm.GetDouble("ambient"), 22.0)
                || !MathHelpers.IsEqualApprox(therm.GetDouble("warm"), 34.0)
                || !MathHelpers.IsEqualApprox(therm.GetDouble("hot"), 38.0)
                || !MathHelpers.IsEqualApprox(therm.GetDouble("booking_heat"), 0.48)
                || !MathHelpers.IsEqualApprox(therm.GetDouble("db_heat"), 0.72)
                || therm.GetInt("queue") != 3 || therm.GetInt("systems_queue") != 2) return false;
            return true;
        }

        private static Dictionary<string, object> Config()
        {
            if (_data.Count == 0)
            {
                var v = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(v)) throw new InvalidOperationException("Invalid Data/datacenter_catalog.json");
                _data = v;
            }
            return _data;
        }

        public static Dictionary<string, object> Catalog() => Config().Duplicate(true);

        public static bool Available(Dictionary<string, object> s)
            => s.GetInt("phase", 0) == 8 && s.GetBool("product", false)
                && !s.GetDict("office").ContainsKey("night")
                && s.GetDict("subscribers").GetInt("closed_day", 0) < s.GetInt("day", 1);

        private static Dictionary<string, object> Book(Dictionary<string, object> s) => s.GetDict("subscribers").GetDict("datacenter");
        public static Dictionary<string, object> Row(Dictionary<string, object> s) => Book(s).GetDict("days").GetDict(s.GetInt("day", 1).ToString());

        private static Dictionary<string, object> Edit(Dictionary<string, object> s)
        {
            var subs = s.GetDict("subscribers");
            if (!s.ContainsKey("subscribers")) s["subscribers"] = subs;
            var dc = subs.GetDict("datacenter");
            if (dc.Count == 0)
            {
                dc = new Dictionary<string, object>
                {
                    { "schema", 1 }, { "days", new Dictionary<string, object>() },
                    { "admissions", new Dictionary<string, object>() }, { "due", 0 }
                };
                subs["datacenter"] = dc;
            }
            var days = dc.GetDict("days");
            var dayNum = s.GetInt("day", 1);
            var id = dayNum.ToString();
            if (!days.ContainsKey(id))
            {
                var prev = days.GetDict((dayNum - 1).ToString());
                var row = new Dictionary<string, object>
                {
                    { "burst", false }, { "burst_minute", 0 }, { "civil", s.GetDict("office").GetInt("day", 0) },
                    { "minute", 540 }, { "temp", prev.GetInt("temp", 2200) },
                    { "equipment", new Dictionary<string, object>() }, { "prepared", false }, { "paid", false },
                    { "bill", 0 }, { "payment", 0 }, { "tickets", 0 }, { "thermal", false },
                    { "shortage", 0 }, { "close_rev", 0 }, { "local_dbs", new List<object>() }
                };
                if (prev.ContainsKey("tech_temp")) row["tech_temp"] = prev["tech_temp"];
                if (prev.ContainsKey("room_temps")) row["room_temps"] = prev.GetDict("room_temps").Duplicate(false);
                days[id] = row;
            }
            return days.GetDict(id);
        }

        public static int BurstCost(Dictionary<string, object> s)
        {
            var baseCost = Config().GetDict("burst").GetInt("cost", 45);
            var mult = MacroEconomy.EnergyMultiplier(s);
            return MathHelpers.IsEqualApprox(mult, 1.0) ? baseCost : Math.Max(1, (int)Math.Round(baseCost * mult));
        }

        private static double Minute(Dictionary<string, object> s)
            => s.GetDict("office").GetDouble("minute", s.GetInt("time", 0) == 8 ? 540.0 : 600.0);

        private static string BurstReason(Dictionary<string, object> s, bool automatic = false)
        {
            if (!Available(s)) return "unavailable";
            if (Row(s).GetBool("burst", false)) return "used";
            var p = Config().GetDict("burst");
            var end = automatic ? 1200.0 : p.GetDouble("end", 570.0);
            var m = Minute(s);
            if (m < p.GetDouble("start", 540.0) || m > end + 0.000001) return "time";
            if (s.GetInt("cash", 0) < BurstCost(s)) return "cash";
            return "";
        }

        public static bool Rent(Dictionary<string, object> s, bool automatic = false)
        {
            if (automatic && !s.GetDict("ceo_policies").GetBool("auto_burst", false)) return false;
            if (BurstReason(s, automatic) != "") return false;
            var r = Edit(s);
            r["burst"] = true;
            r["burst_minute"] = MathHelpers.Clampi((int)Math.Round(Minute(s)), 540, automatic ? 1200 : 570);
            if (automatic) r["automatic"] = true;
            var fee = BurstCost(s);
            s["cash"] = s.GetInt("cash", 0) - fee;
            SimRecordCash(s, "cloud_burst", fee);
            return true;
        }

        public static bool RentAutomatic(Dictionary<string, object> s) => Rent(s, true);

        private static string ServerRoomId(Dictionary<string, object> d, Dictionary<string, object> e)
        {
            var f = StudioLayout.Footprint(e);
            foreach (var rm in StudioLayout.ServerRooms(d))
                if (StudioLayout.Rect(rm.GetList("rect")).Encloses(f)) return rm.GetString("id", "");
            return "";
        }

        public static string Location(Dictionary<string, object> d, Dictionary<string, object> e)
            => ServerRoomId(d, e) != "" ? "isolated" : "open";

        private static Dictionary<string, bool> Access(Dictionary<string, object> d, List<string> acIds)
        {
            if (acIds.Count == 0) return new Dictionary<string, bool>();
            var items = d.GetDict("items");
            var key = JsonHelper.Stringify(new List<object>
            {
                d.GetList("room"), d.GetDict("rooms"), d.GetInt("scope", 0),
                d.GetBool("annex_floor", false), d.GetBool("open_floor", false), items
            });
            if (key != _accessKey)
            {
                _accessKey = key;
                _acAccess = new Dictionary<string, bool>();
                var start = new Vector3(0, 0, 2.64f);
                var grid = StudioNavigation.MakeGrid(d, start);
                foreach (var id in acIds)
                    _acAccess[id] = StudioNavigation.ServiceSpot(d, start, items.GetDict(id), false, grid).IsFinite();
            }
            return _acAccess;
        }

        private static int RackPutRev(Dictionary<string, object> d, string rackId)
        {
            if (!rackId.StartsWith("i") || !int.TryParse(rackId.Substring(1), out var serialNum) || serialNum <= 0) return 0;
            var log = d.GetList("log");
            var nextId = 1;
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i] is Dictionary<string, object> a && a.GetString("op") == "put")
                {
                    if (nextId == serialNum) return i;
                    nextId++;
                }
            }
            return 0;
        }

        private static Dictionary<string, object> RackTechMults(Dictionary<string, object> d, Dictionary<string, object> sim, string rackId)
        {
            if (sim != null && sim.GetDict("modular_racks").GetDict("racks").ContainsKey(rackId))
                return ModularRacksGenMults(sim, rackId);
            if (sim != null && sim.GetDict("tech_evolution").Count > 0)
            {
                var rgen = TechHardwareGenForRack(sim.GetDict("tech_evolution"), RackPutRev(d, rackId));
                return new Dictionary<string, object>
                {
                    { "heat_mult", TechHeatMultForGen(rgen) },
                    { "power_mult", TechPowerMultForGen(rgen) },
                    { "has_legacy", rgen == "gen1" }
                };
            }
            return new Dictionary<string, object> { { "heat_mult", 1.0 }, { "power_mult", 1.0 }, { "has_legacy", true } };
        }

        /// <summary>The most customers a cabinet of this size can carry, however many servers are in it.</summary>
        public static int CabinetLimit(int tier)
            => ((Dictionary<string, object>)Config().GetList("racks")[MathHelpers.Clampi(tier, 0, 1)]).GetInt("slots", 0);

        /// <summary>Customers this cabinet carries now: its servers, held back by its size and its wear.</summary>
        public static int CabinetCustomers(Dictionary<string, object> sim, string id, int tier)
        {
            var limit = EquipmentMaintenance.RackSlots(sim, id, CabinetLimit(tier));
            return sim == null ? limit : Math.Min(limit, ModularRacks.ServerSlots(sim, id));
        }

        /// <summary>
        /// With a game state, a cabinet carries only what its servers can. Without one (the save check replays
        /// the floor plan alone) it counts as full, which is the upper limit for anything recorded earlier.
        /// </summary>
        private static Dictionary<string, object> Hardware(Dictionary<string, object> d, bool checkAccess = true, Dictionary<string, object> sim = null)
        {
            var rooms = new Dictionary<string, object>();
            foreach (var rm in StudioLayout.ServerRooms(d))
            {
                var rr = StudioLayout.Rect(rm.GetList("rect"));
                var rid = rm.GetString("id", "");
                rooms[rid] = new Dictionary<string, object>
                {
                    { "id", rid }, { "area", rr.Area }, { "slots", 0 }, { "racks", 0 },
                    { "idle", 0.0 }, { "units", 0.0 }, { "ac", 0 }, { "other", 0 }
                };
            }
            var gear = new Dictionary<string, object>();
            var h = new Dictionary<string, object>
            {
                { "compact", 0 }, { "industrial", 0 }, { "wall", 0 }, { "floor", 0 }, { "ac", 0 },
                { "racks", 0 }, { "nominal", 0 }, { "power", 0 }, { "idle", 0.0 }, { "other", 0 },
                { "area", StudioLayout.Rect(d.GetList("room")).Area }, { "gear", gear },
                { "isolated_racks", 0 }, { "open_racks", 0 }, { "isolated_ac", 0 }, { "open_ac", 0 },
                { "tech", new Dictionary<string, object> { { "slots", 0 }, { "idle", 0.0 }, { "units", 0.0 }, { "ac", 0 }, { "other", 0 } } },
                { "open_slots", 0 }, { "open_idle", 0.0 }, { "open_cooling", 0.0 }, { "rooms", rooms }
            };
            var candidates = new List<string>();
            var cfg = Config();
            var racksCfg = cfg.GetList("racks");
            var coolersCfg = cfg.GetList("coolers");
            var items = d.GetDict("items");
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> e) continue;
                var kind = e.GetString("kind");
                if (kind != "rack" && kind != "ac" && kind != "pc" && kind != "coffee") continue;
                if (kind == "pc" || kind == "coffee")
                {
                    var sr = ServerRoomId(d, e);
                    if (sr != "")
                    {
                        var add = kind == "pc" ? 4 : 1;
                        var rmDict = rooms.GetDict(sr);
                        rmDict["other"] = rmDict.GetInt("other", 0) + add;
                        if (sr == "legacy") h["other"] = h.GetInt("other", 0) + add;
                    }
                    continue;
                }
                var bucket = Location(d, e) + (kind == "rack" ? "_racks" : "_ac");
                h[bucket] = h.GetInt(bucket, 0) + 1;
                var tier = MathHelpers.Clampi(e.GetInt("tier", 0), 0, 1);
                if (kind == "ac") { candidates.Add(kv.Key); continue; }
                if (!e.GetBool("power", true) || EquipmentMaintenance.IsItemFaulted(sim, kv.Key, e)) continue;
                var rSpec = (Dictionary<string, object>)racksCfg[tier];
                var slotCount = CabinetCustomers(sim, kv.Key, tier);
                if (slotCount <= 0) continue;
                var rmMult = RackTechMults(d, sim, kv.Key);
                var rackIdle = rSpec.GetDouble("idle_heat", 0.8) * rmMult.GetDouble("heat_mult", 1.0);
                var rackPower = Math.Max(1, (int)Math.Round(rSpec.GetDouble("daily_power", 3.0) * rmMult.GetDouble("power_mult", 1.0)));
                var typeKey = tier == 0 ? "compact" : "industrial";
                h[typeKey] = h.GetInt(typeKey, 0) + 1;
                h["racks"] = h.GetInt("racks", 0) + 1;
                h["nominal"] = h.GetInt("nominal", 0) + slotCount;
                h["idle"] = h.GetDouble("idle", 0.0) + rackIdle;
                var srRack = ServerRoomId(d, e);
                if (srRack != "")
                {
                    var rmDict = rooms.GetDict(srRack);
                    rmDict["slots"] = rmDict.GetInt("slots", 0) + slotCount;
                    rmDict["racks"] = rmDict.GetInt("racks", 0) + 1;
                    rmDict["idle"] = rmDict.GetDouble("idle", 0.0) + rackIdle;
                }
                if (bucket == "open_racks")
                {
                    h["open_slots"] = h.GetInt("open_slots", 0) + slotCount;
                    h["open_idle"] = h.GetDouble("open_idle", 0.0) + rackIdle;
                }
                gear[kv.Key] = rackPower;
            }
            var racksCount = h.GetInt("racks", 0);
            var access = (checkAccess && racksCount > 0) ? Access(d, candidates) : new Dictionary<string, bool>();
            foreach (var id in candidates)
            {
                var e = items.GetDict(id);
                if (!e.GetBool("power", true) || EquipmentMaintenance.IsItemFaulted(sim, id, e)
                    || (checkAccess && racksCount > 0 && (!access.TryGetValue(id, out var ok) || !ok))) continue;
                var tier = MathHelpers.Clampi(e.GetInt("tier", 0), 0, 1);
                var cSpec = (Dictionary<string, object>)coolersCfg[tier];
                var unitsEff = EquipmentMaintenance.AcUnits(sim, id, cSpec.GetDouble("wall_units", 1.0));
                var typeKey = tier == 0 ? "wall" : "floor";
                h[typeKey] = h.GetInt(typeKey, 0) + 1;
                h["ac"] = h.GetInt("ac", 0) + 1;
                var srAc = ServerRoomId(d, e);
                if (srAc != "")
                {
                    var rmDict = rooms.GetDict(srAc);
                    rmDict["units"] = rmDict.GetDouble("units", 0.0) + unitsEff;
                    rmDict["ac"] = rmDict.GetInt("ac", 0) + 1;
                }
                else if (Location(d, e) == "open")
                {
                    h["open_cooling"] = h.GetDouble("open_cooling", 0.0) + unitsEff;
                }
                if (racksCount > 0) gear[id] = cSpec.GetInt("daily_power", 4);
            }
            var power = 0;
            foreach (var v in gear.Values) power += Convert.ToInt32(v);
            var teH = 1.0;
            if (racksCount > 0)
            {
                var baseIdle = 0.0;
                foreach (var id in gear.Keys)
                {
                    var e = items.GetDict(id);
                    if (e.GetString("kind") == "rack")
                        baseIdle += ((Dictionary<string, object>)racksCfg[MathHelpers.Clampi(e.GetInt("tier", 0), 0, 1)]).GetDouble("idle_heat", 0.8);
                }
                if (baseIdle > 0.0) teH = h.GetDouble("idle", 0.0) / baseIdle;
            }
            h["heat_mult"] = teH;
            var macroE = sim != null ? MacroEconomy.EnergyMultiplier(sim) : 1.0;
            if (!MathHelpers.IsEqualApprox(macroE, 1.0) && power > 0) power = Math.Max(1, (int)Math.Round(power * macroE));
            h["power"] = power;
            return h;
        }

        public static bool SystemsActive(Dictionary<string, object> s)
        {
            var day = s.GetDict("office").GetInt("day", s.GetInt("day", 1));
            if (CalendarLedger.IsWeekend(day) && !CalendarLedger.Approved(s, day, "weekend")) return false;
            var studio = s.GetDict("studio");
            foreach (var e in SimEmployees(s))
            {
                if (e.GetString("role") != "systems") continue;
                var eid = e.GetString("id");
                if (!HybridDesk.ScheduledPerson(studio, eid)
                    || HybridDesk.StationFor(studio, eid, day, 600.0) != ""
                    || HybridDesk.StationFor(studio, eid, day, 900.0) != "") return true;
            }
            return false;
        }

        private static int ProductLoad(Dictionary<string, object> s)
            => s.GetDict("subscribers").ContainsKey("product_portfolio") ? ProductPortfolioLoadUnits(s) : 0;

        private static int VpsLoad(Dictionary<string, object> s)
            => s.GetDict("vps_hosting").Count > 0 ? VpsLoadUnits(s) : 0;

        private static Dictionary<string, object> Loads(Dictionary<string, object> s, Dictionary<string, object> h, Dictionary<string, object> r)
        {
            var subs = s.GetDict("subscribers");
            var bookings = subs.GetList("active").Count;
            var db = subs.GetDict("managed").GetList("customers").Count;
            var burst = r.GetBool("burst", false) ? Config().GetDict("burst").GetInt("slots", 3) : 0;
            var nominal = h.GetInt("nominal", 0);
            var localDb = Math.Min(nominal, Math.Max(0, db - burst));
            var products = ProductLoad(s);
            var overflowLeft = Math.Max(0, burst - db);
            var productLocal = Math.Min(nominal - localDb, Math.Max(0, products - overflowLeft));
            var localBooking = Math.Min(nominal - localDb - productLocal, Math.Max(0, bookings - Math.Max(0, overflowLeft - products)));
            var productHeat = productLocal > 0 && products > 0 ? ProductPortfolioHeatUnits(s) * productLocal / products : 0.0;
            var vps = VpsLoad(s);
            var localVps = Math.Min(Math.Max(0, nominal - localDb - productLocal - localBooking), vps);
            var vpsHeat = localVps > 0 && vps > 0 ? VpsHeatUnits(s) * localVps / vps : 0.0;
            return new Dictionary<string, object>
            {
                { "booking_load", bookings }, { "db_load", db }, { "local_db", localDb },
                { "local_booking", localBooking }, { "burst", burst }, { "portfolio_load", products },
                { "local_portfolio", productLocal }, { "portfolio_heat", productHeat },
                { "vps_load", vps }, { "local_vps", localVps }, { "vps_heat", vpsHeat }
            };
        }

        public static Dictionary<string, object> OpenHardware(Dictionary<string, object> d, Dictionary<string, object> sim = null)
        {
            foreach (var kv in d.GetDict("items"))
            {
                if (kv.Value is not Dictionary<string, object> e) continue;
                if (e.GetString("kind") == "rack" && e.GetBool("power", true)
                    && !EquipmentMaintenance.IsItemFaulted(sim, kv.Key, e) && Location(d, e) == "open")
                    return Hardware(d, true, sim);
            }
            return new Dictionary<string, object>();
        }

        private static double LoadHeat(Dictionary<string, object> w)
        {
            var therm = Config().GetDict("thermal");
            var bh = therm.GetDouble("booking_heat", 0.48);
            return bh * w.GetInt("local_booking") + therm.GetDouble("db_heat", 0.72) * w.GetInt("local_db")
                + bh * w.GetDouble("portfolio_heat") + bh * w.GetDouble("vps_heat");
        }

        public static double OfficeClimate(Dictionary<string, object> s, Dictionary<string, object> h)
        {
            var heatOff = CrisisHeatwaveAmbientOffset(s);
            if (h == null || h.Count == 0 || h.GetInt("nominal", 0) <= 0) return 22.0 + heatOff;
            var loadHeat = LoadHeat(Loads(s, h, Row(s))) * h.GetDouble("heat_mult", 1.0) * h.GetInt("open_slots") / h.GetInt("nominal");
            var rise = 6.25 * h.GetDouble("open_idle") + 2.5 * loadHeat - 5.0 * h.GetDouble("open_cooling");
            return 22.0 + heatOff + MathHelpers.Clamp(MathHelpers.Snapped(rise, 0.1), 0.0, 28.0);
        }

        private static int Temperature(Dictionary<string, object> s, Dictionary<string, object> r)
            => r.ContainsKey("temp") ? r.GetInt("temp", 2200) : Book(s).GetDict("days").GetDict((s.GetInt("day", 1) - 1).ToString()).GetInt("temp", 2200);

        private static string ZoneName(int temp) => temp >= 3800 ? "hot" : (temp >= 3400 ? "warm" : "cool");
        private static int Effective(int nominal, int temp) => nominal > 0 && temp >= 3800 ? Math.Max(1, (int)Math.Floor(nominal * 0.5)) : nominal;

        public static int TechTemperature(Dictionary<string, object> s, Dictionary<string, object> r)
            => r.ContainsKey("tech_temp") ? r.GetInt("tech_temp", 2200) : Book(s).GetDict("days").GetDict((s.GetInt("day", 1) - 1).ToString()).GetInt("tech_temp", 2200);

        private static bool HasMultiRooms(Dictionary<string, object> d) => d.GetDict("rooms").Count > 0;

        private static int RoomTemp(Dictionary<string, object> s, Dictionary<string, object> r, string rid)
        {
            var rt = r.GetDict("room_temps");
            if (rt.ContainsKey(rid)) return rt.GetInt(rid, 2200);
            var prt = Book(s).GetDict("days").GetDict((s.GetInt("day", 1) - 1).ToString()).GetDict("room_temps");
            if (prt.ContainsKey(rid)) return prt.GetInt(rid, 2200);
            return rid == "legacy" ? Temperature(s, r) : 2200;
        }

        public static double RoomTemperature(Dictionary<string, object> s, string rid) => RoomTemp(s, Row(s), rid) * 0.01;
        public static double Rate(string kind, int tier) => StudioLayout.Rate(kind, tier);

        private static int RoomTarget(Dictionary<string, object> h, Dictionary<string, object> w, string rid, double ambientOffset = 0.0)
        {
            var rm = h.GetDict("rooms").GetDict(rid);
            var slots = rm.GetInt("slots", 0);
            var nominal = h.GetInt("nominal", 0);
            if (slots <= 0 || nominal <= 0) return (int)Math.Round(100.0 * MathHelpers.Clamp(22.0 + ambientOffset, 19.0, 50.0));
            var heat = rm.GetDouble("idle") + 0.1 * rm.GetInt("other") + LoadHeat(w) * h.GetDouble("heat_mult", 1.0) * slots / nominal;
            var net = heat - 2.2 * rm.GetDouble("units");
            return (int)Math.Round(100.0 * MathHelpers.Clamp(Config().GetDict("thermal").GetDouble("ambient", 22.0) + ambientOffset + net / 0.12, 19.0, 50.0));
        }

        private static int OpenTarget(Dictionary<string, object> h, Dictionary<string, object> w, double ambientOffset = 0.0)
        {
            var slots = h.GetInt("open_slots", 0);
            var nominal = h.GetInt("nominal", 0);
            if (slots <= 0 || nominal <= 0) return (int)Math.Round(100.0 * MathHelpers.Clamp(22.0 + ambientOffset, 19.0, 50.0));
            var heat = h.GetDouble("open_idle") + LoadHeat(w) * h.GetDouble("heat_mult", 1.0) * slots / nominal;
            var net = heat - 2.2 * h.GetDouble("open_cooling");
            return (int)Math.Round(100.0 * MathHelpers.Clamp(Config().GetDict("thermal").GetDouble("ambient", 22.0) + ambientOffset + net / 0.12, 19.0, 50.0));
        }

        private static int AvailableSlots(Dictionary<string, object> h, int temp, int techTemp)
        {
            var techSlots = h.GetDict("tech").GetInt("slots", 0);
            return Effective(h.GetInt("nominal", 0) - techSlots, temp) + Effective(techSlots, techTemp);
        }

        private static int Hottest(Dictionary<string, object> h, int temp, int techTemp)
        {
            var techSlots = h.GetDict("tech").GetInt("slots", 0);
            if (techSlots == 0) return temp;
            return techSlots == h.GetInt("nominal", 0) ? techTemp : Math.Max(temp, techTemp);
        }

        private static int BaseCap(Dictionary<string, object> s, string kind)
            => kind == "db" ? Math.Max(1, s.GetInt("capacity") + s.GetInt("backup")) : s.GetInt("capacity");

        private static int Shortfall(Dictionary<string, object> s, Dictionary<string, object> h, Dictionary<string, object> w, int temp, int techTemp = 2200)
        {
            var overflow = Math.Max(0, w.GetInt("booking_load") + w.GetInt("portfolio_load") - BaseCap(s, "booking"))
                + Math.Max(0, w.GetInt("db_load") - BaseCap(s, "db")) + w.GetInt("vps_load");
            return Math.Max(0, overflow - AvailableSlots(h, temp, techTemp) - w.GetInt("burst"));
        }

        private static int Cap(Dictionary<string, object> s, string kind)
        {
            var baseVal = BaseCap(s, kind);
            if (s.GetInt("phase") != 8 || !s.GetBool("product")) return baseVal;
            var r = Row(s);
            var h = Hardware(s.GetDict("studio"), true, s);
            var extra = AvailableSlots(h, Temperature(s, r), TechTemperature(s, r)) + (r.GetBool("burst") ? Config().GetDict("burst").GetInt("slots", 3) : 0);
            var products = ProductLoad(s);
            var vps = VpsLoad(s);
            if (kind == "booking")
            {
                var dbOverflow = Math.Max(0, s.GetDict("subscribers").GetDict("managed").GetList("customers").Count - BaseCap(s, "db"));
                return baseVal + Math.Max(0, extra - dbOverflow) - products - vps;
            }
            var bookingOverflow = Math.Max(0, s.GetInt("load") + products + vps - BaseCap(s, "booking"));
            return baseVal + Math.Max(0, extra - bookingOverflow);
        }

        public static int VpsFreeSlots(Dictionary<string, object> s)
        {
            if (s.GetInt("phase") != 8 || !s.GetBool("product")) return 0;
            var r = Row(s);
            var h = Hardware(s.GetDict("studio"), true, s);
            if (h.GetInt("racks") == 0) return 0;
            var w = Loads(s, h, r);
            var localEff = AvailableSlots(h, Temperature(s, r), TechTemperature(s, r));
            var dbRaw = Math.Max(0, w.GetInt("db_load") - BaseCap(s, "db"));
            var dbOver = Math.Max(0, dbRaw - w.GetInt("burst"));
            var burstLeft = Math.Max(0, w.GetInt("burst") - dbRaw);
            var bOver = Math.Max(0, Math.Max(0, w.GetInt("booking_load") + w.GetInt("portfolio_load") - BaseCap(s, "booking")) - burstLeft);
            return Math.Max(0, localEff - dbOver - bOver - w.GetInt("vps_load"));
        }

        public static int BookingCapacity(Dictionary<string, object> s) => Math.Max(0, Cap(s, "booking"));
        public static int PortfolioFree(Dictionary<string, object> s) => Math.Max(0, BookingCapacity(s) - s.GetInt("load"));
        public static double PortfolioTemperature(Dictionary<string, object> s) => Temperature(s, Row(s)) * 0.01;
        public static bool CanExpandBooking(Dictionary<string, object> s) => s.GetInt("load") == Cap(s, "booking");
        public static int DbCapacity(Dictionary<string, object> s) => Cap(s, "db");

        private static List<string> EligibleDbs(Dictionary<string, object> s, int count)
        {
            var ids = new List<string>();
            var day = s.GetInt("day", 1);
            foreach (var raw in s.GetDict("subscribers").GetDict("managed").GetList("customers"))
                if (raw is Dictionary<string, object> c && c.GetInt("joined_day") < day) ids.Add(c.GetString("id"));
            ids.Sort(StringComparer.Ordinal);
            return ids.Count > count ? ids.GetRange(0, count) : ids;
        }

        private static int DiscountN(Dictionary<string, object> h, Dictionary<string, object> w, int temp, int techTemp)
            => Math.Min(w.GetInt("local_db"), AvailableSlots(h, temp, techTemp));

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var studio = s.GetDict("studio");
            var h = Hardware(studio, true, s);
            var r = Row(s);
            var w = Loads(s, h, r);
            var primary = Temperature(s, r);
            var tech = TechTemperature(s, r);
            var temp = Hottest(h, primary, tech);
            var why = BurstReason(s);
            var local = AvailableSlots(h, primary, tech);
            var eligible = h.GetInt("racks") > 0 ? EligibleDbs(s, DiscountN(h, w, primary, tech)) : new List<string>();
            var mode = s.GetDict("subscribers").GetDict("managed").GetString("mode", "team");
            var saving = mode == "licensed" ? eligible.Count * Config().GetInt("local_license_discount", 15) : 0;
            var outDict = new Dictionary<string, object>
            {
                { "available", Available(s) }, { "racks", h["racks"] },
                { "isolated_racks", h["isolated_racks"] }, { "open_racks", h["open_racks"] },
                { "isolated_ac", h["isolated_ac"] }, { "open_ac", h["open_ac"] },
                { "compact", h["compact"] }, { "industrial", h["industrial"] }, { "ac", h["ac"] },
                { "nominal_capacity", h["nominal"] }, { "local_capacity", local },
                { "burst", r.GetBool("burst") }, { "burst_capacity", w["burst"] },
                { "burst_cost", BurstCost(s) }, { "burst_reason", why }, { "can_burst", why == "" },
                { "temperature", temp * 0.01 }, { "zone", ZoneName(temp) }, { "power_cost", h["power"] },
                { "booking_load", w["booking_load"] }, { "db_load", w["db_load"] },
                { "local_db", w["local_db"] }, { "local_booking", w["local_booking"] },
                { "savings", saving }, { "shortage", Shortfall(s, h, w, primary, tech) },
                { "thermal_risk", h.GetInt("racks") > 0 && temp >= 3800 && (w.GetInt("local_db") + w.GetInt("local_booking") + w.GetInt("local_portfolio") + w.GetInt("local_vps")) > 0 },
                { "power_due", Book(s).GetInt("due") },
                { "ambient_offset", CrisisHeatwaveAmbientOffset(s) }
            };
            var rooms = h.GetDict("rooms");
            if (HasMultiRooms(studio) && rooms.Count > 0)
            {
                var rrOut = new Dictionary<string, object>();
                foreach (var kv in rooms)
                {
                    var rm = kv.Value as Dictionary<string, object>;
                    var rt = RoomTemp(s, r, kv.Key);
                    rrOut[kv.Key] = new Dictionary<string, object>
                    {
                        { "temperature", rt * 0.01 }, { "zone", ZoneName(rt) },
                        { "ac", rm.GetInt("ac") }, { "cooling_units", rm.GetDouble("units") },
                        { "slots", rm.GetInt("slots") }, { "racks", rm.GetInt("racks") },
                        { "local_capacity", Effective(rm.GetInt("slots"), rt) }
                    };
                }
                outDict["room_readings"] = rrOut;
            }
            if (w.GetInt("portfolio_load") > 0)
            {
                outDict["portfolio_load"] = w["portfolio_load"];
                outDict["local_portfolio"] = w["local_portfolio"];
                outDict["portfolio_heat"] = w["portfolio_heat"];
            }
            if (w.GetInt("vps_load") > 0)
            {
                outDict["vps_load"] = w["vps_load"];
                outDict["local_vps"] = w["local_vps"];
                outDict["vps_heat"] = w["vps_heat"];
            }
            return outDict;
        }

        public static Dictionary<string, object> EquipmentReading(Dictionary<string, object> d, Dictionary<string, object> fleet, Dictionary<string, object> item)
        {
            if (item == null || item.Count == 0) return fleet;
            var rid = ServerRoomId(d, item);
            var rr = fleet.GetDict("room_readings");
            if (rid != "" && rr.ContainsKey(rid))
            {
                var rm = rr.GetDict(rid);
                var v = new Dictionary<string, object>(fleet)
                {
                    ["temperature"] = rm.GetDouble("temperature"),
                    ["zone"] = rm.GetString("zone"),
                    ["ac"] = rm.GetInt("ac"),
                    ["nominal_capacity"] = rm.GetInt("slots"),
                    ["local_capacity"] = rm.GetInt("local_capacity")
                };
                return v;
            }
            return fleet;
        }

        private static int Target(Dictionary<string, object> h, Dictionary<string, object> w, double ambientOffset = 0.0)
        {
            if (h.GetInt("racks") == 0) return (int)Math.Round(100.0 * MathHelpers.Clamp(22.0 + ambientOffset, 19.0, 50.0));
            var therm = Config().GetDict("thermal");
            var loadH = LoadHeat(w) * h.GetDouble("heat_mult", 1.0);
            var heat = h.GetDouble("idle") + 0.1 * h.GetInt("other") + loadH;
            var units = h.GetInt("wall") + ((Dictionary<string, object>)Config().GetList("coolers")[1]).GetDouble("wall_units", 1.75) * h.GetInt("floor");
            var openSlots = h.GetInt("open_slots");
            var nominal = h.GetInt("nominal");
            if (openSlots == nominal)
            {
                units = h.GetDouble("open_cooling");
                heat = h.GetDouble("idle") + loadH;
            }
            else
            {
                units -= h.GetDouble("open_cooling");
                if (openSlots > 0) heat -= h.GetDouble("open_idle") + loadH * openSlots / Math.Max(1, nominal);
            }
            return (int)Math.Round(100.0 * MathHelpers.Clamp(therm.GetDouble("ambient", 22.0) + ambientOffset + (heat - 2.2 * units) / 0.12, 19.0, 50.0));
        }

        private static int Evolve(int t, int target, int lag, int minutes)
        {
            for (int i = 0; i < minutes; i++)
            {
                var diff = target - t;
                if (diff == 0) break;
                t += Math.Sign(diff) * (int)Math.Ceiling((double)Math.Abs(diff) / lag);
            }
            return t;
        }

        private static void Sample(Dictionary<string, object> s, int toMinute, int fromMinute)
        {
            var studio = s.GetDict("studio");
            var h = Hardware(studio, true, s);
            var existing = Row(s);
            if ((h.GetInt("racks") == 0 && existing.Count == 0) || existing.GetBool("prepared")) return;
            var r = Edit(s);
            var start = Math.Max(fromMinute, r.GetInt("minute", 540));
            if (toMinute <= start) return;
            var loadNow = Loads(s, h, r);
            var heatOff = CrisisHeatwaveAmbientOffset(s);
            if (HasMultiRooms(studio))
            {
                var rt = r.GetDict("room_temps").Duplicate(false);
                var peak = (int)Math.Round(100.0 * (22.0 + heatOff));
                var anyRoom = false;
                foreach (var kv in h.GetDict("rooms"))
                {
                    var rm = kv.Value as Dictionary<string, object>;
                    if (rm.GetInt("slots") > 0 || rt.ContainsKey(kv.Key))
                    {
                        var curT = RoomTemp(s, r, kv.Key);
                        var rLag = MathHelpers.Clampi((int)Math.Round(Math.Max(9, rm.GetInt("area")) * 1.5), 16, 90);
                        var nextT = Evolve(curT, RoomTarget(h, loadNow, kv.Key, heatOff), rLag, toMinute - start);
                        rt[kv.Key] = nextT;
                        if (rm.GetInt("slots") > 0) { peak = Math.Max(peak, nextT); anyRoom = true; }
                    }
                }
                if (rt.Count > 0) r["room_temps"] = rt;
                if (h.GetInt("open_slots") > 0)
                {
                    var openT = Evolve(r.GetInt("temp", 2200), OpenTarget(h, loadNow, heatOff), 16, toMinute - start);
                    r["temp"] = anyRoom ? Math.Max(peak, openT) : openT;
                }
                else if (anyRoom) r["temp"] = peak;
                else r["temp"] = Evolve(r.GetInt("temp", 2200), (int)Math.Round(100.0 * (22.0 + heatOff)), 16, toMinute - start);
            }
            else
            {
                var lag = MathHelpers.Clampi((int)Math.Round(Math.Max(9, h.GetInt("area")) * 1.5), 16, 90);
                r["temp"] = Evolve(r.GetInt("temp", 2200), Target(h, loadNow, heatOff), lag, toMinute - start);
            }
            r["minute"] = toMinute;
            var equip = r.GetDict("equipment");
            var logCount = studio.GetList("log").Count;
            foreach (var kv in h.GetDict("gear"))
                if (!equip.ContainsKey(kv.Key)) equip[kv.Key] = new List<object> { kv.Value, logCount };
            r["equipment"] = equip;
        }

        public static void Advance(Dictionary<string, object> s, double minutes)
        {
            if (!Available(s) || minutes <= 0.0 || !double.IsFinite(minutes)) return;
            var t = Minute(s);
            var last = (int)Math.Floor(t + 0.0000001);
            var first = (int)Math.Floor(t - minutes + 0.0000001);
            if (last > first) Sample(s, MathHelpers.Clampi(last, 540, 1200), MathHelpers.Clampi(first, 540, 1200));
        }

        public static void PrepareClose(Dictionary<string, object> s)
        {
            if (!Available(s) || Row(s).GetBool("prepared")) return;
            var studio = s.GetDict("studio");
            var h = Hardware(studio, true, s);
            if (h.GetInt("racks") == 0 && Row(s).Count == 0 && Book(s).GetInt("due") == 0 && Shortfall(s, h, Loads(s, h, new Dictionary<string, object>()), 2200) == 0)
                return;
            var now = MathHelpers.Clampi((int)Math.Floor(Minute(s) + 0.0000001), 540, 1200);
            Sample(s, Math.Max(1080, now), now);
            var r = Edit(s);
            var w = Loads(s, h, r);
            var loadActive = w.GetInt("local_db") + w.GetInt("local_booking") + w.GetInt("local_portfolio") + w.GetInt("local_vps") > 0;
            var temp = r.GetInt("temp", 2200);
            var techTemp = TechTemperature(s, r);
            var thermal = h.GetInt("racks") > 0 && Hottest(h, temp, techTemp) >= 3800 && loadActive;
            var shortage = Shortfall(s, h, w, temp, techTemp);
            var tickets = Math.Max(thermal ? (SystemsActive(s) ? 2 : 3) : 0, Math.Min(3, shortage));
            r["thermal"] = thermal;
            r["shortage"] = shortage;
            r["tickets"] = tickets;
            r["close_rev"] = studio.GetList("log").Count;
            s["queue"] = s.GetInt("queue") + tickets;
            var localDbs = new List<object>();
            foreach (var id in EligibleDbs(s, DiscountN(h, w, temp, techTemp))) localDbs.Add(id);
            r["local_dbs"] = localDbs;
            var bill = 0;
            foreach (var raw in r.GetDict("equipment").Values)
                if (raw is List<object> pair && pair.Count > 0) bill += Convert.ToInt32(pair[0]);
            var macroE = MacroEconomy.EnergyMultiplier(s);
            if (bill > 0 && !MathHelpers.IsEqualApprox(macroE, 1.0)) bill = Math.Max(1, (int)Math.Round(bill * macroE));
            r["bill"] = bill;
            r["prepared"] = true;
            var b = Book(s);
            b["due"] = b.GetInt("due") + bill;
        }

        public static void PayPower(Dictionary<string, object> s)
        {
            var r = Row(s);
            if (!r.GetBool("prepared") || r.GetBool("paid")) return;
            var b = Book(s);
            var payment = Math.Min(Math.Max(0, s.GetInt("cash")), b.GetInt("due"));
            r["payment"] = payment;
            if (payment > 0)
            {
                s["cash"] = s.GetInt("cash") - payment;
                SimRecordCash(s, "plant_power", payment);
            }
            b["due"] = b.GetInt("due") - payment;
            r["paid"] = true;
        }

        public static bool ThermalRisk(Dictionary<string, object> s)
        {
            var r = Row(s);
            return r.GetBool("prepared") ? r.GetBool("thermal") : Snapshot(s).GetBool("thermal_risk");
        }

        public static bool ServiceRisk(Dictionary<string, object> s)
        {
            var r = Row(s);
            if (r.GetBool("prepared")) return r.GetInt("tickets") > 0;
            var v = Snapshot(s);
            return v.GetBool("thermal_risk") || v.GetInt("shortage") > 0;
        }

        private static int Discount(int baseRate) => Math.Max(0, baseRate - Config().GetInt("local_license_discount", 15));

        public static int HistoricalLicense(Dictionary<string, object> subs, int day, int baseRate, string id)
        {
            var charged = subs.GetDict("datacenter").GetDict("days").GetDict(day.ToString()).GetList("local_dbs");
            foreach (var c in charged) if (c?.ToString() == id) return Discount(baseRate);
            return baseRate;
        }

        public static int LicenseRate(Dictionary<string, object> s, int baseRate, string id = "")
        {
            if (baseRate <= 0 || s.GetInt("phase") != 8) return baseRate;
            var r = Row(s);
            if (r.GetBool("prepared")) return HistoricalLicense(s.GetDict("subscribers"), s.GetInt("day", 1), baseRate, id);
            var h = Hardware(s.GetDict("studio"), true, s);
            if (h.GetInt("racks") == 0) return baseRate;
            var w = Loads(s, h, r);
            var n = DiscountN(h, w, Temperature(s, r), TechTemperature(s, r));
            if (id == "") return n > 0 ? Discount(baseRate) : baseRate;
            return EligibleDbs(s, n).Contains(id) ? Discount(baseRate) : baseRate;
        }

        public static void Admit(Dictionary<string, object> s, string kind, string id)
        {
            if (!Available(s) || (kind != "booking" && kind != "db")) return;
            var subs = s.GetDict("subscribers");
            var rows = kind == "booking" ? subs.GetList("active") : subs.GetDict("managed").GetList("customers");
            if (rows.Count <= BaseCap(s, kind)) return;
            Dictionary<string, object> matchRow = null;
            foreach (var raw in rows)
                if (raw is Dictionary<string, object> e && e.GetString("id") == id) matchRow = e;
            if (matchRow == null || matchRow.GetBool("expanded")) return;
            var studio = s.GetDict("studio");
            var h = Hardware(studio, true, s);
            var r = Row(s);
            var w = Loads(s, h, r);
            var primary = Temperature(s, r);
            var tech = TechTemperature(s, r);
            var demand = Math.Max(0, w.GetInt("db_load") - BaseCap(s, "db"))
                + Math.Max(0, w.GetInt("booking_load") + w.GetInt("portfolio_load") - BaseCap(s, "booking"))
                + w.GetInt("vps_load");
            if (demand <= 0 || demand > AvailableSlots(h, primary, tech) + w.GetInt("burst")) return;
            Edit(s);
            var admissions = Book(s).GetDict("admissions");
            if (admissions.ContainsKey(id)) return;
            var proofH = Hardware(studio, true, null);
            var entry = new Dictionary<string, object>
            {
                { "kind", kind }, { "day", s.GetInt("day", 1) }, { "rev", studio.GetList("log").Count },
                { "demand", demand }, { "slots", AvailableSlots(proofH, primary, tech) }, { "hot", primary >= 3800 }
            };
            if (proofH.GetDict("tech").GetInt("slots") > 0) entry["tech_hot"] = tech >= 3800;
            admissions[id] = entry;
        }

        public static bool ValidCapacity(Dictionary<string, object> state, string kind)
        {
            if (kind != "booking" && kind != "db") return false;
            if (state.GetOrDefault("subscribers") is not Dictionary<string, object> subs) return true;
            var rows = kind == "booking" ? subs.GetList("active") : subs.GetDict("managed").GetList("customers");
            var permanent = kind == "booking" ? state.GetInt("capacity") : Math.Max(1, state.GetInt("capacity") + state.GetInt("backup"));
            if (rows.Count <= permanent) return true;
            var admissions = subs.GetDict("datacenter").GetDict("admissions");
            if (admissions.Count == 0) return false;
            var certified = 0;
            foreach (var raw in rows)
            {
                if (raw is not Dictionary<string, object> row) return false;
                var a = admissions.GetDict(row.GetString("id"));
                if (a.Count > 0 && a.GetString("kind") == kind && a.GetInt("day", -1) == row.GetInt("joined_day", -2)) certified++;
            }
            return rows.Count <= permanent + certified;
        }

        private static Dictionary<int, Dictionary<string, object>> Proofs(Dictionary<string, object> state, HashSet<int> revisions)
        {
            var result = new Dictionary<int, Dictionary<string, object>>();
            var source = state.GetDict("studio");
            if (source.GetOrDefault("log") is not List<object> logData) return result;
            var d = StudioLayout.Seed();
            if (source.GetBool("open_floor")) d["open_floor"] = true;
            var stops = new List<int>(revisions);
            stops.Sort();
            foreach (var rev in stops)
            {
                if (rev > logData.Count) return new Dictionary<int, Dictionary<string, object>>();
                var dLog = d.GetList("log");
                while (dLog.Count < rev)
                {
                    if (logData[dLog.Count] is not Dictionary<string, object> action
                        || !StudioLayout.Apply(d, action, 100000, action.GetInt("charge") != 0))
                        return new Dictionary<int, Dictionary<string, object>>();
                }
                result[rev] = Hardware(d, false);
            }
            return result;
        }

        public static bool Valid(object bookObj, Dictionary<string, object> state)
        {
            if (bookObj is not Dictionary<string, object> book || book.Count != 4 || book.GetInt("schema") != 1) return false;
            if (book.GetOrDefault("days") is not Dictionary<string, object> days || days.Count == 0) return false;
            if (book.GetOrDefault("admissions") is not Dictionary<string, object> admissions) return false;
            if (!Whole(book.GetOrDefault("due"), 0, 1000000000)) return false;
            if (state.GetOrDefault("subscribers") is not Dictionary<string, object> subs || state.GetInt("phase") < 8 || !state.GetBool("product")) return false;
            var revisions = new HashSet<int>();
            var customers = new Dictionary<string, (int day, string kind, bool expanded)>();
            foreach (var group in new[] { "active", "churn", "db" })
            {
                var list = group == "db" ? subs.GetDict("managed").GetList("customers") : subs.GetList(group);
                foreach (var raw in list)
                {
                    if (raw is not Dictionary<string, object> row || row.GetOrDefault("id") is not string rid) return false;
                    customers[rid] = (row.GetInt("joined_day"), group == "db" ? "db" : "booking", row.GetBool("expanded"));
                }
            }
            var civil = state.GetDict("office").GetInt("day");
            var day = state.GetInt("day");
            var closed = subs.GetInt("closed_day");
            var minDay = state.GetDict("scenario").GetString("id") == "turnaround" ? 1 : 2;
            var ordered = new List<int>();
            foreach (var k in days.Keys)
            {
                if (!int.TryParse(k, out var kn) || kn.ToString() != k || kn < minDay || kn > day) return false;
                ordered.Add(kn);
            }
            ordered.Sort();
            long debt = 0;
            var totals = new Dictionary<int, (int burst, int power)>();
            foreach (var n in ordered)
            {
                if (days[n.ToString()] is not Dictionary<string, object> r) return false;
                var expectedSize = 15 + (r.ContainsKey("automatic") ? 1 : 0) + (r.ContainsKey("tech_temp") ? 1 : 0) + (r.ContainsKey("room_temps") ? 1 : 0);
                if (r.Count != expectedSize || r.GetOrDefault("equipment") is not Dictionary<string, object> equip || r.GetOrDefault("local_dbs") is not List<object> localDbs) return false;
                foreach (var k in new[] { "burst", "prepared", "paid", "thermal" }) if (!r.ContainsKey(k) || r[k] is not bool) return false;
                if (!Whole(r.GetOrDefault("civil"), 0, 1000000) || !Whole(r.GetOrDefault("minute"), 540, 1200)
                    || !Whole(r.GetOrDefault("temp"), 1900, 5000) || !Whole(r.GetOrDefault("tickets"), 0, 3)
                    || !Whole(r.GetOrDefault("shortage"), 0, 2000) || !Whole(r.GetOrDefault("close_rev"), 0, StudioLayout.MAX_LOG)) return false;
                if (r.ContainsKey("tech_temp") && !Whole(r["tech_temp"], 1900, 5000)) return false;
                if (r.ContainsKey("room_temps"))
                {
                    if (r["room_temps"] is not Dictionary<string, object> rts || rts.Count == 0) return false;
                    foreach (var kv in rts) if (!Whole(kv.Value, 1900, 5000)) return false;
                }
                if (r.ContainsKey("automatic") && (r["automatic"] is not bool ab || !ab || !r.GetBool("burst") || !state.ContainsKey("ceo_policies"))) return false;
                if (!Whole(r.GetOrDefault("bill"), 0, 1000000) || !Whole(r.GetOrDefault("payment"), 0, 1000000000)
                    || !Whole(r.GetOrDefault("burst_minute"), 0, r.ContainsKey("automatic") ? 1200 : 570)) return false;
                var burst = r.GetBool("burst");
                var prepared = r.GetBool("prepared");
                var thermal = r.GetBool("thermal");
                if (burst != (r.GetInt("burst_minute") >= 540) || (!burst && r.GetInt("burst_minute") != 0)) return false;
                if (prepared != (n <= closed) || r.GetBool("paid") != prepared) return false;
                if (!prepared && (r.GetInt("tickets") != 0 || r.GetInt("bill") != 0 || r.GetInt("payment") != 0 || thermal || r.GetInt("shortage") != 0 || r.GetInt("close_rev") != 0 || localDbs.Count > 0)) return false;
                if (thermal && (Math.Max(r.GetInt("temp"), r.GetInt("tech_temp", 2200)) < 3800 || r.GetInt("tickets") < 2)) return false;
                var shortageTickets = Math.Min(3, r.GetInt("shortage"));
                if ((!thermal && r.GetInt("tickets") != shortageTickets) || r.GetInt("tickets") < shortageTickets) return false;
                var bill = 0;
                foreach (var kv in equip)
                {
                    if (kv.Value is not List<object> stamp || stamp.Count != 2 || !Whole(stamp[0], 1, 8) || !Whole(stamp[1], 1, StudioLayout.MAX_LOG)) return false;
                    bill += Convert.ToInt32(stamp[0]);
                    revisions.Add(Convert.ToInt32(stamp[1]));
                }
                var seen = new HashSet<string>();
                foreach (var idObj in localDbs)
                {
                    if (idObj is not string id || !seen.Add(id) || !customers.TryGetValue(id, out var ci) || ci.kind != "db" || ci.day >= n) return false;
                }
                if (prepared)
                {
                    var expectedBill = bill;
                    var macroE = MacroEconomy.EnergyMultiplierAtDay(state.GetOrDefault("macro_economy"), r.GetInt("civil"));
                    if (expectedBill > 0 && !MathHelpers.IsEqualApprox(macroE, 1.0)) expectedBill = Math.Max(1, (int)Math.Round(expectedBill * macroE));
                    if (r.GetInt("bill") != expectedBill || r.GetInt("payment") > debt + expectedBill) return false;
                    debt += expectedBill - r.GetInt("payment");
                    revisions.Add(r.GetInt("close_rev"));
                }
                var period = r.GetInt("civil");
                totals.TryGetValue(period, out var curTot);
                if (burst)
                {
                    var bMult = MacroEconomy.EnergyMultiplierAtDay(state.GetOrDefault("macro_economy"), period);
                    var bCost = Config().GetDict("burst").GetInt("cost", 45);
                    curTot.burst += MathHelpers.IsEqualApprox(bMult, 1.0) ? bCost : Math.Max(1, (int)Math.Round(bCost * bMult));
                }
                curTot.power += r.GetInt("payment");
                totals[period] = curTot;
            }
            if (debt != book.GetInt("due")) return false;
            foreach (var kv in admissions)
            {
                if (!customers.TryGetValue(kv.Key, out var ci) || ci.expanded) return false;
                if (kv.Value is not Dictionary<string, object> a) return false;
                var expectedASize = 6 + (a.ContainsKey("tech_hot") ? 1 : 0);
                if (a.Count != expectedASize || (a.ContainsKey("tech_hot") && a["tech_hot"] is not bool) || a.GetOrDefault("hot") is not bool) return false;
                if (!Whole(a.GetOrDefault("rev"), 0, StudioLayout.MAX_LOG) || !Whole(a.GetOrDefault("demand"), 1, 2000) || !Whole(a.GetOrDefault("slots"), 0, 2000)) return false;
                if (!Whole(a.GetOrDefault("day"), 1, day) || a.GetInt("day") != ci.day || ci.kind != a.GetString("kind") || !days.ContainsKey(a.GetInt("day").ToString())) return false;
                revisions.Add(a.GetInt("rev"));
            }
            var proof = Proofs(state, revisions);
            if (proof.Count != revisions.Count) return false;
            foreach (var kv in days)
            {
                var r = kv.Value as Dictionary<string, object>;
                foreach (var ekv in r.GetDict("equipment"))
                {
                    var stamp = ekv.Value as List<object>;
                    var rev = Convert.ToInt32(stamp[1]);
                    // Newer server generations draw less than the cabinet's rated power, never more.
                    if (Convert.ToInt32(stamp[0]) > proof[rev].GetDict("gear").GetInt(ekv.Key, -1)) return false;
                }
                if (r.GetBool("prepared"))
                {
                    var h = proof[r.GetInt("close_rev")];
                    if ((r.GetBool("thermal") && (h.GetInt("racks") == 0 || Hottest(h, r.GetInt("temp"), r.GetInt("tech_temp", 2200)) < 3800))
                        || r.GetList("local_dbs").Count > AvailableSlots(h, r.GetInt("temp"), r.GetInt("tech_temp", 2200))) return false;
                }
            }
            foreach (var kv in admissions)
            {
                var a = kv.Value as Dictionary<string, object>;
                var h = proof[a.GetInt("rev")];
                if (a.ContainsKey("tech_hot") != (h.GetDict("tech").GetInt("slots") > 0)) return false;
                var slots = AvailableSlots(h, a.GetBool("hot") ? 3800 : 2200, a.GetBool("tech_hot") ? 3800 : 2200);
                if (a.GetInt("slots") != slots || a.GetInt("demand") > slots + (days.GetDict(a.GetInt("day").ToString()).GetBool("burst") ? Config().GetDict("burst").GetInt("slots", 3) : 0))
                    return false;
            }
            if (civil > 0 && state.GetInt("phase") <= 9)
            {
                var cashDays = state.GetDict("cash_days");
                foreach (var name in new[] { "today", "previous" })
                {
                    if (!cashDays.ContainsKey(name)) continue;
                    var date = name == "today" ? civil : civil - 1;
                    if (date < 1) continue;
                    var cash = cashDays.GetDict(name);
                    totals.TryGetValue(date, out var t);
                    if (cash.GetInt("cloud_burst") != t.burst || cash.GetInt("plant_power") != t.power) return false;
                }
            }
            return true;
        }
    }
}
