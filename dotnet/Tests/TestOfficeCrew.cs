using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOfficeCrew
    {
        [Fact]
        public void CrewDesksAndAssignmentsPersistInLayout()
        {
            var sim = new Shift();
            sim.Phase = 8;
            sim.Day = 2;
            sim.Role = true;
            sim.Staff = 1;
            sim.Queue = 5;
            sim.Cash = 3000;
            for (int i = 0; i < 2; i++)
            {
                Assert.True(sim.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0,
                    ["pos"] = new List<object> { 7 - 4 * i, 1 }, ["rot"] = 0
                }));
                Assert.True(sim.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "assign", ["id"] = "i" + (1 + 2 * i), ["worker"] = i == 0 ? "systems" : "dev"
                }));
            }
            Assert.NotEmpty(StudioLayout.Validate(sim.Studio));
            var items = (Dictionary<string, object>)sim.Studio["items"];
            Assert.Equal("systems", ((Dictionary<string, object>)items["i1"])["worker"]?.ToString());
            Assert.Equal("dev", ((Dictionary<string, object>)items["i3"])["worker"]?.ToString());
        }
    }
}
