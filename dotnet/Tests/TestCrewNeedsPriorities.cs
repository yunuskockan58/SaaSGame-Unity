using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCrewNeedsPriorities
    {
        private static Shift Fresh()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 },
                Cash = 5500,
                Studio = StudioLayout.Seed(),
            };
            s.Studio["open_floor"] = true;
            OfficeClock.Ensure(s.State);
            return s;
        }

        private static Dictionary<string, object> Expose(Dictionary<string, object> r, string activity = "work", int queue = 0, bool deadline = false, bool matched = true, Dictionary<string, object> initial = null, int mins = 75)
        {
            var n = initial == null ? CrewNeeds.Seed() : initial.Duplicate(true);
            for (var i = 0; i < mins * 4; i++)
                CrewNeeds.Advance(n, 0.25, activity, r, queue, deadline, matched);
            Assert.True(CrewNeeds.Valid(n));
            return n;
        }

        [Fact]
        public void WorkstationConditions_AffectEnergyStressComfortAndEfficiency()
        {
            var s = Fresh();
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 8, 7 } }));
            var deskId = Hr99Case.Put(s, "desk", new[] { 2, 4 }, new Dictionary<string, object> { ["tier"] = 0, ["pc_tier"] = 0 });
            Hr99Case.Put(s, "rack", new[] { 4, 4 });
            ModularRacks.StockOldCabinets(s.State);

            var bare = WorkstationConditions.Measure(s.State, deskId, 1040);
            var tired = Expose(bare);

            var deskDict = s.Studio.GetDict("items").GetDict(deskId);
            var deskPos = deskDict.GetList("pos");
            Hr99Case.Put(s, "chair", new[] { System.Convert.ToInt32(deskPos[0]), System.Convert.ToInt32(deskPos[1]) }, new Dictionary<string, object> { ["desk"] = deskId, ["tier"] = 2 });
            var chair = Expose(WorkstationConditions.Measure(s.State, deskId, 1040));
            Assert.True(chair.GetDouble("energy") > tired.GetDouble("energy"), $"chair={chair.GetDouble("energy")} tired={tired.GetDouble("energy")}");

            Hr99Case.Put(s, "headset", new[] { 2, 4 }, new Dictionary<string, object> { ["desk"] = deskId, ["tier"] = 0 });
            var quiet = Expose(WorkstationConditions.Measure(s.State, deskId, 1040));
            Assert.True(quiet.GetDouble("stress") < chair.GetDouble("stress"));

            Hr99Case.Put(s, "plant", new[] { 2, 3 });
            var green = Expose(WorkstationConditions.Measure(s.State, deskId, 1040));
            Hr99Case.Put(s, "lamp", new[] { 2, 4 }, new Dictionary<string, object> { ["desk"] = deskId, ["tier"] = 0 });
            var lit = Expose(WorkstationConditions.Measure(s.State, deskId, 1040));
            Assert.True(green.GetDouble("comfort") > quiet.GetDouble("comfort"));
            Assert.True(lit.GetDouble("comfort") > green.GetDouble("comfort"));

            var best = new Dictionary<string, object> { ["energy"] = 100.0, ["hunger"] = 0.0, ["motivation"] = 100.0, ["comfort"] = 100.0, ["stress"] = 0.0 };
            var worst = new Dictionary<string, object> { ["energy"] = 0.0, ["hunger"] = 100.0, ["motivation"] = 0.0, ["comfort"] = 0.0, ["stress"] = 100.0 };
            Assert.True(CrewNeeds.Efficiency(worst) > 0.0);
            Assert.True(CrewNeeds.Efficiency(worst) < CrewNeeds.Efficiency(best));
            Assert.True(CrewNeeds.Efficiency(best) < 2.0);
            Assert.True(CrewNeeds.BreakFactor(worst) < CrewNeeds.BreakFactor(best));
        }
    }
}
