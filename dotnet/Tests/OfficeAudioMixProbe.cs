using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class OfficeAudioMixProbe
    {
        [Fact]
        public void HeadlessCore_HasNoAudioEngineDepsAndTracksFaultEdge()
        {
            CoreHooks.EnsureInitialized();
            var refs = typeof(Shift).Assembly.GetReferencedAssemblies();
            Assert.DoesNotContain(refs, r => r.Name != null && (r.Name.StartsWith("UnityEngine") || r.Name.StartsWith("Godot")));

            var s = new Shift { Cash = 3000 };
            s.Hosts = HostRoom.Seed(
                new Dictionary<string, object> { ["inc"] = true, ["inc_id"] = "clinic", ["rota"] = true },
                new Dictionary<string, object> { ["closed"] = true, ["mode"] = "normal", ["temp"] = 22 });
            OfficeClock.Ensure(s.State);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 3, 3 } }));
            var rackId = Hr99Case.Put(s, "rack", new[] { 1, 2 });
            var acId = Hr99Case.Put(s, "ac", new[] { 1, 3 });
            Assert.True(s.PlantMount("annex", rackId));
            Assert.Equal("good", EquipmentMaintenance.Status(s.State, acId));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = acId }));
            Assert.True(s.Studio.GetDict("items").GetDict(acId).GetBool("fault", false));
        }
    }
}
