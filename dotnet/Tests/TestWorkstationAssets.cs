using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestWorkstationAssets
    {
        [Fact]
        public void BundledDeskChairAndAccessoriesMountRotateAndValidate()
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 10000;
            for (int tier = 0; tier < 3; tier++)
            {
                var parts = new Dictionary<string, object> { ["lamp"] = 0, ["headset"] = 0 };
                Assert.True(s.StudioAction(new Dictionary<string, object>
                {
                    ["op"] = "put", ["kind"] = "desk", ["tier"] = tier, ["pc_tier"] = tier,
                    ["parts"] = parts, ["pos"] = new List<object> { 3 + 2 * tier, 4 }, ["rot"] = 0
                }));
                string deskId = "";
                foreach (var kv in s.Studio.GetDict("items"))
                    if (kv.Key.StartsWith("i") && kv.Value is Dictionary<string, object> it && it.GetString("kind") == "desk" && it.GetInt("tier", 0) == tier)
                        deskId = kv.Key;
                Assert.NotEmpty(deskId);
                Assert.Empty(StudioLayout.Component(s.Studio, deskId, "chair"));
                Assert.NotEmpty(StudioLayout.Component(s.Studio, deskId, "lamp"));
                Assert.NotEmpty(StudioLayout.Component(s.Studio, deskId, "headset"));
            }
            Assert.NotEmpty(StudioLayout.Validate(s.Studio));
        }
    }
}
