using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestEquipmentWallMountBuffs
    {
        private static Shift MakeEmptyLot()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(StartingScenarios.StartEmptyLot(s.State, new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "TestCo", ["skill"] = 1, ["color"] = 0 }));
            s.Cash += 50000;
            return s;
        }

        [Fact]
        public void WallMount_EnforcesAdjacentWallOnlyForWallMountedItemsInEmptyLot()
        {
            Assert.True(EquipmentRules.RequiresWallMount("ac", 0));
            Assert.False(EquipmentRules.RequiresWallMount("ac", 1));
            Assert.False(EquipmentRules.RequiresWallMount("coffee", 0));
            Assert.False(EquipmentRules.RequiresWallMount("sofa", 0));

            var s = MakeEmptyLot();
            var openAc = new Dictionary<string, object> { ["op"] = "put", ["kind"] = "ac", ["tier"] = 0, ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0, ["desk"] = "", ["freeform"] = 1 };
            Assert.Equal("needs_wall", StudioLayout.Reason(s.Studio, openAc, s.Cash));
            Assert.False(s.StudioAction(openAc));

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = FreeformWalls.EdgeKey("h", 4, 4), ["kind"] = "office", ["type"] = "office_std" }));
            Assert.Equal(new Int2(0, -1), EquipmentRules.WallSide(s.Studio, openAc));
            Assert.Equal("", StudioLayout.Reason(s.Studio, openAc, s.Cash));
            Assert.True(s.StudioAction(openAc));
        }

        [Fact]
        public void WallAc_HangsOnAnySideAndKeepsItsWall()
        {
            var sides = new (string edge, int rot, Int2 wall)[]
            {
                (FreeformWalls.EdgeKey("h", 4, 4), 0, new Int2(0, -1)),
                (FreeformWalls.EdgeKey("v", 4, 4), 1, new Int2(-1, 0)),
                (FreeformWalls.EdgeKey("h", 4, 5), 2, new Int2(0, 1)),
                (FreeformWalls.EdgeKey("v", 5, 4), 3, new Int2(1, 0)),
            };
            Dictionary<string, object> Ac(int rot) => new Dictionary<string, object>
                { ["op"] = "put", ["kind"] = "ac", ["tier"] = 0, ["pos"] = new List<object> { 4, 4 }, ["rot"] = rot, ["desk"] = "", ["freeform"] = 1 };
            foreach (var (edge, rot, wall) in sides)
            {
                var s = MakeEmptyLot();
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = edge, ["kind"] = "office", ["type"] = "office_std" }));
                Assert.Equal(wall, EquipmentRules.WallSide(s.Studio, Ac(rot)));
                Assert.True(s.StudioAction(Ac(rot)));
                Assert.NotEmpty(StudioLayout.Validate(s.Studio));

                // The wall cannot be taken away or opened behind it.
                foreach (var change in new[]
                {
                    new Dictionary<string, object> { ["op"] = "remove_wall", ["edge"] = edge },
                    new Dictionary<string, object> { ["op"] = "remove_walls", ["edges"] = new List<object> { edge } },
                    new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = edge, ["window"] = true },
                    new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = edge, ["door"] = true },
                    new Dictionary<string, object> { ["op"] = "bulldoze", ["walls"] = new List<object> { edge }, ["floors"] = new List<object>(), ["items"] = new List<object>() },
                })
                    Assert.Equal("wall_item", StudioLayout.Reason(s.Studio, change, s.Cash));

                // The floor below stays free, and both can go together.
                Assert.True(StudioLayout.Reason(s.Studio, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "plant", ["tier"] = 0, ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0, ["desk"] = "" }, s.Cash) == "");
                var id = s.Studio.GetDict("items").Keys.First();
                Assert.Equal("", StudioLayout.Reason(s.Studio, new Dictionary<string, object> { ["op"] = "bulldoze", ["walls"] = new List<object> { edge }, ["floors"] = new List<object>(), ["items"] = new List<object> { id } }, s.Cash));
            }

            var w = MakeEmptyLot();
            Assert.True(w.StudioAction(new Dictionary<string, object> { ["op"] = "add_wall", ["edge"] = sides[0].edge, ["kind"] = "office", ["type"] = "office_std" }));
            Assert.True(w.StudioAction(new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = sides[0].edge, ["window"] = true }));
            Assert.Equal("needs_wall", StudioLayout.Reason(w.Studio, Ac(0), w.Cash));
        }

        [Fact]
        public void BuffSummary_CapsWorkSupportStressAndFatigueCorrectly()
        {
            CoreHooks.EnsureInitialized();
            var d = StudioLayout.Seed();
            d["items"] = new Dictionary<string, object>
            {
                ["b1"] = new Dictionary<string, object> { ["kind"] = "project_board", ["pos"] = new List<object> { 0, 0 }, ["rot"] = 0 },
                ["b2"] = new Dictionary<string, object> { ["kind"] = "project_board", ["pos"] = new List<object> { 2, 0 }, ["rot"] = 0 },
                ["b3"] = new Dictionary<string, object> { ["kind"] = "project_board", ["pos"] = new List<object> { 4, 0 }, ["rot"] = 0 },
                ["b4"] = new Dictionary<string, object> { ["kind"] = "project_board", ["pos"] = new List<object> { 6, 0 }, ["rot"] = 0 },
                ["k1"] = new Dictionary<string, object> { ["kind"] = "ops_kiosk", ["pos"] = new List<object> { 0, 2 }, ["rot"] = 0 },
                ["k2"] = new Dictionary<string, object> { ["kind"] = "ops_kiosk", ["pos"] = new List<object> { 2, 2 }, ["rot"] = 0 },
                ["k3"] = new Dictionary<string, object> { ["kind"] = "ops_kiosk", ["pos"] = new List<object> { 4, 2 }, ["rot"] = 0 },
                ["p1"] = new Dictionary<string, object> { ["kind"] = "plant", ["pos"] = new List<object> { 0, 4 }, ["rot"] = 0 },
                ["p2"] = new Dictionary<string, object> { ["kind"] = "plant", ["pos"] = new List<object> { 1, 4 }, ["rot"] = 0 },
                ["p3"] = new Dictionary<string, object> { ["kind"] = "plant", ["pos"] = new List<object> { 2, 4 }, ["rot"] = 0 },
                ["p4"] = new Dictionary<string, object> { ["kind"] = "plant", ["pos"] = new List<object> { 3, 4 }, ["rot"] = 0 },
                ["p5"] = new Dictionary<string, object> { ["kind"] = "plant", ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0 },
                ["l1"] = new Dictionary<string, object> { ["kind"] = "lamp", ["pos"] = new List<object> { 0, 5 }, ["rot"] = 0 },
                ["c1"] = new Dictionary<string, object> { ["kind"] = "coffee", ["pos"] = new List<object> { 1, 5 }, ["rot"] = 0 },
                ["s1"] = new Dictionary<string, object> { ["kind"] = "snack", ["pos"] = new List<object> { 2, 5 }, ["rot"] = 0 },
                ["sf"] = new Dictionary<string, object> { ["kind"] = "sofa", ["pos"] = new List<object> { 3, 5 }, ["rot"] = 0 },
                ["m1"] = new Dictionary<string, object> { ["kind"] = "meeting", ["pos"] = new List<object> { 6, 5 }, ["rot"] = 0 },
            };
            var sum = EquipmentRules.BuffSummary(d);
            Assert.True(Math.Abs(sum.GetDouble("work_speed_mult") - 1.24) < 0.0001);
            Assert.True(Math.Abs(sum.GetDouble("support_speed_mult") - 1.20) < 0.0001);
            Assert.Equal(12, sum.GetInt("stress_relief_pct", 0));
            Assert.Equal(4, sum.GetInt("fatigue_relief_pct", 0));
            Assert.Equal(5, sum.GetInt("comfort_bonus", 0));
            Assert.Equal(2, sum.GetInt("prestige_bonus", 0));
            Assert.Equal(30, sum.GetInt("break_recovery_pct", 0));
            Assert.Equal(20, sum.GetInt("rest_recovery_pct", 0));
        }
    }
}
