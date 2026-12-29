using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TechEvolutionUiQa
    {
        [Fact]
        public void Gen2HardwareAndCloud_AdoptOnceAndRecord700InFinance()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 2400 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Trust = 85;
            s.Capacity = 4;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Backup = 2;
            s.Studio = StudioLayout.Seed();
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            OfficeClock.Ensure(s.State);

            var openDay = TechEvolution.ReleaseDay("cloud", "gen2") + 1;
            s.Office["day"] = openDay;
            s.Office["minute"] = 540.0;
            var cal = s.Office.GetDict("calendar");
            cal["last_day"] = openDay;
            var dt = CalendarLedger.Date(openDay);
            var ym = dt["year"] * 100 + dt["month"];
            cal["last_month"] = ym;
            cal["baseline_month"] = ym;

            var cashBefore = s.Cash;
            Assert.True(TechEvolution.Adopt(s.State, "hardware", "gen2").GetBool("ok", false));
            Assert.Equal(cashBefore - 360, s.Cash);
            Assert.Equal("gen2", TechEvolution.AdoptedGen(s.State, "hardware"));
            Assert.False(TechEvolution.Adopt(s.State, "hardware", "gen2").GetBool("ok", true));

            Assert.True(TechEvolution.Adopt(s.State, "cloud", "gen2").GetBool("ok", false));
            Assert.Equal(cashBefore - 360 - 340, s.Cash);
            Assert.Equal("gen2", TechEvolution.AdoptedGen(s.State, "cloud"));
            Assert.False(TechEvolution.Adopt(s.State, "hardware", "gen3").GetBool("ok", true));
            Assert.False(TechEvolution.Adopt(s.State, "cloud", "gen3").GetBool("ok", true));
            Assert.Equal(700, FinanceSummary.Day(s.State).GetDict("entries").GetInt("tech_upgrade", 0));
        }
    }
}
