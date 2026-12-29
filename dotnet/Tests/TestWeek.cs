using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestWeek
    {
        private static Dictionary<string, object> Strategy(int kind, int[] jobs)
        {
            var w = OperationsCycle.WeekInitial(kind, 5, 3, 2, false, false, 1800);
            for (int day = 0; day < 5; day++)
            {
                foreach (int task in jobs)
                    while (OperationsCycle.WeekApply(w, task)) { }
                Assert.True(OperationsCycle.WeekApply(w, 8));
            }
            return w;
        }

        [Fact]
        public void WeeklyStrategiesValidationAndWorkerActions()
        {
            var service = new[] { 3, 0, 1, 2 };
            var product = new[] { 2, 1, 3, 0 };
            var highA = Strategy(0, service);
            var highB = Strategy(0, product);
            var lowA = Strategy(1, service);
            var lowB = Strategy(1, product);

            Assert.True(highA.GetInt("cash") > highB.GetInt("cash"));
            Assert.Equal(750, highA.GetInt("renewal_paid"));
            Assert.True(lowB.GetInt("cash") > lowA.GetInt("cash"));
            Assert.Equal(680, lowB.GetInt("product_paid"));
            Assert.True(OperationsCycle.WeekValid(highA, 22, highA.GetInt("cash"), 5, false, false));

            var worker = OperationsCycle.WeekInitial(1, 5, 4, 2, true, true, 1500);
            Assert.True(OperationsCycle.WeekApply(worker, 4));
            Assert.Equal(0, worker.GetInt("queue"));
            Assert.Equal(4, worker.GetInt("hours"));
            Assert.True(OperationsCycle.WeekApply(worker, 6));
            Assert.Equal(3, worker.GetInt("release"));
            Assert.False(OperationsCycle.WeekApply(worker, 6));
            Assert.True(OperationsCycle.WeekApply(worker, 8));
            Assert.Equal(245, worker.GetInt("wages"));
            Assert.Equal(1255, worker.GetInt("cash"));
        }
    }
}
