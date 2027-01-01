using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class FreeformWalledBaseline
    {
        [Fact]
        public void WalledRoom_EightDaySimulation_RunsDeterministically()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 80 };

            Assert.True(Saas109Case.Start(s, two: true));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "room",
                ["rect"] = new List<object> { 1, 1, 3, 3 },
            }));
            Assert.NotEqual("", Hr99Case.Put(s, "rack", new[] { 1, 2 }));
            ModularRacks.StockOldCabinets(s.State);
            Assert.NotEqual("", Hr99Case.Put(s, "ac", new[] { 1, 3 }));

            for (var i = 0; i < 3; i++) s.TeamWork(1);
            Assert.True(ManagedServices.SetMode(s.State, "licensed"));
            var leads = ManagedServices.Snapshot(s.State).GetList("leads");
            Assert.NotEmpty(leads);
            var leadId = ((Dictionary<string, object>)leads[0]).GetString("id", "");
            Assert.True(ManagedServices.Accept(s.State, leadId));
            Assert.True(ManagedServices.SetSla(s.State, leadId, true));

            var tmpPrefix = Path.Combine(Path.GetTempPath(), $"saas_room130_{System.Guid.NewGuid():N}");
            try
            {
                Assert.True(ChapterSave.SaveFrom(s.State, tmpPrefix));
                var rawDisk = File.ReadAllText($"{tmpPrefix}0.json");
                Assert.Contains("managed", rawDisk);
                var parsed = JsonHelper.ParseDict(rawDisk);
                var reloaded = new Shift(parsed.GetDict("state"));
                Assert.NotNull(reloaded.State);

                for (var i = 0; i < 8; i++)
                {
                    var d = reloaded.Day;
                    while (reloaded.Queue > 0 && reloaded.Time > 0) reloaded.TeamWork(0);
                    OfficeClock.Advance(reloaded.State, 810.0, false);
                    var h = CloudDatacenter.Snapshot(reloaded.State);
                    Assert.Equal(1, h.GetInt("racks", 0));
                    Assert.Equal(1, h.GetInt("ac", 0));
                    Assert.Equal(3, h.GetInt("nominal_capacity", 0));

                    if (d < 4)
                    {
                        Assert.True(OfficeClock.NextDay(reloaded.State));
                    }
                    else
                    {
                        Assert.True(OfficeClock.NextDay(reloaded.State, "saas_continue", 1));
                        OfficeClock.Advance(reloaded.State, 2200, false);
                        if (OfficeClock.NightInfo(reloaded.State).GetBool("waiting", false))
                        {
                            Assert.True(OfficeClock.AcknowledgeNight(reloaded.State));
                            OfficeClock.Advance(reloaded.State, 2200, false);
                        }
                    }
                    Assert.Equal(d + 1, reloaded.Day);
                    Assert.Equal(8, reloaded.Phase);
                }
            }
            finally
            {
                for (var slot = 0; slot < 2; slot++)
                {
                    var f = $"{tmpPrefix}{slot}.json";
                    if (File.Exists(f)) File.Delete(f);
                }
            }
        }
    }
}
