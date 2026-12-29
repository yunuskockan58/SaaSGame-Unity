using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests.Qa142
{
    public class Month
    {
        private static Shift Replay(Shift s, int slot, string basePath)
        {
            if (slot == 0) Assert.True(ChapterSave.SaveFrom(s.State, SaveSlots.BaseFor(0, basePath)));
            else Assert.True(SaveSlots.SaveSlot(s.State, slot, basePath));
            var z = new Shift();
            Assert.True(SaveSlots.LoadSlot(z.State, slot, basePath));
            Assert.True(Hr99Case.Same(Saas109Case.Signature(s), Saas109Case.Signature(z)));
            Assert.True(Hr99Case.Same(MarketingSales.Opportunity(s.State), MarketingSales.Opportunity(z.State)));
            return z;
        }

        [Fact]
        public void RivalMarathon_OpportunityWindow_IsDeterministicAcrossSpeedsAndSaves()
        {
            CoreHooks.EnsureInitialized();
            var tmpDir = Path.Combine(Path.GetTempPath(), $"saas_rival142_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmpDir);
            try
            {
                string reference = null;
                foreach (var speed in new[] { 1, 8 })
                {
                    var s = new Shift();
                    s.State["company_events"] = new Dictionary<string, object> { ["next"] = 80 };
                    Assert.True(Saas109Case.Start(s, true));
                    Assert.True(SaasSubscribers.SetPolicy(s.State, "premium"));
                    var leads = s.Subscribers.GetList("leads");
                    Assert.NotEmpty(leads);
                    var firstLead = ((Dictionary<string, object>)leads[0]).GetString("id", "");
                    Assert.True(SaasSubscribers.Accept(s.State, firstLead, true));
                    for (var i = 0; i < 6; i++) s.TeamWork(1);

                    var spent = 0;
                    var offers = 0;
                    var outcomes = new List<string>();
                    while (s.Day <= 10)
                    {
                        var d = s.Day;
                        s.Office["speed"] = speed;
                        OfficeClock.Advance(s.State, 60.0 / speed, false);
                        var info = MarketingSales.Opportunity(s.State);
                        if (info.GetBool("enabled", false) && info.GetInt("days", 0) == (info.GetInt("window", 0) % 2 == 1 ? 2 : 1))
                        {
                            var trust = s.Trust;
                            var cash = s.Cash;
                            var window = info.GetInt("window", 0);
                            Assert.True(MarketingSales.Seize(s.State, window));
                            Assert.Equal(Math.Min(trust + 2, 100), s.Trust);
                            Assert.Equal(75, cash - s.Cash);
                            Assert.Equal(75, FinanceSummary.Day(s.State).GetDict("entries").GetInt("marketing_cost", 0));
                            spent += cash - s.Cash;
                            offers += MarketingSales.Snapshot(s.State).GetList("leads").Count;
                            outcomes.Add($"{d}:{info.GetString("outage", "")}");
                            s = Replay(s, d % 4, tmpDir);
                            Assert.False(MarketingSales.Seize(s.State, window));
                        }
                        else if (info.GetBool("claimed", false))
                        {
                            Assert.False(MarketingSales.Seize(s.State, info.GetInt("window", 0)));
                        }

                        if (d < 4) Assert.True(OfficeClock.NextDay(s.State));
                        else
                        {
                            Assert.True(OfficeClock.NextDay(s.State, "saas_continue"));
                            OfficeClock.Advance(s.State, 2000.0 / speed, false);
                            if (OfficeClock.NightInfo(s.State).GetBool("waiting", false))
                            {
                                Assert.True(OfficeClock.AcknowledgeNight(s.State));
                                OfficeClock.Advance(s.State, 2000.0 / speed, false);
                            }
                            Assert.False(s.Office.ContainsKey("night"));
                        }
                        Assert.Equal(d + 1, s.Day);
                    }
                    var sig = JsonHelper.Stringify(new Dictionary<string, object>
                    {
                        ["sig"] = Saas109Case.Signature(s),
                        ["outcomes"] = outcomes,
                        ["spent"] = spent,
                        ["offers"] = offers,
                    });
                    if (reference == null) reference = sig;
                    else Assert.Equal(reference, sig);
                }
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }
    }
}
