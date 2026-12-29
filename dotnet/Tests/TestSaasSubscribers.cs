using System;
using System.Collections.Generic;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSaasSubscribers
    {
        private static Shift NewCase(bool two = false, bool fault = false)
        {
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, two, fault));
            return s;
        }

        [Fact]
        public void LegacyDailyIncomeCasesMatchExactFormula()
        {
            foreach (bool two in new[] { false, true })
            {
                foreach (bool weak in new[] { false, true })
                {
                    foreach (bool mature in new[] { false, true })
                    {
                        var s = NewCase(two);
                        if (weak) s.Trust = 76;
                        if (mature) for (int i = 0; i < 6; i++) s.TeamWork(1);
                        int count = two ? 2 : 1;
                        bool low = (s.Trust - s.Queue) < 75;
                        int expected = ((low ? 55 : 115) + (mature ? 30 : 0)) * count;
                        Assert.Equal(2 * count, SaasSubscribers.SupportLoad(s.State));
                        Assert.Equal(count, ((List<object>)SaasSubscribers.Snapshot(s.State)["active"]).Count);
                        Assert.Equal(expected, Saas109Case.Close(s));
                    }
                }
            }
        }

        [Fact]
        public void PoliciesDifferInRevenueSatisfactionAndLeads()
        {
            var rev = new List<int>();
            var sat = new List<int>();
            var leads = new List<int>();
            foreach (var p in new[] { "accessible", "balanced", "premium" })
            {
                var s = NewCase();
                if (p != "balanced") Assert.True(SaasSubscribers.SetPolicy(s.State, p));
                Assert.False(SaasSubscribers.SetPolicy(s.State, p));
                rev.Add(Saas109Case.Close(s));
                var v = SaasSubscribers.Snapshot(s.State);
                sat.Add(Convert.ToInt32(((Dictionary<string, object>)((List<object>)v["active"])[0])["satisfaction"]));
                leads.Add(((List<object>)v["leads"]).Count);
            }
            Assert.Equal(new List<int> { 98, 115, 138 }, rev);
            Assert.True(sat[0] > sat[1]);
            Assert.True(sat[1] > sat[2]);
            Assert.True(leads[0] > leads[2]);
        }

        [Fact]
        public void RescueAndChurnPaths()
        {
            var s = NewCase();
            s.Queue = 8;
            Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
            Assert.True(Saas109Case.Close(s) > 0);
            var risk = SaasSubscribers.Snapshot(s.State);
            Assert.Equal(1, Convert.ToInt32(risk["risk_count"]));
            Assert.Equal("backlog", ((Dictionary<string, object>)((List<object>)risk["active"])[0])["reason"]?.ToString());

            Assert.True(Saas109Case.Close(s) > 0);
            var bad = SaasSubscribers.Snapshot(s.State);
            Assert.Empty((List<object>)bad["active"]);
            Assert.Single((List<object>)bad["churn"]);
            Assert.Equal(0, s.Load);
        }
    }
}
