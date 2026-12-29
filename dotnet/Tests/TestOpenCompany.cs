using System;
using System.Collections.Generic;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpenCompany
    {
        [Fact]
        public void OpenCompanyLifecycleReplayAndRejection()
        {
            var g = new Dictionary<string, object>
            {
                ["cash"] = 600, ["status"] = 1, ["inc"] = true, ["rota"] = true,
                ["inc_id"] = "clinic", ["inc_fee"] = 435, ["rota_fee"] = 215
            };
            var site = new Dictionary<string, object> { ["room"] = 0, ["location"] = "primary" };
            var state = OpenCompany.Begin(g, site, true, false);
            int cash = 600;

            bool Event(string a)
            {
                int before = OpenCompany.Delta(state);
                if (!OpenCompany.Apply(state, a, cash)) return false;
                cash += OpenCompany.Delta(state) - before;
                return true;
            }

            Assert.True(OpenCompany.Eligible(43, g));
            Assert.False(OpenCompany.Eligible(43, new Dictionary<string, object> { ["status"] = 2 }));
            Assert.False(Convert.ToBoolean(state["annex"]));
            Assert.False(Event("annex"));
            Assert.False(Event("handoff"));

            Assert.True(Event("accept"));
            Assert.False(Event("close"));
            Assert.True(Event("work"));
            Assert.True(Event("work"));
            Assert.True(Event("support|clinic"));
            Assert.True(Event("support|" + OpenCompany.Rota));
            Assert.False(Event("idle"));
            Assert.Equal(0, Convert.ToInt32(state["earned"]));
            Assert.True(Event("close"));
            Assert.Equal(430, Convert.ToInt32(state["received"]));
            var last = (Dictionary<string, object>)state["last"];
            Assert.Equal(650, Convert.ToInt32(last["service"]));

            Assert.True(Event("accept"));
            Assert.True(Event("work"));
            Assert.True(Event("idle"));
            Assert.True(Event("idle"));
            Assert.True(Event("idle"));
            Assert.True(Event("close"));
            last = (Dictionary<string, object>)state["last"];
            Assert.Equal(0, Convert.ToInt32(last["project"]));
            Assert.Equal("late", last["job"]?.ToString());

            Assert.True(Event("accept_small"));
            Assert.True(Event("work"));
            Assert.True(Event("work"));
            Assert.True(Event("idle"));
            Assert.True(Event("idle"));
            Assert.True(Event("close"));

            var clients = (Dictionary<string, object>)state["clients"];
            var clinic = (Dictionary<string, object>)clients["clinic"];
            Assert.False(Convert.ToBoolean(clinic["active"]));
            Assert.True(Event("onboard"));
            Assert.Equal(OpenCompany.Prospect, OpenCompany.ViewGoal(state, g)["inc_id"]?.ToString());
            Assert.False(Event("onboard"));

            var good = new Dictionary<string, object>
            {
                ["phase"] = 43, ["goal"] = g, ["site"] = site,
                ["role"] = true, ["staff"] = 0, ["cash"] = cash, ["continued"] = state
            };
            Assert.True(OpenCompanyReplay.Valid(good));
        }
    }
}
