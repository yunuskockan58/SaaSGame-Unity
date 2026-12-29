using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ContractBoardCase
    {
        public static readonly Dictionary<string, object> Profile = new()
        {
            ["name"] = "Deniz",
            ["company"] = "Kuzey",
            ["skill"] = 0,
            ["color"] = 1,
        };

        public static Dictionary<string, object> PutOp() => new()
        {
            ["op"] = "put",
            ["kind"] = "project_board",
            ["pos"] = new List<object> { 3, 3 },
            ["rot"] = 0,
        };

        public static bool Next(Shift s)
        {
            s.Office["speed"] = 1;
            OfficeClock.Advance(s.State, 2000, false);
            return OfficeClock.NextDay(s.State);
        }

        public static bool OpenBoard(Shift s)
        {
            OfficeClock.Ensure(s.State);
            if (s.Phase != 0 || ContractBoard.Unlocked(s.State)) return false;
            s.Offer(0);
            if (!OfficeClock.Start(s.State, "client")) return false;
            OfficeClock.Advance(s.State, 680, true);
            return s.Phase == 2 && s.Invoice == 480 && ContractBoard.Unlocked(s.State) && Next(s);
        }

        public static string Install(Shift s)
        {
            var id = $"i{s.Studio.GetInt("next", 1)}";
            return s.StudioAction(PutOp()) ? id : "";
        }

        public static List<string> Ids(List<Dictionary<string, object>> offers)
        {
            var outList = new List<string>(offers.Count);
            foreach (var c in offers) outList.Add(c.GetString("id", ""));
            return outList;
        }

        public static bool Equality(object a, object b)
        {
            return JsonHelper.Stringify(a) == JsonHelper.Stringify(b);
        }

        [Fact]
        public void OpenBoard_UnlocksDayTwoConsultingOffers()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            Assert.True(OpenBoard(s));
            Assert.Equal(2, s.Office.GetInt("day", 0));
            var offers = ContractBoard.Offers(s.State);
            Assert.Equal(3, offers.Count);
            Assert.Equal(3, Ids(offers).Count);
        }
    }
}
