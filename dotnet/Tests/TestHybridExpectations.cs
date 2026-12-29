using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHybridExpectations
    {
        [Fact]
        public void StaffExpectations_ScoreBasicVsAdequateStations()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5500, Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 }, Studio = StudioLayout.Seed() };
            s.Studio["open_floor"] = true;
            OfficeClock.Ensure(s.State);
            Assert.True(s.Recruit("dev", 2));
            var dev = s.Employees()[1];
            var basic = Hr99Case.Put(s, "desk", new[] { 2, 4 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            var adeq = Hr99Case.Put(s, "desk", new[] { 6, 6 }, new Dictionary<string, object> { ["pc_tier"] = 2, ["parts"] = new Dictionary<string, object> { ["monitor"] = 2, ["lamp"] = 0 } });

            var mBasic = StaffExpectations.Measure(s.State, dev, basic);
            var mAdeq = StaffExpectations.Measure(s.State, dev, adeq);
            Assert.True(mAdeq.GetDouble("coverage") > mBasic.GetDouble("coverage"));
            Assert.True(mAdeq.GetDouble("factor") > mBasic.GetDouble("factor"));
            Assert.Equal("senior", mAdeq.GetString("level", ""));
            Assert.Empty(mAdeq.GetList("missing"));
        }
    }
}
