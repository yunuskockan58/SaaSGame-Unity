using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpsKiosk
    {
        private static double Stress(Shift s, int queue, string activity = "work")
        {
            var n = CrewNeeds.Seed();
            CrewNeeds.Advance(n, 30.0, activity, WorkstationConditions.Measure(s.State, "i1", 600.0), queue, false, true);
            return Convert.ToDouble(n["stress"]);
        }

        [Fact]
        public void OpsKioskPurchasePlacementReliefAndResale()
        {
            var s = new Shift();
            s.Studio = StudioLayout.Seed();
            Assert.True(StudioLayout.Apply(s.Studio, new Dictionary<string, object> { ["op"] = "scope" }, s.Cash));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 0, 2 }, ["rot"] = 0 }));

            int wallet = s.Cash;
            double baseline = Stress(s, 4);
            double quiet = Stress(s, 3);
            double pause = Stress(s, 4, "coffee");

            Assert.False(StudioNavigation.AccessibleKiosk(s.Studio));
            Assert.False(Convert.ToBoolean(WorkstationConditions.Measure(s.State, "i1")["ops_kiosk_access"]));

            var buy = new Dictionary<string, object> { ["op"] = "put", ["kind"] = "ops_kiosk", ["pos"] = new List<object> { 3, 3 }, ["rot"] = 0 };
            Assert.Equal(175, s.StudioAmount(buy));
            Assert.True(s.StudioAction(buy));
            Assert.Equal(wallet - 175, s.Cash);

            int bank = s.Cash;
            Assert.True(StudioNavigation.AccessibleKiosk(s.Studio));
            Assert.True(Convert.ToBoolean(WorkstationConditions.Measure(s.State, "i1")["ops_kiosk_access"]));
            Assert.False(Convert.ToBoolean(WorkstationConditions.Measure(s.State, "")["ops_kiosk_access"]));

            double relieved = Stress(s, 4);
            Assert.True(relieved < baseline);
            Assert.Equal(quiet, Stress(s, 3), 4);
            Assert.Equal(pause, Stress(s, 4, "coffee"), 4);

            var store = new Dictionary<string, object> { ["op"] = "store", ["id"] = "i2" };
            Assert.True(s.StudioAction(store));
            Assert.Equal(bank, s.Cash);
            Assert.False(StudioNavigation.AccessibleKiosk(s.Studio));
            Assert.Equal(baseline, Stress(s, 4), 4);

            var sell = new Dictionary<string, object> { ["op"] = "sell", ["id"] = "i2" };
            int credit = -s.StudioAmount(sell);
            Assert.Equal(122, credit);
            Assert.True(s.StudioAction(sell));
            Assert.False(s.StudioAction(sell));
            Assert.Equal(bank + credit, s.Cash);
        }
    }
}
