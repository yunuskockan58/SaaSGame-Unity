using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGoal
    {
        [Fact]
        public void CompanyGoal_RecoveryAchievesWinStreakTwoOnPeriodThree()
        {
            CoreHooks.EnsureInitialized();
            var recovery = CompanyGoal.Seed(2000, 0, 0, 5, true, true, true, 315, 260, "clinic", true, true, false);
            Assert.True(CompanyGoal.Apply(recovery, 1));
            Assert.True(CompanyGoal.Apply(recovery, 2));
            Assert.True(CompanyGoal.Apply(recovery, 6));
            Assert.True(CompanyGoal.Apply(recovery, 7));
            Assert.Equal(0, recovery.GetInt("streak", -1));
            Assert.Equal(180, ((System.Collections.Generic.Dictionary<string, object>)recovery.GetList("records")[0]).GetInt("oneoff", 0));

            for (var i = 0; i < 2; i++)
            {
                Assert.True(CompanyGoal.Apply(recovery, 2));
                Assert.True(CompanyGoal.Apply(recovery, 4));
                Assert.True(CompanyGoal.Apply(recovery, 5));
                Assert.True(CompanyGoal.Apply(recovery, 7));
            }
            Assert.Equal(1, recovery.GetInt("status", 0));
            Assert.Equal(2, recovery.GetInt("streak", 0));
            Assert.Equal(3, recovery.GetInt("period", 0));
        }
    }
}
