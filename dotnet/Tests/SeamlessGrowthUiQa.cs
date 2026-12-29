using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class SeamlessGrowthUiQa
    {
        [Fact]
        public void LiveSaasDay4_ContinuesIntoDay5AndTransitionsToHosting()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 6000 };
            Assert.True(Saas109Case.Start(s, true, false, true));

            while (s.Day < 4)
            {
                Events113Driver.CloseTime(s);
                Assert.True(OfficeClock.NextDay(s.State));
            }
            Events113Driver.CloseTime(s);
            Assert.Equal(4, s.Day);
            Assert.Equal(8, s.Phase);

            Assert.True(OfficeClock.NextDay(s.State, "saas_continue", 0));
            Assert.Equal(8, s.Phase);
            Assert.Equal(5, s.Day);
            Assert.True(s.Office.ContainsKey("night"));

            OfficeClock.Advance(s.State, 2000, false);
            if (OfficeClock.NightInfo(s.State).GetBool("waiting", false))
            {
                Assert.True(OfficeClock.AcknowledgeNight(s.State));
                OfficeClock.Advance(s.State, 2000, false);
            }
            Assert.False(s.Office.ContainsKey("night"));

            s.FinishTeamDayForHosting();
            Assert.Equal(9, s.Phase);
            s.OpenHosting();
            Assert.Equal(10, s.Phase);
            s.SelectHosting(2);
            s.BuyRack();
            s.BuyUplink();
            s.RunHosting(false);
            s.OpenServices();
            s.AddService(1);
            s.CloseServices();
            s.StartPortfolio();
            s.SignCustomer(1, true);
            s.CloseCustomerPeriod(true);
            if (s.Phase == 16) s.CloseCustomerPeriod(true);
            s.StartWeek(0);
            Assert.Equal(21, s.Phase);
        }
    }
}
