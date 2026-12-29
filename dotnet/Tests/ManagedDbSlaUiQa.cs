using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ManagedDbSlaUiQa
    {
        [Fact]
        public void LicensedDb_SlaBreach_CreditsLedgerCorrectly()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s, false, false, true));
            for (var i = 0; i < 3; i++) s.TeamWork(1);

            var snap = ManagedServices.Snapshot(s.State);
            var leads = snap.GetList("leads");
            Assert.NotEmpty(leads);
            var id = ((Dictionary<string, object>)leads[0]).GetString("id", "");

            Assert.True(ManagedServices.SetMode(s.State, "licensed"));
            Assert.Equal("licensed", ManagedServices.Snapshot(s.State).GetString("mode", ""));
            Assert.True(ManagedServices.Accept(s.State, id));
            Assert.Equal(1, ManagedServices.Snapshot(s.State).GetInt("used", 0));
            Assert.True(ManagedServices.SetSla(s.State, id, true));

            s.Queue = 3;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(6, s.Queue);
            Assert.True(OfficeClock.NextDay(s.State));

            var entries = FinanceSummary.Day(s.State, true).GetDict("entries");
            Assert.Equal(188, entries.GetInt("managed_db", 0));
            Assert.Equal(35, entries.GetInt("license_cost", 0));
            Assert.Equal(75, entries.GetInt("sla_credit", 0));
        }
    }
}
