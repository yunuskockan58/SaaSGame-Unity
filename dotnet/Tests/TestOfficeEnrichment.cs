using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOfficeEnrichment
    {
        /// <summary>Empty lot with a closed 10 x 8 room, a wooden door at the bottom and one desk.</summary>
        private static Shift Room(out string desk)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "DecorQA", ["skill"] = 0, ["color"] = 1 },
                Cash = 20000,
                Studio = StudioLayout.Seed(),
            };
            s.Studio["empty_lot"] = true;
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            s.Studio["items"] = new Dictionary<string, object>();
            var walls = new Dictionary<string, object>();
            for (var x = 2; x < 12; x++) foreach (var y in new[] { 1, 9 }) walls[$"h:{x},{y}"] = new Dictionary<string, object> { ["kind"] = "office", ["type"] = "office_std" };
            for (var y = 1; y < 9; y++) foreach (var x in new[] { 2, 12 }) walls[$"v:{x},{y}"] = new Dictionary<string, object> { ["kind"] = "office", ["type"] = "office_std" };
            ((Dictionary<string, object>)walls["h:6,9"])["door"] = true;
            s.Studio["walls"] = walls;
            var a = Put("desk", 5, 4);
            a["pc_tier"] = 0;
            desk = Place(s, a);
            return s;
        }

        private static Dictionary<string, object> Put(string kind, int x, int y, int rot = 0, int tier = 0) => new Dictionary<string, object>
        {
            ["op"] = "put", ["kind"] = kind, ["pos"] = new List<object> { x, y }, ["rot"] = rot, ["tier"] = tier, ["freeform"] = true,
        };

        private static string Place(Shift s, Dictionary<string, object> a)
        {
            var id = "i" + s.Studio.GetInt("next", 1);
            Assert.Equal("", s.StudioReason(a));
            Assert.True(s.StudioAction(a));
            return id;
        }

        private static double Comfort(Shift s, string desk, double minute = 630) =>
            WorkstationConditions.Measure(s.State, desk, minute).GetDouble("plant_lighting");

        [Fact]
        public void Decoration_AddsComfortNearby_UpToALimit()
        {
            var s = Room(out var desk);
            var bare = Comfort(s, desk);
            Place(s, Put("painting", 5, 1, 0, 2));
            var one = Comfort(s, desk);
            Assert.True(one > bare);
            Place(s, Put("rug", 4, 4, 0, 1));
            Place(s, Put("bookshelf", 7, 1));
            Assert.True(Comfort(s, desk) > one);
            Assert.True(Comfort(s, desk) <= bare + WorkstationConditions.DecorBonus + 1e-9);
        }

        [Fact]
        public void Rug_LiesUnderFurniture_AndDoesNotBlockTheWay()
        {
            var s = Room(out var desk);
            var rug = Place(s, Put("rug", 4, 4));
            Assert.False(StudioLayout.Solid(s.Studio.GetDict("items").GetDict(rug)));
            Assert.Equal("occupied", s.StudioReason(Put("rug", 5, 5)));
            Assert.Equal("", s.StudioReason(Put("plant", 7, 6)));
            Assert.Equal("occupied", s.StudioReason(Put("plant", 5, 4)));
        }

        [Fact]
        public void Painting_NeedsAFreeWall()
        {
            var s = Room(out _);
            Assert.Equal("needs_wall", s.StudioReason(Put("painting", 7, 5, 0, 1)));
            Place(s, Put("painting", 4, 1));
            Assert.Equal("occupied", s.StudioReason(Put("wall_lamp", 4, 1)));
            Assert.Equal("", s.StudioReason(Put("sofa", 3, 1)));
        }

        [Fact]
        public void WideWindow_OpensEveryPieceForOnePriceEach_AndBringsDaylight()
        {
            var s = Room(out var desk);
            var bare = Comfort(s, desk);
            var evening = Comfort(s, desk, 1040);
            var open = new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = "h:5,1", ["edges"] = new List<object> { "h:4,1", "h:5,1", "h:6,1" }, ["window"] = true };
            var cash = s.Cash;
            Assert.Equal("", s.StudioReason(open));
            Assert.True(s.StudioAction(open));
            Assert.Equal(cash - 3 * FreeformWalls.WindowCost, s.Cash);
            Assert.All(new[] { "h:4,1", "h:5,1", "h:6,1" }, e => Assert.True(s.Studio.GetDict("walls").GetDict(e).GetBool("window")));
            Assert.Equal("same", s.StudioReason(open));
            Assert.Equal(bare + 3 * WorkstationConditions.WindowBonus, Comfort(s, desk), 6);
            Assert.Equal(evening, Comfort(s, desk, 1040), 6);

            var door = new Dictionary<string, object> { ["op"] = "set_wall_window", ["edges"] = new List<object> { "h:5,9", "h:6,9" }, ["window"] = true };
            Assert.Equal("occupied", s.StudioReason(door));
            open["window"] = false;
            Assert.True(s.StudioAction(open));
            Assert.Equal(bare, Comfort(s, desk), 6);
        }

        [Fact]
        public void KitchenAndToilet_CanBeReached_AndHelpMoreThanWaiting()
        {
            var s = Room(out _);
            var items = s.Studio.GetDict("items");
            var start = StudioLayout.Ground(new System.Numerics.Vector2(6.5f, 7.5f));
            foreach (var id in new[] { Place(s, Put("kitchen", 2, 1)), Place(s, Put("toilet", 9, 1)) })
                Assert.True(StudioNavigation.SocialSpot(s.Studio, start, s.Studio.GetDict("items").GetDict(id)).IsFinite());

            Dictionary<string, object> After(string activity)
            {
                var n = CrewNeeds.Seed();
                n["hunger"] = 60.0;
                n["stress"] = 50.0;
                CrewNeeds.Advance(n, 4.0, activity, new Dictionary<string, object>(WorkstationConditions.NEUTRAL), 0, false, true);
                return n;
            }
            Assert.True(After("meal").GetDouble("hunger") < After("snack").GetDouble("hunger"));
            Assert.True(After("toilet").GetDouble("stress") < After("idle").GetDouble("stress"));
        }
    }
}
