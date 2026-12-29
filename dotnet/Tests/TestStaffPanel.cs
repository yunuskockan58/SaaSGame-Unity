using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestStaffPanel
    {
        [Fact]
        public void WeekCrewActionUsesAssignedEmployeeWithoutSpendingFounderHours()
        {
            var s = new Shift();
            s.Cash = 4200;
            s.EnsureLayoutScope();
            Assert.True(s.Recruit("systems", 2));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0,
                ["pos"] = new List<object> { 7, 1 }, ["rot"] = 0
            }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "systems" }));
            s.Phase = 20;
            s.StartWeek(0);

            int queue = s.Week.GetInt("queue", 0);
            int hours = s.Week.GetInt("hours", 0);
            Assert.True(OperationsCycle.WeekApply(s.Week, GuidedStaff.Action(0, 0)));
            Assert.True(s.Week.GetInt("queue", 0) < queue);
            Assert.Equal(hours, s.Week.GetInt("hours", 0));
            Assert.Contains(s.Week.GetList("crew_used"), x => x?.ToString() == "systems");
        }
    }
}
