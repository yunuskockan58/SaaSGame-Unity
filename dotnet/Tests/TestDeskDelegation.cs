using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestDeskDelegation
    {
        private static Shift Prepared()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 4000 };
            Assert.True(s.Recruit("dev", 2));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0, ["pos"] = new List<object> { 7, 1 }, ["rot"] = 0 }));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev" }));
            return s;
        }

        [Fact]
        public void StaffDelegation_MixedAndStaffWork_PayOnceAcrossSaveLoad()
        {
            var mixed = Prepared();
            mixed.Offer(1);
            OfficeClock.Ensure(mixed.State);
            OfficeClock.Produce(mixed.State, 90.0, false);
            var initial = mixed.Cash;

            var basePath = Path.Combine(Path.GetTempPath(), $"saas_deleg_{Guid.NewGuid():N}_");
            try
            {
                Assert.True(ChapterSave.SaveFrom(mixed.State, basePath));
                var restored = new Shift();
                Assert.True(ChapterSave.LoadInto(restored.State, basePath));
                OfficeClock.Produce(restored.State, 150.0, true);
                Assert.Equal(2, restored.Phase);
                Assert.Equal(initial + 720, restored.Cash);
                Assert.True(MathHelpers.IsEqualApprox(OfficeClock.OwnerMinutes(restored.State), 390.0));
                OfficeClock.Produce(restored.State, 240.0, true);
                Assert.Equal(initial + 720, restored.Cash);
                Assert.True(MathHelpers.IsEqualApprox(OfficeClock.OwnerMinutes(restored.State), 390.0));
            }
            finally
            {
                for (var slot = 0; slot < 2; slot++)
                {
                    var p = $"{basePath}{slot}.json";
                    if (File.Exists(p)) File.Delete(p);
                }
            }
        }
    }
}
