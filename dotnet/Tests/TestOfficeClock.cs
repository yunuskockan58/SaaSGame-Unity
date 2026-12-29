using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOfficeClock
    {
        private static Dictionary<string, object> StateOf(Shift s) => new Dictionary<string, object>
        {
            ["day"] = s.Day,
            ["time"] = s.Time,
            ["phase"] = s.Phase,
            ["invoice"] = s.Invoice,
            ["selected"] = s.Selected,
            ["remaining"] = s.Remaining,
            ["product"] = s.Product,
            ["queue"] = s.Queue,
            ["feature"] = s.Feature
        };

        [Fact]
        public void DateTextFinishTimeAndStepRateIndependence()
        {
            Assert.Equal("4 Ocak 2027", OfficeClock.DateText(1, false));
            Assert.Equal("January 1, 2028", OfficeClock.DateText(363, true));
            Assert.Equal(new Vector2Int(0, 840), OfficeClock.FinishTime(540, 240));
            Assert.Equal(new Vector2Int(0, 840), OfficeClock.FinishTime(720, 60));
            Assert.Equal(new Vector2Int(1, 600), OfficeClock.FinishTime(1070, 70));

            var slow = new Shift();
            var fast = new Shift();
            OfficeClock.Ensure(slow.State);
            OfficeClock.Ensure(fast.State);
            for (int i = 0; i < 90 * 30; i++) OfficeClock.Advance(slow.State, 1.0 / 30.0, false);
            for (int i = 0; i < 90 * 120; i++) OfficeClock.Advance(fast.State, 1.0 / 120.0, false);
            Assert.Equal(600.0, Convert.ToDouble(slow.Office["minute"]), 2);
            Assert.Equal(600.0, Convert.ToDouble(fast.Office["minute"]), 2);
        }

        [Fact]
        public void ClientCustomProductAndTeamFlow()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 8 };
            OfficeClock.Ensure(s.State);
            foreach (int speed in OfficeClock.Speeds)
            {
                s.Office["speed"] = speed;
                Assert.Equal(speed, OfficeClock.Advance(s.State, 1.5, false), 4);
            }
            Assert.Equal(555.0, Convert.ToDouble(s.Office["minute"]), 2);
            Assert.Equal(8, s.Time);

            s.Office["speed"] = 1;
            s.Offer(1);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.Equal(60.0, OfficeClock.Advance(s.State, 90, false), 2);
            Assert.Equal(0.0, Convert.ToDouble(s.Office["done"]), 2);
            OfficeClock.Advance(s.State, 157.5, true);
            Assert.Equal(720.0, Convert.ToDouble(s.Office["minute"]), 2);
            Assert.Equal(3, s.Remaining);
            OfficeClock.Advance(s.State, 90, true);
            Assert.Equal(780.0, Convert.ToDouble(s.Office["minute"]), 2);
            Assert.Equal(135.0, OfficeClock.Left(s.State), 2);
            Assert.Equal(105.0 / 240.0, OfficeClock.Progress(s.State), 4);
            Assert.True(OfficeClock.Valid(s.Office, StateOf(s)));

            OfficeClock.Advance(s.State, 202.5, true);
            Assert.Equal(2, s.Phase);
            Assert.Equal(1620, s.Cash);
            Assert.True(OfficeClock.Start(s.State, "custom"));
            Assert.Equal(165.0, OfficeClock.Advance(s.State, 999, true), 2);
            Assert.Equal(0.0, OfficeClock.Advance(s.State, 90, true), 2);
            Assert.Equal(15.0, OfficeClock.Left(s.State), 2);
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(2, s.Phase);
            OfficeClock.Advance(s.State, 22.5, true);
            Assert.Equal(1960, s.Cash);
            Assert.Equal(3, s.Phase);
            Assert.True(OfficeClock.Valid(s.Office, StateOf(s)));

            var legacy = new Shift();
            legacy.Offer(0);
            legacy.Work();
            var d = OfficeClock.Seed(legacy.State);
            Assert.Equal(600.0, Convert.ToDouble(d["minute"]), 2);
            Assert.Equal(60.0, Convert.ToDouble(d["done"]), 2);
            Assert.True(OfficeClock.Valid(d, StateOf(legacy)));

            var team = new Shift();
            team.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 4 };
            team.Phase = 8; team.Day = 2; team.Role = true; team.Queue = 2; team.Load = 1;
            Assert.True(OfficeClock.Start(team.State, "support"));
            OfficeClock.Advance(team.State, 90, true);
            Assert.Equal(1, team.Queue);
            Assert.Equal(7, team.Time);
            OfficeClock.Advance(team.State, 90, true);
            Assert.True(OfficeClock.Start(team.State, "feature"));
            OfficeClock.Advance(team.State, 225, true);
            Assert.Equal(1, team.Feature);
            Assert.Equal(270.0, OfficeClock.Left(team.State), 2);
            team.Cash = 0;
            Assert.False(OfficeClock.NextDay(team.State));
            team.Cash = 105;
            Assert.True(OfficeClock.NextDay(team.State));
            Assert.Equal(105, team.PayrollPaid);
            Assert.Equal(3, Convert.ToInt32(team.Office["day"]));
        }
    }
}
