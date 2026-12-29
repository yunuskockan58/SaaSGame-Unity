using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRolesHrLifecycle
    {
        [Fact]
        public void FourCandidatePoolsAreDistinctAndRecruitable()
        {
            var rows = new Dictionary<string, Dictionary<string, object>>();
            foreach (var role in new[] { "systems", "dev", "support", "network" })
            {
                var names = new HashSet<string>();
                var wages = new HashSet<int>();
                var skills = new HashSet<int>();
                for (int i = 0; i < 3; i++)
                {
                    var p = Hiring.Candidate(role, 0, i);
                    Assert.Equal(role, p["role"]?.ToString());
                    Assert.True(Convert.ToInt32(p["wage"]) > 0);
                    Assert.True(Convert.ToInt32(p["fee"]) > 0);
                    names.Add(p["name"].ToString());
                    wages.Add(Convert.ToInt32(p["wage"]));
                    skills.Add(Convert.ToInt32(p["skill"]));
                }
                Assert.Equal(3, names.Count);
                Assert.Equal(3, wages.Count);
                Assert.Equal(3, skills.Count);
                rows[role] = Hiring.Candidate(role, 0, 1);
            }
            Assert.NotEqual(Convert.ToInt32(rows["support"]["wage"]), Convert.ToInt32(rows["network"]["wage"]));

            var s = new Shift();
            Assert.False(s.HasOnCallSpecialist());
            foreach (var role in new[] { "support", "network" })
            {
                int pre = s.Cash;
                Assert.True(s.Recruit(role, 1, 0));
                Assert.False(s.Recruit(role, 1, 0));
                Assert.Equal(pre - Convert.ToInt32(rows[role]["fee"]), s.Cash);
                Assert.Equal(role == "network", s.HasOnCallSpecialist());
            }
            Assert.Equal(Convert.ToInt32(rows["support"]["wage"]) + Convert.ToInt32(rows["network"]["wage"]), s.DailyWages());
            Assert.Equal(0, s.CountRole("dev"));
            Assert.Equal(0, s.CountRole("systems"));
        }

        [Fact]
        public void PromoteDismissAndRehireLifecycle()
        {
            var s = new Shift();
            s.EnsureLayoutScope();
            s.Cash = 5000;
            Assert.True(s.Recruit("support", 1));
            string desk = Hr99Case.Put(s, "desk", new[] { 2, 4 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["worker"] = "support", ["id"] = desk }));

            Assert.False(s.Promote("support"));
            s.HrContribute("support", 1, 55.0);
            s.HrContribute("support", 2, 55.0);
            Assert.False(s.Promote("support"));
            s.HrContribute("support", 3, 9.0);
            Assert.False(s.Promote("support"));
            s.HrContribute("support", 3, 1.0);
            var pv = s.HrPreview("support");
            Assert.True(Convert.ToBoolean(pv["can_promote"]));
            Assert.True(s.Promote("support"));
            Assert.False(s.Promote("support"));

            int bill = Convert.ToInt32(s.HrPreview("support")["severance"]);
            int cash = s.Cash;
            s.Cash = bill - 1;
            Assert.False(s.Dismiss("support"));
            s.Cash = cash;
            Assert.True(s.Dismiss("support"));
            Assert.False(s.Dismiss("support"));
            Assert.Equal(cash - bill, s.Cash);
            Assert.Equal(0, s.DailyWages());
            Assert.Equal(0, s.CountRole("support"));

            Assert.True(s.Recruit("support", 1));
            Assert.Equal(0, Convert.ToInt32(s.HrPreview("support_2")["days"]));
            Assert.False(Convert.ToBoolean(s.HrPreview("support_2")["can_promote"]));
        }
    }
}
