using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSeamlessGrowthBridge
    {
        private static Shift Day4()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s, true, false));
            Assert.True(s.Recruit("dev", 0));
            while (s.Day < 4)
            {
                while (s.Queue > 0 && s.Time > 0) s.TeamWork(0);
                Assert.True(OfficeClock.NextDay(s.State));
            }
            Assert.Equal(8, s.Phase);
            return s;
        }

        [Fact]
        public void Day4DefaultBridgeAndSaasContinueCarryBalances()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_bridge111_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var old = Day4();
                old.FinishTeamDay();
                Assert.Equal(9, old.Phase);

                var live = Day4();
                string prefix = Path.Combine(dir, "d4-");
                Assert.True(ChapterSave.SaveFrom(live.State, prefix));
                var restored = new Shift();
                Assert.True(ChapterSave.LoadInto(restored.State, prefix));
                Assert.Equal(live.Cash, restored.Cash);

                foreach (var s in new[] { live, restored })
                {
                    while (s.Queue > 0 && s.Time > 0) s.TeamWork(0);
                    Assert.True(OfficeClock.NextDay(s.State, "saas_continue"));
                    OfficeClock.Advance(s.State, 2000.0, false);
                    Assert.True(Convert.ToBoolean(OfficeClock.NightInfo(s.State)["waiting"]));
                    Assert.True(OfficeClock.AcknowledgeNight(s.State));
                    OfficeClock.Advance(s.State, 2000.0, false);
                    Assert.False(s.Office.ContainsKey("night"));
                }
                Assert.Equal(live.Cash, restored.Cash);
                Assert.Equal(live.Day, restored.Day);

                Assert.True(OfficeClock.NextDay(live.State, "saas_host"));
                Assert.Equal(9, live.Phase);
                int cashBefore = live.Cash;
                int trustBefore = live.Trust;
                live.OpenHosting();
                Assert.Equal(10, live.Phase);
                Assert.Equal(cashBefore, live.Cash);
                Assert.Equal(trustBefore, live.Trust);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
