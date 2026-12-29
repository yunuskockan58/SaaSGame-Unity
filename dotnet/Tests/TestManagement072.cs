using System;
using System.Collections.Generic;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestManagement072
    {
        [Fact]
        public void ManagementShiftFaultRepairAndReplayAccounting()
        {
            var goal = new Dictionary<string, object>
            {
                ["inc_id"] = "clinic",
                ["inc_fee"] = 315,
                ["cash"] = 4200,
                ["status"] = 1,
                ["inc"] = true
            };
            Assert.False(ManagementShift.Eligible(43,
                new Dictionary<string, object> { ["status"] = 2 },
                new Dictionary<string, object> { ["room"] = 2, ["location"] = "annex" }));

            var power = ManagementShift.Begin(goal, true);
            ManagementShift.Step(power, "advance");
            ManagementShift.Step(power, "advance");
            Assert.False(ManagementShift.Step(power, "on"));
            Assert.False(ManagementShift.Step(power, "off"));
            Assert.Equal("fault", power["mode"]?.ToString());
            ManagementShift.Step(power, "founder");
            ManagementShift.Step(power, "off");
            ManagementShift.Step(power, "on");
            Assert.Equal("repaired", power["mode"]?.ToString());
            Assert.Equal(1, Convert.ToInt32(power["founder"]));

            foreach (bool employed in new[] { false, true })
            {
                foreach (int delay in new[] { 0, 1, 2 })
                {
                    var d = ManagementShift.Begin(goal, employed);
                    Assert.True(ManagementShift.Step(d, "off"));
                    Assert.Equal("off", d["mode"]?.ToString());
                    Assert.True(ManagementShift.Step(d, "advance"));
                    Assert.Equal("fault", d["mode"]?.ToString());
                    for (int i = 0; i < delay; i++) ManagementShift.Step(d, "advance");
                    if (!employed) Assert.False(ManagementShift.Step(d, "tech"));
                    Assert.True(ManagementShift.Step(d, employed ? "tech" : "founder"));
                    Assert.Equal("repaired", d["mode"]?.ToString());
                    int maxHours = Convert.ToInt32(ManagementShift.Cfg["hours"]);
                    while (Convert.ToInt32(d["elapsed"]) < maxHours)
                        ManagementShift.Step(d, "advance");
                    Assert.True(ManagementShift.Step(d, "close"));
                    Assert.False(ManagementShift.Step(d, "close"));
                    int delta = ManagementShift.Delta(d);
                    Assert.True(ManagementShift.Valid(d, goal, employed, 4200 + delta));
                    Assert.False(ManagementShift.Valid(d, goal, employed, 4201 + delta));
                    Assert.Equal(employed ? 0 : 1, Convert.ToInt32(d["founder"]));
                    Assert.Equal(employed ? 1 : 0, Convert.ToInt32(d["technician"]));
                    Assert.Equal(delay >= 1, Convert.ToBoolean(d["affected"]));
                }
            }
        }
    }
}
