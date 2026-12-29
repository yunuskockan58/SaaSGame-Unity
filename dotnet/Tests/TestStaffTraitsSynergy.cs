using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestStaffTraitsSynergy
    {
        private static Dictionary<string, object> After(string personality, string action, Dictionary<string, object> reading, int queue = 0)
        {
            var n = CrewNeeds.Seed();
            var r = new Dictionary<string, object>(reading) { ["trait"] = personality };
            CrewNeeds.Advance(n, 4, action, r, queue, false, true);
            return n;
        }

        [Fact]
        public void AllSixTraitsAppearDeterministicallyAndMentorRequiresExperience()
        {
            var seen = new HashSet<string>();
            foreach (var role in Hiring.Fees.Keys)
            {
                for (int n = 0; n < 15; n++)
                {
                    for (int option = 0; option < 3; option++)
                    {
                        var person = Hiring.Candidate(role, n, option);
                        string key = person.GetString("trait");
                        Assert.True(StaffTraits.Catalog.ContainsKey(key));
                        Assert.Equal(key, Hiring.Candidate(role, n, option).GetString("trait"));
                        if (key == "mentor") Assert.True(person.GetInt("years") >= 6);
                        seen.Add(key);
                    }
                }
            }
            Assert.Equal(6, seen.Count);
        }

        [Fact]
        public void CalmCoffeeLoverMeticulousAndNoiseSensitiveTraitsModifyStats()
        {
            var busy = After("", "work", new Dictionary<string, object>(), 4);
            var calm = After("calm", "work", new Dictionary<string, object>(), 4);
            Assert.True(calm.GetDouble("stress") < busy.GetDouble("stress"));

            var cup = After("coffee_lover", "coffee", new Dictionary<string, object> { ["coffee_access"] = true });
            var regular = After("", "coffee", new Dictionary<string, object> { ["coffee_access"] = true });
            Assert.True(cup.GetDouble("energy") > regular.GetDouble("energy"));

            Assert.Equal(1.1, StaffTraits.TaskRate("meticulous", "support"), 3);
            Assert.Equal(0.96, StaffTraits.TaskRate("meticulous", "project"), 3);

            var s = new Shift();
            Assert.True(Traits134Case.Prepare(s, true, true));
            var baseAir = WorkstationConditions.Measure(s.State, "i1");
            var loudAir = WorkstationConditions.Measure(s.State, "i1", -1, "noise_sensitive");
            Assert.Equal(WorkstationConditions.NoiseSensitiveFansMult * baseAir.GetDouble("noise"), loudAir.GetDouble("noise"), 3);
            Assert.True(loudAir.GetDouble("net_speed") < baseAir.GetDouble("net_speed"));
        }
    }
}
