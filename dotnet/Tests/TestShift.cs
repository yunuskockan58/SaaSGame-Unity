using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestShift
    {
        [Fact]
        public void ShiftCoreBranchAndNightChoicesMatchExactValues()
        {
            for (int choice = 0; choice < 3; choice++)
            {
                var s = new Shift();
                s.Offer(1);
                for (int i = 0; i < 4; i++) s.Work();
                Assert.Equal(1620, s.Cash);
                Assert.Equal(4, s.Time);
                s.Branch(true);
                Assert.Equal(0, s.Sales);
                Assert.Equal(5, s.Phase);
                s.Activate();
                Assert.Equal(250, s.Sales);
                Assert.Equal(1, s.Load);
                s.CapacityDecision(false);
                if (choice == 2) s.Hire();
                s.Night(choice);
                int expectedResponse = new[] { 9, 2, 1 }[choice];
                Assert.Equal(expectedResponse, s.Response);
                Assert.Equal(expectedResponse + 2, s.Recovery);
                Assert.Equal(choice == 1 ? 6 : 8, s.Time);
                Assert.Equal(choice == 2 ? 1380 : 1690, s.Cash);
            }

            var calm = new Shift();
            calm.Offer(0);
            for (int i = 0; i < 3; i++) calm.Work();
            calm.Branch(true);
            calm.Activate();
            calm.CapacityDecision(true);
            Assert.Equal(2, calm.Capacity);
            Assert.Equal(410, calm.Sales);
            calm.Night(1, false);
            Assert.Equal(0, calm.Response);
            Assert.Equal(8, calm.Time);
            Assert.Equal(100, calm.Trust);

            var contractor = new Shift();
            contractor.Offer(0);
            for (int i = 0; i < 3; i++) contractor.Work();
            contractor.Branch(false);
            contractor.Night(0);
            Assert.Equal(1720, contractor.Cash);
            Assert.Equal(0, contractor.Response);
        }
    }
}
