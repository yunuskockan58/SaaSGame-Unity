using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestCompanyStart
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void StartsOnceWithFiveThousandAndSurvivesSaving(bool emptyLot)
        {
            CoreHooks.EnsureInitialized();
            string dir = Path.Combine(Path.GetTempPath(), "saas_start_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                bool Begin(Shift x) => emptyLot ? CompanyStart.StartEmptyLot(x.State, Hr99Case.Profile) : CompanyStart.Start(x.State, Hr99Case.Profile);
                var s = new Shift();
                Assert.False(CompanyStart.Start(s.State, new Dictionary<string, object>()));
                Assert.True(Begin(s));
                Assert.False(Begin(s));
                OfficeClock.Ensure(s.State);
                s.EnsureLayoutScope();
                Assert.Equal(5000, s.Cash);

                Assert.True(SaveSlots.SaveSlot(s.State, 1, dir));
                Assert.Equal("healthy", SaveSlots.Inspect(1, dir).GetString("status", ""));
                var loaded = new Shift();
                Assert.True(SaveSlots.LoadSlot(loaded.State, 1, dir));
                Assert.Equal(5000, loaded.Cash);
                Assert.Equal(emptyLot, loaded.Studio.GetBool("empty_lot", false));
                Assert.Equal("Kuzey", loaded.Founder.GetString("company", ""));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
