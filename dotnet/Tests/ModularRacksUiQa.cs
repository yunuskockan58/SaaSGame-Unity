using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ModularRacksUiQa
    {
        [Fact]
        public void MigrateUpgradeAndIsolateFaultBetweenRacks()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 10000 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Trust = 92;
            s.Capacity = 2;
            s.Load = 2;
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var r1 = Hr99Case.Put(s, "rack", new[] { 8, 2 }, new Dictionary<string, object> { ["tier"] = 1 });
            var r2 = Hr99Case.Put(s, "rack", new[] { 9, 2 }, new Dictionary<string, object> { ["tier"] = 0 });

            Assert.True(ModularRacks.MigrateFromStudio(s.State).GetBool("ok", false));
            Assert.True(ModularRacks.IsActive(s.State));
            Assert.Equal(2, s.State.GetDict("modular_racks").GetDict("racks").Count);

            Assert.True(ModularRacks.InstallModule(s.State, r1, "ups_2u").GetBool("ok", false));
            Assert.True(ModularRacks.InstallModule(s.State, r1, "switch_1u").GetBool("ok", false));
            Assert.True(ModularRacks.HasUps(s.State, r1));
            Assert.True(ModularRacks.HasSwitch(s.State, r1));
            Assert.True(ModularRacks.InstallNoc(s.State).GetBool("ok", false));

            Assert.True(ModularRacks.UpgradeModule(s.State, r1, "m1", "cpu").GetBool("ok", false));
            Assert.True(ModularRacks.UpgradeModule(s.State, r1, "m1", "ram").GetBool("ok", false));
            var m1 = s.State.GetDict("modular_racks").GetDict("racks").GetDict(r1).GetDict("modules").GetDict("m1");
            Assert.Equal(17, m1.GetInt("cpu", 0));
            Assert.Equal(224, m1.GetInt("ram", 0));

            Assert.True(ModularRacks.MoveService(s.State, "booking", r2, "m3").GetBool("ok", false));
            Assert.True(ModularRacks.SetModuleFault(s.State, r2, "m3", true));
            Assert.False(ModularRacks.ServiceHealth(s.State, "booking").GetBool("healthy", true));
            Assert.Equal("critical", ModularRacks.NocSummary(s.State).GetString("level", ""));
        }
    }
}
