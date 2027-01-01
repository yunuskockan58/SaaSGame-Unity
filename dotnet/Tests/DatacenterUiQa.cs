using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class DatacenterUiQa
    {
        [Fact]
        public void RackCoolingAndBurst_ManageThermalCapacityAndLedger()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 5000 };
            Assert.True(Saas109Case.Start(s, true, false, true));
            for (var i = 0; i < 3; i++) s.TeamWork(1);

            Assert.True(ManagedServices.SetMode(s.State, "licensed"));
            var offerId = ((Dictionary<string, object>)ManagedServices.Snapshot(s.State).GetList("leads")[0]).GetString("id", "");
            Assert.True(ManagedServices.Accept(s.State, offerId));
            Assert.True(ManagedServices.SetSla(s.State, offerId, true));
            Assert.Equal(2, s.Load);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            var rackId = Hr99Case.Put(s, "rack", new[] { 1, 2 });
            ModularRacks.StockOldCabinets(s.State);
            Assert.NotEqual("", rackId);

            for (var i = 0; i < 45; i++)
            {
                if (CloudDatacenter.Snapshot(s.State).GetDouble("temperature", 22.0) >= 38.0) break;
                Events113Driver.Answer(s);
                OfficeClock.Advance(s.State, 15.0, false);
            }
            var hot = CloudDatacenter.Snapshot(s.State);
            Assert.True(hot.GetDouble("temperature", 0.0) >= 38.0);
            Assert.Equal("hot", hot.GetString("zone", ""));
            Assert.True(hot.GetInt("local_capacity", 0) < hot.GetInt("nominal_capacity", 0));

            var acId = Hr99Case.Put(s, "ac", new[] { 3, 3 });
            Assert.NotEqual("", acId);
            for (var i = 0; i < 40; i++)
            {
                if (CloudDatacenter.Snapshot(s.State).GetDouble("temperature", 40.0) < 34.0) break;
                Events113Driver.Answer(s);
                OfficeClock.Advance(s.State, 9.0, false);
            }
            var cool = CloudDatacenter.Snapshot(s.State);
            Assert.True(cool.GetDouble("temperature", 40.0) < 34.0);
            Assert.Equal("cool", cool.GetString("zone", ""));
            Assert.Equal(1, cool.GetInt("ac", 0));
            Assert.Equal(3, cool.GetInt("local_capacity", 0));

            Assert.True(OfficeClock.NextDay(s.State));
            var before = s.Cash;
            Assert.True(CloudDatacenter.Rent(s.State));
            var burst = CloudDatacenter.Snapshot(s.State);
            Assert.True(burst.GetBool("burst", false));
            Assert.Equal(3, burst.GetInt("burst_capacity", 0));
            Assert.Equal(45, before - s.Cash);
            Assert.False(burst.GetBool("can_burst", true));

            Events113Driver.Answer(s);
            OfficeClock.Advance(s.State, 180.0, false);
            Events113Driver.Answer(s);
            if (s.Day < 4) Assert.True(OfficeClock.NextDay(s.State));
            else Assert.True(OfficeClock.NextDay(s.State, "saas_continue", 0));
            var entries = FinanceSummary.Day(s.State, true).GetDict("entries");
            Assert.Equal(45, entries.GetInt("cloud_burst", 0));
            Assert.True(entries.GetInt("plant_power", 0) > 0);
        }
    }
}
