using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class SettingsSaveSlotsUiQa
    {
        [Fact]
        public void SaveSlots_DetectHealthyCorruptAndDeleteAndPreservePendingEvent()
        {
            CoreHooks.EnsureInitialized();
            var tmpDir = Path.Combine(Path.GetTempPath(), $"saas_slots115_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmpDir);
            try
            {
                var s = new Shift();
                Assert.True(Saas109Case.Start(s, true, false, true));
                s.Office["speed"] = 4;

                Assert.True(SaveSlots.SaveSlot(s.State, 1, tmpDir));
                Assert.True(SaveSlots.SaveSlot(s.State, 2, tmpDir));
                Assert.Equal("healthy", SaveSlots.Inspect(1, tmpDir).GetString("status", ""));
                Assert.Equal("healthy", SaveSlots.Inspect(2, tmpDir).GetString("status", ""));

                File.WriteAllText($"{SaveSlots.BaseFor(2, tmpDir)}0.json", "{");
                Assert.Equal("corrupt", SaveSlots.Inspect(2, tmpDir).GetString("status", ""));
                Assert.True(SaveSlots.DeleteSlot(2, tmpDir));
                Assert.Equal("empty", SaveSlots.Inspect(2, tmpDir).GetString("status", ""));

                var reloaded = new Shift();
                Assert.True(SaveSlots.LoadSlot(reloaded.State, 1, tmpDir));
                Assert.Equal(4, reloaded.Office.GetInt("speed", 0));

                // Pending company event survives slot save/load unchanged.
                reloaded.Trust = 65;
                reloaded.Office["minute"] = 659.0;
                reloaded.Office["speed"] = 1;
                OfficeClock.Advance(reloaded.State, 3.0, false);
                var pendingCopy = reloaded.State.GetDict("company_events").Duplicate(true);
                var sigBefore = Saas109Case.Signature(reloaded);
                Assert.True(SaveSlots.SaveSlot(reloaded.State, 3, tmpDir));

                var loaded3 = new Shift();
                Assert.True(SaveSlots.LoadSlot(loaded3.State, 3, tmpDir));
                Assert.True(Hr99Case.Same(pendingCopy, loaded3.State.GetDict("company_events")));
                Assert.True(Hr99Case.Same(sigBefore, Saas109Case.Signature(loaded3)));
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }
    }
}
