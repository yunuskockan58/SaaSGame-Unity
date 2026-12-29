using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class StartingScenariosUiQa
    {
        [Fact]
        public void Scenarios_GarageTurnaroundAndAccelerator_InitializeAndResolveWinAndTimeout()
        {
            CoreHooks.EnsureInitialized();
            var garage = new Shift();
            Assert.True(StartingScenarios.Start(garage.State, Hr99Case.Profile, "garage"));
            Assert.Equal(5000, garage.Cash);

            var turnaround = new Shift();
            Assert.True(StartingScenarios.Start(turnaround.State, Hr99Case.Profile, "turnaround"));
            Assert.Equal("turnaround", StartingScenarios.Identity(turnaround.State));
            Assert.Equal(2200, turnaround.Cash);
            Assert.Equal(3, turnaround.Load);
            Assert.Equal(8, turnaround.Queue);

            Hr99Case.Put(turnaround, "ac", new[] { 9, 3 }, new Dictionary<string, object> { ["tier"] = 1 });
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 8; j++) turnaround.TeamWork(0);
                Assert.True(i < 3 ? OfficeClock.NextDay(turnaround.State) : OfficeClock.NextDay(turnaround.State, "saas_continue", 1));
            }
            Assert.True(StartingScenarios.Pending(turnaround.State));
            Assert.Equal("win", turnaround.State.GetDict("scenario").GetDict("result").GetString("status", ""));
            Assert.True(StartingScenarios.Acknowledge(turnaround.State));
            Assert.True(turnaround.State.GetDict("scenario").GetBool("acknowledged", false));

            var accel = new Shift();
            Assert.True(StartingScenarios.Start(accel.State, Hr99Case.Profile, "accelerator"));
            Assert.Equal(12000, accel.Cash);
            for (var i = 0; i < 20; i++) Assert.True(OfficeClock.NextDay(accel.State));
            Assert.True(StartingScenarios.Pending(accel.State));
            Assert.Equal("timeout", accel.State.GetDict("scenario").GetDict("result").GetString("status", ""));
            Assert.True(StartingScenarios.Acknowledge(accel.State));
            Assert.Equal(21, accel.Office.GetInt("day", 0));
        }
    }
}
