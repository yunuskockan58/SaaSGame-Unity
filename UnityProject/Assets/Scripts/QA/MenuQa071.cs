using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.QA
{
    /// <summary>
    /// Menu 0.7.1 QA helper providing UI button lookup, click simulation,
    /// screenshot capture, assertion guards, and coroutine-driven smoke flow.
    /// Translated from scripts/qa/menu_qa_071.gd.
    /// </summary>
    public static class MenuQa071
    {
        public static IEnumerator NativeSize(Menu080 sc, string tag, Action<bool> done)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                done?.Invoke(true);
                yield break;
            }
            var expected = tag.EndsWith("1920x1080") ? new Vector2Int(1920, 1080) : new Vector2Int(1280, 720);
            Screen.SetResolution(expected.x, expected.y, FullScreenMode.Windowed);
            yield return null;
            yield return new WaitForEndOfFrame();
            if (Screen.width != expected.x || Screen.height != expected.y)
            {
                Debug.LogError($"QA framebuffer size mismatch [{Screen.width}x{Screen.height} vs {expected.x}x{expected.y}]");
                Application.Quit(1);
                done?.Invoke(false);
                yield break;
            }
            Debug.Log($"QA_FRAMEBUFFER {Screen.width}x{Screen.height}");
            done?.Invoke(true);
        }

        public static Button FindButton(Menu080 sc, string id, bool byText = false)
        {
            if (sc == null || sc.Paper == null) return null;
            foreach (var b in sc.Paper.GetComponentsInChildren<Button>(true))
            {
                if (byText)
                {
                    var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                    if (lbl != null && lbl.text.StartsWith(id)) return b;
                }
                else if (b.gameObject.name == id)
                {
                    return b;
                }
            }
            return null;
        }

        public static bool Click(Menu080 sc, string id, bool byText = false)
        {
            var b = FindButton(sc, id, byText);
            if (b == null || !b.interactable)
            {
                Debug.LogError($"MISSING_OR_DISABLED {id}");
                return false;
            }
            b.onClick.Invoke();
            return true;
        }

        public static Button FindBuildConfirm(Menu080 sc)
            => FindButton(sc, "ConfirmTool") ?? FindButton(sc, "BuildConfirm");

        public static bool ClickBuildConfirm(Menu080 sc)
            => FindButton(sc, "ConfirmTool") != null ? Click(sc, "ConfirmTool") : Click(sc, "BuildConfirm");

        public static bool ClickBuildCancel(Menu080 sc)
            => FindButton(sc, "CancelTool") != null ? Click(sc, "CancelTool") : Click(sc, "BuildCancel");

        public static bool BuildTool(Menu080 sc, string id)
        {
            var toolId = id == "room" ? "box_room" : id;
            var category = toolId switch
            {
                "box_room" or "free_wall" or "free_door" or "free_window" or "floor_paint" => 0,
                "station" or "desk" or "pc" or "chair" or "parts" => 1,
                "rack" or "ac" or "coffee" or "plant" or "floor_lamp" or "wall_lamp" or "sofa" or "meeting" => 2,
                "select" or "move" or "style" or "copy_bp" or "place_bp" => 3,
                "bulldoze" or "undo" => 4,
                _ => -1,
            };
            if (category < 0 || !Click(sc, $"BuildCat{category}")) return false;
            return FindButton(sc, $"Tool_{toolId}") != null
                ? Click(sc, $"Tool_{toolId}")
                : Click(sc, "Tool" + id);
        }

        public static IEnumerator Shot(Menu080 sc, string tag, string k, string versionDir = "surum-071")
        {
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var dir = Path.Combine(Application.dataPath, "..", "inceleme", versionDir);
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"{tag}-{k}.png");
            UnityEngine.ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"MENU_CAPTURE {path} {Screen.width}x{Screen.height}");
        }

        public static bool Expect(Menu080 sc, bool truth, string message)
        {
            if (!truth)
            {
                Debug.LogError($"MENU_QA_FAIL {message}");
                Application.Quit(1);
            }
            return truth;
        }

        public static void LoadFixtureIfPresent(Menu080 sc, string relativeFixtureDir)
        {
            var fixtureDir = Path.Combine(Application.dataPath, "..", relativeFixtureDir);
            if (!Directory.Exists(fixtureDir)) return;
            for (var i = 0; i < 2; i++)
            {
                var src = Path.Combine(fixtureDir, $"chapter{i}.json");
                if (File.Exists(src))
                    File.WriteAllBytes($"{ChapterSave.DefaultPath}{i}.json", File.ReadAllBytes(src));
            }
            ChapterSave.LoadInto(sc.Sim.State);
        }

        public static void HostsExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/hosts-v13");
            sc.OpenRoom();
            sc.Refresh();
        }

        public static void TeamExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/team-v14");
            sc.OpenTeamPage();
            sc.Refresh();
        }

        public static void LabExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/lab-v15");
            sc.OpenLab();
            sc.Refresh();
        }

        public static void RecoveryExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/recovery-v16");
            sc.OpenRecovery();
            sc.Refresh();
        }

        public static void MarketExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/market-v17");
            sc.OpenMarket();
            sc.Refresh();
        }

        public static void ExpoExample(Menu080 sc)
        {
            LoadFixtureIfPresent(sc, "tests/fixtures/expo-v18");
            sc.OpenExpo();
            sc.Refresh();
        }

        public static void CompanyExample(Menu080 sc, string mode)
        {
            LoadFixtureIfPresent(sc, mode == "tech" ? "tests/fixtures/company-tech-v19" : "tests/fixtures/company-boutique-v19");
            sc.OpenContinuation();
            sc.Refresh();
        }

        public static void StudioExample(Menu080 sc)
        {
            sc.BeginOffice(new Dictionary<string, object>());
            sc.SyncStudio();
            sc.Refresh();
        }

        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var userDir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!userDir.Contains("/inceleme/surum-071/qa-"))
            {
                Debug.LogError("Menu QA requires disposable launcher profile.");
                Application.Quit(5);
                yield break;
            }
            var en = tag.StartsWith("en");
            DisplayPrefs.Choice(tag.EndsWith("1920x1080") ? 0 : 1);
            yield return new WaitForSecondsRealtime(0.4f);

            var cont = FindButton(sc, "Continue");
            if (!Expect(sc, sc.Stage == "title" && cont != null && !cont.interactable, "fresh title")) yield break;
            yield return Shot(sc, tag, "01-title");

            if (!Expect(sc, Click(sc, "Settings") && Click(sc, "Back") && Click(sc, "New"), "title settings and new")) yield break;
            if (!Expect(sc, sc.Stage == "company" && sc.Sim.Cash == 900, "first workspace")) yield break;
            yield return Shot(sc, tag, "03-jobs");

            var offers = new List<Button>();
            foreach (var b in sc.Paper.GetComponentsInChildren<Button>(true))
            {
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null && lbl.text.Contains("$720")) offers.Add(b);
            }
            if (!Expect(sc, offers.Count == 1, "one real clinic offer")) yield break;
            offers[0].onClick.Invoke();
            if (!Expect(sc, sc.Sim.Phase == 1, "offer started")) yield break;

            sc.Sim.Branch(true);
            sc.Sim.Activate();
            sc.Sim.CapacityDecision(true);
            sc.Sim.OpenTeamDay();
            for (var i = 0; i < 3; i++) sc.Sim.FinishTeamDay();
            sc.Sim.OpenHosting();
            sc.Sim.SelectHosting(2);
            if (!Expect(sc, sc.Sim.Phase == 11 && Click(sc, "Tab2") && Click(sc, "Asset0"), "eligible hosting catalogue")) yield break;
            var cash = sc.Sim.Cash;
            if (!Expect(sc, Click(sc, "ReviewInstall") && sc.Sim.Cash == cash && Click(sc, "ConfirmInstall") && sc.Sim.Cash == cash - 125, "real purchase with free review")) yield break;
            var again = FindButton(sc, "ReviewInstall");
            if (!Expect(sc, again != null && !again.interactable, "no duplicate charge")) yield break;

            var fixtureDir = Path.Combine(Application.dataPath, "..", "tests", "fixtures", "renewal-v10");
            for (var i = 0; i < 2; i++)
            {
                var srcPath = Path.Combine(fixtureDir, $"chapter{i}.json");
                if (!Expect(sc, File.Exists(srcPath), "old v10 fixture exists")) yield break;
                File.WriteAllBytes($"{ChapterSave.DefaultPath}{i}.json", File.ReadAllBytes(srcPath));
            }
            sc.Nav("title");
            if (!Expect(sc, Click(sc, "Continue") && sc.Sim.Phase == 39 && sc.Sim.Cash == 4248, "genuine prior v10 resume")) yield break;
            if (!Expect(sc, Click(sc, en ? "Open company" : "Şirket hedefini", true) && sc.Sim.Phase == 40, "late game action reachable")) yield break;
            Debug.Log($"MENU_QA_OK {tag} install=125 prior_v10=4248 phase=40");
            Application.Quit(0);
        }
    }
}
