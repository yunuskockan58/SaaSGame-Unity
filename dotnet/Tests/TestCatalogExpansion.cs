using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCatalogExpansion
    {
        private static Shift LiveSaas(int cash = 3500, int trust = 85)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "CatalogQA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Product = true,
                Phase = 8,
                Day = 2,
                Time = 8,
                Cash = cash,
                Trust = trust,
                Capacity = 2,
                Load = 2,
                Sales = 410,
                Invoice = 480,
                Backup = 1,
                Queue = 0,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            return s;
        }

        [Fact]
        public void V1BoardImmutable_AndV2RequiresSpecialistTeam()
        {
            var q = ContractBoard.Quote(2, 0);
            Assert.Equal("2:0", q.GetString("id", ""));
            Assert.Equal("api", q.GetString("profile", ""));
            Assert.Equal(90, q.GetInt("bonus", 0));
            Assert.Equal(3, q.GetInt("deadline_day", 0));

            var s = LiveSaas(3000, 90);
            Assert.True(ContractBoard.UnlockedV2(s.State));
            var v2 = ContractBoard.OffersV2(s.State);
            Assert.Equal(2, v2.Count);
            var firstId = ((Dictionary<string, object>)v2[0]).GetString("id", "");
            Assert.False(ContractBoard.Accept(s.State, firstId));
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("network", 0));
            Assert.True(ContractBoard.Accept(s.State, firstId));
            Assert.False(ContractBoard.Accept(s.State, firstId));
        }

        [Fact]
        public void CloudVaultCatalogAndStudioWeights_AreValid()
        {
            var cat = ProductPortfolio.Catalog();
            Assert.Equal(4, cat.Count);
            Assert.True(cat.ContainsKey("cloudvault"));
            Assert.True(cat.GetDict("logpulse").GetList("names").Count >= 8);
            Assert.True(cat.GetDict("payshield").GetList("names").Count >= 8);
            Assert.True(cat.GetDict("cloudvault").GetList("names").Count >= 8);
            var cvWeights = ProductStudio.IdealWeights("cloudvault");
            Assert.True(ProductStudio.ValidWeights(cvWeights));
            Assert.Equal(100, ProductStudio.WeightsSum(cvWeights));
        }
    }
}
