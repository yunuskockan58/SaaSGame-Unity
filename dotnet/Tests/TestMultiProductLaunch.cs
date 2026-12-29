using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestMultiProductLaunch
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 80 };
            Assert.True(Saas109Case.Start(s, true));
            return s;
        }

        private static Dictionary<string, object> Row(Shift s, string id)
        {
            foreach (Dictionary<string, object> p in (List<object>)ProductPortfolio.Snapshot(s.State)["products"])
                if (p["id"]?.ToString() == id) return p;
            return new Dictionary<string, object>();
        }

        private static Dictionary<string, object> Consume(Shift s, string id, string version)
        {
            var report = ProductPortfolio.Pending(s.State);
            Assert.NotEmpty(report);
            Assert.Equal(id, report["product"]?.ToString());
            Assert.Equal(version, report["version"]?.ToString());
            int score = Convert.ToInt32(report["score"]);
            Assert.InRange(score, 0, 100);
            ProductPortfolio.Acknowledge(s.State);
            Assert.Empty(ProductPortfolio.Pending(s.State));
            return report;
        }

        [Fact]
        public void GatesIndependentWorkAndContextualScores()
        {
            var newGame = new Shift();
            Assert.False(Convert.ToBoolean(ProductPortfolio.Activate(newGame.State, "logpulse")["ok"]));
            Assert.False(Convert.ToBoolean(ProductPortfolio.Activate(newGame.State, "payshield")["ok"]));

            var bad = BaseShift();
            bad.Queue = 12; bad.Trust = 35;
            Assert.True(Convert.ToBoolean(ProductPortfolio.Activate(bad.State, "logpulse")["ok"]));
            var badRep = Consume(bad, "logpulse", "v1.0");

            var mid = BaseShift();
            mid.Queue = 12; mid.Trust = 92;
            Assert.True(Convert.ToBoolean(ProductPortfolio.Activate(mid.State, "logpulse")["ok"]));
            var midRep = Consume(mid, "logpulse", "v1.0");

            var good = BaseShift();
            good.Queue = 0; good.Trust = 92;
            int trustBefore = good.Trust;
            Assert.True(Convert.ToBoolean(ProductPortfolio.Activate(good.State, "logpulse")["ok"]));
            var goodRep = Consume(good, "logpulse", "v1.0");

            Assert.True(Convert.ToInt32(goodRep["score"]) > Convert.ToInt32(midRep["score"]));
            Assert.True(Convert.ToInt32(midRep["score"]) > Convert.ToInt32(badRep["score"]));
            Assert.False(Convert.ToBoolean(badRep["bonus"]));
            Assert.True(Convert.ToBoolean(goodRep["bonus"]));
            Assert.Equal(trustBefore + 2, good.Trust);
            Assert.Equal(35, bad.Trust);

            // Independent product feature work
            Assert.True(Convert.ToBoolean(ProductPortfolio.Select(good.State, "logpulse")["ok"]));
            for (int i = 0; i < 3; i++) good.TeamWork(1);
            Consume(good, "logpulse", "v1.5");
            Assert.Equal(0, good.Feature);
            Assert.False(Convert.ToBoolean(Row(good, "payshield")["active"]));
            Assert.True(Convert.ToBoolean(ProductPortfolio.Activate(good.State, "payshield")["ok"]));
            Consume(good, "payshield", "v1.0");
        }

        [Fact]
        public void SwitchWorkSavesPartialFeatureCreditAndRoundtrips()
        {
            var s = BaseShift();
            Assert.True(Convert.ToBoolean(ProductPortfolio.Activate(s.State, "logpulse")["ok"]));
            Consume(s, "logpulse", "v1.0");
            Assert.True(Convert.ToBoolean(ProductPortfolio.Select(s.State, "logpulse")["ok"]));
            Assert.True(OfficeClock.Start(s.State, "feature"));
            s.Office["speed"] = 8;
            OfficeClock.Advance(s.State, 30.0 * 1.5 / 8.0, true);
            Assert.True(Convert.ToBoolean(ProductPortfolio.Select(s.State, "booking")["ok"]));
            OfficeClock.Advance(s.State, 10.0 * 1.5 / 8.0, true);
            Assert.True(Convert.ToBoolean(ProductPortfolio.Select(s.State, "logpulse")["ok"]));
            OfficeClock.Advance(s.State, 300.0 * 1.5 / 8.0, true);
            Assert.Equal(3, Convert.ToInt32(Row(s, "logpulse")["feature"]));
            Assert.Equal(0, s.Feature);
            var bank = (Dictionary<string, object>)s.Office["feature_bank"];
            Assert.Equal(10.0, Convert.ToDouble(bank["booking"]), 2);

            string dir = Path.Combine(Path.GetTempPath(), "saas_prod136_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "partial-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var z = new Shift();
                Assert.True(ChapterSave.LoadInto(z.State, prefix));
                Assert.Equal(10.0, Convert.ToDouble(((Dictionary<string, object>)z.Office["feature_bank"])["booking"]), 2);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
