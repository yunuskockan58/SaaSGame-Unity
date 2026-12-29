using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSocialZones
    {
        [Fact]
        public void SocialZoneRecoveryEffectsDifferFromIdle()
        {
            var initial = CrewNeeds.Seed();
            initial["energy"] = 43.0;
            initial["stress"] = 52.0;
            initial["hunger"] = 63.0;

            var rest = new Dictionary<string, object>(initial);
            var lounge = new Dictionary<string, object>(initial);
            var water = new Dictionary<string, object>(initial);

            CrewNeeds.Advance(rest, 6, "idle", new Dictionary<string, object>(), 0, false, false);
            CrewNeeds.Advance(lounge, 6, "sofa", new Dictionary<string, object>(), 0, false, false);
            CrewNeeds.Advance(water, 6, "snack", new Dictionary<string, object>(), 0, false, false);

            Assert.True(Convert.ToDouble(lounge["energy"]) > Convert.ToDouble(rest["energy"]));
            Assert.True(Convert.ToDouble(lounge["stress"]) < Convert.ToDouble(rest["stress"]));
            Assert.True(Convert.ToDouble(water["hunger"]) < Convert.ToDouble(rest["hunger"]));
            Assert.True(Convert.ToDouble(water["motivation"]) > Convert.ToDouble(rest["motivation"]));
        }

        [Fact]
        public void SocialZonePurchaseStoreInstallAndResaleLifecycle()
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 5000;
            var places = new Dictionary<string, List<object>>
            {
                ["sofa"] = new List<object> { 3, 5 },
                ["snack"] = new List<object> { 1, 5 },
                ["meeting"] = new List<object> { 5, 5 }
            };
            foreach (var kv in places)
            {
                int cash = s.Cash;
                string id = "i" + Convert.ToInt32(s.Studio["next"]);
                var op = new Dictionary<string, object> { ["op"] = "put", ["kind"] = kv.Key, ["pos"] = kv.Value, ["rot"] = 0 };
                int price = s.StudioAmount(op);
                Assert.True(price > 0);
                Assert.True(s.StudioAction(op));
                Assert.Equal(cash - price, s.Cash);

                int bank = s.Cash;
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "store", ["id"] = id }));
                Assert.Equal(bank, s.Cash);
                var sell = new Dictionary<string, object> { ["op"] = "sell", ["id"] = id };
                int credit = -s.StudioAmount(sell);
                Assert.True(credit > 0 && credit < price);
                Assert.True(s.StudioAction(sell));
                Assert.False(s.StudioAction(sell));
                Assert.Equal(bank + credit, s.Cash);
                Assert.NotEmpty(StudioLayout.Validate(s.Studio));
            }
        }
    }
}
