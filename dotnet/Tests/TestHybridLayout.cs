using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestHybridLayout
    {
        private static Dictionary<string, object> Order(string id, int weekday, string half, string who) =>
            new Dictionary<string, object>
            {
                ["op"] = "reserve_slot",
                ["id"] = id,
                ["weekday"] = weekday,
                ["half"] = half,
                ["worker"] = who
            };

        private static bool Denied(Shift s, Dictionary<string, object> a, string why)
        {
            var layout = StudioLayout.Draft(s.Studio);
            int money = s.Cash;
            return s.StudioReason(a) == why
                && !s.StudioAction(a)
                && s.Cash == money
                && StudioLayout.PayloadEqual(s.Studio, layout);
        }

        [Fact]
        public void HybridLayoutTransactionsUpgradesAndSaveReplay()
        {
            var s = new Shift();
            s.Cash = 5000;
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("dev", 1));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 0,
                ["pos"] = new List<object> { 7, 1 },
                ["rot"] = 0
            }));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pc_tier"] = 0,
                ["pos"] = new List<object> { 3, 1 },
                ["rot"] = 0
            }));
            OfficeClock.Ensure(s.State);
            Assert.True(s.EnsureLayoutScope());

            int bank = s.Cash;
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "assign",
                ["id"] = "i3",
                ["worker"] = "systems"
            }));
            Assert.Equal("systems", HybridDesk.ActiveWorker(s.Studio, "i3", 6, 1081.0));
            Assert.True(Denied(s, Order("i1", 0, "am", "systems"), "person_booked"));
            Assert.True(Denied(s, Order("i3", 0, "am", "dev"), "slot_taken"));
            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "assign",
                ["id"] = "i3",
                ["worker"] = ""
            }));
            Assert.True(Denied(s, Order("i1", 0, "am", "dev_2"), "not_hired"));
            Assert.True(Denied(s, Order("i1", 5, "pm", "dev"), "unknown"));
            Assert.True(Denied(s, Order("i1", 1, "night", "dev"), "unknown"));

            Assert.True(s.StudioAction(Order("i1", 0, "am", "systems")));
            Assert.True(s.StudioAction(Order("i1", 0, "pm", "dev")));
            Assert.True(s.StudioAction(Order("i3", 1, "am", "systems")));
            Assert.True(Denied(s, Order("i1", 0, "am", "dev"), "slot_taken"));
            Assert.True(Denied(s, Order("i3", 0, "am", "systems"), "person_booked"));
            Assert.True(Denied(s, Order("i3", 0, "am", ""), "same"));
            Assert.True(Denied(s, new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i1", ["worker"] = "dev" }, "slot_taken"));
            Assert.True(s.StudioAction(Order("i3", 1, "am", "")));
            Assert.True(Denied(s, new Dictionary<string, object> { ["op"] = "assign", ["id"] = "i3", ["worker"] = "dev" }, "person_booked"));
            Assert.True(Denied(s, new Dictionary<string, object> { ["op"] = "store", ["id"] = "i1" }, "unassign"));
            Assert.True(Denied(s, new Dictionary<string, object> { ["op"] = "store", ["id"] = "i2" }, "unassign"));
            Assert.True(Denied(s, new Dictionary<string, object> { ["op"] = "remove", ["id"] = "i2" }, "unassign"));
            Assert.True(Denied(s, new Dictionary<string, object>
            {
                ["op"] = "move",
                ["id"] = "i2",
                ["desk"] = "i3",
                ["pos"] = new List<object> { 3, 1 },
                ["rot"] = 0
            }, "unassign"));
            Assert.Equal(bank, s.Cash);
            var log = (List<object>)s.Studio["log"];
            var lastLog = (Dictionary<string, object>)log[log.Count - 1];
            Assert.Equal(0, Convert.ToInt32(lastLog["charge"]));
            Assert.True(HybridDesk.Reserved(s.Studio, "i1"));
            Assert.False(HybridDesk.Reserved(s.Studio, "i3"));

            foreach (int day in new[] { 1, 8, 701 })
            {
                foreach (var (min, exp) in new (double, string)[]
                {
                    (539.75, ""), (540.0, "systems"), (719.75, "systems"), (720.0, ""),
                    (779.75, ""), (780.0, "dev"), (1079.75, "dev"), (1080.0, "")
                })
                {
                    Assert.Equal(exp, HybridDesk.ActiveWorker(s.Studio, "i1", day, min));
                    if (exp != "")
                        Assert.Equal("i1", HybridDesk.StationFor(s.Studio, exp, day, min));
                }
            }
            Assert.Equal("", HybridDesk.ActiveWorker(s.Studio, "i1", 2, 600.0));
            Assert.Equal("", HybridDesk.ActiveWorker(s.Studio, "i1", 6, 600.0));

            var draft = StudioLayout.Draft(s.Studio);
            Assert.True(StudioLayout.Apply(draft, Order("i1", 0, "am", ""), 10000));
            Assert.Equal(2, HybridDesk.Bookings(s.Studio, "i1").Count);

            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "stock", ["kind"] = "desk", ["tier"] = 1 }));
            string upgrade = "i" + (Convert.ToInt32(s.Studio["next"]) - 1);
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "upgrade", ["id"] = upgrade, ["desk"] = "i1" }));
            var bookings = HybridDesk.Bookings(s.Studio, upgrade);
            Assert.Equal("systems", bookings["0:am"]);
            Assert.Equal("dev", bookings["0:pm"]);
            Assert.False(HybridDesk.Reserved(s.Studio, "i1"));
            Assert.True(((Dictionary<string, object>)s.Studio["depot"]).ContainsKey("i1"));
            var items = (Dictionary<string, object>)s.Studio["items"];
            Assert.Equal(upgrade, ((Dictionary<string, object>)items["i2"])["desk"]);

            string dir = Path.Combine(Path.GetTempPath(), "saas_hybrid_layout_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string prefix = Path.Combine(dir, "qa-");
                Assert.True(ChapterSave.SaveFrom(s.State, prefix));
                var twice = new Shift();
                Assert.True(ChapterSave.LoadInto(twice.State, prefix));
                Assert.True(StudioLayout.PayloadEqual(twice.Studio, s.Studio));
            }
            finally
            {
                Directory.Delete(dir, true);
            }

            s.Phase = 10;
            Assert.True(Denied(s, Order("i3", 2, "pm", "dev"), "hybrid_window"));

            var projected = TeamShift.Projected(new Dictionary<string, object> { ["staff"] = new Dictionary<string, object>() }, s.Employees(), s.Studio);
            var pStaff = (Dictionary<string, object>)projected["staff"];
            Assert.Equal(0, Convert.ToInt32(((Dictionary<string, object>)pStaff["systems"])["effort"]));
            Assert.Equal(0, Convert.ToInt32(((Dictionary<string, object>)pStaff["developer"])["effort"]));

            var later = new Dictionary<string, object>
            {
                ["project"] = new Dictionary<string, object> { ["left"] = 5 },
                ["transferred"] = false,
                ["clients"] = new Dictionary<string, object>()
            };
            OpenCompany.AdvanceEmployees(later, s.Employees(), s.Studio, new Dictionary<string, object>());
            Assert.Equal(5, Convert.ToInt32(((Dictionary<string, object>)later["project"])["left"]));
            Assert.False(((Dictionary<string, object>)later["project"]).ContainsKey("staff_points"));
            Assert.Equal(s.DailyWages(), Convert.ToInt32(later["wage_eighths"]));

            var guided = StaffHistory.Snapshot(s.Employees(), s.Hires, 21, s.Studio);
            var book = new Dictionary<string, object>();
            GuidedStaff.Attach(book, new List<object>(guided));
            Assert.Equal(s.DailyWages(), GuidedStaff.Wage(book, -1));
            Assert.Equal(2, guided.Count);
            Assert.False(Convert.ToBoolean(guided[0]["station"]));
            Assert.False(Convert.ToBoolean(guided[1]["station"]));

            int left = s.Cash;
            Assert.True(s.StudioAction(Order(upgrade, 0, "am", "")));
            Assert.True(s.StudioAction(Order(upgrade, 0, "pm", "")));
            Assert.False(s.Studio.ContainsKey("desk_slots"));
            Assert.False(HybridDesk.Reserved(s.Studio, upgrade));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = upgrade, ["worker"] = "dev" }));
            Assert.Equal(left, s.Cash);
            Assert.Equal("dev", HybridDesk.ActiveWorker(s.Studio, upgrade, 1, 780.0));
            Assert.NotEmpty(StudioLayout.Validate(s.Studio));
        }
    }
}
