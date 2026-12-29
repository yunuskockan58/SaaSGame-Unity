using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestLivingOffice
    {
        [Fact]
        public void FloorStyleCatalogAndSaveSlotsRoundtrip()
        {
            string catPath = Path.Combine(AppContext.BaseDirectory, "Data", "office_style_catalog.json");
            Assert.True(File.Exists(catPath), "office_style_catalog.json missing at " + catPath);
            var cat = SaaSGame.Core.JsonHelper.ParseDict(File.ReadAllText(catPath));
            var floors = (List<object>)cat["floor"];
            Assert.Equal(4, floors.Count);
            foreach (Dictionary<string, object> entry in floors)
            {
                Assert.NotEmpty(entry["name_tr"]?.ToString() ?? "");
                Assert.NotEmpty(entry["name_en"]?.ToString() ?? "");
            }

            string folder = Path.Combine(Path.GetTempPath(), "saas_living_office_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var s = new Shift();
                s.EnsureLayoutScope();
                OfficeClock.Ensure(s.State);
                s.OfficeStyle = new Dictionary<string, object> { ["floor"] = "carpet" };
                Assert.True(ChapterSave.SaveFrom(s.State, Path.Combine(folder, "quick-")));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, Path.Combine(folder, "quick-")));
                Assert.Equal("carpet", loaded.OfficeStyle["floor"]?.ToString());

                for (int slot = 1; slot <= 3; slot++)
                {
                    Assert.True(SaveSlots.SaveSlot(s.State, slot, folder));
                    var sl = new Shift();
                    Assert.True(SaveSlots.LoadSlot(sl.State, slot, folder));
                    Assert.Equal(s.Cash, sl.Cash);
                    Assert.Equal("carpet", sl.OfficeStyle["floor"]?.ToString());
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void CrewSimSpeedParity()
        {
            double baseMin = -1;
            int baseQueue = -1, baseFeature = -1, baseCash = -1;
            foreach (int spd in new[] { 1, 8 })
            {
                var s = new Shift();
                s.Phase = 8;
                s.Day = 2;
                s.Role = true;
                s.Staff = 1;
                s.Queue = 5;
                s.Cash = 4000;
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 7, 1 }, ["rot"] = 0 }));
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 3, 1 }, ["rot"] = 0 }));
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "systems" }));
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i3", ["worker"] = "dev" }));
                s.Office = new Dictionary<string, object>
                {
                    ["day"] = 2, ["minute"] = 540.0, ["speed"] = spd, ["job"] = "", ["done"] = 0.0,
                    ["crew"] = new Dictionary<string, object>(),
                    ["history"] = new Dictionary<string, object> { ["clients"] = 0, ["custom"] = 0, ["revenue"] = 0 }
                };
                OfficeClock.Ensure(s.State);
                double totalReal = 60.0 * 1.5 / spd;
                double step = 0.05;
                double elapsed = 0.0;
                while (elapsed < totalReal - 1e-6)
                {
                    double dt = Math.Min(step, totalReal - elapsed);
                    OfficeClock.Advance(s.State, dt, false);
                    elapsed += dt;
                }
                double minNow = Convert.ToDouble(s.Office["minute"]);
                if (baseMin < 0)
                {
                    baseMin = minNow;
                    baseQueue = s.Queue;
                    baseFeature = s.Feature;
                    baseCash = s.Cash;
                }
                else
                {
                    Assert.Equal(baseMin, minNow, 2);
                    Assert.Equal(baseQueue, s.Queue);
                    Assert.Equal(baseFeature, s.Feature);
                    Assert.Equal(baseCash, s.Cash);
                }
            }
        }
    }
}
