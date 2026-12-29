using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class FeedbackSceneCase
    {
        public static string Equipment(Shift s, Dictionary<string, object> op)
        {
            var next = $"i{s.Studio.GetInt("next", 1)}";
            Assert.True(s.StudioAction(op), $"studio_action failed: {s.StudioReason(op)}");
            return next;
        }

        public static (Shift Sim, string ProjectDesk, string SupportDesk) SetupTeam()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Cash = 5000;
            s.Founder = new Dictionary<string, object>
            {
                ["name"] = "Ada",
                ["company"] = "Işık Sistemleri",
                ["skill"] = 0,
                ["color"] = 2,
            };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            s.Offer(1);
            for (var h = 0; h < 4; h++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(false);
            s.OpenTeamDay();
            s.Office = new Dictionary<string, object>();
            OfficeClock.Ensure(s.State);

            Assert.Equal(8, s.Phase);
            Assert.Equal(2, s.Day);
            Assert.True(s.Recruit("systems", 1));
            Assert.True(s.Recruit("dev", 1));

            var a = Equipment(s, new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 1,
                ["parts"] = new Dictionary<string, object> { ["monitor"] = 1, ["chair"] = 0 },
                ["pos"] = new List<object> { 2, 4 },
                ["rot"] = 0,
            });
            var b = Equipment(s, new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 1,
                ["parts"] = new Dictionary<string, object> { ["monitor"] = 1, ["chair"] = 0 },
                ["pos"] = new List<object> { 6, 4 },
                ["rot"] = 0,
            });
            Equipment(s, new Dictionary<string, object> { ["op"] = "assign", ["id"] = a, ["worker"] = "dev" });
            return (s, a, b);
        }

        [Fact]
        public void SetupTeam_CreatesTwoWorkersAndAssignsProjectDesk()
        {
            var (s, projectDesk, supportDesk) = SetupTeam();
            Assert.Equal("dev", s.Studio.GetDict("items").GetDict(projectDesk).GetString("worker", ""));
            Assert.Equal("", s.Studio.GetDict("items").GetDict(supportDesk).GetString("worker", ""));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = supportDesk, ["worker"] = "systems" }));
            Assert.Equal("systems", s.Studio.GetDict("items").GetDict(supportDesk).GetString("worker", ""));
        }
    }
}
