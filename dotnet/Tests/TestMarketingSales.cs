using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestMarketingSales
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s));
            return s;
        }

        private static List<Dictionary<string, object>> Tagged(Shift s)
        {
            var outList = new List<Dictionary<string, object>>();
            var subLeads = (List<object>)SaasSubscribers.Snapshot(s.State)["leads"];
            var dbLeads = (List<object>)ManagedServices.Snapshot(s.State)["leads"];
            foreach (Dictionary<string, object> r in subLeads)
                if ((r["id"]?.ToString() ?? "").StartsWith("marketing-")) outList.Add(r);
            foreach (Dictionary<string, object> r in dbLeads)
                if ((r["id"]?.ToString() ?? "").StartsWith("marketing-")) outList.Add(r);
            return outList;
        }

        [Fact]
        public void CandidatePoolsAndSalesRoleMatchContract()
        {
            var offsets = new Dictionary<string, int> { ["systems"] = 0, ["dev"] = 3, ["support"] = 67, ["network"] = 107, ["sales"] = 0 };
            var salaries = new Dictionary<string, int> { ["systems"] = 105, ["dev"] = 140, ["support"] = 75, ["network"] = 155, ["sales"] = 95 };
            var fees = new Dictionary<string, int> { ["systems"] = 220, ["dev"] = 260, ["support"] = 150, ["network"] = 295, ["sales"] = 190 };
            var deltas = new[] { 0, -25, 50 };
            foreach (var role in new[] { "systems", "dev", "support", "network", "sales" })
            {
                var names = new HashSet<string>();
                for (int i = 0; i < 3; i++)
                {
                    var p = Hiring.Candidate(role, 0, i);
                    Assert.Equal(salaries[role] + deltas[i], Convert.ToInt32(p["wage"]));
                    Assert.Equal(fees[role], Convert.ToInt32(p["fee"]));
                    Assert.Equal(role, p["role"]?.ToString());
                    names.Add(p["name"].ToString());
                    if (role != "sales")
                    {
                        int n = offsets[role] + i;
                        Assert.Equal(Hiring.First[n % 17] + " " + Hiring.Last[(n * 5 + n / 17) % 13], p["name"]?.ToString());
                    }
                }
                Assert.Equal(3, names.Count);
            }
        }

        [Fact]
        public void GatesWindowIdempotenceAndSaveSlots()
        {
            var s = BaseShift();
            var expectedFees = new Dictionary<string, int> { ["none"] = 0, ["content"] = 35, ["enterprise"] = 85, ["referral"] = 25 };
            foreach (Dictionary<string, object> row in (List<object>)MarketingSales.Snapshot(s.State)["channels"])
            {
                Assert.Equal(expectedFees[row["id"].ToString()], Convert.ToInt32(row["cost"]));
            }

            s.Cash = 34;
            Assert.False(MarketingSales.Choose(s.State, "content"));
            Assert.Equal(34, s.Cash);
            s.Cash = 900;
            OfficeClock.Advance(s.State, 30.0 * 1.5, false);
            Assert.Equal(570, Convert.ToInt32(s.Office["minute"]));
            Assert.True(MarketingSales.Choose(s.State, "content"));
            Assert.Equal(865, s.Cash);
            Assert.False(MarketingSales.Choose(s.State, "content"));
            Assert.Equal(865, s.Cash);

            OfficeClock.Advance(s.State, 1.5, false);
            Assert.Equal(571, Convert.ToInt32(s.Office["minute"]));
            Assert.False(MarketingSales.Choose(s.State, "enterprise"));
            Assert.Equal(865, s.Cash);
            var entries = (Dictionary<string, object>)FinanceSummary.Day(s.State)["entries"];
            Assert.Equal(35, Convert.ToInt32(entries["marketing_cost"]));

            string dir = Path.Combine(Path.GetTempPath(), "saas_mkt126_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                for (int slot = 1; slot <= 3; slot++)
                {
                    Assert.True(SaveSlots.SaveSlot(s.State, slot, dir));
                    var loaded = new Shift();
                    Assert.True(SaveSlots.LoadSlot(loaded.State, slot, dir));
                    Assert.Equal(865, loaded.Cash);
                    Assert.False(MarketingSales.Choose(loaded.State, "content"));
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void RivalMarketsAndReferrals()
        {
            Shift Healthy(int day, string policy, int trust, int sat, bool prot)
            {
                var s = BaseShift();
                s.Capacity = 5; s.Feature = 6; s.Trust = 90; s.Queue = 0; s.Backup = 1;
                if (day == 3) Assert.True(OfficeClock.NextDay(s.State));
                s.Trust = trust;
                s.Backup = prot ? 1 : 0;
                foreach (Dictionary<string, object> row in (List<object>)s.Subscribers["active"])
                    row["satisfaction"] = sat;
                if (prot) Assert.True(ResilienceOps.Toggle(s.State, "failover", true));
                if (policy != "balanced") Assert.True(SaasSubscribers.SetPolicy(s.State, policy));
                return s;
            }

            var war = Healthy(2, "premium", 75, 70, false);
            Assert.True(MarketingSales.Choose(war.State, "enterprise"));
            var price = Healthy(2, "accessible", 75, 70, false);
            Assert.True(MarketingSales.Choose(price.State, "enterprise"));
            var trust = Healthy(2, "premium", 84, 70, false);
            Assert.True(MarketingSales.Choose(trust.State, "enterprise"));
            Assert.Equal("price_war", MarketingSales.Snapshot(war.State)["market"]?.ToString());
            Assert.True(Tagged(price).Count > Tagged(war).Count);
            Assert.True(Tagged(trust).Count > Tagged(war).Count);

            foreach (int tv in new[] { 60, 80 })
            {
                foreach (int sat in new[] { 55, 90 })
                {
                    var r = Healthy(2, "balanced", tv, sat, false);
                    Assert.True(MarketingSales.Choose(r.State, "referral"));
                    var rows = Tagged(r);
                    Assert.Equal(tv >= 75 && sat >= 75, rows.Count > 0);
                }
            }
        }
    }
}
