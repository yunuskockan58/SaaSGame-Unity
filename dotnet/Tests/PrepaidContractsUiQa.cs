using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class PrepaidContractsUiQa
    {
        [Fact]
        public void QuarterlyPrepaid_SignsEligibleSubscriberAndRecordsCashAndLiability()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 1500 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Trust = 90;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Backup = 1;
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            var active = s.Subscribers.GetList("active");
            Assert.True(active.Count >= 2);
            ((Dictionary<string, object>)active[1])["satisfaction"] = 52;

            var cashBefore = s.Cash;
            var expectedPrice = PrepaidContracts.PriceFor(115, "quarter");
            Assert.True(PrepaidContracts.Sign(s.State, "legacy-1", "quarter").GetBool("ok", false));
            Assert.Equal(cashBefore + expectedPrice, s.Cash);
            Assert.True(PrepaidContracts.IsActiveFor(s.State, "legacy-1"));
            Assert.False(PrepaidContracts.Sign(s.State, "legacy-2", "quarter").GetBool("ok", true));
            Assert.Equal(expectedPrice, s.State.GetDict("prepaid_contracts").GetInt("total_income", 0));
            Assert.Equal(expectedPrice, FinanceSummary.Day(s.State).GetDict("entries").GetInt("prepaid_income", 0));
        }
    }
}
