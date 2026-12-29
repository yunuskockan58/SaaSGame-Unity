using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestDisplayUi
    {
        [Fact]
        public void CoreRuntime_HasValidSpeedPresetsForHudDisplay()
        {
            CoreHooks.EnsureInitialized();
            Assert.Contains(0, OfficeClock.Speeds);
            Assert.Contains(1, OfficeClock.Speeds);
            Assert.Contains(2, OfficeClock.Speeds);
            Assert.Contains(4, OfficeClock.Speeds);
            Assert.Contains(8, OfficeClock.Speeds);
        }
    }
}
