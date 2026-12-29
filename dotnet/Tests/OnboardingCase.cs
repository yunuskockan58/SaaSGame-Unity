using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class OnboardingCase
    {
        public static bool Step(Shift s, string id)
        {
            return FounderGuide.Snapshot(s.State).GetString("id", "") == id;
        }

        public static string Station(Shift s, bool second = false)
        {
            return Hr99Case.Put(s, "desk", second ? new[] { 2, 4 } : new[] { 6, 5 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
        }

        public static bool Until(Shift s, int phase, string desk)
        {
            for (var i = 0; i < 550; i++)
            {
                if (s.Phase == phase) return true;
                if (OfficeClock.Advance(s.State, 1.5, true, 1.15, desk) <= 0) return false;
            }
            return s.Phase == phase;
        }

        public static bool NextMorning(Shift s)
        {
            s.Activate();
            s.CapacityDecision(false);
            OfficeClock.Advance(s.State, 2000, false);
            if (!OfficeClock.StartNight(s.State, 0, false)) return false;
            OfficeClock.Advance(s.State, 2000, false);
            if (s.Phase != 4) return false;
            s.OpenTeamDay();
            return s.Phase == 8;
        }

        public static bool Features(Shift s, int n, string desk)
        {
            if (s.Office.GetString("job", "") != "feature" && !OfficeClock.Start(s.State, "feature"))
                return false;
            for (var i = 0; i < 2000; i++)
            {
                Events113Driver.Answer(s);
                if (s.Feature == n) return true;
                if (s.Office.GetDouble("minute", 0.0) >= OfficeClock.Close)
                {
                    if (!OfficeClock.NextDay(s.State) || s.Phase != 8) return false;
                }
                else if (OfficeClock.Advance(s.State, 1.5, true, 1.0, desk) <= 0)
                {
                    return false;
                }
            }
            return s.Feature == n;
        }

        public static bool VersionOk(Shift s, string expected, int premium)
        {
            var r = ProductJourney.Product(s.State);
            return r.GetString("version", "") == expected
                && r.GetInt("bonus_per_subscriber", -1) == premium
                && r.GetBool("available", false) == !string.IsNullOrEmpty(expected);
        }

        [Fact]
        public void GuideProgression_StationToClientToProduct()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 3000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(Step(s, "station"));
            var desk = Station(s);
            Assert.True(Step(s, "client"));
            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.True(Until(s, 2, desk));
            Assert.True(Step(s, "direction"));
            Assert.True(OfficeClock.Start(s.State, "product"));
            Assert.True(Until(s, 5, desk));
            Assert.True(NextMorning(s));
            Assert.True(VersionOk(s, "v1.0", 0));
        }
    }
}
