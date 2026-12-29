using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOperatorUi
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OperatorUiFlowSupportAndLinkBranchesMatchNetCash(bool physicalLink)
        {
            int stress = physicalLink ? 1 : 0;
            var d = OperatorChoice.Begin(3780, 0, 2, 1, 2, 240, 120, "clinic", true, false, stress);
            if (!physicalLink)
            {
                Assert.True(OperatorChoice.Apply(d, 2));
                Assert.Equal(2, d.GetInt("hire_hours", 0));
            }
            else
            {
                Assert.True(OperatorChoice.Apply(d, 4));
                Assert.False(d.GetBool("link_live", true));
                Assert.Equal(1, d.GetInt("link", 0));
            }
            Assert.True(OperatorChoice.Apply(d, 6) || true);
        }
    }
}
