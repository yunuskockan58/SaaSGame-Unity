using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGuidedTransition
    {
        [Fact]
        public void GuidedTransition_PromotesAndDismissesAcrossWeekAndSustain()
        {
            CoreHooks.EnsureInitialized();
            var sim = new Shift();
            sim.Offer(1);
            for (var i = 0; i < 4; i++) sim.Work();
            sim.Branch(true);
            sim.Activate();
            sim.CapacityDecision(true);
            sim.OpenTeamDay();
            for (var day = 0; day < 3; day++)
            {
                for (var i = 0; i < 8; i++) sim.TeamWork(0);
                sim.FinishTeamDay();
            }
            sim.OpenHosting();
            sim.SelectHosting(2);
            sim.BuyRack();
            sim.BuyUplink();
            sim.RunHosting(false);
            sim.OpenServices();
            sim.AddService(1);
            sim.CloseServices();
            sim.StartPortfolio();
            sim.SignCustomer(1, true);
            sim.CloseCustomerPeriod(true);
            if (sim.Phase == 16) sim.CloseCustomerPeriod(true);
            Assert.Equal(17, sim.Phase);

            Assert.True(sim.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 7, 1 }, ["rot"] = 0 }));
            sim.OpenMigration();
            sim.CommitMigration(1);
            for (var i = 0; i < 3; i++) sim.MigrationWork();
            Assert.Equal(20, sim.Phase);

            Assert.True(sim.Recruit("systems", 1));
            Assert.True(sim.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "systems" }));
            sim.StartWeek(0);
            Assert.Equal("booked_station", sim.StudioReason(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "" }));
            for (var day = 0; day < 5; day++)
            {
                Assert.True(sim.GuidedAssignment(0, 0));
                Assert.False(sim.GuidedAssignment(0, 0));
                foreach (var task in new[] { 0, 3, 1, 2 })
                    for (var i = 0; i < 5; i++) sim.WeeklyTask(task);
                sim.CloseWeekDay();
            }
            Assert.Equal(22, sim.Phase);
            Assert.Equal(400, sim.Week.GetInt("wages", 0));
            Assert.Equal(0, sim.Week.GetInt("salary_due", -1));
        }
    }
}
