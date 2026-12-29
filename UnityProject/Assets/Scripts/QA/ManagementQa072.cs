using System.Collections;
using System.IO;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;

namespace SaaSGame.QA
{
    /// <summary>
    /// Management (0.7.2) QA route validating v10 fixture resume, live fault repair,
    /// SLA credit ledger, idempotent settlement, and malformed v12 fallback.
    /// Translated from scripts/qa/management_qa_072.gd.
    /// </summary>
    public static class ManagementQa072
    {
        public static bool Check(Menu080 sc, bool b, string message)
        {
            if (!b)
            {
                Debug.LogError($"MANAGEMENT_ROUTE_FAIL {message}");
                Application.Quit(1);
            }
            return b;
        }

        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-072/qa-"))
            {
                Debug.LogError("Requires isolated test launcher");
                Application.Quit(3);
                yield break;
            }
            DisplayPrefs.Choice(tag.EndsWith("1920x1080") ? 0 : 1);
            var en = tag.StartsWith("en");
            DisplayText.Change(en ? "en" : "tr");

            var fixtureDir = Path.Combine(Application.dataPath, "..", "tests", "fixtures", "renewal-v10");
            for (var i = 0; i < 2; i++)
            {
                var data = File.ReadAllBytes(Path.Combine(fixtureDir, $"chapter{i}.json"));
                File.WriteAllBytes($"{ChapterSave.DefaultPath}{i}.json", data);
            }
            sc.Refresh();
            yield return new WaitForSecondsRealtime(0.25f);

            if (!Check(sc, MenuQa071.Click(sc, "Continue") && sc.Sim.Phase == 39, "resume v10")) yield break;
            (string tr, string enLabel)[] pairs =
            {
                ("Şirket hedefini", "Open company"),
                ("Paylaşımlı ekonomi", "Shared economy"),
                ("Sistemci", "Systems specialist"),
                ("Hedef dönemini kapat", "Close the objective"),
                ("Sonraki hedef", "Continue to next"),
                ("Sistemci", "Systems specialist"),
                ("Hedef dönemini kapat", "Close the objective"),
            };
            foreach (var p in pairs)
            {
                var lbl = en ? p.enLabel : p.tr;
                if (!Check(sc, MenuQa071.Click(sc, lbl, true), $"goal button {lbl}")) yield break;
            }

            if (!Check(sc, sc.Sim.Phase == 43 && sc.Sim.Cash == 4428 && MenuQa071.Click(sc, "Manage"), "real management gate")) yield break;
            yield return MenuQa071.Shot(sc, tag, "01-normal-iso", "surum-072");

            var mgmt = sc.Sim.State.GetDict("management");
            if (!Check(sc, MenuQa071.Click(sc, "Wait") && MenuQa071.Click(sc, "Wait") && mgmt.GetString("mode", "") == "fault", "actual fault")) yield break;
            if (!Check(sc, MenuQa071.Click(sc, "Camera") && sc.CloseView, "POV")) yield break;
            yield return MenuQa071.Shot(sc, tag, "02-fault-pov", "surum-072");

            if (!Check(sc, MenuQa071.Click(sc, "Store") && MenuQa071.Click(sc, "Exit") && MenuQa071.Click(sc, "Close"), "save and close")) yield break;
            sc.Nav("title");
            if (!Check(sc, MenuQa071.Click(sc, "Continue") && MenuQa071.Click(sc, "Manage") && sc.Sim.State.GetDict("management").GetInt("elapsed", 0) == 2, "reload mid incident")) yield break;

            if (en)
            {
                if (!Check(sc, MenuQa071.Click(sc, "Wait") && MenuQa071.Click(sc, "Wait") && sc.Sim.State.GetDict("management").GetBool("affected", false), "late SLA")) yield break;
            }
            if (!Check(sc, MenuQa071.Click(sc, en ? "Tech" : "Founder") && sc.Sim.State.GetDict("management").GetString("mode", "") == "repaired", "repair")) yield break;

            var targetHours = ManagementShift.Cfg.GetInt("hours", 8);
            while (sc.Sim.State.GetDict("management").GetInt("elapsed", 0) < targetHours)
                if (!Check(sc, MenuQa071.Click(sc, "Wait"), "advance")) yield break;

            var settleBtn = MenuQa071.FindButton(sc, "Settle");
            if (!Check(sc, MenuQa071.Click(sc, "Settle") && settleBtn != null && !settleBtn.interactable, "settle once")) yield break;
            var d = sc.Sim.State.GetDict("management");
            var cash = sc.Sim.Cash;
            if (!Check(sc, cash == 4428 + d.GetInt("fee", 0) - (en ? 75 : 0) && d.GetInt("technician", 0) == (en ? 1 : 0) && d.GetInt("founder", 0) == (en ? 0 : 1), "ledger/actors")) yield break;
            yield return MenuQa071.Shot(sc, tag, "03-result", "surum-072");

            if (!Check(sc, MenuQa071.Click(sc, "Store") && ChapterSave.LoadInto(sc.Sim.State) && sc.Sim.Cash == cash && !sc.Sim.ManagementAction("close"), "final receipt idempotent")) yield break;

            var seq0 = ChapterSave.ReadSlot(ChapterSave.DefaultPath, 0).GetInt("seq", 0);
            var seq1 = ChapterSave.ReadSlot(ChapterSave.DefaultPath, 1).GetInt("seq", 0);
            var latest = seq0 > seq1 ? 0 : 1;
            var raw = ChapterSave.ReadSlot(ChapterSave.DefaultPath, latest);
            raw.GetDict("state").GetDict("goal").Remove("inc_fee");
            File.WriteAllText($"{ChapterSave.DefaultPath}{latest}.json", JsonHelper.Stringify(raw));
            if (!Check(sc, ChapterSave.ReadSlot(ChapterSave.DefaultPath, latest).Count == 0 && ChapterSave.LoadInto(sc.Sim.State) && sc.Sim.State.GetDict("management").GetString("mode", "") == "fault" && sc.Sim.Cash == 4428, "malformed v12 fallback")) yield break;

            Debug.Log($"MANAGEMENT_ROUTE_OK {tag} cash={cash} fee={d.GetInt("fee", 0)} credit={(en ? 75 : 0)} founder={d.GetInt("founder", 0)} engineer={d.GetInt("technician", 0)}");
            Application.Quit(0);
        }
    }
}
