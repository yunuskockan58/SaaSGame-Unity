using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class FeedbackOfficeUiQa
    {
        [Fact]
        public void RackCoolingFault_TransitionsFromNormalToWarningToFault()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            s.Founder = new Dictionary<string, object>
            {
                ["name"] = "Ada", ["company"] = "Işık Sistemleri", ["skill"] = 0, ["color"] = 2,
            };
            s.Hosts = HostRoom.Seed(
                new Dictionary<string, object> { ["inc"] = true, ["inc_id"] = "clinic", ["rota"] = true },
                new Dictionary<string, object> { ["closed"] = true, ["mode"] = "normal", ["temp"] = 22 });
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }), $"room failed: {s.StudioReason(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } })}");
            var rack = Hr99Case.Put(s, "rack", new[] { 1, 2 });
            var ac = Hr99Case.Put(s, "ac", new[] { 1, 3 });
            Assert.True(PhysicalPlant.Mounted(s.Studio, rack), $"not mounted: {JsonHelper.Stringify(s.Studio.GetList("room"))}");
            var snapAct = PhysicalPlant.Snapshot(s.Studio, rack, PhysicalPlant.Bound(s.Hosts, "rack"));
            Assert.True(s.PlantMount("annex", rack), $"PlantMount failed: act={snapAct} reason={s.PlantHostActionReason(snapAct)}");

            // Turn off AC and step hours so temperature rises into warning band.
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = ac }));
            var reachedWarning = false;
            for (var h = 0; h < 30; h++)
            {
                Assert.True(s.HostAction("hour"));
                if (s.Hosts.GetDict("plant").GetInt("hot", 0) > 0 || s.Hosts.GetDict("plant").GetDouble("temp", 22.0) >= 24.0)
                {
                    reachedWarning = true;
                    break;
                }
            }
            Assert.True(reachedWarning);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = ac }), $"power failed: {s.StudioReason(new Dictionary<string, object> { ["op"] = "power", ["id"] = ac })}");
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = ac }), $"fault failed: {s.StudioReason(new Dictionary<string, object> { ["op"] = "fault", ["id"] = ac })}");
            Assert.True(s.Studio.GetDict("items").GetDict(ac).GetBool("fault", false));
        }
    }
}
