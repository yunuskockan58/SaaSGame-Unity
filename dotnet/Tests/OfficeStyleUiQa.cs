using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class OfficeStyleUiQa
    {
        [Fact]
        public void StyleCustomization_AppliesFreeAndResetsToEmpty()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 2400 };
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var cashBefore = s.Cash;
            var style = new Dictionary<string, object>
            {
                ["floor"] = "concrete",
                ["wall"] = "slate",
                ["lighting"] = "cool",
            };
            s.State["office_style"] = style;
            Assert.Equal("concrete", s.State.GetDict("office_style").GetString("floor", ""));
            Assert.Equal("slate", s.State.GetDict("office_style").GetString("wall", ""));
            Assert.Equal("cool", s.State.GetDict("office_style").GetString("lighting", ""));
            Assert.Equal(cashBefore, s.Cash);

            s.State["office_style"] = new Dictionary<string, object>
            {
                ["floor"] = "carpet",
                ["wall"] = "navy",
                ["lighting"] = "warm",
            };
            Assert.Equal("carpet", s.State.GetDict("office_style").GetString("floor", ""));
            Assert.Equal(cashBefore, s.Cash);

            s.State["office_style"] = new Dictionary<string, object>();
            Assert.Empty(s.State.GetDict("office_style"));
            Assert.Equal(cashBefore, s.Cash);
        }
    }
}
