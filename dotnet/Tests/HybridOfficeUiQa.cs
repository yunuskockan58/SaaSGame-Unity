using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class HybridOfficeUiQa
    {
        [Fact]
        public void SharedDesk_ReserveSwitchRotateMoveAndStoreFlow()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.Founder = new Dictionary<string, object>
            {
                ["name"] = "Ada", ["company"] = "Işık Sistemleri", ["skill"] = 0, ["color"] = 2,
            };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(s.Recruit("systems", 2));
            Assert.True(s.Recruit("dev", 1));
            var deskId = Hr99Case.Put(s, "desk", new[] { 2, 4 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            var money = s.Cash;

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = deskId, ["worker"] = "systems" }));
            Assert.Equal("systems", s.Studio.GetDict("items").GetDict(deskId).GetString("worker", ""));
            Assert.Equal(money, s.Cash);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = deskId, ["worker"] = "" }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "reserve_slot", ["id"] = deskId, ["weekday"] = 0, ["half"] = "am", ["worker"] = "systems" }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "reserve_slot", ["id"] = deskId, ["weekday"] = 0, ["half"] = "pm", ["worker"] = "dev" }));

            var bookings = HybridDesk.Bookings(s.Studio, deskId);
            Assert.Equal("systems", bookings.GetString("0:am", ""));
            Assert.Equal("dev", bookings.GetString("0:pm", ""));
            Assert.Equal(money, s.Cash);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "move", ["id"] = deskId, ["pos"] = new List<object> { 7, 5 }, ["rot"] = 1 }));
            Assert.Equal(1, s.Studio.GetDict("items").GetDict(deskId).GetInt("rot", 0));
            Assert.Equal(money, s.Cash);

            // Clearing bookings allows storing the desk into depot.
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "reserve_slot", ["id"] = deskId, ["weekday"] = 0, ["half"] = "am", ["worker"] = "" }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "reserve_slot", ["id"] = deskId, ["weekday"] = 0, ["half"] = "pm", ["worker"] = "" }));
            var storeReason = s.StudioReason(new Dictionary<string, object> { ["op"] = "store", ["id"] = deskId });
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "store", ["id"] = deskId }), $"store failed: {storeReason}");
            Assert.False(s.Studio.GetDict("items").ContainsKey(deskId));
            Assert.Equal(2, s.Studio.GetDict("depot").Count);
            Assert.Equal(money, s.Cash);
        }
    }
}
