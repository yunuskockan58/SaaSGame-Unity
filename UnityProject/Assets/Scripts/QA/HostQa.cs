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
    /// Host room (0.7.3) QA route verifying atomic assignment, outage isolation,
    /// cooling purchase, and reload accounting.
    /// Translated from scripts/qa/host_qa.gd.
    /// </summary>
    public static class HostQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-073/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(tag.EndsWith("1920x1080") ? 0 : 1);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.HostsExample(sc);

            if (sc.Stage != "hosts" || sc.Sim.Hosts.GetDict("assign").Count != 2)
            {
                Debug.LogError("gate or real two customers");
                Application.Quit(1);
                yield break;
            }

            var initial = sc.Sim.Cash;
            string[] events = { "rack", "booking_rota_01rack", "booking_rota_01annex", "Hour", "Isolate", "Hour" };
            foreach (var ev in events)
            {
                if (!MenuQa071.Click(sc, ev))
                {
                    Debug.LogError($"button {ev}");
                    Application.Quit(2);
                    yield break;
                }
            }
            var incId = sc.Sim.Goal.GetString("inc_id", "");
            if (sc.Sim.Hosts.GetDict("assign").GetString(HostRoom.ROTA, "") != "rack"
                || sc.Sim.Hosts.GetDict("service").GetInt(HostRoom.ROTA, 0) != 100
                || sc.Sim.Hosts.GetDict("service").GetInt(incId, 0) != 200)
            {
                Debug.LogError("failed atomic assignment or outage isolation");
                Application.Quit(3);
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "01-host-isolation", "surum-073");

            var cool = tag.StartsWith("en") ? "tower" : "wall";
            string[] coolEvents = { "Isolate", cool, "Hour", "Store", "Exit", "Hosts" };
            foreach (var ev in coolEvents)
            {
                if (!MenuQa071.Click(sc, ev))
                {
                    Debug.LogError($"button {ev}");
                    Application.Quit(4);
                    yield break;
                }
            }
            if (!ChapterSave.LoadInto(sc.Sim.State)
                || sc.Sim.Hosts.GetString("extra", "") != cool
                || sc.Sim.Cash != initial - 950 - HostRoom.PRICE.GetInt(cool, 0))
            {
                Debug.LogError("reload/accounting");
                Application.Quit(5);
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-cooling", "surum-073");
            Debug.Log($"HOST_ROUTE_OK {tag} initial={initial} final={sc.Sim.Cash} room={sc.Sim.Hosts.GetDouble("temp", 0.0)}");
            Application.Quit(0);
        }
    }
}
