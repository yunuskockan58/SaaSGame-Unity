using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestNaturalWalking
    {
        private static void AssertAllSegmentsOpen(Dictionary<string, object> d, Vector3 start, List<Vector3> pts, bool annex = false)
        {
            var last = start;
            foreach (var pt in pts)
            {
                Assert.True(StudioNavigation.Open(d, last, pt, annex), $"Blocked segment: {last} -> {pt}");
                last = pt;
            }
        }

        [Fact]
        public void DiagonalShortcutObstacleBevelAndRoomRouteAreOpen()
        {
            var s = new Shift();
            s.Cash = 5000;
            s.EnsureLayoutScope();
            var d = s.Studio;

            var start = new Vector3(-1.5f, 0f, 1.8f);
            var target = new Vector3(2.2f, 0f, -1.2f);
            var smooth = StudioNavigation.Route(d, start, target);
            Assert.NotEmpty(smooth);
            Assert.True(smooth.Count <= 3);
            Assert.True(Vector3.Distance(smooth[smooth.Count - 1], target) < 0.01f);
            AssertAllSegmentsOpen(d, start, smooth);

            Assert.True(StudioLayout.Apply(d, new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0
            }, 999));
            var items = (Dictionary<string, object>)d["items"];
            var obsFp = StudioLayout.Footprint((Dictionary<string, object>)items["i1"]);
            var obsMid = StudioLayout.Ground(new Vector2(obsFp.Position.X + obsFp.Size.X * 0.5f, obsFp.Position.Y + obsFp.Size.Y * 0.5f));
            var obsStart = new Vector3(obsMid.X, 0f, obsMid.Z + 1.15f);
            var obsTarget = new Vector3(obsMid.X, 0f, obsMid.Z - 1.15f);
            var obsSmooth = StudioNavigation.Route(d, obsStart, obsTarget);
            Assert.True(obsSmooth.Count >= 4);
            AssertAllSegmentsOpen(d, obsStart, obsSmooth);

            var obsSmooth2 = StudioNavigation.Route(d, obsStart, obsTarget);
            Assert.Equal(obsSmooth.Count, obsSmooth2.Count);

            var sRoom = new Shift();
            sRoom.Cash = 5000;
            sRoom.EnsureLayoutScope();
            Assert.True(StudioLayout.Apply(sRoom.Studio, new Dictionary<string, object>
            {
                ["op"] = "room", ["rect"] = new List<object> { 4, 3, 3, 3 }
            }, 999));
            var roomTarget = StudioLayout.Ground(new Vector2(5.5f, 4.5f));
            var roomRoute = StudioNavigation.Route(sRoom.Studio, new Vector3(0f, 0f, 2.64f), roomTarget);
            Assert.NotEmpty(roomRoute);
            AssertAllSegmentsOpen(sRoom.Studio, new Vector3(0f, 0f, 2.64f), roomRoute);
        }

        [Fact]
        public void SelfRouteLookAheadAndNearestWalkable()
        {
            var s = new Shift();
            s.Cash = 5000;
            s.EnsureLayoutScope();
            var d = s.Studio;

            var pt = new Vector3(1.5f, 0f, 4.59f);
            var selfRoute = StudioNavigation.InteractionPath(d, pt, pt);
            Assert.NotEmpty(selfRoute);
            AssertAllSegmentsOpen(d, pt, selfRoute);

            var lp = StudioNavigation.LookAheadPoint(Vector3.Zero, new List<object> { new Vector3(0f, 0f, 0.4f), new Vector3(1.0f, 0f, 0.4f) }, 0.65f);
            Assert.Equal(0.4f, lp.Z, 2);
            Assert.Equal(0.25f, lp.X, 2);

            var snapped = StudioNavigation.NearestWalkable(d, new Vector3(0f, 0f, 2.64f), new Vector3(-3.35f, 0f, 1.0f), false, 1.25f);
            Assert.True(float.IsFinite(snapped.X) && float.IsFinite(snapped.Y) && float.IsFinite(snapped.Z));
            Assert.True(StudioNavigation.Open(d, snapped, snapped, false));

            var farOut = StudioNavigation.NearestWalkable(d, new Vector3(0f, 0f, 2.64f), new Vector3(15.0f, 0f, 15.0f), false, 1.25f);
            Assert.False(float.IsFinite(farOut.X) && float.IsFinite(farOut.Y) && float.IsFinite(farOut.Z));
        }
    }
}
