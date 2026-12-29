using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class OnboardingUiQa
    {
        [Fact]
        public void GuideModesAndVersions_ProgressFromV10ToV15ToV20()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(OnboardingCase.Step(s, "station"));
            FounderGuide.SetMode(s.State, "collapsed");
            Assert.Equal("collapsed", FounderGuide.Mode(s.State));
            FounderGuide.SetMode(s.State, "hidden");
            Assert.Equal("hidden", FounderGuide.Mode(s.State));
            FounderGuide.SetMode(s.State, "expanded");
            Assert.Equal("expanded", FounderGuide.Mode(s.State));

            var desk = OnboardingCase.Station(s);
            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.True(OnboardingCase.Until(s, 2, desk));
            Assert.True(OfficeClock.Start(s.State, "product"));
            Assert.True(OnboardingCase.Until(s, 5, desk));
            Assert.True(OnboardingCase.VersionOk(s, "v1.0", 0));

            var second = OnboardingCase.Station(s, second: true);
            Assert.True(OnboardingCase.NextMorning(s));
            Assert.True(OnboardingCase.Features(s, 3, second));
            Assert.True(OnboardingCase.VersionOk(s, "v1.5", 0));
            Assert.True(OnboardingCase.Features(s, 6, second));
            Assert.True(OnboardingCase.VersionOk(s, "v2.0", 30));
        }
    }
}
