using System;
using System.IO;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpening
    {
        [Fact]
        public void OpeningInvoiceBranchAndSaveReload()
        {
            var s = new Shift();
            s.Offer(1);
            for (int i = 0; i < 3; i++) s.Work();
            Assert.Equal(0, s.Invoice);
            Assert.Equal(900, s.Cash);
            Assert.Equal(1, s.Remaining);

            string dir = Path.Combine(Path.GetTempPath(), "saas_opening_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "qa-opening-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var z = new Shift();
                Assert.True(ChapterSave.LoadInto(z.State, prefix));
                z.Work();
                z.Work();
                Assert.Equal(720, z.Invoice);
                Assert.Equal(1620, z.Cash);
                Assert.Equal(4, z.Time);

                z.Cash = 179;
                z.Branch(true);
                Assert.Equal(2, z.Phase);
                Assert.Equal(179, z.Cash);
                Assert.Equal(4, z.Time);
                Assert.Equal(0, z.Sales);

                z.Cash = 180;
                z.Time = 2;
                z.Branch(true);
                z.Branch(false);
                Assert.Equal(180, z.Cash);
                Assert.Equal(2, z.Time);
                Assert.Equal(2, z.Phase);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
