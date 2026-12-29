using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class CeoPoliciesUiQa
    {
        [Fact]
        public void Policies_DefaultOff_ToggleLeaderAndRaiseWages()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 6000 };
            Assert.True(Saas109Case.Start(s, true, false, true));
            Assert.True(s.Recruit("systems", 2));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "systems" }));
            Hr99Case.Put(s, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["rot"] = 1 });

            var initialWages = s.DailyWages();
            var before = CeoPolicies.Snapshot(s.State);
            Assert.False(before.GetBool("auto_night_cover", true));
            Assert.False(before.GetBool("auto_burst", true));
            Assert.False(before.GetBool("auto_accept_leads", true));
            Assert.Equal("", before.GetString("team_lead_id", "x"));

            Assert.True(CeoPolicies.SetPolicy(s.State, "auto_night_cover", true));
            Assert.True(CeoPolicies.SetPolicy(s.State, "auto_burst", true));
            Assert.True(CeoPolicies.SetPolicy(s.State, "auto_accept_leads", true));
            var after = CeoPolicies.Snapshot(s.State);
            Assert.True(after.GetBool("auto_night_cover", false));
            Assert.True(after.GetBool("auto_burst", false));
            Assert.True(after.GetBool("auto_accept_leads", false));

            Assert.True(CeoPolicies.AssignLead(s.State, "systems"));
            Assert.Equal("systems", CeoPolicies.Leader(s.State));
            Assert.Equal(initialWages + 20, s.DailyWages());
            Assert.True(CeoPolicies.Valid(s.State.GetDict("ceo_policies"), s.State));
        }
    }
}
