using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestUnifiedLayout
    {
        [Fact]
        public void ModernOfficeStartsWithoutFreeWorkstationAndAllowsFreeRelocation()
        {
            var s = new Shift();
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            s.Cash = 5000;
            Assert.DoesNotContain(s.Studio.GetDict("items"),
                kv => kv.Key.StartsWith("i") && kv.Value is Dictionary<string, object> e && (e.GetString("kind") == "desk" || e.GetString("kind") == "pc"));

            Assert.True(s.Recruit("dev", 1));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 2, 5 }, ["rot"] = 0 }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 7, 6 }, ["rot"] = 0 }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i3", ["worker"] = "dev" }));

            int cash = s.Cash;
            var move = new Dictionary<string, object> { ["op"] = "move", ["id"] = "i3", ["pos"] = new List<object> { 7, -3 }, ["rot"] = 1 };
            Assert.Equal(0, s.StudioAmount(move));
            Assert.True(s.StudioAction(move));
            Assert.Equal(cash, s.Cash);
            Assert.Equal("dev", s.Studio.GetDict("items").GetDict("i3").GetString("worker"));
            Assert.Equal("i3", s.Studio.GetDict("items").GetDict("i4").GetString("desk"));

            string dir = Path.Combine(Path.GetTempPath(), "saas_unif67_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "u-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                Assert.Equal(cash, loaded.Cash);
                Assert.Equal("dev", loaded.Studio.GetDict("items").GetDict("i3").GetString("worker"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
