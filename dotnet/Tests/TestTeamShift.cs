using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestTeamShift
    {
        [Fact]
        public void TeamShiftRolesRunbookHandoffAndReplay()
        {
            var goal = new Dictionary<string, object> { ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true };
            var m = new Dictionary<string, object> { ["closed"] = true, ["temp"] = 22, ["mode"] = "normal" };
            var room = HostRoom.Seed(goal, m);
            Assert.Empty(TeamShift.Begin(room, true, true));

            Assert.True(HostRoom.Apply(room, "rack", 5000));
            Assert.True(HostRoom.Apply(room, HostRoom.ROTA + "|rack", 4050));
            Assert.True(HostRoom.Apply(room, "isolate", 4050));

            var s = TeamShift.Begin(room, true, true);
            Assert.Equal("cash", TeamShift.Reason(s, room, "hire|network", 359));
            Assert.Equal(1, TeamShift.Contribution(s, "developer", "monitor"));
            Assert.Equal(0, TeamShift.Contribution(s, "developer", "restore"));
            Assert.Equal("expert", TeamShift.Reason(s, room, "assign|developer|validate", 5000));

            Assert.True(TeamShift.Apply(s, room, "hire|network", 4050));
            Assert.True(TeamShift.Apply(s, room, "assign|systems|document", 3690));
            Assert.Equal("busy", TeamShift.Reason(s, room, "assign|systems|restore", 3690));
            Assert.Equal("busy", TeamShift.Reason(s, room, "room|on", 3690));
            Assert.Equal("expert", TeamShift.Reason(s, room, "assign|network|restore", 3690));

            Assert.True(TeamShift.Apply(s, room, "tick", 3690));
            Assert.True(s.GetBool("procedure", false));
            Assert.Equal("rack", room.GetString("fault"));
            Assert.Equal(395, s.GetInt("spent", 0));

            Assert.True(TeamShift.Apply(s, room, "assign|network|restore", 3655));
            Assert.True(TeamShift.Apply(s, room, "tick", 3655));
            Assert.Equal("", room.GetString("fault"));
            Assert.Equal(440, s.GetInt("spent", 0));
            Assert.Equal(5, s.GetDict("last").GetInt("network", 0));
            Assert.True(TeamShift.Valid(s, room, goal, m, true, true, 5000, 3610));
            Assert.False(TeamShift.Valid(s, room, goal, m, true, true, 5000, 5000));
        }
    }
}
