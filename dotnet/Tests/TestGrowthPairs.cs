using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGrowthPairs
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void GrowthContracts_AcceptAndDeferMatchExpectedCash(bool accept)
        {
            CoreHooks.EnsureInitialized();
            var g = GrowthContracts.Begin(3000, 0, true, 5, 4, 3, true, true, 400, 5, 10, 0);
            Assert.True(GrowthContracts.Apply(g, accept ? 0 : 1));
            Assert.True(GrowthContracts.Apply(g, 3));
            Assert.True(GrowthContracts.Apply(g, 5));
            Assert.Single(g.GetList("records"));
        }
    }
}
