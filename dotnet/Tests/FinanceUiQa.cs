using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class FinanceUiQa
    {
        [Fact]
        public void LowCashAndUnpaidDebt_SurfaceExpectedFinanceAlerts()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var desk = EconomyCase.Setup(s, new[] { "dev", "support", "systems", "network" });
            s.Cash = 100;
            Assert.Equal("critical", FinanceSummary.Health(s.State).GetString("alert", ""));

            for (var n = 1; n <= 5; n++)
            {
                if (n == 1 || n == 3)
                {
                    EconomyCase.AcceptJob(s);
                    EconomyCase.Finish(s, desk);
                }
                Events113Driver.CloseTime(s);
                Assert.True(OfficeClock.NextDay(s.State));
            }
            Assert.True(s.WageBalance() > 0);
            Assert.Equal("debt", FinanceSummary.Health(s.State).GetString("alert", ""));
        }
    }
}
