using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSiteUi
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SiteUiVendorAndOwnedFlowsMatchContract(bool vendor)
        {
            int days = vendor ? 2 : 14;
            var s = SecondSite.Begin(3755, 0, 2, days);
            if (vendor)
            {
                Assert.True(SecondSite.Apply(s, 4));
                Assert.Equal("vendor", s.GetString("location", ""));
            }
            else
            {
                Assert.True(SecondSite.Apply(s, 0));
                Assert.Equal(1, s.GetInt("room", 0));
                Assert.True(SecondSite.Apply(s, 1));
                Assert.True(SecondSite.Apply(s, 2));
                Assert.True(s.GetBool("pending", false));
                Assert.True(SecondSite.Apply(s, 3));
                Assert.Equal("annex", s.GetString("location", ""));
            }
            Assert.True(SecondSite.Apply(s, 5));
        }
    }
}
