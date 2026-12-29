using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCompanyEvents
    {
        private static Shift Setup()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Studio = StudioLayout.Seed(),
                Cash = 5000,
                Founder = new Dictionary<string, object>(Hr99Case.Profile),
            };
            s.Studio["open_floor"] = true;
            Assert.True(Saas109Case.Start(s, true, false, true));
            s.Trust = 65;
            return s;
        }

        private static Shift PendingCase(string kind)
        {
            var s = Setup();
            s.Office["minute"] = 659.0;
            s.Office["speed"] = 1;
            OfficeClock.Advance(s.State, 3.0, false);
            Assert.True(CompanyEvents.Pending(s.State));
            s.State.GetDict("company_events").GetDict("pending")["kind"] = kind;
            return s;
        }

        [Fact]
        public void Events_ResolveEffectsPreventDoubleResolveAndCheckCash()
        {
            foreach (var kind in new[] { "traffic", "audit", "hardware", "rival", "energy", "community" })
            {
                var sample = PendingCase(kind);
                foreach (var choiceObj in CompanyEvents.Choices(sample.State))
                {
                    var a = (Dictionary<string, object>)choiceObj;
                    if (!a.GetBool("enabled", false)) continue;
                    var s = PendingCase(kind);
                    var bank = s.Cash;
                    var cid = a.GetString("id", "");
                    Assert.True(CompanyEvents.Resolve(s.State, cid));
                    Assert.Equal(bank + a.GetInt("cash", 0), s.Cash);
                    Assert.False(CompanyEvents.Pending(s.State));
                    Assert.False(CompanyEvents.Resolve(s.State, cid));
                }

                var poor = PendingCase(kind);
                poor.Cash = 0;
                foreach (var choiceObj in CompanyEvents.Choices(poor.State))
                {
                    var a = (Dictionary<string, object>)choiceObj;
                    if (a.GetInt("cash", 0) < 0)
                    {
                        Assert.False(a.GetBool("enabled", true));
                        Assert.False(CompanyEvents.Resolve(poor.State, a.GetString("id", "")));
                        Assert.Equal(0, poor.Cash);
                        Assert.True(CompanyEvents.Pending(poor.State));
                    }
                }
            }
        }

        [Fact]
        public void Cadence_AndEnergySpeedFactor_AreDeterministic()
        {
            var s = new Shift();
            CoreHooks.EnsureInitialized();
            OfficeClock.Ensure(s.State);
            var seen = 0;
            for (var d = 1; d < 25; d++)
            {
                s.Office["day"] = d;
                s.Office["minute"] = 659.0;
                s.Office["speed"] = 8;
                OfficeClock.Advance(s.State, 200.0, false);
                if (!CompanyEvents.Pending(s.State)) continue;
                seen++;
                var choices = CompanyEvents.Choices(s.State);
                var lastId = ((Dictionary<string, object>)choices[choices.Count - 1]).GetString("id", "");
                Assert.True(CompanyEvents.Resolve(s.State, lastId));
                Assert.False(CompanyEvents.Trigger(s.State));
            }
            Assert.True(seen >= 4);

            var e = PendingCase("energy");
            Assert.True(CompanyEvents.Resolve(e.State, "save"));
            Assert.True(MathHelpers.IsEqualApprox(CompanyEvents.SpeedFactor(e.State), 0.94));
            e.Office["day"] = e.Office.GetInt("day", 1) + 1;
            Assert.True(MathHelpers.IsEqualApprox(CompanyEvents.SpeedFactor(e.State), 1.0));
        }
    }
}
