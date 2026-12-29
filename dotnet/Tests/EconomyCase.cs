using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class EconomyCase
    {
        public static readonly int[][] Seats =
        {
            new[] { 2, 5 },
            new[] { 6, 5 },
            new[] { 2, 8 },
            new[] { 8, 8 },
        };

        public static string Setup(Shift s, string[] roles)
        {
            var desk = Hr99Case.Put(s, "desk", new[] { 9, 2 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            var premium = roles.Length == 4;
            for (var i = 0; i < roles.Length; i++)
            {
                Assert.True(s.Recruit(roles[i], premium ? 2 : 0));
                var tier = premium ? 2 : 1;
                var id = Hr99Case.Put(s, "desk", Seats[i], new Dictionary<string, object> { ["tier"] = tier, ["pc_tier"] = tier });
                Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["worker"] = roles[i], ["id"] = id }));
            }
            if (roles.Length == 2)
            {
                Hr99Case.Put(s, "sofa", new[] { 2, 2 });
                Hr99Case.Put(s, "snack", new[] { 6, 2 });
            }
            return desk;
        }

        internal static void AcceptJob(Shift s, int slot = 0)
        {
            if (!ContractBoard.Unlocked(s.State))
            {
                s.Offer(0);
                Assert.True(OfficeClock.Start(s.State, "client"));
            }
            else
            {
                var q = ContractBoard.Offers(s.State)[slot];
                Assert.True(ContractBoard.Accept(s.State, q.GetString("id", "")));
            }
        }

        internal static void Finish(Shift s, string desk)
        {
            var job = s.Office.GetString("job", "");
            var rate = job == "client" || job == "custom" ? 1.15 : 1.0;
            while (!string.IsNullOrEmpty(s.Office.GetString("job", "")) && s.Office.GetDouble("minute", 0.0) < OfficeClock.Close)
            {
                Assert.True(OfficeClock.Advance(s.State, 1.5, true, rate, desk) > 0);
            }
            Assert.Equal("", s.Office.GetString("job", ""));
        }

        public static Dictionary<string, object> RunProfile(string[] roles, int days, bool sparse = false)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = days + 2 };
            s.Cash = 5000;
            s.Founder = new Dictionary<string, object>(Hr99Case.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var desk = Setup(s, roles);
            var opening = 5000;
            var balances = new List<int>();
            var totals = new Dictionary<string, int>();

            for (var n = 1; n <= days; n++)
            {
                var weekday = !CalendarLedger.IsWeekend(n);
                if (weekday && (!sparse || n == 1 || n == 3))
                {
                    AcceptJob(s);
                    Finish(s, desk);
                }
                if (roles.Length == 0 && n == days)
                {
                    Assert.True(OfficeClock.Start(s.State, "product"));
                    Finish(s, desk);
                    s.Activate();
                    s.CapacityDecision(false);
                    Assert.True(OfficeClock.StartNight(s.State, 0, false));
                    OfficeClock.Advance(s.State, 2500, false);
                    Assert.Equal(4, s.Phase);
                    Assert.Equal(1, s.Load);
                }
                else
                {
                    OfficeClock.Advance(s.State, 2000, false);
                    Assert.True(OfficeClock.NextDay(s.State));
                }

                var row = FinanceSummary.Day(s.State, true);
                Assert.Equal(s.Cash - opening, row.GetInt("net", 0));
                Assert.Equal(n, row.GetInt("day", 0));
                foreach (var kv in row.GetDict("entries"))
                    totals[kv.Key] = (totals.TryGetValue(kv.Key, out var cur) ? cur : 0) + System.Convert.ToInt32(kv.Value);
                opening = s.Cash;
                balances.Add(s.Cash);
            }

            return new Dictionary<string, object>
            {
                ["days"] = days,
                ["team"] = roles.Length,
                ["cash"] = s.Cash,
                ["net"] = s.Cash - 5000,
                ["balances"] = balances,
                ["receipts"] = totals,
            };
        }

        [Fact]
        public void SoloFounder_FiveDayProfile_ReconcilesDailyLedger()
        {
            var report = RunProfile(System.Array.Empty<string>(), 5);
            Assert.Equal(5, report.GetInt("days", 0));
            Assert.True(report.GetInt("cash", 0) > 0);
        }
    }
}
