using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class Saas109Case
    {
        public static bool Start(Shift s, bool two = false, bool fault = false, bool live = false)
        {
            CoreHooks.EnsureInitialized();
            if (live)
            {
                var desk = OnboardingCase.Station(s);
                s.Offer(0);
                if (!OfficeClock.Start(s.State, "client") || !OnboardingCase.Until(s, 2, desk)) return false;
                if (!OfficeClock.Start(s.State, "product") || !OnboardingCase.Until(s, 5, desk)) return false;
            }
            else
            {
                s.Offer(0);
                for (var i = 0; i < 3; i++) s.Work();
                s.Branch(true);
            }
            if (s.Phase != 5) return false;
            s.Activate();
            s.CapacityDecision(two);
            if (live)
            {
                OfficeClock.Advance(s.State, 2000, false);
                if (!OfficeClock.StartNight(s.State, 0, fault)) return false;
                OfficeClock.Advance(s.State, 2000, false);
                if (fault)
                {
                    if (!OfficeClock.AcknowledgeNight(s.State)) return false;
                    OfficeClock.Advance(s.State, 2000, false);
                }
            }
            else if (fault)
            {
                s.Night(0, true);
            }
            s.OpenTeamDay();
            OfficeClock.Ensure(s.State);
            return s.Phase == 8 && s.Load == (two ? 2 : 1);
        }

        public static int Close(Shift s)
        {
            OfficeClock.Ensure(s.State);
            var oldDay = s.Day;
            var before = s.Cash;
            var grossBefore = FinanceSummary.Day(s.State).GetDict("entries").GetInt("subscriptions", 0);
            if (!OfficeClock.NextDay(s.State)) return -1;
            var gross = s.LastSubscriptionReceipt().GetInt("amount", 0);
            if (gross != s.Cash - before || s.LastSubscriptionReceipt().GetInt("day", -1) != oldDay) return -1;
            if (FinanceSummary.Day(s.State, true).GetDict("entries").GetInt("subscriptions", 0) != grossBefore + gross) return -1;
            return gross;
        }

        internal static string Signature(Shift s)
        {
            return JsonHelper.Stringify(new Dictionary<string, object>
            {
                ["cash"] = s.Cash,
                ["trust"] = s.Trust,
                ["phase"] = s.Phase,
                ["day"] = s.Day,
                ["load"] = s.Load,
                ["capacity"] = s.Capacity,
                ["queue"] = s.Queue,
                ["minute"] = s.Office.GetDouble("minute", 0.0),
                ["subscribers"] = s.Subscribers,
            });
        }

        [Fact]
        public void StartAndClose_CollectsSingleDaySubscriptionReceipt()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            Assert.True(Start(s, two: true));
            var gross = Close(s);
            Assert.True(gross >= 0);
        }
    }
}
