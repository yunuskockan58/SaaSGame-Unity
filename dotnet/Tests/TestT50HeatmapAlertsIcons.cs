using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestT50HeatmapAlertsIcons
    {
        [Fact]
        public void FaultedRackUpdatesLiveHardwareAndAlertMode()
        {
            var s = new Shift();
            Assert.True(Saas109Case.Start(s, true, true, true));
            s.Cash = Math.Max(s.Cash, 10000);
            string rackId = "";
            foreach (var pos in new[] { new[] { 1, 2 }, new[] { 2, 2 }, new[] { 3, 2 }, new[] { 1, 4 }, new[] { 2, 4 } })
            {
                if (s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { pos[0], pos[1] }, ["rot"] = 0, ["tier"] = 0 }))
                {
                    foreach (var kv in s.Studio.GetDict("items"))
                        if (((Dictionary<string, object>)kv.Value).GetString("kind") == "rack") rackId = kv.Key;
                    break;
                }
            }
            Assert.NotEmpty(rackId);
            var items = s.Studio.GetDict("items");
            items.GetDict(rackId)["fault"] = true;
            var faulted = LiveHardware.RackReading(s.State, s.Studio, rackId);
            Assert.Equal("fault", faulted.GetString("mode"));

            items.GetDict(rackId)["fault"] = false;
            var healthy = LiveHardware.RackReading(s.State, s.Studio, rackId);
            Assert.NotEqual("fault", healthy.GetString("mode"));
        }
    }
}
