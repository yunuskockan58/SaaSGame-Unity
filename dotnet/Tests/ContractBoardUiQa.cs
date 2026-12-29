using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class ContractBoardUiQa
    {
        [Fact]
        public void KanbanBoard_UnlocksFourthOfferAndAcceptsBindingContract()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Cash = 3000 };
            s.Founder = new Dictionary<string, object>(ContractBoardCase.Profile);
            s.Studio = StudioLayout.Seed();
            s.Studio["open_floor"] = true;
            s.EnsureLayoutScope();
            OfficeClock.Ensure(s.State);

            Assert.True(s.StudioAction(new Dictionary<string, object>
            {
                ["op"] = "put", ["kind"] = "desk", ["pc_tier"] = 0,
                ["pos"] = new List<object> { 6, 5 }, ["rot"] = 0,
            }));
            Assert.True(ContractBoardCase.OpenBoard(s));
            var boardId = ContractBoardCase.Install(s);
            Assert.NotEqual("", boardId);

            var cards = ContractBoard.Offers(s.State);
            Assert.Equal(4, cards.Count);

            var bank = s.Cash;
            var chosenId = cards[0].GetString("id", "");
            Assert.True(ContractBoard.Accept(s.State, chosenId));
            Assert.Equal("contract", s.Office.GetString("job", ""));
            Assert.Equal(chosenId, ContractBoard.Active(s.State).GetString("id", ""));
            Assert.Equal(bank, s.Cash);
            Assert.Equal(0.0, s.Office.GetDouble("done", -1.0));
        }
    }
}
