using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class StaffTraitsUiQa
    {
        [Fact]
        public void TraitCandidatesAndSynergyScenarioPrepareCleanly()
        {
            var s = new Shift();
            Assert.True(Traits134Case.Prepare(s, true, true));
            foreach (var emp in s.Employees())
            {
                if (emp.Count == 0) continue;
                string tr = emp.GetString("trait", "");
                Assert.True(StaffTraits.Catalog.ContainsKey(tr));
            }
        }
    }
}
