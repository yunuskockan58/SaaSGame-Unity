using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class FounderGuide
    {
        public static readonly List<string> Modes = new List<string> { "expanded", "collapsed", "hidden" };
        public static readonly List<string> Steps = new List<string> { "station", "client", "delivery", "direction", "staff", "complete" };
        public static readonly Vector3 Entry = new Vector3(0f, 0f, 2.64f);

        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();

        private static Dictionary<string, object> _geometry = new Dictionary<string, object>();
        private static List<string> _seats = new List<string>();

        public static string Mode(Dictionary<string, object> sim)
        {
            return sim.GetString("guide_mode", "expanded");
        }

        public static void SetMode(Dictionary<string, object> sim, string value)
        {
            if (Modes.Contains(value))
                sim["guide_mode"] = value;
        }

        private static readonly object _cacheLock = new object();

        public static List<string> ReachableDesks(Dictionary<string, object> d)
        {
            var geometry = new Dictionary<string, object>
            {
                ["items"] = d.ContainsKey("items") ? d["items"] : new Dictionary<string, object>(),
                ["room"] = d.ContainsKey("room") ? d["room"] : new List<object>(),
                ["scope"] = d.GetInt("scope", 0),
                ["open_floor"] = d.GetBool("open_floor", false),
                ["annex_floor"] = d.GetBool("annex_floor", false),
            };
            lock (_cacheLock)
            {
                if (DictEqual(_geometry, geometry))
                    return new List<string>(_seats);

                _geometry = geometry.Duplicate(true);
                var seats = new List<string>();
                AStarGrid2D grid = null;
                var items = geometry.GetDict("items");
                foreach (var kv in items)
                {
                    if (kv.Value is not Dictionary<string, object> item) continue;
                    if (item.GetString("kind", "") != "desk" || StudioLayout.Computer(d, kv.Key).IsEmpty()) continue;
                    if (grid == null) grid = StudioNavigation.MakeGrid(geometry, Entry);
                    var spot = StudioNavigation.SeatSpot(geometry, Entry, item, false, grid);
                    if (float.IsFinite(spot.X) && float.IsFinite(spot.Y) && float.IsFinite(spot.Z))
                        seats.Add(kv.Key);
                }
                _seats = seats;
                return new List<string>(_seats);
            }
        }

        private static bool DictEqual(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a.Count != b.Count) return false;
            return StudioLayout.PayloadEqual(a, b);
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim)
        {
            var d = sim.GetDict("studio");
            var office = sim.GetDict("office");
            var history = office.GetDict("history");
            var members = new Dictionary<string, bool>();
            var employees = SimEmployees(sim);
            var workers = office.GetDict("crew").GetList("workers");

            for (int i = 0; i < employees.Count; i++)
            {
                var person = employees[i];
                if (person == null || person.Count == 0) continue;
                string duty = "auto";
                if (i < workers.Count && workers[i] is Dictionary<string, object> w)
                    duty = w.GetString("duty", "auto");
                string role = person.GetString("role", "");
                members[person.GetString("id", "")] = role != "sales" && (duty == "auto" || duty == "project" || duty == "project_first" || duty == "support_first");
            }

            bool founderReady = false;
            bool crewCanProduce = false;
            bool teamReady = false;
            bool hasFreeDesk = false;
            int day = office.GetInt("day", sim.GetInt("day", 1));
            double minute = office.GetDouble("minute", 540.0);
            var items = d.GetDict("items");
            var deskSlots = d.GetDict("desk_slots");
            var reachableDesks = ReachableDesks(d);

            foreach (var id in reachableDesks)
            {
                string active = HybridDesk.ActiveWorker(d, id, day, minute);
                if (active == "") founderReady = true;
                else if (members.TryGetValue(active, out bool canProd) && canProd) crewCanProduce = true;

                var item = items.GetDict(id);
                string workerId = item.GetString("worker", "");
                if (members.ContainsKey(workerId)) teamReady = true;
                var slots = deskSlots.GetDict(id);
                if (workerId == "" && slots.IsEmpty()) hasFreeDesk = true;
                foreach (var slotVal in slots.Values)
                {
                    if (members.ContainsKey(slotVal?.ToString() ?? ""))
                        teamReady = true;
                }
            }

            string job = office.GetString("job", "");
            bool paid = sim.GetInt("invoice", 0) > 0 || (history.GetInt("clients", 0) > 0 && history.GetInt("revenue", 0) > 0);
            bool accepted = paid || sim.GetInt("phase", 0) == 1 || job == "client" || job == "contract";
            bool consulting = history.GetInt("custom", 0) > 0 && history.GetInt("revenue", 0) > 0;
            if (!consulting) consulting = paid && history.GetInt("clients", 0) >= 2;

            bool canWork = founderReady || crewCanProduce;
            int step = 1;
            if (paid)
            {
                step = 4;
                if (sim.GetBool("product", false) || consulting)
                    step = teamReady ? 6 : 5;
            }
            else if (accepted) step = 3;
            else if (canWork) step = 2;

            string route = "jobs";
            if (step == 1 || ((step == 3 || step == 4) && !canWork))
                route = "shop";
            else if (step == 5)
            {
                if (members.Count == 0) route = "team";
                else if (reachableDesks.Count == 0) route = "shop";
                else route = "assign";
            }

            return new Dictionary<string, object>
            {
                ["can_work"] = canWork,
                ["step"] = step,
                ["id"] = Steps[step - 1],
                ["route"] = route,
                ["ready_staff"] = teamReady,
                ["hired"] = members.Count > 0,
                ["consulting"] = consulting,
                ["product"] = sim.GetBool("product", false),
                ["has_free_desk"] = hasFreeDesk,
                ["reachable_desks"] = reachableDesks.Count,
            };
        }

        public static Dictionary<string, object> Continuation(Dictionary<string, object> sim, string lang = "tr")
        {
            if (Snapshot(sim).GetString("id", "") != "complete")
                return new Dictionary<string, object>();
            return CompanyMilestones.Snapshot(sim, lang);
        }
    }
}
