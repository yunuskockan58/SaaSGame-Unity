using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.QA
{
    /// <summary>
    /// Continuation (0.7.9) QA route verifying open-company handoff, hybrid work,
    /// boutique pivot, and v19 save-audit rejection.
    /// Translated from scripts/qa/continuation_qa.gd.
    /// </summary>
    public static class ContinuationQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var userDir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!userDir.Contains("/inceleme/surum-079/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            var sized = true;
            yield return MenuQa071.NativeSize(sc, tag, ok => sized = ok);
            if (!sized) yield break;

            DisplayPrefs.Choice(tag.EndsWith("1280x720") ? 1 : 0);
            var en = tag.StartsWith("en");
            DisplayText.Change(en ? "en" : "tr");
            MenuQa071.CompanyExample(sc, en ? "tech" : "boutique");
            if (sc.Stage != "open_company") { Fail(sc, "guide completion / entry"); yield break; }

            var c = sc.Sim.State.GetDict("continued");
            var cash = sc.Sim.Cash;
            if (en)
            {
                var team = sc.Sim.State.GetDict("team");
                if (!c.GetBool("transferred", false) || !team.ContainsKey("market") || !team.ContainsKey("expo"))
                {
                    Fail(sc, "real progressed tech state");
                    yield break;
                }
                foreach (var lbl in sc.Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (lbl.text.Contains("saat")) { Fail(sc, "mixed English/Turkish copy"); yield break; }
                }
                var market = team.GetDict("market");
                var expo = team.GetDict("expo");
                var initial = market.GetInt("hour", 0);
                var prep = expo.GetInt("prepared", 0);
                if (expo.GetInt("fee", 0) != 85) { Fail(sc, "authentic paid v18 expo import"); yield break; }
                if (!sc.Sim.TeamAction("assign|owner|monitor") || !MenuQa071.Click(sc, "AcceptProject") || !MenuQa071.Click(sc, "WorkHour") || c.GetInt("elapsed", 0) != 0)
                {
                    Fail(sc, "founder blocked by real support assignment");
                    yield break;
                }
                if (!sc.Sim.TeamAction("clear|owner")) { Fail(sc, "release founder"); yield break; }
                string[] seq = { "WorkHour", "WorkHour", "IdleHour", "IdleHour", "ClosePeriod", "AcceptSmall", "WorkHour", "WorkHour", "IdleHour", "IdleHour", "ClosePeriod" };
                foreach (var id in seq)
                    if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
                if (c.GetInt("period", 0) != 2 || c.GetInt("hybrid_hours", 0) != 8 || market.GetInt("hour", 0) - initial != 8 || c.GetInt("received", 0) != 640 || market.GetInt("revenue", 0) <= 0 || expo.GetInt("prepared", 0) != prep || expo.GetInt("fee", 0) != 85)
                {
                    Fail(sc, "productive mixed continuation");
                    yield break;
                }
                yield return MenuQa071.Shot(sc, tag, "02-hybrid", "surum-079");
                if (!MenuQa071.Click(sc, "ContinueSave") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("continued").GetInt("period", 0) != 2 || sc.Sim.State.GetDict("team").GetInt("hybrid_ticks", 0) != 8)
                {
                    Fail(sc, "combined v19 reload");
                    yield break;
                }
                if (!AuditRejection(true)) { Fail(sc, "audit rejection failed"); yield break; }
                Debug.Log($"CONTINUATION_ROUTE_OK {tag} hybrid cash {cash} -> {sc.Sim.Cash}");
            }
            else
            {
                if (c.GetBool("annex", false) || c.GetBool("transferred", false) || sc.Sim.State.GetDict("management").Count > 0 || sc.Sim.State.GetDict("site").GetString("location", "") != "primary")
                {
                    Fail(sc, "no forced purchase");
                    yield break;
                }
                var inc = sc.Sim.Goal.GetString("inc_id", "");
                var rota = HostRoom.ROTA;
                var buyAnnex = MenuQa071.FindButton(sc, "BuyAnnex");
                if (buyAnnex == null || buyAnnex.interactable) { Fail(sc, "room gate"); yield break; }
                string[] seq = { "AcceptProject", "WorkHour", "WorkHour", inc + "Support", rota + "Support", "ClosePeriod", "AcceptProject", "WorkHour", "WorkHour", "WorkHour", inc + "Support", "ClosePeriod" };
                foreach (var id in seq)
                    if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
                if (c.GetInt("period", 0) != 2 || c.GetInt("completed", 0) != 2 || c.GetInt("received", 0) != 1055 || c.GetBool("annex", false) || sc.Sim.Cash <= cash)
                {
                    Fail(sc, "sustainable boutique periods");
                    yield break;
                }
                yield return MenuQa071.Shot(sc, tag, "01-boutique", "surum-079");
                if (!MenuQa071.Click(sc, "ContinueSave") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("continued").GetInt("period", 0) != 2)
                {
                    Fail(sc, "v19 without operations");
                    yield break;
                }
                if (!AuditRejection(false)) { Fail(sc, "audit rejection failed"); yield break; }
                c = sc.Sim.State.GetDict("continued");
                var before = sc.Sim.Cash;
                if (!MenuQa071.Click(sc, "BuyAnnex") || !MenuQa071.Click(sc, "Handoff") || sc.Sim.Cash != before - 1290 || !c.GetBool("transferred", false) || !MenuQa071.Click(sc, "ContinuationOps"))
                {
                    Fail(sc, "real priced pivot");
                    yield break;
                }
                for (var i = 0; i < 8; i++)
                    if (!MenuQa071.Click(sc, i == 2 ? "Tech" : "Wait")) { Fail(sc, "management service"); yield break; }
                if (!MenuQa071.Click(sc, "Settle") || !MenuQa071.Click(sc, "Store") || !ChapterSave.LoadInto(sc.Sim.State) || !sc.Sim.State.GetDict("management").GetBool("closed", false) || !sc.Sim.State.GetDict("continued").GetBool("annex", false))
                {
                    Fail(sc, "v19 pivot and existing management save replay");
                    yield break;
                }
                yield return MenuQa071.Shot(sc, tag, "02-pivot", "surum-079");
                Debug.Log($"CONTINUATION_ROUTE_OK {tag} boutique cash {cash} -> {before} pivot {sc.Sim.Cash}");
            }
            Application.Quit(0);
        }

        public static bool AuditRejection(bool hybrid)
        {
            Dictionary<string, object> s = null;
            for (var i = 0; i < 2; i++)
            {
                var slot = ChapterSave.ReadSlot(ChapterSave.DefaultPath, i);
                if (slot.Count > 0 && slot.GetInt("version", 0) == 19) s = slot.GetDict("state");
            }
            if (s == null || !OpenCompanyReplay.Valid(s)) return false;

            var bad = JsonHelper.ParseDict(JsonHelper.Stringify(s));
            var log = bad.GetDict("continued").GetList("log");
            if (log.Count > 0 && log[0] is List<object> first && first.Count > 3)
                first[3] = System.Convert.ToInt32(first[3]) + 1;
            if (OpenCompanyReplay.Valid(bad)) return false;

            bad = JsonHelper.ParseDict(JsonHelper.Stringify(s));
            if (hybrid)
            {
                foreach (var raw in bad.GetDict("continued").GetList("log"))
                {
                    if (raw is List<object> row && row.Count > 0 && row[0]?.ToString() == "hybrid_work")
                    {
                        row[0] = "hybrid_idle";
                        break;
                    }
                }
            }
            else
            {
                bad.GetDict("goal")["cash"] = 0;
            }
            return !OpenCompanyReplay.Valid(bad);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"CONTINUATION_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
