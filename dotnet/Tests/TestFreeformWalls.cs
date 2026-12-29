using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFreeformWalls
    {
        [Fact]
        public void EdgeHelpers_FormatParseAndComputeEndpoints()
        {
            CoreHooks.EnsureInitialized();
            Assert.Equal("h:3,4", FreeformWalls.EdgeKey("h", 3, 4));
            Assert.Equal("v:-2,5", FreeformWalls.EdgeKey("v", -2, 5));
            var parsed = FreeformWalls.ParseEdge("h:3,4");
            Assert.Equal("h", parsed.GetString("orient", ""));
            Assert.Equal(3, parsed.GetInt("x", 0));
            Assert.Equal(4, parsed.GetInt("y", 0));
            Assert.Empty(FreeformWalls.ParseEdge("x:1,2"));
            Assert.Empty(FreeformWalls.ParseEdge("h:01,2"));
            Assert.Equal("h:2,3", FreeformWalls.EdgeBetween(new Vector2Int(2, 2), new Vector2Int(2, 3)));
            Assert.Equal("v:2,3", FreeformWalls.EdgeBetween(new Vector2Int(1, 3), new Vector2Int(2, 3)));
            Assert.Equal("", FreeformWalls.EdgeBetween(new Vector2Int(0, 0), new Vector2Int(2, 2)));
        }

        [Fact]
        public void LShapedServerRoom_DetectsEnclosureBlocksNavUntilDoorAndBreaksOnRemove()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true));
            s.Cash += 50000;

            var edges = new[] { "h:2,2", "h:3,2", "h:2,4", "h:3,3", "v:2,2", "v:2,3", "v:4,2" };
            foreach (var ek in edges)
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = ek, ["kind"] = "server" }));
            Assert.Empty(FreeformWalls.DetectRooms(s.Studio, null));

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = "v:3,3", ["kind"] = "server" }));
            var rooms = FreeformWalls.DetectRooms(s.Studio, null);
            Assert.Single(rooms);
            Assert.Equal("fw_2_2", rooms[0].GetString("id", ""));
            Assert.Equal("server", rooms[0].GetString("kind", ""));
            Assert.Equal(3, rooms[0].GetInt("area", 0));
            Assert.Equal("same", s.StudioReason(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = "v:3,3", ["kind"] = "server" }));

            var inside = StudioLayout.Ground(new System.Numerics.Vector2(2.5f, 3.5f));
            var outside = StudioLayout.Ground(new System.Numerics.Vector2(3.5f, 3.5f));
            Assert.True(StudioLayout.Obstructed(s.Studio, outside, inside));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = "v:3,3", ["door"] = true }));
            Assert.False(StudioLayout.Obstructed(s.Studio, outside, inside));
            Assert.Single(FreeformWalls.DetectRooms(s.Studio, null));

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "remove_wall", ["edge"] = "v:3,3" }));
            Assert.Empty(FreeformWalls.DetectRooms(s.Studio, null));
        }

        [Fact]
        public void BoxEdges_ProducesDeterministic8EdgesFor2x2Room()
        {
            CoreHooks.EnsureInitialized();
            var e1 = FreeformWalls.BoxEdges(new Vector2Int(2, 2), new Vector2Int(3, 3));
            var e2 = FreeformWalls.BoxEdges(new Vector2Int(3, 3), new Vector2Int(2, 2));
            Assert.Equal(e1, e2);
            Assert.Equal(8, e1.Count);
        }
    }
}
