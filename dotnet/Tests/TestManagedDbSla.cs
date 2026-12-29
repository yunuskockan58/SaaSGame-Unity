using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestManagedDbSla
    {
        private static Shift BaseShift()
        {
            var s = new Shift();
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 40 };
            Assert.True(Saas109Case.Start(s));
            return s;
        }

        private static Shift Unlock(Shift s)
        {
            for (int i = 0; i < 3; i++) s.TeamWork(1);
            Assert.True(Convert.ToBoolean(ManagedServices.Snapshot(s.State)["available"]));
            while (s.Queue > 0 && s.Time > 0) s.TeamWork(0);
            return s;
        }

        private static Dictionary<string, object> Account(Shift s, string id)
        {
            var customers = (List<object>)ManagedServices.Snapshot(s.State)["customers"];
            foreach (Dictionary<string, object> row in customers)
            {
                if (row["id"]?.ToString() == id) return row;
            }
            return new Dictionary<string, object>();
        }

        private static string Contract(Shift s, string mode, bool sla)
        {
            var snap = ManagedServices.Snapshot(s.State);
            var leads = (List<object>)snap["leads"];
            Assert.NotEmpty(leads);
            var lead = (Dictionary<string, object>)leads[0];
            if (mode != snap["mode"]?.ToString())
                Assert.True(ManagedServices.SetMode(s.State, mode));
            string id = lead["id"].ToString();
            Assert.True(ManagedServices.Accept(s.State, id));
            Assert.False(ManagedServices.Accept(s.State, id));
            Assert.False(ManagedServices.Decline(s.State, id));
            if (sla) Assert.True(ManagedServices.SetSla(s.State, id, true));
            return id;
        }

        [Fact]
        public void GatesAndDeclineIdempotence()
        {
            var s = BaseShift();
            Assert.False(Convert.ToBoolean(ManagedServices.Snapshot(s.State)["available"]));
            Assert.False(ManagedServices.Accept(s.State, "missing"));
            Assert.False(ManagedServices.SetSla(s.State, "missing", true));
            s.Backup = 1;
            Assert.True(Convert.ToBoolean(ManagedServices.Snapshot(s.State)["available"]));
            s.Backup = 0;
            Unlock(s);

            var leads = (List<object>)ManagedServices.Snapshot(s.State)["leads"];
            string id = ((Dictionary<string, object>)leads[0])["id"].ToString();
            int bank = s.Cash;
            Assert.True(ManagedServices.Decline(s.State, id));
            Assert.False(ManagedServices.Decline(s.State, id));
            Assert.False(ManagedServices.Accept(s.State, id));
            Assert.Equal(bank, s.Cash);
        }

        [Fact]
        public void EconomicsQuietVsBusyAndSlaCredits()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_managed117_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var s = Unlock(BaseShift());
                string prefix = Path.Combine(dir, "base-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));

                Shift Copy()
                {
                    var z = new Shift();
                    Assert.True(ChapterSave.LoadInto(z.State, prefix));
                    return z;
                }

                (Shift z, string id, int qOpen, Dictionary<string, object> entries, int net, Dictionary<string, object> stat) Compare(string mode, int qBefore, bool sla)
                {
                    var z = Copy();
                    string id = Contract(z, mode, sla);
                    z.Queue = qBefore;
                    Assert.True(OfficeClock.NextDay(z.State));
                    int qOpen = z.Queue;
                    int opening = z.Cash;
                    Assert.True(OfficeClock.NextDay(z.State));
                    var stat = Account(z, id);
                    var day = FinanceSummary.Day(z.State, true);
                    var entries = (Dictionary<string, object>)day["entries"];
                    int net = z.Cash - opening;
                    Assert.Equal(net, Convert.ToInt32(day["net"]));
                    return (z, id, qOpen, entries, net, stat);
                }

                var clean = Compare("team", 0, true);
                var licensed = Compare("licensed", 0, true);
                var std = Compare("team", 0, false);
                Assert.Equal(licensed.qOpen + 1, clean.qOpen);
                Assert.Equal(188, Convert.ToInt32(clean.entries["managed_db"]));
                Assert.Equal(150, Convert.ToInt32(std.entries["managed_db"]));
                Assert.Equal(35, clean.net - licensed.net);

                int inject = 6 - clean.qOpen;
                var busy = Compare("team", inject, true);
                var partner = Compare("licensed", inject, true);
                var noSla = Compare("team", inject, false);
                Assert.Equal(6, busy.qOpen);
                Assert.Equal(5, partner.qOpen);
                Assert.Equal(75, Convert.ToInt32(busy.entries["sla_credit"]));
                Assert.Equal(0, partner.entries.TryGetValue("sla_credit", out var pc) ? Convert.ToInt32(pc) : 0);
                Assert.True(partner.net > busy.net);
                Assert.Equal(noSla.z.Trust - 3, busy.z.Trust);
                Assert.Equal(Convert.ToInt32(noSla.stat["satisfaction"]) - 12, Convert.ToInt32(busy.stat["satisfaction"]));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void TeamExpertiseRemovesSelfManagedFaultRisk()
        {
            var src = Unlock(BaseShift());
            Contract(src, "team", false);
            Assert.True(OfficeClock.NextDay(src.State));

            string dir = Path.Combine(Path.GetTempPath(), "saas_managed_exp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "exp-");
                Assert.True(ChapterSave.SaveFrom(src.State, prefix));
                foreach (bool staffed in new[] { false, true })
                {
                    var z = new Shift();
                    Assert.True(ChapterSave.LoadInto(z.State, prefix));
                    if (staffed) Assert.True(z.Recruit("systems", 0));
                    Assert.True(OfficeClock.NextDay(z.State));
                    var last = (Dictionary<string, object>)ManagedServices.Snapshot(z.State)["last"];
                    Assert.Equal(staffed, Convert.ToBoolean(last["systems"]));
                    Assert.Equal(!staffed, ManagedServices.AdditionalFault(z.State, 3));
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
