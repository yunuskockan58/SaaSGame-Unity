using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestChapter
    {
        [Fact]
        public void ChapterSave_RoundTripsStateAndHandlesCorruptSlot()
        {
            CoreHooks.EnsureInitialized();
            var basePath = Path.Combine(Path.GetTempPath(), $"saas_ch_{Guid.NewGuid():N}_");
            try
            {
                var a = new Shift();
                a.Offer(1);
                a.Work();
                a.Work();
                Assert.True(ChapterSave.SaveFrom(a.State, basePath));

                var b = new Shift();
                Assert.True(ChapterSave.LoadInto(b.State, basePath));
                Assert.Equal(2, b.Remaining);
                b.Work();
                b.Work();
                b.Work();
                Assert.Equal(1620, b.Cash);

                b.Branch(true);
                b.Activate();
                b.Activate();
                b.CapacityDecision(false);
                b.BuyBackup(1);
                b.BuyBackup(2);
                b.BuyBackup(2);
                b.Hire();
                b.Dispatch(2);
                b.Dispatch(2);
                Assert.Equal(1235, b.Cash);
                Assert.Equal(7, b.Phase);
                Assert.True(ChapterSave.SaveFrom(b.State, basePath));

                var c = new Shift();
                Assert.True(ChapterSave.LoadInto(c.State, basePath));
                Assert.Equal(2, c.PendingMode);
                Assert.Equal(1235, c.Cash);
                c.ResolveNight();
                c.ResolveNight();
                Assert.Equal(2, c.Recovery);
                Assert.Equal(0, c.Lost);

                File.WriteAllText($"{basePath}1.json", "{bad");
                Assert.True(ChapterSave.LoadInto(c.State, basePath));
                Assert.Equal(1, c.Phase);
                Assert.Equal(900, c.Cash);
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
