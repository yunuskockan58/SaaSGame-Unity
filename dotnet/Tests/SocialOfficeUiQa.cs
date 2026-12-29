using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class SocialOfficeUiQa
    {
        [Fact]
        public void SocialZones_SupportFourRotationsAndMoveWithoutExtraCharge()
        {
            CoreHooks.EnsureInitialized();
            foreach (var kind in new[] { "sofa", "snack", "meeting" })
            {
                var s = new Shift { Cash = 5000 };
                s.Founder = new Dictionary<string, object>(SocialZoneCase.Profile);
                var id = $"i{s.Studio.GetInt("next", 1)}";
                Assert.True(s.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = kind,
                    ["pos"] = new List<object> { 5, 4 },
                    ["rot"] = 0,
                }));
                var bank = s.Cash;
                for (var rot = 0; rot < 4; rot++)
                {
                    var item = s.Studio.GetDict("items").GetDict(id);
                    Assert.Equal(rot, item.GetInt("rot", -1));
                    var move = new Dictionary<string, object>
                    {
                        ["op"] = "move",
                        ["id"] = id,
                        ["pos"] = new List<object> { 5, 4 },
                        ["rot"] = (rot + 1) % 4,
                    };
                    Assert.Equal("", s.StudioReason(move));
                    Assert.True(s.StudioAction(move));
                    Assert.Equal(bank, s.Cash);
                }
                Assert.Equal(0, s.Studio.GetDict("items").GetDict(id).GetInt("rot", -1));
            }
        }
    }
}
