using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHybridManagement
    {
        [Fact]
        public void TargetedEquipmentPurchaseAndInstallAreTwoExplicitActions()
        {
            var s = new Shift();
            s.Cash = 5000;
            s.EnsureLayoutScope();
            Assert.True(s.Recruit("dev", 2));
            string a = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 0,
                ["pos"] = new List<object> { 2, 4 },
                ["rot"] = 0
            }));
            string b = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 0,
                ["pos"] = new List<object> { 6, 6 },
                ["rot"] = 0
            }));

            int before = s.Cash;
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "stock", ["kind"] = "pc", ["tier"] = 2 }));
            int pcPrice = StudioLayout.Price("pc", 2);
            Assert.Equal(before - pcPrice, s.Cash);
            Assert.Equal(0, Convert.ToInt32(StudioLayout.Computer(s.Studio, b).GetValueOrDefault("tier", 0)));

            string pcStockId = "i" + (Convert.ToInt32(s.Studio["next"]) - 1);
            int paid = s.Cash;
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "upgrade", ["id"] = pcStockId, ["desk"] = b }));
            Assert.Equal(paid, s.Cash);
            Assert.Equal(2, Convert.ToInt32(StudioLayout.Computer(s.Studio, b).GetValueOrDefault("tier", 0)));
            Assert.Equal(0, Convert.ToInt32(StudioLayout.Computer(s.Studio, a).GetValueOrDefault("tier", 0)));

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "stock", ["kind"] = "monitor", ["tier"] = 2 }));
            int post = s.Cash;
            Assert.Equal(paid - StudioLayout.Price("monitor", 2), post);
            string monStockId = "i" + (Convert.ToInt32(s.Studio["next"]) - 1);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "install", ["id"] = monStockId, ["desk"] = b }));
            Assert.Equal(post, s.Cash);
            Assert.Equal(2, Convert.ToInt32(StudioLayout.Parts(s.Studio, b)["monitor"]));
            Assert.False(StudioLayout.Parts(s.Studio, a).ContainsKey("monitor"));
        }
    }
}
