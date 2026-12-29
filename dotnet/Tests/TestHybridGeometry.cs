using System.Collections.Generic;
using SaaSGame.Core.Office;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHybridGeometry
    {
        [Fact]
        public void HybridDeskScheduleAndPersonalAnchorContract()
        {
            var d = new Dictionary<string, object>
            {
                ["items"] = new Dictionary<string, object>
                {
                    ["desk"] = new Dictionary<string, object>
                    {
                        ["kind"] = "desk",
                        ["rot"] = 0,
                        ["pos"] = new List<object> { 4, 4 }
                    }
                },
                ["log"] = new List<object>(),
                ["desk_slots"] = new Dictionary<string, object>
                {
                    ["desk"] = new Dictionary<string, object>
                    {
                        ["0:am"] = "dev",
                        ["0:pm"] = "systems"
                    }
                }
            };

            Assert.True(HybridDesk.Reserved(d, "desk"));
            var pairs = new (double min, string expected)[]
            {
                (540.0, "dev"),
                (719.75, "dev"),
                (720.0, ""),
                (779.75, ""),
                (780.0, "systems"),
                (1079.0, "systems"),
                (1080.0, "")
            };
            foreach (var (min, expected) in pairs)
            {
                Assert.Equal(expected, HybridDesk.ActiveWorker(d, "desk", 1, min));
            }
            Assert.Equal("", HybridDesk.ActiveWorker(d, "desk", 2, 600.0));
            Assert.Equal("", HybridDesk.ActiveWorker(d, "desk", 6, 600.0));
        }

        [Fact]
        public void MountedAcRoomAndPlacementAreValidInLayout()
        {
            var d = StudioLayout.Seed();
            Assert.True(StudioLayout.Apply(d, new Dictionary<string, object>
            {
                ["op"] = "room",
                ["rect"] = new List<object> { 3, 1, 5, 5 }
            }, 5000));
            var putAc = new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "ac",
                ["pos"] = new List<object> { 7, 5 },
                ["rot"] = 0
            };
            Assert.Equal("", StudioLayout.Reason(d, putAc, 5000));
            Assert.True(StudioLayout.Apply(d, putAc, 5000));
            Assert.NotEmpty(StudioLayout.Validate(d));
        }
    }
}
