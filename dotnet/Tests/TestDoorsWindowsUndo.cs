using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestDoorsWindowsUndo
    {
        private static void Build2x2Office(Dictionary<string, object> d, int x0, int y0, string wtype = "office_std")
        {
            var edges = new List<string>();
            for (var dx = 0; dx < 2; dx++)
            {
                edges.Add(FreeformWalls.EdgeKey("h", x0 + dx, y0));
                edges.Add(FreeformWalls.EdgeKey("h", x0 + dx, y0 + 2));
            }
            for (var dy = 0; dy < 2; dy++)
            {
                edges.Add(FreeformWalls.EdgeKey("v", x0, y0 + dy));
                edges.Add(FreeformWalls.EdgeKey("v", x0 + 2, y0 + dy));
            }
            foreach (var ek in edges)
            {
                var a = new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = ek, ["kind"] = "office", ["type"] = wtype };
                Assert.Equal("", StudioLayout.Reason(d, a, 10000));
                Assert.True(StudioLayout.Apply(d, a, 10000));
            }
        }

        [Fact]
        public void DoorTypesAndWindows_AffectRoomInsulationPrestigeAndDaylightCap()
        {
            CoreHooks.EnsureInitialized();
            var dt = FreeformWalls.WallCatalog().GetDict("door_types");
            Assert.Equal(20, dt.GetDict("wood").GetInt("cost", 0));
            Assert.Equal(45, dt.GetDict("glass").GetInt("cost", 0));
            Assert.Equal(60, dt.GetDict("tech_steel").GetInt("cost", 0));

            var d = StudioLayout.Seed();
            Build2x2Office(d, 1, 1);
            var baseRooms = FreeformWalls.DetectRooms(d, null);
            Assert.Single(baseRooms);
            var basePrestige = baseRooms[0].GetInt("prestige_score", 0);
            var baseSound = baseRooms[0].GetDouble("sound_insulation", 0.0);

            var ek = FreeformWalls.EdgeKey("h", 1, 1);
            Assert.Equal(20, StudioLayout.Amount(d, new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = ek, ["door"] = true, ["door_type"] = "wood" }));
            Assert.True(StudioLayout.Apply(d, new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = ek, ["door"] = true, ["door_type"] = "wood" }, 1000));

            var glassOp = new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = ek, ["door"] = true, ["door_type"] = "glass" };
            Assert.Equal(25, StudioLayout.Amount(d, glassOp));
            Assert.True(StudioLayout.Apply(d, glassOp, 1000));
            var rGlass = FreeformWalls.DetectRooms(d, null)[0];
            Assert.Equal(basePrestige + 1, rGlass.GetInt("prestige_score", 0));
            Assert.True(rGlass.GetDouble("sound_insulation", 0.0) > baseSound);

            // Window on door edge rejected.
            Assert.NotEqual("", StudioLayout.Reason(d, new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = ek, ["window"] = true }, 1000));

            // 5 windows cap daylight at 0.12.
            var winEdges = new[]
            {
                FreeformWalls.EdgeKey("h", 2, 1),
                FreeformWalls.EdgeKey("h", 1, 3),
                FreeformWalls.EdgeKey("h", 2, 3),
                FreeformWalls.EdgeKey("v", 1, 1),
                FreeformWalls.EdgeKey("v", 3, 1),
            };
            foreach (var we in winEdges)
                Assert.True(StudioLayout.Apply(d, new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = we, ["window"] = true }, 1000));
            var rm5 = FreeformWalls.DetectRooms(d, null)[0];
            Assert.Equal(5, rm5.GetInt("window_count", 0));
            Assert.True(Math.Abs(rm5.GetDouble("daylight_bonus", 0.0) - 0.12) < 0.0001);
            Assert.NotEmpty(StudioLayout.Validate(JsonHelper.ParseDict(JsonHelper.Stringify(d))));
        }
    }
}
