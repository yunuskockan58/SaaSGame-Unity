using System.Collections.Generic;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public static class Traits134Case
    {
        public static bool Prepare(Shift s, bool near, bool rack)
        {
            if (!Saas109Case.Start(s, true, false, true) || !s.Recruit("dev", 1) || !s.Recruit("systems", 2))
                return false;
            string second = Hr99Case.Put(s, "desk", new[] { near ? 2 : 1, 5 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            if (!s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev" }))
                return false;
            if (!s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = second, ["worker"] = "systems" }))
                return false;
            if (rack) Hr99Case.Put(s, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["rot"] = 1 });
            ModularRacks.StockOldCabinets(s.State);
            return true;
        }
    }
}
