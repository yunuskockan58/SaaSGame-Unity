using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpenEmployees
    {
        [Fact]
        public void OpenCompanyEmployeeWagesProjectAndDebtReceipt()
        {
            var goal = new Dictionary<string, object>
            {
                ["cash"] = 1500, ["status"] = 1, ["inc"] = true,
                ["inc_id"] = "clinic", ["inc_fee"] = 435, ["rota"] = false
            };
            var site = new Dictionary<string, object> { ["room"] = 0, ["location"] = "primary" };
            var sim = OpenCompany.Begin(goal, site, true, true);
            var roster = new List<object>
            {
                new List<object> { "dev", 2 },
                new List<object> { "systems", 2 },
                new List<object> { "dev", 0 }
            };
            var workers = Hiring.Members(roster, true, true);
            OpenCompany.CarryStaff(sim, workers, new Dictionary<string, object>());
            var layout = StudioLayout.Seed();
            for (int i = 0; i < 2; i++)
            {
                int x = 7 + 2 * i;
                string desk = "i" + (1 + 2 * i);
                Assert.True(StudioLayout.Apply(layout, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { x, 4 }, ["rot"] = 0 }, 9999));
                Assert.True(StudioLayout.Apply(layout, new Dictionary<string, object> { ["op"] = "put", ["kind"] = "pc", ["pos"] = new List<object> { x, 4 }, ["rot"] = 0, ["desk"] = desk }, 9999));
                Assert.True(StudioLayout.Apply(layout, new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = i == 0 ? "systems" : "dev" }, 9999));
            }
            int money = 1500;
            foreach (var a in new[] { "duty|dev|project", "duty|systems|support", "accept_small", "idle", "idle", "idle", "idle", "close" })
            {
                int before = OpenCompany.Delta(sim);
                Assert.True(OpenCompany.Apply(sim, a, money, 0, 0, workers, layout, true));
                money += OpenCompany.Delta(sim) - before;
            }
            int wages = 0;
            foreach (var w in workers) wages += Convert.ToInt32(w["wage"]);
            var last = (Dictionary<string, object>)sim["last"];
            Assert.Equal(210, Convert.ToInt32(last["project"]));
            Assert.Equal(435, Convert.ToInt32(last["service"]));
            Assert.Equal(70 + 48 + wages / 2, Convert.ToInt32(last["outflow"]));

            var raw = new Dictionary<string, object>
            {
                ["phase"] = 43, ["goal"] = goal, ["site"] = site, ["role"] = true,
                ["staff"] = 1, ["cash"] = money, ["continued"] = sim,
                ["studio"] = layout, ["roster"] = roster
            };
            Assert.True(OpenCompanyReplay.Valid(raw));
        }
    }
}
