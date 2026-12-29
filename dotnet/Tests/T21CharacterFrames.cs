using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class T21CharacterFrames
    {
        [Fact]
        public void TeamRoster_HiresDeskChairAndFourSpecialistsCleanly()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 12000 };
            var ids = SocialZoneCase.Setup(s, false);
            var desk = s.Studio.GetDict("items").GetDict(ids["desk"]);
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "chair",
                ["tier"] = 0,
                ["desk"] = ids["desk"],
                ["pos"] = new List<object>(desk.GetList("pos")),
                ["rot"] = 0,
            }));
            foreach (var role in new[] { "systems", "systems", "network", "network" })
                Assert.True(s.Recruit(role, 0));
            Assert.Equal(2, s.CountRole("systems"));
            Assert.Equal(2, s.CountRole("network"));
            Assert.Equal(1, s.CountRole("dev"));
        }
    }
}
