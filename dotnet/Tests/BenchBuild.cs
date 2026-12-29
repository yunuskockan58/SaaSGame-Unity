using System.Collections.Generic;
using System.Diagnostics;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class BenchBuild
    {
        [Fact]
        public void BuildPlacement_SixDesksAndSocialItems_StayFastAndValid()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 20000 };
            s.Founder = new Dictionary<string, object>
            {
                ["name"] = "Ada",
                ["company"] = "Test",
                ["skill"] = 0,
                ["color"] = 1,
            };
            var initialCount = s.Studio.GetDict("items").Count;
            var sw = Stopwatch.StartNew();

            for (var i = 0; i < 6; i++)
            {
                var tier = i % 3;
                var x = 1 + 4 * tier;
                var y = i < 3 ? 1 : 5;
                var op = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = "desk",
                    ["tier"] = tier,
                    ["pc_tier"] = 0,
                    ["pos"] = new List<object> { x, y },
                    ["rot"] = 0,
                };
                Assert.True(s.StudioAction(op), $"Desk {i} failed: {s.StudioReason(op)}");
            }
            var sSocial = new Shift { Cash = 20000 };
            sSocial.Founder = new Dictionary<string, object>(s.Founder);
            foreach (var kv in SocialZoneCase.Places)
            {
                var op = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = kv.Key,
                    ["pos"] = new List<object> { kv.Value[0], kv.Value[1] },
                    ["rot"] = 0,
                };
                Assert.True(sSocial.StudioAction(op), $"Social {kv.Key} failed: {sSocial.StudioReason(op)}");
            }
            sw.Stop();
            Assert.True(s.Studio.GetDict("items").Count >= initialCount + 6);
            Assert.Equal("", StudioNavigation.Certified(s.Studio));
            Assert.Equal("", StudioNavigation.Certified(sSocial.Studio));
            Assert.True(sw.ElapsedMilliseconds < 10000, $"Placement bench too slow: {sw.ElapsedMilliseconds}ms");
        }
    }
}
