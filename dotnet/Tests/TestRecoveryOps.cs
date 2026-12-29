using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRecoveryOps
    {
        [Fact]
        public void BackupRestoreMigrationAndFailoverWorkAsExpected()
        {
            var g = new Dictionary<string, object> { ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true };
            var h = HostRoom.Seed(g, new Dictionary<string, object> { ["closed"] = true, ["temp"] = 22, ["mode"] = "normal" });
            h["rack"] = true;
            var assign = (Dictionary<string, object>)h["assign"];
            assign["clinic"] = "rack";
            assign[HostRoom.ROTA] = "rack";
            var l = new Dictionary<string, object>
            {
                ["vm"] = new Dictionary<string, object> { ["clinic"] = "fit", [HostRoom.ROTA] = "fit" },
                ["served"] = new Dictionary<string, object>()
            };
            var s = RecoveryOps.Begin(l, false);
            var data = (Dictionary<string, object>)s["data"];
            var c = (Dictionary<string, object>)data["clinic"];

            Assert.Equal("data_missing", RecoveryOps.Reason(s, l, h, "system", new[] { "ops", "systems", "clinic", "backup" }, 1000));
            c["records"] = 8;
            Assert.Equal("cash", RecoveryOps.Reason(s, l, h, "system", new[] { "ops", "systems", "clinic", "backup" }, 89));
            RecoveryOps.Execute(s, h, new[] { "ops", "systems", "clinic", "backup" });
            c["records"] = 11;
            RecoveryOps.Execute(s, h, new[] { "ops", "systems", "clinic", "loss" });
            Assert.Equal(11, Convert.ToInt32(c["lost"]));
            Assert.Equal(0, Convert.ToInt32(c["records"]));
            Assert.Equal(8, Convert.ToInt32(c["archive"]));

            RecoveryOps.Execute(s, h, new[] { "ops", "systems", "clinic", "restore" });
            Assert.Equal(0, Convert.ToInt32(c["lost"]));
            Assert.Equal(8, Convert.ToInt32(c["records"]));
            Assert.Equal(3, Convert.ToInt32(c["irrecoverable"]));

            Assert.Equal("expert", RecoveryOps.Reason(s, l, h, "network", new[] { "ops", "network", "clinic", "move", "annex" }, 999));
            RecoveryOps.Execute(s, h, new[] { "ops", "virtual", "clinic", "move", "annex" });
            Assert.Equal("rack", assign["clinic"]?.ToString());
            h["hour"] = 16;
            h["service"] = new Dictionary<string, object> { ["clinic"] = 100, [HostRoom.ROTA] = 100 };
            RecoveryOps.PostStep(s, l, h, new Dictionary<string, object>());
            Assert.Equal("annex", assign["clinic"]?.ToString());
            Assert.Equal("rack", assign[HostRoom.ROTA]?.ToString());
        }
    }
}
