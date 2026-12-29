using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class RecoveryOps
    {
        private static Dictionary<string, object> _c;
        public static Dictionary<string, object> C
        {
            get
            {
                if (_c == null) _c = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/recovery_catalog.json"));
                return _c;
            }
        }

        // Hooks for unmigrated virtual_lab.gd (wired at Kapı 2 #9)
        public static List<int> VirtualLabOverhead = new List<int> { 0, 0, 0 };
        public static Func<string, object, List<int>> VirtualLabVector = (_, _) => new List<int> { 0, 0, 0 };

        public static Dictionary<string, object> NewData() => new Dictionary<string, object>
        {
            ["tier"] = "local",
            ["records"] = 0,
            ["archive"] = -1,
            ["standby"] = "",
            ["countdown"] = 0,
            ["lost"] = 0,
            ["irrecoverable"] = 0,
            ["downtime"] = 0,
            ["lag"] = 0,
            ["support"] = 0,
            ["db"] = false,
            ["migration"] = null,
        };

        public static Dictionary<string, object> Begin(Dictionary<string, object> lab, bool legacyDb)
        {
            var data = new Dictionary<string, object>();
            foreach (var id in lab.GetDict("vm").Keys)
                data[id] = NewData();
            return new Dictionary<string, object>
            {
                ["data"] = data,
                ["wide"] = false,
                ["legacy_db"] = legacyDb,
                ["spent"] = 0,
                ["last"] = "",
            };
        }

        public static string Destination(Dictionary<string, object> s, Dictionary<string, object> lab, Dictionary<string, object> room, string id, string to)
        {
            if ((to != "annex" && to != "rack") || (to == "rack" && !room.GetBool("rack", false))) return "target";
            if (room.GetString("fault", "") == to) return "offline";
            var sum = new List<int>(VirtualLabOverhead);
            while (sum.Count < 3) sum.Add(0);
            var data = s.GetDict("data");
            var assign = room.GetDict("assign");
            var vm = lab.GetDict("vm");
            foreach (var cust in data.Keys)
            {
                var e = data.GetDict(cust);
                var mig = e.GetValueOrDefault("migration") as Dictionary<string, object>;
                if (cust != id && assign.GetString(cust, "") != to && e.GetString("standby", "") != to && (mig == null || mig.GetString("target", "") != to))
                    continue;
                var quota = VirtualLabVector(cust, vm.GetValueOrDefault(cust));
                for (int i = 0; i < 3; i++) sum[i] += quota[i];
            }
            var hosts = HostRoom.HOSTS.GetList(to);
            string[] errs = { "host_cpu", "host_ram", "host_disk" };
            for (int i = 0; i < 3; i++)
            {
                int cap = i < hosts.Count ? Convert.ToInt32(hosts[i]) : 0;
                if (sum[i] > cap) return errs[i];
            }
            return "";
        }

        public static int Pool(Dictionary<string, object> s, Dictionary<string, object> lab, string p, string omit = "")
        {
            int n = 0;
            var data = s.GetDict("data");
            var vm = lab.GetDict("vm");
            foreach (var id in data.Keys)
            {
                var e = data.GetDict(id);
                if (id != omit && (p == "block" ? e.GetString("tier", "") == "block" : e.GetInt("archive", -1) >= 0))
                    n += VirtualLabVector(id, vm.GetValueOrDefault(id))[2];
            }
            return n;
        }

        public static int Price(Dictionary<string, object> s, string job)
        {
            return job switch
            {
                "block" => C.GetInt("block_cost", 0),
                "backup" => C.GetInt("archive_cost", 0),
                "standby" => C.GetInt("standby_cost", 0),
                "wide" => C.GetDict("link").GetInt("install", 0),
                "db" => s.GetBool("legacy_db", false) ? C.GetDict("db").GetInt("existing_install", 0) : C.GetDict("db").GetInt("install", 0),
                _ => 0,
            };
        }

        public static string Role(string job)
        {
            return job switch
            {
                "wide" => "network",
                "move" or "standby" => "virtualization",
                "db" => "software",
                _ => "system",
            };
        }

        public static string Reason(Dictionary<string, object> s, Dictionary<string, object> lab, Dictionary<string, object> room, string actorRole, string[] p, int cash)
        {
            if (p.Length < 4) return "unknown";
            string id = p[2];
            string job = p[3];
            if (job != "block" && job != "backup" && job != "restore" && job != "standby" && job != "move" && job != "wide" && job != "db" && job != "loss")
                return "unknown";
            var data = s.GetDict("data");
            if (!data.ContainsKey(id)) return "unknown";
            if (actorRole != Role(job)) return "expert";
            var e = data.GetDict(id);
            if (cash < Price(s, job)) return "cash";
            if (job == "wide") return s.GetBool("wide", false) ? "already" : "";
            var vm = lab.GetDict("vm");
            var assign = room.GetDict("assign");
            string fault = room.GetString("fault", "");
            int records = e.GetInt("records", 0);
            int lost = e.GetInt("lost", 0);

            if (job == "backup" && (lost > 0 || records == 0)) return "data_missing";
            if (job == "backup" && Pool(s, lab, "archive", id) + VirtualLabVector(id, vm.GetValueOrDefault(id))[2] > C.GetInt("archive_gb", 0)) return "archive_full";
            if (job == "restore")
            {
                if (e.GetInt("archive", -1) < 0) return "no_backup";
                if (lost == 0) return "no_loss";
                if (assign.GetString(id, "") == fault) return "offline";
            }
            if (job == "loss" && (lost > 0 || records == 0)) return "data_missing";
            if (job == "block")
            {
                if (e.GetString("tier", "") == "block") return "already";
                if (Pool(s, lab, "block", id) + VirtualLabVector(id, vm.GetValueOrDefault(id))[2] > C.GetInt("block_gb", 0)) return "block_full";
            }
            if (job == "db" && e.GetBool("db", false)) return "already";
            if ((job == "backup" || job == "block" || job == "db") && assign.GetString(id, "") == fault) return "offline";
            if (job == "move" || job == "standby")
            {
                if (p.Length != 5 || p[4] == assign.GetString(id, "") || e.GetValueOrDefault("migration") != null) return "target";
                if (job == "standby" && e.GetString("standby", "") == p[4]) return "already";
                if (job == "move" && (lost > 0 || assign.GetString(id, "") == fault)) return "data_missing";
                return Destination(s, lab, room, id, p[4]);
            }
            return "";
        }

        public static int RecurringNew(string job)
        {
            return job == "wide" ? C.GetDict("link").GetInt("hourly", 0) : (job == "db" ? C.GetDict("db").GetInt("hourly", 0) : 0);
        }

        public static int Recurring(Dictionary<string, object> s)
        {
            var data = s.GetDict("data");
            if (s.GetBool("market_enabled", false) && data.IsEmpty()) return 0;
            int cost = s.GetBool("wide", false) ? C.GetDict("link").GetInt("hourly", 0) : 0;
            int dbHourly = C.GetDict("db").GetInt("hourly", 0);
            foreach (var obj in data.Values)
                if (obj is Dictionary<string, object> e && e.GetBool("db", false)) cost += dbHourly;
            return cost;
        }

        public static void Execute(Dictionary<string, object> s, Dictionary<string, object> room, string[] p)
        {
            string id = p[2];
            var e = s.GetDict("data").GetDict(id);
            string job = p[3];
            switch (job)
            {
                case "block": e["tier"] = "block"; break;
                case "backup": e["archive"] = e.GetInt("records", 0); break;
                case "restore":
                {
                    int archive = e.GetInt("archive", 0);
                    int lost = e.GetInt("lost", 0);
                    e["irrecoverable"] = e.GetInt("irrecoverable", 0) + Math.Max(0, lost - archive);
                    e["records"] = archive;
                    e["lost"] = 0;
                    break;
                }
                case "loss":
                    e["lost"] = e.GetInt("records", 0);
                    e["records"] = 0;
                    break;
                case "standby": e["standby"] = p[4]; break;
                case "move":
                    e["migration"] = new Dictionary<string, object>
                    {
                        ["target"] = p[4],
                        ["left"] = C.GetInt("migration_hours", 1),
                    };
                    break;
                case "wide": s["wide"] = true; break;
                case "db": e["db"] = true; break;
            }
            s["last"] = job;
        }

        public static void PreStep(Dictionary<string, object> s, Dictionary<string, object> lab, Dictionary<string, object> room)
        {
            var data = s.GetDict("data");
            var assign = room.GetDict("assign");
            string fault = room.GetString("fault", "");
            int failoverHours = C.GetInt("failover_hours", 1);
            foreach (var id in data.Keys)
            {
                var e = data.GetDict(id);
                string standby = e.GetString("standby", "");
                if (assign.GetString(id, "") != fault)
                {
                    e["countdown"] = 0;
                }
                else if (standby != "" && Destination(s, lab, room, id, standby) == "")
                {
                    int cd = e.GetInt("countdown", 0);
                    if (cd >= failoverHours)
                    {
                        assign[id] = standby;
                        e["standby"] = "";
                        e["countdown"] = 0;
                        s["last"] = "failover";
                    }
                    else
                    {
                        e["countdown"] = cd + 1;
                    }
                }
            }
        }

        public static void PostStep(Dictionary<string, object> s, Dictionary<string, object> lab, Dictionary<string, object> room, Dictionary<string, object> before)
        {
            var link = C.GetDict("link");
            int budget = s.GetBool("wide", false) ? link.GetInt("wide", 0) : link.GetInt("basic", 0);
            int h = MathHelpers.PosMod(room.GetInt("hour", 0) - 1, 24);
            var data = s.GetDict("data");
            var order = new List<string>(data.Keys);
            order.Sort(StringComparer.Ordinal);
            var service = room.GetDict("service");
            var assign = room.GetDict("assign");
            string fault = room.GetString("fault", "");
            var served = lab.GetDict("served");
            if (!lab.ContainsKey("served")) lab["served"] = served;
            var dbCfg = C.GetDict("db");

            foreach (var id in order)
            {
                var e = data.GetDict(id);
                int prev = before.GetInt(id, 0);
                int gain = service.GetInt(id, 0) - prev;
                if (e.GetInt("lost", 0) > 0) gain = 0;
                int bw = 1 + Convert.ToInt32(HostRoom.Demand(id, h)[0]);
                if (gain > 0)
                {
                    int supplied = Math.Min(bw, budget);
                    budget -= supplied;
                    if (supplied < bw) e["lag"] = e.GetInt("lag", 0) + 1;
                    gain = (int)Math.Floor((double)gain * supplied / bw);
                }
                service[id] = prev + gain;
                if (gain == 0) e["downtime"] = e.GetInt("downtime", 0) + 1;
                else e["records"] = e.GetInt("records", 0) + ((e.GetString("tier", "") == "block" && gain == 100) ? 2 : 1);
                if (gain < 100)
                    e["support"] = e.GetInt("support", 0) + (e.GetBool("db", false) ? dbCfg.GetInt("support_managed", 0) : dbCfg.GetInt("support_manual", 0));
                served[id] = served.GetInt(id, 0) + gain;

                if (e.GetValueOrDefault("migration") is Dictionary<string, object> mig)
                {
                    string to = mig.GetString("target", "");
                    if (e.GetInt("lost", 0) == 0 && assign.GetString(id, "") != fault && Destination(s, lab, room, id, to) == "")
                    {
                        int left = mig.GetInt("left", 0) - 1;
                        mig["left"] = left;
                        if (left <= 0)
                        {
                            assign[id] = to;
                            if (e.GetString("standby", "") == to) e["standby"] = "";
                            e["migration"] = null;
                            s["last"] = "moved";
                        }
                    }
                    else
                    {
                        e["migration"] = null;
                        s["last"] = "blocked_move";
                    }
                }
            }
        }
    }
}
