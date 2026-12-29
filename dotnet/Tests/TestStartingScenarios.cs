using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestStartingScenarios
    {
        [Fact]
        public void AllThreeScenariosInitializeSaveAndRespectWinRules()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_scen144_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var expectedCash = new[] { 5000, 2200, 12000 };
                int idx = 0;
                foreach (var id in StartingScenarios.Ids)
                {
                    var s = new Shift();
                    Assert.True(StartingScenarios.Start(s.State, Hr99Case.Profile, id));
                    OfficeClock.Ensure(s.State);
                    s.EnsureLayoutScope();
                    Assert.False(StartingScenarios.Start(s.State, Hr99Case.Profile, id));
                    Assert.Equal(id, StartingScenarios.Identity(s.State));
                    Assert.Equal(expectedCash[idx], s.Cash);

                    Assert.True(SaveSlots.SaveSlot(s.State, idx + 1, dir));
                    Assert.Equal(id, SaveSlots.Inspect(idx + 1, dir)["scenario"]?.ToString());
                    var loaded = new Shift();
                    Assert.True(SaveSlots.LoadSlot(loaded.State, idx + 1, dir));
                    Assert.Equal(id, StartingScenarios.Identity(loaded.State));
                    Assert.Equal(expectedCash[idx], loaded.Cash);
                    idx++;
                }

                // Accelerator win criteria check
                var m = new Dictionary<string, object>
                {
                    ["staff"] = 3, ["cash"] = 1, ["trust"] = 80, ["debt"] = 0,
                    ["feature"] = 6, ["products"] = 1, ["subscribers"] = 4
                };
                Assert.False(StartingScenarios.Won("accelerator", m));
                m["subscribers"] = 5;
                Assert.True(StartingScenarios.Won("accelerator", m));
                m["trust"] = 79;
                Assert.False(StartingScenarios.Won("accelerator", m));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
