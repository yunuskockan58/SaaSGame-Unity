using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSustainedFixtureV5
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Week1TransitionsToPhase22WithExpectedRenewal(bool keep)
        {
            var s = new Shift();
            s.Offer(1);
            for (int i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.BuyBackup(2);
            s.Hire();
            s.Night(2);
            s.OpenTeamDay();
            for (int k = 0; k < 3; k++)
            {
                if (s.Queue > 0) s.TeamWork(0, true);
                s.FinishTeamDay();
            }
            s.OpenHosting();
            s.SelectHosting(2);
            s.BuyRack();
            s.BuyUplink();
            s.RunHosting(false);
            s.OpenServices();
            s.AddService(1);
            s.CloseServices();
            s.StartPortfolio();
            s.SignCustomer(1, keep);
            s.CloseCustomerPeriod(keep);
            if (s.Phase == 16) s.CloseCustomerPeriod(keep);
            if (keep)
            {
                s.OpenMigration();
                s.CommitMigration(1);
                for (int k = 0; k < 3; k++) s.MigrationWork();
            }
            s.StartWeek(keep ? 0 : 1);
            for (int day = 0; day < 5; day++)
            {
                if (keep)
                {
                    s.WeeklyTask(0, true);
                    foreach (int task in new[] { 3, 0, 2, 1 })
                        for (int x = 0; x < 4; x++) s.WeeklyTask(task);
                }
                else
                {
                    foreach (int task in new[] { 2, 1 })
                        for (int x = 0; x < 4; x++) s.WeeklyTask(task);
                }
                s.CloseWeekDay();
            }
            Assert.Equal(22, s.Phase);
            Assert.Equal(keep, s.Week.GetInt("renewal_paid", 0) > 0);
        }
    }
}
