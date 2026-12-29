using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGrowthUi
    {
        [Fact]
        public void GrowthContracts_TwoPeriodsRecordReceiptsAndRejectDoubleClose()
        {
            CoreHooks.EnsureInitialized();
            var g = GrowthContracts.Begin(3000, 0, true, 5, 4, 3, true, true, 435, 5, 10, 0);
            Assert.True(GrowthContracts.Apply(g, 0));
            Assert.True(GrowthContracts.Apply(g, 3));
            Assert.True(GrowthContracts.Apply(g, 5));
            Assert.Single(g.GetList("records"));
            var cashAfterFirst = g.GetInt("cash", 0);
            Assert.False(GrowthContracts.Apply(g, 5));
            Assert.Equal(cashAfterFirst, g.GetInt("cash", 0));
        }
    }
}
