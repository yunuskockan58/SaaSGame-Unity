using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class VisualIntegrityUiQa
    {
        [Fact]
        public void ThreeTierDesksAndVariedRosterConfigureCleanly()
        {
            var s = new Shift();
            s.Cash = 12000;
            s.EnsureLayoutScope();
            var positions = new[] { new[] { 2, 3 }, new[] { 6, 3 }, new[] { 10, 3 } };
            for (int tier = 0; tier < 3; tier++)
            {
                var parts = new Dictionary<string, object>();
                if (tier == 0) { parts["lamp"] = 0; parts["headset"] = 0; }
                else if (tier == 1) { parts["lamp"] = 0; }
                Assert.True(s.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["tier"] = tier, ["pc_tier"] = tier,
                    ["parts"] = parts, ["pos"] = new List<object> { positions[tier][0], positions[tier][1] }, ["rot"] = 0
                }));
            }
            s.Roster = new List<object>
            {
                new List<object> { "support", 0 },
                new List<object> { "dev", 1 },
                new List<object> { "network", 0 }
            };
            Assert.Equal(4, s.Employees().Count);
        }
    }
}
