using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ResilienceOpsUiQa
    {
        [Fact]
        public void FailoverAndShield_ChargeDailyCostsAndPersistWarning()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s, false, false, true));
            s.State["company_events"] = new Dictionary<string, object>();
            Assert.True(s.Recruit("network", 0));

            Assert.False(ResilienceOps.Enrolled(s.State));
            Assert.True(ResilienceOps.Toggle(s.State, "failover", true));
            Assert.True(ResilienceOps.Snapshot(s.State).GetBool("failover", false));
            Assert.True(ResilienceOps.Toggle(s.State, "shield", true));
            var snap = ResilienceOps.Snapshot(s.State);
            Assert.True(snap.GetBool("shield", false));
            Assert.True(snap.GetBool("warning", false));

            var entries = FinanceSummary.Day(s.State).GetDict("entries");
            Assert.Equal(235, entries.GetInt("region_cost", 0));
            Assert.Equal(25, entries.GetInt("shield_cost", 0));
        }
    }
}
