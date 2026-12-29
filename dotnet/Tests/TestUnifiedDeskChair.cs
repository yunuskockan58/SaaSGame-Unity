using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestUnifiedDeskChair
    {
        [Fact]
        public void DeskBundledChairHasNoSeparateChairRequirementAndScalesByTier()
        {
            foreach (var role in StaffExpectations.Profiles.Keys)
            {
                foreach (var band in new[] { "junior", "mid", "senior", "lead" })
                    Assert.False(StaffExpectations.Requirements(role, band).ContainsKey("chair"));
            }

            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 10000;
            var ids = new List<string>();
            for (int tier = 0; tier < 3; tier++)
            {
                string id = "i" + Convert.ToInt32(s.Studio["next"]);
                var cmd = new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["tier"] = tier,
                    ["pos"] = new List<object> { 3 + 2 * tier, 4 }, ["rot"] = 0
                };
                int cash = s.Cash;
                Assert.True(s.StudioAction(cmd));
                Assert.Equal(cash - StudioLayout.Price("desk", tier), s.Cash);
                Assert.Empty(StudioLayout.Component(s.Studio, id, "chair"));
                Assert.Equal(WorkstationConditions.CHAIR[tier], WorkstationConditions.Measure(s.State, id).GetDouble("chair_fatigue"), 3);
                ids.Add(id);
            }

            for (int oldTier = 0; oldTier < 2; oldTier++)
            {
                int cash = s.Cash;
                var up = new Dictionary<string, object> { ["op"] = "upgrade_desk", ["id"] = ids[0] };
                int quoted = s.StudioAmount(up);
                Assert.True(quoted > 0);
                Assert.True(s.StudioAction(up));
                Assert.Equal(oldTier + 1, s.Studio.GetDict("items").GetDict(ids[0]).GetInt("tier", 0));
                Assert.Equal(cash - quoted, s.Cash);
                Assert.Equal(WorkstationConditions.CHAIR[oldTier + 1], WorkstationConditions.Measure(s.State, ids[0]).GetDouble("chair_fatigue"), 3);
            }
        }
    }
}
