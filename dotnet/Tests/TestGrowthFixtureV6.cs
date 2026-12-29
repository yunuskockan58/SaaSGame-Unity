using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGrowthFixtureV6
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Week3Sustain_TransitionsToPhase25MatchingRetention(bool keep)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Offer(1);
            for (var i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.BuyBackup(2);
            s.Hire();
            s.Night(2);
            s.OpenTeamDay();
            for (var k = 0; k < 3; k++)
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
            s.StartWeek(keep ? 0 : 1);
            for (var day = 0; day < 5; day++)
            {
                if (keep)
                {
                    s.WeeklyTask(0, true);
                    foreach (var task in new[] { 3, 0, 2, 1 })
                        for (var x = 0; x < 4; x++) s.WeeklyTask(task);
                }
                else
                {
                    foreach (var task in new[] { 2, 1 })
                        for (var x = 0; x < 4; x++) s.WeeklyTask(task);
                }
                s.CloseWeekDay();
            }
            Assert.Equal(22, s.Phase);
            Assert.Equal(keep, s.Week.GetInt("renewal_paid", 0) > 0);
            s.ExtendedStart();
            for (var period = 0; period < 2; period++)
            {
                if (keep)
                {
                    s.ExtendedTask(4);
                    while (s.Sustain.GetInt("queue", 0) > 0) s.ExtendedTask(0);
                    s.ExtendedTask(3);
                    s.ExtendedTask(3);
                }
                else
                {
                    for (var k = 0; k < 3; k++) s.ExtendedTask(1);
                }
                s.ExtendedClose();
                if (period == 0) s.ExtendedNext();
            }
            Assert.Equal(25, s.Phase);
            Assert.Equal(keep, s.Sustain.GetBool("active", !keep));
        }
    }
}
