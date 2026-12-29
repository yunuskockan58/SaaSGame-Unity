using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class RoombuildUiQa
    {
        [Fact]
        public void OpenFloorRackAndAc_BecomeIsolatedWhenRoomBuiltAndResized()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 6000 };
            Assert.True(Saas109Case.Start(s, true, false, true));

            var rack = Hr99Case.Put(s, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["tier"] = 0 });
            var ac = Hr99Case.Put(s, "ac", new[] { 9, 3 }, new Dictionary<string, object> { ["tier"] = 1 });
            var snap = CloudDatacenter.Snapshot(s.State);
            Assert.Equal(1, snap.GetInt("open_racks", 0));
            Assert.Equal(1, snap.GetInt("open_ac", 0));
            Assert.Empty(s.Studio.GetList("room"));
            Assert.Equal("open", CloudDatacenter.Location(s.Studio, s.Studio.GetDict("items").GetDict(rack)));

            // Small invalid 2x2 room must be rejected.
            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 6, 1, 2, 2 } }));

            // Build valid 4x3 room enclosing rack and ac.
            var buildOrder = new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 6, 1, 4, 3 } };
            var firstPrice = StudioLayout.Amount(s.Studio, buildOrder);
            var cashBefore = s.Cash;
            Assert.True(s.StudioAction(buildOrder));
            Assert.Equal(cashBefore - firstPrice, s.Cash);

            snap = CloudDatacenter.Snapshot(s.State);
            Assert.Equal(1, snap.GetInt("isolated_racks", 0));
            Assert.Equal(1, snap.GetInt("isolated_ac", 0));
            Assert.Equal("isolated", CloudDatacenter.Location(s.Studio, s.Studio.GetDict("items").GetDict(rack)));

            // Resize room to 5x3.
            var resizeOrder = new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 6, 1, 5, 3 } };
            var delta = StudioLayout.Amount(s.Studio, resizeOrder);
            Assert.Equal(22, delta);
            Assert.True(s.StudioAction(resizeOrder));
            Assert.Equal(cashBefore - firstPrice - delta, s.Cash);
        }
    }
}
