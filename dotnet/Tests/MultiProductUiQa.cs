using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class MultiProductUiQa
    {
        private static Dictionary<string, object> ProductRow(Shift s, string id)
        {
            return ProductPortfolio.Snapshot(s.State).GetList("products")
                .OfType<Dictionary<string, object>>()
                .FirstOrDefault(p => p.GetString("id", "") == id) ?? new Dictionary<string, object>();
        }

        [Fact]
        public void Portfolio_UnlocksLogPulseAndPayShieldIndependently()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 6000 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            var deskId = OnboardingCase.Station(s);
            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.True(OnboardingCase.Until(s, 2, deskId));
            Assert.True(OfficeClock.Start(s.State, "product"));
            Assert.True(OnboardingCase.Until(s, 5, deskId));
            s.Activate(true);
            if (!ProductPortfolio.Pending(s.State).IsEmpty())
                Assert.True(ProductPortfolio.Acknowledge(s.State).GetBool("ok", false));

            s.CapacityDecision(false);
            s.BuyBackup(2);
            OfficeClock.Advance(s.State, 2000, false);
            Assert.True(OfficeClock.StartNight(s.State, 0, false));
            OfficeClock.Advance(s.State, 2000, false);
            s.OpenTeamDay();
            OfficeClock.Ensure(s.State);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            Assert.NotEqual("", Hr99Case.Put(s, "rack", new[] { 1, 2 }, new Dictionary<string, object> { ["tier"] = 1 }));
            Assert.NotEqual("", Hr99Case.Put(s, "ac", new[] { 1, 3 }));

            Assert.False(ProductRow(s, "logpulse").GetBool("active", false));
            Assert.False(ProductRow(s, "payshield").GetBool("active", false));
            Assert.Equal("booking", ProductPortfolio.Snapshot(s.State).GetList("products")
                .OfType<Dictionary<string, object>>()
                .First(p => p.GetBool("active", false))
                .GetString("id", ""));

            for (var i = 0; i < 3; i++) s.TeamWork(1);
            if (!ProductPortfolio.Pending(s.State).IsEmpty())
                Assert.True(ProductPortfolio.Acknowledge(s.State).GetBool("ok", false));

            var cashBefore = s.Cash;
            Assert.True(ProductPortfolio.Activate(s.State, "logpulse").GetBool("ok", false));
            Assert.True(ProductRow(s, "logpulse").GetBool("active", false));
            Assert.True(s.Cash < cashBefore);
            if (!ProductPortfolio.Pending(s.State).IsEmpty())
                Assert.True(ProductPortfolio.Acknowledge(s.State).GetBool("ok", false));
            Assert.Contains("payshield", ProductPortfolio.Ids);
        }
    }
}
