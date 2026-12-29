using System;
using System.Collections.Generic;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRivalDrama
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(s, true));
            return s;
        }

        [Fact]
        public void Day1IsNeutralAndPolicyReactionsDiffer()
        {
            var fresh = new Shift();
            RivalDrama.React(fresh.State);
            var opp = MarketingSales.Opportunity(fresh.State);
            Assert.Equal(1, fresh.Day);
            Assert.Equal(0, Convert.ToInt32(opp["window"]));
            Assert.False(MarketingSales.Seize(fresh.State, 0));

            var results = new List<int>();
            foreach (var policy in new[] { "premium", "balanced", "accessible" })
            {
                var s = BaseShift();
                Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
                var leads = (List<object>)s.Subscribers["leads"];
                Assert.True(SaasSubscribers.Accept(s.State, ((Dictionary<string, object>)leads[0])["id"].ToString(), true));
                Assert.Equal(2, Convert.ToInt32(RivalDrama.Pressure(s.State)["price_days"]));
                if (policy != "premium") Assert.True(SaasSubscribers.SetPolicy(s.State, policy));
                Assert.True(OfficeClock.NextDay(s.State));
                Assert.Equal(1, Convert.ToInt32(RivalDrama.Pressure(s.State)["price_days"]));
                var active = (List<object>)s.Subscribers["active"];
                results.Add(Convert.ToInt32(((Dictionary<string, object>)active[0])["satisfaction"]));
                Assert.True(OfficeClock.NextDay(s.State));
                Assert.Equal(0, Convert.ToInt32(RivalDrama.Pressure(s.State)["price_days"]));
            }
            Assert.True(results[0] < results[1]);
            Assert.True(results[1] < results[2]);
        }
    }
}
