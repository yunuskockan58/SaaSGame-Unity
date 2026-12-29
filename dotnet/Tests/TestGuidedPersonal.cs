using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGuidedPersonal
    {
        [Fact]
        public void GuidedCrew_AppliesWagesArrearsAndReceiptsAcrossAllBooks()
        {
            CoreHooks.EnsureInitialized();
            var crew = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { ["id"] = "systems", ["role"] = "systems", ["wage"] = 130, ["rate"] = 1.4, ["station"] = true },
                new Dictionary<string, object> { ["id"] = "dev", ["role"] = "dev", ["wage"] = 145, ["rate"] = 1.0, ["station"] = true },
                new Dictionary<string, object> { ["id"] = "dev_2", ["role"] = "dev", ["wage"] = 190, ["rate"] = 1.2, ["station"] = false },
            };
            var crewObj = new List<object>(crew);
            var w = OperationsCycle.WeekInitial(0, 5, 3, 2, true, true, 60);
            GuidedStaff.Attach(w, crewObj, 30);
            Assert.True(OperationsCycle.WeekApply(w, GuidedStaff.Action(0, 0)));
            Assert.Equal(4, w.GetInt("queue", 0));
            Assert.True(OperationsCycle.WeekApply(w, GuidedStaff.Action(1, 2)));
            Assert.Equal(3, w.GetInt("release", 0));
            Assert.False(OperationsCycle.WeekApply(w, GuidedStaff.Action(0, 1)));
            Assert.False(OperationsCycle.WeekApply(w, GuidedStaff.Action(2, 2)));
            Assert.True(OperationsCycle.WeekApply(w, 8));
            Assert.Equal(0, w.GetInt("cash", -1));
            Assert.Equal(60, w.GetInt("wages", 0));
            Assert.Equal(435, w.GetInt("salary_due", 0));
            Assert.True(OperationsCycle.WeekValid(w, 21, 0, 5, true, true, crewObj, 30));

            for (var d = 0; d < 4; d++) Assert.True(OperationsCycle.WeekApply(w, 8));
            Assert.Equal(2295, w.GetInt("salary_due", 0));
            Assert.True(OperationsCycle.WeekValid(w, 22, 0, 5, true, true, crewObj, 30));

            var s = SustainedCycle.Begin(0, false, 0, 0, 5, true, true, 150, 2, 80);
            GuidedStaff.Attach(s, crewObj, w.GetInt("salary_due", 0));
            Assert.True(SustainedCycle.Apply(s, 9));
            Assert.True(SustainedCycle.Apply(s, GuidedStaff.Action(1, 1)));
            Assert.True(SustainedCycle.Apply(s, 1));
            Assert.True(SustainedCycle.Apply(s, 8));
            var r0 = (Dictionary<string, object>)s.GetList("results")[0];
            Assert.Equal(410, r0.GetInt("project", 0));
            Assert.Equal(410, r0.GetInt("paid", 0));
            Assert.Equal(4210, s.GetInt("arrears", 0));
        }
    }
}
