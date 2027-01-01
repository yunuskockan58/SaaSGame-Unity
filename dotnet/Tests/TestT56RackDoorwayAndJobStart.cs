using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestT56RackDoorwayAndJobStart
    {
        private static void BuildBoxRoom(Shift s, int x0, int y0, int w, int h, string wallType = "office_std")
        {
            var edges = FreeformWalls.BoxEdges(new Vector2Int(x0, y0), new Vector2Int(x0 + w - 1, y0 + h - 1));
            string kind = FreeformWalls.WallSpec(wallType).GetString("kind", "office");
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "add_walls", ["edges"] = new List<object>(edges), ["kind"] = kind, ["type"] = wallType
            }));
        }

        [Fact]
        public void RackActiveEverywhereAndUninsulatedOfficePenalty()
        {
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, Hr99Case.Profile));
            s.Cash += 100000;
            BuildBoxRoom(s, 0, 0, 5, 5, "office_std");
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = "h:2,5", ["door"] = true, ["door_type"] = "wood" }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 1, 1 }, ["rot"] = 0 }));
            ModularRacks.StockOldCabinets(s.State);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0 }));

            string rackId = "", deskId = "";
            foreach (var kv in s.Studio.GetDict("items"))
            {
                var k = ((Dictionary<string, object>)kv.Value).GetString("kind");
                if (k == "rack") rackId = kv.Key;
                else if (k == "desk") deskId = kv.Key;
            }
            Assert.NotEmpty(rackId);
            Assert.NotEmpty(deskId);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "pc", ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0, ["desk"] = deskId, ["tier"] = 0 }));

            var rd = LiveHardware.RackReading(s.State, s.Studio, rackId);
            Assert.True(rd.GetBool("online", false));
            var cond = WorkstationConditions.Measure(s.State, deskId);
            Assert.True(cond.GetDouble("noise", 0) >= 0.35);
            Assert.True(cond.GetDouble("climate", 0) >= 27.0);
        }

        [Fact]
        public void DoorwayCrossingAcrossThreeConnectedRooms()
        {
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, Hr99Case.Profile));
            s.Cash += 100000;
            BuildBoxRoom(s, 0, 0, 4, 4, "office_std");
            BuildBoxRoom(s, 4, 0, 4, 4, "office_std");
            BuildBoxRoom(s, 0, 4, 4, 4, "office_std");
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = "v:4,2", ["door"] = true, ["door_type"] = "wood" }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = "h:2,4", ["door"] = true, ["door_type"] = "wood" }));

            var r1 = StudioLayout.Ground(new Vector2(1.5f, 1.5f));
            var r2 = StudioLayout.Ground(new Vector2(5.5f, 1.5f));
            var r3 = StudioLayout.Ground(new Vector2(1.5f, 5.5f));
            Assert.NotEmpty(StudioNavigation.ClickWalkPath(s.Studio, r1, r2));
            Assert.NotEmpty(StudioNavigation.ClickWalkPath(s.Studio, r2, r1));
            Assert.NotEmpty(StudioNavigation.ClickWalkPath(s.Studio, r1, r3));
            Assert.NotEmpty(StudioNavigation.ClickWalkPath(s.Studio, r3, r1));
        }
    }
}
