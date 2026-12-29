using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TemplateAreaUiQa
    {
        [Fact]
        public void FivePartTemplate_SavesPlacesBatchAndRedeploysPlantFree()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 15000 };
            s.Founder = new Dictionary<string, object>
            {
                ["name"] = "Deniz",
                ["company"] = "Kıyı Sistemleri",
                ["skill"] = 1,
                ["color"] = 2,
            };
            var extras = new Dictionary<string, object> { ["monitor"] = 1, ["headset"] = 0, ["lamp"] = 0 };
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["tier"] = 1,
                ["pc_tier"] = 1,
                ["parts"] = extras,
                ["pos"] = new List<object> { 9, 6 },
                ["rot"] = 0,
            }));
            var deskId = s.Studio.GetDict("items")
                .First(kv => kv.Value is Dictionary<string, object> d && d.GetString("kind", "") == "desk" && d.GetList("pos").Count == 2 && d.GetList("pos")[0].ToString() == "9")
                .Key;

            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "template_save",
                ["name"] = "Bulut ekibi",
                ["id"] = deskId,
            }));
            Assert.True(s.Studio.GetDict("templates").ContainsKey("Bulut ekibi"));

            var cashBeforePlant = s.Cash;
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "plant",
                ["pos"] = new List<object> { 11, 7 },
                ["rot"] = 0,
            }));
            var paidCash = s.Cash;
            Assert.True(paidCash < cashBeforePlant);
            var plantId = s.Studio.GetDict("items")
                .First(kv => kv.Value is Dictionary<string, object> d && d.GetString("kind", "") == "plant")
                .Key;

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "store", ["id"] = plantId }));
            Assert.True(s.Studio.GetDict("depot").ContainsKey(plantId));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "install",
                ["id"] = plantId,
                ["pos"] = new List<object> { 2, 4 },
                ["rot"] = 0,
            }));
            Assert.Equal(paidCash, s.Cash);
            Assert.True(s.Studio.GetDict("items").ContainsKey(plantId));
        }
    }
}
