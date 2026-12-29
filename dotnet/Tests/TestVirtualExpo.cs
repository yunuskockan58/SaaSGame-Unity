using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestVirtualExpo
    {
        [Fact]
        public void VirtualExpoPreparePickResolveAndMarketIntegration()
        {
            var g = new Dictionary<string, object>
            {
                ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true,
                ["inc_fee"] = 435, ["rota_fee"] = 215
            };
            var room = HostRoom.Seed(g, new Dictionary<string, object> { ["closed"] = true, ["temp"] = 22, ["mode"] = "normal" });
            room["rack"] = true;
            room.GetDict("assign")["clinic"] = "rack";
            room.GetDict("assign")[HostRoom.ROTA] = "rack";
            var lab = new Dictionary<string, object>
            {
                ["mode"] = "ready", ["ready"] = true, ["research"] = 2, ["test"] = 3,
                ["vm"] = new Dictionary<string, object> { ["clinic"] = "fit", [HostRoom.ROTA] = "fit" }
            };
            var t = new Dictionary<string, object> { ["lab"] = lab, ["recovery"] = RecoveryOps.Begin(lab, false) };
            t["market"] = ServiceMarket.Begin(t, room, g);
            var early = VirtualExpo.Begin(t.GetDict("market"));

            Assert.Equal("expo_demo_needed", VirtualExpo.Reason(early, t, "expo_demo", 1000));
            Assert.Equal("cash", VirtualExpo.Reason(early, t, "expo_try", 84));
            Assert.True(VirtualExpo.Prepare(early, t));
            Assert.True(VirtualExpo.Prepare(early, t));
            Assert.False(VirtualExpo.Prepare(early, t));
            Assert.Equal(2, early.GetList("evidence").Count);

            Assert.Equal("", VirtualExpo.Reason(early, t, "expo_demo", 175));
            Assert.Equal(175, VirtualExpo.Pick(early, "expo_demo"));
            Assert.Equal("expo_chosen", VirtualExpo.Reason(early, t, "expo_try", 1000));

            VirtualExpo.Resolve(early, t);
            Assert.False(early.GetBool("settled", true));
            t.GetDict("market")["period"] = 4;
            t.GetDict("market")["hour"] = 12;
            VirtualExpo.Resolve(early, t);
            Assert.Equal("verified", early.GetString("result"));
        }
    }
}
