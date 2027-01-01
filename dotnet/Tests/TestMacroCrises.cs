using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestMacroCrises
    {
        private static Shift LiveSaasShift(int dayNum = 12, int cash = 4000)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "MacroQA", ["skill"] = 1, ["color"] = 0 };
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
                ["opened_day"] = dayNum - 1,
                ["closed_day"] = dayNum - 1,
                ["last_gross"] = 0,
                ["baseline_capacity"] = 1,
                ["expansions"] = 1,
                ["free_continue"] = true
            };
            return s;
        }

        private static string PlaceRack(Shift s)
        {
            for (int x = -4; x <= 4; x++)
            {
                for (int y = -3; y <= 3; y++)
                {
                    var op = new Dictionary<string, object>
                    {
                        ["op"] = "put", ["kind"] = "rack", ["tier"] = 0,
                        ["pos"] = new List<object> { x, y }, ["rot"] = 0
                    };
                    if (s.StudioReason(op) == "")
                    {
                        s.StudioAction(op);
                        var items = (Dictionary<string, object>)s.Studio["items"];
                        foreach (var kv in items)
                        {
                            if (((Dictionary<string, object>)kv.Value).TryGetValue("kind", out var k)
                                && k?.ToString() == "rack"
                                && CompanyInventory.PlayerId(kv.Key))
                                return kv.Key;
                        }
                    }
                }
            }
            return "";
        }

        [Fact]
        public void Days1To10ParityAndForecast()
        {
            var s = LiveSaasShift(1, 2000);
            for (int d = 1; d <= 10; d++)
            {
                s.Office["day"] = d;
                s.Day = d;
                var snap = MacroEconomy.SyncDay(s.State, d);
                Assert.Equal("normal", snap["climate"]?.ToString());
                Assert.Equal(1.0, MacroEconomy.DemandMultiplier(s.State), 4);
                Assert.Equal(1.0, MacroEconomy.SupportMultiplier(s.State), 4);
                Assert.Equal(1.0, MacroEconomy.EnergyMultiplier(s.State), 4);
                Assert.Equal(0, MacroEconomy.RecessionChurnPenalty(s.State, "pro"));
                Assert.Empty(s.MacroEconomyBook);
                CrisisDirector.SyncDay(s.State, d);
                Assert.Empty(s.CrisisDirectorBook);
                Assert.False(CrisisDirector.TriggerCrisis(s.State, "ddos_siege", d));
                if (d <= 8)
                {
                    Assert.False(Convert.ToBoolean(snap["forecast_active"]));
                }
                else
                {
                    Assert.True(Convert.ToBoolean(snap["forecast_active"]));
                    Assert.Equal("boom", snap["next_climate"]?.ToString());
                    Assert.Equal(12 - d, Convert.ToInt32(snap["days_until_shift"]));
                }
            }
            var snap11 = MacroEconomy.Snapshot(s.State, 11);
            Assert.Equal("normal", snap11["climate"]?.ToString());
            Assert.True(Convert.ToBoolean(snap11["forecast_active"]));
            Assert.Equal(1, Convert.ToInt32(snap11["days_until_shift"]));
        }

        [Fact]
        public void MacroCyclesBoomRecessionEnergyShock()
        {
            var s = LiveSaasShift(12, 4000);
            var b = MacroEconomy.SyncDay(s.State, 12);
            Assert.Equal("boom", b["climate"]?.ToString());
            Assert.Equal(1.45, MacroEconomy.DemandMultiplier(s.State), 4);
            Assert.Equal(1.35, MacroEconomy.SupportMultiplier(s.State), 4);
            Assert.Equal(1.0, MacroEconomy.EnergyMultiplier(s.State), 4);
            Assert.Equal(9, SaasSubscribers.SupportLoad(s.State));
            s.Subscribers["policy"] = "accessible";
            SaasSubscribers.OpenDay(s.State);
            Assert.Equal(3, ((List<object>)s.Subscribers["leads"]).Count);
            Assert.True(SaasSubscribers.Valid(s.Subscribers));

            var fRec = MacroEconomy.Snapshot(s.State, 21);
            Assert.True(Convert.ToBoolean(fRec["forecast_active"]));
            Assert.Equal("recession", fRec["next_climate"]?.ToString());
            Assert.Equal(3, Convert.ToInt32(fRec["days_until_shift"]));

            s = LiveSaasShift(24, 4000);
            var r = MacroEconomy.SyncDay(s.State, 24);
            Assert.Equal("recession", r["climate"]?.ToString());
            Assert.Equal(0.65, MacroEconomy.DemandMultiplier(s.State), 4);
            Assert.True(MacroEconomy.RecessionChurnPenalty(s.State, "pro") > MacroEconomy.RecessionChurnPenalty(s.State, "business"));
            Assert.True(MacroEconomy.RecessionChurnPenalty(s.State, "business") > MacroEconomy.RecessionChurnPenalty(s.State, "starter"));
            s.Subscribers["policy"] = "accessible";
            SaasSubscribers.OpenDay(s.State);
            Assert.Single((List<object>)s.Subscribers["leads"]);
            s.Queue = 4;
            var active = (List<object>)s.Subscribers["active"];
            ((Dictionary<string, object>)active[0])["satisfaction"] = 55;
            ((Dictionary<string, object>)active[1])["satisfaction"] = 55;
            SaasSubscribers.Settle(s.State);
            Assert.True(Convert.ToInt32(((Dictionary<string, object>)active[1])["satisfaction"]) < Convert.ToInt32(((Dictionary<string, object>)active[0])["satisfaction"]));
            Assert.Contains(((List<object>)((Dictionary<string, object>)active[1])["reasons"]), x => x?.ToString() == "recession");
            Assert.True(SaasSubscribers.Valid(s.Subscribers));

            s = LiveSaasShift(36, 4000);
            string rackId = PlaceRack(s);
            ModularRacks.StockOldCabinets(s.State);
            Assert.NotEmpty(rackId);
            var e = MacroEconomy.SyncDay(s.State, 36);
            Assert.Equal("energy_shock", e["climate"]?.ToString());
            Assert.Equal(1.75, MacroEconomy.EnergyMultiplier(s.State), 4);
            Assert.Equal((int)Math.Round(45.0 * 1.75), CloudDatacenter.BurstCost(s.State));
            var cSnap = CloudDatacenter.Snapshot(s.State);
            Assert.Equal((int)Math.Round(3.0 * 1.75), Convert.ToInt32(cSnap["power_cost"]));
            int cashBefore = s.Cash;
            Assert.True(CloudDatacenter.Rent(s.State));
            Assert.Equal(CloudDatacenter.BurstCost(s.State), cashBefore - s.Cash);
            CloudDatacenter.PrepareClose(s.State);
            CloudDatacenter.PayPower(s.State);
            var dc = (Dictionary<string, object>)s.Subscribers["datacenter"];
            var days = (Dictionary<string, object>)dc["days"];
            Assert.Equal((int)Math.Round(3.0 * 1.75), Convert.ToInt32(((Dictionary<string, object>)days["36"])["bill"]));
            var n46 = MacroEconomy.Snapshot(s.State, 46);
            Assert.Equal("normal", n46["climate"]?.ToString());
            Assert.Equal(1.0, Convert.ToDouble(n46["energy_multiplier"]), 4);
        }

        [Fact]
        public void DdosSiegeMitigatedAndUnmitigated()
        {
            var s1 = LiveSaasShift(14, 3000);
            PrepaidContracts.Sign(s1.State, "lead-2-1", "quarter");
            int satStart = Convert.ToInt32(((Dictionary<string, object>)((List<object>)s1.Subscribers["active"])[1])["satisfaction"]);
            int trustStart = s1.Trust;
            Assert.True(CrisisDirector.TriggerCrisis(s1.State, "ddos_siege", 14));
            Assert.True(CrisisDirector.IsActive(s1.State, "ddos_siege"));
            Assert.Equal(3, s1.Queue);
            Assert.Equal(trustStart - 2, s1.Trust);
            s1.Office["day"] = 15;
            CrisisDirector.SyncDay(s1.State, 15);
            Assert.Equal(7, s1.Queue);
            Assert.Equal(trustStart - 6, s1.Trust);
            s1.Office["day"] = 16;
            CrisisDirector.SyncDay(s1.State, 16);
            Assert.Equal(12, s1.Queue);
            Assert.True(Convert.ToInt32(((Dictionary<string, object>)((List<object>)s1.Subscribers["active"])[1])["satisfaction"]) < satStart - 15);
            s1.Office["day"] = 17;
            CrisisDirector.SyncDay(s1.State, 17);
            Assert.False(CrisisDirector.IsActive(s1.State));

            var s2 = LiveSaasShift(14, 3000);
            Assert.True(CrisisDirector.TriggerCrisis(s2.State, "ddos_siege", 14));
            var res = CrisisDirector.ApplyMitigation(s2.State, "emergency_scrub");
            Assert.True(Convert.ToBoolean(res["ok"]));
            Assert.Equal(120, Convert.ToInt32(res["cost"]));
            Assert.True(CrisisDirector.IsActive(s2.State, "ddos_siege"));
            s2.Office["day"] = 15;
            CrisisDirector.SyncDay(s2.State, 15);
            s2.Office["day"] = 16;
            CrisisDirector.SyncDay(s2.State, 16);
            Assert.True(s2.Queue < s1.Queue);
            Assert.True(s2.Trust > s1.Trust);
            s2.Office["day"] = 17;
            CrisisDirector.SyncDay(s2.State, 17);
            Assert.False(CrisisDirector.IsActive(s2.State));
        }

        [Fact]
        public void KeyBurnoutHoldFirmAndRetention()
        {
            var s1 = LiveSaasShift(34, 4000);
            s1.Roster = new List<object> { new List<object> { "dev", 0 } };
            s1.Staff = 1;
            Assert.True(CrisisDirector.TriggerCrisis(s1.State, "key_burnout", 34));
            var active = (Dictionary<string, object>)s1.CrisisDirectorBook["active"];
            Assert.Equal("dev", active["target_id"]?.ToString());
            Assert.Equal(0.80, CrisisDirector.ProductivityMultiplier(s1.State, "dev"), 4);
            var hold = CrisisDirector.ApplyMitigation(s1.State, "hold_firm");
            Assert.True(Convert.ToBoolean(hold["ok"]));
            Assert.Equal(0, Convert.ToInt32(hold["cost"]));
            s1.Office["day"] = 35;
            CrisisDirector.SyncDay(s1.State, 35);
            Assert.True(CrisisDirector.IsActive(s1.State, "key_burnout"));
            s1.Office["day"] = 36;
            CrisisDirector.SyncDay(s1.State, 36);
            Assert.False(CrisisDirector.IsActive(s1.State));
            Assert.DoesNotContain(s1.Employees(), p => p.Count > 0);

            var s2 = LiveSaasShift(34, 4000);
            s2.Roster = new List<object> { new List<object> { "dev", 0 } };
            s2.Staff = 1;
            Assert.True(CrisisDirector.TriggerCrisis(s2.State, "key_burnout", 34));
            var ret = CrisisDirector.ApplyMitigation(s2.State, "retention_package");
            Assert.True(Convert.ToBoolean(ret["ok"]));
            Assert.Equal(140, Convert.ToInt32(ret["cost"]));
            Assert.Equal(1.0, CrisisDirector.ProductivityMultiplier(s2.State, "dev"), 4);
            s2.Office["day"] = 35;
            CrisisDirector.SyncDay(s2.State, 35);
            s2.Office["day"] = 36;
            CrisisDirector.SyncDay(s2.State, 36);
            Assert.False(CrisisDirector.IsActive(s2.State));
            Assert.Single(s2.Employees(), p => p.Count > 0);
        }

        [Fact]
        public void SavesSlotsAndDeterminism()
        {
            string root = Path.Combine(Path.GetTempPath(), "saas_t18_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var s = LiveSaasShift(36, 4000);
                PlaceRack(s);
                SaasSubscribers.OpenDay(s.State);
                MacroEconomy.SyncDay(s.State, 36);
                Assert.True(CrisisDirector.TriggerCrisis(s.State, "ddos_siege", 36));
                Assert.True(Convert.ToBoolean(CrisisDirector.ApplyMitigation(s.State, "emergency_scrub")["ok"]));
                string basePrefix = Path.Combine(root, "chapter");
                Assert.True(ChapterSave.SaveFrom(s.State, basePrefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, basePrefix));
                Assert.Equal("energy_shock", loaded.MacroEconomyBook["climate"]?.ToString());
                Assert.Equal("ddos_siege", ((Dictionary<string, object>)loaded.CrisisDirectorBook["active"])["id"]?.ToString());

                for (int slot = 1; slot <= 3; slot++)
                {
                    Assert.True(SaveSlots.SaveSlot(s.State, slot, root));
                    var slotSim = new Shift();
                    Assert.True(SaveSlots.LoadSlot(slotSim.State, slot, root));
                    Assert.Equal("energy_shock", slotSim.MacroEconomyBook["climate"]?.ToString());
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
