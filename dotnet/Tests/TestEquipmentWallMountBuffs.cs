using System;
using System.Collections.Generic;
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
            Assert.True(EquipmentRules.HasAdjacentWall(s.Studio, new Vector2Int(4, 4), new Vector2Int(1, 1)));
            Assert.Equal("", StudioLayout.Reason(s.Studio, openAc, s.Cash));
            Assert.True(s.StudioAction(openAc));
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
