using System;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestUiUxOverhaul
    {
        [Fact]
        public void EmergencyStatesCrisisAndInsolvencyActivateCleanly()
        {
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true, true, true));
            int day = AnnualFairs.CivilDayForDate(2027, 6, 14);
            s.Office["day"] = day;
            Assert.True(CrisisDirector.TriggerCrisis(s.State, "ddos_siege", day));
            Assert.True(CrisisDirector.IsActive(s.State, "ddos_siege"));
            s.InsolvencyBook = InsolvencyTracker.Seed();
            s.InsolvencyBook["days_in_distress"] = 12;
            Assert.Equal("orange", InsolvencyTracker.Stage(s.State));
        }
    }
}
