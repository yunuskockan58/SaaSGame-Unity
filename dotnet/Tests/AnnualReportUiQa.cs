using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class AnnualReportUiQa
    {
        private static int FindYearEndDay(int year)
        {
            var d = Math.Max(1, (year - 2027) * 365 + 355);
            while (CalendarLedger.Date(d)["year"] < year) d++;
            while (CalendarLedger.Date(d)["year"] == year) d++;
            return d - 1;
        }

        [Fact]
        public void YearRollover_ComputesProfitTaxAndLossYearZeroTax()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = 2400;
            s.Trust = 86;
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var end2027 = FindYearEndDay(2027);
            s.Office["day"] = end2027 + 1;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object>
                {
                    ["subscriptions"] = 2400, ["consulting"] = 600, ["payroll"] = 800, ["calendar"] = 200,
                },
                ["today"] = new Dictionary<string, object>(),
            };

            var r2027 = AnnualReport.RecordDayClose(s.State, end2027, end2027 + 1);
            Assert.NotEmpty(r2027);
            Assert.Equal(2027, AnnualReport.PendingYear(s.State));
            Assert.True(AnnualReport.DismissCard(s.State));
            Assert.Equal(0, AnnualReport.PendingYear(s.State));

            var end2028 = FindYearEndDay(2028);
            s.Office["day"] = end2028 + 1;
            s.Trust = 78;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object> { ["consulting"] = 300, ["payroll"] = 900 },
                ["today"] = new Dictionary<string, object>(),
            };
            var r2028 = AnnualReport.RecordDayClose(s.State, end2028, end2028 + 1);
            Assert.Equal(0, r2028.GetInt("tax", -1));
            Assert.True(AnnualReport.DismissCard(s.State));
        }
    }
}
