using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestOfficeSave
    {
        [Fact]
        public void OfficeProgressionSaveAndReloadRoundtrip()
        {
            string dir = Path.Combine(Path.GetTempPath(), "saas_officesave_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "office-");
                var s = new Shift();
                s.Offer(1);
                for (int i = 0; i < 4; i++) s.Work();
                s.Branch(false);
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var z = new Shift();
                Assert.True(ChapterSave.LoadInto(z.State, prefix));
                Assert.Empty(z.Office);

                z.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 8 };
                Assert.True(OfficeClock.NextDay(z.State));
                Assert.Equal(1960, z.Cash);
                z.Offer(0);
                Assert.True(OfficeClock.Start(z.State, "client"));
                OfficeClock.Advance(z.State, 270, true);
                Assert.True(OfficeClock.Start(z.State, "custom"));
                OfficeClock.Advance(z.State, 360, true);
                Assert.True(OfficeClock.NextDay(z.State));
                Assert.Equal(3, Convert.ToInt32(z.Office["day"]));
                Assert.Equal(2780, z.Cash);

                z.Offer(1);
                Assert.True(OfficeClock.Start(z.State, "client"));
                OfficeClock.Advance(z.State, 449.25, true);
                Assert.Equal(1, z.Phase);
                Assert.Equal(0.5, OfficeClock.Left(z.State), 2);
                Assert.True(ChapterSave.SaveFrom(z.State, prefix));
                Assert.True(ChapterSave.LoadInto(s.State, prefix));
                OfficeClock.Advance(s.State, 0.75, true);
                OfficeClock.Advance(s.State, 0.75, true);
                Assert.Equal(3500, s.Cash);
                var hist = (Dictionary<string, object>)s.Office["history"];
                Assert.Equal(2600, Convert.ToInt32(hist["revenue"]));

                Assert.True(OfficeClock.Start(s.State, "product"));
                OfficeClock.Advance(s.State, 270, true);
                Assert.Equal(5, s.Phase);
                Assert.Equal(3320, s.Cash);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
