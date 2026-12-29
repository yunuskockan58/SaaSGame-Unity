using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSustained
    {
        [Fact]
        public void SustainedCycleActiveAndDebtPathsValidate()
        {
            var safe = SustainedCycle.Begin(2000, true, 0, 4, 5, true, false, 435, 2, 100);
            Assert.True(SustainedCycle.Apply(safe, 9));
            Assert.Equal(2, safe.GetInt("period", -1));
            Assert.Equal(3, safe.GetInt("queue", -1));
            Assert.True(SustainedCycle.Apply(safe, 4));
            Assert.True(SustainedCycle.Apply(safe, 8));
            Assert.Equal(1910, safe.GetInt("cash", -1));
            Assert.False(SustainedCycle.Apply(safe, 8));
            Assert.Single(safe.GetList("results"));
            Assert.True(safe.GetBool("active", false));

            Assert.True(SustainedCycle.Apply(safe, 9));
            Assert.Equal(4, safe.GetInt("queue", -1));
            Assert.True(SustainedCycle.Apply(safe, 4));
            Assert.True(SustainedCycle.Apply(safe, 8));
            Assert.Equal(1820, safe.GetInt("cash", -1));
            Assert.Equal(435, ((Dictionary<string, object>)safe.GetList("results")[1]).GetInt("invoice", -1));
            Assert.True(SustainedCycle.Valid(safe, SustainedCycle.Begin(2000, true, 0, 4, 5, true, false, 435, 2, 100), 25, 1820));

            var debt = SustainedCycle.Begin(100, true, 0, 4, 3, true, false, 435, 2, 100);
            Assert.True(SustainedCycle.Apply(debt, 9));
            Assert.True(SustainedCycle.Apply(debt, 8));
            Assert.False(debt.GetBool("active", true));
            Assert.Equal(100, ((Dictionary<string, object>)debt.GetList("results")[0]).GetInt("credit", -1));
            Assert.Equal(90, debt.GetInt("arrears", -1));
        }
    }
}
