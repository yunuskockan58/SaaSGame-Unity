using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFloorCatalog
    {
        private static Shift MakeEmptyLot()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "FloorCo", ["skill"] = 1, ["color"] = 0 }));
            return s;
        }

        private static List<object> RectCells(int x0, int y0, int x1, int y1)
        {
            var outList = new List<object>();
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    outList.Add(new List<object> { x, y });
            return outList;
        }

        [Fact]
        public void FloorCatalog_HasFiveTypesAndComputesNetCostAndRefunds()
        {
            CoreHooks.EnsureInitialized();
            var ids = FloorTiles.Ids();
            Assert.Equal(5, ids.Count);
            Assert.Equal(18, FloorTiles.Spec("wood").GetInt("cost", 0));
            Assert.Equal(12, FloorTiles.Spec("tech_tile").GetInt("cost", 0));
            Assert.Equal(22, FloorTiles.Spec("acoustic_carpet").GetInt("cost", 0));
            Assert.Equal(10, FloorTiles.Spec("stone_path").GetInt("cost", 0));
            Assert.Equal(40, FloorTiles.Spec("marble").GetInt("cost", 0));

            var s = MakeEmptyLot();
            var startCash = s.Cash;
            var cmd = new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "wood", ["cells"] = RectCells(1, 1, 3, 2) };
            Assert.Equal(108, StudioLayout.Amount(s.Studio, cmd));
            Assert.True(s.StudioAction(cmd));
            Assert.Equal(startCash - 108, s.Cash);
            Assert.Equal("same", StudioLayout.Reason(s.Studio, cmd, s.Cash));

            var marbleCmd = new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "marble", ["cells"] = RectCells(1, 1, 2, 1) };
            Assert.Equal(62, StudioLayout.Amount(s.Studio, marbleCmd));
            Assert.True(s.StudioAction(marbleCmd));
            Assert.Equal("marble", FloorTiles.FloorAt(s.Studio, new Vector2Int(1, 1)));
            Assert.Equal("wood", FloorTiles.FloorAt(s.Studio, new Vector2Int(3, 1)));

            Assert.Equal("unknown", StudioLayout.Reason(s.Studio, new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "lava", ["cells"] = RectCells(1, 1, 1, 1) }, s.Cash));
            Assert.Equal("bounds", StudioLayout.Reason(s.Studio, new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "wood", ["cells"] = RectCells(50, 50, 50, 50) }, s.Cash));
            Assert.Equal("cash", StudioLayout.Reason(s.Studio, new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "marble", ["cells"] = RectCells(0, 0, 0, 0) }, 10));
        }

        [Fact]
        public void RoomFloorStats_AverageComfortPrestigeNoiseAndHeat()
        {
            var s = MakeEmptyLot();
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "acoustic_carpet", ["cells"] = new List<object> { new List<object> { 0, 0 }, new List<object> { 1, 0 } } }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "tech_tile", ["cells"] = new List<object> { new List<object> { 0, 1 } } }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "marble", ["cells"] = new List<object> { new List<object> { 1, 1 } } }));
            var stats = FloorTiles.RoomFloorStats(s.Studio, new List<object> { new Int2(0, 0), new Int2(1, 0), new Int2(0, 1), new Int2(1, 1), new Int2(2, 2) });
            Assert.Equal(4, stats.GetInt("has_floor_count", 0));
            Assert.True(Math.Abs(stats.GetDouble("comfort_avg") - 0.75) < 0.001);
            Assert.Equal(4, stats.GetInt("prestige_sum", 0));
            Assert.True(Math.Abs(stats.GetDouble("noise_absorb_avg") - 0.10) < 0.001);
            Assert.True(Math.Abs(stats.GetDouble("heat_mod_avg") - (-0.0375)) < 0.001);
        }
    }
}
