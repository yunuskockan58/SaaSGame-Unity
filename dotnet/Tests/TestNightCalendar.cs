using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestNightCalendar
    {
        private static Shift EveningShift()
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 };
            s.Offer(1);
            for (int i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(false);
            Assert.True(s.Recruit("systems", 1));
            OfficeClock.Ensure(s.State);
            s.Office["minute"] = 1080.0;
            return s;
        }

        [Fact]
        public void NightPoliciesAndFaultResolutionAcrossSpeeds()
        {
            foreach (bool fault in new[] { false, true })
            {
                foreach (int mode in new[] { 0, 1, 2 })
                {
                    int expectedCash = -1;
                    int expectedQueue = -1;
                    foreach (int speed in new[] { 1, 8 })
                    {
                        var s = EveningShift();
                        int bank = s.Cash;
                        int fixedFee = mode == 2 ? 90 : 0;
                        s.Office["speed"] = speed;
                        Assert.True(OfficeClock.StartNight(s.State, mode, fault));
                        Assert.Equal(7, s.Phase);
                        Assert.False(OfficeClock.StartNight(s.State, mode, fault));

                        for (int i = 0; i < 200; i++)
                        {
                            OfficeClock.Advance(s.State, 11.375, false);
                            if (s.Phase != 7 || Convert.ToBoolean(OfficeClock.NightInfo(s.State).GetValueOrDefault("waiting", false)))
                                break;
                        }
                        if (fault)
                        {
                            var report = OfficeClock.NightInfo(s.State);
                            Assert.True(Convert.ToBoolean(report["waiting"]));
                            Assert.Equal(new[] { 9, 2, 1 }[mode], Convert.ToInt32(report["response"]));
                            Assert.Equal(3, Convert.ToInt32(report["lost"]));
                            Assert.Equal(fixedFee, Convert.ToInt32(report["fee"]));
                            Assert.True(OfficeClock.AcknowledgeNight(s.State));
                            Assert.False(OfficeClock.AcknowledgeNight(s.State));
                            for (int i = 0; i < 200; i++)
                            {
                                if (s.Phase != 7) break;
                                OfficeClock.Advance(s.State, 11.375, false);
                            }
                        }
                        Assert.Equal(4, s.Phase);
                        Assert.Equal(2, Convert.ToInt32(s.Office["day"]));
                        Assert.Equal(540.0, Convert.ToDouble(s.Office["minute"]), 2);
                        Assert.Equal(bank - fixedFee, s.Cash + s.PayrollPaid);
                        if (expectedCash < 0)
                        {
                            expectedCash = s.Cash;
                            expectedQueue = s.Queue;
                        }
                        else
                        {
                            Assert.Equal(expectedCash, s.Cash);
                            Assert.Equal(expectedQueue, s.Queue);
                        }
                    }
                }
            }
        }

        [Fact]
        public void MonthBoundaryAndDebtSettlement()
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "QA", ["skill"] = 0, ["color"] = 1 };
            s.Cash = 2000;
            Assert.True(s.Recruit("systems", 1));
            OfficeClock.Ensure(s.State);
            int wage = s.DailyWages();
            for (int d = 1; d < 6; d++) Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(6, Convert.ToInt32(s.Office["day"]));
            Assert.Equal(5 * wage, s.PayrollPaid);
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(5 * wage, s.PayrollPaid);

            s.Office["day"] = 28;
            s.Cash = 40;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 31 };
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.Equal(29, Convert.ToInt32(s.Office["day"]));
            Assert.Equal("February 1, 2027", OfficeClock.DateText(29, true));
            var posted = CalendarLedger.Summary(s.State);
            Assert.Equal(1, Convert.ToInt32(posted["monthly_count"]));
            Assert.Equal(240, Convert.ToInt32(posted["fixed_monthly"]));
            Assert.Equal(40, Convert.ToInt32(posted["monthly_paid"]));
            Assert.Equal(200, Convert.ToInt32(posted["debt"]));
            Assert.Equal(0, s.Cash);

            string dir = Path.Combine(Path.GetTempPath(), "saas_night60_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "month-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var reload = new Shift();
                Assert.True(ChapterSave.LoadInto(reload.State, prefix));
                CalendarLedger.EnterDay(reload.State, 29);
                Assert.Equal(0, reload.Cash);
                reload.Offer(0);
                Assert.True(OfficeClock.Start(reload.State, "client"));
                OfficeClock.Advance(reload.State, 700, true);
                Assert.Equal(280, reload.Cash);
                var settled = CalendarLedger.Summary(reload.State);
                Assert.Equal(0, Convert.ToInt32(settled["debt"]));
                Assert.Equal(240, Convert.ToInt32(settled["monthly_paid"]));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
