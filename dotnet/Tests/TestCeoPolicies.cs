using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCeoPolicies
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(s, true));
            return s;
        }

        private static void Flow(Shift s, int minutes, int speed = 1)
        {
            s.Office["speed"] = speed;
            for (int i = 0; i < minutes; i++)
                Assert.True(OfficeClock.Advance(s.State, 1.5 / speed, false) > 0);
        }

        private static List<Dictionary<string, object>> Events(Shift s, string code)
        {
            var journal = (List<object>)CeoPolicies.Snapshot(s.State)["journal"];
            return journal.Cast<Dictionary<string, object>>().Where(e => e["code"]?.ToString() == code).ToList();
        }

        [Fact]
        public void DefaultOffParityAndAutoAcceptLeadsGate()
        {
            var s = BaseShift();
            var snap = CeoPolicies.Snapshot(s.State);
            Assert.False(Convert.ToBoolean(snap["auto_night_cover"]));
            Assert.False(Convert.ToBoolean(snap["auto_burst"]));
            Assert.False(Convert.ToBoolean(snap["auto_accept_leads"]));

            var full = BaseShift();
            full.Trust = 85;
            int origCash = full.Cash;
            int oldLoad = full.Load;
            Assert.True(((List<object>)SaasSubscribers.Snapshot(full.State)["leads"]).Count > 0);
            Assert.True(CeoPolicies.SetPolicy(full.State, "auto_accept_leads", true));
            Flow(full, 1);
            Assert.Equal(oldLoad, full.Load);
            Assert.Equal(origCash, full.Cash);
            Assert.Equal(2, full.Capacity);
        }

        [Fact]
        public void AutoBurstCashGateAndReloadNoRepeat()
        {
            var s = BaseShift();
            s.Cash = 6000;
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 1, 2 }, ["rot"] = 0 }));
            ModularRacks.StockOldCabinets(s.State);
            Flow(s, 150);
            Assert.True(Convert.ToDouble(CloudDatacenter.Snapshot(s.State)["temperature"]) >= 34.0);

            string dir = Path.Combine(Path.GetTempPath(), "saas_ceo138_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "warm-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var rich = new Shift(); Assert.True(ChapterSave.LoadInto(rich.State, prefix));
                var poor = new Shift(); Assert.True(ChapterSave.LoadInto(poor.State, prefix));
                poor.Cash = 44;
                int cash = rich.Cash;
                Assert.True(CeoPolicies.SetPolicy(rich.State, "auto_burst", true));
                Assert.True(CeoPolicies.SetPolicy(poor.State, "auto_burst", true));
                Flow(rich, 1);
                Flow(poor, 1);
                Assert.True(Convert.ToBoolean(CloudDatacenter.Snapshot(rich.State)["burst"]));
                Assert.Equal(cash - 45, rich.Cash);
                Assert.False(Convert.ToBoolean(CloudDatacenter.Snapshot(poor.State)["burst"]));
                Assert.Equal(44, poor.Cash);
                Assert.Single(Events(rich, "burst"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void AutoMaintenanceReserveGuardAndRepair()
        {
            var s = BaseShift();
            s.Cash = 6000;
            s.EnsureLayoutScope();
            Assert.True(s.Recruit("dev", 1));
            string d1 = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 1, ["pos"] = new List<object> { 2, 4 }, ["rot"] = 0 }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = d1, ["worker"] = "dev" }));
            CompanyInventory.RecordUse(s.State, d1, 24000.0);

            string pc1 = "";
            foreach (var kv in (Dictionary<string, object>)s.Studio["items"])
            {
                var item = (Dictionary<string, object>)kv.Value;
                if (item.GetValueOrDefault("kind", "")?.ToString() == "pc"
                    && item.GetValueOrDefault("desk", "")?.ToString() == d1)
                {
                    pc1 = kv.Key;
                    break;
                }
            }
            Assert.NotEmpty(pc1);
            Assert.Equal("worn", EquipmentMaintenance.Status(s.State, pc1));
            int maintCost = Convert.ToInt32(EquipmentMaintenance.Quote(s.State, pc1)["cost"]);
            Assert.True(maintCost > 0);

            string dir = Path.Combine(Path.GetTempPath(), "saas_ceo_maint_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "maint-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var poor = new Shift(); Assert.True(ChapterSave.LoadInto(poor.State, prefix));
                var rich = new Shift(); Assert.True(ChapterSave.LoadInto(rich.State, prefix));
                poor.Cash = 450;
                rich.Cash = 2000;
                Assert.True(CeoPolicies.SetPolicy(poor.State, "auto_maintenance", true));
                Assert.True(CeoPolicies.SetPolicy(rich.State, "auto_maintenance", true));
                Flow(poor, 1);
                Flow(rich, 1);
                Assert.Equal("worn", EquipmentMaintenance.Status(poor.State, pc1));
                Assert.Equal(450, poor.Cash);
                Assert.Equal("good", EquipmentMaintenance.Status(rich.State, pc1));
                Assert.Equal(2000 - maintCost, rich.Cash);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
