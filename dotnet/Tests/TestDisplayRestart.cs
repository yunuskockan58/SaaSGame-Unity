using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestDisplayRestart
    {
        [Fact]
        public void CoreHooks_InitializationIsIdempotentAcrossRestarts()
        {
            CoreHooks.EnsureInitialized();
            CoreHooks.EnsureInitialized();
            Assert.True(CoreHooks.Initialized);
        }
    }
}
