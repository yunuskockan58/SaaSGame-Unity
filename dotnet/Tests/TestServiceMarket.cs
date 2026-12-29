using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestServiceMarket
    {
        [Fact]
        public void MarketLifecyclePauseGoodwillAndPeriods()
        {
            var g = new Dictionary<string, object>
            {
                ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true,
                ["inc_fee"] = 435, ["rota_fee"] = 215
            };
            var room = HostRoom.Seed(g, new Dictionary<string, object> { ["closed"] = true, ["mode"] = "normal", ["temp"] = 22 });
            room["rack"] = true;
            room["assign"] = new Dictionary<string, object> { ["clinic"] = "rack", [HostRoom.ROTA] = "rack" };
            var lab = new Dictionary<string, object>
            {
                ["mode"] = "ready", ["ready"] = true,
                ["vm"] = new Dictionary<string, object> { ["clinic"] = "fit", [HostRoom.ROTA] = "fit" }
            };
            var team = new Dictionary<string, object> { ["lab"] = lab, ["recovery"] = RecoveryOps.Begin(lab, false) };
            var m = ServiceMarket.Begin(team, room, g);
            Assert.Equal(2, ((Dictionary<string, object>)m["accounts"]).Count);
            Assert.Equal(0, Convert.ToInt32(m["revenue"]));
            Assert.Equal("active_terms", ServiceMarket.Reason(m, "market_close", 1000));

            ServiceMarket.Apply(m, team, room, "market_pause");
            Assert.Equal("sales_paused", ServiceMarket.Reason(m, "market_accept|annex", 1000, team, room));
            ServiceMarket.Apply(m, team, room, "market_pause");
            Assert.Equal("", ServiceMarket.Reason(m, "market_accept|annex", 1000, team, room));

            var happy = ServiceMarket.Lead(m);
            ServiceMarket.Apply(m, team, room, "market_request|" + HostRoom.ROTA);
            int expected = ServiceMarket.Early(m, HostRoom.ROTA);
            Assert.Equal("cash", ServiceMarket.Reason(m, "market_confirm", expected - 1));
            Assert.Equal(expected, ServiceMarket.Apply(m, team, room, "market_confirm"));
            Assert.False(((Dictionary<string, object>)room["assign"]).ContainsKey(HostRoom.ROTA));
            Assert.Equal(-6, Convert.ToInt32(m["goodwill"]));

            var unhappy = ServiceMarket.Lead(m);
            Assert.Equal(happy["id"]?.ToString(), unhappy["id"]?.ToString());
            Assert.Equal(24, Convert.ToInt32(happy["fee"]) - Convert.ToInt32(unhappy["fee"]));
        }
    }
}
