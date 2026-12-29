using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCutover
    {
        private static Shift Customer(int i, bool keep = true)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Offer(1);
            for (var h = 0; h < 4; h++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.OpenTeamDay();
            for (var k = 0; k < 3; k++) s.FinishTeamDay();
            s.OpenHosting();
            s.SelectHosting(2);
            s.BuyRack();
            s.BuyUplink();
            s.RunHosting(false);
            s.OpenServices();
            s.CloseServices();
            s.Queue = 2;
            s.StartPortfolio();
            s.SignCustomer(i, i == 1);
            s.CloseCustomerPeriod(false);
            s.CloseCustomerPeriod(keep && i == 1);
            return s;
        }

        [Fact]
        public void MigrationCutover_PreservesCapacityAndCompletesAfterSaveLoad()
        {
            var clinic = Customer(1);
            var quiet = Customer(0);
            var lost = Customer(1, false);
            var c = clinic.Cash;

            Assert.Equal(3, clinic.CurrentBillableCap());
            clinic.OpenMigration();
            Assert.Equal(100, clinic.MigrationQuote(0).GetInt("credit", -1));
            Assert.Equal(0, clinic.MigrationQuote(1).GetInt("credit", -1));

            var c0 = quiet.Cash;
            quiet.OpenMigration();
            Assert.Equal(0, quiet.MigrationQuote(0).GetInt("credit", -1));
            Assert.True(quiet.MigrationQuote(0).GetInt("price", 0) < quiet.MigrationQuote(1).GetInt("price", 0));
            quiet.LeaveMigration();
            Assert.Equal(c0, quiet.Cash);
            Assert.Equal(3, quiet.CurrentBillableCap());

            lost.OpenMigration();
            Assert.Equal(17, lost.Phase);
            Assert.Equal(0, lost.CurrentBillableCap());

            clinic.CommitMigration(1);
            clinic.MigrationWork();
            Assert.Equal(3, clinic.CurrentBillableCap());
            Assert.Equal(c - 110, clinic.Cash);

            var basePath = Path.Combine(Path.GetTempPath(), $"saas_cut_{Guid.NewGuid():N}_");
            try
            {
                Assert.True(ChapterSave.SaveFrom(clinic.State, basePath));
                var z = new Shift();
                Assert.True(ChapterSave.LoadInto(z.State, basePath));
                Assert.Equal(3, z.CurrentBillableCap());
                Assert.Equal(2, z.Migration.GetInt("left", 0));
                z.MigrationWork();
                z.MigrationWork();
                z.MigrationWork();
                Assert.Equal(20, z.Phase);
                Assert.Equal(5, z.CurrentBillableCap());
                Assert.Equal(c - 110, z.Cash);
                Assert.Equal(5, z.Time);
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
