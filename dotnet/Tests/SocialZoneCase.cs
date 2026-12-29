using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class SocialZoneCase
    {
        public static readonly Dictionary<string, object> Profile = new Dictionary<string, object>
        {
            ["name"] = "Deniz",
            ["company"] = "Avlu",
            ["skill"] = 0,
            ["color"] = 1,
        };

        public static readonly Dictionary<string, int[]> Places = new Dictionary<string, int[]>
        {
            ["sofa"] = new[] { 2, 2 },
            ["snack"] = new[] { 6, 2 },
            ["meeting"] = new[] { 8, 4 },
        };

        internal static Dictionary<string, string> Setup(Shift s, bool social)
        {
            CoreHooks.EnsureInitialized();
            s.Founder = new Dictionary<string, object>(Profile);
            s.Cash = 5000;
            Assert.True(s.Recruit("dev", 1));
            var ids = new Dictionary<string, string>();
            ids["desk"] = $"i{s.Studio.GetInt("next", 1)}";
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 0,
                ["pos"] = new List<object> { 2, 5 },
                ["rot"] = 0,
            }));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "assign",
                ["id"] = ids["desk"],
                ["worker"] = "dev",
            }));
            if (social)
            {
                foreach (var kv in Places)
                {
                    ids[kv.Key] = $"i{s.Studio.GetInt("next", 1)}";
                    var op = new Dictionary<string, object>
                    {
                        ["op"] = "put",
                        ["kind"] = kv.Key,
                        ["pos"] = new List<object> { kv.Value[0], kv.Value[1] },
                        ["rot"] = 0,
                    };
                    Assert.True(s.StudioAction(op), $"Failed placing {kv.Key}: {s.StudioReason(op)} cash={s.Cash}");
                }
            }
            s.Offer(1);
            Assert.True(OfficeClock.Start(s.State, "client"));
            return ids;
        }

        [Fact]
        public void SocialFurniture_PlacesCleanlyAndPassesNavigationCertification()
        {
            var s = new Shift();
            var ids = Setup(s, true);
            Assert.Equal(4, ids.Count);
            Assert.Equal("", StudioNavigation.Certified(s.Studio));
        }
    }
}
