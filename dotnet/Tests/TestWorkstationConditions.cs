using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestWorkstationConditions
    {
        private static readonly string[] Fields = { "desk_comfort", "chair_fatigue", "pc_speed", "monitor_focus", "noise", "climate", "coffee_access", "plant_lighting" };

        private static Shift SetupSim()
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 };
            s.Cash = 5000;
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            return s;
        }

        private static string Transact(Shift s, Dictionary<string, object> a)
        {
            int next = Convert.ToInt32(s.Studio["next"]);
            Assert.Equal("", s.StudioReason(a));
            Assert.True(s.StudioAction(a));
            return "i" + next;
        }

        [Fact]
        public void IsolatedTierFactorsNoiseHeatCoffeeAndLighting()
        {
            var s = SetupSim();
            Transact(s, new Dictionary<string, object> { ["op"] = "room", ["rect"] = new List<object> { 1, 1, 8, 7 } });
            string id = Transact(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["tier"] = 0, ["pc_tier"] = 0, ["pos"] = new List<object> { 2, 4 }, ["rot"] = 0 });
            var quiet = WorkstationConditions.Measure(s.State, id, 630);
            foreach (var f in Fields) Assert.True(quiet.ContainsKey(f));

            Transact(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 4, 4 }, ["rot"] = 0 });
            ModularRacks.StockOldCabinets(s.State);
            var loud = WorkstationConditions.Measure(s.State, id, 630);
            Assert.True(loud.GetDouble("noise") > quiet.GetDouble("noise"));
            Assert.True(loud.GetDouble("net_speed") < quiet.GetDouble("net_speed"));

            var e = s.Studio.GetDict("items").GetDict(id);
            Transact(s, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "headset", ["desk"] = id, ["pos"] = e["pos"], ["rot"] = e["rot"], ["tier"] = 0 });
            var insulated = WorkstationConditions.Measure(s.State, id, 630);
            Assert.True(insulated.GetDouble("noise") < loud.GetDouble("noise"));
            Assert.True(insulated.GetDouble("net_speed") > loud.GetDouble("net_speed"));

            // Coffee access
            var s2 = SetupSim();
            string d2 = Transact(s2, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["tier"] = 0, ["pc_tier"] = 0, ["pos"] = new List<object> { 2, 4 }, ["rot"] = 0 });
            Assert.False(WorkstationConditions.Measure(s2.State, d2, 630).GetBool("coffee_access", true));
            Transact(s2, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "coffee", ["pos"] = new List<object> { 4, 1 }, ["rot"] = 0 });
            Assert.True(WorkstationConditions.Measure(s2.State, d2, 630).GetBool("coffee_access", false));

            // Evening plant & lamp
            var empty = WorkstationConditions.Measure(s2.State, d2, 1040);
            Transact(s2, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "plant", ["pos"] = new List<object> { 2, 3 }, ["rot"] = 0 });
            var green = WorkstationConditions.Measure(s2.State, d2, 1040);
            Assert.True(green.GetDouble("plant_lighting") > empty.GetDouble("plant_lighting"));
        }
    }
}
