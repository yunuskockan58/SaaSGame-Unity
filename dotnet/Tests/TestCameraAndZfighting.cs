using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCameraAndZfighting
    {
        [Fact]
        public void StudioGridAndRooms_HaveValidNonOverlappingFootprints()
        {
            CoreHooks.EnsureInitialized();
            var d = StudioLayout.Seed();
            var bounds = StudioLayout.Bounds();
            Assert.True(bounds.Size.X > 0 && bounds.Size.Y > 0);

            var rects = new List<Rect2i>();
            foreach (var v in d.GetDict("items").Values)
            {
                if (v is Dictionary<string, object> item && item.GetString("kind", "") == "desk")
                {
                    var fp = StudioLayout.Footprint(item);
                    Assert.True(fp.HasArea());
                    foreach (var other in rects) Assert.False(fp.Intersects(other));
                    rects.Add(fp);
                }
            }
            Assert.Equal("", StudioNavigation.Certified(d));
        }
    }
}
