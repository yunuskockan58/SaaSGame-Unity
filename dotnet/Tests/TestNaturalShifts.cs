using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestNaturalShifts
    {
        private static Shift MakeSim()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 8 };
            s.Cash = 5000;
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("dev", 1));
            for (int i = 0; i < 2; i++)
            {
                Assert.True(s.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0,
                    ["pos"] = new List<object> { 7 - 4 * i, 1 }, ["rot"] = 0
                }));
                Assert.True(s.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "assign", ["id"] = "i" + (1 + 2 * i), ["worker"] = i == 0 ? "systems" : "dev"
                }));
            }
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "coffee", ["pos"] = new List<object> { 2, 0 }, ["rot"] = 0
            }));
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void PayrollSettlesOnEachWeekdayClose()
        {
            var s = MakeSim();
            int wages = s.DailyWages();
            Assert.True(wages > 0);
            for (int day = 1; day <= 3; day++)
            {
                int before = s.Cash;
                Assert.True(OfficeClock.NextDay(s.State));
                Assert.Equal(day * wages, s.PayrollPaid);
                Assert.Equal(before - wages, s.Cash);
                Assert.Equal(0, Convert.ToInt32(s.Office.GetValueOrDefault("wages_due", 0)));
            }
        }

        [Fact]
        public void LegacyV015CrewReloadsCleanly()
        {
            var s = MakeSim();
            s.Office["minute"] = 645.0;
            var row = new Dictionary<string, object>
            {
                ["x"] = 0.0, ["z"] = 1.0, ["goal"] = "rest", ["mode"] = "idle",
                ["work"] = 0.0, ["need"] = 15.0, ["pause"] = 2.0, ["speed"] = 0.0
            };
            s.Office["crew"] = new Dictionary<string, object>
            {
                ["day"] = 1,
                ["workers"] = new List<object> { new Dictionary<string, object>(row), new Dictionary<string, object>(row) }
            };

            string dir = Path.Combine(Path.GetTempPath(), "saas_natshifts_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "s-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                Assert.True(loaded.Office.ContainsKey("crew"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
