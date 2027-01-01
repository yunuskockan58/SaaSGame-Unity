using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestModularRacks
    {
        private static Shift LiveOffice(int cash = 8000)
        {
            var s = new Shift();
            s.Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "RackQA", ["skill"] = 0, ["color"] = 1 };
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = cash;
            s.Trust = 92;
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

        private static string AddRack(Shift s, int x, int y, int tier = 0)
        {
            string id = "i" + Convert.ToInt32(s.Studio["next"]);
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "rack", ["tier"] = tier,
                ["pos"] = new List<object> { x, y }, ["rot"] = 0
            }));
            return id;
        }

        private static int Carried(Shift s) => CloudDatacenter.Snapshot(s.State).GetInt("nominal_capacity", -1);

        private static string Install(Shift s, string rack, string type)
        {
            var a = ModularRacks.InstallModule(s.State, rack, type);
            Assert.True(a.GetBool("ok", false), a.GetString("reason", ""));
            return a.GetDict("data").GetString("module_id", "");
        }

        private static string Modules(Shift s) => JsonHelper.Stringify(s.State.GetDict("modular_racks"));

        /// <summary>Saves, lets the caller change the file as an older game would have written it, and loads it.</summary>
        private static Shift Reload(Shift s, bool old = false)
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_racks_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "s");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                string file = prefix + "0.json";
                var doc = JsonHelper.ParseDict(File.ReadAllText(file));
                Assert.True(doc.GetDict("state").GetBool("rack_servers", false));
                if (old)
                {
                    doc.GetDict("state").Remove("rack_servers");
                    File.WriteAllText(file, JsonHelper.Stringify(doc));
                }
                var back = new Shift();
                Assert.True(ChapterSave.LoadInto(back.State, prefix));
                return back;
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void CustomersAreCarriedByServersNotByTheCabinet()
        {
            var s = LiveOffice(20000);
            string rack = AddRack(s, 8, 2, 1);
            Assert.Equal(0, Carried(s));
            Assert.False(LiveHardware.RackReading(s.State, s.Studio, rack).GetBool("online", true));

            Install(s, rack, "nas_1u");
            Assert.Equal(0, Carried(s));
            string first = Install(s, rack, "server_1u");
            Assert.Equal(1, Carried(s));
            Assert.True(ModularRacks.UpgradeModule(s.State, rack, first, "cpu").GetBool("ok", false));
            Assert.Equal(s.State.GetDict("modular_racks").GetDict("racks").GetDict(rack).GetDict("modules").GetDict(first).GetInt("cpu") / 4, Carried(s));
            int before = Carried(s);
            string second = Install(s, rack, "server_2u");
            Assert.Equal(before + 3, Carried(s));
            Install(s, rack, "server_2u");
            Assert.Equal(6, Carried(s));

            Assert.True(ModularRacks.SetModulePower(s.State, rack, second, false));
            Assert.Equal(before + 3, Carried(s));
            Assert.True(ModularRacks.SetModulePower(s.State, rack, second, true));
            Assert.True(ModularRacks.SetModuleFault(s.State, rack, second, true));
            Assert.Equal(before + 3, Carried(s));
            Assert.Equal(before + 3, Carried(Reload(s)));
        }

        [Fact]
        public void OnlySavesFromBeforeServersCarriedCustomersAreStocked()
        {
            var s = LiveOffice(20000);
            AddRack(s, 8, 2, 0);
            AddRack(s, 9, 2, 1);
            int cash = s.Cash;
            Assert.Equal(0, Carried(Reload(s)));

            var old = Reload(s, true);
            Assert.Equal(9, Carried(old));
            Assert.Equal(cash, old.Cash);
            string once = Modules(old);
            Assert.Equal(once, Modules(Reload(old)));
        }

        [Fact]
        public void TakenOverCompanyStartsWithAServerInItsCabinet()
        {
            var s = new Shift();
            Assert.True(StartingScenarios.Start(s.State, Hr99Case.Profile, "turnaround"));
            Assert.Equal(3, Carried(s));
            Assert.Equal(3, Carried(Reload(s)));
        }

        [Fact]
        public void NewerServersUsingLessPowerDoNotBreakTheSave()
        {
            var s = LiveOffice(20000);
            string rack = AddRack(s, 8, 2, 1);
            string id = Install(s, rack, "server_2u");
            s.State.GetDict("modular_racks").GetDict("racks").GetDict(rack).GetDict("modules").GetDict(id)["gen"] = "gen3";
            OfficeClock.Advance(s.State, 30.0, false);
            var gear = CloudDatacenter.Row(s.State).GetDict("equipment");
            Assert.True(gear.ContainsKey(rack));
            Assert.True(Convert.ToInt32(gear.GetList(rack)[0]) < 5);
            Assert.Equal(3, Carried(Reload(s)));
        }

        [Fact]
        public void USlotsModulesAndRefunds()
        {
            var s = LiveOffice(10000);
            string rSmall = AddRack(s, 8, 2, 0);
            string rBig = AddRack(s, 9, 2, 1);

            var a = ModularRacks.InstallModule(s.State, rSmall, "server_2u");
            Assert.True(Convert.ToBoolean(a["ok"]));
            Assert.Equal(0, Convert.ToInt32(((Dictionary<string, object>)a["data"])["slot"]));
            var b = ModularRacks.InstallModule(s.State, rSmall, "nas_1u");
            Assert.True(Convert.ToBoolean(b["ok"]));
            Assert.Equal(2, Convert.ToInt32(((Dictionary<string, object>)b["data"])["slot"]));
            var c = ModularRacks.InstallModule(s.State, rSmall, "ups_2u");
            Assert.False(Convert.ToBoolean(c["ok"]));
            Assert.Equal("no_u_space", c["reason"]?.ToString());
            var d = ModularRacks.InstallModule(s.State, rSmall, "switch_1u");
            Assert.True(Convert.ToBoolean(d["ok"]));
            Assert.Equal(3, Convert.ToInt32(((Dictionary<string, object>)d["data"])["slot"]));
            var e = ModularRacks.InstallModule(s.State, rSmall, "server_1u");
            Assert.False(Convert.ToBoolean(e["ok"]));
            Assert.Equal("no_u_space", e["reason"]?.ToString());

            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "server_2u")["ok"]));
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "server_2u")["ok"]));
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "ups_2u")["ok"]));
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "nas_1u")["ok"]));
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "switch_1u")["ok"]));
            Assert.False(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rBig, "server_1u")["ok"]));

            int cashBefore = s.Cash;
            string modId = ((Dictionary<string, object>)d["data"])["module_id"].ToString();
            var rem = ModularRacks.RemoveModule(s.State, rSmall, modId);
            Assert.True(Convert.ToBoolean(rem["ok"]));
            Assert.Equal(cashBefore + Convert.ToInt32(((Dictionary<string, object>)rem["data"])["refund"]), s.Cash);
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, rSmall, "server_1u")["ok"]));
        }

        [Fact]
        public void CabinetStartsEmptyAndHoldsOnlyWhatIsInstalled()
        {
            var s = LiveOffice(10000);
            string rid = AddRack(s, 9, 2, 1);
            string other = AddRack(s, 8, 2, 0);
            var before = ModularRacks.Snapshot(s.State);
            Assert.Equal(2, before.GetList("racks").Count);
            Assert.Equal(12, before.GetDict("totals").GetInt("max_u"));
            Assert.Equal(0, before.GetDict("totals").GetInt("used_u"));
            Assert.False(ModularRacks.IsActive(s.State));

            var put = ModularRacks.InstallModule(s.State, rid, "server_1u");
            Assert.True(put.GetBool("ok", false));
            var book = s.ModularRacksBook.GetDict("racks");
            Assert.Single(book);
            Assert.Single(book.GetDict(rid).GetDict("modules"));
            Assert.Equal(1, ModularRacks.FilledU(s.State, rid));
            Assert.Equal(0, ModularRacks.FilledU(s.State, other));
            Assert.Equal(2, ModularRacks.Snapshot(s.State).GetList("racks").Count);
            Assert.True(ModularRacks.ValidSave(s.ModularRacksBook, s.State));
        }

        [Fact]
        public void FilledCabinetCannotLeaveAndAnEmptiedOneKeepsTheSaveValid()
        {
            var s = LiveOffice(10000);
            string rid = AddRack(s, 9, 2, 1);
            string mid = ModularRacks.InstallModule(s.State, rid, "server_1u").GetDict("data").GetString("module_id", "");
            foreach (var op in new[] { "store", "remove" })
            {
                var order = new Dictionary<string, object> { ["op"] = op, ["id"] = rid };
                Assert.Equal("rack_filled", s.StudioReason(order));
                Assert.False(s.StudioAction(order));
            }
            Assert.True(ModularRacks.RemoveModule(s.State, rid, mid).GetBool("ok", false));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "remove", ["id"] = rid }));
            Assert.Empty(s.ModularRacksBook.GetDict("racks"));
            Assert.True(ModularRacks.ValidSave(s.ModularRacksBook, s.State));
        }

        [Fact]
        public void UpgradesAndHardwareCaps()
        {
            var s = LiveOffice(15000);
            string rid = AddRack(s, 9, 2, 1);
            string m1 = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, rid, "server_1u")["data"])["module_id"].ToString();
            string m2 = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, rid, "server_2u")["data"])["module_id"].ToString();
            string mn = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, rid, "nas_1u")["data"])["module_id"].ToString();

            Assert.Equal(8, Convert.ToInt32(((Dictionary<string, object>)ModularRacks.UpgradeModule(s.State, rid, m1, "cpu")["data"])["value"]));
            Assert.Equal(12, Convert.ToInt32(((Dictionary<string, object>)ModularRacks.UpgradeModule(s.State, rid, m1, "cpu")["data"])["value"]));
            Assert.Equal("max_capacity", ModularRacks.UpgradeModule(s.State, rid, m1, "cpu")["reason"]?.ToString());
            Assert.Equal("unsupported", ModularRacks.UpgradeModule(s.State, rid, m1, "tb")["reason"]?.ToString());

            foreach (int exp in new[] { 17, 22, 27, 32 })
                Assert.Equal(exp, Convert.ToInt32(((Dictionary<string, object>)ModularRacks.UpgradeModule(s.State, rid, m2, "cpu")["data"])["value"]));
            Assert.Equal("max_capacity", ModularRacks.UpgradeModule(s.State, rid, m2, "cpu")["reason"]?.ToString());

            foreach (int exp in new[] { 8, 12, 16 })
                Assert.Equal(exp, Convert.ToInt32(((Dictionary<string, object>)ModularRacks.UpgradeModule(s.State, rid, mn, "tb")["data"])["value"]));
            Assert.Equal("max_capacity", ModularRacks.UpgradeModule(s.State, rid, mn, "tb")["reason"]?.ToString());
        }

        [Fact]
        public void AssignmentIsolationAndMigrationRoundtrip()
        {
            var s = LiveOffice(15000);
            string r1 = AddRack(s, 8, 2, 1);
            string r2 = AddRack(s, 9, 2, 1);
            string s1 = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, r1, "server_1u")["data"])["module_id"].ToString();
            string s2 = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, r2, "server_2u")["data"])["module_id"].ToString();
            string n1 = ((Dictionary<string, object>)ModularRacks.InstallModule(s.State, r1, "nas_1u")["data"])["module_id"].ToString();
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, r2, "ups_2u")["ok"]));
            Assert.True(Convert.ToBoolean(ModularRacks.InstallModule(s.State, r2, "switch_1u")["ok"]));

            var ap = ModularRacks.AutoAssign(s.State, "payshield");
            Assert.True(Convert.ToBoolean(ap["ok"]));
            Assert.Equal(r2, ((Dictionary<string, object>)ap["data"])["rack_id"]?.ToString());
            Assert.Equal(s2, ((Dictionary<string, object>)ap["data"])["module_id"]?.ToString());

            Assert.True(Convert.ToBoolean(ModularRacks.MoveService(s.State, "booking", r1, s1)["ok"]));
            Assert.Equal("ram", ModularRacks.MoveService(s.State, "managed_db", r1, s1)["reason"]?.ToString());
            Assert.Equal("cpu", ModularRacks.MoveService(s.State, "logpulse", r1, s1)["reason"]?.ToString());
            Assert.Equal("storage", ModularRacks.AutoAssign(s.State, "cloudvault")["reason"]?.ToString());

            Assert.True(ModularRacks.SetModuleFault(s.State, r1, s1, true));
            Assert.False(Convert.ToBoolean(ModularRacks.ServiceHealth(s.State, "booking")["healthy"]));
            Assert.True(Convert.ToBoolean(ModularRacks.ServiceHealth(s.State, "payshield")["healthy"]));
            Assert.Equal("fault", ModularRacks.MoveService(s.State, "cloudvault", r1, s1)["reason"]?.ToString());

            Assert.Equal(1, ModularRacks.FleetSwitchBonus(s.State));
            Assert.Equal(0.5, ModularRacks.OutageMitigation(s.State), 4);
            Assert.True(Convert.ToBoolean(ModularRacks.InstallNoc(s.State)["ok"]));
            Assert.False(Convert.ToBoolean(ModularRacks.InstallNoc(s.State)["ok"]));

            string dir = Path.Combine(Path.GetTempPath(), "saas_t06_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "qs");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                Assert.Equal(JsonHelper.Stringify(s.ModularRacksBook), JsonHelper.Stringify(loaded.ModularRacksBook));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
