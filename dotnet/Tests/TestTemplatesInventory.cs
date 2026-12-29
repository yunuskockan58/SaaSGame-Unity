using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestTemplatesInventory
    {
        private const string Kit = "Gece Destek Ekibi";

        [Fact]
        public void TemplateSaveBatchPreviewAndDelete()
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 9000;
            Assert.True(s.Recruit("dev", 1));
            var parts = new Dictionary<string, object> { ["chair"] = 2, ["monitor"] = 1, ["headset"] = 0, ["lamp"] = 0 };
            var deskOp = new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["tier"] = 1, ["pc_tier"] = 2,
                ["pos"] = new List<object> { 1, 1 }, ["rot"] = 0, ["parts"] = parts
            };
            string orig = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(deskOp));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["worker"] = "dev", ["id"] = orig }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "template_save", ["id"] = orig, ["name"] = Kit }));
            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "template_save", ["id"] = orig, ["name"] = Kit }));

            var batch = new Dictionary<string, object>
            {
                ["op"] = "template_batch", ["name"] = Kit,
                ["from"] = new List<object> { 4, 4 }, ["to"] = new List<object> { 8, 6 }, ["rot"] = 0
            };
            var pv = StationTemplates.Preview(s.Studio, batch, s.Cash);
            Assert.Equal(4, pv.GetInt("count", 0));
            Assert.Equal("", pv.GetString("reason"));
            int total = pv.GetInt("total", 0);
            Assert.Equal(4 * (185 + 320 + 116 + 35 + 26), total);

            int bank = s.Cash;
            Assert.True(s.StudioAction(batch));
            Assert.Equal(bank - total, s.Cash);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "template_delete", ["name"] = Kit }));
            Assert.False(s.StudioAction(batch));
            Assert.NotEmpty(StudioLayout.Validate(s.Studio));
        }

        [Fact]
        public void InventoryConditionObsolescenceAndResale()
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            s.Cash = 5000;
            string desk = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["tier"] = 0, ["pc_tier"] = 0, ["pos"] = new List<object> { 2, 5 }, ["rot"] = 0 }));
            string spare = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "stock", ["kind"] = "pc", ["tier"] = 2 }));
            Assert.True(s.Studio.GetDict("depot").ContainsKey(spare));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "upgrade", ["id"] = spare, ["desk"] = desk }));

            var fresh = CompanyInventory.Quote(s.State, spare);
            CompanyInventory.RecordUse(s.State, desk, 480.0);
            var used = CompanyInventory.Quote(s.State, spare);
            Assert.True(used.GetDouble("condition") < fresh.GetDouble("condition"));
            Assert.True(used.GetInt("proceeds") < fresh.GetInt("proceeds"));
        }
    }
}
