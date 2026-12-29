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
    /// Lab (0.7.5) QA route validating VM quota selection, thermal pilot interruption,
    /// cooling recovery, publish readiness, rollback, and v15 save reloads.
    /// Translated from scripts/qa/lab_qa.gd.
    /// </summary>
    public static class LabQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-075/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(0);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.LabExample(sc);

            if (sc.Stage != "lab" || !sc.Sim.State.GetDict("team").GetDict("staff").ContainsKey("systems"))
            {
                Fail(sc, "gate");
                yield break;
            }

            var cash = sc.Sim.Cash;
            string[] prep = { "Crew", "systemsrestore", "Tick", "Lab", "HireVM", "Fund", "Research", "Support", "HourLab", "Research", "HourLab" };
            foreach (var id in prep)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }

            var inc = sc.Sim.Goal.GetString("inc_id", "");
            var rota = HostRoom.ROTA;
            var s = sc.Sim.State.GetDict("team").GetDict("lab");
            if (s.GetInt("research", 0) != 2 || !string.IsNullOrEmpty(sc.Sim.Hosts.GetString("fault", "")) || sc.Sim.Cash != cash - 480 - 420 - 35 - 120)
            {
                Fail(sc, "real work/budget");
                yield break;
            }

            string[] quotas = { inc + "small", inc + "fit", rota + "large", rota + "fit" };
            foreach (var id in quotas)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
            if (s.GetDict("vm").GetString(inc, "") != "fit" || s.GetDict("vm").GetString(rota, "") != "fit")
            {
                Fail(sc, "actual VM configs");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "01-quotas", "surum-075");

            string[] pilotRun = { "LabStart", "HourLab", "HourLab", "HourLab", "Pilot", "HourLab", "HourLab", "HourLab" };
            foreach (var id in pilotRun)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
            if (s.GetInt("pilot", 0) != 0 || s.GetString("last", "") != "pilot_failed")
            {
                Fail(sc, "thermal pilot interruptions block readiness");
                yield break;
            }

            string[] coolFix = { "Crew", "BackRoom", "wall", "TeamShift", "Lab" };
            foreach (var id in coolFix)
                if (!MenuQa071.Click(sc, id)) { Fail(sc, id); yield break; }
            for (var i = 0; i < 8; i++)
            {
                if (s.GetInt("pilot", 0) >= 3) break;
                if (!MenuQa071.Click(sc, "HourLab")) { Fail(sc, "cooling recovery"); yield break; }
            }
            if (!MenuQa071.Click(sc, "Publish")) { Fail(sc, "readiness click"); yield break; }
            if (!s.GetBool("ready", false) || sc.Sim.Hosts.GetDict("assign").GetString(inc, "") != "rack" || sc.Sim.Hosts.GetDict("assign").GetString(rota, "") != "rack" || sc.Sim.Cash != cash - 1355)
            {
                Fail(sc, "no fake income or product ready");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-pilot", "surum-075");

            if (!MenuQa071.Click(sc, "SaveLab") || !ChapterSave.LoadInto(sc.Sim.State) || !sc.Sim.State.GetDict("team").GetDict("lab").GetBool("ready", false))
            {
                Fail(sc, "v15 reload");
                yield break;
            }
            if (!MenuQa071.Click(sc, "Rollback") || sc.Sim.Hosts.GetDict("assign").GetString(inc, "") != "annex" || sc.Sim.State.GetDict("team").GetDict("lab").GetList("served").Count > 0)
            {
                Fail(sc, "direct hosting restore");
                yield break;
            }
            if (!MenuQa071.Click(sc, "Pilot") || sc.Sim.State.GetDict("team").GetDict("lab").GetString("mode", "") != "lab")
            {
                Fail(sc, "fresh lab window required");
                yield break;
            }
            for (var i = 0; i < 24; i++)
            {
                if (sc.Sim.State.GetDict("team").GetDict("lab").GetInt("test", 0) >= 3) break;
                if (!MenuQa071.Click(sc, "HourLab")) { Fail(sc, "retest hour"); yield break; }
            }
            if (!MenuQa071.Click(sc, "Pilot") || sc.Sim.State.GetDict("team").GetDict("lab").GetString("mode", "") != "pilot" || sc.Sim.State.GetDict("team").GetDict("lab").GetInt("pilot", 0) != 0 || sc.Sim.State.GetDict("team").GetDict("lab").GetList("served").Count > 0)
            {
                Fail(sc, "fresh pilot");
                yield break;
            }
            if (!MenuQa071.Click(sc, "SaveLab") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("team").GetDict("lab").GetString("mode", "") != "pilot" || sc.Sim.State.GetDict("team").GetDict("lab").GetInt("pilot", 0) != 0)
            {
                Fail(sc, "fresh pilot reload");
                yield break;
            }
            Debug.Log($"LAB_ROUTE_OK {tag} {cash} -> {sc.Sim.Cash}");
            Application.Quit(0);
        }

        public static void Fail(Menu080 sc, string msg)
        {
            Debug.LogError($"LAB_ROUTE_FAIL {msg}");
            Application.Quit(1);
        }
    }
}
