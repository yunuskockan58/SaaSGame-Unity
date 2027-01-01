using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class ModularRacks
    {
        public const string Source = "Data/datacenter_catalog.json";
        public static readonly List<string> ModuleTypes = new List<string> { "server_1u", "server_2u", "nas_1u", "ups_2u", "switch_1u" };
        public static readonly List<string> ServiceTypes = new List<string> { "booking", "logpulse", "payshield", "cloudvault", "managed_db", "vps" };
        public const int MaxModId = 10000;
        public const int TempMin = 1900;
        public const int TempAmbient = 2200;
        public const int TempWarm = 3400;
        public const int TempHot = 3800;
        public const int TempMax = 5000;

        // Hook for sim object method (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _cfgCache = new Dictionary<string, object>();

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        private static Dictionary<string, object> Answer(bool ok, string reason = "", Dictionary<string, object> data = null)
        {
            return new Dictionary<string, object>
            {
                ["ok"] = ok,
                ["reason"] = reason,
                ["data"] = data ?? new Dictionary<string, object>(),
            };
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw) return false;
            bool hasRatio = raw.ContainsKey("gen_upgrade_ratio");
            if (raw.Count != 4 + (hasRatio ? 1 : 0)) return false;
            if (hasRatio)
            {
                double r = raw.GetDouble("gen_upgrade_ratio", -1.0);
                if (!double.IsFinite(r) || r <= 0.0 || r > 2.0) return false;
            }
            if (!raw.TryGetValue("rack_u", out var ruObj) || ruObj is not Dictionary<string, object> ru) return false;
            if (!raw.TryGetValue("modules", out var mObj) || mObj is not Dictionary<string, object> mods) return false;
            if (!raw.TryGetValue("services", out var sObj) || sObj is not Dictionary<string, object> svcs) return false;
            if (!Whole(raw.GetValueOrDefault("noc_screen_cost"), 1, 10000)) return false;
            if (ru.Count != 2 || ru.GetInt("rack_compact", 0) != 4 || ru.GetInt("rack_industrial", 0) != 8) return false;
            if (mods.Count != ModuleTypes.Count) return false;

            var expectedU = new Dictionary<string, int> { ["server_1u"] = 1, ["server_2u"] = 2, ["nas_1u"] = 1, ["ups_2u"] = 2, ["switch_1u"] = 1 };
            foreach (var id in ModuleTypes)
            {
                if (!mods.TryGetValue(id, out var mo) || mo is not Dictionary<string, object> m) return false;
                if (!Whole(m.GetValueOrDefault("u"), 1, 2) || m.GetInt("u", 0) != expectedU[id]) return false;
                if (!Whole(m.GetValueOrDefault("cost"), 1, 10000) || !Whole(m.GetValueOrDefault("daily_power"), 0, 100)) return false;
                string kind = m.GetString("kind", "");
                if (kind != "compute" && kind != "storage" && kind != "ups" && kind != "switch") return false;
                string mesh = m.GetString("mesh", "");
                if (mesh != "server_1u" && mesh != "server_2u") return false;
                foreach (var stat in new[] { "cpu", "ram", "tb" })
                {
                    if (!Whole(m.GetValueOrDefault(stat + "_base"), 0, 1024)
                        || !Whole(m.GetValueOrDefault(stat + "_step"), 0, 512)
                        || !Whole(m.GetValueOrDefault(stat + "_max"), 0, 2048)
                        || !Whole(m.GetValueOrDefault(stat + "_step_cost"), 0, 10000))
                        return false;
                    if (m.GetInt(stat + "_base", 0) > m.GetInt(stat + "_max", 0)) return false;
                }
            }
            var s1 = mods.GetDict("server_1u");
            var s2 = mods.GetDict("server_2u");
            var nas = mods.GetDict("nas_1u");
            if (s1.GetInt("cpu_base") != 4 || s1.GetInt("cpu_max") != 12 || s1.GetInt("ram_base") != 32 || s1.GetInt("ram_max") != 128) return false;
            if (s2.GetInt("cpu_base") != 12 || s2.GetInt("cpu_max") != 32 || s2.GetInt("ram_base") != 128 || s2.GetInt("ram_max") != 512) return false;
            if (nas.GetInt("tb_base") != 4 || nas.GetInt("tb_max") != 16) return false;

            if (svcs.Count != ServiceTypes.Count) return false;
            foreach (var sid in ServiceTypes)
            {
                if (!svcs.TryGetValue(sid, out var svo) || svo is not Dictionary<string, object> sv || sv.Count != 6) return false;
                if (!Whole(sv.GetValueOrDefault("cpu"), 0, 64) || !Whole(sv.GetValueOrDefault("ram"), 0, 512) || !Whole(sv.GetValueOrDefault("tb"), 0, 64)) return false;
                if (sv.GetValueOrDefault("critical") is not bool) return false;
                if (sv.GetValueOrDefault("name_tr") is not string ntr || ntr.Length == 0 || sv.GetValueOrDefault("name_en") is not string nen || nen.Length == 0)
                    return false;
            }
            return true;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cfgCache.Count == 0)
            {
                var parsed = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                var modular = parsed.GetDict("modular");
                if (!ValidCatalog(modular))
                    throw new InvalidOperationException("Invalid modular catalog in Data/datacenter_catalog.json");
                _cfgCache = modular;
            }
            return _cfgCache;
        }

        public static Dictionary<string, object> Catalog() => Cfg().Duplicate(true);

        public static Dictionary<string, object> ModuleDef(string modType) => Cfg().GetDict("modules").GetDict(modType);

        public static Dictionary<string, object> ServiceDef(string serviceType) => Cfg().GetDict("services").GetDict(serviceType);

        public static int RackMaxU(int tier)
        {
            var ru = Cfg().GetDict("rack_u");
            return tier >= 1 ? ru.GetInt("rack_industrial", 8) : ru.GetInt("rack_compact", 4);
        }

        public static string ServiceBaseType(string serviceKey) => serviceKey.StartsWith("vps:") ? "vps" : serviceKey;

        private static bool ValidServiceKey(string key)
        {
            if (ServiceTypes.Contains(key)) return true;
            if (key.StartsWith("vps:"))
            {
                string suffix = key.Substring(4);
                if (suffix.Length == 0 || suffix.Length > 32) return false;
                foreach (char c in suffix)
                {
                    bool okChar = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '-' || c == '_';
                    if (!okChar) return false;
                }
                return true;
            }
            return false;
        }

        public static bool IsActive(Dictionary<string, object> s)
        {
            return s != null && s.TryGetValue("modular_racks", out var obj) && obj is Dictionary<string, object> d && !d.IsEmpty();
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var cur = s.GetDict("modular_racks");
            if (cur.IsEmpty())
            {
                cur = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["next_mod"] = 1,
                    ["noc_installed"] = false,
                    ["racks"] = new Dictionary<string, object>(),
                    ["assignments"] = new Dictionary<string, object>(),
                    ["last_minute"] = MathHelpers.Clampi((int)Math.Floor(s.GetDict("office").GetDouble("minute", 540.0)), 540, 1200),
                };
                s["modular_racks"] = cur;
            }
            return cur;
        }

        public static string ModuleGen(Dictionary<string, object> mod)
        {
            string g = mod.GetString("gen", "gen1");
            return TechEvolution.Generations.Contains(g) ? g : "gen1";
        }

        private static Dictionary<string, object> NewModule(string modType, int slot, string gen = "gen1")
        {
            var d = ModuleDef(modType);
            return new Dictionary<string, object>
            {
                ["type"] = modType,
                ["u"] = d.GetInt("u", 1),
                ["slot"] = slot,
                ["cpu"] = d.GetInt("cpu_base", 0),
                ["ram"] = d.GetInt("ram_base", 0),
                ["tb"] = d.GetInt("tb_base", 0),
                ["power"] = true,
                ["fault"] = false,
                ["overheat"] = false,
                ["temp"] = 2400,
                ["gen"] = TechEvolution.Generations.Contains(gen) ? gen : "gen1",
            };
        }

        private static string NextModId(Dictionary<string, object> book)
        {
            int n = book.GetInt("next_mod", 1);
            book["next_mod"] = n + 1;
            return $"m{n}";
        }

        private static int FreeSlot(Dictionary<string, object> rack, int uSize)
        {
            int maxU = rack.GetInt("max_u", 4);
            var occupied = new bool[maxU];
            foreach (var obj in rack.GetDict("modules").Values)
            {
                if (obj is not Dictionary<string, object> mod) continue;
                int start = mod.GetInt("slot", 0);
                int span = mod.GetInt("u", 1);
                for (int j = start; j < Math.Min(maxU, start + span); j++)
                    if (j >= 0) occupied[j] = true;
            }
            for (int start = 0; start <= maxU - uSize; start++)
            {
                bool fits = true;
                for (int j = start; j < start + uSize; j++)
                    if (occupied[j]) { fits = false; break; }
                if (fits) return start;
            }
            return -1;
        }

        public static int UsedU(Dictionary<string, object> rack)
        {
            int total = 0;
            foreach (var obj in rack.GetDict("modules").Values)
                if (obj is Dictionary<string, object> mod) total += mod.GetInt("u", 0);
            return total;
        }

        public static bool ModuleHealthy(Dictionary<string, object> mod)
        {
            return mod.GetBool("power", false) && !mod.GetBool("fault", false) && !mod.GetBool("overheat", false);
        }

        private static Dictionary<string, int> StudioRacks(Dictionary<string, object> s)
        {
            var outDict = new Dictionary<string, int>();
            if (s == null) return outDict;
            var items = s.GetDict("studio").GetDict("items");
            var ids = items.Keys.ToList();
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                if (items[id] is Dictionary<string, object> e && e.GetString("kind", "") == "rack")
                    outDict[id] = MathHelpers.Clampi(e.GetInt("tier", 0), 0, 1);
            }
            return outDict;
        }

        public static void SyncRacks(Dictionary<string, object> s)
        {
            if (!IsActive(s)) return;
            var book = s.GetDict("modular_racks");
            var studioRacks = StudioRacks(s);
            var racks = book.GetDict("racks");
            foreach (var rid in racks.Keys.ToList())
            {
                if (!studioRacks.TryGetValue(rid, out int tier)) continue;
                var rack = racks.GetDict(rid);
                if (tier > rack.GetInt("tier", 0))
                {
                    rack["tier"] = tier;
                    rack["max_u"] = RackMaxU(tier);
                }
            }
        }

        /// <summary>vCPU one customer needs; upgrading a server therefore makes room for more customers.</summary>
        public const int CpuPerCustomer = 4;

        private static bool Serves(Dictionary<string, object> mod)
            => ModuleDef(mod.GetString("type", "")).GetString("kind", "") == "compute"
                && mod.GetBool("power", false) && !mod.GetBool("fault", false);

        /// <summary>
        /// Customers the working servers of a cabinet can carry. Overheating is not counted here:
        /// the server room already halves its capacity when it is too hot.
        /// </summary>
        public static int ServerSlots(Dictionary<string, object> s, string rackId)
        {
            int slots = 0;
            foreach (var obj in s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").Values)
                if (obj is Dictionary<string, object> mod && Serves(mod)) slots += mod.GetInt("cpu", 0) / CpuPerCustomer;
            return slots;
        }

        private static Dictionary<string, object> RackEntry(Dictionary<string, object> s, string rackId, int tier)
        {
            var racks = Ensure(s).GetDict("racks");
            if (!racks.ContainsKey(rackId))
                racks[rackId] = new Dictionary<string, object>
                {
                    ["tier"] = tier, ["max_u"] = RackMaxU(tier), ["modules"] = new Dictionary<string, object>(),
                };
            return racks.GetDict(rackId);
        }

        /// <summary>Adds servers, free of charge, until the cabinet carries as many customers as its size allows.</summary>
        private static void Stock(Dictionary<string, object> s, string rackId, int tier)
        {
            var rack = RackEntry(s, rackId, tier);
            int goal = CloudDatacenter.CabinetLimit(tier);
            while (ServerSlots(s, rackId) < goal)
            {
                string type = FreeSlot(rack, 2) >= 0 ? "server_2u" : "server_1u";
                int slot = FreeSlot(rack, ModuleDef(type).GetInt("u", 1));
                if (slot < 0) return;
                rack.GetDict("modules")[NextModId(s.GetDict("modular_racks"))] = NewModule(type, slot);
            }
        }

        /// <summary>
        /// Cabinets used to carry customers without any server in them. Games saved back then, and companies
        /// taken over with a cabinet, get the servers that capacity needs. A cabinet the player already
        /// filled is only topped up while customers would otherwise lose their place.
        /// </summary>
        public static void StockOldCabinets(Dictionary<string, object> s)
        {
            var cabinets = StudioRacks(s);
            foreach (var kv in cabinets)
                if (FilledU(s, kv.Key) == 0) Stock(s, kv.Key, kv.Value);
            if (s.GetInt("phase", 0) != 8 || !s.GetBool("product", false)) return;
            foreach (var kv in cabinets)
                if (CloudDatacenter.Snapshot(s).GetInt("shortage", 0) > 0) Stock(s, kv.Key, kv.Value);
        }

        /// <summary>How many shelves of a cabinet are taken; a cabinet nobody filled yet has none.</summary>
        public static int FilledU(Dictionary<string, object> s, string rackId)
            => UsedU(s.GetDict("modular_racks").GetDict("racks").GetDict(rackId));

        /// <summary>Forgets cabinets that are no longer in the office, with the services that ran on them.</summary>
        public static void DropMissing(Dictionary<string, object> s)
        {
            if (!IsActive(s)) return;
            var book = s.GetDict("modular_racks");
            var placed = StudioRacks(s);
            var racks = book.GetDict("racks");
            foreach (var rid in racks.Keys.Where(k => !placed.ContainsKey(k)).ToList()) racks.Remove(rid);
            var assignments = book.GetDict("assignments");
            foreach (var key in assignments.Keys.Where(k => !racks.ContainsKey(assignments.GetDict(k).GetString("rack_id", ""))).ToList())
                assignments.Remove(key);
        }

        public static List<string> UnmigratedRacks(Dictionary<string, object> s)
        {
            var outList = new List<string>();
            var sr = StudioRacks(s);
            var mr = IsActive(s) ? s.GetDict("modular_racks").GetDict("racks") : new Dictionary<string, object>();
            foreach (var rid in sr.Keys)
                if (!mr.ContainsKey(rid)) outList.Add(rid);
            return outList;
        }

        public static List<string> ActiveServicesFromSim(Dictionary<string, object> s)
        {
            var outList = new List<string>();
            if (s == null) return outList;
            if (s.GetBool("product", false)) outList.Add("booking");
            var subs = s.GetDict("subscribers");
            var lines = subs.GetDict("product_portfolio").GetDict("lines");
            foreach (var id in new[] { "logpulse", "payshield", "cloudvault" })
                if (lines.ContainsKey(id)) outList.Add(id);
            if (!subs.GetDict("managed").GetList("customers").IsEmpty()) outList.Add("managed_db");
            if (!s.GetDict("vps_hosting").GetList("tenants").IsEmpty()) outList.Add("vps");
            return outList;
        }

        public static Dictionary<string, object> MigrateFromStudio(Dictionary<string, object> s, string onlyRackId = "")
        {
            if (s == null || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false))
                return Answer(false, "unavailable");
            var sr = StudioRacks(s);
            if (sr.Count == 0) return Answer(false, "no_rack");
            var targets = new List<string>();
            if (onlyRackId != "")
            {
                if (!sr.ContainsKey(onlyRackId)) return Answer(false, "missing_rack");
                targets.Add(onlyRackId);
            }
            else
            {
                targets.AddRange(sr.Keys);
            }

            var book = Ensure(s);
            var racks = book.GetDict("racks");
            var migrated = new List<object>();
            foreach (var rid in targets)
            {
                int tier = sr[rid];
                int maxU = RackMaxU(tier);
                if (racks.ContainsKey(rid))
                {
                    var existing = racks.GetDict(rid);
                    if (tier > existing.GetInt("tier", 0))
                    {
                        existing["tier"] = tier;
                        existing["max_u"] = maxU;
                    }
                    continue;
                }
                var mods = new Dictionary<string, object>();
                string srvType = tier >= 1 ? "server_2u" : "server_1u";
                string sId = NextModId(book);
                var srvMod = NewModule(srvType, 0);
                mods[sId] = srvMod;
                int nSlot = srvMod.GetInt("u", 1);
                string nId = NextModId(book);
                mods[nId] = NewModule("nas_1u", nSlot);
                racks[rid] = new Dictionary<string, object>
                {
                    ["tier"] = tier,
                    ["max_u"] = maxU,
                    ["modules"] = mods,
                };
                migrated.Add(rid);
            }

            var assignments = book.GetDict("assignments");
            var assigned = new List<object>();
            foreach (var svc in ActiveServicesFromSim(s))
            {
                if (assignments.ContainsKey(svc)) continue;
                var res = AutoAssign(s, svc, svc);
                if (res.GetBool("ok", false)) assigned.Add(svc);
            }
            return Answer(true, "", new Dictionary<string, object> { ["migrated"] = migrated, ["assigned"] = assigned });
        }

        public static Dictionary<string, object> InstallModule(Dictionary<string, object> s, string rackId, string modType)
        {
            if (s == null || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false))
                return Answer(false, "unavailable");
            if (!ModuleTypes.Contains(modType)) return Answer(false, "unknown_module");
            var sr = StudioRacks(s);
            if (!sr.TryGetValue(rackId, out int tier)) return Answer(false, "missing_rack");
            var d = ModuleDef(modType);
            int cost = d.GetInt("cost", 0);
            int cash = s.GetInt("cash", 0);
            if (cash < cost) return Answer(false, "cash", new Dictionary<string, object> { ["cost"] = cost });

            var book = Ensure(s);
            var rack = RackEntry(s, rackId, tier);
            SyncRacks(s);
            int uNeed = d.GetInt("u", 1);
            int slot = FreeSlot(rack, uNeed);
            if (slot < 0)
            {
                return Answer(false, "no_u_space", new Dictionary<string, object>
                {
                    ["u"] = uNeed,
                    ["used_u"] = UsedU(rack),
                    ["max_u"] = rack.GetInt("max_u", 4),
                });
            }
            string mid = NextModId(book);
            string hwGen = TechEvolution.AdoptedGen(s, "hardware");
            rack.GetDict("modules")[mid] = NewModule(modType, slot, hwGen);
            s["cash"] = cash - cost;
            SimRecordCash(s, "equipment", cost);
            return Answer(true, "", new Dictionary<string, object>
            {
                ["rack_id"] = rackId,
                ["module_id"] = mid,
                ["slot"] = slot,
                ["cost"] = cost,
                ["gen"] = hwGen,
            });
        }

        public static Dictionary<string, object> ModuleUsage(Dictionary<string, object> s, string rackId, string moduleId, string excludeKey = "")
        {
            int cpu = 0;
            int ram = 0;
            int tb = 0;
            var services = new List<string>();
            if (IsActive(s))
            {
                foreach (var kv in s.GetDict("modular_racks").GetDict("assignments"))
                {
                    if (kv.Key == excludeKey || kv.Value is not Dictionary<string, object> a) continue;
                    if (a.GetString("rack_id", "") == rackId && a.GetString("module_id", "") == moduleId)
                    {
                        var sd = ServiceDef(a.GetString("service", ""));
                        cpu += sd.GetInt("cpu", 0);
                        ram += sd.GetInt("ram", 0);
                        tb += sd.GetInt("tb", 0);
                        services.Add(kv.Key);
                    }
                }
                services.Sort(StringComparer.Ordinal);
            }
            return new Dictionary<string, object>
            {
                ["cpu"] = cpu,
                ["ram"] = ram,
                ["tb"] = tb,
                ["services"] = services.Cast<object>().ToList(),
            };
        }

        public static Dictionary<string, object> StorageTotals(Dictionary<string, object> s, string excludeKey = "", bool onlyHealthy = true)
        {
            int total = 0;
            int used = 0;
            if (!IsActive(s))
                return new Dictionary<string, object> { ["total"] = 0, ["used"] = 0, ["free"] = 0 };
            var mr = s.GetDict("modular_racks");
            foreach (var rObj in mr.GetDict("racks").Values)
            {
                if (rObj is not Dictionary<string, object> rack) continue;
                foreach (var mObj in rack.GetDict("modules").Values)
                {
                    if (mObj is Dictionary<string, object> m && m.GetString("type", "") == "nas_1u")
                        if (!onlyHealthy || ModuleHealthy(m)) total += m.GetInt("tb", 0);
                }
            }
            foreach (var kv in mr.GetDict("assignments"))
            {
                if (kv.Key == excludeKey || kv.Value is not Dictionary<string, object> a) continue;
                used += ServiceDef(a.GetString("service", "")).GetInt("tb", 0);
            }
            return new Dictionary<string, object> { ["total"] = total, ["used"] = used, ["free"] = Math.Max(0, total - used) };
        }

        public static Dictionary<string, object> RemoveModule(Dictionary<string, object> s, string rackId, string moduleId)
        {
            if (!IsActive(s)) return Answer(false, "inactive");
            var rack = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId);
            var mods = rack.GetDict("modules");
            if (rack.IsEmpty() || !mods.ContainsKey(moduleId)) return Answer(false, "missing_module");
            var mod = mods.GetDict(moduleId);
            string mtype = mod.GetString("type", "");
            var usage = ModuleUsage(s, rackId, moduleId);
            if (usage.GetList("services").Count > 0)
                return Answer(false, "in_use", new Dictionary<string, object> { ["services"] = usage["services"] });
            if (mtype == "nas_1u")
            {
                var st = StorageTotals(s, "", false);
                if (st.GetInt("total", 0) - mod.GetInt("tb", 0) < st.GetInt("used", 0))
                    return Answer(false, "storage_in_use");
            }
            int refund = (int)Math.Floor(ModuleDef(mtype).GetInt("cost", 0) * 0.5);
            mods.Remove(moduleId);
            if (refund > 0)
            {
                s["cash"] = s.GetInt("cash", 0) + refund;
                SimRecordCash(s, "resale", refund);
            }
            return Answer(true, "", new Dictionary<string, object> { ["refund"] = refund });
        }

        public static Dictionary<string, object> UpgradeQuote(Dictionary<string, object> s, string rackId, string moduleId, string stat)
        {
            if (!IsActive(s) || (stat != "cpu" && stat != "ram" && stat != "tb"))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "unsupported" };
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            if (mod.IsEmpty()) return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "missing_module" };
            var d = ModuleDef(mod.GetString("type", ""));
            int step = d.GetInt(stat + "_step", 0);
            if (step <= 0) return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "unsupported" };
            int cur = mod.GetInt(stat, 0);
            int cap = d.GetInt(stat + "_max", 0);
            int cost = d.GetInt(stat + "_step_cost", 0);
            bool atMax = cur >= cap;
            bool canPay = s.GetInt("cash", 0) >= cost;
            string why = atMax ? "max_capacity" : (!canPay ? "cash" : "");
            return new Dictionary<string, object>
            {
                ["ok"] = why == "",
                ["reason"] = why,
                ["stat"] = stat,
                ["current"] = cur,
                ["step"] = step,
                ["max"] = cap,
                ["next"] = Math.Min(cap, cur + step),
                ["cost"] = cost,
                ["at_max"] = atMax,
            };
        }

        public static Dictionary<string, object> UpgradeModule(Dictionary<string, object> s, string rackId, string moduleId, string stat)
        {
            if (s == null || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false))
                return Answer(false, "unavailable");
            var q = UpgradeQuote(s, rackId, moduleId, stat);
            if (!q.GetBool("ok", false)) return Answer(false, q.GetString("reason", ""), q);
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            int nextVal = q.GetInt("next", 0);
            int cost = q.GetInt("cost", 0);
            mod[stat] = nextVal;
            s["cash"] = s.GetInt("cash", 0) - cost;
            SimRecordCash(s, "equipment", cost);
            return Answer(true, "", new Dictionary<string, object> { ["stat"] = stat, ["value"] = nextVal, ["max"] = q.GetInt("max", 0), ["cost"] = cost });
        }

        public static Dictionary<string, object> UpgradeGenQuote(Dictionary<string, object> s, string rackId, string moduleId)
        {
            if (!IsActive(s))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "inactive", ["current"] = "gen1", ["target"] = "gen1", ["cost"] = 0 };
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            if (mod.IsEmpty())
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "missing_module", ["current"] = "gen1", ["target"] = "gen1", ["cost"] = 0 };
            string curGen = ModuleGen(mod);
            string targetGen = TechEvolution.AdoptedGen(s, "hardware");
            int curI = TechEvolution.GenIndex(curGen);
            int targetI = TechEvolution.GenIndex(targetGen);
            if (curI >= targetI)
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "max_gen", ["current"] = curGen, ["target"] = targetGen, ["cost"] = 0 };
            var md = ModuleDef(mod.GetString("type", ""));
            double ratio = Cfg().GetDouble("gen_upgrade_ratio", 0.45);
            int cost = Math.Max(40, (int)Math.Round(md.GetInt("cost", 0) * ratio * (targetI - curI)));
            string why = s.GetInt("cash", 0) >= cost ? "" : "cash";
            return new Dictionary<string, object> { ["ok"] = why == "", ["reason"] = why, ["current"] = curGen, ["target"] = targetGen, ["cost"] = cost };
        }

        public static Dictionary<string, object> UpgradeGen(Dictionary<string, object> s, string rackId, string moduleId)
        {
            if (s == null || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false))
                return Answer(false, "unavailable");
            var q = UpgradeGenQuote(s, rackId, moduleId);
            if (!q.GetBool("ok", false)) return Answer(false, q.GetString("reason", ""), q);
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            string target = q.GetString("target", "gen1");
            int cost = q.GetInt("cost", 0);
            mod["gen"] = target;
            s["cash"] = s.GetInt("cash", 0) - cost;
            SimRecordCash(s, "equipment", cost);
            return Answer(true, "", new Dictionary<string, object> { ["from_gen"] = q.GetString("current", "gen1"), ["gen"] = target, ["cost"] = cost });
        }

        public static Dictionary<string, object> RackGenMultipliers(Dictionary<string, object> s, string rackId)
        {
            if (!IsActive(s))
                return new Dictionary<string, object> { ["heat_mult"] = 1.0, ["power_mult"] = 1.0, ["has_legacy"] = false };
            var mods = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules");
            if (mods.IsEmpty())
                return new Dictionary<string, object> { ["heat_mult"] = 1.0, ["power_mult"] = 1.0, ["has_legacy"] = false };
            double hSum = 0.0;
            double pSum = 0.0;
            int count = 0;
            bool legacy = false;
            foreach (var obj in mods.Values)
            {
                if (obj is not Dictionary<string, object> m) continue;
                string g = ModuleGen(m);
                if (g == "gen1") legacy = true;
                hSum += TechEvolution.HeatMultiplierForGen(g);
                pSum += TechEvolution.PowerMultiplierForGen(g);
                count += 1;
            }
            return new Dictionary<string, object>
            {
                ["heat_mult"] = count > 0 ? hSum / count : 1.0,
                ["power_mult"] = count > 0 ? pSum / count : 1.0,
                ["has_legacy"] = legacy,
            };
        }

        public static Dictionary<string, object> InstallNoc(Dictionary<string, object> s)
        {
            if (s == null || s.GetInt("phase", 0) != 8 || !s.GetBool("product", false))
                return Answer(false, "unavailable");
            var book = Ensure(s);
            if (book.GetBool("noc_installed", false)) return Answer(false, "already_installed");
            int cost = Cfg().GetInt("noc_screen_cost", 0);
            int cash = s.GetInt("cash", 0);
            if (cash < cost) return Answer(false, "cash", new Dictionary<string, object> { ["cost"] = cost });
            s["cash"] = cash - cost;
            SimRecordCash(s, "equipment", cost);
            book["noc_installed"] = true;
            return Answer(true, "", new Dictionary<string, object> { ["cost"] = cost });
        }

        public static bool HasUps(Dictionary<string, object> s, string rackId)
        {
            if (!IsActive(s)) return false;
            foreach (var obj in s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").Values)
                if (obj is Dictionary<string, object> m && m.GetString("type", "") == "ups_2u" && ModuleHealthy(m)) return true;
            return false;
        }

        public static bool HasSwitch(Dictionary<string, object> s, string rackId)
        {
            if (!IsActive(s)) return false;
            foreach (var obj in s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").Values)
                if (obj is Dictionary<string, object> m && m.GetString("type", "") == "switch_1u" && ModuleHealthy(m)) return true;
            return false;
        }

        public static int RackLocalNasTb(Dictionary<string, object> s, string rackId)
        {
            if (!IsActive(s)) return 0;
            int total = 0;
            foreach (var obj in s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").Values)
                if (obj is Dictionary<string, object> m && m.GetString("type", "") == "nas_1u" && ModuleHealthy(m))
                    total += m.GetInt("tb", 0);
            return total;
        }

        public static int FleetSwitchBonus(Dictionary<string, object> s)
        {
            if (!IsActive(s)) return 0;
            int bonus = 0;
            int qBonus = ModuleDef("switch_1u").GetInt("queue_bonus", 1);
            foreach (var rObj in s.GetDict("modular_racks").GetDict("racks").Values)
            {
                if (rObj is not Dictionary<string, object> rack) continue;
                foreach (var mObj in rack.GetDict("modules").Values)
                    if (mObj is Dictionary<string, object> m && m.GetString("type", "") == "switch_1u" && ModuleHealthy(m))
                        bonus += qBonus;
            }
            return Math.Min(2, bonus);
        }

        public static double OutageMitigation(Dictionary<string, object> s)
        {
            if (!IsActive(s)) return 0.0;
            var mr = s.GetDict("modular_racks");
            int criticalTotal = 0;
            int criticalUps = 0;
            int allTotal = 0;
            int allUps = 0;
            foreach (var aObj in mr.GetDict("assignments").Values)
            {
                if (aObj is not Dictionary<string, object> a) continue;
                var sd = ServiceDef(a.GetString("service", ""));
                bool prot = HasUps(s, a.GetString("rack_id", ""));
                allTotal += 1;
                if (prot) allUps += 1;
                if (sd.GetBool("critical", false))
                {
                    criticalTotal += 1;
                    if (prot) criticalUps += 1;
                }
            }
            if (criticalTotal > 0) return 0.5 * ((double)criticalUps / criticalTotal);
            if (allTotal > 0) return 0.5 * ((double)allUps / allTotal);
            foreach (var rid in mr.GetDict("racks").Keys)
                if (HasUps(s, rid)) return 0.5;
            return 0.0;
        }

        public static Dictionary<string, object> AutoAssign(Dictionary<string, object> s, string serviceKey, string serviceType = "")
        {
            if (!IsActive(s)) return Answer(false, "inactive");
            if (!ValidServiceKey(serviceKey)) return Answer(false, "unknown_service");
            string stype = serviceType != "" ? serviceType : ServiceBaseType(serviceKey);
            if (!ServiceTypes.Contains(stype)) return Answer(false, "unknown_service");
            var book = s.GetDict("modular_racks");
            var assignments = book.GetDict("assignments");
            var racks = book.GetDict("racks");
            if (assignments.ContainsKey(serviceKey))
            {
                var cur = assignments.GetDict(serviceKey);
                var cm = racks.GetDict(cur.GetString("rack_id", "")).GetDict("modules").GetDict(cur.GetString("module_id", ""));
                if (!cm.IsEmpty() && ModuleHealthy(cm))
                    return Answer(true, "already", cur.Duplicate(false));
            }
            var demand = ServiceDef(stype);
            int needCpu = demand.GetInt("cpu", 0);
            int needRam = demand.GetInt("ram", 0);
            int needTb = demand.GetInt("tb", 0);
            bool alreadyAssigned = assignments.ContainsKey(serviceKey);
            var st = StorageTotals(s, alreadyAssigned ? serviceKey : "", true);
            if (st.GetInt("free", 0) < needTb)
                return Answer(false, "storage", new Dictionary<string, object> { ["need_tb"] = needTb, ["free_tb"] = st.GetInt("free", 0) });

            bool isCritical = demand.GetBool("critical", false);
            int bestScore = -1000000;
            string bestRack = "";
            string bestMod = "";
            bool sawUnhealthy = false;
            var rackIds = racks.Keys.ToList();
            rackIds.Sort(StringComparer.Ordinal);
            foreach (var rid in rackIds)
            {
                var rack = racks.GetDict(rid);
                bool hasUps = HasUps(s, rid);
                int upsBonus = (isCritical && hasUps) ? 50 : (hasUps ? 10 : 0);
                int nasBonus = RackLocalNasTb(s, rid) >= needTb ? 15 : 0;
                int swBonus = HasSwitch(s, rid) ? 5 : 0;
                var mods = rack.GetDict("modules");
                var modIds = mods.Keys.ToList();
                modIds.Sort(StringComparer.Ordinal);
                foreach (var mid in modIds)
                {
                    var m = mods.GetDict(mid);
                    var md = ModuleDef(m.GetString("type", ""));
                    if (md.GetString("kind", "") != "compute") continue;
                    if (!ModuleHealthy(m)) { sawUnhealthy = true; continue; }
                    var u = ModuleUsage(s, rid, mid, alreadyAssigned ? serviceKey : "");
                    int freeCpu = m.GetInt("cpu", 0) - u.GetInt("cpu", 0);
                    int freeRam = m.GetInt("ram", 0) - u.GetInt("ram", 0);
                    if (freeCpu < needCpu || freeRam < needRam) continue;
                    int score = upsBonus + nasBonus + swBonus + (freeCpu - needCpu) + (freeRam - needRam) / 16;
                    if (score > bestScore) { bestScore = score; bestRack = rid; bestMod = mid; }
                }
            }
            if (bestRack == "")
                return Answer(false, sawUnhealthy ? "fault" : "capacity", new Dictionary<string, object> { ["need_cpu"] = needCpu, ["need_ram"] = needRam });
            var rec = new Dictionary<string, object> { ["service"] = stype, ["rack_id"] = bestRack, ["module_id"] = bestMod };
            assignments[serviceKey] = rec;
            return Answer(true, "", rec.Duplicate(false));
        }

        public static Dictionary<string, object> MoveService(Dictionary<string, object> s, string serviceKey, string targetRackId, string targetModuleId, string serviceType = "")
        {
            if (!IsActive(s)) return Answer(false, "inactive");
            if (!ValidServiceKey(serviceKey)) return Answer(false, "unknown_service");
            var book = s.GetDict("modular_racks");
            var assignments = book.GetDict("assignments");
            bool already = assignments.ContainsKey(serviceKey);
            string stype = already ? assignments.GetDict(serviceKey).GetString("service", "") : (serviceType != "" ? serviceType : ServiceBaseType(serviceKey));
            if (!ServiceTypes.Contains(stype)) return Answer(false, "unknown_service");
            var rack = book.GetDict("racks").GetDict(targetRackId);
            if (rack.IsEmpty()) return Answer(false, "missing_rack");
            var mod = rack.GetDict("modules").GetDict(targetModuleId);
            if (mod.IsEmpty()) return Answer(false, "missing_module");
            if (ModuleDef(mod.GetString("type", "")).GetString("kind", "") != "compute") return Answer(false, "not_compute");
            if (!mod.GetBool("power", false)) return Answer(false, "power_off");
            if (mod.GetBool("fault", false)) return Answer(false, "fault");
            if (mod.GetBool("overheat", false)) return Answer(false, "overheat");

            var demand = ServiceDef(stype);
            var u = ModuleUsage(s, targetRackId, targetModuleId, already ? serviceKey : "");
            int freeCpu = mod.GetInt("cpu", 0) - u.GetInt("cpu", 0);
            int freeRam = mod.GetInt("ram", 0) - u.GetInt("ram", 0);
            if (freeCpu < demand.GetInt("cpu", 0))
                return Answer(false, "cpu", new Dictionary<string, object> { ["need"] = demand.GetInt("cpu", 0), ["free"] = freeCpu });
            if (freeRam < demand.GetInt("ram", 0))
                return Answer(false, "ram", new Dictionary<string, object> { ["need"] = demand.GetInt("ram", 0), ["free"] = freeRam });
            var st = StorageTotals(s, already ? serviceKey : "", true);
            if (st.GetInt("free", 0) < demand.GetInt("tb", 0))
                return Answer(false, "storage", new Dictionary<string, object> { ["need"] = demand.GetInt("tb", 0), ["free"] = st.GetInt("free", 0) });

            var rec = new Dictionary<string, object> { ["service"] = stype, ["rack_id"] = targetRackId, ["module_id"] = targetModuleId };
            assignments[serviceKey] = rec;
            return Answer(true, "", rec.Duplicate(false));
        }

        public static bool SetModuleFault(Dictionary<string, object> s, string rackId, string moduleId, bool faulted)
        {
            if (!IsActive(s)) return false;
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            if (mod.IsEmpty()) return false;
            mod["fault"] = faulted;
            return true;
        }

        public static bool SetModulePower(Dictionary<string, object> s, string rackId, string moduleId, bool on)
        {
            if (!IsActive(s)) return false;
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId).GetDict("modules").GetDict(moduleId);
            if (mod.IsEmpty()) return false;
            mod["power"] = on;
            return true;
        }

        public static Dictionary<string, object> ServiceHealth(Dictionary<string, object> s, string serviceKey)
        {
            var outDict = new Dictionary<string, object>
            {
                ["assigned"] = false,
                ["healthy"] = true,
                ["rack_id"] = "",
                ["module_id"] = "",
                ["fault"] = false,
                ["overheat"] = false,
                ["power_off"] = false,
                ["ups_protected"] = false,
                ["reason"] = "",
            };
            if (!IsActive(s)) return outDict;
            var a = s.GetDict("modular_racks").GetDict("assignments").GetDict(serviceKey);
            if (a.IsEmpty()) return outDict;
            string rid = a.GetString("rack_id", "");
            string mid = a.GetString("module_id", "");
            var mod = s.GetDict("modular_racks").GetDict("racks").GetDict(rid).GetDict("modules").GetDict(mid);
            outDict["assigned"] = true;
            outDict["rack_id"] = rid;
            outDict["module_id"] = mid;
            if (mod.IsEmpty())
            {
                outDict["healthy"] = false;
                outDict["reason"] = "missing_module";
                return outDict;
            }
            bool fault = mod.GetBool("fault", false);
            bool overheat = mod.GetBool("overheat", false);
            bool powerOff = !mod.GetBool("power", false);
            outDict["fault"] = fault;
            outDict["overheat"] = overheat;
            outDict["power_off"] = powerOff;
            outDict["ups_protected"] = HasUps(s, rid);
            if (fault) { outDict["healthy"] = false; outDict["reason"] = "fault"; }
            else if (overheat) { outDict["healthy"] = false; outDict["reason"] = "overheat"; }
            else if (powerOff) { outDict["healthy"] = false; outDict["reason"] = "power_off"; }
            return outDict;
        }

        public static List<string> AffectedServices(Dictionary<string, object> s)
        {
            var outList = new List<string>();
            if (!IsActive(s)) return outList;
            var keys = s.GetDict("modular_racks").GetDict("assignments").Keys.ToList();
            keys.Sort(StringComparer.Ordinal);
            foreach (var skey in keys)
            {
                var h = ServiceHealth(s, skey);
                if (h.GetBool("assigned", false) && !h.GetBool("healthy", false))
                    outList.Add(skey);
            }
            return outList;
        }

        private static int EvolveTemp(int t, int target, int lag, int minutes)
        {
            for (int i = 0; i < minutes; i++)
            {
                int diff = target - t;
                if (diff == 0) break;
                t += Math.Sign(diff) * (int)Math.Ceiling((double)Math.Abs(diff) / lag);
            }
            return MathHelpers.Clampi(t, TempMin, TempMax);
        }

        public static void Advance(Dictionary<string, object> s, double minutes)
        {
            if (!IsActive(s) || s.GetInt("phase", 0) != 8 || minutes <= 0.0 || !double.IsFinite(minutes)) return;
            var book = s.GetDict("modular_racks");
            int nowMin = MathHelpers.Clampi((int)Math.Floor(s.GetDict("office").GetDouble("minute", 540.0) + 1e-7), 540, 1200);
            int prevMin = book.GetInt("last_minute", nowMin);
            if (nowMin <= prevMin) { book["last_minute"] = nowMin; return; }
            int deltaMin = nowMin - prevMin;
            var dc = CloudDatacenter.Snapshot(s);
            int baseTemp = (int)Math.Round(dc.GetDouble("temperature", 22.0) * 100.0);
            bool shock = MacroEconomy.EnergyMultiplier(s) > 1.0;

            var racks = book.GetDict("racks");
            var rackIds = racks.Keys.ToList();
            rackIds.Sort(StringComparer.Ordinal);
            foreach (var rid in rackIds)
            {
                var mods = racks.GetDict(rid).GetDict("modules");
                var modIds = mods.Keys.ToList();
                modIds.Sort(StringComparer.Ordinal);
                foreach (var mid in modIds)
                {
                    var m = mods.GetDict(mid);
                    int target = TempAmbient;
                    if (m.GetBool("power", false))
                    {
                        var md = ModuleDef(m.GetString("type", ""));
                        string mgen = ModuleGen(m);
                        double hMult = TechEvolution.HeatMultiplierForGen(mgen);
                        int shockHeat = (mgen == "gen1" && shock) ? 220 : 0;
                        double util = 0.0;
                        if (md.GetString("kind", "") == "compute")
                        {
                            var u = ModuleUsage(s, rid, mid);
                            double cpuR = (double)u.GetInt("cpu", 0) / Math.Max(1, m.GetInt("cpu", 1));
                            double ramR = (double)u.GetInt("ram", 0) / Math.Max(1, m.GetInt("ram", 1));
                            util = Math.Max(cpuR, ramR);
                        }
                        target = MathHelpers.Clampi(baseTemp + (int)Math.Round((md.GetDouble("idle_heat", 0.0) * 180.0 + util * 350.0) * hMult) + shockHeat, TempMin, TempMax);
                    }
                    int t = EvolveTemp(m.GetInt("temp", TempAmbient), target, 24, deltaMin);
                    m["temp"] = t;
                    if (t >= TempHot) m["overheat"] = true;
                    else if (t < TempWarm && !m.GetBool("fault", false)) m["overheat"] = false;
                }
            }
            book["last_minute"] = nowMin;
        }

        private static int ModulePower(Dictionary<string, object> s, Dictionary<string, object> m, Dictionary<string, object> md)
        {
            if (!m.GetBool("power", false)) return 0;
            int baseP = md.GetInt("daily_power", 0);
            if (baseP <= 0) return 0;
            string mgen = ModuleGen(m);
            double pMult = TechEvolution.PowerMultiplierForGen(mgen);
            double shockMult = (mgen == "gen1" && MacroEconomy.EnergyMultiplier(s) > 1.0) ? 1.35 : 1.0;
            return Math.Max(1, (int)Math.Round(baseP * pMult * shockMult));
        }

        public static Dictionary<string, object> NocSummary(Dictionary<string, object> s)
        {
            var outDict = new Dictionary<string, object>
            {
                ["installed"] = false,
                ["cost"] = Cfg().GetInt("noc_screen_cost", 0),
                ["level"] = "safe",
                ["fault_count"] = 0,
                ["overheat_count"] = 0,
                ["warm_count"] = 0,
                ["unprotected_critical"] = 0,
                ["sla_risk_services"] = new List<object>(),
                ["storage_pressure"] = false,
                ["alerts"] = new List<object>(),
            };
            if (!IsActive(s)) return outDict;
            var book = s.GetDict("modular_racks");
            outDict["installed"] = book.GetBool("noc_installed", false);
            int faultC = 0;
            int hotC = 0;
            int warmC = 0;
            foreach (var rObj in book.GetDict("racks").Values)
            {
                if (rObj is not Dictionary<string, object> rack) continue;
                foreach (var mObj in rack.GetDict("modules").Values)
                {
                    if (mObj is not Dictionary<string, object> m) continue;
                    if (m.GetBool("fault", false)) faultC += 1;
                    int temp = m.GetInt("temp", TempAmbient);
                    if (m.GetBool("overheat", false) || temp >= TempHot) hotC += 1;
                    else if (temp >= TempWarm) warmC += 1;
                }
            }
            outDict["fault_count"] = faultC;
            outDict["overheat_count"] = hotC;
            outDict["warm_count"] = warmC;

            var slaRisks = new List<object>();
            int unprot = 0;
            foreach (var kv in book.GetDict("assignments"))
            {
                if (kv.Value is not Dictionary<string, object> a) continue;
                var sd = ServiceDef(a.GetString("service", ""));
                var h = ServiceHealth(s, kv.Key);
                if (sd.GetBool("critical", false) && !h.GetBool("ups_protected", false)) unprot += 1;
                if (!h.GetBool("healthy", false)) slaRisks.Add(kv.Key);
            }
            outDict["unprotected_critical"] = unprot;
            outDict["sla_risk_services"] = slaRisks;
            var st = StorageTotals(s, "", true);
            int stTotal = st.GetInt("total", 0);
            bool stPress = stTotal > 0 && (double)st.GetInt("used", 0) / stTotal >= 0.8;
            outDict["storage_pressure"] = stPress;
            if (faultC > 0 || hotC > 0 || slaRisks.Count > 0) outDict["level"] = "critical";
            else if (warmC > 0 || unprot > 0 || stPress) outDict["level"] = "warning";
            return outDict;
        }

        public static Dictionary<string, object> RackTelemetry(Dictionary<string, object> s, string rackId)
        {
            if (!IsActive(s)) return new Dictionary<string, object>();
            var rack = s.GetDict("modular_racks").GetDict("racks").GetDict(rackId);
            if (rack.IsEmpty()) return new Dictionary<string, object>();
            bool faulted = false;
            bool warm = false;
            int maxTemp = TempAmbient;
            int modCount = 0;
            foreach (var mObj in rack.GetDict("modules").Values)
            {
                if (mObj is not Dictionary<string, object> m) continue;
                modCount += 1;
                int t = m.GetInt("temp", TempAmbient);
                maxTemp = Math.Max(maxTemp, t);
                if (m.GetBool("fault", false) || m.GetBool("overheat", false)) faulted = true;
                else if (t >= TempWarm) warm = true;
            }
            string mode = modCount == 0 ? "off" : (faulted ? "fault" : (warm ? "warning" : "normal"));
            return new Dictionary<string, object>
            {
                ["mode"] = mode,
                ["max_temp"] = maxTemp * 0.01,
                ["used_u"] = UsedU(rack),
                ["max_u"] = rack.GetInt("max_u", 4),
                ["ups"] = HasUps(s, rackId),
                ["switch"] = HasSwitch(s, rackId),
            };
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            bool active = IsActive(s);
            var unmig = UnmigratedRacks(s).Cast<object>().ToList();
            var tot = new Dictionary<string, object>
            {
                ["used_u"] = 0, ["max_u"] = 0, ["cpu_used"] = 0, ["cpu_total"] = 0,
                ["ram_used"] = 0, ["ram_total"] = 0, ["tb_used"] = 0, ["tb_total"] = 0,
                ["ups"] = 0, ["switches"] = 0, ["power"] = 0,
            };
            var outRacks = new List<object>();
            var outTargets = new List<object>();
            var outServices = new List<object>();
            var outDict = new Dictionary<string, object>
            {
                ["active"] = active,
                ["noc_installed"] = false,
                ["noc_cost"] = Cfg().GetInt("noc_screen_cost", 0),
                ["unmigrated_racks"] = unmig,
                ["studio_rack_count"] = StudioRacks(s).Count,
                ["racks"] = outRacks,
                ["targets"] = outTargets,
                ["services"] = outServices,
                ["totals"] = tot,
                ["noc"] = NocSummary(s),
            };
            foreach (var id in UnmigratedRacks(s))
            {
                int tier = StudioRacks(s)[id];
                tot["max_u"] = tot.GetInt("max_u") + RackMaxU(tier);
                outRacks.Add(new Dictionary<string, object>
                {
                    ["id"] = id, ["tier"] = tier, ["used_u"] = 0, ["max_u"] = RackMaxU(tier),
                    ["ups"] = false, ["switch"] = false, ["nas_tb"] = 0, ["modules"] = new List<object>(),
                    ["customers"] = 0, ["customer_limit"] = CloudDatacenter.CabinetLimit(tier),
                });
            }
            if (!active) return outDict;
            SyncRacks(s);
            var book = s.GetDict("modular_racks");
            outDict["noc_installed"] = book.GetBool("noc_installed", false);
            var racks = book.GetDict("racks");
            var rackIds = racks.Keys.ToList();
            rackIds.Sort(StringComparer.Ordinal);
            var st = StorageTotals(s, "", true);
            tot["tb_used"] = st.GetInt("used", 0);
            tot["tb_total"] = st.GetInt("total", 0);

            foreach (var rid in rackIds)
            {
                var rack = racks.GetDict(rid);
                int rUsedU = UsedU(rack);
                int rMaxU = rack.GetInt("max_u", 4);
                bool rUps = HasUps(s, rid);
                bool rSw = HasSwitch(s, rid);
                tot["used_u"] = tot.GetInt("used_u") + rUsedU;
                tot["max_u"] = tot.GetInt("max_u") + rMaxU;
                if (rUps) tot["ups"] = tot.GetInt("ups") + 1;
                if (rSw) tot["switches"] = tot.GetInt("switches") + 1;

                var modsOut = new List<object>();
                var mods = rack.GetDict("modules");
                var modIds = mods.Keys.ToList();
                modIds.Sort(StringComparer.Ordinal);
                foreach (var mid in modIds)
                {
                    var m = mods.GetDict(mid);
                    string mtype = m.GetString("type", "");
                    var md = ModuleDef(mtype);
                    var u = ModuleUsage(s, rid, mid);
                    bool healthy = ModuleHealthy(m);
                    int modP = ModulePower(s, m, md);
                    tot["power"] = tot.GetInt("power") + modP;
                    int mCpu = m.GetInt("cpu", 0);
                    int mRam = m.GetInt("ram", 0);
                    int uCpu = u.GetInt("cpu", 0);
                    int uRam = u.GetInt("ram", 0);
                    if (md.GetString("kind", "") == "compute")
                    {
                        if (healthy)
                        {
                            tot["cpu_total"] = tot.GetInt("cpu_total") + mCpu;
                            tot["ram_total"] = tot.GetInt("ram_total") + mRam;
                        }
                        tot["cpu_used"] = tot.GetInt("cpu_used") + uCpu;
                        tot["ram_used"] = tot.GetInt("ram_used") + uRam;
                        outTargets.Add(new Dictionary<string, object>
                        {
                            ["rack_id"] = rid,
                            ["module_id"] = mid,
                            ["type"] = mtype,
                            ["healthy"] = healthy,
                            ["free_cpu"] = mCpu - uCpu,
                            ["free_ram"] = mRam - uRam,
                            ["cpu"] = mCpu,
                            ["ram"] = mRam,
                        });
                    }
                    string mgen = ModuleGen(m);
                    modsOut.Add(new Dictionary<string, object>
                    {
                        ["id"] = mid,
                        ["type"] = mtype,
                        ["kind"] = md.GetString("kind", ""),
                        ["u"] = m.GetInt("u", 1),
                        ["slot"] = m.GetInt("slot", 0),
                        ["cpu"] = mCpu,
                        ["cpu_used"] = uCpu,
                        ["cpu_max"] = md.GetInt("cpu_max", 0),
                        ["cpu_step"] = md.GetInt("cpu_step", 0),
                        ["cpu_step_cost"] = md.GetInt("cpu_step_cost", 0),
                        ["ram"] = mRam,
                        ["ram_used"] = uRam,
                        ["ram_max"] = md.GetInt("ram_max", 0),
                        ["ram_step"] = md.GetInt("ram_step", 0),
                        ["ram_step_cost"] = md.GetInt("ram_step_cost", 0),
                        ["tb"] = m.GetInt("tb", 0),
                        ["tb_max"] = md.GetInt("tb_max", 0),
                        ["tb_step"] = md.GetInt("tb_step", 0),
                        ["tb_step_cost"] = md.GetInt("tb_step_cost", 0),
                        ["power"] = m.GetBool("power", false),
                        ["fault"] = m.GetBool("fault", false),
                        ["overheat"] = m.GetBool("overheat", false),
                        ["healthy"] = healthy,
                        ["temp"] = m.GetInt("temp", TempAmbient) * 0.01,
                        ["services"] = u["services"],
                        ["gen"] = mgen,
                        ["power_cost"] = modP,
                        ["heat_mult"] = TechEvolution.HeatMultiplierForGen(mgen),
                        ["upgrade_gen"] = UpgradeGenQuote(s, rid, mid),
                    });
                }
                outRacks.Add(new Dictionary<string, object>
                {
                    ["id"] = rid,
                    ["tier"] = rack.GetInt("tier", 0),
                    ["used_u"] = rUsedU,
                    ["max_u"] = rMaxU,
                    ["ups"] = rUps,
                    ["switch"] = rSw,
                    ["nas_tb"] = RackLocalNasTb(s, rid),
                    ["modules"] = modsOut,
                    ["customers"] = CloudDatacenter.CabinetCustomers(s, rid, rack.GetInt("tier", 0)),
                    ["customer_limit"] = CloudDatacenter.CabinetLimit(rack.GetInt("tier", 0)),
                });
            }
            outRacks.Sort((a, b) => string.CompareOrdinal(((Dictionary<string, object>)a).GetString("id", ""), ((Dictionary<string, object>)b).GetString("id", "")));

            var seenKeys = new HashSet<string>();
            var orderedKeys = new List<string>();
            var assignments = book.GetDict("assignments");
            foreach (var sk in ActiveServicesFromSim(s))
                if (seenKeys.Add(sk)) orderedKeys.Add(sk);
            foreach (var sk in assignments.Keys)
                if (seenKeys.Add(sk)) orderedKeys.Add(sk);

            foreach (var sk in orderedKeys)
            {
                string stype = assignments.ContainsKey(sk) ? assignments.GetDict(sk).GetString("service", "") : ServiceBaseType(sk);
                var sd = ServiceDef(stype);
                var h = ServiceHealth(s, sk);
                outServices.Add(new Dictionary<string, object>
                {
                    ["key"] = sk,
                    ["service"] = stype,
                    ["name_tr"] = sd.GetString("name_tr", ""),
                    ["name_en"] = sd.GetString("name_en", ""),
                    ["cpu"] = sd.GetInt("cpu", 0),
                    ["ram"] = sd.GetInt("ram", 0),
                    ["tb"] = sd.GetInt("tb", 0),
                    ["critical"] = sd.GetBool("critical", false),
                    ["assigned"] = h.GetBool("assigned", false),
                    ["healthy"] = h.GetBool("healthy", false),
                    ["rack_id"] = h.GetString("rack_id", ""),
                    ["module_id"] = h.GetString("module_id", ""),
                    ["ups_protected"] = h.GetBool("ups_protected", false),
                    ["reason"] = h.GetString("reason", ""),
                });
            }
            return outDict;
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> raw || raw.IsEmpty()) return false;
            bool hasLast = raw.ContainsKey("last_minute");
            if (raw.Count != 5 + (hasLast ? 1 : 0)) return false;
            if (raw.GetInt("schema", -1) != 1 || !Whole(raw.GetValueOrDefault("next_mod"), 1, MaxModId)) return false;
            if (raw.GetValueOrDefault("noc_installed") is not bool) return false;
            if (hasLast && !Whole(raw["last_minute"], 540, 1200)) return false;
            if (!raw.TryGetValue("racks", out var rObj) || rObj is not Dictionary<string, object> racks) return false;
            if (!raw.TryGetValue("assignments", out var aObj) || aObj is not Dictionary<string, object> assignments) return false;

            var studioItems = state.GetDict("studio").GetDict("items");
            int nextMod = raw.GetInt("next_mod");
            var seenMods = new HashSet<string>();
            var modCpuUsed = new Dictionary<string, int>();
            var modRamUsed = new Dictionary<string, int>();
            var modLookup = new Dictionary<string, Dictionary<string, object>>();
            int totalNasTb = 0;

            foreach (var rkv in racks)
            {
                string rid = rkv.Key;
                if (!studioItems.ContainsKey(rid)) return false;
                var item = studioItems.GetDict(rid);
                if (item.GetString("kind", "") != "rack") return false;
                if (rkv.Value is not Dictionary<string, object> rack || rack.Count != 3) return false;
                if (!Whole(rack.GetValueOrDefault("tier"), 0, 1)) return false;
                int tier = rack.GetInt("tier");
                int studioTier = MathHelpers.Clampi(item.GetInt("tier", 0), 0, 1);
                if (tier > studioTier) return false;
                int expectedMax = RackMaxU(tier);
                if (!Whole(rack.GetValueOrDefault("max_u"), 4, 8) || rack.GetInt("max_u") != expectedMax) return false;
                if (!rack.TryGetValue("modules", out var modsObj) || modsObj is not Dictionary<string, object> mods) return false;

                var occupied = new bool[expectedMax];
                foreach (var mkv in mods)
                {
                    string mid = mkv.Key;
                    if (!mid.StartsWith("m") || !seenMods.Add(mid)) return false;
                    string numStr = mid.Substring(1);
                    if (!int.TryParse(numStr, out int num) || num.ToString() != numStr || num < 1 || num >= nextMod) return false;
                    if (mkv.Value is not Dictionary<string, object> m) return false;
                    bool hasGen = m.ContainsKey("gen");
                    if (m.Count != 10 + (hasGen ? 1 : 0)) return false;
                    if (hasGen && (m["gen"] is not string gs || !TechEvolution.Generations.Contains(gs))) return false;
                    if (m.GetValueOrDefault("type") is not string mtype || !ModuleTypes.Contains(mtype)) return false;
                    var md = ModuleDef(mtype);
                    int expU = md.GetInt("u", 1);
                    if (!Whole(m.GetValueOrDefault("u"), 1, 2) || m.GetInt("u") != expU) return false;
                    if (!Whole(m.GetValueOrDefault("slot"), 0, expectedMax - expU)) return false;
                    int slot = m.GetInt("slot");
                    for (int j = slot; j < slot + expU; j++)
                    {
                        if (occupied[j]) return false;
                        occupied[j] = true;
                    }
                    foreach (var stat in new[] { "cpu", "ram", "tb" })
                    {
                        int bVal = md.GetInt(stat + "_base", 0);
                        int step = md.GetInt(stat + "_step", 0);
                        int cap = md.GetInt(stat + "_max", 0);
                        if (!Whole(m.GetValueOrDefault(stat), bVal, cap)) return false;
                        int val = m.GetInt(stat);
                        if (step == 0 && val != bVal) return false;
                        if (step > 0 && (val - bVal) % step != 0 && val != cap) return false;
                    }
                    foreach (var flag in new[] { "power", "fault", "overheat" })
                        if (m.GetValueOrDefault(flag) is not bool) return false;
                    if (!Whole(m.GetValueOrDefault("temp"), TempMin, TempMax)) return false;
                    if (mtype == "nas_1u") totalNasTb += m.GetInt("tb");
                    string mk = $"{rid}/{mid}";
                    modLookup[mk] = m;
                    modCpuUsed[mk] = 0;
                    modRamUsed[mk] = 0;
                }
            }

            int totalTbUsed = 0;
            foreach (var akv in assignments)
            {
                string skey = akv.Key;
                if (!ValidServiceKey(skey)) return false;
                if (akv.Value is not Dictionary<string, object> a || a.Count != 3) return false;
                if (a.GetValueOrDefault("service") is not string stype || !ServiceTypes.Contains(stype)) return false;
                if (ServiceBaseType(skey) != stype) return false;
                if (a.GetValueOrDefault("rack_id") is not string rid || a.GetValueOrDefault("module_id") is not string mid) return false;
                string mk = $"{rid}/{mid}";
                if (!modLookup.TryGetValue(mk, out var m)) return false;
                if (ModuleDef(m.GetString("type", "")).GetString("kind", "") != "compute") return false;
                var sd = ServiceDef(stype);
                modCpuUsed[mk] += sd.GetInt("cpu", 0);
                modRamUsed[mk] += sd.GetInt("ram", 0);
                totalTbUsed += sd.GetInt("tb", 0);
                if (modCpuUsed[mk] > m.GetInt("cpu") || modRamUsed[mk] > m.GetInt("ram")) return false;
            }
            return totalTbUsed <= totalNasTb;
        }
    }
}
