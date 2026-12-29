using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHybridCrewEdges
    {
        [Fact]
        public void FounderStationFree_AndOvertimeExcludeHybridWorkers()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5500, Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 }, Studio = StudioLayout.Seed() };
            s.Studio["open_floor"] = true;
            OfficeClock.Ensure(s.State);
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 2, 4 }, ["rot"] = 0 }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "reserve_slot", ["id"] = "i1", ["weekday"] = 0, ["half"] = "pm", ["worker"] = "systems" }));
            s.Offer(1);
            Assert.True(OfficeClock.Start(s.State, "client"));

            Assert.True(OfficeClock.FounderStationFree(s.State, "i1", 719.0));
            Assert.False(OfficeClock.FounderStationFree(s.State, "i1", 780.0));

            s.Office["minute"] = OfficeClock.Close;
            var q = OfficeClock.OvertimeQuote(s.State);
            Assert.False(q.GetBool("available", true));
            Assert.Equal(0, q.GetInt("premium", -1));
            Assert.True(s.Recruit("dev", 0));
            q = OfficeClock.OvertimeQuote(s.State);
            Assert.True(q.GetBool("available", false));
            Assert.True(q.GetInt("premium", 0) > 0);
        }
    }
}
