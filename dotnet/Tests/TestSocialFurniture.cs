using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestSocialFurniture
    {
        [Theory]
        [InlineData("sofa", 125, 3, 1)]
        [InlineData("snack", 68, 1, 1)]
        [InlineData("meeting", 195, 3, 2)]
        public void SocialFurniturePricingFootprintAndRotations(string kind, int price, int spanX, int spanY)
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 5000;
            string id = "i" + Convert.ToInt32(s.Studio["next"]);
            var op = new Dictionary<string, object> { ["op"] = "put", ["kind"] = kind, ["pos"] = new List<object> { 5, 4 }, ["rot"] = 0 };
            Assert.Equal(price, s.StudioAmount(op));
            Assert.True(s.StudioAction(op));

            for (int rot = 0; rot < 4; rot++)
            {
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "move", ["id"] = id, ["pos"] = new List<object> { 5, 4 }, ["rot"] = rot }));
                var items = (Dictionary<string, object>)s.Studio["items"];
                var fp = StudioLayout.Footprint((Dictionary<string, object>)items[id]);
                var exp = rot % 2 == 1 ? new Vector2Int(spanY, spanX) : new Vector2Int(spanX, spanY);
                Assert.Equal(exp, fp.Size);
            }
        }
    }
}
