using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ProductStudioUiQa
    {
        [Fact]
        public void QaPolish_ValidatesWeightsRunsTwoWorkdaysAndLaunchesScore91()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 2500 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Trust = 85;
            s.Capacity = 4;
            s.Load = 2;
            s.Sales = 410;
            s.Invoice = 480;
            s.Backup = 2;
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            s.Subscribers = new Dictionary<string, object>();
            SaasSubscribers.Ensure(s.State);
            s.Subscribers["opened_day"] = 2;

            var weights = ProductStudio.IdealWeights("booking");
            var features = new List<object> { "mobile_ui", "two_factor", "live_reports" };
            var preview = ProductStudio.Preview("booking", weights, features);
            Assert.True(preview.GetBool("valid", false));
            Assert.Equal(91, preview.GetDict("polish").GetInt("score", 0));

            Assert.True(ProductStudio.Launch(s.State, "polish", "booking", weights, features).GetBool("ok", false));
            Assert.True(ProductStudio.HasPendingQa(s.State));
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.True(ProductStudio.HasPendingQa(s.State));
            Assert.True(OfficeClock.NextDay(s.State));
            Assert.False(ProductStudio.HasPendingQa(s.State));
            Assert.Equal(91, ProductStudio.Snapshot(s.State).GetDict("latest").GetInt("score", 0));
        }
    }
}
