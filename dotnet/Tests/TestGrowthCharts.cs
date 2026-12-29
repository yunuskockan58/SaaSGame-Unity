using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestGrowthCharts
    {
        private static Shift FreshShift(int cash = 5000)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "GrowthQA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = cash,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void Cap90_Slices15d30dAllAndComputesMinMaxDelta()
        {
            var s = FreshShift(2000);
            for (var d = 1; d <= 100; d++)
            {
                s.Office["day"] = d + 1;
                s.Cash = 2000 + d * 10;
                s.Trust = MathHelpers.Clampi(50 + (d % 40), 0, 100);
                var inc = 100 + d * 5;
                var cost = d % 4 == 0 ? 120 : 80;
                Assert.True(GrowthHistory.RecordClose(s.State, d, new Dictionary<string, object> { ["consulting"] = inc, ["calendar"] = cost }));
            }
            var hist = s.State.GetList("growth_history");
            Assert.Equal(GrowthHistory.MaxPoints, hist.Count);
            Assert.Equal(11, ((Dictionary<string, object>)hist[0]).GetInt("day", 0));
            Assert.Equal(100, ((Dictionary<string, object>)hist[89]).GetInt("day", 0));

            var r15 = GrowthHistory.Summary(s.State, "15d");
            var r30 = GrowthHistory.Summary(s.State, "30d");
            var rall = GrowthHistory.Summary(s.State, "all");
            Assert.Equal(15, r15.GetInt("shown_days", 0));
            Assert.Equal(30, r30.GetInt("shown_days", 0));
            Assert.Equal(90, rall.GetInt("shown_days", 0));
            Assert.Equal(2860, r15.GetDict("cash").GetInt("min", 0));
            Assert.Equal(3000, r15.GetDict("cash").GetInt("max", 0));
            Assert.Equal(140, r15.GetDict("cash").GetInt("delta", 0));

            var empty = FreshShift(900);
            var re = GrowthHistory.Summary(empty.State, "bogus");
            Assert.Equal("all", re.GetString("range", ""));
            Assert.Equal(0, re.GetInt("shown_days", -1));
        }

        [Fact]
        public void ActiveSubscribers_AggregatesBookingManagedPortfolioAndVps()
        {
            var s = FreshShift(4000);
            s.Product = true;
            s.Phase = 8;
            s.Capacity = 6;
            s.Load = 2;
            s.Sales = 410;
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            Assert.Equal(2, GrowthHistory.ActiveSubscribers(s.State));

            s.Subscribers["managed"] = new Dictionary<string, object>
            {
                ["customers"] = new List<object>
                {
                    new Dictionary<string, object> { ["id"] = "db-1" },
                    new Dictionary<string, object> { ["id"] = "db-2" },
                },
            };
            s.Subscribers["product_portfolio"] = new Dictionary<string, object>
            {
                ["lines"] = new Dictionary<string, object>
                {
                    ["logpulse"] = new Dictionary<string, object> { ["customers"] = new List<object> { new Dictionary<string, object> { ["id"] = "lp-1" } } },
                    ["cloudvault"] = new Dictionary<string, object>
                    {
                        ["customers"] = new List<object>
                        {
                            new Dictionary<string, object> { ["id"] = "cv-1" },
                            new Dictionary<string, object> { ["id"] = "cv-2" },
                            new Dictionary<string, object> { ["id"] = "cv-3" },
                        },
                    },
                },
            };
            s.State["vps_hosting"] = new Dictionary<string, object>
            {
                ["tenants"] = new List<object> { new Dictionary<string, object> { ["id"] = "vps-1-0" } },
            };
            Assert.Equal(9, GrowthHistory.ActiveSubscribers(s.State));
        }
    }
}
