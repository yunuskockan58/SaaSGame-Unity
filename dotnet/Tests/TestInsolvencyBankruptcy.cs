using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestInsolvencyBankruptcy
    {
        private static Shift LiveShift(int dayNum = 8, int cash = 4000)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "InsolvQA", ["skill"] = 1, ["color"] = 0 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object>();
            s.Cash = cash;
            s.Phase = 8;
            s.Product = true;
            s.Selected = 0;
            s.Invoice = 480;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 250;
            s.Day = dayNum;
            s.Trust = 85;
            s.Feature = 6;
            s.Queue = 0;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            s.Office["day"] = dayNum;
            s.Office["minute"] = OfficeClock.Open;
            s.Office.Remove("calendar");
            CalendarLedger.Ensure(s.State, dayNum);
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.Subscribers = new Dictionary<string, object>
            {
                ["schema"] = 1,
                ["active"] = new List<object>
                {
                    new Dictionary<string, object>
                    {
                        ["id"] = "legacy-1", ["name"] = "Pera Diş Kliniği", ["plan"] = "starter",
                        ["daily_fee"] = 115, ["support_load"] = 2, ["min_version"] = "v1.0",
                        ["satisfaction"] = 75, ["joined_day"] = 1, ["risk_days"] = 0,
                        ["reason"] = "", ["reasons"] = new List<object>(), ["expanded"] = false
                    },
                    new Dictionary<string, object>
                    {
                        ["id"] = "lead-2-1", ["name"] = "Vadi Veteriner", ["plan"] = "pro",
                        ["daily_fee"] = 270, ["support_load"] = 5, ["min_version"] = "v2.0",
                        ["satisfaction"] = 75, ["joined_day"] = 2, ["risk_days"] = 0,
                        ["reason"] = "", ["reasons"] = new List<object>(), ["expanded"] = true
                    }
                },
                ["leads"] = new List<object>(),
                ["churn"] = new List<object>(),
                ["policy"] = "balanced",
                ["opened_day"] = Math.Max(0, dayNum - 1),
                ["closed_day"] = Math.Max(0, dayNum - 1),
                ["last_gross"] = 0,
                ["baseline_capacity"] = 1,
                ["expansions"] = 1,
                ["free_continue"] = true
            };
            SaasSubscribers.OpenDay(s.State);
            return s;
        }

        private static int NextWorkday(int d)
        {
            int n = d + 1;
            while (CalendarLedger.IsWeekend(n)) n++;
            return n;
        }

        [Fact]
        public void HealthyCompanyKeepsEmptyInsolvencyState()
        {
            var healthy = LiveShift(8, 3000);
            for (int i = 0; i < 6; i++) InsolvencyTracker.SyncDay(healthy.State, 8 + i);
            Assert.Empty(healthy.InsolvencyBook);
            var snap = InsolvencyTracker.Snapshot(healthy.State);
            Assert.Equal(0, Convert.ToInt32(snap["days_in_distress"]));
            Assert.Equal("none", snap["stage"]?.ToString());
            Assert.False(Convert.ToBoolean(snap["active"]));
            Assert.False(Convert.ToBoolean(snap["bankrupt"]));
        }

        [Fact]
        public void ZeroCashWithDebtTriggersYellowAndWeekendsDoNotIncrement()
        {
            var zeroCash = LiveShift(8, 0);
            zeroCash.Office["wages_due"] = 100;
            InsolvencyTracker.SyncDay(zeroCash.State, 8);
            Assert.Equal(1, Convert.ToInt32(InsolvencyTracker.Snapshot(zeroCash.State)["days_in_distress"]));
            Assert.Equal("yellow", InsolvencyTracker.Stage(zeroCash.State));

            InsolvencyTracker.SyncDay(zeroCash.State, 13);
            InsolvencyTracker.SyncDay(zeroCash.State, 14);
            Assert.Equal(1, Convert.ToInt32(InsolvencyTracker.Snapshot(zeroCash.State)["days_in_distress"]));
        }

        [Fact]
        public void FullThreeTierProgressionResignationBankruptcyAndSaveRoundtrip()
        {
            var s = LiveShift(8, 1000);
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("support", 0));
            s.Office["crew"] = new Dictionary<string, object>
            {
                ["day"] = 1,
                ["workers"] = new List<object>
                {
                    new Dictionary<string, object> { ["mode"] = "idle", ["goal"] = "desk", ["x"] = 0.0, ["z"] = 0.0, ["speed"] = 0.0, ["needs"] = new Dictionary<string, object> { ["energy"] = 75.0, ["stress"] = 25.0 } },
                    new Dictionary<string, object> { ["mode"] = "idle", ["goal"] = "desk", ["x"] = 0.5, ["z"] = 0.0, ["speed"] = 0.0, ["needs"] = new Dictionary<string, object> { ["energy"] = 70.0, ["stress"] = 45.0 } }
                }
            };
            var supportEmp = s.Employees().FirstOrDefault(e => e.TryGetValue("role", out var r) && r?.ToString() == "support");
            Assert.NotNull(supportEmp);
            string supportId = supportEmp["id"].ToString();
            string supportName = supportEmp["name"].ToString();

            s.Cash = 200;
            s.Office["wages_due"] = 900;
            int day = 8;
            bool orangeTrustChecked = false;
            bool redTrustChecked = false;
            bool sawWarning = false;
            int resignedOnDay = 0;

            for (int wd = 1; wd <= 25; wd++)
            {
                s.Office["day"] = day;
                CalendarLedger.EnterDay(s.State, day);
                int trustPre = s.Trust;
                InsolvencyTracker.SyncDay(s.State, day);
                var sn = InsolvencyTracker.Snapshot(s.State);
                Assert.Equal(wd, Convert.ToInt32(sn["days_in_distress"]));

                if (wd <= 10)
                {
                    Assert.Equal("yellow", sn["stage"]?.ToString());
                    Assert.Equal("", InsolvencyTracker.ExpansionBlockReason(s.State));
                }
                else if (wd <= 20)
                {
                    Assert.Equal("orange", sn["stage"]?.ToString());
                    Assert.Equal("insolvency_freeze", InsolvencyTracker.ExpansionBlockReason(s.State));
                    if (!orangeTrustChecked)
                    {
                        Assert.Equal(Math.Max(0, trustPre - 1), s.Trust);
                        orangeTrustChecked = true;
                    }
                }
                else
                {
                    if (!(wd == 25 && Convert.ToBoolean(sn["bankrupt"])))
                        Assert.Equal("red", sn["stage"]?.ToString());
                    if (!redTrustChecked)
                    {
                        Assert.Equal(Math.Max(0, trustPre - 2), s.Trust);
                        redTrustChecked = true;
                    }
                }

                if (sn["resignation_warnings"] is Dictionary<string, object> warnings && warnings.ContainsKey(supportId))
                    sawWarning = true;
                if (sn["resigned_names"] is List<object> resigned && resigned.Any(n => n?.ToString() == supportName) && resignedOnDay == 0)
                    resignedOnDay = wd;

                if (wd < 25) day = NextWorkday(day);
            }

            Assert.True(sawWarning);
            Assert.True(resignedOnDay > 0);
            Assert.DoesNotContain(s.Employees(), e => e.Count > 0 && e["id"]?.ToString() == supportId);
            Assert.True(InsolvencyTracker.IsBankrupt(s.State));
            Assert.Equal(0, Convert.ToInt32(s.Office["speed"]));

            var bsum = InsolvencyTracker.Summary(s.State);
            Assert.True(Convert.ToInt32(bsum["peak_cash"]) >= 200);
            Assert.True(Convert.ToInt32(bsum["peak_subscribers"]) >= 2);
            var causes = ((List<object>)bsum["causes"]).Select(c => c?.ToString()).ToList();
            Assert.Contains("unpaid_wages", causes);
            Assert.Contains("staff_resignations", causes);

            // Recovery test: 2 consecutive business days of cash - debt >= 0
            var rec = LiveShift(8, 0);
            rec.Office["wages_due"] = 700;
            int rd = 8;
            for (int i = 0; i < 12; i++)
            {
                rec.Office["day"] = rd;
                CalendarLedger.EnterDay(rec.State, rd);
                InsolvencyTracker.SyncDay(rec.State, rd);
                rd = NextWorkday(rd);
            }
            Assert.Equal("orange", InsolvencyTracker.Stage(rec.State));
            Assert.Equal("insolvency_freeze", InsolvencyTracker.ExpansionBlockReason(rec.State));

            rec.Cash = 1500;
            rec.Office["day"] = rd;
            CalendarLedger.EnterDay(rec.State, rd);
            InsolvencyTracker.SyncDay(rec.State, rd);
            Assert.Equal(1, Convert.ToInt32(InsolvencyTracker.Snapshot(rec.State)["recovery_streak"]));
            Assert.Equal(12, Convert.ToInt32(InsolvencyTracker.Snapshot(rec.State)["days_in_distress"]));

            rd = NextWorkday(rd);
            rec.Office["day"] = rd;
            CalendarLedger.EnterDay(rec.State, rd);
            InsolvencyTracker.SyncDay(rec.State, rd);
            var recSnap = InsolvencyTracker.Snapshot(rec.State);
            Assert.Equal(0, Convert.ToInt32(recSnap["days_in_distress"]));
            Assert.False(Convert.ToBoolean(recSnap["expansion_locked"]));
            Assert.True(Convert.ToBoolean(recSnap["just_recovered"]));

            // Save/Load & Slot roundtrip
            string tmpRoot = Path.Combine(Path.GetTempPath(), "saas_t19_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpRoot);
            try
            {
                s.Office["crew"] = new Dictionary<string, object>();
                Assert.True(ChapterSave.SaveFrom(s.State, Path.Combine(tmpRoot, "chapter")));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, Path.Combine(tmpRoot, "chapter")));
                Assert.True(InsolvencyTracker.IsBankrupt(loaded.State));

                for (int slotId = 1; slotId <= 3; slotId++)
                {
                    Assert.True(SaveSlots.SaveSlot(rec.State, slotId, tmpRoot));
                    var slotIn = new Shift();
                    Assert.True(SaveSlots.LoadSlot(slotIn.State, slotId, tmpRoot));
                    Assert.Equal(
                        Convert.ToInt32(rec.InsolvencyBook.GetValueOrDefault("recovered_day", 0)),
                        Convert.ToInt32(slotIn.InsolvencyBook.GetValueOrDefault("recovered_day", 0)));
                }
            }
            finally
            {
                Directory.Delete(tmpRoot, true);
            }

            Assert.False(InsolvencyTracker.ValidState(new Dictionary<string, object> { ["schema"] = 1, ["days_in_distress"] = 30 }));
            var bad = InsolvencyTracker.Seed();
            bad["bankrupt"] = true;
            bad["days_in_distress"] = 10;
            bad["bankrupt_day"] = 15;
            Assert.False(InsolvencyTracker.ValidState(bad));
        }

        [Fact]
        public void SpeedDeterminismAcross1x2x4x8()
        {
            string baseline = null;
            foreach (int spd in new[] { 1, 2, 4, 8 })
            {
                var sp = LiveShift(8, 0);
                sp.Office["wages_due"] = 800;
                sp.Office["speed"] = spd;
                int curD = 8;
                for (int step = 0; step < 5; step++)
                {
                    OfficeClock.Advance(sp.State, 12.0 / spd, false);
                    sp.Office["day"] = curD;
                    InsolvencyTracker.SyncDay(sp.State, curD);
                    curD = NextWorkday(curD);
                }
                string dump = JsonHelper.Stringify(sp.InsolvencyBook);
                if (baseline == null) baseline = dump;
                else Assert.Equal(baseline, dump);
            }
        }
    }
}
