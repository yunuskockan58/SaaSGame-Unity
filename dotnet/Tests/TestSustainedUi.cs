using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSustainedUi
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SustainedUiMatchesWeek2AndWeek3BillingSplit(bool keep)
        {
            var d = SustainedCycle.Begin(keep ? 3675 : 3185, keep, 0, keep ? 3 : 4, 5, true, false, 435, 2, 100);
            Assert.True(SustainedCycle.Apply(d, 9));
            Assert.Equal(keep, d.GetBool("active", !keep));
            Assert.True(SustainedCycle.Apply(d, keep ? 4 : 1));
            Assert.True(SustainedCycle.Apply(d, 8));
            Assert.Equal(keep ? 435 : 0, ((System.Collections.Generic.Dictionary<string, object>)d.GetList("results")[0]).GetInt("invoice", -1));
        }
    }
}
