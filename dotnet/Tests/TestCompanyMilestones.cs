using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCompanyMilestones
    {
        private static readonly string[] Ids = { "boutique", "startup", "growth", "enterprise", "resilient" };

        [Fact]
        public void Catalog_ValidatesSchemaAndRejectsMissingOrDuplicateKeys()
        {
            CoreHooks.EnsureInitialized();
            var raw = JsonHelper.ParseDict(File.ReadAllText("Data/milestones_catalog.json"));
            Assert.True(CompanyMilestones.ValidCatalog(raw));
            var levels = raw.GetList("levels");
            Assert.Equal(5, levels.Count);
            for (var i = 0; i < 5; i++)
            {
                var row = (Dictionary<string, object>)levels[i];
                Assert.Equal(Ids[i], row.GetString("id", ""));
                Assert.Equal(i + 1, row.GetInt("tier", 0));
                Assert.NotEqual(row.GetString("title_tr", ""), row.GetString("title_en", ""));
            }

            var bad = raw.Duplicate(true);
            ((Dictionary<string, object>)bad.GetList("levels")[1]).Remove("route");
            Assert.False(CompanyMilestones.ValidCatalog(bad));

            var dup = raw.Duplicate(true);
            ((Dictionary<string, object>)dup.GetList("levels")[2])["id"] = Ids[0];
            Assert.False(CompanyMilestones.ValidCatalog(dup));

            var wrongRoute = raw.Duplicate(true);
            ((Dictionary<string, object>)wrongRoute.GetList("levels")[1])["route"] = "unknown-room";
            Assert.False(CompanyMilestones.ValidCatalog(wrongRoute));
        }

        [Fact]
        public void Progress_AwardsBoutiqueAndStartupWithoutMutatingCash()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Cash = 5000,
                Studio = StudioLayout.Seed(),
                Founder = new Dictionary<string, object>(Hr99Case.Profile),
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 40 };
            OfficeClock.Ensure(s.State);

            var first = OnboardingCase.Station(s);
            s.Offer(0);
            Assert.True(OfficeClock.Start(s.State, "client"));
            Assert.True(OnboardingCase.Until(s, 2, first));
            Assert.True(OfficeClock.Start(s.State, "product"));
            Assert.True(OnboardingCase.Until(s, 5, first));
            var second = OnboardingCase.Station(s, true);
            Assert.True(s.Recruit("systems"));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["worker"] = "systems", ["id"] = second }));

            var cashBefore = s.Cash;
            CompanyMilestones.Advance(s.State);
            Assert.Equal(1, CompanyMilestones.Snapshot(s.State, "en").GetInt("tier", 0));
            Assert.Equal(cashBefore, s.Cash);

            s.Activate();
            CompanyMilestones.Advance(s.State);
            Assert.Equal(2, CompanyMilestones.Snapshot(s.State, "en").GetInt("tier", 0));
            Assert.Equal(5, CompanyMilestones.Snapshot(s.State, "en").GetList("levels").Count);
        }
    }
}
