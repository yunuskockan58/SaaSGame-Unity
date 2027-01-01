using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ComplaintsUiQa
    {
        [Fact]
        public void RackExposure_ClearsWhenRoomBuiltAndDistinguishesNoiseAndHeat()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 6000 };
            Assert.True(Saas109Case.Start(s, true, false, true));
            Assert.True(s.Recruit("dev", 1));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev" }));

            var rack = Hr99Case.Put(s, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["tier"] = 0 });
            ModularRacks.StockOldCabinets(s.State);
            OfficeClock.Advance(s.State, 45.0, false);
            var air = WorkstationConditions.Exposure(s.State);
            var affected = air.GetDict("affected");
            Assert.Single(affected);
            Assert.Equal("both", affected.GetDict("dev").GetString("cause", ""));

            // Enclosing the rack in a 4x3 room clears both heat and noise exposure.
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 6, 1, 4, 3 } }));
            Assert.Empty(WorkstationConditions.Exposure(s.State).GetDict("affected"));
            Assert.Equal(22.0, WorkstationConditions.Measure(s.State, "i1").GetDouble("climate", 0.0));
            Assert.Equal("isolated", CloudDatacenter.Location(s.Studio, s.Studio.GetDict("items").GetDict(rack)));

            // Adding AC in an open room clears heat, leaving noise; adding headset clears noise, leaving heat.
            var sNoise = new Shift { Cash = 6000 };
            Assert.True(Saas109Case.Start(sNoise, true, false, true));
            Assert.True(sNoise.Recruit("dev", 1));
            Assert.True(sNoise.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev" }));
            Hr99Case.Put(sNoise, "rack", new[] { 6, 2 }, new Dictionary<string, object> { ["tier"] = 0 });
            ModularRacks.StockOldCabinets(sNoise.State);
            Hr99Case.Put(sNoise, "ac", new[] { 9, 3 }, new Dictionary<string, object> { ["tier"] = 1 });
            OfficeClock.Advance(sNoise.State, 45.0, false);
            Assert.Equal("noise", WorkstationConditions.Exposure(sNoise.State).GetDict("affected").GetDict("dev").GetString("cause", ""));
        }
    }
}
