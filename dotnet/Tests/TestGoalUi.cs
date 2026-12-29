using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGoalUi
    {
        [Fact]
        public void CompanyGoal_SharedAndPremium_CompleteTwoSustainablePeriods()
        {
            CoreHooks.EnsureInitialized();
            foreach (var premium in new[] { false, true })
            {
                var g = CompanyGoal.Seed(4248, 0, 0, 5, true, true, true, 315, 260, "clinic", true, true, false);
                Assert.True(CompanyGoal.Apply(g, premium ? 1 : 0));
                for (var i = 0; i < 2; i++)
                {
                    Assert.True(CompanyGoal.Apply(g, 2));
                    Assert.True(CompanyGoal.Apply(g, 4));
                    if (premium) Assert.True(CompanyGoal.Apply(g, 5));
                    Assert.True(CompanyGoal.Apply(g, 7));
                    if (i == 0) Assert.Equal(1, g.GetInt("streak", 0));
                }
                Assert.Equal(1, g.GetInt("status", 0));
                Assert.Equal(2, g.GetInt("streak", 0));
                Assert.Equal(0, g.GetInt("debt", -1));
            }
        }
    }
}
