using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class RivalDramaUiQa
    {
        [Fact]
        public void RivalOutage_SeizeOnceGrantsTrustAndTwoLeads()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            Assert.True(Saas109Case.Start(s, true, true, true));
            Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
            var firstLeadId = ((Dictionary<string, object>)SaasSubscribers.Snapshot(s.State).GetList("leads")[0]).GetString("id", "");
            Assert.True(SaasSubscribers.Accept(s.State, firstLeadId, true));
            for (var i = 0; i < 6; i++) s.TeamWork(1);
            Assert.Equal(6, s.Feature);
            Assert.True(Saas109Case.Close(s) > 0);

            var opp = MarketingSales.Opportunity(s.State);
            if (opp.GetBool("enabled", false))
            {
                var window = opp.GetInt("window", 0);
                var money = s.Cash;
                var trust = s.Trust;
                var n = SaasSubscribers.Snapshot(s.State).GetList("leads").Count;
                Assert.True(MarketingSales.Seize(s.State, window));
                Assert.Equal(money - 75, s.Cash);
                Assert.Equal(trust + 2, s.Trust);
                Assert.Equal(n + 2, SaasSubscribers.Snapshot(s.State).GetList("leads").Count);
                Assert.Equal(75, FinanceSummary.Day(s.State).GetDict("entries").GetInt("marketing_cost", 0));
                Assert.False(MarketingSales.Seize(s.State, window));
            }
            else
            {
                Assert.False(MarketingSales.Seize(s.State, 3));
            }
        }
    }
}
