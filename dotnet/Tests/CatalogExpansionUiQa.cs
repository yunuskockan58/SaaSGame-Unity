using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class CatalogExpansionUiQa
    {
        [Fact]
        public void VpsHosting_AllocatesSlotsAndRecordsVpsIncome()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4500 };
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
            OfficeClock.Ensure(s.State);

            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            Assert.NotEqual("", Hr99Case.Put(s, "rack", new[] { 1, 2 }));
            ModularRacks.StockOldCabinets(s.State);
            Assert.NotEqual("", Hr99Case.Put(s, "ac", new[] { 1, 3 }));

            Assert.True(ContractBoard.UnlockedV2(s.State));
            Assert.Equal(2, ContractBoard.OffersV2(s.State).Count);
            Assert.Contains("cloudvault", ProductPortfolio.Ids);

            Assert.True(VpsHosting.Accept(s.State, VpsHosting.Quote(s.Day, 1).GetString("id", "")).GetBool("ok", false));
            Assert.Equal(1, VpsHosting.FreeSlots(s.State));
            Assert.False(VpsHosting.Accept(s.State, VpsHosting.Quote(s.Day, 2).GetString("id", "")).GetBool("ok", true));
            Assert.True(VpsHosting.Accept(s.State, VpsHosting.Quote(s.Day, 0).GetString("id", "")).GetBool("ok", false));
            Assert.Equal(0, VpsHosting.FreeSlots(s.State));
            Assert.Equal(2, VpsHosting.Tenants(s.State).Count);
        }
    }
}
