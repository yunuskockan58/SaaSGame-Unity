using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestEquipment
    {
        private static Shift Chapter()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Offer(1);
            for (var k = 0; k < 4; k++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.OpenTeamDay();
            for (var k = 0; k < 3; k++) s.FinishTeamDay();
            s.OpenHosting();
            s.SelectHosting(2);
            return s;
        }

        [Fact]
        public void EquipmentCatalog_ValidatesTiersAndPersistsGearState()
        {
            CoreHooks.EnsureInitialized();
            Assert.Equal(2, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 0, -1, -1, 0 }).GetInt("cap", -1));
            Assert.Equal(0, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 1, -1, 0, 0 }).GetInt("cap", -1));
            Assert.Equal(2, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 1, 0, -1, 0 }).GetInt("cap", -1));
            Assert.Equal(1, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 1, 0, 0, -1 }).GetInt("cap", -1));
            Assert.Equal(3, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 1, 0, 0, 0 }).GetInt("cap", -1));
            Assert.Equal(5, EquipmentCatalog.State(new System.Collections.Generic.List<int> { 2, 1, 1, 1 }).GetInt("cap", -1));

            var s = Chapter();
            var cash = s.Cash;
            Assert.NotEmpty(s.GearQuote(0, 1));
            Assert.Equal(cash, s.Cash);
            Assert.True(s.InstallGear(1, 0));
            Assert.True(s.InstallGear(0, 1));
            Assert.True(s.InstallGear(2, 0));
            Assert.True(s.InstallGear(3, 0));
            Assert.False(s.InstallGear(3, 0));
            Assert.Equal(cash - 480, s.Cash);
            s.BuyUplink();
            Assert.Equal(cash - 480, s.Cash);

            var basePath = Path.Combine(Path.GetTempPath(), $"saas_eq_{Guid.NewGuid():N}_");
            try
            {
                Assert.True(ChapterSave.SaveFrom(s.State, basePath));
                var x = new Shift();
                Assert.True(ChapterSave.LoadInto(x.State, basePath));
                Assert.True(x.GearEnabled);
                Assert.Equal(cash - 480, x.Cash);
                x.RunHosting(false);
                x.RunHosting(false);
                Assert.Equal(672, x.HostingNet);
                Assert.Equal(9, x.HostingServed);
            }
            finally
            {
                for (var slot = 0; slot < 2; slot++)
                {
                    var p = $"{basePath}{slot}.json";
                    if (File.Exists(p)) File.Delete(p);
                }
            }
        }
    }
}
