using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
using SaaSGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using CoreInt2 = SaaSGame.Core.Int2;

public static class FullSmokeAudit
{
    private static int _pass;
    private static int _fail;
    private static readonly List<string> _logs = new List<string>();
    private static readonly List<string> _jobTempLeaks = new List<string>();
    private static readonly List<string> _compilerWarnings = new List<string>();

    private static readonly Regex CompilerWarningRx = new Regex(@"\bwarning\s+CS\d{4}\b|\bUAC\d{4}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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

    private static void CheckDropdownsIn(Transform root, string contextName, params string[] expectedNames)
    {
        if (root == null)
        {
            Check(false, $"Dropdowns in {contextName}", "root is null");
            return;
        }
        var dds = root.GetComponentsInChildren<TMP_Dropdown>(true);
        var byName = new Dictionary<string, TMP_Dropdown>(StringComparer.Ordinal);
        foreach (var dd in dds)
        {
            if (dd == null) continue;
            byName[dd.gameObject.name] = dd;
            bool ok = dd.template != null && dd.captionText != null && dd.itemText != null;
            Check(ok, $"TMP_Dropdown '{dd.gameObject.name}' in {contextName} has template/captionText/itemText",
                $"template={dd.template != null} caption={dd.captionText != null} itemText={dd.itemText != null}");
        }
        foreach (var exp in expectedNames)
        {
            Check(byName.ContainsKey(exp), $"Expected TMP_Dropdown '{exp}' present in {contextName}");
        }
    }

    private static void ScanStartupLogForWarningsAndLeaks()
    {
        var logPath = Application.consoleLogPath;
        if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath)) return;
        try
        {
            using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (line.StartsWith("[AUDIT", StringComparison.Ordinal)) continue;
                if (line.IndexOf("JobTempAlloc", StringComparison.OrdinalIgnoreCase) >= 0)
                    _jobTempLeaks.Add("StartupLog: " + line);
                else if (CompilerWarningRx.IsMatch(line))
                    _compilerWarnings.Add("StartupLog: " + line);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AUDIT INFO] Could not scan consoleLogPath: {ex.Message}");
        }
    }

    [MenuItem("SaaSGame/QA/Full Smoke Audit")]
    public static void Run()
    {
        _pass = 0;
        _fail = 0;
        _logs.Clear();
        _jobTempLeaks.Clear();
        _compilerWarnings.Clear();
        ScanStartupLogForWarningsAndLeaks();
        Application.logMessageReceived += OnLog;

        try
        {
            // 0. CoreHooks EditMode initialization & static assets (FounderController, LiberationSans SDF, OnInput chain)
            SafeStep("CoreHooks.EnsureInitialized() in EditMode", () =>
            {
                CoreHooks.EnsureInitialized();
                Check(CoreHooks.Initialized, "CoreHooks.Initialized == true");
                Check(ChapterSave.OfficeCrewValid != null, "ChapterSave.OfficeCrewValid bound");
                Check(ChapterSave.FounderSetupValid != null, "ChapterSave.FounderSetupValid bound");
                Check(Shift.OfficeCrewVacantRecord != null, "Shift.OfficeCrewVacantRecord bound");
                Check(LiveHardware.CrewProjectedTask != null, "LiveHardware.CrewProjectedTask bound");
            });

            SafeStep("FounderController.controller has all 5 states", () =>
            {
                var ctrl = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController") as AnimatorController
                    ?? AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Resources/kurucu_03/FounderController.controller");
                Check(ctrl != null, "FounderController.controller loaded");
                if (ctrl != null)
                {
                    var states = ctrl.layers[0].stateMachine.states;
                    var stateClips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
                    foreach (var cs in states)
                    {
                        if (cs.state != null) stateClips[cs.state.name] = cs.state.motion as AnimationClip;
                    }
                    foreach (var (sName, wantLoop) in new[] { ("Idle", true), ("Walk", true), ("Sit", false), ("Work", true), ("Coffee", true) })
                    {
                        Check(stateClips.TryGetValue(sName, out var clip) && clip != null && clip.isLooping == wantLoop,
                            $"FounderController state '{sName}' (loop={wantLoop})",
                            clip == null ? "missing" : $"clip={clip.name} isLooping={clip.isLooping}");
                    }
                }
            });

            SafeStep("Dynamic LiberationSans SDF populates Turkish & arrow glyphs", () =>
            {
                var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                Check(font != null, "LiberationSans SDF loaded");
                if (font != null)
                {
                    Check(font.atlasPopulationMode == AtlasPopulationMode.Dynamic, "LiberationSans SDF Dynamic mode", $"mode={font.atlasPopulationMode}");
                    Check(font.sourceFontFile != null, "LiberationSans SDF sourceFontFile != null");
                    const string glyphs = "ğĞşŞıİ→↑↓";
                    bool added = font.TryAddCharacters(glyphs, out string missing);
                    Check(added && string.IsNullOrEmpty(missing) && font.HasCharacters(glyphs),
                        "LiberationSans SDF populates Turkish & arrow glyphs (ğĞşŞıİ→↑↓)",
                        $"added={added} missing='{missing}'");
                }
            });

            SafeStep("Menu080.OnInput overrides Main.OnInput & InputHandled prevents double-dispatch", () =>
            {
                Type[] chain = { typeof(Menu071), typeof(Menu072), typeof(Menu073), typeof(Menu074), typeof(Menu075), typeof(Menu076), typeof(Menu077), typeof(Menu078), typeof(Menu079), typeof(Menu080) };
                foreach (var t in chain)
                {
                    var onInput = t.GetMethod("OnInput", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    Check(onInput != null && onInput.GetBaseDefinition().DeclaringType == typeof(Main) && (onInput.Attributes & MethodAttributes.VtableLayoutMask) == 0,
                        $"{t.Name}.OnInput overrides Main.OnInput without NewSlot");
                }
                var m80 = typeof(Menu080).GetMethod("OnInput", BindingFlags.Instance | BindingFlags.Public);
                Check(m80 != null && m80.DeclaringType == typeof(Menu080), "Menu080 declares override OnInput");
                var inputHandledField = typeof(Main).GetField("InputHandled", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(inputHandledField != null && inputHandledField.FieldType == typeof(bool), "Main.InputHandled bool field present");
                var unhand71 = typeof(Menu071).GetMethod("OnUnhandledKeyInput", BindingFlags.Instance | BindingFlags.Public);
                Check(unhand71 != null && unhand71.GetBaseDefinition().DeclaringType == typeof(Main), "Menu071.OnUnhandledKeyInput overrides Main.OnUnhandledKeyInput");
            });

            SafeStep("NodeHelpers.SetStandardTransparency configures Built-in RP Standard _Mode == 3", () =>
            {
                var mat = NodeHelpers.CreateStandardMaterial(Color.white);
                try
                {
                    NodeHelpers.SetStandardTransparency(mat, new Color(0.2f, 0.6f, 0.8f, 0.45f));
                    Check(Mathf.Approximately(mat.GetFloat("_Mode"), 3f), "SetStandardTransparency sets _Mode == 3");
                    Check(mat.renderQueue == (int)RenderQueue.Transparent, "SetStandardTransparency sets Transparent renderQueue", $"queue={mat.renderQueue}");
                    Check(mat.IsKeywordEnabled("_ALPHABLEND_ON"), "SetStandardTransparency enables _ALPHABLEND_ON");
                }
                finally
                {
                    NodeHelpers.SafeDestroy(mat);
                }
            });

            // 1. Open Menu.unity
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
            Check(menu != null, "Menu.unity has Menu080");
            if (menu == null) return;
            Check(menu.Tool == "box_room", "Menu.unity serialized Tool == box_room", $"actual={menu.Tool}");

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

            // 5. Navigate to Create / Founder Setup & check Specialty dropdown
            SafeStep("Nav('create') draws FounderSetup + Specialty TMP_Dropdown", () =>
            {
                menu.Nav("create");
                CheckDropdownsIn(menu.Paper, "FounderSetup", "Specialty");
            });
            Check(menu.Stage == "create", "Stage == create", $"actual={menu.Stage}");
            int createButtons = menu.Paper != null ? menu.Paper.GetComponentsInChildren<Button>(true).Length : 0;
            Check(createButtons >= 2, "Create screen has buttons", $"count={createButtons}");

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

            // Check courtyard pond water Built-in RP Standard transparency (_Mode == 3)
            SafeStep("Courtyard pond water has Standard _Mode == 3 transparency", () =>
            {
                Check(menu.Courtyard != null, "Courtyard exists");
                int transparentWaterMats = 0;
                if (menu.Courtyard != null)
                {
                    foreach (var r in menu.Courtyard.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r != null ? r.sharedMaterial : null;
                        if (mat != null && mat.shader != null && mat.shader.name == "Standard"
                            && mat.HasProperty("_Mode") && Mathf.Approximately(mat.GetFloat("_Mode"), 3f)
                            && mat.color.a < 0.95f)
                        {
                            transparentWaterMats++;
                        }
                    }
                }
                Check(transparentWaterMats > 0, "Courtyard has Built-in Standard transparent pond/water material (_Mode == 3)", $"count={transparentWaterMats}");
            });

            // 7. Advance simulation clock via OnTick
            var mBefore = menu.Sim.Office.GetDouble("minute", 540.0);
            menu.Sim.Office["speed"] = 4;
            SafeStep("OnTick advances simulation clock", () =>
            {
                for (int i = 0; i < 60; i++) menu.OnTick(0.1f);
            });
            var mAfter = menu.Sim.Office.GetDouble("minute", 540.0);
            Check(mAfter > mBefore, "Clock minute increased after OnTick(6s @ 4x)", $"before={mBefore:F2} after={mAfter:F2}");

            // 8. Check turnaround scenario seeds items + employee & RackPanel / CrewRoster / HybridPlanner / QuickInspector dropdowns
            SafeStep("Turnaround seeds items, staff & dropdown templates (RackPanel, OfficeManagement, HybridPlanner)", () =>
            {
                menu.Nav("title");
                menu.BeginOffice(profile, "turnaround", false);
                int itemCount = menu.Data().GetDict("items").Count;
                Check(itemCount >= 2, "Studio items seeded in turnaround (desk + rack)", $"items={itemCount}");

                // OfficeManagement CrewRoster dropdown (CrewPriority*)
                menu.Nav("company");
                menu.ManagementMenu.ShowGroup(menu, 2);
                menu.Section(3);
                CheckDropdownsIn(menu.Paper, "OfficeManagement.Staff.Roster");
                bool hasCrewPriority = false;
                foreach (var dd in menu.Paper.GetComponentsInChildren<TMP_Dropdown>(true))
                {
                    if (dd != null && dd.gameObject.name.StartsWith("CrewPriority", StringComparison.Ordinal))
                    {
                        hasCrewPriority = true;
                        break;
                    }
                }
                Check(hasCrewPriority, "OfficeManagement.Staff.Roster has CrewPriority dropdown");

                // HybridPlanner dropdowns (HybridDesk, HybridWorker)
                menu.ManagementMenu.OpenHybrid(menu);
                CheckDropdownsIn(menu.Paper, "HybridPlanner", "HybridDesk", "HybridWorker");

                // RackPanel dropdowns (RackMoveTarget_*)
                ModularRacks.MigrateFromStudio(menu.Sim.State);
                menu.ManagementMenu.OpenRacks(menu);
                CheckDropdownsIn(menu.Paper, "RackPanel");
                menu.Nav("play");
            });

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

            // 11. Build mode toggle + WorkstationMenu dropdowns + Glass wall/window transparency + Heatmap overlay transparency
            SafeStep("Build mode, WorkstationMenu dropdowns, Glass transparency & Heatmap transparency", () =>
            {
                menu.Building = true;
                menu.ChooseTool("station");
                menu.Refresh();
                Check(menu.Building, "Building == true");

                // Select first desk with PC and verify WorkstationMenu TemplatePicker (station) & EmployeePicker (select)
                string deskId = "";
                foreach (var kv in menu.Data().GetDict("items"))
                {
                    if (kv.Value is Dictionary<string, object> it && it.GetString("kind", "") == "desk")
                    {
                        deskId = kv.Key;
                        break;
                    }
                }
                CheckDropdownsIn(menu.Paper, "WorkstationMenu.Station", "TemplatePicker");
                if (!string.IsNullOrEmpty(deskId))
                {
                    menu.ChooseTool("select");
                    menu.SelectedItem = deskId;
                    menu.Refresh();
                    CheckDropdownsIn(menu.Paper, "WorkstationMenu.Select", "EmployeePicker");
                }
                menu.SelectedItem = "";
                menu.Building = false;
                menu.Refresh();

                // QuickInspector dropdowns
                if (!string.IsNullOrEmpty(deskId))
                {
                    menu.Quick.OpenStation(menu, deskId);
                    CheckDropdownsIn(menu.Paper, "QuickInspector.Desk", "QuickEmployeePicker");
                    menu.Quick.Close(menu);
                }

                // Heatmap transparency (_Mode == 3)
                menu.ToggleHeatmap();
                menu.StudioSet.SyncHeatmap(menu.Data(), true);
                int heatmapTransparent = 0;
                if (menu.StudioSet.HeatmapNode != null)
                {
                    foreach (var r in menu.StudioSet.HeatmapNode.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r != null ? r.sharedMaterial : null;
                        if (mat != null && mat.HasProperty("_Mode") && Mathf.Approximately(mat.GetFloat("_Mode"), 3f))
                            heatmapTransparent++;
                    }
                }
                Check(heatmapTransparent > 0, "Heatmap overlay uses Built-in Standard transparency (_Mode == 3)", $"count={heatmapTransparent}");
                menu.ToggleHeatmap();
            });

            // 12. Notifications drawer
            SafeStep("Notifications drawer open/close", () =>
            {
                menu.OfficeHudRef.NotificationsOpened = true;
                menu.Refresh();
                menu.OfficeHudRef.NotificationsOpened = false;
                menu.Refresh();
            });

            // 13. Real Movement, Zoom, POV Move, and Build Placement + Glass Wall/Window tests on empty_lot
            SafeStep("EmptyLot movement, zoom, POV, build & glass wall/window transparency", () =>
            {
                menu.Nav("title");
                menu.BeginOffice(profile, "garage", true);

                var startPos = menu.Person.transform.position;
                var walkTarget = startPos + new Vector3(2.4f, 0f, 1.8f);
                var walked = menu.WalkToPoint(walkTarget, true);
                Check(walked && menu.Route.Count > 0, "EmptyLot WalkToPoint produces route", $"route={menu.Route.Count}");
                for (int i = 0; i < 45; i++) menu.OnTick(0.1f);
                var movedDist = Vector3.Distance(startPos, menu.Person.transform.position);
                Check(movedDist > 0.5f, "EmptyLot founder actually moved > 0.5m", $"dist={movedDist:F2}m from={startPos} to={menu.Person.transform.position}");

                // Zoom in & out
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

                // Build Mode: enclosed box_room with office_glass + window + door + floor + station
                menu.Building = true;
                menu.Sim.Office["speed"] = 1;
                var cashBefore = menu.Sim.Cash;
                var fCell = StudioLayout.Cell(new System.Numerics.Vector3(menu.Person.transform.position.x + 3.0f, 0f, menu.Person.transform.position.z + 3.0f));
                var edges = FreeformWalls.BoxEdges(new CoreInt2(fCell.X, fCell.Y), new CoreInt2(fCell.X + 3, fCell.Y + 3));
                var rawEdges = new List<object>(edges.Count);
                foreach (var ek in edges) rawEdges.Add(ek);
                menu.FreeWallType = "office_glass";
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "add_walls",
                    ["edges"] = rawEdges,
                    ["kind"] = "office",
                    ["type"] = "office_glass",
                };
                menu.Pinned = true;
                menu.ConfirmLayout();
                Check(menu.Sim.Cash < cashBefore, "Build box_room (add_walls) spent cash", $"before={cashBefore} after={menu.Sim.Cash} reason={menu.PlacementReason()}");
                Check(FreeformWalls.DetectRooms(menu.Data(), typeof(StudioLayout)).Count >= 1, "box_room enclosed a room");

                // Add glass door & window on edges
                var firstEdge = edges[0];
                var secondEdge = edges[1];
                menu.Candidate = new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = firstEdge, ["door"] = true, ["door_type"] = "glass" };
                menu.Pinned = true;
                menu.ConfirmLayout();
                menu.Candidate = new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = secondEdge, ["window"] = true };
                menu.Pinned = true;
                menu.ConfirmLayout();
                menu.SyncStudio();

                int glassShellCount = 0;
                if (menu.StudioSet.Shell != null)
                {
                    foreach (var r in menu.StudioSet.Shell.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r != null ? r.sharedMaterial : null;
                        if (mat != null && mat.HasProperty("_Mode") && Mathf.Approximately(mat.GetFloat("_Mode"), 3f) && mat.color.a < 0.95f)
                            glassShellCount++;
                    }
                }
                Check(glassShellCount > 0, "Glass walls/windows in StudioSet.Shell use Built-in Standard transparency (_Mode == 3)", $"count={glassShellCount}");

                var cashBeforeFloor = menu.Sim.Cash;
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "set_floors",
                    ["floor"] = menu.FloorType,
                    ["cells"] = new List<object>
                    {
                        new List<object> { fCell.X + 1, fCell.Y + 1 },
                        new List<object> { fCell.X + 2, fCell.Y + 1 },
                    },
                };
                menu.Pinned = true;
                menu.ConfirmLayout();
                Check(menu.Sim.Cash < cashBeforeFloor, "Build set_floors spent cash", $"before={cashBeforeFloor} after={menu.Sim.Cash}");

                var cashBeforeDesk = menu.Sim.Cash;
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = "desk",
                    ["pos"] = new List<object> { fCell.X + 1, fCell.Y + 1 },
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

            // 15. Check Main.unity scene loads cleanly & verify ResolutionPicker TMP_Dropdown
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            var main = UnityEngine.Object.FindAnyObjectByType<Main>();
            Check(main != null, "Main.unity has Main component");
            if (main != null)
            {
                SafeStep("Main.OnReady() + ResolutionPicker TMP_Dropdown", () =>
                {
                    main.OnReady();
                    Check(main.ResolutionPicker != null, "Main.ResolutionPicker != null");
                    if (main.ResolutionPicker != null)
                    {
                        Check(main.ResolutionPicker.template != null && main.ResolutionPicker.captionText != null && main.ResolutionPicker.itemText != null,
                            "Main.ResolutionPicker has template/captionText/itemText",
                            $"template={main.ResolutionPicker.template != null} caption={main.ResolutionPicker.captionText != null} itemText={main.ResolutionPicker.itemText != null}");
                    }
                });
                Check(main.IsoCamera != null && main.IsoCamera.enabled, "Main IsoCamera enabled");
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;

            if (_logs.Count > 0)
            {
                _fail += _logs.Count;
                foreach (var l in _logs)
                    Debug.LogError($"[AUDIT FAIL - CAPTURED ERROR] {l}");
            }
            if (_jobTempLeaks.Count > 0)
            {
                _fail += _jobTempLeaks.Count;
                foreach (var jt in _jobTempLeaks)
                    Debug.LogError($"[AUDIT FAIL - JOB_TEMP_ALLOC] {jt}");
            }
            if (_compilerWarnings.Count > 0)
            {
                _fail += _compilerWarnings.Count;
                foreach (var cw in _compilerWarnings)
                    Debug.LogError($"[AUDIT FAIL - COMPILER_WARNING] {cw}");
            }

            Debug.Log($"[AUDIT SUMMARY] PASS={_pass} FAIL={_fail} LOG_ERRORS={_logs.Count} JOB_TEMP_LEAKS={_jobTempLeaks.Count} COMPILER_WARNINGS={_compilerWarnings.Count}");
        }

        if (_fail > 0 && Application.isBatchMode)
            EditorApplication.Exit(2);
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (string.IsNullOrEmpty(condition) || condition.StartsWith("[AUDIT", StringComparison.Ordinal))
            return;

        if (condition.IndexOf("JobTempAlloc", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            _jobTempLeaks.Add($"{type}: {condition}");
        }
        else if (CompilerWarningRx.IsMatch(condition))
        {
            _compilerWarnings.Add($"{type}: {condition}");
        }

        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
        {
            _logs.Add($"{type}: {condition}");
        }
    }
}
