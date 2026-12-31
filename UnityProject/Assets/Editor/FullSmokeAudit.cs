using System;
using System.Collections.Generic;
using System.Reflection;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class FullSmokeAudit
{
    private static int _pass;
    private static int _fail;
    private static readonly List<string> _logs = new List<string>();

    private static void Check(bool cond, string name, string detail = "")
    {
        if (cond)
        {
            _pass++;
            Debug.Log($"[AUDIT PASS] {name}{(string.IsNullOrEmpty(detail) ? "" : " :: " + detail)}");
        }
        else
        {
            _fail++;
            Debug.LogError($"[AUDIT FAIL] {name}{(string.IsNullOrEmpty(detail) ? "" : " :: " + detail)}");
        }
    }

    private static void SafeStep(string name, Action act)
    {
        try
        {
            act();
            Check(true, name);
        }
        catch (Exception ex)
        {
            Check(false, name, $"{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    public static void Run()
    {
        _pass = 0;
        _fail = 0;
        _logs.Clear();
        Application.logMessageReceived += OnLog;

        try
        {
            // 1. Open Menu.unity
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
            Check(menu != null, "Menu.unity has Menu080");
            if (menu == null) return;

            var es = UnityEngine.Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            Check(es != null, "Menu.unity has EventSystem");

            // 2. Boot Menu080.OnReady()
            SafeStep("Menu080.OnReady()", () => menu.OnReady());

            // 3. Check canvases & scalers
            var mainCanvas = menu.transform.Find("MainCanvas");
            Check(mainCanvas != null && !mainCanvas.gameObject.activeSelf, "MainCanvas hidden in Menu080",
                mainCanvas == null ? "null" : $"activeSelf={mainCanvas.gameObject.activeSelf}");

            var menuCanvas = menu.transform.Find("MenuCanvas");
            Check(menuCanvas != null && menuCanvas.gameObject.activeSelf, "MenuCanvas active");
            if (menuCanvas != null)
            {
                var cs = menuCanvas.GetComponent<CanvasScaler>();
                Check(cs != null && cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                    && Mathf.Approximately(cs.referenceResolution.x, 1280f)
                    && Mathf.Approximately(cs.referenceResolution.y, 720f),
                    "MenuCanvas CanvasScaler 1280x720 ScaleWithScreenSize",
                    cs == null ? "null" : $"{cs.uiScaleMode} {cs.referenceResolution}");
            }

            // 4. Title screen buttons
            Check(menu.Stage == "title", "Initial Stage == title", $"actual={menu.Stage}");
            Check(menu.StageCam != null && menu.StageCam.enabled, "StageCam enabled on title");
            int titleButtons = menu.Paper != null ? menu.Paper.GetComponentsInChildren<Button>(true).Length : 0;
            Check(titleButtons >= 2, "Title screen has interactive buttons", $"count={titleButtons}");
            Debug.Log($"[AUDIT INFO] Title buttons: {ListButtons(menu.Paper)}");

            // 5. Navigate to Create / Founder Setup
            SafeStep("Nav('create') draws FounderSetup", () => menu.Nav("create"));
            Check(menu.Stage == "create", "Stage == create", $"actual={menu.Stage}");
            int createButtons = menu.Paper != null ? menu.Paper.GetComponentsInChildren<Button>(true).Length : 0;
            Check(createButtons >= 2, "Create screen has buttons", $"count={createButtons}");
            Debug.Log($"[AUDIT INFO] Create buttons: {ListButtons(menu.Paper)}");

            // 6. Start a real garage scenario office
            var profile = new Dictionary<string, object>
            {
                ["company"] = "AuditCorp",
                ["name"] = "Yunus",
                ["skill"] = 0,
                ["color"] = 1,
            };
            SafeStep("BeginOffice(garage)", () => menu.BeginOffice(profile, "garage", false));
            Check(menu.Stage == "play", "Stage == play after BeginOffice", $"actual={menu.Stage}");
            Check(menu.Sim.Cash > 0, "Sim.Cash > 0 after BeginOffice", $"cash={menu.Sim.Cash}");
            Check(menu.IsoCamera != null && menu.IsoCamera.enabled, "IsoCamera enabled in play");
            Check(menu.StageCam != null && !menu.StageCam.enabled, "StageCam disabled in play");
            Check(menu.PovCamera != null && !menu.PovCamera.enabled, "PovCamera disabled in iso play");
            Check(menu.StudioSet != null && menu.StudioSet.gameObject.activeSelf, "StudioSet active in play");
            Debug.Log($"[AUDIT INFO] Play buttons: {ListButtons(menu.Paper)}");

            // 7. Advance simulation clock via OnTick
            var mBefore = menu.Sim.Office.GetDouble("minute", 540.0);
            menu.Sim.Office["speed"] = 4;
            SafeStep("OnTick advances simulation clock", () =>
            {
                for (int i = 0; i < 60; i++) menu.OnTick(0.1f);
            });
            var mAfter = menu.Sim.Office.GetDouble("minute", 540.0);
            Check(mAfter > mBefore, "Clock minute increased after OnTick(6s @ 4x)", $"before={mBefore:F2} after={mAfter:F2}");

            // 8. Check turnaround scenario actually seeds studio items + employee
            SafeStep("BeginOffice(turnaround) seeds items & staff", () =>
            {
                menu.Nav("title");
                menu.BeginOffice(profile, "turnaround", false);
            });
            int itemCount = menu.Data().GetDict("items").Count;
            Check(itemCount >= 2, "Studio items seeded in turnaround (desk + rack)", $"items={itemCount}");

            // 9. Camera toggle (Iso <-> Pov via real ToggleStudioCam)
            SafeStep("ToggleStudioCam() -> Pov", () => menu.ToggleStudioCam());
            Check(menu.Walk && menu.PovCamera != null && menu.PovCamera.enabled && !menu.IsoCamera.enabled, "PovCamera active after ToggleStudioCam()");
            SafeStep("ToggleStudioCam() -> Iso", () => menu.ToggleStudioCam());
            Check(!menu.Walk && menu.IsoCamera != null && menu.IsoCamera.enabled && !menu.PovCamera.enabled, "IsoCamera restored after second ToggleStudioCam()");

            // 10. Company Management Panel & sub-tabs
            SafeStep("Nav('company') opens management", () => menu.Nav("company"));
            Check(menu.Stage == "company", "Stage == company");
            SafeStep("Management: LoansOpen", () => { menu.ManagementMenu.LoansOpen = true; menu.Refresh(); menu.ManagementMenu.LoansOpen = false; });
            SafeStep("Management: FairsOpen", () => { menu.ManagementMenu.FairsOpen = true; menu.Refresh(); menu.ManagementMenu.FairsOpen = false; });
            SafeStep("Management: TechOpen", () => { menu.ManagementMenu.TechOpen = true; menu.Refresh(); menu.ManagementMenu.TechOpen = false; });
            SafeStep("Management: ChartsOpen", () => { menu.ManagementMenu.ChartsOpen = true; menu.Refresh(); menu.ManagementMenu.ChartsOpen = false; });
            SafeStep("Management: AnnualReportsOpen", () => { menu.ManagementMenu.AnnualReportsOpen = true; menu.Refresh(); menu.ManagementMenu.AnnualReportsOpen = false; });
            SafeStep("Return to play from company", () => menu.Nav("play"));

            // 11. Build mode toggle
            SafeStep("Toggle build mode ON", () => { menu.Building = true; menu.ChooseTool("station"); menu.Refresh(); });
            Check(menu.Building, "Building == true");
            SafeStep("Toggle build mode OFF", () => { menu.Building = false; menu.Refresh(); });

            // 12. Notifications drawer
            SafeStep("Notifications drawer open/close", () =>
            {
                menu.OfficeHudRef.NotificationsOpened = true;
                menu.Refresh();
                menu.OfficeHudRef.NotificationsOpened = false;
                menu.Refresh();
            });

            // 13. Real Movement, Zoom, POV Move, and Build Placement tests on empty_lot
            SafeStep("EmptyLot movement, zoom, POV & build", () =>
            {
                menu.Nav("title");
                menu.BeginOffice(profile, "garage", true);

                // Verify founder spawns inside walkable EmptyLotSpace
                var startPos = menu.Person.transform.position;
                var walkTarget = startPos + new Vector3(2.4f, 0f, 1.8f);
                var walked = menu.WalkToPoint(walkTarget, true);
                Check(walked && menu.Route.Count > 0, "EmptyLot WalkToPoint produces route", $"route={menu.Route.Count}");
                for (int i = 0; i < 45; i++) menu.OnTick(0.1f);
                var movedDist = Vector3.Distance(startPos, menu.Person.transform.position);
                Check(movedDist > 0.5f, "EmptyLot founder actually moved > 0.5m", $"dist={movedDist:F2}m from={startPos} to={menu.Person.transform.position}");

                // Trackpad/Wheel Zoom in & out
                var z0 = menu.IsoCamera.orthographicSize;
                menu.Orbit.ZoomStepBy(menu.IsoCamera, -2f, menu.Data());
                var zIn = menu.IsoCamera.orthographicSize;
                menu.Orbit.ZoomStepBy(menu.IsoCamera, 4f, menu.Data());
                var zOut = menu.IsoCamera.orthographicSize;
                Check(zIn < z0 && zOut > zIn, "OfficeCamera zoom in & zoom out work", $"z0={z0:F2} zIn={zIn:F2} zOut={zOut:F2}");

                // POV camera movement
                menu.ToggleStudioCam();
                var povStart = menu.PovCamera.transform.position;
                menu.MoveView(povStart + new Vector3(1.2f, 0f, 0f));
                var povMoved = Vector3.Distance(povStart, menu.PovCamera.transform.position);
                Check(povMoved > 0.2f, "POV MoveView actually moves camera", $"dist={povMoved:F2}m");
                menu.ToggleStudioCam();

                // Build Mode: lay floor_paint and place station on empty_lot
                menu.Building = true;
                menu.Sim.Office["speed"] = 1;
                var cashBefore = menu.Sim.Cash;
                var floorCell = StudioLayout.Cell(new System.Numerics.Vector3(menu.Person.transform.position.x + 3.0f, 0f, menu.Person.transform.position.z + 3.0f));
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "set_floors",
                    ["floor"] = menu.FloorType,
                    ["cells"] = new List<object>
                    {
                        new List<object> { floorCell.X, floorCell.Y },
                        new List<object> { floorCell.X + 1, floorCell.Y },
                    },
                };
                menu.Pinned = true;
                menu.ConfirmLayout();
                Check(menu.Sim.Cash < cashBefore, "Build set_floors spent cash", $"before={cashBefore} after={menu.Sim.Cash}");

                var cashBeforeDesk = menu.Sim.Cash;
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = "desk",
                    ["pos"] = new List<object> { floorCell.X, floorCell.Y },
                    ["rot"] = 0,
                    ["pc_tier"] = 0,
                };
                menu.Pinned = true;
                menu.ConfirmLayout();
                var placedItems = menu.Data().GetDict("items").Count;
                Check(placedItems >= 1 && menu.Sim.Cash < cashBeforeDesk, "Build put station placed item & spent cash", $"items={placedItems} cashBefore={cashBeforeDesk} cashAfter={menu.Sim.Cash}");
                menu.Building = false;
            });

            // 13b. Real Movement test on garage
            SafeStep("Garage WalkToPoint moves founder", () =>
            {
                menu.Nav("title");
                menu.BeginOffice(profile, "garage", false);
                var gStart = menu.Person.transform.position;
                var gWalked = menu.WalkToPoint(gStart + new Vector3(1.5f, 0f, 1.5f), true);
                Check(gWalked && menu.Route.Count > 0, "Garage WalkToPoint produces route", $"route={menu.Route.Count}");
                for (int i = 0; i < 40; i++) menu.OnTick(0.1f);
                var gDist = Vector3.Distance(gStart, menu.Person.transform.position);
                Check(gDist > 0.5f, "Garage founder actually moved > 0.5m", $"dist={gDist:F2}m from={gStart} to={menu.Person.transform.position}");
            });

            // 14. Pause & Settings & Slots & Return to Title
            SafeStep("Nav('pause')", () => menu.Nav("pause"));
            Check(menu.Stage == "pause", "Stage == pause");
            SafeStep("Nav('settings')", () => menu.Nav("settings"));
            Check(menu.Stage == "settings", "Stage == settings");
            SafeStep("Nav('slots')", () => menu.Nav("slots"));
            Check(menu.Stage == "slots", "Stage == slots");
            SafeStep("Nav('title')", () => menu.Nav("title"));
            Check(menu.Stage == "title", "Stage == title");

            // 14. Check Main.unity scene loads cleanly too
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            var main = UnityEngine.Object.FindAnyObjectByType<Main>();
            Check(main != null, "Main.unity has Main component");
            if (main != null)
            {
                SafeStep("Main.OnReady()", () => main.OnReady());
                Check(main.IsoCamera != null && main.IsoCamera.enabled, "Main IsoCamera enabled");
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            Debug.Log($"[AUDIT SUMMARY] PASS={_pass} FAIL={_fail} LOG_ERRORS={_logs.Count}");
            foreach (var l in _logs)
                Debug.LogError($"[AUDIT CAPTURED ERROR] {l}");
        }

        if (_fail > 0)
            EditorApplication.Exit(2);
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error)
        {
            if (condition.StartsWith("[AUDIT")) return;
            _logs.Add($"{type}: {condition}");
        }
    }

    private static string ListButtons(RectTransform root)
    {
        if (root == null) return "";
        var names = new List<string>();
        foreach (var b in root.GetComponentsInChildren<Button>(true))
            names.Add(b.name);
        return string.Join(", ", names);
    }
}
