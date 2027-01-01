using System;
using System.Collections.Generic;
using System.Numerics;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestStudioLayout
    {
        private static Dictionary<string, object> Item(string k, int x, int y, int r = 0) =>
            new Dictionary<string, object> { ["op"] = "put", ["kind"] = k, ["pos"] = new List<object> { x, y }, ["rot"] = r };

        [Fact]
        public void StudioLayoutRoomDoorsAcDeskPcAndValidation()
        {
            var s = StudioLayout.Seed();
            Assert.Equal("needs_room", StudioLayout.Reason(s, Item("rack", 1, 1), 999));
            Assert.False(StudioLayout.Apply(s, new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 2, 6 } }, 999));
            Assert.Empty((List<object>)s["log"]);

            Assert.True(StudioLayout.Apply(s, new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 4, 3, 3, 3 } }, 999));
            var r = StudioLayout.Rect(s.GetList("room"));
            var door = StudioLayout.Door(r);
            var p = StudioLayout.Ground(new Vector2(door.X + 0.5f, door.Y));
            Assert.True(StudioNavigation.Open(s, p + new Vector3(0, 0, -0.2f), p + new Vector3(0, 0, 0.2f)));
            Assert.False(StudioNavigation.Open(s, p + new Vector3(-0.55f, 0, -0.2f), p + new Vector3(-0.55f, 0, 0.2f)));
            Assert.Equal("doorway", StudioLayout.Reason(s, Item("rack", 5, 3), 999));
            Assert.Equal("needs_wall", StudioLayout.Reason(s, Item("ac", 5, 4), 999));

            Assert.True(StudioLayout.Apply(s, Item("ac", 4, 5), 999));
            Assert.True(StudioLayout.Apply(s, Item("ac", 6, 5), 999));
            Assert.True(StudioLayout.Apply(s, new Dictionary<string, object> { ["op"] = "fault", ["id"] = "i1" }, 0));
            var items = (Dictionary<string, object>)s["items"];
            Assert.True(Convert.ToBoolean(((Dictionary<string, object>)items["i1"])["fault"]));
            Assert.False(items.GetDict("i2").GetBool("fault", false));

            Assert.False(StudioLayout.Apply(s, Item("pc", 8, 4), 999));
            Assert.True(StudioLayout.Apply(s, Item("desk", 8, 4, 1), 999));
            Assert.True(StudioLayout.Apply(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "pc", ["pos"] = new List<object> { 8, 4 }, ["rot"] = 0, ["desk"] = "i3" }, 999));
            Assert.Equal("detach_pc", StudioLayout.Reason(s, new Dictionary<string, object> { ["op"] = "remove", ["id"] = "i3" }, 0));
            Assert.NotEmpty(StudioLayout.Validate(s));
        }

        [Fact]
        public void BundleDeskPcPricingAndExclusiveAssignment()
        {
            var company = new Shift();
            company.Cash = 619;
            var bundle = new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 2, 4 }, ["rot"] = 1, ["tier"] = 2, ["pc_tier"] = 2 };
            Assert.False(company.StudioAction(bundle));
            Assert.Empty(company.Studio);
            company.Cash = 1200;
            Assert.True(company.StudioAction(bundle));
            Assert.Equal(580, company.Cash);
            Assert.Equal(1.68, StudioLayout.Speed(company.Studio, "i1"), 2);

            var assign = new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "systems" };
            Assert.False(company.StudioAction(assign));
            company.Phase = 8;
            company.Role = true;
            Assert.True(company.StudioAction(assign));
            Assert.False(company.StudioAction(new Dictionary<string, object> { ["op"] = "remove", ["id"] = "i2" }));
        }
    }
}
