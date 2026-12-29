using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOnboardingFlow
    {
        [Fact]
        public void OnboardingStepProgressionAndDebtCarry()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_onboard_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "g101-");
                var s = new Shift();
                s.EnsureLayoutScope();
                OfficeClock.Ensure(s.State);

                Assert.Equal("client", FounderGuide.Snapshot(s.State)["id"]?.ToString());
                string bare = Hr99Case.Put(s, "desk", new[] { 6, 5 });
                var e = (Dictionary<string, object>)((Dictionary<string, object>)s.Studio["items"])[bare];
                var pos = (List<object>)e["pos"];
                Hr99Case.Put(s, "pc", new[] { Convert.ToInt32(pos[0]), Convert.ToInt32(pos[1]) },
                    new Dictionary<string, object> { ["desk"] = bare, ["tier"] = 0, ["rot"] = e["rot"] });
                Assert.Equal("client", FounderGuide.Snapshot(s.State)["id"]?.ToString());

                int paid = s.Cash;
                s.Offer(0);
                Assert.Equal("delivery", FounderGuide.Snapshot(s.State)["id"]?.ToString());
                Assert.Equal(paid, s.Cash);
                Assert.True(OfficeClock.Start(s.State, "client"));
                Assert.True(OnboardingCase.Until(s, 2, bare));
                Assert.Equal("direction", FounderGuide.Snapshot(s.State)["id"]?.ToString());
                Assert.Equal(paid + 480, s.Cash);

                // Roundtrip save
                Assert.True(ChapterSave.SaveFrom(s.State, prefix + "dir"));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix + "dir"));
                Assert.Equal(s.Cash, loaded.Cash);
                Assert.Equal("direction", FounderGuide.Snapshot(loaded.State)["id"]?.ToString());

                // Product branch
                Assert.True(OfficeClock.Start(s.State, "product"));
                Assert.True(OnboardingCase.Until(s, 5, bare));
                Assert.Equal("staff", FounderGuide.Snapshot(s.State)["id"]?.ToString());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
