using System;
using System.IO;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOpeningUi
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OpeningContractAndProductBranchesDoNotDoublePay(bool product)
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_openui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "ui-");
                var s = new Shift();
                s.Offer(1);
                for (int i = 0; i < 4; i++) s.Work();
                Assert.Equal(1620, s.Cash);
                Assert.Equal(4, s.Time);
                Assert.Equal(720, s.Invoice);
                Assert.Equal(0, s.Sales);

                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, prefix));
                Assert.Equal(720, loaded.Invoice);
                Assert.Equal(1620, loaded.Cash);

                loaded.Branch(product);
                if (product)
                {
                    Assert.Equal(1440, loaded.Cash);
                    Assert.Equal(1, loaded.Time);
                    Assert.Equal(5, loaded.Phase);
                    loaded.Activate();
                    Assert.Equal(250, loaded.Sales);
                    Assert.Equal(1690, loaded.Cash);
                }
                else
                {
                    Assert.Equal(1960, loaded.Cash);
                    Assert.Equal(1, loaded.Time);
                    Assert.Equal(0, loaded.Sales);
                }

                int expected = product ? 1690 : 1960;
                loaded.Activate();
                loaded.Branch(false);
                loaded.Work();
                Assert.Equal(expected, loaded.Cash);
                Assert.Equal(720, loaded.Invoice);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
