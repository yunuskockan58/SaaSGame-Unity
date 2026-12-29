using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestContractBoard
    {
        private static void CheckCards(List<object> cards, int n)
        {
            Assert.Equal(n, cards.Count);
            var profiles = new HashSet<string>();
            var clients = new HashSet<string>();
            var ids = new HashSet<string>();
            foreach (var obj in cards)
            {
                var c = (Dictionary<string, object>)obj;
                Assert.True(profiles.Add(c.GetString("profile", "")));
                Assert.True(clients.Add(c.GetString("client", "")));
                Assert.True(ids.Add(c.GetString("id", "")));
                Assert.True(c.GetInt("fee", 0) > 0);
                Assert.True(c.GetInt("hours", 0) > 0);
                Assert.True(c.GetInt("bonus", 0) > 0);
                Assert.Equal((int)Math.Round(c.GetInt("fee", 0) * 0.20), c.GetInt("cancel_fee", -1));
                Assert.Equal(1080, c.GetInt("deadline_minute", 0));
            }
        }

        [Fact]
        public void BoardDays_SeedWeekdaysAndKeepWeekendsStable()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Founder = new Dictionary<string, object>(ContractBoardCase.Profile) };
            Assert.False(ContractBoard.Unlocked(s.State));
            Assert.Empty(ContractBoard.Offers(s.State));
            Assert.True(ContractBoardCase.OpenBoard(s));
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = 9 };

            List<string> fridayIds = null;
            List<string> monday2Ids = null;
            for (var day = 2; day <= 8; day++)
            {
                if (day != 2) Assert.True(ContractBoardCase.Next(s));
                var cards = ContractBoard.Offers(s.State);
                CheckCards(cards.Cast<object>().ToList(), 3);
                var ids = ContractBoardCase.Ids(cards);
                if (day == 5) fridayIds = ids;
                if (day == 6 || day == 7) Assert.Equal(fridayIds, ids);
                if (day == 8) monday2Ids = ids;
            }
            Assert.NotEqual(fridayIds, monday2Ids);
        }

        [Fact]
        public void AcceptAndCancel_ChargesCancelFeeOnceAndBlocksReaccept()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Founder = new Dictionary<string, object>(ContractBoardCase.Profile) };
            Assert.True(ContractBoardCase.OpenBoard(s));
            var c = (Dictionary<string, object>)ContractBoard.Offers(s.State)[0];
            s.State["company_events"] = new Dictionary<string, object> { ["next"] = c.GetInt("deadline_day", 2) + 4 };
            var id = c.GetString("id", "");
            var baseCash = s.Cash;

            Assert.True(ContractBoard.Accept(s.State, id));
            Assert.False(ContractBoard.Accept(s.State, id));
            Assert.Equal(baseCash, s.Cash);
            Assert.Equal(c.GetInt("cancel_fee", 0), OfficeClock.Penalty(s.State));
            Assert.True(OfficeClock.Cancel(s.State));
            Assert.False(OfficeClock.Cancel(s.State));
            Assert.Equal(baseCash - c.GetInt("cancel_fee", 0), s.Cash);
            Assert.False(ContractBoard.Accept(s.State, id));
        }

        [Fact]
        public void V2TeamGate_RequiresSystemsAndNetworkForCloudSetup()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift { Founder = new Dictionary<string, object>(ContractBoardCase.Profile) };
            Assert.True(ContractBoardCase.OpenBoard(s));
            s.Product = true;
            s.Phase = 8;
            s.Cash = 3000;
            var v2s = ContractBoard.OffersV2(s.State);
            Assert.Equal(2, v2s.Count);
            foreach (var obj in v2s)
            {
                var q = (Dictionary<string, object>)obj;
                Assert.False(q.GetBool("team_ready", true));
                Assert.False(ContractBoard.Accept(s.State, q.GetString("id", "")));
            }
            Assert.True(s.Recruit("systems", 0));
            Assert.True(s.Recruit("network", 0));
            v2s = ContractBoard.OffersV2(s.State);
            Assert.True(((Dictionary<string, object>)v2s[0]).GetBool("team_ready", false));
            Assert.False(((Dictionary<string, object>)v2s[1]).GetBool("team_ready", true));
        }
    }
}
