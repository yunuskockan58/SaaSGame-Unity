using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestResilienceOps
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s, true));
            return s;
        }

        private static int Cost(Shift s, string key, bool prev = false)
        {
            var entries = (Dictionary<string, object>)FinanceSummary.Day(s.State, prev)["entries"];
            return entries.TryGetValue(key, out var v) ? Convert.ToInt32(v) : 0;
        }

        [Fact]
        public void GatesCostsReinstallAndSaveSlots()
        {
            var s = BaseShift();
            var snap = ResilienceOps.Snapshot(s.State);
            Assert.True(Convert.ToBoolean(snap["available"]));
            Assert.False(Convert.ToBoolean(snap["installed"]));

            s.Cash = 234;
            Assert.False(ResilienceOps.Toggle(s.State, "failover", true));
            Assert.Equal(234, s.Cash);
            s.Cash = 39;
            Assert.False(ResilienceOps.Toggle(s.State, "shield", true));

            s.Cash = 5000;
            OfficeClock.Advance(s.State, 5.0 * 1.5, false);
            Assert.True(ResilienceOps.Toggle(s.State, "failover", true));
            Assert.True(ResilienceOps.Toggle(s.State, "shield", true));
            OfficeClock.Advance(s.State, 26.0 * 1.5, false);
            Assert.False(ResilienceOps.Toggle(s.State, "shield", false));
            Assert.Equal(235, Cost(s, "region_cost"));
            Assert.Equal(40, Cost(s, "shield_cost"));

            string dir = Path.Combine(Path.GetTempPath(), "saas_resil119_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "inst-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var z = new Shift();
                Assert.True(ChapterSave.LoadInto(z.State, prefix));
                Assert.Equal(s.Cash, z.Cash);
                Assert.True(Convert.ToBoolean(ResilienceOps.Snapshot(z.State)["installed"]));
                Assert.True(OfficeClock.NextDay(z.State));
                Assert.True(ResilienceOps.Toggle(z.State, "failover", false));
                Assert.True(ResilienceOps.Toggle(z.State, "shield", false));
                Assert.True(OfficeClock.NextDay(z.State));
                Assert.True(ResilienceOps.Toggle(z.State, "failover", true));
                Assert.Equal(55, Cost(z, "region_cost"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
