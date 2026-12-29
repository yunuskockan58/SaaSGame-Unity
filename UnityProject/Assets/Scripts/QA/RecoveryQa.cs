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
    /// Recovery (0.7.6) QA route verifying isolated data loss, archive restore,
    /// standby failover interruption limits, migration, network/DB upgrades, and v16 reloads.
    /// Translated from scripts/qa/recovery_qa.gd.
    /// </summary>
    public static class RecoveryQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-076/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(0);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.RecoveryExample(sc);
            if (sc.Stage != "recovery") { Fail(sc, "example gate"); yield break; }

            var c = sc.Sim.Goal.GetString("inc_id", "");
            var r = HostRoom.ROTA;
            var s = sc.Sim.State.GetDict("team").GetDict("recovery");
            string[] lossSeq = { "block", "RunOps", "backup", "RunOps", "RunOps", "loss", "RunOps" };
            foreach (var id in lossSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            var cData = s.GetDict("data").GetDict(c);
            var rData = s.GetDict("data").GetDict(r);
            if (cData.GetInt("records", 0) != 0 || cData.GetInt("lost", 0) <= cData.GetInt("archive", 0) || rData.GetInt("records", 0) <= 0)
            {
                Fail(sc, "isolated data loss");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "01-recovery", "surum-076");

            string[] restoreSeq = { "restore", "RunOps", "standby", "RunOps", r + "Recovery", "standby" };
            foreach (var id in restoreSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            if (cData.GetInt("lost", 0) != 0
                || cData.GetInt("irrecoverable", 0) <= 0
                || sc.Sim.State.GetDict("team").ContainsKey("ops_plan")
                || !string.IsNullOrEmpty(rData.GetString("standby", "")))
            {
                Fail(sc, "archive result / standby capacity");
                yield break;
            }

            var cd = cData.GetInt("downtime", 0);
            var rd = rData.GetInt("downtime", 0);
            string[] failoverSeq = { "ToRoster", "BackRoom", "Isolate", "TeamShift", "RecoveryTeam", "RunOps", "RunOps" };
            foreach (var id in failoverSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            if (sc.Sim.Hosts.GetDict("assign").GetString(c, "") != "annex"
                || sc.Sim.Hosts.GetDict("assign").GetString(r, "") != "rack"
                || cData.GetInt("downtime", 0) - cd != 1
                || rData.GetInt("downtime", 0) - rd != 2)
            {
                Fail(sc, "standby really limits interruption");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-failover", "surum-076");

            if (!MenuQa071.Click(sc, "SaveOps") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.Hosts.GetDict("assign").GetString(c, "") != "annex")
            {
                Fail(sc, "v15 reload");
                yield break;
            }
            var afterFailure = sc.Sim.Cash;
            string[] moveSeq = { "ToRoster", "systemsrestore", "Tick", "RecoveryTeam", c + "Recovery", "move" };
            foreach (var id in moveSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            if (sc.Sim.Hosts.GetDict("assign").GetString(c, "") != "annex" || !sc.Sim.State.GetDict("team").ContainsKey("ops_plan"))
            {
                Fail(sc, "planned move instant or not queued");
                yield break;
            }
            string[] upgradeSeq = { "RunOps", "HireNet", "wide", "RunOps", "HireDev", "db", "RunOps" };
            foreach (var id in upgradeSeq)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            var rec = sc.Sim.State.GetDict("team").GetDict("recovery");
            if (sc.Sim.Hosts.GetDict("assign").GetString(c, "") != "rack"
                || !rec.GetBool("wide", false)
                || !rec.GetDict("data").GetDict(c).GetBool("db", false)
                || sc.Sim.Cash >= afterFailure)
            {
                Fail(sc, "actual paid migration/network/DB");
                yield break;
            }
            if (!MenuQa071.Click(sc, "SaveOps") || !ChapterSave.LoadInto(sc.Sim.State) || !sc.Sim.State.GetDict("team").GetDict("recovery").GetDict("data").GetDict(c).GetBool("db", false))
            {
                Fail(sc, "second v16 reload");
                yield break;
            }

            Debug.Log($"RECOVERY_ROUTE_OK {tag} failover_cash={afterFailure} final_cash={sc.Sim.Cash}");
            Application.Quit(0);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"RECOVERY_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
