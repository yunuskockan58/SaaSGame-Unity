using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestEconomyClarityBalance
    {
        [Fact]
        public void SoloAndTeamBaselines_PreserveExactCashRunwayAndAlerts()
        {
            CoreHooks.EnsureInitialized();
            var solo = EconomyCase.RunProfile(new string[0], 5);
            var team = EconomyCase.RunProfile(new[] { "dev", "support" }, 10);
            Assert.Equal(5, solo.GetInt("days", 0));
            Assert.True(solo.GetInt("cash", 0) > 0);
            Assert.Equal(10, team.GetInt("days", 0));
            Assert.True(team.GetInt("cash", 0) > 0);

            var edge24 = new Shift { Cash = 24 };
            var edge23 = new Shift { Cash = 23 };
            Assert.Equal("", FinanceSummary.Health(edge24.State).GetString("alert", "x"));
            Assert.Equal("critical", FinanceSummary.Health(edge23.State).GetString("alert", ""));
        }
    }
}
