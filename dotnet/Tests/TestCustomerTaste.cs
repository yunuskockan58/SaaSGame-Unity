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
    public class TestCustomerTaste
    {
        private static Shift Live(string audience = "", string theme = "salon", int cash = 9000)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = cash };
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true; s.Phase = 8; s.Day = 2; s.Time = 8; s.Trust = 82; s.Capacity = 2; s.Load = 2;
            s.Sales = 410; s.Invoice = 480; s.Selected = 0; s.Backup = 1; s.Queue = 0;
            if (audience != "") Assert.True(ProductIdentity.Set(s.State, "Makasla", 0, 0, theme, audience));
            s.Subscribers = new Dictionary<string, object>();
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.EnsureLayoutScope();
            SaasSubscribers.OpenDay(s.State);
            return s;
        }

        private static Dictionary<string, object> Weights(int[] points)
            => ProductStudio.Axes.Select((axis, i) => (axis, i)).ToDictionary(x => x.axis, x => (object)(points[x.i] * 10));

        private static IEnumerable<(string product, string market)> Markets()
        {
            for (var round = 0; round < 12; round++)
            {
                foreach (var product in ProductStudio.Products) yield return (product, $"::{round}");
                foreach (var audience in ProductIdentity.Audiences)
                    foreach (var theme in ProductIdentity.Themes) yield return ("booking", $"{audience}:{theme}:{round}");
            }
        }

        [Fact]
        public void EveryMarketAsksForTenPointsAndThreeFeatures()
        {
            foreach (var (product, market) in Markets())
            {
                Assert.True(CustomerTaste.Valid(product, market));
                var points = CustomerTaste.Points(product, market);
                Assert.Equal(10, points.Sum());
                Assert.All(points, p => Assert.True(p >= 1));
                var wanted = CustomerTaste.Wanted(product, market);
                Assert.Equal(3, wanted.Distinct().Count());
                Assert.All(wanted, f => Assert.NotEmpty(ProductStudio.FeatureDef(f)));
                var best = ProductStudio.Estimate(product, Weights(points), wanted.Cast<object>().ToList(), "polish", null, market);
                Assert.True(best.GetInt("score", 0) >= 90, $"{market}: {best.GetInt("score", 0)}");
                Assert.True(best.GetInt("hours", 0) <= 8, "a release must fit into one fresh day");
                for (var clue = 0; clue < CustomerTaste.ClueCount; clue++) Assert.True(CustomerTaste.Follows(product, market, clue, Weights(points), wanted));
                var blind = ProductStudio.Estimate(product, ProductStudio.StartWeights(), new List<object>(), "polish", null, market);
                Assert.True(blind.GetInt("score", 0) < 80, "not asking anybody must not earn the reward");
                if (market.EndsWith(":0")) Assert.NotEqual(points, CustomerTaste.Points(product, market.Substring(0, market.Length - 1) + "1"));
            }
            foreach (var bad in new object[] { "", "small:salon", "small::0", ":salon:0", "small:salon:01", "small:salon:-1", "nobody:salon:0", 3 }) Assert.False(CustomerTaste.Valid("booking", bad));
            Assert.False(CustomerTaste.Valid("logpulse", "small:salon:0"));
        }

        [Fact]
        public void InterviewsCostAnHourAndStartOverAfterARelease()
        {
            var s = Live("corporate", "clinic");
            for (var i = 1; i <= 3; i++)
            {
                Assert.True(ProductStudio.Interview(s.State, "booking").GetBool("ok", false));
                Assert.Equal(i, CustomerTaste.Clues(s.State, "booking"));
                Assert.Equal(8 - i, s.Time);
            }
            Assert.Equal("all_known", ProductStudio.Interview(s.State, "booking").GetString("reason"));
            Assert.Equal("inactive_product", ProductStudio.Interview(s.State, "payshield").GetString("reason"));
            Assert.True(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            s.Time = 8;
            var market = CustomerTaste.Market(s.State, "booking");
            Assert.Equal("corporate:clinic:0", market);
            var w = Weights(CustomerTaste.Points("booking", market));
            Assert.Equal("features_limit", ProductStudio.Launch(s.State, "ship_now", "booking", w, new List<object> { "mobile_ui", "two_factor", "live_reports", "multi_lang" }).GetString("reason"));
            Assert.True(ProductStudio.Launch(s.State, "ship_now", "booking", w, CustomerTaste.Wanted("booking", market).Cast<object>().ToList()).GetBool("ok", false));
            Assert.Equal(0, CustomerTaste.Clues(s.State, "booking"));
            Assert.Equal("corporate:clinic:1", CustomerTaste.Market(s.State, "booking"));
            s.Time = 0;
            s.State["day"] = 3 + Comeback.Days; // no unhappy callers from the rushed version any more
            Assert.Equal("time", ProductStudio.Interview(s.State, "booking").GetString("reason"));
        }

        [Theory]
        [InlineData("ship_now", "small")]
        [InlineData("polish", "growing")]
        [InlineData("polish", "")]
        public void ReleasesWithATasteSurviveSavingButNotTampering(string decision, string audience)
        {
            var dir = Path.Combine(Path.GetTempPath(), "saas_taste_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var s = Live(audience);
                Assert.True(ProductStudio.Interview(s.State, "booking").GetBool("ok", false));
                s.Time = 8;
                Assert.True(ProductStudio.Launch(s.State, decision, "booking", ProductStudio.StartWeights(), new List<object> { "mobile_ui" }).GetBool("ok", false));
                Assert.True(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
                Assert.True(SaveSlots.SaveSlot(s.State, 1, dir));
                var loaded = new Shift();
                Assert.True(SaveSlots.LoadSlot(loaded.State, 1, dir));
                Assert.Equal(JsonHelper.Stringify(s.ProductStudioBook.GetDict("effects")), JsonHelper.Stringify(loaded.ProductStudioBook.GetDict("effects")));
                if (decision == "ship_now")
                {
                    var row = (Dictionary<string, object>)loaded.ProductStudioBook.GetList("history")[0];
                    row["market"] = "corporate:salon:0";
                    Assert.False(ProductStudio.ValidSave(loaded.ProductStudioBook, loaded.State));
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void AReleaseFromBeforeTasteKeepsItsOldScore()
        {
            var old = ProductStudio.Estimate("booking", ProductStudio.IdealWeights("booking"), new List<object> { "mobile_ui", "two_factor", "live_reports" });
            Assert.Equal(91, old.GetInt("score", 0));
        }

        [Fact]
        public void WaitingMeltsBugsAndBuildsALine()
        {
            var feats = new List<object> { "open_api", "auto_scale", "live_reports" };
            var last = -1;
            for (var days = 1; days <= ReleasePlan.MaxDays; days++)
            {
                var est = ProductStudio.Estimate("booking", ProductStudio.StartWeights(), feats, "polish", null, "growing:salon:0", days);
                Assert.Equal(days, est.GetInt("polish_days", 0));
                Assert.True(last < 0 || est.GetInt("bugs_remaining", 0) < last);
                last = est.GetInt("bugs_remaining", 0);
            }
            Assert.Equal(0, last);
            for (var waiting = 0; waiting <= ReleasePlan.MaxWaiting; waiting++)
                foreach (var score in new[] { 20, 60, 95 })
                {
                    var eager = ReleasePlan.Eager(waiting, score);
                    Assert.InRange(eager, 0, Math.Min(waiting, ReleasePlan.MaxJoining));
                    for (var joined = 0; joined <= eager; joined++) Assert.InRange(ReleasePlan.Stay(waiting, eager, joined), 0, waiting - joined);
                }
        }

        [Theory]
        [InlineData(2)]
        [InlineData(6)]
        public void TheLineJoinsOnReleaseDayAsFarAsThereIsRoom(int capacity)
        {
            var s = Live("small");
            if (capacity > 2)
            {
                Hr99Case.Put(s, "rack", new[] { 2, 2 });
                ModularRacks.StockOldCabinets(s.State);
                foreach (var rack in s.ModularRacksBook.GetDict("racks").Keys.ToList()) ModularRacks.InstallModule(s.State, rack, "server_2u");
            }
            var market = CustomerTaste.Market(s.State, "booking");
            var w = Weights(CustomerTaste.Points("booking", market));
            var feats = CustomerTaste.Wanted("booking", market).Cast<object>().ToList();
            Assert.Equal("weekend", ProductStudio.Launch(s.State, "polish", "booking", w, feats, 4).GetString("reason"));
            Assert.True(ProductStudio.Launch(s.State, "polish", "booking", w, feats, 2).GetBool("ok", false));
            Assert.True(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            Assert.True(OfficeClock.NextDay(s.State));
            var line = ReleasePlan.Waiting(s.State, "booking");
            Assert.True(line >= 3);
            Assert.True(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            s.Trust = 85;
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.False(ProductStudio.HasPendingQa(s.State));
            var report = ProductStudio.Snapshot(s.State).GetDict("latest");
            Assert.True(report.GetInt("waiting", 0) > line);
            var free = CloudDatacenter.PortfolioFree(s.State);
            Assert.Equal(capacity > 2, free > 2);
            if (free == 0) Assert.Equal(0, report.GetInt("wait_leads", -1));
            else Assert.True(report.GetInt("wait_leads", 0) > 0);
            Assert.Equal(report.GetInt("leads_added", 0), s.Subscribers.GetList("leads").OfType<Dictionary<string, object>>().Count(l => l.GetString("id", "").StartsWith("studio-booking-")));
            Assert.Equal(ReleasePlan.Stay(report.GetInt("waiting"), ReleasePlan.Eager(report.GetInt("waiting"), report.GetInt("score")), report.GetInt("wait_leads")), ReleasePlan.Waiting(s.State, "booking"));
            var dir = Path.Combine(Path.GetTempPath(), "saas_wait_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.True(SaveSlots.SaveSlot(s.State, 1, dir));
                var loaded = new Shift();
                Assert.True(SaveSlots.LoadSlot(loaded.State, 1, dir));
                Assert.Equal(ReleasePlan.Waiting(s.State, "booking"), ReleasePlan.Waiting(loaded.State, "booking"));
                ((Dictionary<string, object>)loaded.ProductStudioBook.GetList("history")[0])["wait_leads"] = 5;
                Assert.False(ProductStudio.ValidSave(loaded.ProductStudioBook, loaded.State));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static void Release(Shift s, bool good)
        {
            s.Time = 20;
            s.Cash = 9000;
            var market = CustomerTaste.Market(s.State, "booking");
            var w = good ? Weights(CustomerTaste.Points("booking", market)) : new Dictionary<string, object> { ["ux"] = 0, ["perf"] = 0, ["security"] = 0, ["efficiency"] = 100 };
            var feats = good ? CustomerTaste.Wanted("booking", market).Cast<object>().ToList() : new List<object>();
            Assert.True(ProductStudio.Launch(s.State, good ? "polish" : "ship_now", "booking", w, feats, good ? 2 : -1).GetBool("ok", false));
            for (var i = 0; good && i < 2; i++) ProductStudio.AdvanceDay(s.State, 3 + i + s.Office.GetInt("day") - 2);
        }

        [Fact]
        public void AGoodVersionWinsBackWhatABadLaunchLost()
        {
            var s = Live("small");
            Assert.Null(Comeback.Urgent(s.State));
            var trust = s.Trust;
            Release(s, false);
            Assert.True(s.Trust < trust);
            var goal = Comeback.Open(s.State, "booking");
            Assert.True(goal.HasValue && goal.Value.DaysLeft == Comeback.Days && goal.Value.Score < Comeback.Low);
            Assert.Null(Comeback.Open(s.State, "logpulse"));
            s.Time = 0;
            Assert.True(ProductStudio.Interview(s.State, "booking").GetBool("ok", false)); // they call themselves
            s.Queue = 6;
            s.Office["day"] = 3;
            s.State["day"] = 3;
            trust = s.Trust;
            var bad = goal.Value.Score;
            Release(s, true);
            var report = ProductStudio.Snapshot(s.State).GetDict("latest");
            Assert.True(report.GetInt("score") >= Comeback.Target);
            Assert.Equal(bad, report.GetDict("recovered").GetInt("score", -1));
            Assert.Equal(trust + report.GetInt("trust_delta") + Comeback.Trust, s.Trust);
            Assert.Equal(6 - Comeback.Tickets + report.GetInt("queue_added"), s.Queue);
            Assert.Null(Comeback.Urgent(s.State));
            s.Office["day"] = 6;
            Assert.True(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            var row = (Dictionary<string, object>)s.ProductStudioBook.GetList("history")[1];
            row.GetDict("recovered")["score"] = bad + 1;
            Assert.False(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            row.GetDict("recovered")["score"] = bad;
            ((Dictionary<string, object>)s.ProductStudioBook.GetList("history")[0])["recovered"] = new Dictionary<string, object> { ["score"] = 20, ["tickets"] = 0 };
            Assert.False(ProductStudio.ValidSave(s.ProductStudioBook, s.State));
            ((Dictionary<string, object>)s.ProductStudioBook.GetList("history")[0]).Remove("recovered");

            Release(s, false); // failing again on the same day opens a new goal
            Assert.True(Comeback.Open(s.State, "booking").HasValue);
        }

        [Fact]
        public void TheGoalRunsOutAndBigLaunchesCountOnceFinished()
        {
            var s = Live("growing");
            Release(s, false);
            s.State["day"] = 2 + Comeback.Days;
            Assert.Equal(0, Comeback.Open(s.State, "booking")?.DaysLeft);
            s.State["day"] = 3 + Comeback.Days;
            Assert.Null(Comeback.Urgent(s.State));

            s = Live("growing");
            var pending = new List<object> { "booking:v1.5" };
            s.Subscribers["product_portfolio"] = new Dictionary<string, object>
            {
                ["pending_ids"] = pending,
                ["reports"] = new Dictionary<string, object>
                {
                    ["booking:v1.0"] = new Dictionary<string, object> { ["product"] = "booking", ["version"] = "v1.0", ["score"] = 30, ["day"] = 1 },
                    ["booking:v1.5"] = new Dictionary<string, object> { ["product"] = "booking", ["version"] = "v1.5", ["score"] = 40, ["day"] = 2 },
                },
            };
            Assert.Null(Comeback.Urgent(s.State));
            pending.Clear();
            Assert.Equal(40, Comeback.Urgent(s.State)?.Score);
        }

        [Fact]
        public void AdsFairsAndTrustMakeTheLineGrowFaster()
        {
            var s = Live("growing");
            s.Trust = 50;
            int Daily() => ReleasePlan.Interest(s.State).Sum(i => i.people);
            Assert.Equal(2, Daily());
            s.Trust = 80;
            Assert.Equal(3, Daily());
            s.Subscribers["marketing"] = new Dictionary<string, object> { ["days"] = new Dictionary<string, object> { ["2"] = new Dictionary<string, object> { ["channel"] = "content" } } };
            Assert.Equal(5, Daily());
            s.State["annual_fairs"] = new Dictionary<string, object> { ["decisions"] = new List<object> { new Dictionary<string, object> { ["tier"] = "booth", ["civil_day"] = 1 } } };
            Assert.Equal(9, Daily());
            s.Office["day"] = 9;
            Assert.Equal(5, Daily());
        }

        [Fact]
        public void AudienceChangesIncomeSupportAndCustomers()
        {
            var small = Live("small");
            var growing = Live("growing");
            var corporate = Live("corporate");
            int Income(Shift s) => SaasSubscribers.Snapshot(s.State).GetInt("daily_revenue", 0);
            int Leads(Shift s) => s.Subscribers.GetList("leads").Count;
            Assert.True(Income(small) < Income(growing) && Income(growing) < Income(corporate));
            Assert.True(SaasSubscribers.SupportLoad(small.State) > SaasSubscribers.SupportLoad(growing.State));
            Assert.True(SaasSubscribers.SupportLoad(corporate.State) < SaasSubscribers.SupportLoad(growing.State));
            Assert.True(Leads(small) > Leads(growing) || Leads(small) == 3);
            Assert.True(Leads(corporate) <= 1);
            Assert.Equal(0, CustomerTaste.Leads(corporate.State, 2, 3));
            var expected = Income(corporate);
            Assert.Equal(expected, SaasSubscribers.Settle(corporate.State));
        }
    }
}
