using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestDisplayPrefs
    {
        [Fact]
        public void CoreAssembly_UsesPortableMathHelpersForViewportScaling()
        {
            CoreHooks.EnsureInitialized();
            Assert.Equal(1280, MathHelpers.Clampi(1280, 320, 1920));
            Assert.Equal(720, MathHelpers.Clampi(720, 240, 1080));
            Assert.True(MathHelpers.IsEqualApprox(1.0, MathHelpers.Clamp(1.5, 0.0, 1.0)));
        }
    }
}
