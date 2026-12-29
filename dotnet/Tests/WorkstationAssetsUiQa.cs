using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class WorkstationAssetsUiQa
    {
        [Fact]
        public void ThreeTierDesksWithAccessoriesRotateFourWaysAndAssign()
        {
            var s = new Shift();
            s.Cash = 10000;
            s.EnsureLayoutScope();
            Assert.True(s.Recruit("dev", 1));
            var desks = new List<string>();
            for (int tier = 0; tier < 3; tier++)
            {
                string id = "i" + Convert.ToInt32(s.Studio["next"]);
                desks.Add(id);
                var op = new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["tier"] = tier, ["pc_tier"] = tier,
                    ["parts"] = new Dictionary<string, object> { ["lamp"] = 0, ["headset"] = 0 },
                    ["pos"] = new List<object> { 3 + 2 * tier, 4 }, ["rot"] = 0
                };
                Assert.True(s.StudioAction(op));
            }
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = desks[1], ["worker"] = "dev" }));
            for (int turn = 0; turn < 4; turn++)
            {
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "move", ["id"] = desks[0], ["pos"] = new List<object> { 3, 4 }, ["rot"] = turn }));
                Assert.Equal(turn, s.Studio.GetDict("items").GetDict(desks[0]).GetInt("rot", -1));
            }
            Assert.NotEmpty(StudioLayout.Validate(s.Studio));
        }
    }
}
