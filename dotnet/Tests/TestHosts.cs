using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHosts
    {
        [Fact]
        public void HostRoom_ValidatesGatesThermalsSpaceAndReplay()
        {
            CoreHooks.EnsureInitialized();
            var g = new Dictionary<string, object> { ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true };
            var m = new Dictionary<string, object> { ["closed"] = true, ["temp"] = 22, ["mode"] = "normal" };
            var s = HostRoom.Seed(g, m);
            Assert.Empty(HostRoom.Seed(g, new Dictionary<string, object> { ["closed"] = false }));
            Assert.Single(HostRoom.Seed(new Dictionary<string, object> { ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = false }, m).GetDict("assign"));
            Assert.False(HostRoom.Apply(s, "rack", 900));
            Assert.Equal(0, s.GetInt("spent", 0));
            Assert.True(HostRoom.Apply(s, "rack", 3000));
            Assert.True(HostRoom.Apply(s, $"{HostRoom.ROTA}|rack", 2050));
            Assert.Equal("cpu", HostRoom.Reason(s, $"{HostRoom.ROTA}|annex", 2050));

            var wall = s.Duplicate(true);
            var tower = s.Duplicate(true);
            HostRoom.Apply(wall, "wall", 2050);
            HostRoom.Apply(tower, "tower", 2050);
            for (var i = 0; i < 24; i++)
            {
                HostRoom.Apply(s, "hour", 2050);
                HostRoom.Apply(wall, "hour", 1750);
                HostRoom.Apply(tower, "hour", 1400);
            }
            Assert.True(s.GetDouble("temp") > wall.GetDouble("temp"));
            Assert.True(wall.GetDouble("temp") > tower.GetDouble("temp"));
            Assert.False(HostRoom.Apply(wall, "tower", 5000));
            Assert.True(HostRoom.Valid(s, g, m, 3000, 2050));
            Assert.False(HostRoom.Valid(s, g, m, 3000, 3000));
        }
    }
}
