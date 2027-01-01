using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpenOfficeHeatNoiseComplaints
    {
        [Fact]
        public void RackExposureCausesHeatAndNoiseUntilEnclosed()
        {
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true));
            s.Cash = 6000;
            string desk = Hr99Case.Put(s, "desk", new[] { 2, 4 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            string rack = Hr99Case.Put(s, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["rot"] = 1 });
            ModularRacks.StockOldCabinets(s.State);
            Assert.NotEmpty(desk);
            Assert.NotEmpty(rack);

            var openCond = WorkstationConditions.Measure(s.State, desk, 600.0);
            Assert.True(Convert.ToDouble(openCond["climate"]) > 22.0);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 6, 1, 4, 3 } }));
            var enclosedCond = WorkstationConditions.Measure(s.State, desk, 600.0);
            Assert.Equal(22.0, Convert.ToDouble(enclosedCond["climate"]), 2);
            Assert.True(Convert.ToDouble(enclosedCond["noise"]) < Convert.ToDouble(openCond["noise"]));
        }
    }
}
