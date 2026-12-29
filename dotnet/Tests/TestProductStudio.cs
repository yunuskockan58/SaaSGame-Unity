using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestProductStudio
    {
        private static Shift LiveSaas(int cash = 2000, int trust = 85)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "StudioQA", ["skill"] = 0, ["color"] = 1 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = cash;
            s.Trust = trust;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Selected = 0;
            s.Backup = 2;
            s.Queue = 0;
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.EnsureLayoutScope();
            return s;
        }

        [Fact]
        public void WeightValidationAndFitScores()
        {
            foreach (var pid in ProductStudio.Products)
            {
                var ideal = ProductStudio.IdealWeights(pid);
                Assert.True(ProductStudio.ValidWeights(ideal));
                Assert.Equal(100, ProductStudio.WeightsSum(ideal));
            }
            Assert.True(ProductStudio.ValidWeights(new Dictionary<string, object> { ["ux"] = 25, ["perf"] = 25, ["security"] = 25, ["efficiency"] = 25 }));
            Assert.False(ProductStudio.ValidWeights(new Dictionary<string, object> { ["ux"] = 25, ["perf"] = 25, ["security"] = 25, ["efficiency"] = 24 }));
            Assert.False(ProductStudio.ValidWeights(new Dictionary<string, object> { ["ux"] = -5, ["perf"] = 35, ["security"] = 35, ["efficiency"] = 35 }));

            var idealB = ProductStudio.IdealWeights("booking");
            var badB = new Dictionary<string, object> { ["ux"] = 0, ["perf"] = 0, ["security"] = 100, ["efficiency"] = 0 };
            Assert.Equal(60, ProductStudio.FitScore("booking", idealB));
            Assert.Equal(0, ProductStudio.FitScore("booking", badB));
        }

        [Fact]
        public void ShipNowVsPolishQaLifecycle()
        {
            var idealB = ProductStudio.IdealWeights("booking");
            var feats = new List<object> { "mobile_ui", "two_factor", "live_reports" };

            var sRush = LiveSaas(2000, 80);
            var rushRes = ProductStudio.Launch(sRush.State, "ship_now", "booking", idealB, feats);
            Assert.True(Convert.ToBoolean(rushRes["ok"]));
            var rushRep = (Dictionary<string, object>)rushRes["data"];
            Assert.Equal(9, Convert.ToInt32(rushRep["queue_added"]));
            Assert.Equal(9, sRush.Queue);
            Assert.Equal(2, ProductPortfolio.LoadUnits(sRush.State));
            Assert.Equal(1, ProductPortfolio.HeatUnits(sRush.State));

            var sPol = LiveSaas(2000, 80);
            var polRes = ProductStudio.Launch(sPol.State, "polish", "booking", idealB, feats);
            Assert.True(Convert.ToBoolean(polRes["ok"]));
            Assert.True(ProductStudio.HasPendingQa(sPol.State));
            Assert.False(Convert.ToBoolean(ProductStudio.Launch(sPol.State, "ship_now", "booking", idealB, new List<object>())["ok"]));
            Assert.True(OfficeClock.NextDay(sPol.State));
            Assert.True(ProductStudio.HasPendingQa(sPol.State));
            sPol.Queue = 0;
            Assert.True(OfficeClock.NextDay(sPol.State));
            Assert.False(ProductStudio.HasPendingQa(sPol.State));
            var history = (List<object>)sPol.ProductStudioBook["history"];
            Assert.Single(history);
            var polRep = (Dictionary<string, object>)history[0];
            Assert.True(Convert.ToInt32(polRep["score"]) > Convert.ToInt32(rushRep["score"]));
            Assert.True(Convert.ToInt32(polRep["queue_added"]) < Convert.ToInt32(rushRep["queue_added"]));
        }
    }
}
