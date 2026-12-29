using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class HrOfficeUiQa
    {
        [Fact]
        public void Roles_UnearnedPromotionBlockedThenPromoteAndDismissWork()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var kioskId = Hr99Case.Put(s, "ops_kiosk", new[] { 3, 3 });
            Assert.NotEqual("", kioskId);

            var beforeHire = s.Cash;
            Assert.True(s.Recruit("support", 1));
            Assert.True(s.Recruit("network", 1));
            Assert.Equal(1, s.CountRole("support"));
            Assert.Equal(1, s.CountRole("network"));
            Assert.True(s.Cash < beforeHire);

            var previewEarly = s.HrPreview("support");
            Assert.False(previewEarly.GetBool("can_promote", true));

            Hr99Case.Eligible(s, "support");
            var previewReady = s.HrPreview("support");
            Assert.True(previewReady.GetBool("can_promote", false));

            var wageBefore = s.DailyWages();
            Assert.True(s.Promote("support"));
            Assert.True(s.DailyWages() > wageBefore);

            var cashBeforeDismiss = s.Cash;
            Assert.True(s.Dismiss("network"));
            Assert.Equal(0, s.CountRole("network"));
            Assert.True(s.Cash < cashBeforeDismiss);
        }
    }
}
