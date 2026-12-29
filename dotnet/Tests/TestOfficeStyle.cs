using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOfficeStyle
    {
        private static Shift FreshShift(int cash = 2500)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "StyleQA", ["skill"] = 0, ["color"] = 1 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 9999 };
            s.Cash = cash;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void CatalogIntegrityHasExpectedOptions()
        {
            string catPath = Path.Combine(AppContext.BaseDirectory, "Data", "office_style_catalog.json");
            Assert.True(File.Exists(catPath));
            var cat = JsonHelper.ParseDict(File.ReadAllText(catPath));
            Assert.True(((List<object>)cat["floor"]).Count >= 3);
            Assert.True(((List<object>)cat["wall"]).Count >= 3);
            Assert.True(((List<object>)cat["lighting"]).Count >= 2);
            var defs = (Dictionary<string, object>)cat["defaults"];
            Assert.Equal("wood", defs["floor"]?.ToString());
            Assert.Equal("sand", defs["wall"]?.ToString());
            Assert.Equal("neutral", defs["lighting"]?.ToString());
        }

        [Fact]
        public void ZeroCosmeticImpactAndSlotPersistence()
        {
            var s = FreshShift(2400);
            int cashBefore = s.Cash;
            int trustBefore = s.Trust;
            string studioBefore = JsonHelper.Stringify(s.Studio);

            s.OfficeStyle = new Dictionary<string, object> { ["floor"] = "stone", ["wall"] = "sage", ["lighting"] = "cool" };
            Assert.Equal(cashBefore, s.Cash);
            Assert.Equal(trustBefore, s.Trust);
            Assert.Equal(studioBefore, JsonHelper.Stringify(s.Studio));

            string tmp = Path.Combine(Path.GetTempPath(), "saas_style_t11_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string qbase = Path.Combine(tmp, "quick");
                Assert.True(ChapterSave.SaveFrom(s.State, qbase));
                var qloaded = new Shift();
                Assert.True(ChapterSave.LoadInto(qloaded.State, qbase));
                Assert.Equal("stone", qloaded.OfficeStyle["floor"]?.ToString());
                Assert.Equal("sage", qloaded.OfficeStyle["wall"]?.ToString());
                Assert.Equal("cool", qloaded.OfficeStyle["lighting"]?.ToString());

                var floors = new[] { "concrete", "carpet", "stone" };
                var walls = new[] { "slate", "navy", "sage" };
                var lights = new[] { "warm", "cool", "warm" };
                for (int slot = 1; slot <= 3; slot++)
                {
                    s.OfficeStyle = new Dictionary<string, object> { ["floor"] = floors[slot - 1], ["wall"] = walls[slot - 1], ["lighting"] = lights[slot - 1] };
                    Assert.True(SaveSlots.SaveSlot(s.State, slot, tmp));
                    var ms = new Shift();
                    Assert.True(SaveSlots.LoadSlot(ms.State, slot, tmp));
                    Assert.Equal(floors[slot - 1], ms.OfficeStyle["floor"]?.ToString());
                    Assert.Equal(walls[slot - 1], ms.OfficeStyle["wall"]?.ToString());
                    Assert.Equal(lights[slot - 1], ms.OfficeStyle["lighting"]?.ToString());
                }

                s.OfficeStyle = new Dictionary<string, object>();
                Assert.True(ChapterSave.SaveFrom(s.State, qbase));
                var rloaded = new Shift();
                Assert.True(ChapterSave.LoadInto(rloaded.State, qbase));
                Assert.Empty(rloaded.OfficeStyle);
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }
    }
}
