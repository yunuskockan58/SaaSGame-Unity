using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.QA
{
    /// <summary>
    /// Physical plant (0.13.0) QA route validating server room build, AC failure throttling,
    /// save/load topology parity, dual-rack customer assignment, and annex relocation.
    /// Translated from scripts/qa/plant_qa.gd.
    /// </summary>
    public static class PlantQa
    {
        public static void Fail(Menu080 sc, string why)
        {
            Debug.LogError($"PLANT_ROUTE_FAIL {why}");
            Application.Quit(1);
        }

        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-0130/qa-"))
            {
                Fail(sc, "isolated profile required");
                yield break;
            }
            var sized = true;
            yield return MenuQa071.NativeSize(sc, tag, ok => sized = ok);
            if (!sized) yield break;

            DisplayPrefs.Choice(tag.EndsWith("1920x1080") ? 0 : 1);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.HostsExample(sc);
            if (sc.Stage != "hosts" || sc.Sim.Hosts.GetDict("assign").Count != 2)
            {
                Fail(sc, "old signed client fixture");
                yield break;
            }

            sc.Nav("play");
            var start = sc.Sim.Cash;
            sc.ToggleBuild();
            yield return StudioQa.DragWorld(sc, StudioQa.Ground(3, 1), StudioQa.Ground(7, 5));
            if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, "room"); yield break; }

            (string kind, int gx, int gz)[] items = { ("rack", 6, 3), ("ac", 6, 5), ("ac", 7, 5) };
            foreach (var it in items)
            {
                if (!MenuQa071.BuildTool(sc, it.kind)) { Fail(sc, "catalog"); yield break; }
                yield return StudioQa.ClickWorld(sc, StudioQa.Ground(it.gx, it.gz));
                if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, $"place {it.kind}"); yield break; }
            }
            sc.ToggleBuild();
            yield return StudioQa.ClickWorld(sc, StudioQa.Ground(6, 3, 0.40f));

            var cost = 256 + 135 + 2 * 92;
            if (sc.SelectedItem != "i1" || !MenuQa071.Click(sc, "Mountannex") || sc.Sim.Hosts.GetDict("plant").GetString("annex", "") != "i1" || sc.Sim.Cash != start - cost)
            {
                Fail(sc, "mount/one charge");
                yield break;
            }

            for (var i = 0; i < 8; i++)
                if (!MenuQa071.Click(sc, "PlantHour")) { Fail(sc, "service clock"); yield break; }

            var healthy = sc.Sim.Hosts.GetDict("plant").GetDouble("temp", 22.0);
            var id = sc.Sim.Goal.GetString("inc_id", "");
            if (sc.Sim.Hosts.GetDict("service").GetInt(id, 0) != 800) { Fail(sc, "signed customer service"); yield break; }
            yield return MenuQa071.Shot(sc, tag, "01-healthy", "surum-0130");

            foreach (var x in new[] { 6, 7 })
            {
                yield return StudioQa.ClickWorld(sc, StudioQa.Ground(x, 5, 1.56f) + new Vector3(0f, 0f, 0.205f));
                if (MenuQa071.FindButton(sc, "FanTest") != null)
                {
                    if (!MenuQa071.Click(sc, "FanTest")) { Fail(sc, "actual AC failure"); yield break; }
                }
                else
                {
                    if (string.IsNullOrEmpty(sc.SelectedItem)
                        || !sc.Sim.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = sc.SelectedItem }))
                    {
                        Fail(sc, "actual AC failure");
                        yield break;
                    }
                    sc.Refresh();
                }
            }
            for (var i = 0; i < 18; i++)
                if (!MenuQa071.Click(sc, "PlantHour")) { Fail(sc, "degraded clock"); yield break; }

            if (HostRoom.Health(sc.Sim.Hosts, id) != "slow" || sc.Sim.Hosts.GetDict("service").GetInt(id, 0) >= 2600)
            {
                Fail(sc, "no SLA consequence");
                yield break;
            }
            yield return StudioQa.ClickWorld(sc, StudioQa.Ground(6, 3, 0.40f));
            yield return MenuQa071.Shot(sc, tag, "02-throttled", "surum-0130");

            var beforeJson = JsonHelper.Stringify(sc.Sim.Hosts);
            var cash = sc.Sim.Cash;
            if (!ChapterSave.SaveFrom(sc.Sim.State) || !ChapterSave.LoadInto(sc.Sim.State) || JsonHelper.Stringify(sc.Sim.Hosts) != beforeJson || cash != sc.Sim.Cash)
            {
                Fail(sc, "save/load exact topology, heat and service");
                yield break;
            }

            sc.OpenRoom();
            if (!MenuQa071.Click(sc, "rack") || sc.Sim.Cash != cash - 950) { Fail(sc, "paid second host"); yield break; }
            sc.Nav("play");
            sc.ToggleBuild();
            if (!MenuQa071.BuildTool(sc, "rack")) { Fail(sc, "second shell catalog"); yield break; }
            yield return StudioQa.ClickWorld(sc, StudioQa.Ground(4, 4));
            if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, "second cabinet"); yield break; }
            sc.ToggleBuild();
            yield return StudioQa.ClickWorld(sc, StudioQa.Ground(4, 4, 0.78f));

            if (sc.SelectedItem != "i4"
                || !MenuQa071.Click(sc, "Mountrack")
                || !MenuQa071.Click(sc, "NextPlantClient")
                || !MenuQa071.Click(sc, "PlantClient" + HostRoom.ROTA))
            {
                Fail(sc, "second signed customer in placed host");
                yield break;
            }
            if (sc.Sim.Hosts.GetDict("assign").GetString(HostRoom.ROTA, "") != "rack"
                || sc.Sim.Hosts.GetDict("plant").GetString("rack", "") != "i4"
                || sc.Sim.Hosts.GetDict("plant").GetString("annex", "") != "i1"
                || sc.Sim.Cash != cash - 1085)
            {
                Fail(sc, "single attribution/charge");
                yield break;
            }

            yield return MenuQa071.Shot(sc, tag, "03-dual-customer", "surum-0130");
            Debug.Log($"PLANT_ROUTE_OK {tag} healthy={healthy} paid={start - cash}");
            Application.Quit(0);
        }
    }
}
