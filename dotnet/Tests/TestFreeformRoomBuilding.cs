using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFreeformRoomBuilding
    {
        private static Shift Live()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true));
            return s;
        }

        [Fact]
        public void EnclosureAndEditing_ChargeOncePreserveIdsAndRejectInvalidBounds()
        {
            var s = Live();
            var roomOp = new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } };
            Assert.Equal(168, StudioLayout.Amount(s.Studio, roomOp));
            Assert.True(s.StudioAction(roomOp));

            var expandOp = new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 4, 4 } };
            Assert.Equal(44, StudioLayout.Amount(s.Studio, expandOp));
            Assert.True(s.StudioAction(expandOp));

            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 2, 3 } }));
            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 12, 8, 3, 3 } }));

            var s2 = Live();
            var rackId = $"i{s2.Studio.GetInt("next", 1)}";
            Assert.True(s2.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0, ["tier"] = 0 }));
            var acId = $"i{s2.Studio.GetInt("next", 1)}";
            Assert.True(s2.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "ac", ["pos"] = new List<object> { 0, 3 }, ["rot"] = 0, ["tier"] = 0 }));

            var open = CloudDatacenter.Snapshot(s2.State);
            Assert.Equal(1, open.GetInt("open_racks", 0));
            Assert.Equal(1, open.GetInt("open_ac", 0));
            Assert.True(s2.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 0, 1, 3, 3 } }));
            var enclosed = CloudDatacenter.Snapshot(s2.State);
            Assert.Equal(0, enclosed.GetInt("open_racks", -1));
            Assert.Equal(1, enclosed.GetInt("isolated_racks", 0));
            Assert.Equal(1, enclosed.GetInt("isolated_ac", 0));
            Assert.True(s2.Studio.GetDict("items").ContainsKey(rackId));
            Assert.True(s2.Studio.GetDict("items").ContainsKey(acId));
            Assert.NotEmpty(StudioLayout.Validate(s2.Studio));
        }
    }
}
