using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestPlant
    {
        private static (Shift s, double temp, int service, double fixedTemp) Scenario(int width, int acs)
        {
            var s = new Shift();
            s.Cash = 8000;
            s.Hosts = HostRoom.Seed(
                new Dictionary<string, object> { ["inc"] = true, ["inc_id"] = "clinic", ["rota"] = true },
                new Dictionary<string, object> { ["closed"] = true, ["mode"] = "normal", ["temp"] = 22 });
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, width, width } }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 1, 2 }, ["rot"] = 0 }));
            for (int i = 0; i < acs; i++)
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "ac", ["pos"] = new List<object> { 1 + i, width }, ["rot"] = 0 }));
            Assert.True(s.PlantMount("annex", "i1"));
            int before = s.Cash;
            for (int i = 0; i < 12; i++) Assert.True(s.HostAction("hour"));
            Assert.Equal(before, s.Cash);
            var plant = (Dictionary<string, object>)s.Hosts["plant"];
            var svc = (Dictionary<string, object>)s.Hosts["service"];
            return (s, Convert.ToDouble(plant["temp"]), Convert.ToInt32(svc["clinic"]), Convert.ToDouble(s.Hosts["temp"]));
        }

        [Fact]
        public void RoomSizeAndAcCountChangeRealTemperatureAndService()
        {
            var small = Scenario(3, 0);
            var large = Scenario(5, 0);
            var single = Scenario(3, 1);
            var dual = Scenario(3, 2);

            Assert.True(small.temp > large.temp);
            Assert.True(small.temp > single.temp);
            Assert.True(single.temp > dual.temp);
            Assert.True(small.service < dual.service);
            Assert.Equal(1200, dual.service);
            Assert.True(small.fixedTemp < small.temp);

            var s = dual.s;
            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "move", ["id"] = "i2", ["pos"] = new List<object> { 0, 0 }, ["rot"] = 0 }));
            Assert.False(s.StudioAction(new Dictionary<string, object> { ["op"] = "remove", ["id"] = "i1" }));
            Assert.False(s.PlantMount("annex", "i9"));
            Assert.False(s.PlantMount("rack", "i1"));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = "i2" }));
            Assert.Equal(1, Convert.ToInt32(((Dictionary<string, object>)s.Hosts["plant"])["active_ac"]));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = "i3" }));
            Assert.Equal(0, Convert.ToInt32(((Dictionary<string, object>)s.Hosts["plant"])["active_ac"]));

            var g = new Dictionary<string, object> { ["inc"] = true, ["inc_id"] = "clinic", ["rota"] = true };
            var m = new Dictionary<string, object> { ["closed"] = true, ["mode"] = "normal", ["temp"] = 22 };
            Assert.True(HostRoom.Valid(s.Hosts, g, m, 8000, 8000));
            Assert.True(PhysicalPlant.ValidHistory(s.Hosts, s.Studio));
        }
    }
}
