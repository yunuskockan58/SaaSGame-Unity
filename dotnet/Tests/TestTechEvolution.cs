using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestTechEvolution
    {
        private static Shift LiveOffice(int civilDay, int cash = 3000, int trust = 85, int serviceDay = 2)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "TechQA", ["skill"] = 0, ["color"] = 1 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 9999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = serviceDay;
            s.Time = 8;
            s.Cash = cash;
            s.Trust = trust;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Selected = 0;
            s.Backup = 2;
            s.Queue = 0;
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = serviceDay;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = civilDay;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            var cal = s.Office.GetDict("calendar");
            cal["last_day"] = civilDay;
            var dt = CalendarLedger.Date(civilDay);
            int ym = dt.GetInt("year") * 100 + dt.GetInt("month");
            cal["last_month"] = ym;
            cal["baseline_month"] = ym;
            s.EnsureLayoutScope();
            return s;
        }

        [Fact]
        public void GuardsCalendarAdoptionAndDuplicateRejection()
        {
            var s1 = LiveOffice(1, 3000);
            Assert.Equal("gen1", TechEvolution.AdoptedGen(s1.State, "hardware"));
            Assert.Equal("gen1", TechEvolution.AdoptedGen(s1.State, "cloud"));
            Assert.Equal("adopted", TechEvolution.StatusFor(s1.State, "hardware", "gen1"));
            Assert.Equal("upcoming", TechEvolution.StatusFor(s1.State, "hardware", "gen2"));
            Assert.Empty(s1.TechEvolutionBook);

            int hw2Ann = TechEvolution.AnnounceDay("hardware", "gen2");
            int hw2Rel = TechEvolution.ReleaseDay("hardware", "gen2");
            var sAnn = LiveOffice(hw2Ann, 3000);
            Assert.Equal("announced", TechEvolution.StatusFor(sAnn.State, "hardware", "gen2"));
            var rEarly = TechEvolution.Adopt(sAnn.State, "hardware", "gen2");
            Assert.False(rEarly.GetBool("ok", true));
            Assert.Equal("not_released", rEarly.GetString("reason"));

            int hw3Rel = TechEvolution.ReleaseDay("hardware", "gen3");
            var sSkip = LiveOffice(hw3Rel, 3000);
            var rSkip = TechEvolution.Adopt(sSkip.State, "hardware", "gen3");
            Assert.False(rSkip.GetBool("ok", true));
            Assert.Equal("prereq", rSkip.GetString("reason"));

            var sPoor = LiveOffice(hw2Rel, 100);
            Assert.Equal("cash", TechEvolution.Adopt(sPoor.State, "hardware", "gen2").GetString("reason"));

            var sOk = LiveOffice(hw2Rel, 2000);
            Assert.True(TechEvolution.Adopt(sOk.State, "hardware", "gen2").GetBool("ok", false));
            Assert.Equal("gen2", TechEvolution.AdoptedGen(sOk.State, "hardware"));
            Assert.Equal(2000 - 360, sOk.Cash);
            Assert.Equal("already_adopted", TechEvolution.Adopt(sOk.State, "hardware", "gen2").GetString("reason"));
        }

        [Fact]
        public void StudioAndSaveSlotRoundtrip()
        {
            int cl3Rel = TechEvolution.ReleaseDay("cloud", "gen3");
            var w = new Dictionary<string, object> { ["ux"] = 35, ["perf"] = 25, ["security"] = 20, ["efficiency"] = 20 };
            var feats = new List<object> { "open_api", "auto_scale" };

            var s = LiveOffice(cl3Rel, 5000);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 1, 2 }, ["rot"] = 0 }));
            Assert.True(TechEvolution.Adopt(s.State, "hardware", "gen2").GetBool("ok", false));
            Assert.True(TechEvolution.Adopt(s.State, "cloud", "gen2").GetBool("ok", false));
            Assert.True(TechEvolution.Adopt(s.State, "cloud", "gen3").GetBool("ok", false));
            Assert.True(ProductStudio.Launch(s.State, "ship_now", "booking", w, feats).GetBool("ok", false));

            Assert.True(TechEvolution.ValidSave(s.TechEvolutionBook, s.State));
            Assert.Equal("gen3", TechEvolution.AdoptedGen(s.State, "cloud"));
        }
    }
}
