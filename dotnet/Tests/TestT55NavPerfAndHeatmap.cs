using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestT55NavPerfAndHeatmap
    {
        private static Vector3 CellCenter(int x, int y) => StudioLayout.Ground(new Vector2(x + 0.5f, y + 0.5f));

        private static void DrawDoorlessRoom(Shift s, int x0, int y0, int w, int h, string wtype = "office_std")
        {
            var spec = FreeformWalls.WallSpec(wtype);
            string kind = spec.GetString("kind", "office");
            for (int x = x0; x < x0 + w; x++)
            {
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = FreeformWalls.EdgeKey("h", x, y0), ["kind"] = kind, ["type"] = wtype }));
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = FreeformWalls.EdgeKey("h", x, y0 + h), ["kind"] = kind, ["type"] = wtype }));
            }
            for (int y = y0; y < y0 + h; y++)
            {
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = FreeformWalls.EdgeKey("v", x0, y), ["kind"] = kind, ["type"] = wtype }));
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = FreeformWalls.EdgeKey("v", x0 + w, y), ["kind"] = kind, ["type"] = wtype }));
            }
        }

        [Fact]
        public void EmptyLotConnectedComponentNavIsFastAndAccurate()
        {
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, Hr99Case.Profile));
            s.Cash += 100000;

            DrawDoorlessRoom(s, -10, -10, 4, 4);
            DrawDoorlessRoom(s, 14, -8, 4, 4);
            DrawDoorlessRoom(s, -8, 10, 4, 4);
            DrawDoorlessRoom(s, 15, 12, 4, 4);

            var d = s.Studio;
            var startOut = CellCenter(0, 0);
            Assert.NotEmpty(StudioNavigation.ClickWalkPath(d, startOut, CellCenter(2, 2)));

            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 30; i++)
            {
                int tx = -4 + (i % 10);
                int tz = -3 + (i / 10) * 3;
                var p = StudioNavigation.ClickWalkPath(d, startOut, CellCenter(tx, tz));
                Assert.NotEmpty(p);
            }
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Outside nav too slow: {sw.ElapsedMilliseconds}ms");

            var insideCenter = CellCenter(-8, -8);
            Assert.Empty(StudioNavigation.ClickWalkPath(d, startOut, insideCenter));
            Assert.Empty(StudioNavigation.ClickWalkPath(d, insideCenter, startOut));
        }
    }
}
