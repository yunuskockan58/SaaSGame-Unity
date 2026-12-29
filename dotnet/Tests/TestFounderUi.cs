using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFounderUi
    {
        [Fact]
        public void FounderSetup_HiringWagesAndCancelJob_MatchExactCosts()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Cash = 5000,
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "Bulut Ofis", ["skill"] = 0, ["color"] = 1 },
            };
            OfficeClock.Ensure(s.State);
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("dev", 1));
            Assert.True(s.Recruit("dev", 2));
            Assert.Equal(2, s.CountRole("dev"));
            Assert.Equal(415, s.DailyWages());

            s.Offer(1);
            Assert.True(OfficeClock.Start(s.State, "client"));
            var beforeCancel = s.Cash;
            Assert.True(OfficeClock.Cancel(s.State));
            Assert.Equal(beforeCancel - 144, s.Cash);
        }
    }
}
