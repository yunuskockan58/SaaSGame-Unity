using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class DepotUiQa
    {
        [Fact]
        public void StoredParts_QuoteSellReinstallStockAndUpgrade()
        {
            CoreHooks.EnsureInitialized();
            var sim = new Shift { Cash = 3000 };
            sim.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            sim.Studio = StudioLayout.Seed();
            sim.Studio["open_floor"] = true;
            sim.EnsureLayoutScope();
            OfficeClock.Ensure(sim.State);

            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["tier"] = 1, ["pc_tier"] = 2,
                ["parts"] = new Dictionary<string, object> { ["chair"] = 1, ["monitor"] = 1 },
                ["pos"] = new List<object> { 2, 1 }, ["rot"] = 0,
            }));
            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0,
                ["pos"] = new List<object> { 6, 1 }, ["rot"] = 0,
            }));
            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk",
                ["pos"] = new List<object> { 2, 5 }, ["rot"] = 0,
            }));

            CompanyInventory.RecordUse(sim.State, "i1", 14400);
            sim.Office["day"] = 51;
            var storeReason = sim.StudioReason(new Dictionary<string, object> { ["op"] = "store", ["id"] = "i1" });
            Assert.True(sim.StudioAction(new Dictionary<string, object> { ["op"] = "store", ["id"] = "i1" }), $"store failed: {storeReason}");
            Assert.Equal(4, sim.Studio.GetDict("depot").Count);

            var q = CompanyInventory.Quote(sim.State, "i2");
            Assert.Equal(320, q.GetInt("purchase_price", 0));
            Assert.Equal(70.0, q.GetDouble("condition", 0.0));
            Assert.Equal(5, q.GetInt("obsolescence", 0));
            Assert.Equal(50, q.GetInt("age_days", 0));
            Assert.Equal(148, q.GetInt("proceeds", 0));

            var opening = sim.Cash;
            Assert.True(sim.StudioAction(new Dictionary<string, object> { ["op"] = "sell", ["id"] = "i2" }));
            var wallet = sim.Cash;
            Assert.Equal(opening + 148, wallet);
            Assert.False(sim.Studio.GetDict("depot").ContainsKey("i2"));
            Assert.False(sim.StudioAction(new Dictionary<string, object> { ["op"] = "sell", ["id"] = "i2" }));

            var instReason = sim.StudioReason(new Dictionary<string, object>
            {
                ["op"] = "install", ["id"] = "i1",
                ["pos"] = new List<object> { 6, 4 }, ["rot"] = 0,
            });
            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "install", ["id"] = "i1",
                ["pos"] = new List<object> { 6, 4 }, ["rot"] = 0,
            }), $"install failed: {instReason}");
            Assert.True(sim.Studio.GetDict("items").ContainsKey("i1"));
            Assert.Equal(wallet, sim.Cash);

            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "stock", ["kind"] = "pc", ["tier"] = 2,
            }));
            Assert.Equal(wallet - 320, sim.Cash);
            var depot = sim.Studio.GetDict("depot");
            string newPcId = "";
            foreach (var kv in depot)
            {
                if (CompanyInventory.Quote(sim.State, kv.Key).GetInt("tier", -1) == 2)
                    newPcId = kv.Key;
            }
            Assert.NotEqual("", newPcId);
            Assert.True(sim.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "upgrade", ["id"] = newPcId, ["desk"] = "i5",
            }));
            Assert.Equal(wallet - 320, sim.Cash);
            Assert.Equal("i5", sim.Studio.GetDict("items").GetDict(newPcId).GetString("desk", ""));
        }
    }
}
