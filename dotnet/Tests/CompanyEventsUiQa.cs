using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class CompanyEventsUiQa
    {
        [Theory]
        [InlineData("traffic")]
        [InlineData("hardware")]
        [InlineData("rival")]
        public void TriggeredEvent_PresentsValidChoicesAndResolvesCash(string kind)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(Saas109Case.Start(s, two: true, fault: false, live: true));
            var pool = CompanyEvents.Eligible(s.State);
            Assert.NotEmpty(pool);

            for (var trust = 60; trust < 90; trust++)
            {
                var idx = ((s.Office.GetInt("day", 1) * 31 + trust * 7 + s.Feature + s.Load * 17) % pool.Count + pool.Count) % pool.Count;
                if (pool[idx]?.ToString() == kind)
                {
                    s.Trust = trust;
                    break;
                }
            }
            s.Office["minute"] = 659.0;
            s.Office["speed"] = 1;
            OfficeClock.Advance(s.State, 3, false);

            Assert.True(CompanyEvents.Pending(s.State));
            var choices = CompanyEvents.Choices(s.State);
            Assert.NotEmpty(choices);

            var bank = s.Cash;
            var first = choices[0];
            var amount = first.GetInt("cash", 0);
            Assert.True(CompanyEvents.Resolve(s.State, first.GetString("id", "")));
            Assert.Equal(bank + amount, s.Cash);
            Assert.False(CompanyEvents.Pending(s.State));
        }
    }
}
