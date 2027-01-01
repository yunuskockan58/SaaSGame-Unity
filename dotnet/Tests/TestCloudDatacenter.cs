using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCloudDatacenter
    {
        [Fact]
        public void BurstGates_AndPhysicalRackPowerFaultRules()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(s, true));
            var baseCap = s.Capacity;

            s.Cash = 44;
            Assert.False(CloudDatacenter.Rent(s.State));
            Assert.Equal(44, s.Cash);
            Assert.Equal(baseCap, CloudDatacenter.BookingCapacity(s.State));

            s.Cash = 45;
            OfficeClock.Advance(s.State, 45.0, false);
            Assert.Equal(570, s.Office.GetInt("minute", 0));
            Assert.True(CloudDatacenter.Rent(s.State));
            Assert.Equal(0, s.Cash);
            Assert.Equal(45, FinanceSummary.Day(s.State).GetDict("entries").GetInt("cloud_burst", 0));
            Assert.Equal(baseCap + 3, CloudDatacenter.BookingCapacity(s.State));
            Assert.False(CloudDatacenter.Rent(s.State));

            // 09:31 closes burst window.
            var late = new Shift();
            late.State["company_events"] = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(late, true));
            OfficeClock.Advance(late.State, 46.5, false);
            Assert.Equal(571, late.Office.GetInt("minute", 0));
            Assert.False(CloudDatacenter.Rent(late.State));

            // Physical rack + AC power/fault toggling.
            var phys = new Shift { Cash = 6000 };
            phys.State["company_events"] = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(phys, true));
            Assert.True(phys.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            var rack = Hr99Case.Put(phys, "rack", new[] { 1, 2 }, new Dictionary<string, object> { ["tier"] = 1 });
            ModularRacks.StockOldCabinets(phys.State);
            var ac = Hr99Case.Put(phys, "ac", new[] { 1, 3 });
            Assert.Equal(6, CloudDatacenter.Snapshot(phys.State).GetInt("nominal_capacity", 0));
            Assert.True(phys.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = ac }));
            Assert.Equal(0, CloudDatacenter.Snapshot(phys.State).GetInt("ac", -1));
            Assert.True(phys.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = ac }));
            Assert.Equal(1, CloudDatacenter.Snapshot(phys.State).GetInt("ac", -1));
            Assert.True(phys.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = rack }));
            Assert.Equal(0, CloudDatacenter.Snapshot(phys.State).GetInt("nominal_capacity", -1));
            Assert.True(phys.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = rack }));
            Assert.Equal(6, CloudDatacenter.Snapshot(phys.State).GetInt("nominal_capacity", -1));
        }
    }
}
