using System.Collections;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;

namespace SaaSGame.QA
{
    /// <summary>
    /// Market (0.7.7) QA route validating early-termination quoting, single-account
    /// removal, sunset contract payoff, idempotent close, and v17 save reload.
    /// Translated from scripts/qa/market_qa.gd.
    /// </summary>
    public static class MarketQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-077/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(0);
            var en = tag.StartsWith("en");
            DisplayText.Change(en ? "en" : "tr");
            MenuQa071.MarketExample(sc);

            var s = sc.Sim.State.GetDict("team").GetDict("market");
            if (sc.Stage != "market" || s.GetDict("accounts").Count != 2)
            {
                Fail(sc, "two existing customer records");
                yield break;
            }

            var rota = HostRoom.ROTA;
            var clinic = sc.Sim.Goal.GetString("inc_id", "");
            var outId = en ? clinic : rota;
            var keepId = en ? rota : clinic;
            var opening = sc.Sim.Cash;

            string[] startSeq = { "Pause", "LeadAnnex", "MarketHour", "MarketHour" };
            foreach (var id in startSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            if (s.GetDict("accounts").Count != 2 || s.GetInt("revenue", 0) != 0 || sc.Sim.Cash >= opening)
            {
                Fail(sc, "no revenue on opening / work costs real");
                yield break;
            }
            if (!MenuQa071.Click(sc, "MarketHour") || s.GetInt("revenue", 0) <= 0 || s.GetDict("accounts").GetDict(keepId).GetDict("last").GetInt("margin", 0) <= 0)
            {
                Fail(sc, "period income and margin");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "01-market", "surum-077");

            var prior = sc.Sim.Cash;
            string[] quoteSeq = { outId + "Account", "Early", "CancelTerm", "Early" };
            foreach (var id in quoteSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
            if (sc.Sim.Cash != prior || s.GetString("pending", "") != outId)
            {
                Fail(sc, "quote nondestructive");
                yield break;
            }
            var penalty = ServiceMarket.Early(s, outId);
            yield return MenuQa071.Shot(sc, tag, "02-confirm", "surum-077");

            if (!MenuQa071.Click(sc, "ConfirmTerm")
                || sc.Sim.Cash != prior - penalty
                || s.GetInt("goodwill", 0) != -6
                || sc.Sim.Hosts.GetDict("assign").ContainsKey(outId)
                || !sc.Sim.Hosts.GetDict("assign").ContainsKey(keepId))
            {
                Fail(sc, "confirmed single-account effect");
                yield break;
            }
            if (sc.Sim.TeamAction("market_confirm") || sc.Sim.Cash != prior - penalty)
            {
                Fail(sc, "duplicate rejected");
                yield break;
            }
            if (!MenuQa071.Click(sc, "SaveMarket") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.Cash != prior - penalty)
            {
                Fail(sc, "v17 save/idempotence");
                yield break;
            }

            s = sc.Sim.State.GetDict("team").GetDict("market");
            var earned = s.GetDict("accounts").GetDict(outId).GetInt("earned", 0);
            if (!MenuQa071.Click(sc, "Sunset")) { Fail(sc, "sunset"); yield break; }
            for (var i = 0; i < 3; i++)
                if (!MenuQa071.Click(sc, "MarketHour")) { Fail(sc, "contract still serviced"); yield break; }

            if (s.GetDict("accounts").GetDict(keepId).GetString("status", "") != "ended"
                || s.GetDict("accounts").GetDict(outId).GetInt("earned", 0) != earned
                || sc.Sim.Hosts.GetDict("assign").Count > 0
                || s.GetInt("period", 0) != 2)
            {
                Fail(sc, "existing term paid, retired account no longer paid");
                yield break;
            }

            prior = sc.Sim.Cash;
            if (!MenuQa071.Click(sc, "CloseProduct") || !s.GetBool("closed", false) || sc.Sim.Cash != prior || sc.Sim.TeamAction("market_close"))
            {
                Fail(sc, "free close / idempotence");
                yield break;
            }

            Debug.Log($"MARKET_ROUTE_OK {tag} opening={opening} final={sc.Sim.Cash} revenue={s.GetInt("revenue", 0)} termination={penalty} goodwill={s.GetInt("goodwill", 0)}");
            Application.Quit(0);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"MARKET_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
