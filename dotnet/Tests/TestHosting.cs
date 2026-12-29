using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHosting
    {
        private static Shift Route(int deal, bool rack, bool wire, bool rent)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Offer(1);
            for (var k = 0; k < 4; k++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(false);
            s.Night(0, false);
            s.OpenTeamDay();
            for (var k = 0; k < 3; k++) s.FinishTeamDay();
            s.OpenHosting();
            s.SelectHosting(deal);
            if (rack) s.BuyRack();
            if (wire) s.BuyUplink();
            s.RunHosting(rent);
            return s;
        }

        [Fact]
        public void HostingRoutes_MatchExactNetAndServiceTotals()
        {
            Assert.Equal(130, Route(1, false, false, true).HostingNet);
            Assert.Equal(-220, Route(1, true, true, false).HostingNet);
            Assert.Equal(585, Route(2, false, false, true).HostingNet);
            Assert.Equal(655, Route(2, true, true, false).HostingNet);

            var noWire = Route(1, true, false, false);
            Assert.Equal(0, noWire.HostingServed);
            Assert.Equal(11, noWire.Phase);
            Assert.Equal(-360, noWire.HostingNet);
            noWire.RunHosting(true);
            Assert.Equal(12, noWire.Phase);
            Assert.Equal(2, noWire.HostingServed);
        }
    }
}
