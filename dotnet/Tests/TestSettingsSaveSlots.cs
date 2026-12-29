using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSettingsSaveSlots
    {
        [Fact]
        public void ManualSaveSlotsSaveInspectLoadRecoverAndDelete()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_slots115_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var s = new Shift();
                s.Studio = StudioLayout.Seed();
                s.Studio["open_floor"] = true;
                s.Cash = 5000;
                s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "SlotQA", ["skill"] = 0, ["color"] = 1 };
                Assert.True(Saas109Case.Start(s, true, false, true));

                var expectedCash = new Dictionary<int, int>();
                foreach (int i in new[] { 1, 2, 3 })
                {
                    s.Cash += i * 10;
                    expectedCash[i] = s.Cash;
                    Assert.Equal("empty", SaveSlots.Inspect(i, dir)["status"]?.ToString());
                    Assert.True(SaveSlots.SaveSlot(s.State, i, dir));
                    var info = SaveSlots.Inspect(i, dir);
                    Assert.Equal("healthy", info["status"]?.ToString());
                    Assert.Equal(s.Cash, Convert.ToInt32(info["cash"]));
                    Assert.NotEmpty(info["timestamp"]?.ToString() ?? "");
                }

                foreach (int i in new[] { 3, 1, 2 })
                {
                    var restored = new Shift();
                    Assert.True(SaveSlots.LoadSlot(restored.State, i, dir));
                    Assert.Equal(expectedCash[i], restored.Cash);
                }

                Assert.False(SaveSlots.SaveSlot(s.State, 0, dir));
                Assert.False(SaveSlots.DeleteSlot(0, dir));
                Assert.True(SaveSlots.DeleteSlot(2, dir));
                Assert.Equal("empty", SaveSlots.Inspect(2, dir)["status"]?.ToString());

                // Corrupt manual slot rejected
                File.WriteAllText(SaveSlots.BaseFor(2, dir) + "0.json", "{\"version\":19,\"seq\":1,\"state\":{}}");
                Assert.Equal("corrupt", SaveSlots.Inspect(2, dir)["status"]?.ToString());
                var untouched = new Shift();
                Assert.False(SaveSlots.LoadSlot(untouched.State, 2, dir));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
