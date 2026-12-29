using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class MarketingSalesUiQa
    {
        [Fact]
        public void ContentCampaign_DeductsCostAndGeneratesQualifiedLeads()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            Assert.True(Saas109Case.Start(s, true));
            Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
            var firstLeadId = ((Dictionary<string, object>)SaasSubscribers.Snapshot(s.State).GetList("leads")[0]).GetString("id", "");
            Assert.True(SaasSubscribers.Accept(s.State, firstLeadId, true));
            Assert.Equal(3, s.Capacity);
            Assert.True(Saas109Case.Close(s) > 0);
            Assert.True(Saas109Case.Close(s) > 0);

            for (var i = 0; i < 3; i++) s.TeamWork(1);
            Assert.True(s.Feature >= 3);
            Assert.True(SaasSubscribers.SetPolicy(s.State, "balanced"));

            var oldInbox = SaasSubscribers.Snapshot(s.State).GetList("leads")
                .OfType<Dictionary<string, object>>()
                .Select(r => r.GetString("id", ""))
                .ToHashSet();
            var before = s.Cash;
            var loadBefore = s.Load;
            Assert.True(MarketingSales.Choose(s.State, "content"));
            Assert.Equal(before - 35, s.Cash);
            Assert.Equal(loadBefore, s.Load);
            var newLeads = SaasSubscribers.Snapshot(s.State).GetList("leads")
                .OfType<Dictionary<string, object>>()
                .Where(r => !oldInbox.Contains(r.GetString("id", "")))
                .ToList();
            Assert.NotEmpty(newLeads);

            var entries = FinanceSummary.Day(s.State).GetDict("entries");
            Assert.Equal(35, entries.GetInt("marketing_cost", 0));
        }
    }
}
