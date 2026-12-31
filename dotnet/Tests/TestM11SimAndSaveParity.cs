using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestM11SimAndSaveParity
    {
        private static Shift FreshShift(int cash = 5000)
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift
            {
                Founder = new Dictionary<string, object> { ["name"] = "Deniz", ["company"] = "M11QA", ["skill"] = 0, ["color"] = 1 },
                Studio = StudioLayout.Seed(),
                Cash = cash,
            };
            s.Studio["open_floor"] = true;
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);
            return s;
        }

        private static int FindYearEndDay(int year)
        {
            var d = Math.Max(1, (year - 2027) * 365 + 355);
            while (CalendarLedger.Date(d)["year"] < year) d++;
            while (CalendarLedger.Date(d)["year"] == year) d++;
            return d - 1;
        }

        [Fact]
        public void AnnualReport_CalcTaxMatchesGodotRoundHalfAwayFromZero()
        {
            Assert.Equal(5, AnnualReport.CalcTax(30));   // 30 * 0.15 = 4.5 -> 5
            Assert.Equal(8, AnnualReport.CalcTax(50));   // 50 * 0.15 = 7.5 -> 8
            Assert.Equal(16, AnnualReport.CalcTax(105)); // 105 * 0.15 = 15.75 -> 16
            Assert.Equal(0, AnnualReport.CalcTax(0));
            Assert.Equal(0, AnnualReport.CalcTax(-10));
        }

        [Fact]
        public void AnnualReport_ValidSaveRejectsTamperedTaxDaysAndIncomeKeys()
        {
            var end2027 = FindYearEndDay(2027);
            var s = FreshShift(2000);
            s.Office["day"] = end2027 + 1;
            s.State["cash_days"] = new Dictionary<string, object>
            {
                ["previous"] = new Dictionary<string, object> { ["consulting"] = 1000, ["payroll"] = 200 },
                ["today"] = new Dictionary<string, object>(),
            };
            var r = AnnualReport.RecordDayClose(s.State, end2027, end2027 + 1);
            Assert.Equal(120, r.GetInt("tax", 0));
            Assert.True(AnnualReport.ValidSave(s.State["annual_report"], s.State));

            var tamperedDays = JsonHelper.ParseDict(JsonHelper.Stringify(s.State["annual_report"]));
            tamperedDays.GetDict("tax_days")[(end2027 + 1).ToString()] = 121;
            Assert.False(AnnualReport.ValidSave(tamperedDays, s.State));

            var tamperedIncome = JsonHelper.ParseDict(JsonHelper.Stringify(s.State["annual_report"]));
            tamperedIncome.GetDict("by_income_key")["bogus_income"] = 10;
            Assert.False(AnnualReport.ValidSave(tamperedIncome, s.State));

            var tamperedPending = JsonHelper.ParseDict(JsonHelper.Stringify(s.State["annual_report"]));
            tamperedPending["pending_card"] = 2026;
            Assert.False(AnnualReport.ValidSave(tamperedPending, s.State));
        }

        [Fact]
        public void ChapterSave_OutcomeShownDoesNotMutateLiveStateAndLoadNormalizesData()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"saas_m11_{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            try
            {
                var basePath = Path.Combine(dir, "ch");
                var s = new Shift();
                Assert.True(StartingScenarios.Start(s.State, Hr99Case.Profile, "turnaround"));
                s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9999 };
                s.EnsureLayoutScope();
                OfficeClock.Ensure(s.State);
                // Meet turnaround win metrics so StartingScenarios.Evaluate produces a valid scenario result
                s.Trust = 85;
                s.Cash = 3000;
                Assert.True(StartingScenarios.Evaluate(s.State));
                s.State["growth_history"] = new List<object>
                {
                    new Dictionary<string, object>
                    {
                        ["day"] = 1, ["cash"] = 3000, ["income"] = 500, ["cost"] = 100,
                        ["net"] = 400, ["subscribers"] = 3, ["trust"] = 85,
                    },
                };

                Assert.True(ChapterSave.SaveFrom(s.State, basePath, false, true));
                Assert.False(s.State.GetDict("scenario").ContainsKey("acknowledged"));

                var loaded = new Shift();
                Assert.True(ChapterSave.LoadInto(loaded.State, basePath));
                Assert.True(loaded.State.GetDict("scenario").GetBool("acknowledged", false));
                Assert.Single(loaded.State.GetList("growth_history"));
                Assert.True(loaded.State.ContainsKey("milestones"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ChapterSave_RejectsTamperedCashDaysPhaseInvariantsAndEntitlements()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"saas_m11_val_{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            try
            {
                var basePath = Path.Combine(dir, "ch");
                var s = FreshShift(3000);
                Assert.True(ChapterSave.SaveFrom(s.State, basePath));

                var validEnvelope = ChapterSave.ReadSlot(basePath, 0);
                Assert.NotEmpty(validEnvelope);

                bool CheckBad(Action<Dictionary<string, object>> mutate)
                {
                    var clone = JsonHelper.ParseDict(JsonHelper.Stringify(validEnvelope));
                    mutate(clone.GetDict("state"));
                    var p = Path.Combine(dir, "bad.json");
                    File.WriteAllText(p, JsonHelper.Stringify(clone));
                    return ChapterSave.ReadPath(p).Count == 0;
                }

                // Forged cash_days without subsystem backing
                Assert.True(CheckBad(st => st["cash_days"] = new Dictionary<string, object>
                {
                    ["today"] = new Dictionary<string, object> { ["tax_cost"] = 50 },
                    ["previous"] = new Dictionary<string, object>(),
                }));
                Assert.True(CheckBad(st => st["cash_days"] = new Dictionary<string, object>
                {
                    ["today"] = new Dictionary<string, object> { ["loan_disbursement"] = 500 },
                    ["previous"] = new Dictionary<string, object>(),
                }));
                Assert.True(CheckBad(st => st["cash_days"] = new Dictionary<string, object>
                {
                    ["today"] = new Dictionary<string, object> { ["vps_income"] = 100 },
                    ["previous"] = new Dictionary<string, object>(),
                }));

                // Phase 0 cannot carry a positive invoice
                Assert.True(CheckBad(st => st["invoice"] = 480));
                // Non-product cannot carry subscriber load
                Assert.True(CheckBad(st => st["load"] = 1));

                // Office crew worker count cannot exceed hired roster (2 base slots)
                Assert.True(CheckBad(st =>
                {
                    st.GetDict("office")["crew"] = new Dictionary<string, object>
                    {
                        ["workers"] = new List<object>
                        {
                            new Dictionary<string, object>(),
                            new Dictionary<string, object>(),
                            new Dictionary<string, object>(),
                        },
                    };
                }));

                // Studio scope==1 cannot grant annex_floor without site entitlement
                Assert.True(CheckBad(st => st.GetDict("studio")["annex_floor"] = true));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
