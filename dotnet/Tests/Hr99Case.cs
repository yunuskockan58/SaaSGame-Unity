using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class Hr99Case
    {
        public static readonly Dictionary<string, object> Profile = new()
        {
            ["name"] = "Deniz",
            ["company"] = "Kuzey",
            ["skill"] = 0,
            ["color"] = 1,
        };

        public static Dictionary<string, object> Person(Shift s, string id)
        {
            foreach (var p in s.Employees())
            {
                if (p.GetString("id", "") == id) return p;
            }
            return new Dictionary<string, object>();
        }

        public static int Index(Shift s, string id)
        {
            var roster = s.Employees();
            for (var i = 0; i < roster.Count; i++)
            {
                if (roster[i].GetString("id", "") == id) return i;
            }
            return -1;
        }

        public static string Put(Shift s, string kind, int[] position, Dictionary<string, object> extra = null)
        {
            var id = $"i{s.Studio.GetInt("next", 1)}";
            var order = new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = kind,
                ["pos"] = new List<object> { position[0], position[1] },
                ["rot"] = 0,
            };
            if (extra != null)
            {
                foreach (var kv in extra) order[kv.Key] = kv.Value;
            }
            Assert.True(s.StudioAction(order), $"studio_action failed for {kind}: {s.StudioReason(order)} cash={s.Cash}");
            return id;
        }

        internal static void Eligible(Shift s, string id)
        {
            for (var day = 1; day <= 3; day++)
                s.HrContribute(id, day, 40.0);
        }

        public static bool Same(object a, object b)
        {
            return JsonHelper.Stringify(a) == JsonHelper.Stringify(b);
        }

        [Fact]
        public void PutAndRecruit_RegisterEmployeeAndDesk()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 3000 };
            s.Founder = new Dictionary<string, object>(Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            var deskId = Put(s, "desk", new[] { 4, 4 }, new Dictionary<string, object> { ["pc_tier"] = 0 });
            Assert.True(s.Recruit("dev", 0));
            Assert.True(Index(s, "dev") >= 0);
            Assert.Equal("dev", Person(s, "dev").GetString("id", ""));
            Assert.True(s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = deskId, ["worker"] = "dev" }));
        }
    }
}
