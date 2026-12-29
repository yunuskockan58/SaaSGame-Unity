using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestAnnualReport
    {
        private static Shift FreshShift(int cash = 5000)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "AnnualQA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = cash,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            OfficeClock.Ensure(s.State);
            return s;
        }

        private static int FindYearEndDay(int year)
        {
            var d = System.Math.Max(1, (year - 2027) * 365 + 355);
            while (CalendarLedger.Date(d)["year"] < year) d++;
            while (CalendarLedger.Date(d)["year"] == year) d++;
            return d - 1;
        }

        [Fact]
        public void YearEnd_Charges15PercentTaxOnProfitAndZeroOnLoss()
        {
            var end2027 = FindYearEndDay(2027);
            var end2028 = FindYearEndDay(2028);
            Assert.Equal(2027, AnnualReport.YearOfDay(1));
            Assert.Equal(2027, AnnualReport.YearOfDay(end2027));
            Assert.Equal(2028, AnnualReport.YearOfDay(end2027 + 1));

            var s = FreshShift(2000);
            s.Trust = 80;
            s.Office["day"] = end2027;
            AnnualReport.RecordDayClose(s.State, 10, 11, new Dictionary<string, object> { ["consulting"] = 600, ["calendar"] = 200 });
            s.Trust = 92;
            s.Office["day"] = end2027 + 1;
            s.Cash = 2500;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object> { ["subscriptions"] = 1400, ["payroll"] = 300 },
                ["today"] = new Dictionary<string, object>(),
            };
            var r2027 = AnnualReport.RecordDayClose(s.State, end2027, end2027 + 1);
            Assert.Equal(2027, r2027.GetInt("year", 0));
            Assert.Equal(1500, r2027.GetInt("net_profit", 0));
            Assert.Equal(225, r2027.GetInt("tax", 0));
            Assert.Equal(2275, s.Cash);
            Assert.True(AnnualReport.DismissCard(s.State));
            Assert.False(AnnualReport.DismissCard(s.State));

            // Idempotent re-close does nothing.
            Assert.Empty(AnnualReport.RecordDayClose(s.State, end2027, end2027 + 1, new Dictionary<string, object> { ["subscriptions"] = 9999 }));
            Assert.Equal(2275, s.Cash);

            // 2028 loss -> 0 tax.
            s.Office["day"] = end2028 + 1;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object> { ["consulting"] = 300, ["payroll"] = 900 },
                ["today"] = new Dictionary<string, object>(),
            };
            var r2028 = AnnualReport.RecordDayClose(s.State, end2028, end2028 + 1);
            Assert.Equal(-600, r2028.GetInt("net_profit", 0));
            Assert.Equal(0, r2028.GetInt("tax", 0));
            Assert.Equal(15, AnnualReport.CalcTax(101));
            Assert.Equal(16, AnnualReport.CalcTax(105));
            Assert.Equal(0, AnnualReport.CalcTax(-500));
        }

        [Fact]
        public void InsufficientCash_AccruesTaxDueWithoutGoingNegative()
        {
            var end2027 = FindYearEndDay(2027);
            var s = FreshShift(40);
            s.Office["day"] = end2027 + 1;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object> { ["consulting"] = 1000, ["calendar"] = 0 },
                ["today"] = new Dictionary<string, object>(),
            };
            var r = AnnualReport.RecordDayClose(s.State, end2027, end2027 + 1);
            Assert.Equal(150, r.GetInt("tax", 0));
            Assert.Equal(40, r.GetInt("tax_paid", 0));
            Assert.Equal(110, r.GetInt("tax_due_added", 0));
            Assert.Equal(0, s.Cash);
            Assert.Equal(110, AnnualReport.TaxDue(s.State));
        }
    }
}
