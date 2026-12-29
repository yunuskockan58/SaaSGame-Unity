using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFounderEdges
    {
        [Fact]
        public void FounderActions_RespectDeskMoveCoffeeAndBlockedRoutes()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5000 };
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "Avlu", ["skill"] = 0, ["color"] = 1 };
            OfficeClock.Ensure(s.State);

            var deskId = Hr99Case.Put(s, "desk", new[] { 2, 2 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "move", ["id"] = deskId, ["pos"] = new List<object> { 7, 4 }, ["rot"] = 1 }));
            Hr99Case.Put(s, "coffee", new[] { 2, 0 });
            Assert.Equal("", StudioNavigation.Certified(s.Studio));

            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            OfficeClock.Advance(s.State, 22.5, true);
            Assert.True(s.Office.GetDouble("done", 0.0) > 0.0);
        }
    }
}
