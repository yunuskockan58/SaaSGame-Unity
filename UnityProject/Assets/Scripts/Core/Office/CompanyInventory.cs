using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class CompanyInventory
    {
        public static readonly List<string> Ops = new List<string> { "store", "install", "upgrade", "sell", "stock", "event_stock" };
        public static readonly List<string> Mounted = new List<string> { "pc", "chair", "monitor", "headset", "lamp" };
        public static readonly List<string> Tradable = new List<string> { "desk", "pc", "chair", "monitor", "headset", "lamp", "floor_lamp", "wall_lamp", "plant", "coffee", "rack", "ac", "sofa", "snack", "meeting", "project_board", "ops_kiosk", "painting", "rug", "bookshelf", "kitchen", "toilet" };
        public static readonly int MaxDay = 1000001;
        public static int MAX_DAY => MaxDay;
        public static readonly int MaxTicks = 2000000000;

        public static bool IsOp(string op)
        {
            return Ops.Contains(op);
        }

        public static bool Portable(Dictionary<string, object> d, string id)
        {
            var pool = d.GetDict("items", new Dictionary<string, object>());
            if (!pool.ContainsKey(id))
            {
                pool = d.GetDict("depot", new Dictionary<string, object>());
            }
            return _PlayerId(id) && pool.ContainsKey(id) && Tradable.Contains(pool[id].GetString("kind", ""));
        }

        public static bool PlayerId(string id) => _PlayerId(id);

        private static bool _PlayerId(string id)
        {
            return id.Length >= 2 && id.StartsWith("i") && int.TryParse(id.Substring(1), out int num) && num > 0 && id == $"i{num}";
        }

        public static bool IntOk(object v, int lo, int hi) => _IntOk(v, lo, hi);

        private static bool _IntOk(object v, int lo, int hi)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && d >= lo && d <= hi && Math.Floor(d) == d;
        }

        private static readonly Dictionary<string, object> _OpenCatalog = JsonHelper.ParseDict(JsonHelper.ReadDataFile("Data/open_company_catalog.json"));
        private static int _CompanyHours()
        {
            return _OpenCatalog.GetInt("hours", 0);
        }

        public static int Day(Dictionary<string, object> sim)
        {
            var officeDay = sim.GetDict("office").GetInt("day", sim.GetInt("day", 0)) + (sim.GetInt("phase", 0) == 7 && sim.GetDict("office").GetDouble("minute", 0) >= 1440.0 ? 1 : 0);
            var baseDay = Math.Max(1, Math.Max(sim.GetInt("day", 0), Math.Max(officeDay, sim.GetDict("calendar_archive").GetInt("last_day", 1))));
            if (sim.GetInt("phase", 0) <= 9)
            {
                return baseDay;
            }
            var hours = sim.GetDict("hosts").GetInt("hour", 0) + sim.GetDict("continued").GetInt("period", 0) * _CompanyHours() + sim.GetDict("continued").GetInt("elapsed", 0) - sim.GetDict("continued").GetInt("hybrid_hours", 0);
            return baseDay + Math.Max(0, hours) / 24;
        }

        public static int Epoch(Dictionary<string, object> sim)
        {
            var archive = sim.Get("asset_usage_archive");
            if (archive is Dictionary<string, object> dict)
            {
                return sim.GetDict("office").GetInt("part_epoch", dict.GetInt("@epoch", Day(sim)));
            }
            return sim.GetDict("office").GetInt("part_epoch", Day(sim));
        }

        public static void AdoptLegacy(Dictionary<string, object> sim)
        {
            if (sim.GetDict("office").ContainsKey("part_epoch"))
            {
                return;
            }
            var archive = sim.Get("asset_usage_archive");
            if (archive is Dictionary<string, object> dict && dict.ContainsKey("@epoch"))
            {
                return;
            }
            var metadata = sim.GetDict("studio").GetDict("asset_meta", new Dictionary<string, object>());
            foreach (var id in sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).Keys)
            {
                if (!metadata.ContainsKey(id) && Portable(sim.GetDict("studio"), id))
                {
                    if (sim.GetInt("phase", 0) <= 9 && !sim.GetDict("office").IsEmpty())
                    {
                        sim.GetDict("office")["part_epoch"] = Day(sim);
                    }
                    else if (archive is Dictionary<string, object>)
                    {
                        ((Dictionary<string, object>)archive)["@epoch"] = Day(sim);
                    }
                    return;
                }
            }
        }

        public static void RegisterNew(Dictionary<string, object> d, string id, int price, int bought)
        {
            if (!Portable(d, id) || d.GetDict("asset_meta", new Dictionary<string, object>()).ContainsKey(id))
            {
                return;
            }
            if (!d.ContainsKey("asset_meta"))
            {
                d["asset_meta"] = new Dictionary<string, object>();
            }
            ((Dictionary<string, object>)d["asset_meta"])[id] = new Dictionary<string, object> { { "purchase_price", price }, { "acquired_day", bought } };
        }

        public static void Forget(Dictionary<string, object> d, string id)
        {
            if (d.ContainsKey("asset_meta"))
            {
                ((Dictionary<string, object>)d["asset_meta"]).Remove(id);
                if (((Dictionary<string, object>)d["asset_meta"]).Count == 0)
                {
                    d.Remove("asset_meta");
                }
            }
        }

        public static Dictionary<string, object> _Origin(Dictionary<string, object> d, string id, int today)
        {
            var stored = d.GetDict("asset_meta", new Dictionary<string, object>()).GetDict(id, new Dictionary<string, object>());
            if (stored.Count > 0)
            {
                return stored;
            }
            var wanted = int.Parse(id.Substring(1));
            var next = 1;
            foreach (var a in d.GetList("log", new List<object>()))
            {
                if (a is not Dictionary<string, object> logEntry || logEntry.GetString("op", "") != "put")
                {
                    continue;
                }
                var bundle = new List<List<object>> { new List<object> { logEntry.GetString("kind", ""), logEntry.GetInt("tier", 0) } };
                if (logEntry.ContainsKey("pc_tier"))
                {
                    bundle.Add(new List<object> { "pc", logEntry.GetInt("pc_tier", 0) });
                    foreach (var k in StudioLayout.Accessories)
                    {
                        if (logEntry.GetDict("parts", new Dictionary<string, object>()).ContainsKey(k))
                        {
                            bundle.Add(new List<object> { k, logEntry.GetDict("parts", new Dictionary<string, object>())[k] });
                        }
                    }
                }
                if (wanted >= next && wanted < next + bundle.Count)
                {
                    var entry = bundle[wanted - next];
                    return new Dictionary<string, object> { { "purchase_price", StudioLayout.Price((string)entry[0], Convert.ToInt32(entry[1])) }, { "acquired_day", logEntry.GetInt("day", today) } };
                }
                next += bundle.Count;
            }
            return new Dictionary<string, object> { { "purchase_price", 0 }, { "acquired_day", today } };
        }

        public static int Snapshot(Dictionary<string, object> sim, string id)
        {
            var archive = sim.Get("asset_usage_archive");
            var archived = archive is Dictionary<string, object> dict ? dict.GetDouble(id, 0.0) : 0.0;
            return MathHelpers.Clampi((int)Math.Floor(Math.Max(sim.GetDict("office").GetDict("part_minutes", new Dictionary<string, object>()).GetDouble(id, 0.0), archived) * 4.0 + 1e-7), 0, MaxTicks);
        }

        public static float ConditionOf(Dictionary<string, object> sim, string id)
        {
            if (sim == null || !Portable(sim.GetDict("studio"), id))
            {
                return 100.0f;
            }
            var ticks = Snapshot(sim, id);
            var healthBp = MathHelpers.Clampi(10000 - (int)Math.Floor(ticks * 100.0 / 1920.0), 0, 10000);
            return healthBp / 100.0f;
        }

        public static void ResetWear(Dictionary<string, object> sim, string id)
        {
            if (sim == null)
            {
                return;
            }
            if (sim.GetDict("office").ContainsKey("part_minutes") && sim.GetDict("office").Get("part_minutes") is Dictionary<string, object> partMinutes)
            {
                partMinutes.Remove(id);
                if (partMinutes.Count == 0)
                {
                    sim.GetDict("office").Remove("part_minutes");
                }
            }
            var archive = sim.Get("asset_usage_archive");
            if (archive is Dictionary<string, object> dict && dict.ContainsKey(id))
            {
                dict.Remove(id);
            }
        }

        public static bool ValidMeter(object raw, bool archive = false)
        {
            if (!(raw is Dictionary<string, object> dict) || dict.Count > 96000)
            {
                return false;
            }
            foreach (var id in dict.Keys)
            {
                var v = dict[id];
                if (archive && id == "@epoch" && _IntOk(v, 1, MaxDay))
                {
                    continue;
                }
                if (!(id is string) || !_PlayerId(id) || !(v is float || v is double || v is int || v is long) || !double.IsFinite(Convert.ToDouble(v)) || Convert.ToDouble(v) < 0 || Convert.ToDouble(v) > MaxTicks / 4.0)
                {
                    return false;
                }
            }
            return true;
        }

        public static void Credit(Dictionary<string, object> sim, string id, double minutes) => _Credit(sim, id, minutes);

        private static void _Credit(Dictionary<string, object> sim, string id, double minutes)
        {
            var live = sim.GetDict("office").GetDict("part_minutes", new Dictionary<string, object>()).GetDouble(id, 0.0);
            var total = Math.Min(MaxTicks / 4.0, Math.Max(live, sim.Get("asset_usage_archive") is Dictionary<string, object> dict ? dict.GetDouble(id, 0.0) : 0.0) + minutes);
            if (sim.GetInt("phase", 0) > 9)
            {
                if (sim.Get("asset_usage_archive") is Dictionary<string, object> archive)
                {
                    archive[id] = total;
                }
            }
            else
            {
                if (!sim.GetDict("office").ContainsKey("part_minutes"))
                {
                    sim.GetDict("office")["part_minutes"] = new Dictionary<string, object>();
                }
                ((Dictionary<string, object>)sim.GetDict("office")["part_minutes"])[id] = total;
            }
        }

        public static void RecordUse(Dictionary<string, object> sim, string deskId, double minutes)
        {
            if (minutes <= 0 || !double.IsFinite(minutes) || !sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).ContainsKey(deskId))
            {
                return;
            }
            var station = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>())[deskId] as Dictionary<string, object>;
            if (station.GetString("kind", "") != "desk")
            {
                return;
            }
            if (Portable(sim.GetDict("studio"), deskId))
            {
                _Credit(sim, deskId, minutes);
            }
            foreach (var id in sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).Keys)
            {
                var part = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>())[id] as Dictionary<string, object>;
                if (part.GetString("desk", "") == deskId && Mounted.Contains(part.GetString("kind", "")) && Portable(sim.GetDict("studio"), id))
                {
                    _Credit(sim, id, minutes);
                }
                if (part.GetString("kind", "") == "plant" && Portable(sim.GetDict("studio"), id))
                {
                    var dx = part.GetDict("pos", new Dictionary<string, object>()).GetInt("X", 0) - station.GetDict("pos", new Dictionary<string, object>()).GetInt("X", 0);
                    var dy = part.GetDict("pos", new Dictionary<string, object>()).GetInt("Y", 0) - station.GetDict("pos", new Dictionary<string, object>()).GetInt("Y", 0);
                    if (dx * dx + dy * dy <= 9)
                    {
                        _Credit(sim, id, minutes);
                    }
                }
            }
        }

        public static void RecordUtilities(Dictionary<string, object> sim, double minutes)
        {
            if (minutes <= 0 || !double.IsFinite(minutes))
            {
                return;
            }
            var connections = sim.GetDict("hosts").GetDict("plant", new Dictionary<string, object>());
            foreach (var id in sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).Keys)
            {
                var e = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>())[id] as Dictionary<string, object>;
                var logical = e.GetString("kind", "") != "rack" ? "" : (id == connections.GetString("annex", "-") ? "annex" : (id == connections.GetString("rack", "-") ? "rack" : ""));
                var cloudRack = sim.GetInt("phase", 0) == 8 && sim.GetBool("product", false) && e.GetString("kind", "") == "rack" && e.GetBool("power", true) && !e.GetBool("fault", false)
                    && Sim.ModularRacks.FilledU(sim, id) > 0;
                if (cloudRack || (e.GetString("kind", "") == "ac" && e.GetBool("power", true) && !e.GetBool("fault", false)) || (logical != "" && logical != sim.GetDict("hosts").GetString("fault", "")))
                {
                    if (Portable(sim.GetDict("studio"), id))
                    {
                        _Credit(sim, id, minutes);
                    }
                }
            }
        }

        public static void RecordTechnicalHour(Dictionary<string, object> sim)
        {
            var workers = sim.GetDict("team").GetDict("staff", new Dictionary<string, object>());
            var used = new Dictionary<string, bool>();
            foreach (var worker in sim.GetDict("team").GetDict("last", new Dictionary<string, object>()).Keys)
            {
                if (sim.GetDict("team").GetDict("last", new Dictionary<string, object>()).GetInt(worker, 0) > 0 && workers.ContainsKey(worker) && workers[worker].ContainsKey("personal"))
                {
                    used[workers[worker].GetString("personal", "")] = true;
                }
            }
            foreach (var key in sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).Keys)
            {
                var e = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>())[key] as Dictionary<string, object>;
                if (e.GetString("kind", "") == "desk" && used.ContainsKey(e.GetString("worker", "")))
                {
                    RecordUse(sim, key, 60.0);
                }
            }
            RecordUtilities(sim, 60.0);
        }

        public static void SocialUse(Dictionary<string, object> sim, string id, double minutes)
        {
            if (!double.IsFinite(minutes) || minutes <= 0.0 || !Portable(sim.GetDict("studio"), id))
            {
                return;
            }
            var item = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).GetDict(id, new Dictionary<string, object>());
            if (StudioNavigation.SocialKind(item.GetString("kind", "")))
            {
                _Credit(sim, id, minutes);
            }
        }

        public static void CupUsed(Dictionary<string, object> sim, string id)
        {
            var item = sim.GetDict("studio").GetDict("items", new Dictionary<string, object>()).GetDict(id, new Dictionary<string, object>());
            if (Portable(sim.GetDict("studio"), id) && item.GetString("kind", "") == "coffee")
            {
                _Credit(sim, id, 4.0);
            }
        }

        public static Dictionary<string, object> Quote(Dictionary<string, object> sim, string id)
        {
            return QuoteAt(sim.GetDict("studio"), id, Day(sim), Snapshot(sim, id), Epoch(sim));
        }

        public static Dictionary<string, object> QuoteAt(Dictionary<string, object> d, string id, int today, int ticks, int baseline = -1)
        {
            if (!Portable(d, id))
            {
                return new Dictionary<string, object>();
            }
            var item = d.GetDict("depot", new Dictionary<string, object>()).GetDict(id, d.GetDict("items", new Dictionary<string, object>()).GetDict(id, new Dictionary<string, object>()));
            var m = _Origin(d, id, baseline < 1 ? today : baseline);
            var age = Math.Max(0, today - m.GetInt("acquired_day", 0));
            var tech = Math.Min(60, (int)Math.Floor(age / 10.0));
            var healthBp = MathHelpers.Clampi(10000 - (int)Math.Floor(ticks * 100.0 / 1920.0), 0, 10000);
            var dollars = (int)((long)m.GetInt("purchase_price", 0) * 70L * healthBp * (100 - tech) / 100000000L);
            return new Dictionary<string, object>
            {
                { "kind", item.GetString("kind", "") },
                { "tier", item.GetInt("tier", 0) },
                { "purchase_price", (int)m.GetInt("purchase_price", 0) },
                { "acquired_day", (int)m.GetInt("acquired_day", 0) },
                { "age_days", age },
                { "condition", healthBp / 100.0f },
                { "obsolescence", tech },
                { "proceeds", dollars }
            };
        }

        public static int Amount(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (a.GetString("op", "") == "stock" || a.GetString("op", "") == "event_stock")
            {
                if (a.GetString("op", "") == "event_stock")
                {
                    return (int)Math.Round(StudioLayout.Price("monitor", 1) * 0.7);
                }
                return StudioLayout.Price(a.GetString("kind", ""), a.GetInt("tier", 0));
            }
            if (a.GetString("op", "") != "sell")
            {
                return 0;
            }
            var proceeds = QuoteAt(d, a.GetString("id", ""), a.GetInt("day", 1), a.GetInt("use", 0), a.GetInt("legacy_day", a.GetInt("day", 1))).GetInt("proceeds", 0);
            return -proceeds;
        }

        private static string _OnDesk(Dictionary<string, object> d, string desk, string kind)
        {
            foreach (var id in d.GetDict("items", new Dictionary<string, object>()).Keys)
            {
                var e = d.GetDict("items", new Dictionary<string, object>())[id] as Dictionary<string, object>;
                if (e.GetString("kind", "") == kind && e.GetString("desk", "") == desk)
                {
                    return id;
                }
            }
            return "";
        }

        private static bool _Position(object raw)
        {
            if (!(raw is List<object> list) || list.Count != 2)
            {
                return false;
            }
            return _IntOk(list[0], 0, 20) && _IntOk(list[1], -9, 20);
        }

        private static Dictionary<string, object> _Target(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var e = ((Dictionary<string, object>)d["depot"])[a.GetString("id", "")].Duplicate(true) as Dictionary<string, object>;
            if (e.GetString("kind", "") == "desk" && a.GetString("op", "") == "upgrade")
            {
                var old = d.GetDict("items", new Dictionary<string, object>())[a.GetString("desk", "")] as Dictionary<string, object>;
                e["pos"] = new List<object>(old.GetList("pos"));
                e["rot"] = old.GetInt("rot", 0);
                e["desk"] = "";
                if (old.ContainsKey("front_legacy"))
                {
                    e["front_legacy"] = old["front_legacy"];
                }
                if (old.ContainsKey("worker"))
                {
                    e["worker"] = old["worker"];
                }
            }
            else if (Mounted.Contains(e.GetString("kind", "")))
            {
                var desk = d.GetDict("items", new Dictionary<string, object>())[a.GetString("desk", "")] as Dictionary<string, object>;
                e["pos"] = new List<object>(desk.GetList("pos"));
                e["rot"] = desk.GetInt("rot", 0);
                e["desk"] = a.GetString("desk", "");
            }
            else
            {
                e["pos"] = ((List<object>)a["pos"]).Duplicate(true);
                e["rot"] = Convert.ToInt32(a["rot"]);
                e["desk"] = "";
            }
            if (new List<string> { "rack", "ac" }.Contains(e.GetString("kind", "")))
            {
                StudioLayout.SetupEquipment(d, e, a.ContainsKey("freeform"), ((Dictionary<string, object>)d["depot"])[a.GetString("id", "")] as Dictionary<string, object>);
            }
            return e;
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var id = a.GetString("id", "");
            if (!_IntOk(a.Get("day", 1), 1, MaxDay) || !_IntOk(a.Get("use", 0), 0, MaxTicks))
            {
                return "unknown";
            }
            if (a.ContainsKey("legacy_day") && !_IntOk(a.Get("legacy_day"), 1, a.GetInt("day", 1)))
            {
                return "unknown";
            }
            if (a.GetString("op", "") == "stock" || a.GetString("op", "") == "event_stock")
            {
                if (a.GetString("op", "") == "event_stock" && (a.GetString("kind", "") != "monitor" || a.GetInt("tier", 0) != 1))
                {
                    return "unknown";
                }
                if (!(a.Get("kind") is string) || !Tradable.Contains(a.GetString("kind", "")) || a.ContainsKey("id"))
                {
                    return "unknown";
                }
                if (!_IntOk(a.Get("tier", 0), 0, StudioLayout.C.GetDict("assets").GetDict(a.GetString("kind", "")).GetList("upgrades", new List<object>()).Count))
                {
                    return "unknown";
                }
                return Amount(d, a) <= cash ? "" : "cash";
            }
            if (!Portable(d, id))
            {
                return d.GetDict("items", new Dictionary<string, object>()).ContainsKey(id) ? "owned_fixture" : "unknown";
            }
            if (a.GetString("op", "") == "store")
            {
                if (!d.GetDict("items", new Dictionary<string, object>()).ContainsKey(id))
                {
                    return "unknown";
                }
                var e = d.GetDict("items", new Dictionary<string, object>())[id] as Dictionary<string, object>;
                if (e.GetString("kind", "") == "desk")
                {
                    if (HybridDesk.Reserved(d, id))
                    {
                        return "unassign";
                    }
                    foreach (var partId in d.GetDict("items", new Dictionary<string, object>()).Keys)
                    {
                        var part = d.GetDict("items", new Dictionary<string, object>())[partId] as Dictionary<string, object>;
                        if (part.GetString("desk", "") == id && !Portable(d, partId))
                        {
                            return "owned_fixture";
                        }
                    }
                }
                if (e.GetString("kind", "") == "pc" && HybridDesk.Reserved(d, e.GetString("desk", "")))
                {
                    return "unassign";
                }
                return "";
            }
            if (!d.GetDict("depot", new Dictionary<string, object>()).ContainsKey(id))
            {
                return "unknown";
            }
            if (a.GetString("op", "") == "sell")
            {
                return "";
            }
            var kind = d.GetDict("depot", new Dictionary<string, object>())[id].GetString("kind", "");
            var trial = d.Duplicate(true) as Dictionary<string, object>;
            trial["items"] = d.GetDict("items", new Dictionary<string, object>()).Duplicate(true);
            if (kind == "desk" && a.GetString("op", "") == "upgrade")
            {
                if (!(a.Get("desk") is string) || trial.GetDict("items", new Dictionary<string, object>()).GetDict(a.GetString("desk", ""), new Dictionary<string, object>()).GetString("kind", "") != "desk")
                {
                    return "needs_desk";
                }
                if (!Portable(d, a.GetString("desk", "")))
                {
                    return "owned_fixture";
                }
                if (d.GetDict("depot", new Dictionary<string, object>())[id].GetInt("tier", 0) <= trial.GetDict("items", new Dictionary<string, object>())[a.GetString("desk", "")].GetInt("tier", 0))
                {
                    return "tier_upgrade";
                }
                trial.GetDict("items", new Dictionary<string, object>()).Remove(a.GetString("desk", ""));
            }
            else if (Mounted.Contains(kind))
            {
                if (!(a.Get("desk") is string) || trial.GetDict("items", new Dictionary<string, object>()).GetDict(a.GetString("desk", ""), new Dictionary<string, object>()).GetString("kind", "") != "desk")
                {
                    return "needs_desk";
                }
                var oldId = _OnDesk(d, a.GetString("desk", ""), kind);
                if (a.GetString("op", "") == "upgrade")
                {
                    if (oldId == "" || !Portable(d, oldId))
                    {
                        return oldId != "" ? "owned_fixture" : "needs_desk";
                    }
                    if (d.GetDict("depot", new Dictionary<string, object>())[id].GetInt("tier", 0) <= d.GetDict("items", new Dictionary<string, object>())[oldId].GetInt("tier", 0))
                    {
                        return "tier_upgrade";
                    }
                    trial.GetDict("items", new Dictionary<string, object>()).Remove(oldId);
                }
                else if (oldId != "")
                {
                    return "occupied";
                }
            }
            else
            {
                if (a.GetString("op", "") == "upgrade")
                {
                    return "needs_desk";
                }
                if ((!_Position(a.Get("pos")) && !StudioLayout.WingPos(d, a.Get("pos")) && !StudioLayout.PlotPos(d, a.Get("pos"))) || !_IntOk(a.Get("rot"), 0, 3))
                {
                    return "bounds";
                }
            }
            var target = _Target(d, a);
            if (EquipmentRules.RequiresWallMount(kind, target.GetInt("tier", 0)) && EquipmentRules.WallSide(d, target) == Int2.Zero) return "needs_wall";
            return StudioLayout.ItemReason(trial, target, id);
        }

        private static void _StoreOne(Dictionary<string, object> d, string id, int today)
        {
            var m = _Origin(d, id, today);
            RegisterNew(d, id, m.GetInt("purchase_price", 0), m.GetInt("acquired_day", 0));
            var part = d.GetDict("items", new Dictionary<string, object>())[id].Duplicate(true) as Dictionary<string, object>;
            foreach (var key in new List<string> { "desk", "pos", "rot", "worker", "front_legacy" })
            {
                part.Remove(key);
            }
            if (!d.ContainsKey("depot"))
            {
                d["depot"] = new Dictionary<string, object>();
            }
            ((Dictionary<string, object>)d["depot"])[id] = part;
            d.GetDict("items", new Dictionary<string, object>()).Remove(id);
        }

        public static void Mutate(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var id = a.GetString("id", "");
            var today = a.GetInt("day", 1);
            var baseline = a.GetInt("legacy_day", today);
            switch (a.GetString("op", ""))
            {
                case "stock":
                case "event_stock":
                    id = $"i{d.GetInt("next", 0)}";
                    d["next"] = d.GetInt("next", 0) + 1;
                    if (!d.ContainsKey("depot"))
                    {
                        d["depot"] = new Dictionary<string, object>();
                    }
                    var part = new Dictionary<string, object> { { "kind", a.GetString("kind", "") }, { "power", true }, { "fault", false } };
                    if (a.GetInt("tier", 0) > 0)
                    {
                        part["tier"] = a.GetInt("tier", 0);
                    }
                    ((Dictionary<string, object>)d["depot"])[id] = part;
                    RegisterNew(d, id, Amount(d, a), today);
                    break;
                case "store":
                    if (d.GetDict("items", new Dictionary<string, object>())[id].GetString("kind", "") == "desk")
                    {
                        foreach (var k in d.GetDict("items", new Dictionary<string, object>()).Keys)
                        {
                            var item = d.GetDict("items", new Dictionary<string, object>())[k] as Dictionary<string, object>;
                            if (item.GetString("desk", "") == id)
                            {
                                _StoreOne(d, k, baseline);
                            }
                        }
                    }
                    _StoreOne(d, id, baseline);
                    break;
                case "install":
                case "upgrade":
                    var target = _Target(d, a);
                    if (a.GetString("op", "") == "upgrade")
                    {
                        if (target.GetString("kind", "") == "desk")
                        {
                            HybridDesk.ReplaceDesk(d, a.GetString("desk", ""), id);
                            foreach (var child in d.GetDict("items", new Dictionary<string, object>()).Values)
                            {
                                var item = child as Dictionary<string, object>;
                                if (item.GetString("desk", "") == a.GetString("desk", ""))
                                {
                                    item["desk"] = id;
                                }
                            }
                            _StoreOne(d, a.GetString("desk", ""), baseline);
                        }
                        else
                        {
                            _StoreOne(d, _OnDesk(d, a.GetString("desk", ""), target.GetString("kind", "")), baseline);
                        }
                    }
                    d.GetDict("depot", new Dictionary<string, object>()).Remove(id);
                    d.GetDict("items", new Dictionary<string, object>())[id] = target;
                    break;
                case "sell":
                    d.GetDict("depot", new Dictionary<string, object>()).Remove(id);
                    Forget(d, id);
                    break;
            }
            if (d.ContainsKey("depot") && ((Dictionary<string, object>)d["depot"]).Count == 0)
            {
                d.Remove("depot");
            }
        }
    }
}
