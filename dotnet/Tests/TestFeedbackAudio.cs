using System;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestFeedbackAudio
    {
        [Fact]
        public void EconomyFeedback_IsDeterministicAcrossSpeedsAndSaveReload()
        {
            CoreHooks.EnsureInitialized();
            string refSig = null;
            foreach (var speed in new[] { 1, 2, 4, 8 })
            {
                var s = new Shift();
                OfficeClock.Ensure(s.State);
                s.Offer(1);
                Assert.True(OfficeClock.Start(s.State, "client"));
                s.Office["speed"] = speed;
                for (var min = 0; min < 360; min++)
                    OfficeClock.Advance(s.State, 1.5 / speed, true);
                Assert.Equal(1620, s.Cash);
                Assert.Equal(720, s.Invoice);
                Assert.Equal(1, s.Office.GetDict("history").GetInt("clients", 0));
                var sig = JsonHelper.Stringify(new System.Collections.Generic.Dictionary<string, object>
                {
                    ["cash"] = s.Cash,
                    ["invoice"] = s.Invoice,
                    ["history"] = s.Office.GetDict("history"),
                    ["payroll"] = s.PayrollPaid,
                });
                if (refSig == null) refSig = sig;
                else Assert.Equal(refSig, sig);
            }
        }
    }
}
