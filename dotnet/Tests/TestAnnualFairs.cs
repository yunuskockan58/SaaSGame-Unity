using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestAnnualFairs
    {
        private static Shift LiveOffice(int civilDay, int cash = 2000, int trust = 80, int serviceDay = 2)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "FairQA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Product = true,
                Phase = 8,
                Day = serviceDay,
                Time = 8,
                Cash = cash,
                Trust = trust,
                Capacity = 2,
                Load = 2,
                Sales = 410,
                Invoice = 480,
                Backup = 1,
                Queue = 0,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = serviceDay;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = civilDay;
            s.Office["minute"] = 540.0;
            var cal = s.Office.GetDict("calendar");
            cal["last_day"] = civilDay;
            var dt = CalendarLedger.Date(civilDay);
            var ym = dt["year"] * 100 + dt["month"];
            cal["last_month"] = ym;
            cal["baseline_month"] = ym;
            return s;
        }

        [Fact]
        public void Catalog_ValidatesAndRejectsTamperedData()
        {
            CoreHooks.EnsureInitialized();
            var raw = JsonHelper.ParseDict(File.ReadAllText("Data/fairs_catalog.json"));
            Assert.True(AnnualFairs.ValidCatalog(raw));
            Assert.Equal(4, raw.GetList("fairs").Count);

            var bad = raw.Duplicate(true);
            bad["schema"] = 2;
            Assert.False(AnnualFairs.ValidCatalog(bad));
        }

        [Fact]
        public void CalendarAndChoices_EnforceDatesCashTimeAndLeadCooling()
        {
            var springStart = AnnualFairs.CivilDayForDate(2027, 3, 15);
            Assert.Equal(71, springStart);
            var tenBefore = AnnualFairs.CivilDayForDate(2027, 3, 1);
            Assert.Equal(10, AnnualFairs.WorkdaysBetween(tenBefore, springStart));

            var early = LiveOffice(2);
            Assert.Empty(AnnualFairs.HudAlert(early.State));

            var upcoming = LiveOffice(tenBefore);
            Assert.Equal("upcoming", AnnualFairs.HudAlert(upcoming.State).GetString("status", ""));
            Assert.False(AnnualFairs.Choose(upcoming.State, "spring_saas", "visit").GetBool("ok", true));

            var sVisit = LiveOffice(springStart, 500, 80);
            Assert.True(AnnualFairs.Choose(sVisit.State, "spring_saas", "visit").GetBool("ok", false));
            Assert.Equal(435, sVisit.Cash);
            Assert.Equal(7, sVisit.Time);
            Assert.Equal(82, sVisit.Trust);
            Assert.Equal(65, FinanceSummary.Day(sVisit.State).GetDict("entries").GetInt("fair_cost", 0));
            Assert.False(AnnualFairs.Choose(sVisit.State, "spring_saas", "visit").GetBool("ok", true));

            var summerStart = AnnualFairs.CivilDayForDate(2027, 6, 14);
            var sPoor = LiveOffice(summerStart, 500, 80);
            Assert.Equal("cash", AnnualFairs.Choose(sPoor.State, "summer_cloud", "booth").GetString("reason", ""));
        }

        [Fact]
        public void BoothAndDeterminism_MatchAcrossSpeeds()
        {
            var summerStart = AnnualFairs.CivilDayForDate(2027, 6, 14);
            var sBooth = LiveOffice(summerStart, 3000, 80);
            Assert.True(sBooth.Recruit("dev", 0));
            Assert.True(sBooth.Recruit("sales", 0));
            var cashPre = sBooth.Cash;
            Assert.True(AnnualFairs.Choose(sBooth.State, "summer_cloud", "booth").GetBool("ok", false));
            Assert.Equal(cashPre - 1550, sBooth.Cash);
            Assert.Equal(5, sBooth.Time);
            Assert.Equal(87, sBooth.Trust);
            Assert.Equal(1550, FinanceSummary.Day(sBooth.State).GetDict("entries").GetInt("fair_cost", 0));
            Assert.Equal(3, sBooth.State.GetDict("annual_fairs").GetList("leads").Count);

            var springStart = AnnualFairs.CivilDayForDate(2027, 3, 15);
            string refSig = null;
            foreach (var spd in new[] { 1, 2, 4, 8 })
            {
                var s = LiveOffice(springStart, 1500, 80);
                s.Office["speed"] = spd;
                Assert.True(AnnualFairs.Choose(s.State, "spring_saas", "visit").GetBool("ok", false));
                var dt = 30.0 / spd;
                for (var i = 0; i < 100; i++) OfficeClock.Advance(s.State, dt / 100.0, false);
                var sig = JsonHelper.Stringify(new Dictionary<string, object>
                {
                    ["cash"] = s.Cash,
                    ["trust"] = s.Trust,
                    ["time"] = s.Time,
                    ["fairs"] = s.State.GetDict("annual_fairs"),
                    ["minute"] = (int)Math.Round(s.Office.GetDouble("minute", 0.0)),
                });
                if (refSig == null) refSig = sig;
                else Assert.Equal(refSig, sig);
            }
        }
    }
}
