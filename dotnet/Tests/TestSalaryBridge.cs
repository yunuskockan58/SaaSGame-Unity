using System;
using System.IO;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSalaryBridge
    {
        private static Shift Opening()
        {
            var s = new Shift();
            s.Offer(1);
            for (int i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(false);
            s.OpenTeamDay();
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void SalaryBridgeCarriesUnpaidDebtAndSettlesAcrossHostingAndServices()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_salary_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "sal-");
                var s = Opening();
                for (int i = 0; i < 6; i++) Assert.True(s.Recruit("dev", 2));
                while (s.Phase == 8) Assert.True(OfficeClock.NextDay(s.State));
                Assert.Equal(0, s.Cash);
                Assert.Equal(475, s.PayrollPaid);
                Assert.Equal(3035, s.WageBalance());

                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                loaded.OpenHosting();
                Assert.Equal(0, loaded.Cash);
                Assert.Equal(475, loaded.PayrollPaid);
                Assert.Equal(3035, loaded.WageBalance());
                Assert.Equal(6, loaded.CountRole("dev"));

                var other = Opening();
                Assert.True(other.Recruit("dev", 1));
                while (other.Phase == 8) Assert.True(OfficeClock.NextDay(other.State));
                other.OpenHosting();
                other.SelectHosting(1);
                int cashBefore = other.Cash;
                int payrollBefore = other.PayrollPaid;
                int wage = other.DailyWages();
                int margin = other.HostingMargin(true);
                other.RunHosting(true);
                Assert.Equal(12, other.Phase);
                Assert.Equal(cashBefore + margin - 2 * wage, other.Cash);
                Assert.Equal(payrollBefore + 2 * wage, other.PayrollPaid);

                int bank = other.Cash;
                other.RunHosting(true);
                Assert.Equal(bank, other.Cash);
                other.OpenServices();
                other.CloseServices();
                Assert.Equal(payrollBefore + 5 * wage, other.PayrollPaid);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
