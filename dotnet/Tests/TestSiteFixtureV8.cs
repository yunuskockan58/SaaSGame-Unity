using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSiteFixtureV8
    {
        [Fact]
        public void OperatorChoiceFinaleSetsRetainedFlags()
        {
            var d = OperatorChoice.Begin(3780, 0, 2, 1, 2, 240, 120, "clinic", true, false, 1);
            Assert.True(OperatorChoice.Apply(d, 4));
            Assert.True(OperatorChoice.Apply(d, 5));
            Assert.True(OperatorChoice.Apply(d, 6));
            Assert.Equal(1, d.GetInt("stress", -1));
        }
    }
}
