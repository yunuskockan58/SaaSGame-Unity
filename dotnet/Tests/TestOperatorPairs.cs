using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOperatorPairs
    {
        [Fact]
        public void OperatorChoiceValidatesSupportAndPhysicalBranches()
        {
            var d = OperatorChoice.Begin(3780, 0, 2, 1, 2, 240, 120, "clinic", true, false, 0);
            Assert.Equal(0, d.GetInt("stress", -1));
            var dPhys = OperatorChoice.Begin(3780, 0, 2, 1, 2, 240, 120, "clinic", true, false, 1);
            Assert.Equal(1, dPhys.GetInt("stress", -1));
            Assert.True(OperatorChoice.Apply(d, 2));
            Assert.True(OperatorChoice.Apply(dPhys, 4));
            Assert.True(d.GetInt("hire_hours", 0) > 0);
            Assert.False(dPhys.GetBool("link_live", true));
        }
    }
}
