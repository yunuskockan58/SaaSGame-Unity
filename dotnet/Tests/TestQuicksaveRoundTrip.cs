using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestQuicksaveRoundTrip
    {
        private static Shift EmptyLotShift()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Ada", ["company"] = "SaveQA", ["skill"] = 1, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = 4235,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            return s;
        }

        [Fact]
        public void SavedPoint_AcceptsWholeEmptyLotButKeepsClassicStudioBounds()
        {
            var lot = new Dictionary<string, object> { ["empty_lot"] = true };
            var studio = new Dictionary<string, object>();
            var end = StudioLayout.EMPTY_LOT_RECT.End;
            var corner = StudioLayout.Ground(new System.Numerics.Vector2(end.X, end.Y));

            Assert.True(StudioNavigation.SavedPoint(lot, corner.X, corner.Z));
            Assert.True(StudioNavigation.SavedPoint(lot, 5.0, 5.0));
            Assert.False(StudioNavigation.SavedPoint(lot, corner.X + 5.0, corner.Z));
            Assert.False(StudioNavigation.SavedPoint(lot, double.NaN, 0.0));

            Assert.True(StudioNavigation.SavedPoint(studio, 0.0, 2.64));
            Assert.False(StudioNavigation.SavedPoint(studio, 5.0, 5.0));
            Assert.False(StudioNavigation.SavedPoint(studio, corner.X, corner.Z));
        }

        [Fact]
        public void SaveFrom_CreatesMissingFolderAndRoundTrips()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"saas_quick_{Guid.NewGuid():N}");
            try
            {
                var s = EmptyLotShift();
                Assert.False(Directory.Exists(dir));
                Assert.True(ChapterSave.SaveFrom(s.State, SaveSlots.BaseFor(0, dir)));
                Assert.Equal("healthy", SaveSlots.Inspect(0, dir).GetString("status", ""));
                s.Cash -= 100;
                Assert.True(ChapterSave.LoadInto(s.State, SaveSlots.BaseFor(0, dir)));
                Assert.Equal(4235, s.Cash);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void SaveFrom_RefusesUnreadableStateAndKeepsPreviousGenerations()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"saas_quick_{Guid.NewGuid():N}");
            try
            {
                var s = EmptyLotShift();
                var basePath = SaveSlots.BaseFor(0, dir);
                Assert.True(ChapterSave.SaveFrom(s.State, basePath));
                s.State["trust"] = 500; // out of range: ReadPath rejects it
                Assert.False(ChapterSave.SaveFrom(s.State, basePath));
                Assert.False(ChapterSave.SaveFrom(s.State, basePath));
                Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
                Assert.True(ChapterSave.LoadInto(s.State, basePath));
                Assert.Equal(4235, s.Cash);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void DefaultPaths_QuickSaveAndSlotZeroShareOneLocation()
        {
            Assert.Equal(ChapterSave.DefaultPath, SaveSlots.BaseFor(0));
        }
    }
}
