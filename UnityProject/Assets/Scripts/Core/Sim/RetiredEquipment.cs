using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    /// <summary>
    /// Desk items that are no longer sold (area lamps replaced them). Their rules stay in the core because
    /// saves are verified by replaying every past purchase; on load, leftovers are sold back.
    /// </summary>
    public static class RetiredEquipment
    {
        public static readonly HashSet<string> Kinds = new HashSet<string> { "headset", "lamp" };

        public static bool Is(string kind) => Kinds.Contains(kind);

        public static int Clear(Shift sim)
        {
            var removed = 0;
            foreach (var id in Ids(sim, "items"))
                sim.StudioAction(new Dictionary<string, object> { ["op"] = "store", ["id"] = id });
            foreach (var id in Ids(sim, "depot"))
                if (sim.StudioAction(new Dictionary<string, object> { ["op"] = "sell", ["id"] = id })) removed++;

            var templates = sim.Studio.GetDict("templates");
            foreach (var name in templates.Keys.Where(k => templates.GetDict(k).GetDict("parts").Keys.Any(Is)).ToList())
                sim.StudioAction(new Dictionary<string, object> { ["op"] = "template_delete", ["name"] = name });
            return removed;
        }

        private static List<string> Ids(Shift sim, string pool)
        {
            var source = sim.Studio.GetDict(pool);
            return source.Keys.Where(k => Is(source.GetDict(k).GetString("kind", ""))).ToList();
        }
    }
}
