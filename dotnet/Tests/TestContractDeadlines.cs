using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestContractDeadlines
    {
        private static Shift Accepted(string task, int selection = 0)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 8 };
            if (task == "client")
            {
                OfficeClock.Ensure(s.State);
            }
            else
            {
                s.Offer(0);
                for (var i = 0; i < 3; i++) s.Work();
                OfficeClock.Ensure(s.State);
            }
            var forecast = OfficeClock.Terms(s.State, task, selection);
            if (task == "client")
            {
                s.Offer(selection);
                Assert.True(s.Office.ContainsKey("deadline"));
            }
            Assert.True(OfficeClock.Start(s.State, task));
            var terms = s.Office.GetDict("deadline");
            Assert.Equal(forecast.GetInt("day", -1), terms.GetInt("day", -2));
            Assert.Equal(forecast.GetInt("minute", -1), terms.GetInt("minute", -2));
            Assert.True(terms.GetInt("trust_cost", 0) > 0);
            return s;
        }

        private static void ToDueDay(Shift s)
        {
            var due = s.Office.GetDict("deadline").GetInt("day", 1);
            while (s.Office.GetInt("day", 1) < due)
            {
                OfficeClock.Advance(s.State, (OfficeClock.Close - s.Office.GetDouble("minute", 540.0)) * 1.5, false);
                Assert.True(OfficeClock.NextDay(s.State));
            }
            Assert.Equal(due, s.Office.GetInt("day", 0));
        }

        [Theory]
        [InlineData("client", 0, 480)]
        [InlineData("client", 1, 720)]
        [InlineData("custom", 0, 340)]
        [InlineData("product", 0, -180)]
        public void DeadlineDelivery_PaysOnTimeAndAppliesLateTrustLossOnce(string task, int selection, int delta)
        {
            var onTime = Accepted(task, selection);
            var late = Accepted(task, selection);
            var trust = onTime.Trust;
            var cash = onTime.Cash;
            var penalty = onTime.Office.GetDict("deadline").GetInt("trust_cost", 0);
            var effort = OfficeClock.Left(onTime.State);

            ToDueDay(onTime);
            ToDueDay(late);
            OfficeClock.Advance(onTime.State, (OfficeClock.Close - onTime.Office.GetDouble("minute", 540.0) - effort) * 1.5, false);
            OfficeClock.Advance(onTime.State, effort * 1.5, true);
            Assert.Equal("", onTime.Office.GetString("job", "x"));
            Assert.Equal(cash + delta, onTime.Cash);
            Assert.Equal(trust, onTime.Trust);

            OfficeClock.Advance(late.State, (OfficeClock.Close - late.Office.GetDouble("minute", 540.0)) * 1.5, false);
            Assert.True(OfficeClock.NextDay(late.State));
            Assert.Equal(trust - penalty, late.Trust);
            Assert.Equal(cash, late.Cash);
            OfficeClock.Advance(late.State, (OfficeClock.Close - late.Office.GetDouble("minute", 540.0)) * 1.5, false);
            Assert.True(OfficeClock.NextDay(late.State));
            Assert.Equal(trust - penalty, late.Trust);
            OfficeClock.Advance(late.State, (effort + 60.0) * 1.5, true);
            Assert.Equal(cash + delta, late.Cash);
            Assert.Equal(trust - penalty, late.Trust);
        }
    }
}
