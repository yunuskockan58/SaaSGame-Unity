using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestEquipmentMaintenance
    {
        private static Shift LiveOffice(int cash = 3000)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "MaintQA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Product = true,
                Phase = 8,
                Day = 2,
                Time = 8,
                Cash = cash,
                Trust = 90,
                Capacity = 2,
                Load = 2,
                Sales = 410,
                Invoice = 480,
                Backup = 1,
                Queue = 0,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            return s;
        }

        private static string FindPc(Shift s, string deskId)
        {
            return s.Studio.GetDict("items")
                .FirstOrDefault(kv => kv.Value is Dictionary<string, object> d && d.GetString("kind", "") == "pc" && d.GetString("desk", "") == deskId)
                .Key ?? "";
        }

        [Fact]
        public void Wear_DegradesPcRackAndAcAndRepairsRestoreThem()
        {
            var s = LiveOffice(3000);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["tier"] = 0, ["pc_tier"] = 1, ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0 }));
            var deskId = "i1";
            var pcId = FindPc(s, deskId);
            Assert.NotEqual("", pcId);
            var rackId = Hr99Case.Put(s, "rack", new[] { 8, 2 }, new Dictionary<string, object> { ["tier"] = 0 });
            ModularRacks.StockOldCabinets(s.State);
            var acId = Hr99Case.Put(s, "ac", new[] { 12, 2 }, new Dictionary<string, object> { ["tier"] = 0 });

            var pcFresh = EquipmentMaintenance.Quote(s.State, pcId);
            Assert.Equal("good", pcFresh.GetString("status", ""));
            Assert.True(MathHelpers.IsEqualApprox(pcFresh.GetDouble("condition", 0.0), 100.0));
            Assert.Equal(3, CloudDatacenter.Snapshot(s.State).GetInt("nominal_capacity", 0));

            CompanyInventory.RecordUse(s.State, deskId, 21600.0);
            var pcWorn = EquipmentMaintenance.Quote(s.State, pcId);
            Assert.True(MathHelpers.IsEqualApprox(pcWorn.GetDouble("condition", 0.0), 55.0));
            Assert.Equal("worn", pcWorn.GetString("status", ""));
            Assert.Equal(16, pcWorn.GetInt("cost", 0));

            var pm = s.Office.GetDict("part_minutes");
            pm[rackId] = 24000.0;
            pm[acId] = 24000.0;
            s.Office["part_minutes"] = pm;
            Assert.Equal("worn", EquipmentMaintenance.Status(s.State, rackId));
            Assert.Equal(2, CloudDatacenter.Snapshot(s.State).GetInt("nominal_capacity", 0));

            pm[pcId] = 38400.0;
            pm[rackId] = 38400.0;
            pm[acId] = 38400.0;
            Assert.Equal("fault", EquipmentMaintenance.Status(s.State, pcId));
            Assert.Equal("fault", EquipmentMaintenance.Status(s.State, rackId));
            Assert.Equal(0, CloudDatacenter.Snapshot(s.State).GetInt("nominal_capacity", -1));
            Assert.True(MathHelpers.IsEqualApprox(EquipmentMaintenance.AcUnits(s.State, acId, 1.0), 0.0));

            // Insufficient cash blocks repair.
            s.Cash = 10;
            Assert.False(EquipmentMaintenance.Perform(s.State, pcId).GetBool("ok", true));
            Assert.Equal(10, s.Cash);

            // Sufficient cash repairs PC cleanly.
            s.Cash = 500;
            Assert.True(EquipmentMaintenance.Perform(s.State, pcId).GetBool("ok", false));
            Assert.Equal("good", EquipmentMaintenance.Status(s.State, pcId));
        }
    }
}
