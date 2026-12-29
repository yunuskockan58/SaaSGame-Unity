using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRivalFixtureV9
    {
        [Fact]
        public void SecondSiteTransitionsCleanly()
        {
            var s = SecondSite.Begin(3755, 0, 2, 14);
            Assert.True(SecondSite.Apply(s, 0));
            Assert.True(SecondSite.Apply(s, 1));
            Assert.True(SecondSite.Apply(s, 2));
            Assert.True(SecondSite.Apply(s, 3));
            Assert.True(SecondSite.Apply(s, 5));
            Assert.Equal("annex", s.GetString("location", ""));
        }
    }
}
