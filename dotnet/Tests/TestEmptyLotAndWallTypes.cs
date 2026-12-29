using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestEmptyLotAndWallTypes
    {
        private static Shift MakeEmptyLot()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "TestCo", ["skill"] = 1, ["color"] = 0 }));
            Assert.True(AreaRent.IsEmptyLot(s.Studio));
            Assert.Equal(5000, s.Cash);
            return s;
        }

        private static List<string> DrawRectRoom(Shift s, Rect2i r, string wtype)
        {
            var edges = new List<string>();
            for (var x = r.Position.X; x < r.End.X; x++)
            {
                edges.Add(FreeformWalls.EdgeKey("h", x, r.Position.Y));
                edges.Add(FreeformWalls.EdgeKey("h", x, r.End.Y));
            }
            for (var y = r.Position.Y; y < r.End.Y; y++)
            {
                edges.Add(FreeformWalls.EdgeKey("v", r.Position.X, y));
                edges.Add(FreeformWalls.EdgeKey("v", r.End.X, y));
            }
            var kind = FreeformWalls.WallSpec(wtype).GetString("kind", "office");
            foreach (var ek in edges)
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = ek, ["kind"] = kind, ["type"] = wtype }));
            return edges;
        }

        [Fact]
        public void EmptyLot_AreaRentScalesAt2PerSquareMeterAndDropsWhenOpened()
        {
            var s = MakeEmptyLot();
            s.Cash += 50000;
            Assert.Equal(0, AreaRent.Metrics(s.Studio, null).GetInt("total_m2", -1));
            Assert.Equal(0, AreaRent.Metrics(s.Studio, null).GetInt("monthly_rent", -1));

            var edges50 = DrawRectRoom(s, new Rect2i(0, 0, 10, 5), "office_std");
            Assert.Equal(50, AreaRent.Metrics(s.Studio, null).GetInt("total_m2", 0));
            Assert.Equal(100, AreaRent.Metrics(s.Studio, null).GetInt("monthly_rent", 0));

            DrawRectRoom(s, new Rect2i(0, -6, 10, 5), "office_std");
            Assert.Equal(100, AreaRent.Metrics(s.Studio, null).GetInt("total_m2", 0));
            Assert.Equal(200, AreaRent.Metrics(s.Studio, null).GetInt("monthly_rent", 0));

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "remove_wall", ["edge"] = edges50[0] }));
            Assert.Equal(50, AreaRent.Metrics(s.Studio, null).GetInt("total_m2", 0));
            Assert.Equal(100, AreaRent.Metrics(s.Studio, null).GetInt("monthly_rent", 0));
        }

        [Fact]
        public void InsulatedTechWalls_YieldIsolatedServerRoomAndCalendarCharge()
        {
            var s = MakeEmptyLot();
            s.Cash += 10000;
            DrawRectRoom(s, new Rect2i(1, 1, 1, 1), "insulated_tech");
            var rm = FreeformWalls.DetectRooms(s.Studio, null)[0];
            Assert.True(rm.GetDouble("sound_insulation", 0.0) >= 0.90);
            Assert.True(rm.GetDouble("thermal_insulation", 0.0) >= 0.95);
            Assert.True(rm.GetBool("is_isolated_tech", false));
            Assert.Equal("server", rm.GetString("kind", ""));

            var sCal = MakeEmptyLot();
            sCal.Cash += 10000;
            sCal.Office = new Dictionary<string, object> { ["day"] = 1 };
            CalendarLedger.Ensure(sCal.State, 1);
            DrawRectRoom(sCal, new Rect2i(0, 0, 10, 5), "office_std");
            Assert.Equal(160, CalendarLedger.EnterDay(sCal.State, 29));
            Assert.Equal(100, sCal.Office.GetDict("calendar").GetInt("area_rent_total", 0));
        }
    }
}
