using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class MaintenanceUiQa
    {
        private sealed class ShiftHost : ISimStudioHost
        {
            private readonly Shift _s;
            public ShiftHost(Shift s) => _s = s;
            public string StudioReason(Dictionary<string, object> action) => _s.StudioReason(action);
            public bool StudioAction(Dictionary<string, object> action) => _s.StudioAction(action);
            public void RecordCash(string category, double amount) => _s.RecordCash(category, (int)amount);
        }

        [Fact]
        public void EquipmentWear_RepairFaultedAcAndServiceWornPc()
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
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["tier"] = 0, ["pc_tier"] = 1,
                ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0,
            }));
            string pcId = "";
            foreach (var kv in s.Studio.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> e && e.GetString("kind", "") == "pc" && e.GetString("desk", "") == "i1")
                    pcId = kv.Key;
            }
            Assert.NotEqual("", pcId);
            Hr99Case.Put(s, "rack", new[] { 8, 2 });
            var acId = Hr99Case.Put(s, "ac", new[] { 12, 2 });

            s.Office["part_minutes"] = new Dictionary<string, object>
            {
                [pcId] = 24000.0,
                [acId] = 38400.0,
            };

            Assert.Equal("fault", EquipmentMaintenance.Status(s.State, acId));
            Assert.Equal("worn", EquipmentMaintenance.Status(s.State, pcId));
            Assert.Equal(2, EquipmentMaintenance.AttentionCount(s.State));

            var host = new ShiftHost(s);
            var cashBefore = s.Cash;
            Assert.True(EquipmentMaintenance.Perform(s.State, acId, host).GetBool("ok", false));
            Assert.Equal(cashBefore - 18, s.Cash);
            Assert.Equal("good", EquipmentMaintenance.Status(s.State, acId));

            var cashMid = s.Cash;
            Assert.True(EquipmentMaintenance.PerformAll(s.State, host).GetBool("ok", false));
            Assert.Equal(cashMid - 16, s.Cash);
            Assert.Equal(0, EquipmentMaintenance.AttentionCount(s.State));
            Assert.Equal(34, FinanceSummary.Day(s.State).GetDict("entries").GetInt("maintenance_cost", 0));
        }
    }
}
