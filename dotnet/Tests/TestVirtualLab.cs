using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestVirtualLab
    {
        [Fact]
        public void VirtualLabResearchVmTestPilotAndRollback()
        {
            var g = new Dictionary<string, object> { ["inc_id"] = "clinic", ["inc"] = true, ["rota"] = true };
            var m = new Dictionary<string, object> { ["closed"] = true, ["temp"] = 22, ["mode"] = "normal" };
            var h = HostRoom.Seed(g, m);
            HostRoom.Apply(h, "rack", 5000);
            HostRoom.Apply(h, HostRoom.ROTA + "|rack", 4050);
            var s = TeamShift.Begin(h, true, true);

            Assert.Equal("vm_staff", TeamShift.Reason(s, h, "lab_start", 4050));
            Assert.True(TeamShift.Apply(s, h, "hire|virtual", 4050));
            Assert.False(TeamShift.Apply(s, h, "lab_start", 419));
            Assert.True(TeamShift.Apply(s, h, "lab_start", 3570));

            for (int i = 0; i < 2; i++)
            {
                Assert.True(TeamShift.Apply(s, h, "assign|virtual|virt_rd", 3150));
                Assert.Equal("busy", TeamShift.Reason(s, h, "assign|virtual|vm_support", 3150));
                Assert.True(TeamShift.Apply(s, h, "tick", 3150));
            }
            Assert.Equal(2, s.GetDict("lab").GetInt("research", 0));
            Assert.False(TeamShift.Apply(s, h, "lab_vm|clinic|small", 3030));
            Assert.True(TeamShift.Apply(s, h, "lab_vm|clinic|fit", 3030));
            Assert.Equal("host_cpu", TeamShift.Reason(s, h, "lab_vm|booking_rota_01|large", 3030));
            Assert.True(TeamShift.Apply(s, h, "lab_vm|booking_rota_01|fit", 3030));
            Assert.True(TeamShift.Apply(s, h, "lab_test", 3030));
            for (int i = 0; i < 3; i++) Assert.True(TeamShift.Apply(s, h, "tick", 3030));
            Assert.Equal(3, s.GetDict("lab").GetInt("test", 0));
            Assert.True(TeamShift.Apply(s, h, "lab_pilot", 3030));
            Assert.Equal("rack", h.GetDict("assign").GetString("clinic"));
            Assert.True(TeamShift.Apply(s, h, "lab_rollback", 3030));
            Assert.Equal("annex", h.GetDict("assign").GetString("clinic"));
            Assert.Equal("rack", h.GetDict("assign").GetString(HostRoom.ROTA));
        }
    }
}
