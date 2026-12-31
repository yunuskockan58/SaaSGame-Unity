using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestAreaLamps
    {
        private static Shift Studio()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "LampQA", ["skill"] = 0, ["color"] = 1 },
                Cash = 5000,
                Studio = StudioLayout.Seed(),
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            return s;
        }

        private static Dictionary<string, object> Put(string kind, int x, int y, int rot = 0) => new Dictionary<string, object>
        {
            ["op"] = "put", ["kind"] = kind, ["pos"] = new List<object> { x, y }, ["rot"] = rot, ["tier"] = 0,
        };

        private static string Place(Shift s, Dictionary<string, object> a)
        {
            var id = "i" + s.Studio.GetInt("next", 1);
            Assert.Equal("", s.StudioReason(a));
            Assert.True(s.StudioAction(a));
            return id;
        }

        private static string Desk(Shift s, int x, int y)
        {
            var a = Put("desk", x, y);
            a["pc_tier"] = 0;
            return Place(s, a);
        }

        private static double Light(Shift s, string desk, double minute) =>
            WorkstationConditions.Measure(s.State, desk, minute).GetDouble("plant_lighting");

        [Fact]
        public void FloorLamp_HelpsEveryDeskAroundItInTheEveningOnly()
        {
            var s = Studio();
            var near = Desk(s, 2, 4);
            var next = Desk(s, 6, 4);
            var noon = Light(s, near, 630);
            var darkNear = Light(s, near, 1040);
            var darkNext = Light(s, next, 1040);
            Place(s, Put("floor_lamp", 4, 3));

            Assert.Equal(noon, Light(s, near, 630), 6);
            Assert.True(Light(s, near, 1040) > darkNear);
            Assert.True(Light(s, next, 1040) > darkNext);
            Assert.True(Light(s, near, 1040) <= noon);
        }

        [Fact]
        public void WallLamp_NeedsWallAndLeavesFloorFree()
        {
            var s = Studio();
            s.Studio["empty_lot"] = true;
            s.Studio["walls"] = new Dictionary<string, object>
            {
                [FreeformWalls.EdgeBetween(new Int2(5, 5), new Int2(5, 4))] = new Dictionary<string, object> { ["kind"] = "office" },
            };
            Assert.Equal("needs_wall", StudioLayout.Reason(s.Studio, Put("wall_lamp", 8, 8), 5000));
            var lamp = Put("wall_lamp", 5, 5, 2);
            Assert.Equal(new Int2(0, -1), EquipmentRules.WallSide(s.Studio, lamp));

            s.Studio["items"] = new Dictionary<string, object> { ["i1"] = lamp };
            Assert.Equal("", StudioLayout.Reason(s.Studio, Put("plant", 5, 5), 5000));
            Assert.Equal("occupied", StudioLayout.Reason(s.Studio, Put("wall_lamp", 5, 5), 5000));
        }

        [Fact]
        public void OldSaveWithDeskLampAndHeadset_LoadsAndGetsRefund()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"saas_lamp_{Guid.NewGuid():N}");
            try
            {
                var s = Studio();
                var desk = Desk(s, 2, 4);
                foreach (var kind in RetiredEquipment.Kinds)
                {
                    var part = Put(kind, 2, 4);
                    part["desk"] = desk;
                    Place(s, part);
                }
                Place(s, Put("floor_lamp", 6, 3));
                var path = SaveSlots.BaseFor(0, dir);
                Assert.True(ChapterSave.SaveFrom(s.State, path));

                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, path));
                var cash = loaded.Cash;
                Assert.Equal(2, RetiredEquipment.Clear(loaded));
                Assert.True(loaded.Cash > cash);
                Assert.Empty(StudioLayout.Parts(loaded.Studio, desk));
                Assert.True(ChapterSave.SaveFrom(loaded.State, path));
                Assert.True(ChapterSave.LoadInto(new Shift().State, path));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
