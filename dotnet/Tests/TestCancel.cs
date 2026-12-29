using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCancel
    {
        [Fact]
        public void OfficeClockAndOpenCompany_CancelAppliesPenaltyOnce()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 8 };
            OfficeClock.Ensure(s.State);

            s.Offer(1);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.Equal(144, OfficeClock.Penalty(s.State));
            OfficeClock.Advance(s.State, 90, true, 1.5);
            Assert.Equal(90, s.Office.GetInt("done", 0));
            Assert.Equal(600, s.Office.GetInt("minute", 0));
            Assert.True(OfficeClock.Cancel(s.State));
            Assert.False(OfficeClock.Cancel(s.State));
            Assert.Equal(756, s.Cash);
            Assert.Equal(100, s.Trust);
            Assert.Equal(0, s.Phase);
            Assert.Equal(-1, s.Selected);

            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.Equal(96, OfficeClock.Penalty(s.State));
            OfficeClock.Advance(s.State, 360, true);
            Assert.Equal(480, s.Invoice);
            Assert.Equal(2, s.Phase);

            Assert.True(OfficeClock.Start(s.State, "custom"));
            OfficeClock.Advance(s.State, 90, true);
            Assert.Equal(68, OfficeClock.Penalty(s.State));
            Assert.True(OfficeClock.Cancel(s.State));
            Assert.False(OfficeClock.Cancel(s.State));
            Assert.Equal(1168, s.Cash);

            Assert.True(OfficeClock.Start(s.State, "custom"));
            s.Cash = 10;
            s.Office["minute"] = 1080.0;
            Assert.True(OfficeClock.Cancel(s.State));
            Assert.False(OfficeClock.Cancel(s.State));
            Assert.Equal(0, s.Cash);
            Assert.Equal(95, s.Trust);

            var c = OpenCompany.Begin(new Dictionary<string, object> { ["inc_id"] = "test" }, new Dictionary<string, object>(), false, false);
            Assert.True(OpenCompany.Apply(c, "accept", 110));
            Assert.True(OpenCompany.Apply(c, "work", 10));
            Assert.True(OpenCompany.Apply(c, "cancel", 10));
            Assert.True(c.GetDict("last").GetBool("unpaid", false));
            Assert.Equal(110, c.GetInt("spent", 0));
            Assert.False(OpenCompany.Apply(c, "cancel", 0));
        }
    }
}
