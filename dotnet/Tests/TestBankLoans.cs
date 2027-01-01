using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestBankLoans
    {
        private static Shift Fresh(int cash = 900, int trust = 100)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = cash,
                Trust = trust,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void Catalog_AndEmergencyAndGrowthRepaymentSchedules()
        {
            CoreHooks.EnsureInitialized();
            var raw = JsonHelper.ParseDict(File.ReadAllText(BankLoans.Source));
            Assert.True(BankLoans.ValidCatalog(raw));

            var s = Fresh(500, 50);
            Assert.Equal("trust", BankLoans.Reason(s.State, "growth"));
            Assert.True(BankLoans.Take(s.State, "emergency"));
            Assert.Equal(1925, s.Cash);
            Assert.Equal(1500, FinanceSummary.Day(s.State).GetDict("entries").GetInt("loan_disbursement", 0));
            Assert.Equal(75, FinanceSummary.Day(s.State).GetDict("entries").GetInt("loan_fee", 0));
            Assert.Equal("active_loan", BankLoans.Reason(s.State, "emergency"));

            var g = Fresh(100, 65);
            Assert.True(BankLoans.Take(g.State, "growth"));
            Assert.Equal(3390, g.Cash);
            g.Cash = 10000;
            var paid = 0;
            var workdays = 0;
            for (var i = 0; i < 40 && BankLoans.HasActive(g.State); i++)
            {
                var d = g.Office.GetInt("day", 1);
                var wk = CalendarLedger.IsWeekend(d);
                Assert.True(OfficeClock.NextDay(g.State));
                var lp = FinanceSummary.Day(g.State, true).GetDict("entries").GetInt("loan_payment", 0);
                if (wk) Assert.Equal(0, lp);
                else
                {
                    workdays++;
                    Assert.Equal(workdays == 20 ? 225 : 235, lp);
                    paid += lp;
                }
            }
            Assert.Equal(20, workdays);
            Assert.Equal(4690, paid);
            Assert.False(BankLoans.HasActive(g.State));
        }

        [Fact]
        public void Snapshot_OffersAreReadableRows()
        {
            var s = Fresh(500, 100);
            var offers = BankLoans.Snapshot(s.State).GetList("offers");
            Assert.Equal(BankLoans.Ids.Count, offers.Count);
            foreach (var offer in offers)
            {
                var row = Assert.IsType<Dictionary<string, object>>(offer);
                Assert.True(row.GetInt("net", 0) > 0);
            }
        }

        [Fact]
        public void ThreeMissedDays_TriggerDefaultBanOnceAndEarlyPayoffKeepsBan()
        {
            var s = Fresh(500, 100);
            Assert.True(BankLoans.Take(s.State, "emergency"));
            s.Cash = 50;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(184, BankLoans.OverdueBalance(s.State));
            Assert.Equal(96, s.Trust);
            Assert.False(BankLoans.IsDefaulted(s.State));

            s.Cash = 10;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(368, BankLoans.OverdueBalance(s.State));
            Assert.Equal(92, s.Trust);

            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(BankLoans.IsDefaulted(s.State));
            Assert.True(BankLoans.IsBanned(s.State));
            Assert.Equal(80, s.Trust);
            Assert.Equal(1, s.State.GetDict("bank_loans").GetInt("defaults_count", 0));

            s.Cash = 3000;
            Assert.True(BankLoans.EarlyPayoff(s.State));
            Assert.False(BankLoans.HasActive(s.State));
            Assert.Equal(0, BankLoans.OverdueBalance(s.State));
            Assert.True(BankLoans.IsBanned(s.State));
        }
    }
}
