using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class GrowthChartsUiQa
    {
        private static void SeedDays(Shift s, int count)
        {
            var history = new List<object>();
            var cash = 2200;
            var trust = 76;
            var subs = 2;
            for (var d = 1; d <= count; d++)
            {
                var income = 260 + d * 18 + (d % 5 == 0 ? 180 : 0);
                var cost = d % 4 == 0 ? 380 : (210 + (d % 3) * 28);
                if (d == 3 || d == 4 || d == 12 || d == 22 || d == 27)
                    cost = income + 120 + (d % 4) * 35;
                var net = income - cost;
                cash = Math.Max(100, cash + net);
                if (d % 3 == 0) subs++;
                if (d % 6 == 0 && subs > 3) subs--;
                trust = Math.Clamp(trust + (net >= 0 ? 2 : -4), 35, 98);
                history.Add(new Dictionary<string, object>
                {
                    ["day"] = d,
                    ["cash"] = cash,
                    ["income"] = income,
                    ["cost"] = cost,
                    ["net"] = net,
                    ["subscribers"] = subs,
                    ["trust"] = trust,
                });
            }
            s.State["growth_history"] = history;
            s.Office["day"] = count + 1;
            s.Cash = cash;
            s.Trust = trust;
        }

        [Fact]
        public void HistoryRanges_EmptySingleAndThirtyFiveDaysValidate()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.Empty(s.State.GetList("growth_history"));

            SeedDays(s, 1);
            Assert.Single(s.State.GetList("growth_history"));
            Assert.True(GrowthHistory.ValidSave(s.State["growth_history"], s.State));

            SeedDays(s, 35);
            var h = s.State.GetList("growth_history");
            Assert.Equal(35, h.Count);
            Assert.True(GrowthHistory.ValidSave(h, s.State));
            Assert.Equal(15, GrowthHistory.SliceRange(h, "15d").Count);
            Assert.Equal(30, GrowthHistory.SliceRange(h, "30d").Count);
            Assert.Equal(35, GrowthHistory.SliceRange(h, "all").Count);
        }
    }
}
