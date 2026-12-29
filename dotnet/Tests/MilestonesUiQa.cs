using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class MilestonesUiQa
    {
        [Fact]
        public void Milestones_AwardsTierOneAfterRealOnboardingAndValidates()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var desk = OnboardingCase.Station(s);
            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.True(OnboardingCase.Until(s, 2, desk));
            Assert.True(OfficeClock.Start(s.State, "product"));
            Assert.True(OnboardingCase.Until(s, 5, desk));
            Assert.True(s.Recruit("support", 1));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = "support" }));
            Assert.True(OnboardingCase.Step(s, "complete"));

            CompanyMilestones.Advance(s.State);
            var snap = CompanyMilestones.Snapshot(s.State, "tr");
            Assert.True(snap.GetInt("tier", 0) >= 1);
            Assert.Equal(5, snap.GetList("levels").Count);
            Assert.True(CompanyMilestones.ValidSave(s.State.GetDict("milestones"), s.State));
        }
    }
}
