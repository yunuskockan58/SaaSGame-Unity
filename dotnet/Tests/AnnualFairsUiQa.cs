using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class AnnualFairsUiQa
    {
        [Fact]
        public void SummerFair_BoothGeneratesLeadsAndConvertsIntoPipeline()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = 2500;
            s.Trust = 82;
            s.Capacity = 4;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Selected = 0;
            s.Backup = 1;
            s.Queue = 0;
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(s.Recruit("sales", 0));
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;

            var summerStart = AnnualFairs.CivilDayForDate(2027, 6, 14);
            s.Office["day"] = summerStart;
            s.Office["minute"] = 540.0;
            s.Office["calendar"] = new Dictionary<string, object>
            {
                ["last_day"] = summerStart, ["last_month"] = 202706, ["baseline_month"] = 202706,
            };

            var cashBefore = s.Cash;
            var trustBefore = s.Trust;
            var res = AnnualFairs.Choose(s.State, "summer_cloud", "booth");
            Assert.True(res.GetBool("ok", false));
            Assert.Equal(cashBefore - 1550, s.Cash);
            Assert.Equal(trustBefore + 7, s.Trust);
            Assert.Equal(5, s.Time);

            var fairBook = s.State.GetDict("annual_fairs");
            var leads = fairBook.GetList("leads");
            Assert.Equal(3, leads.Count);

            var bkId = ((Dictionary<string, object>)leads[0]).GetString("id", "");
            Assert.True(AnnualFairs.SetLeadStatus(s.State, bkId, "converted").GetBool("ok", false));
            Assert.Equal("converted", ((Dictionary<string, object>)leads[0]).GetString("status", ""));
            Assert.Single(s.Subscribers.GetList("leads"));

            var dbId = ((Dictionary<string, object>)leads[1]).GetString("id", "");
            Assert.True(AnnualFairs.SetLeadStatus(s.State, dbId, "engaged").GetBool("ok", false));
            Assert.Equal("engaged", ((Dictionary<string, object>)leads[1]).GetString("status", ""));

            var flow = FinanceSummary.Day(s.State);
            Assert.Equal(1550, flow.GetDict("entries").GetInt("fair_cost", 0));
        }
    }
}
