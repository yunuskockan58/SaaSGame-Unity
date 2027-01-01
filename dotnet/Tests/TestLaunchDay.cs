using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestLaunchDay
    {
        private static Shift Waiting(int queue, int trust, int cash = 5000)
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(s, true));
            s.Queue = queue; s.Trust = trust; s.Cash = cash;
            Assert.True(ProductPortfolio.Activate(s.State, "logpulse").GetBool("ok", false));
            return s;
        }

        private static Dictionary<string, object> Report(Shift s) => ProductPortfolio.Pending(s.State);

        private static void Force(Shift s, bool ready)
        {
            var b = s.State.GetDict("subscribers").GetDict("product_portfolio");
            var r = b.GetDict("reports").GetDict(b.GetList("pending_ids")[0].ToString()).GetDict(LaunchDay.Key).GetDict("ready");
            foreach (var m in LaunchDay.Moments) r[m] = ready;
        }

        [Fact]
        public void TheFirstProductKeepsItsSmallLaunch()
        {
            var first = new Dictionary<string, object> { ["product"] = "booking", ["version"] = "v1.0" };
            Assert.False(LaunchDay.IsBig(first));
            first["version"] = "v1.5";
            Assert.True(LaunchDay.IsBig(first));
            Assert.False(LaunchDay.IsBig(new Dictionary<string, object>()));
            Assert.False(LaunchDay.Begin(new Shift().State));
        }

        [Fact]
        public void TheSameBoldChoicesWinWhenPreparedAndHurtWhenNot()
        {
            foreach (var ready in new[] { true, false })
            {
                var s = Waiting(0, 70);
                Assert.True(LaunchDay.Begin(s.State));
                Force(s, ready);
                int start = LaunchDay.Base(s.State), cash = s.Cash;
                Assert.False(LaunchDay.Decide(s.State, "fix")); // not the current question
                foreach (var option in new[] { "hold", "fix", "founder" }) Assert.True(LaunchDay.Decide(s.State, option));
                Assert.Equal("", LaunchDay.Next(s.State));
                Assert.False(LaunchDay.Decide(s.State, "hold"));
                Assert.Equal(start + (ready ? 17 : -15), Report(s).GetInt("score"));
                Assert.Equal(cash, s.Cash);
                Assert.Equal(ready ? 0 : 3, s.Queue);
            }
        }

        [Theory]
        [InlineData(76, false, true)]
        [InlineData(84, true, false)]
        public void CrossingEightyMovesTheRewardExactlyOnce(int start, bool had, bool has)
        {
            var s = Waiting(0, 70);
            var b = s.State.GetDict("subscribers").GetDict("product_portfolio");
            var r = b.GetDict("reports").GetDict(b.GetList("pending_ids")[0].ToString());
            r["score"] = start; r["bonus"] = had; r["organic_due"] = had ? r.GetInt("day") + 1 : 0;
            LaunchDay.Begin(s.State);
            Force(s, has);
            s.Trust = 70;
            foreach (var option in has ? new[] { "queue", "fix", "auto" } : new[] { "queue", "fix", "founder" }) Assert.True(LaunchDay.Decide(s.State, option));
            Assert.Equal(has, Report(s).GetBool("bonus", !has));
            Assert.Equal(has ? 72 : 68, s.Trust);
            Assert.Equal(has ? r.GetInt("day") + 1 : 0, Report(s).GetInt("organic_due"));
            Assert.True(ProductPortfolio.Valid(b, s.State));
        }

        [Fact]
        public void OptionsNeedWhatTheyUseAndTheTeamNeverSpends()
        {
            var s = Waiting(0, 70);
            s.Cash = 10;
            LaunchDay.Begin(s.State);
            Assert.Equal("cash", LaunchDay.Blocked(s.State, "rent"));
            Assert.False(LaunchDay.Decide(s.State, "rent"));
            Assert.Equal(s.State.GetInt("backup", 0) < 1 ? "backup" : "", LaunchDay.Blocked(s.State, "rollback"));
            while (LaunchDay.Next(s.State) != "") Assert.True(LaunchDay.Decide(s.State, LaunchDay.TeamChoice(s.State, LaunchDay.Next(s.State)), true));
            Assert.Equal(10, s.Cash);
            Assert.True(Report(s).GetInt("score") >= LaunchDay.Base(s.State));
        }

        [Fact]
        public void EveryStepSurvivesASaveAndForgedScoresAreRefused()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_launch_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "office-");
                var s = Waiting(4, 78);
                LaunchDay.Begin(s.State);
                foreach (var option in new[] { "", "rent", "announce", "auto" })
                {
                    if (option != "") Assert.True(LaunchDay.Decide(s.State, option), option);
                    Assert.True(ChapterSave.SaveFrom(s.State, prefix), "save after " + option);
                    var loaded = new Shift();
                    Assert.True(ChapterSave.LoadInto(loaded.State, prefix), "load after " + option);
                    Assert.Equal(LaunchDay.Next(s.State), LaunchDay.Next(loaded.State));
                    Assert.Equal(LaunchDay.Points(s.State), LaunchDay.Points(loaded.State));
                    Assert.Equal(s.Cash, loaded.Cash);
                }
                var b = s.State.GetDict("subscribers").GetDict("product_portfolio");
                Assert.True(ProductPortfolio.Valid(b, s.State));
                var report = b.GetDict("reports").GetDict(b.GetList("pending_ids")[0].ToString());
                report.GetDict(LaunchDay.Key).GetDict("picks").GetDict("server")["points"] = 40;
                Assert.False(ProductPortfolio.Valid(b, s.State));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
