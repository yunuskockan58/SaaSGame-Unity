using System.Collections;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;

namespace SaaSGame.QA
{
    /// <summary>
    /// Team shift (0.7.4) QA route validating payroll hires, runbook documentation,
    /// delegated rack restoration, after-hours pay, and shift reload integrity.
    /// Translated from scripts/qa/team_qa.gd.
    /// </summary>
    public static class TeamQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-074/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(0);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.TeamExample(sc);

            var team = sc.Sim.State.GetDict("team");
            if (sc.Stage != "team_shift" || !team.GetDict("staff").ContainsKey("systems"))
            {
                Fail(sc, "real payroll hires");
                yield break;
            }

            var cash = sc.Sim.Cash;
            string[] planIds = { "hiredeveloper", "hirenetwork", "developermonitor", "networkmonitor", "systemsdocument", "systemsrestore" };
            foreach (var id in planIds)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            if (team.GetDict("plan").GetString("systems", "") != "document")
            {
                Fail(sc, "double counted");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "01-plan", "surum-074");

            if (!MenuQa071.Click(sc, "Tick")
                || team.GetDict("last").GetInt("developer", 0) != 1
                || team.GetDict("last").GetInt("network", 0) != 5
                || !team.GetBool("procedure", false)
                || sc.Sim.Hosts.GetString("fault", "") != "rack")
            {
                Fail(sc, "skill and runbook");
                yield break;
            }
            if (!MenuQa071.Click(sc, "networkrestore") || !MenuQa071.Click(sc, "Tick") || !string.IsNullOrEmpty(sc.Sim.Hosts.GetString("fault", "")))
            {
                Fail(sc, "real delegated rack restoration");
                yield break;
            }
            if (sc.Sim.Cash != cash - 260 - 360 - 35 - 45 - 35 - 45
                || !team.GetDict("last").ContainsKey("network")
                || team.GetDict("last").ContainsKey("owner"))
            {
                Fail(sc, "after-hours pay / founder free");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-delegated", "surum-074");

            if (!MenuQa071.Click(sc, "SaveTeam")
                || !ChapterSave.LoadInto(sc.Sim.State)
                || !sc.Sim.State.GetDict("team").GetBool("procedure", false)
                || !string.IsNullOrEmpty(sc.Sim.Hosts.GetString("fault", ""))
                || sc.Sim.Cash != cash - 780)
            {
                Fail(sc, "reload shift");
                yield break;
            }

            Debug.Log($"TEAM_ROUTE_OK {tag} {cash} -> {sc.Sim.Cash}");
            Application.Quit(0);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"TEAM_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
