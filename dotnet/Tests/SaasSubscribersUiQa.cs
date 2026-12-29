using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class SaasSubscribersUiQa
    {
        [Fact]
        public void PricingExpandRiskAndChurn_PersistAcrossServiceDays()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            Assert.True(Saas109Case.Start(s, true, true, true));
            Assert.Equal(2, s.Load);
            Assert.Equal(2, s.Capacity);

            var startCash = s.Cash;
            Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
            Assert.Equal("premium", s.Subscribers.GetString("policy", ""));
            Assert.Equal(startCash, s.Cash);

            var firstLeadId = ((Dictionary<string, object>)SaasSubscribers.Snapshot(s.State).GetList("leads")[0]).GetString("id", "");
            Assert.True(SaasSubscribers.Accept(s.State, firstLeadId, true));
            Assert.Equal(startCash - 120, s.Cash);
            Assert.Equal(3, s.Load);
            Assert.Equal(3, s.Capacity);
            Assert.False(SaasSubscribers.Accept(s.State, firstLeadId, true));

            Assert.True(Saas109Case.Close(s) > 0);
            Assert.Equal(3, s.Day);
            Assert.Equal(2, SaasSubscribers.Snapshot(s.State).GetInt("risk_count", 0));

            Assert.True(Saas109Case.Close(s) > 0);
            Assert.Equal(4, s.Day);
            Assert.Equal(2, SaasSubscribers.Snapshot(s.State).GetList("churn").Count);

            var funds = s.Cash;
            var cap = s.Capacity;
            var count = s.Load;
            var nextLeadId = ((Dictionary<string, object>)SaasSubscribers.Snapshot(s.State).GetList("leads")[0]).GetString("id", "");
            Assert.True(SaasSubscribers.Accept(s.State, nextLeadId));
            Assert.Equal(funds, s.Cash);
            Assert.Equal(cap, s.Capacity);
            Assert.Equal(count + 1, s.Load);
            Assert.True(Saas109Case.Close(s) > 0);
            Assert.Equal(5, s.Day);
            Assert.Equal(8, s.Phase);
        }
    }
}
