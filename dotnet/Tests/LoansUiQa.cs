using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class LoansUiQa
    {
        [Fact]
        public void EmergencyLoan_DisburseMissPaymentsDefaultAndPayoff()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var cashBefore = s.Cash;
            Assert.True(BankLoans.Take(s.State, "emergency"));
            Assert.True(BankLoans.HasActive(s.State));
            Assert.Equal(cashBefore + 1425, s.Cash);

            var entries = FinanceSummary.Day(s.State).GetDict("entries");
            Assert.Equal(1500, entries.GetInt("loan_disbursement", 0));
            Assert.Equal(75, entries.GetInt("loan_fee", 0));

            s.Cash = 10;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(BankLoans.Snapshot(s.State).GetInt("overdue", 0) > 0);

            s.Cash = 10;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(BankLoans.Snapshot(s.State).GetBool("defaulted", false));

            s.Cash = 5000;
            Assert.True(BankLoans.EarlyPayoff(s.State));
            Assert.False(BankLoans.HasActive(s.State));
            Assert.True(BankLoans.IsBanned(s.State));
        }
    }
}
