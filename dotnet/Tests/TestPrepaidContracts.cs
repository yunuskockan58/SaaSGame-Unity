using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestPrepaidContracts
    {
        private static Shift LiveSaas(int cash = 2500, int trust = 90)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "PrepaidQA", ["skill"] = 0, ["color"] = 1 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = cash;
            s.Trust = trust;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Selected = 0;
            s.Backup = 1;
            s.Queue = 0;
            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.EnsureLayoutScope();
            return s;
        }

        [Fact]
        public void QuotesSigningAndDoubleSignRejection()
        {
            var s = LiveSaas(1000, 90);
            var snap = PrepaidContracts.Snapshot(s.State);
            Assert.Empty(s.PrepaidContractsBook);
            Assert.Equal(2, ((List<object>)snap["eligible"]).Count);
            Assert.Equal(0, Convert.ToInt32(snap["liability"]));

            var q = PrepaidContracts.Quote(s.State, "legacy-1", "quarter");
            Assert.Equal(115, Convert.ToInt32(q["daily_fee"]));
            Assert.Equal(10, Convert.ToInt32(q["total_days"]));
            Assert.Equal(12, Convert.ToInt32(q["discount_pct"]));
            Assert.Equal(1012, Convert.ToInt32(q["paid_total"]));
            Assert.Equal(138, Convert.ToInt32(q["discount_amount"]));
            Assert.Equal(15, Convert.ToInt32(q["end_day"]));

            var a = PrepaidContracts.Quote(s.State, "legacy-2", "annual");
            Assert.Equal(1794, Convert.ToInt32(a["paid_total"]));
            Assert.Equal(29, Convert.ToInt32(a["end_day"]));

            int cash0 = s.Cash;
            Assert.True(Convert.ToBoolean(PrepaidContracts.Sign(s.State, "legacy-1", "quarter")["ok"]));
            Assert.Equal(cash0 + 1012, s.Cash);
            Assert.Equal(1012, PrepaidContracts.Liability(s.State));

            var dup = PrepaidContracts.Sign(s.State, "legacy-1", "annual");
            Assert.False(Convert.ToBoolean(dup["ok"]));
            Assert.Equal("active", dup["reason"]?.ToString());

            var active = (List<object>)s.Subscribers["active"];
            ((Dictionary<string, object>)active[1])["satisfaction"] = 59;
            Assert.Equal("satisfaction", PrepaidContracts.Sign(s.State, "legacy-2", "quarter")["reason"]?.ToString());
            ((Dictionary<string, object>)active[1])["satisfaction"] = 60;
            Assert.True(Convert.ToBoolean(PrepaidContracts.Sign(s.State, "legacy-2", "annual")["ok"]));
            Assert.Equal(cash0 + 1012 + 1794, s.Cash);

            var h = FinanceSummary.Health(s.State);
            Assert.Equal(1012 + 1794, Convert.ToInt32(h["prepaid_liability"]));
        }

        [Fact]
        public void NoDoubleBillingExpiryAndSaveSlots()
        {
            var s = LiveSaas(2000, 95);
            Assert.True(Convert.ToBoolean(PrepaidContracts.Sign(s.State, "legacy-1", "quarter")["ok"]));
            var subSnap = SaasSubscribers.Snapshot(s.State);
            Assert.Equal(115, Convert.ToInt32(subSnap["daily_revenue"]));

            string dir = Path.Combine(Path.GetTempPath(), "saas_prepaid_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.True(ChapterSave.SaveFrom(s.State, Path.Combine(dir, "q_")));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, Path.Combine(dir, "q_")));
                Assert.Equal(s.Cash, loaded.Cash);
                Assert.True(PrepaidContracts.ValidSave(loaded.PrepaidContractsBook, loaded.State));

                for (int slot = 1; slot <= 3; slot++)
                {
                    Assert.True(SaveSlots.SaveSlot(s.State, slot, dir));
                    var ms = new Shift();
                    Assert.True(SaveSlots.LoadSlot(ms.State, slot, dir));
                    Assert.Equal(1012, PrepaidContracts.Liability(ms.State));
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }

            var active = (List<object>)s.Subscribers["active"];
            for (int d = 2; d <= 15; d++)
            {
                s.Trust = 95;
                s.Queue = 0;
                ((Dictionary<string, object>)active[0])["satisfaction"] = 85;
                ((Dictionary<string, object>)active[1])["satisfaction"] = 85;
                if (s.Day < 4) s.FinishTeamDay();
                else s.ContinueLiveSaasDay();
                s.Office["day"] = s.Day;
                Assert.Equal(115, Convert.ToInt32(s.Subscribers["last_gross"]));
                Assert.Equal(d < 15, PrepaidContracts.IsActiveFor(s.State, "legacy-1"));
            }
            Assert.Equal(16, s.Day);
            s.Trust = 95;
            s.Queue = 0;
            ((Dictionary<string, object>)active[0])["satisfaction"] = 85;
            ((Dictionary<string, object>)active[1])["satisfaction"] = 85;
            s.ContinueLiveSaasDay();
            Assert.Equal(230, Convert.ToInt32(s.Subscribers["last_gross"]));
        }
    }
}
