using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestTeam
    {
        [Fact]
        public void RecruitPayrollTeamWorkAndSaveRoundtrip()
        {
            var many = new Shift();
            many.Cash = 26000;
            for (int i = 0; i < 100; i++) Assert.True(many.Recruit("dev", i % 3, i));
            Assert.Equal(0, many.Cash);
            Assert.Equal(100, many.CountRole("dev"));
            Assert.False(many.Recruit("dev"));
            Assert.Empty(many.Studio);
            Assert.Equal("dev_100", many.Employees()[100].GetString("id"));

            var first = new Shift();
            first.Cash = 480;
            first.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 4 };
            first.Hire();
            first.RecruitDeveloper();
            Assert.Equal(245, first.DailyWages());
            Assert.True(OfficeClock.NextDay(first.State));
            Assert.Equal(245, first.Office.GetInt("wages_due", 0));
            first.Offer(0);
            Assert.True(OfficeClock.Start(first.State, "client"));
            OfficeClock.Advance(first.State, 270, true);
            Assert.Equal(235, first.Cash);
            Assert.Equal(245, first.PayrollPaid);
            Assert.False(first.Office.ContainsKey("wages_due"));

            var a = new Shift();
            a.Offer(1);
            for (int k = 0; k < 4; k++) a.Work();
            a.Branch(true);
            a.Activate();
            a.CapacityDecision(false);
            a.Night(0);
            a.OpenTeamDay();
            int t = a.Time;
            int q = a.Queue;
            a.TeamWork(0);
            Assert.Equal(t - 1, a.Time);
            Assert.Equal(q - 1, a.Queue);
            a.TeamWork(1);
            Assert.Equal(t - 2, a.Time);
            Assert.Equal(1, a.Feature);
            a.RecruitDeveloper();
            a.TeamWork(1, true);
            a.TeamWork(1, true);
            Assert.Equal(4, a.Feature);
            a.FinishTeamDay();
            Assert.Equal(140, a.PayrollPaid);
            Assert.Equal(3, a.Day);
            Assert.Equal(1, a.Staff);

            string dir = Path.Combine(Path.GetTempPath(), "saas_team_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "m-");
                var multi = new Shift();
                multi.Cash = 5000;
                Assert.True(multi.Recruit("dev", 1));
                Assert.True(multi.Recruit("dev", 2));
                Assert.True(multi.Recruit("systems", 0));
                Assert.True(multi.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0 }));
                Assert.True(multi.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev_2" }));
                Assert.True(ChapterSave.SaveFrom(multi.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                Assert.Equal(415, loaded.DailyWages());
                Assert.Equal("dev_2", loaded.Studio.GetDict("items").GetDict("i1").GetString("worker"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
