using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRivalUi
    {
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void RivalRenewalPriceAndProofBranchesMatchOutcomes(int buyer)
        {
            var d = RivalRenewal.Begin(4558, buyer, 2, true, 5, 0, "clinic", false, false);
            Assert.True(RivalRenewal.Apply(d, buyer));
            Assert.True(RivalRenewal.Apply(d, buyer + 2));
            Assert.Empty(d.GetDict("bill"));
            Assert.True(RivalRenewal.Apply(d, 4));
            var report = d.GetDict("report");
            Assert.Equal(1, report.GetInt("restore", -1));
            Assert.Equal(buyer == 1 ? 1 : 4, report.GetInt("downtime", -1));
            Assert.True(RivalRenewal.Apply(d, 5));
            Assert.True(d.GetDict("bill").GetBool("won", false));
        }
    }
}
