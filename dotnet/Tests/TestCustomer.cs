using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCustomer
    {
        private static Shift Setup()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Offer(1);
            for (var i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            s.Activate();
            s.CapacityDecision(true);
            s.OpenTeamDay();
            for (var i = 0; i < 3; i++) s.FinishTeamDay();
            s.OpenHosting();
            s.SelectHosting(2);
            s.BuyRack();
            s.BuyUplink();
            s.RunHosting(false);
            s.OpenServices();
            s.CloseServices();
            s.Queue = 2;
            s.StartPortfolio();
            return s;
        }

        [Fact]
        public void CustomerPeriods_TrackCreditsStayAndRetentionAcrossSaves()
        {
            var a = Setup();
            var b = Setup();
            var c = Setup();
            var d = Setup();
            var x = a.Cash;

            a.SignCustomer(0, false);
            b.SignCustomer(0, true);
            c.SignCustomer(1, true);
            d.SignCustomer(1, true);
            a.CloseCustomerPeriod(false);
            a.CloseCustomerPeriod(false);
            b.CloseCustomerPeriod(false);
            b.CloseCustomerPeriod(false);
            Assert.Equal(420, a.Cash - x);
            Assert.Equal(380, b.Cash - x);
            Assert.True(((System.Collections.Generic.Dictionary<string, object>)a.Portfolio.GetList("records")[1]).GetBool("stay", false));

            c.CloseCustomerPeriod(false);
            d.CloseCustomerPeriod(false);
            var basePath = Path.Combine(Path.GetTempPath(), $"saas_cust_{Guid.NewGuid():N}_");
            try
            {
                Assert.True(ChapterSave.SaveFrom(c.State, basePath));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, basePath));
                Assert.Single(loaded.Portfolio.GetList("records"));
                loaded.CloseCustomerPeriod(false);
                loaded.CloseCustomerPeriod(false);
                Assert.Equal(2, loaded.Portfolio.GetList("records").Count);
                Assert.Equal(100, ((System.Collections.Generic.Dictionary<string, object>)loaded.Portfolio.GetList("records")[1]).GetInt("credit", 0));
                Assert.Equal(640, loaded.Cash - x);

                d.CloseCustomerPeriod(true);
                Assert.Equal(645, d.Cash - x);
                Assert.True(((System.Collections.Generic.Dictionary<string, object>)d.Portfolio.GetList("records")[1]).GetBool("stay", false));
            }
            finally
            {
                for (var slot = 0; slot < 2; slot++)
                {
                    var p = $"{basePath}{slot}.json";
                    if (File.Exists(p)) File.Delete(p);
                }
            }
        }
    }
}
