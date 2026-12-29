using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Office
{
    public class EquipmentMaintenance
    {
        public static readonly List<string> KINDS = new List<string> { "pc", "rack", "ac" };
        public static readonly double HEALTHY_MIN = 60.0;
        public static readonly double FAULT_THRESHOLD = 25.0;
        public static readonly double SERVICE_MAX = 85.0;
        public static readonly double WORN_PC_FACTOR = 0.80;
        public static readonly double FAULT_PC_FACTOR = 0.25;
        public static readonly double WORN_RACK_FACTOR = 0.75;
        public static readonly double WORN_AC_FACTOR = 0.70;
        public static readonly double MAINTENANCE_RATE = 0.10;
        public static readonly double REPAIR_RATE = 0.20;

        public static bool IsTracked(string kind)
        {
            return KINDS.Contains(kind);
        }

        public static double Condition(Dictionary<string, object> sim, string id)
        {
            return CompanyInventory.ConditionOf(sim, id);
        }

        private static Dictionary<string, object> ItemOf(Dictionary<string, object> sim, string id)
        {
            if (sim == null || !(sim["studio"] is Dictionary<string, object> studio))
            {
                return new Dictionary<string, object>();
            }
            return studio.GetDict("items").GetDict(id);
        }

        public static bool IsItemFaulted(Dictionary<string, object> sim, string id, Dictionary<string, object> item)
        {
            if (item.GetBool("fault", false))
            {
                return true;
            }
            if (sim == null || !IsTracked(item.GetString("kind", "")))
            {
                return false;
            }
            return Condition(sim, id) < FAULT_THRESHOLD;
        }

        public static bool IsFaulted(Dictionary<string, object> sim, string id)
        {
            var item = ItemOf(sim, id);
            if (item.Count == 0)
            {
                return false;
            }
            return IsItemFaulted(sim, id, item);
        }

        public static string Status(Dictionary<string, object> sim, string id)
        {
            var item = ItemOf(sim, id);
            if (item.Count == 0)
            {
                return "good";
            }
            if (IsItemFaulted(sim, id, item))
            {
                return "fault";
            }
            if (Condition(sim, id) < HEALTHY_MIN)
            {
                return "worn";
            }
            return "good";
        }

        public static double PcFactor(Dictionary<string, object> sim, string id)
        {
            if (sim == null || string.IsNullOrEmpty(id))
            {
                return 1.0;
            }
            var item = ItemOf(sim, id);
            if (item.Count == 0 || item.GetString("kind", "") != "pc")
            {
                return 1.0;
            }
            if (IsItemFaulted(sim, id, item))
            {
                return FAULT_PC_FACTOR;
            }
            if (Condition(sim, id) < HEALTHY_MIN)
            {
                return WORN_PC_FACTOR;
            }
            return 1.0;
        }

        public static int RackSlots(Dictionary<string, object> sim, string id, int baseSlots)
        {
            if (sim == null || baseSlots <= 0)
            {
                return baseSlots;
            }
            var item = ItemOf(sim, id);
            if (item.Count == 0)
            {
                return baseSlots;
            }
            if (IsItemFaulted(sim, id, item))
            {
                return 0;
            }
            if (Condition(sim, id) < HEALTHY_MIN)
            {
                return Math.Max(1, (int)(baseSlots * WORN_RACK_FACTOR));
            }
            return baseSlots;
        }

        public static double AcUnits(Dictionary<string, object> sim, string id, double baseUnits)
        {
            if (sim == null || baseUnits <= 0.0)
            {
                return baseUnits;
            }
            var item = ItemOf(sim, id);
            if (item.Count == 0)
            {
                return baseUnits;
            }
            if (IsItemFaulted(sim, id, item))
            {
                return 0.0;
            }
            if (Condition(sim, id) < HEALTHY_MIN)
            {
                return baseUnits * WORN_AC_FACTOR;
            }
            return baseUnits;
        }

        private static int ItemPrice(Dictionary<string, object> sim, string id, Dictionary<string, object> item)
        {
            var meta = sim != null ? sim.GetDict("studio").GetDict("asset_meta").GetDict(id) : new Dictionary<string, object>();
            var stored = meta.GetInt("purchase_price", 0);
            if (stored > 0)
            {
                return stored;
            }
            var kind = item.GetString("kind", "");
            if (string.IsNullOrEmpty(kind))
            {
                return 0;
            }
            return StudioLayout.Price(kind, item.GetInt("tier", 0));
        }

        public static Dictionary<string, object> Quote(Dictionary<string, object> sim, string id, ISimStudioHost host = null)
        {
            var item = ItemOf(sim, id);
            if (item.Count == 0 || !IsTracked(item.GetString("kind", "")))
            {
                return new Dictionary<string, object>();
            }
            var cond = Condition(sim, id);
            var faulted = IsItemFaulted(sim, id, item);
            var state = faulted ? "fault" : (cond < HEALTHY_MIN ? "worn" : "good");
            var price = ItemPrice(sim, id, item);
            var action = "";
            var cost = 0;
            if (faulted)
            {
                action = "repair";
                cost = Math.Max(1, (int)(price * REPAIR_RATE));
            }
            else if (cond < SERVICE_MAX)
            {
                action = "service";
                cost = Math.Max(1, (int)(price * MAINTENANCE_RATE));
            }
            var reason = "";
            if (string.IsNullOrEmpty(action))
            {
                reason = "healthy";
            }
            else if ((int)sim.GetOrDefault("cash", 0) < cost)
            {
                reason = "cash";
            }
            else if (faulted && item.GetBool("fault", false))
            {
                var layoutWhy = host != null ? host.StudioReason(new Dictionary<string, object> { { "op", "fault" }, { "id", id } }) : StudioLayout.Reason(sim.GetDict("studio"), new Dictionary<string, object> { { "op", "fault" }, { "id", id } }, sim.GetInt("cash", 0));
                if (!string.IsNullOrEmpty(layoutWhy))
                {
                    reason = layoutWhy;
                }
            }
            var factor = 1.0;
            var kind = item.GetString("kind", "");
            if (kind == "pc")
            {
                factor = PcFactor(sim, id);
            }
            else if (kind == "rack")
            {
                factor = faulted ? 0.0 : (cond < HEALTHY_MIN ? WORN_RACK_FACTOR : 1.0);
            }
            else if (kind == "ac")
            {
                factor = faulted ? 0.0 : (cond < HEALTHY_MIN ? WORN_AC_FACTOR : 1.0);
            }
            return new Dictionary<string, object>
            {
                { "id", id },
                { "kind", kind },
                { "tier", item.GetInt("tier", 0) },
                { "desk", item.GetString("desk", "") },
                { "condition", cond },
                { "fault", faulted },
                { "manual_fault", item.GetBool("fault", false) },
                { "status", state },
                { "factor", factor },
                { "price", price },
                { "action", action },
                { "cost", cost },
                { "can_act", action != "" && reason == "" },
                { "reason", reason },
            };
        }

        public static List<Dictionary<string, object>> Devices(Dictionary<string, object> sim)
        {
            var output = new List<Dictionary<string, object>>();
            if (sim == null || !(sim["studio"] is Dictionary<string, object>))
            {
                return output;
            }
            var items = sim.GetDict("studio").GetDict("items");
            var ids = new List<string>(items.Keys);
            ids.Sort();
            foreach (var rawId in ids)
            {
                var id = rawId;
                var item = items.GetDict(id);
                if (!IsTracked(item.GetString("kind", "")))
                {
                    continue;
                }
                var q = Quote(sim, id);
                if (q.Count > 0)
                {
                    output.Add(q);
                }
            }
            output.Sort((a, b) =>
            {
                var ra = a.GetString("status") switch
                {
                    "fault" => 0,
                    "worn" => 1,
                    _ => 2
                };
                var rb = b.GetString("status") switch
                {
                    "fault" => 0,
                    "worn" => 1,
                    _ => 2
                };
                if (ra != rb)
                {
                    return ra.CompareTo(rb);
                }
                var ca = a.GetDouble("condition");
                var cb = b.GetDouble("condition");
                if (!MathHelpers.IsEqualApprox(ca, cb))
                {
                    return ca.CompareTo(cb);
                }
                return string.Compare(a.GetString("id"), b.GetString("id"), StringComparison.OrdinalIgnoreCase);
            });
            return output;
        }

        public static Dictionary<string, object> Summary(Dictionary<string, object> sim)
        {
            var good = 0;
            var worn = 0;
            var fault = 0;
            var actionable = 0;
            var totalCost = 0;
            var list = Devices(sim);
            foreach (var q in list)
            {
                switch (q.GetString("status"))
                {
                    case "fault":
                        fault++;
                        break;
                    case "worn":
                        worn++;
                        break;
                    default:
                        good++;
                        break;
                }
                if (!string.IsNullOrEmpty(q.GetString("action")))
                {
                    actionable++;
                    totalCost += q.GetInt("cost", 0);
                }
            }
            return new Dictionary<string, object>
            {
                { "total", list.Count },
                { "good", good },
                { "worn", worn },
                { "fault", fault },
                { "attention", worn + fault },
                { "actionable", actionable },
                { "total_cost", totalCost },
                { "can_fix_all", actionable > 0 && (int)sim.GetOrDefault("cash", 0) >= totalCost },
            };
        }

        public static int AttentionCount(Dictionary<string, object> sim)
        {
            if (sim == null || !(sim["studio"] is Dictionary<string, object>))
            {
                return 0;
            }
            var count = 0;
            var items = sim.GetDict("studio").GetDict("items");
            foreach (var rawId in items.Keys)
            {
                var id = rawId;
                var item = items.GetDict(id);
                if (!IsTracked(item.GetString("kind", "")))
                {
                    continue;
                }
                if (IsItemFaulted(sim, id, item) || Condition(sim, id) < HEALTHY_MIN)
                {
                    count++;
                }
            }
            return count;
        }

        private static void RecordLedger(Dictionary<string, object> sim, int cost)
        {
            if (cost <= 0 || sim.GetDict("office").Count == 0)
            {
                return;
            }
            var civil = Math.Max(1, sim.GetDict("office").GetInt("day", CompanyInventory.Day(sim)));
            if (!sim.GetDict("office").ContainsKey("maintenance"))
            {
                sim.GetDict("office")["maintenance"] = new Dictionary<string, object>
                {
                    { "schema", 1 },
                    { "total_cost", 0 },
                    { "count", 0 },
                    { "days", new Dictionary<string, object>() }
                };
            }
            var ledger = sim.GetDict("office").GetDict("maintenance");
            ledger["total_cost"] = ledger.GetInt("total_cost", 0) + cost;
            ledger["count"] = ledger.GetInt("count", 0) + 1;
            var days = ledger.GetDict("days");
            var key = civil.ToString();
            days[key] = days.GetOrDefault(key, 0) + cost;
            ledger["days"] = days;
        }

        public static Dictionary<string, object> Perform(Dictionary<string, object> sim, string id, ISimStudioHost host = null)
        {
            var q = Quote(sim, id);
            if (q.Count == 0)
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", "unknown" }, { "cost", 0 }, { "action", "" } };
            }
            if (string.IsNullOrEmpty(q.GetString("action")))
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", "healthy" }, { "cost", 0 }, { "action", "" } };
            }
            if (!string.IsNullOrEmpty(q.GetString("reason")))
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", q.GetString("reason") }, { "cost", q.GetInt("cost", 0) }, { "action", q.GetString("action") } };
            }
            var cost = q.GetInt("cost", 0);
            if ((int)sim.GetOrDefault("cash", 0) < cost)
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", "cash" }, { "cost", cost }, { "action", q.GetString("action") } };
            }
            if (q.GetBool("manual_fault", false))
            {
                var acted = host != null
                    ? host.StudioAction(new Dictionary<string, object> { { "op", "fault" }, { "id", id } })
                    : StudioLayout.Apply(sim.GetDict("studio"), new Dictionary<string, object> { { "op", "fault" }, { "id", id } }, sim.GetInt("cash", 0));
                if (!acted)
                {
                    return new Dictionary<string, object> { { "ok", false }, { "reason", "plant_busy" }, { "cost", cost }, { "action", q.GetString("action") } };
                }
            }
            CompanyInventory.ResetWear(sim, id);
            sim["cash"] = (int)sim.GetOrDefault("cash", 0) - cost;
            host?.RecordCash("maintenance_cost", cost);
            RecordLedger(sim, cost);
            return new Dictionary<string, object> { { "ok", true }, { "reason", "" }, { "cost", cost }, { "action", q.GetString("action") }, { "id", id } };
        }

        public static Dictionary<string, object> PerformAll(Dictionary<string, object> sim, ISimStudioHost host = null)
        {
            var list = Devices(sim);
            var targets = new List<Dictionary<string, object>>();
            var total = 0;
            foreach (var q in list)
            {
                if (string.IsNullOrEmpty(q.GetString("action")))
                {
                    continue;
                }
                if (q.GetBool("manual_fault", false))
                {
                    var layoutWhy = host != null ? host.StudioReason(new Dictionary<string, object> { { "op", "fault" }, { "id", q.GetString("id") } }) : StudioLayout.Reason(sim.GetDict("studio"), new Dictionary<string, object> { { "op", "fault" }, { "id", q.GetString("id") } }, sim.GetInt("cash", 0));
                    if (!string.IsNullOrEmpty(layoutWhy))
                    {
                        return new Dictionary<string, object> { { "ok", false }, { "reason", layoutWhy }, { "cost", total }, { "count", 0 } };
                    }
                }
                targets.Add(q);
                total += q.GetInt("cost", 0);
            }
            if (targets.Count == 0)
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", "healthy" }, { "cost", 0 }, { "count", 0 } };
            }
            if ((int)sim.GetOrDefault("cash", 0) < total)
            {
                return new Dictionary<string, object> { { "ok", false }, { "reason", "cash" }, { "cost", total }, { "count", 0 } };
            }
            var paid = 0;
            var done = 0;
            foreach (var q in targets)
            {
                var r = Perform(sim, q.GetString("id"), host);
                if (r.GetBool("ok", false))
                {
                    paid += r.GetInt("cost", 0);
                    done++;
                }
            }
            return new Dictionary<string, object> { { "ok", done > 0 }, { "reason", done > 0 ? "" : "failed" }, { "cost", paid }, { "count", done } };
        }

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int intValue)
            {
                return intValue >= lo && intValue <= hi;
            }
            if (v is double doubleValue)
            {
                return double.IsFinite(doubleValue) && Math.Floor(doubleValue) == doubleValue && doubleValue >= lo && doubleValue <= hi;
            }
            return false;
        }

        public static bool ValidLedger(object raw)
        {
            if (!(raw is Dictionary<string, object> dict) || dict.Count != 4)
            {
                return false;
            }
            if (dict.GetInt("schema", 0) != 1)
            {
                return false;
            }
            if (!Whole(dict.GetOrDefault("total_cost", 0), 1, 2147483647))
            {
                return false;
            }
            if (!Whole(dict.GetOrDefault("count", 0), 1, 1000000))
            {
                return false;
            }
            var days = dict.GetOrDefault("days", new Dictionary<string, object>());
            if (!(days is Dictionary<string, object>) || ((Dictionary<string, object>)days).Count == 0 || ((Dictionary<string, object>)days).Count > 10000)
            {
                return false;
            }
            var sum = 0;
            foreach (var k in ((Dictionary<string, object>)days).Keys)
            {
                if (!(k is string strKey) || !int.TryParse(strKey, out var intKey) || strKey != intKey.ToString() || intKey < 1 || intKey > CompanyInventory.MaxDay)
                {
                    return false;
                }
                var value = ((Dictionary<string, object>)days)[k];
                if (!Whole(value, 1, 2147483647))
                {
                    return false;
                }
                sum += (int)value;
            }
            return sum == dict.GetInt("total_cost", 0);
        }
    }
}
