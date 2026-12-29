using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests.Qa144
{
    public class Crew
    {
        [Fact]
        public void TurnaroundScenario_HasInheritedSupportEmployeeAtIndex()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(StartingScenarios.Start(s.State, Hr99Case.Profile, "turnaround"));
            var ix = Hr99Case.Index(s, "support");
            Assert.True(ix >= 0);
            Assert.Equal(8, s.Queue);
            Assert.Equal(2200, s.Cash);
            Assert.Equal("turnaround", StartingScenarios.Identity(s.State));
        }
    }
}
