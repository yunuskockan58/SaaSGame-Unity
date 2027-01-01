using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestProductIdentity
    {
        private static Shift ReadyToLaunch()
        {
            var s = new Shift();
            s.Offer(1);
            for (int i = 0; i < 4; i++) s.Work();
            s.Branch(true);
            return s;
        }

        [Fact]
        public void OldNameShowsUntilThePlayerChoosesOne()
        {
            var s = new Shift();
            Assert.Equal("Randevu", ProductIdentity.Name(s.State, false));
            Assert.Equal("Booking v1.5", ProductIdentity.Fill(s.State, "Booking v1.5"));
            Assert.True(ProductIdentity.Set(s.State, "  Saç   <b>Defteri ", 3, 2, "salon", "small"));
            Assert.Equal("Saç bDefteri", ProductIdentity.Name(s.State, true));
            Assert.Equal("Saç bDefteri v1.5", ProductIdentity.Fill(s.State, "Randevu v1.5"));
            Assert.True(ProductIdentity.Set(s.State, "Booking Pro", 3, 2, "salon", "small"));
            Assert.Equal("Booking Pro v1.5", ProductIdentity.Fill(s.State, "Randevu v1.5"));
        }

        [Fact]
        public void EmptyNameGetsASuggestionAndWrongChoicesAreRefused()
        {
            var s = new Shift();
            Assert.False(ProductIdentity.Set(s.State, "A", ProductIdentity.IconCount, 0, "salon", "small"));
            Assert.False(ProductIdentity.Set(s.State, "A", 0, -1, "salon", "small"));
            Assert.False(ProductIdentity.Set(s.State, "A", 0, 0, "bank", "small"));
            Assert.False(ProductIdentity.Chosen(s.State));
            Assert.True(ProductIdentity.Set(s.State, "   ", 0, 0, "gym", "corporate"));
            Assert.Equal(ProductIdentity.Suggest("gym", 0), ProductIdentity.Name(s.State, false));
            foreach (var theme in ProductIdentity.Themes)
                for (int i = 0; i < 4; i++)
                    Assert.Equal(ProductIdentity.Suggest(theme, i), ProductIdentity.Clean(ProductIdentity.Suggest(theme, i)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void SavesKeepTheIdentityAtEveryStepOfTheGarageLaunch(int step)
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_identity_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "office-");
                var s = ReadyToLaunch();
                Assert.True(ProductIdentity.Set(s.State, "Makasla", 4, 5, "salon", "growing"));
                int cash = s.Cash;
                if (step > 0)
                {
                    s.Activate(true);
                    Assert.NotEmpty(ProductPortfolio.Pending(s.State));
                }
                if (step > 1) s.CapacityDecision(true);
                Assert.Equal(cash + new[] { 0, 250, 290 }[step], s.Cash);
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var back = new Shift();
                Assert.True(ChapterSave.LoadInto(back.State, prefix));
                Assert.Equal("Makasla", ProductIdentity.Name(back.State, false));
                Assert.Equal(new[] { 5, 6, 3 }[step], back.Phase);
                Assert.Equal(step > 0, ProductPortfolio.Pending(back.State).Count > 0);

                back.State[ProductIdentity.Key] = new Dictionary<string, object> { ["name"] = "x" };
                Assert.False(ChapterSave.SaveFrom(back.State, prefix + "bad-"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
