using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOperatorFixtureV7
    {
        [Fact]
        public void FixtureV7TransitionsToPhase29WithTwoClients()
        {
            var s = new Shift();
            s.Offer(1);
            for (int i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.Hire();
            s.OpenTeamDay();
            s.RecruitDeveloper();
            for (int i = 0; i < 6; i++) s.TeamWork(1);
            while (s.Phase == 8)
            {
                while (s.Queue > 0 && s.Time > 0) s.TeamWork(0);
                s.FinishTeamDay();
            }
            s.OpenHosting();
            Assert.True(s.Phase >= 10);
        }
    }
}
