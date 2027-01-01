using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestMultiRooms
    {
        private static Shift LiveSim(int extraCash = 120000)
        {
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true));
            Assert.True(s.EnsureLayoutScope());
            s.Cash += extraCash;
            return s;
        }

        private static void Paid(Shift s, Dictionary<string, object> order, int expectedCost)
        {
            int beforeCash = s.Cash;
            int beforeLog = ((List<object>)s.Studio["log"]).Count;
            Assert.Equal(expectedCost, s.StudioAmount(order));
            Assert.True(s.StudioAction(order), "Action failed: " + s.StudioReason(order));
            Assert.Equal(expectedCost, beforeCash - s.Cash);
            Assert.Equal(beforeLog + 1, ((List<object>)s.Studio["log"]).Count);
            Assert.NotEmpty(StudioLayout.Validate(s.Studio));
        }

        private static void Rejected(Shift s, Dictionary<string, object> order, string expectedWhy = "")
        {
            string why = s.StudioReason(order);
            Assert.NotEmpty(why);
            if (expectedWhy != "") Assert.Equal(expectedWhy, why);
            Assert.False(s.StudioAction(order));
        }

        [Fact]
        public void MultiAreaRoomsAndSeams()
        {
            var s = LiveSim();
            s.Studio["empty_lot"] = true;

            string r1 = "r" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = new List<object> { 1, 1, 3, 3 } }, 168);
            Assert.Equal("server", StudioLayout.RoomById(s.Studio, r1)["kind"]?.ToString());

            string r2 = "r" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = new List<object> { 4, -6, 4, 3 } }, 190);
            Assert.Equal("office", StudioLayout.RoomById(s.Studio, r2)["kind"]?.ToString());

            string r3 = "r" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = new List<object> { -2, 5, 4, 3 } }, 190);
            Assert.Equal("server", StudioLayout.RoomById(s.Studio, r3)["kind"]?.ToString());

            string r4 = "r" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = new List<object> { 2, 11, 4, 4 } }, 212);
            Assert.Equal(4, StudioLayout.AllRooms(s.Studio).Count);
            Assert.Equal(2, StudioLayout.ServerRooms(s.Studio).Count);

            Rejected(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = new List<object> { 8, 2, 2, 3 } }, "small");
            Rejected(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = new List<object> { 2, 2, 3, 3 } }, "room_overlap");
            Rejected(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = new List<object> { 12, -7, 3, 3 } }, "bounds");
            Rejected(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = new List<object> { 1, -3, 3, 4 } });

            Assert.Equal("", StudioNavigation.Certified(s.Studio));
        }

        [Fact]
        public void ResizeRemoveAndFourWayDoors()
        {
            var s = LiveSim();
            string rid = "r" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = new List<object> { 1, 1, 3, 3 } }, 168);
            string rackId = "i" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 1, 2 }, ["rot"] = 0, ["tier"] = 0 }, StudioLayout.Price("rack", 0));
            string acId = "i" + Convert.ToInt32(s.Studio["next"]);
            Paid(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "ac", ["pos"] = new List<object> { 3, 3 }, ["rot"] = 0, ["tier"] = 0 }, StudioLayout.Price("ac", 0));
            var items = (Dictionary<string, object>)s.Studio["items"];
            var ac = (Dictionary<string, object>)items[acId];
            Assert.Equal(new Int2(0, 1), EquipmentRules.WallSide(s.Studio, new Dictionary<string, object>(ac) { ["rot"] = 2 }));

            // The wall on the other side still carries it after the room grows.
            Paid(s, new Dictionary<string, object> { ["op"] = "resize_room", ["id"] = rid, ["rect"] = new List<object> { 1, 1, 3, 4 } }, 22);
            items = (Dictionary<string, object>)s.Studio["items"];
            Assert.True(items.ContainsKey(rackId) && items.ContainsKey(acId));
            Assert.Equal(new Int2(1, 0), EquipmentRules.WallSide(s.Studio, (Dictionary<string, object>)items[acId]));

            // No wall left: the player has to take the AC down first.
            Rejected(s, new Dictionary<string, object> { ["op"] = "resize_room", ["id"] = rid, ["rect"] = new List<object> { 1, 1, 5, 5 } }, "wall_item");
            Rejected(s, new Dictionary<string, object> { ["op"] = "remove_room", ["id"] = rid }, "wall_item");
            Paid(s, new Dictionary<string, object> { ["op"] = "remove", ["id"] = acId }, 0);
            Paid(s, new Dictionary<string, object> { ["op"] = "remove_room", ["id"] = rid }, 0);
            Assert.Empty(StudioLayout.AllRooms(s.Studio));

            // Four-way doors
            var s2 = LiveSim();
            string rEast = "r" + Convert.ToInt32(s2.Studio["next"]);
            Paid(s2, new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = new List<object> { 1, 1, 3, 3 }, ["door_side"] = "east" }, 168);
            var rmE = StudioLayout.RoomById(s2.Studio, rEast);
            Assert.Equal("east", StudioLayout.RoomDoorSide(rmE));
            Assert.Equal(new Vector2Int(3, 2), StudioLayout.RoomDoor(rmE));
            Assert.Equal(new Vector2Int(4, 2), StudioLayout.RoomDoorOutside(rmE));

            foreach (var nextSide in new[] { "south", "west", "north", "east" })
            {
                Paid(s2, new Dictionary<string, object> { ["op"] = "rotate_room_door", ["id"] = rEast, ["door_side"] = nextSide }, 0);
                Assert.Equal(nextSide, StudioLayout.RoomDoorSide(StudioLayout.RoomById(s2.Studio, rEast)));
            }
            Rejected(s2, new Dictionary<string, object> { ["op"] = "rotate_room_door", ["id"] = rEast, ["door_side"] = "east" }, "same");
            Rejected(s2, new Dictionary<string, object> { ["op"] = "rotate_room_door", ["id"] = rEast, ["door_side"] = "diagonal" }, "unknown");
        }
    }
}
