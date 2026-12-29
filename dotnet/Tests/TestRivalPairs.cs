using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestRivalPairs
    {
        [Fact]
        public void RivalForecastReflectsBackupAndRoomRequirements()
        {
            var noArchive = RivalRenewal.Begin(2000, 0, 0, true, 5, 0, "clinic", false, false);
            var backed = RivalRenewal.Begin(2000, 0, 2, true, 5, 0, "clinic", false, false);
            Assert.Equal(3, RivalRenewal.Forecast(noArchive, 1).GetInt("lost", -1));
            Assert.Equal(0, RivalRenewal.Forecast(backed, 1).GetInt("lost", -1));
            Assert.Equal(
                RivalRenewal.Forecast(noArchive, 1).GetInt("downtime", -1),
                RivalRenewal.Forecast(backed, 1).GetInt("downtime", -2));

            var noRoom = RivalRenewal.Begin(2000, 0, 2, false, 5, 0, "clinic", false, false);
            Assert.True(RivalRenewal.Apply(noRoom, 1));
            Assert.False(RivalRenewal.Apply(noRoom, 3));
            Assert.Equal(2000, noRoom.GetInt("cash", -1));
        }
    }
}
