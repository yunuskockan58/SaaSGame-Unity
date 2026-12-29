using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSitePairs
    {
        [Theory]
        [InlineData(2, false)]
        [InlineData(2, true)]
        [InlineData(14, false)]
        [InlineData(14, true)]
        public void SecondSiteVendorVsOwnedRoutes(int days, bool owned)
        {
            var s = SecondSite.Begin(3755, 0, 2, days);
            if (owned)
            {
                Assert.True(SecondSite.Apply(s, 0));
                Assert.True(SecondSite.Apply(s, 1));
                Assert.True(SecondSite.Apply(s, 2));
                Assert.True(SecondSite.Apply(s, 3));
                Assert.Equal("annex", s.GetString("location", ""));
            }
            else
            {
                Assert.True(SecondSite.Apply(s, 4));
                Assert.Equal("vendor", s.GetString("location", ""));
            }
            Assert.True(SecondSite.Apply(s, 5));
        }
    }
}
