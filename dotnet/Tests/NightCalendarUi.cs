using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class NightCalendarUi
    {
        [Fact]
        public void NightDutyIncident_AutoPausesAt0200AndResumesToMorningReport()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 3000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            s.Offer(1);
            for (var i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(false);
            s.Hire();
            var oldCash = s.Cash;

            Assert.True(OfficeClock.StartNight(s.State, 2, true));
            Assert.Equal(7, s.Phase);
            Assert.True(s.Cash < oldCash);

            s.Office["speed"] = 8;
            for (var i = 0; i < 300; i++)
            {
                OfficeClock.Advance(s.State, 1.5, false);
                if (OfficeClock.NightInfo(s.State).GetBool("waiting", false)) break;
            }
            var info = OfficeClock.NightInfo(s.State);
            Assert.True(info.GetBool("waiting", false));
            Assert.True(OfficeClock.AcknowledgeNight(s.State));

            s.Office["speed"] = 8;
            for (var i = 0; i < 1500; i++)
            {
                OfficeClock.Advance(s.State, 1.5, false);
                if (s.Phase == 4) break;
            }
            Assert.Equal(4, s.Phase);
            Assert.Equal(CalendarLedger.Monthly, CalendarLedger.Summary(s.State).GetInt("fixed_monthly", 0));
        }
    }
}
