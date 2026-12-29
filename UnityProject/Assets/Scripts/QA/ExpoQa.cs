using System.Collections;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;

namespace SaaSGame.QA
{
    /// <summary>
    /// Expo (0.7.8) QA route validating demo prep, prototype/skip branches,
    /// sunset protection, calendar settlement, and v18 reload integrity.
    /// Translated from scripts/qa/expo_qa.gd.
    /// </summary>
    public static class ExpoQa
    {
        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var userDir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!userDir.Contains("/inceleme/surum-078/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            DisplayPrefs.Choice(0);
            var en = tag.StartsWith("en");
            DisplayText.Change(en ? "en" : "tr");
            MenuQa071.ExpoExample(sc);

            var t = sc.Sim.State.GetDict("team");
            var market = t.GetDict("market");
            var e = t.GetDict("expo");
            if (sc.Stage != "expo" || market.GetInt("period", 0) != 0) { Fail(sc, "announced Q1"); yield break; }

            var skip = tag.Contains("skip");
            var trial = skip ? "skip" : (en ? "prototype" : "demo");
            var result = skip ? "skipped" : (en ? "limited" : "verified");

            if (!skip && !en)
            {
                if (!MenuQa071.Click(sc, "ExpoDemo") || !string.IsNullOrEmpty(e.GetString("decision", "")))
                {
                    Fail(sc, "unverified entry denied");
                    yield break;
                }
                for (var i = 0; i < 2; i++)
                {
                    if (!MenuQa071.Click(sc, "ExpoPrep") || !MenuQa071.Click(sc, "ExpoSupport")
                        || t.GetDict("plan").GetString("virtual", "") != "expo_check"
                        || !MenuQa071.Click(sc, "ExpoHour"))
                    {
                        Fail(sc, "conflicting support and real hour");
                        yield break;
                    }
                }
                if (e.GetInt("prepared", 0) != 2 || e.GetList("evidence").Count != 2)
                {
                    Fail(sc, "verified prep evidence");
                    yield break;
                }
            }

            var cash = sc.Sim.Cash;
            yield return MenuQa071.Shot(sc, tag, "01-announcement", "surum-078");
            if (!MenuQa071.Click(sc, skip ? "ExpoSkip" : (en ? "ExpoProto" : "ExpoDemo")) || e.GetString("decision", "") != trial)
            {
                Fail(sc, "actual branch");
                yield break;
            }
            var fee = skip ? 0 : (en ? 85 : 175);
            if (sc.Sim.Cash != cash - fee || sc.Sim.TeamAction("expo_demo"))
            {
                Fail(sc, "one fee");
                yield break;
            }

            if (en)
            {
                if (!MenuQa071.Click(sc, "ExpoMarket") || !MenuQa071.Click(sc, "Sunset") || !MenuQa071.Click(sc, "Expo"))
                {
                    Fail(sc, "paid fair with sunset setup");
                    yield break;
                }
                while (market.GetInt("period", 0) < 2)
                    if (!MenuQa071.Click(sc, "ExpoHour")) { Fail(sc, "real contract term"); yield break; }
                if (!MenuQa071.Click(sc, "ExpoMarket") || !MenuQa071.Click(sc, "CloseProduct") || market.GetBool("closed", false) || !MenuQa071.Click(sc, "Expo"))
                {
                    Fail(sc, "paid booth cannot be stranded");
                    yield break;
                }
                if (!MenuQa071.Click(sc, "ExpoSave") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("team").GetDict("expo").GetBool("settled", false))
                {
                    Fail(sc, "unsettled booth v18 reload");
                    yield break;
                }
                t = sc.Sim.State.GetDict("team");
                market = t.GetDict("market");
                e = t.GetDict("expo");
            }

            while (market.GetInt("period", 0) < 4)
                if (!MenuQa071.Click(sc, "ExpoHour")) { Fail(sc, "real calendar"); yield break; }
            if (!e.GetBool("settled", false) || e.GetString("result", "") != result || e.GetInt("fee", -1) != fee || sc.Sim.TeamAction("expo_try") || market.GetInt("goodwill", 0) != 0)
            {
                Fail(sc, "event/cutoff/no penalty");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-event", "surum-078");
            if (!MenuQa071.Click(sc, "ExpoSave") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("team").GetDict("expo").GetString("result", "") != result)
            {
                Fail(sc, "event replay");
                yield break;
            }

            e = sc.Sim.State.GetDict("team").GetDict("expo");
            t = sc.Sim.State.GetDict("team");
            market = t.GetDict("market");
            if (result == "verified")
            {
                cash = sc.Sim.Cash;
                var income = market.GetInt("revenue", 0);
                if (!e.GetBool("lead", false) || !MenuQa071.Click(sc, "ExpoAnnex") || e.GetBool("lead", false) || sc.Sim.Cash != cash || market.GetInt("revenue", 0) != income)
                {
                    Fail(sc, "qualified signed pilot but no immediate receipt");
                    yield break;
                }
                if (!MenuQa071.Click(sc, "ExpoHour") || market.GetInt("revenue", 0) != income || sc.Sim.TeamAction("market_fair_accept|rack"))
                {
                    Fail(sc, "next service hour still not billed");
                    yield break;
                }
                if (!MenuQa071.Click(sc, "ExpoSave") || !ChapterSave.LoadInto(sc.Sim.State) || sc.Sim.State.GetDict("team").GetDict("expo").GetBool("lead", false))
                {
                    Fail(sc, "lead not reissued");
                    yield break;
                }
            }
            else if (e.GetBool("issued", false) || e.GetBool("lead", false))
            {
                Fail(sc, "false opportunity");
                yield break;
            }

            Debug.Log($"EXPO_ROUTE_OK {tag} decision={trial} result={result} fee={fee} period={market.GetInt("period", 0)}");
            Application.Quit(0);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"EXPO_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
