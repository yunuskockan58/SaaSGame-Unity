using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCourtyardActor
    {
        [Fact]
        public void NewOffice_StartsWith5000AndValidEmptyFloor()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "Avlu", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = 5000,
            };
            OfficeClock.Ensure(s.State);
            Assert.Equal(5000, s.Cash);
            Assert.Equal("", StudioNavigation.Certified(s.Studio));
            Assert.True(s.Office.GetDouble("minute", 0.0) >= OfficeClock.Open);
        }
    }
}
