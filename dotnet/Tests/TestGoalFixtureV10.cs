using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGoalFixtureV10
    {
        [Fact]
        public void RenewalRival_SharedAndPremiumStrategiesAreValid()
        {
            CoreHooks.EnsureInitialized();
            var rShared = RivalRenewal.Begin(4558, 0, 2, true, 5, 0, "clinic", true, true);
            Assert.True(RivalRenewal.Apply(rShared, 0));
            Assert.Equal(4558, rShared.GetInt("cash", 0));
            Assert.True(RivalRenewal.Begin(4558, 0, 2, true, 5, 0, "clinic", true, true).Count > 0);
        }
    }
}
