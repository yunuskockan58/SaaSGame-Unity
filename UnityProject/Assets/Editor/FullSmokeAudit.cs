using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    private static string SavedCopy(Dictionary<string, object> state)
    {
        var prefix = System.IO.Path.Combine(Application.temporaryCachePath, "audit-launch-");
        return ChapterSave.SaveFrom(state, prefix) ? prefix + "0.json" : "";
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
                    Check(font.HasCharacters(glyphs), "LiberationSans SDF contains baked Turkish & arrow glyphs (ğĞşŞıİ→↑↓)");
                }
            });

            SafeStep("Menu080.OnInput overrides Main.OnInput & InputHandled prevents double-dispatch", () =>
            {
                Type[] chain = { typeof(Menu071), typeof(Menu080) };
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

            SafeStep("NodeHelpers.SetStandardTransparency configures a transparent URP material", () =>
            {
                var mat = NodeHelpers.CreateStandardMaterial(Color.white);
                try
                {
                    NodeHelpers.SetStandardTransparency(mat, new Color(0.2f, 0.6f, 0.8f, 0.45f));
                    Check(NodeHelpers.IsTransparent(mat), "SetStandardTransparency makes the material transparent");
                    Check(mat.renderQueue == (int)RenderQueue.Transparent, "SetStandardTransparency sets Transparent renderQueue", $"queue={mat.renderQueue}");
                    Check(mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), "SetStandardTransparency enables _SURFACE_TYPE_TRANSPARENT");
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
            Check(menu.transform.Find("MainCanvas") == null, "No legacy MainCanvas");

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

            // 6. Start a real new office
            var profile = new Dictionary<string, object>
            {
                ["company"] = "AuditCorp",
                ["name"] = "Yunus",
                ["skill"] = 0,
                ["color"] = 1,
            };
            SafeStep("BeginOffice(garage)", () => menu.BeginOffice(profile, false));
            Check(menu.Stage == "play", "Stage == play after BeginOffice", $"actual={menu.Stage}");
            Check(menu.Sim.Cash > 0, "Sim.Cash > 0 after BeginOffice", $"cash={menu.Sim.Cash}");
            Check(menu.IsoCamera != null && menu.IsoCamera.enabled, "IsoCamera enabled in play");
            Check(menu.StageCam != null && !menu.StageCam.enabled, "StageCam disabled in play");
            Check(menu.PovCamera != null && !menu.PovCamera.enabled, "PovCamera disabled in iso play");
            Check(menu.StudioSet != null && menu.StudioSet.gameObject.activeSelf, "StudioSet active in play");

            // Check courtyard pond water URP transparency
            SafeStep("Courtyard pond water has URP transparency", () =>
            {
                Check(menu.Courtyard != null, "Courtyard exists");
                int transparentWaterMats = 0;
                if (menu.Courtyard != null)
                {
                    foreach (var r in menu.Courtyard.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r != null ? r.sharedMaterial : null;
                        if (NodeHelpers.IsTransparent(mat)
                            && mat.color.a < 0.95f)
                        {
                            transparentWaterMats++;
                        }
                    }
                }
                Check(transparentWaterMats > 0, "Courtyard has URP transparent pond/water material", $"count={transparentWaterMats}");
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

            // 8. Check a running company has items + employee & RackPanel / CrewRoster / HybridPlanner / QuickInspector dropdowns
            SafeStep("Running company has items, staff & dropdown templates (RackPanel, OfficeManagement, HybridPlanner)", () =>
            {
                menu.Nav("title");
                QaCompany.Open(menu, profile);
                int itemCount = menu.Data().GetDict("items").Count;
                Check(itemCount >= 2, "Studio items in the running company (desk + rack)", $"items={itemCount}");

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

            Check(ReferenceEquals(menu.StudioSet.Sim, menu.Sim), "Office scene reads the running game");
            Check(menu.StudioSet.ModularRackMounts.Count == menu.Sim.ModularRacksBook.GetDict("racks").Count, "Every filled cabinet shows its units");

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

                // Heatmap transparency
                menu.ToggleHeatmap();
                menu.StudioSet.SyncHeatmap(menu.Data(), true);
                int heatmapTransparent = 0;
                if (menu.StudioSet.HeatmapNode != null)
                {
                    foreach (var r in menu.StudioSet.HeatmapNode.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r != null ? r.sharedMaterial : null;
                        if (NodeHelpers.IsTransparent(mat))
                            heatmapTransparent++;
                    }
                }
                Check(heatmapTransparent > 0, "Heatmap overlay uses URP transparency", $"count={heatmapTransparent}");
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
                menu.BeginOffice(profile, true);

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
                        if (NodeHelpers.IsTransparent(mat) && mat.color.a < 0.95f)
                            glassShellCount++;
                    }
                }
                Check(glassShellCount > 0, "Glass walls/windows in StudioSet.Shell use URP transparency", $"count={glassShellCount}");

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
                menu.BeginOffice(profile, false);
                var gStart = menu.Person.transform.position;
                var gWalked = menu.WalkToPoint(gStart + new Vector3(1.5f, 0f, 1.5f), true);
                Check(gWalked && menu.Route.Count > 0, "Garage WalkToPoint produces route", $"route={menu.Route.Count}");
                for (int i = 0; i < 40; i++) menu.OnTick(0.1f);
                var gDist = Vector3.Distance(gStart, menu.Person.transform.position);
                Check(gDist > 0.5f, "Garage founder actually moved > 0.5m", $"dist={gDist:F2}m from={gStart} to={menu.Person.transform.position}");
            });

            // 13c. The player's own product: setup screen, garage launch, one decision, report
            foreach (var rent in new[] { true, false })
                SafeStep($"Garage launch (rent={rent})", () =>
                {
                    menu.Nav("title");
                    menu.BeginOffice(profile, false);
                    var sim = menu.Sim;
                    sim.Offer(0);
                    Check(OfficeClock.Start(sim.State, "client"), "First client job starts");
                    OfficeClock.Advance(sim.State, 300, true);
                    Check(sim.Phase == 2, "Client job delivered", $"phase={sim.Phase}");
                    menu.ProductSetup.Open(menu);
                    Check(menu.Paper.Find(ProductSetup.Panel) != null && menu.LaunchPending(), "Setup screen opens and the clock waits");
                    menu.ProductSetup.Close(menu);
                    Check(!menu.LaunchPending() && !ProductIdentity.Chosen(sim.State), "Setup can be cancelled");
                    menu.ProductSetup.Open(menu);
                    menu.Paper.GetComponentInChildren<TMPro.TMP_InputField>().text = "Makasla";
                    menu.ProductSetup.Save(menu);
                    Check(ProductPortfolioPanel.NameOf(menu, "booking") == "Makasla", "Product carries the player's name");
                    Check(sim.Office.GetString("job", "") == "product", "Setup starts the product job");
                    OfficeClock.Advance(sim.State, 360, true);
                    Check(sim.Phase == 5, "Product is built", $"phase={sim.Phase}");
                    var cash = sim.Cash;
                    var view = menu.Orbit.TargetSize;
                    menu.Garage.Open(menu);
                    Check(menu.Garage.Now == GarageLaunch.Step.Ready && sim.Phase == 5, "Launch waits for the player");
                    menu.Garage.Publish(menu);
                    for (var i = 0; i < 200 && menu.Garage.Now != GarageLaunch.Step.Decide; i++) menu.OnTick(0.05f);
                    Check(menu.Garage.Now == GarageLaunch.Step.Decide && sim.Cash == cash + 250, "Countdown and wave lead to the decision", $"step={menu.Garage.Now}");
                    Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Game can be saved during the launch");
                    if (rent) menu.Garage.Decide(menu, true);
                    for (var i = 0; i < 500 && menu.Garage.Now != GarageLaunch.Step.Result; i++) menu.OnTick(0.05f);
                    Check(menu.Garage.Now == GarageLaunch.Step.Result && sim.Phase == 3, "Launch ends with a result", $"step={menu.Garage.Now}");
                    Check(sim.Cash == cash + (rent ? 290 : 250) && sim.Load == (rent ? 2 : 1), "Launch money and customers", $"cash={cash}->{sim.Cash} load={sim.Load}");
                    menu.Garage.Close(menu);
                    Check(!menu.LaunchPending() && menu.Paper.Find(GarageLaunch.Panel) == null, "Office is back after the launch");
                    Check(Mathf.Approximately(menu.Orbit.TargetSize, view), "Camera goes back to where it was");
                });

            // 13d. The launch day of a further product: three decisions, by hand and left to the team, resumed from the middle
            foreach (var way in new[] { "play", "team", "resume" })
                SafeStep($"Launch day ({way})", () =>
                {
                    menu.Nav("title");
                    QaCompany.Open(menu, profile);
                    var sim = menu.Sim;
                    sim.Cash = 5000;
                    Check(ProductPortfolio.Activate(sim.State, "logpulse").GetBool("ok", false), "A second product can be released");
                    menu.OnTick(0.05f);
                    Check(menu.Launch.Now == BigLaunch.Step.Ready && menu.Paper.Find(BigLaunch.Panel) != null, "Launch day opens by itself", $"step={menu.Launch.Now}");
                    Check(menu.Paper.Find("ProductLaunchOverlay") == null, "The old report card stays away");
                    var cash = sim.Cash;
                    var start = LaunchDay.Base(sim.State);
                    if (way == "team") menu.Launch.LeaveToTeam(menu);
                    else
                    {
                        menu.Launch.Publish(menu);
                        foreach (var option in new[] { "rent", "announce", "" })
                        {
                            for (var i = 0; i < 400 && menu.Launch.Now != BigLaunch.Step.Decide; i++) menu.OnTick(0.05f);
                            Check(menu.Launch.Now == BigLaunch.Step.Decide, $"Decision comes up ({option})", $"step={menu.Launch.Now}");
                            if (option != "") menu.Launch.Decide(menu, option);
                            if (way == "resume" && option == "rent")
                            {
                                Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Launch day can be saved halfway");
                                menu.Launch.Abort(menu);
                                menu.OnTick(0.05f);
                                Check(menu.Launch.Now == BigLaunch.Step.Decide && LaunchDay.Next(sim.State) == "bugs", "It continues at the next decision");
                            }
                        }
                    }
                    for (var i = 0; i < 700 && menu.Launch.Now != BigLaunch.Step.Result; i++) menu.OnTick(0.05f);
                    Check(menu.Launch.Now == BigLaunch.Step.Result, "Launch day ends with a result", $"step={menu.Launch.Now}");
                    Check(sim.Cash == cash - (way == "team" ? 0 : LaunchDay.RentCost), "Only the chosen option costs money", $"{cash}->{sim.Cash}");
                    Check(ProductPortfolio.Pending(sim.State).GetInt("score", -1) == Mathf.Clamp(start + LaunchDay.Points(sim.State), 0, 100), "Score is preparation plus decisions");
                    menu.Launch.Close(menu);
                    Check(!menu.LaunchPending() && menu.Paper.Find(BigLaunch.Panel) == null && menu.Crew.Staged.Count == 0 && menu.StudioSet.ShownLoad < 0f, "Office is back after launch day");
                });

            // 13e. Preparing a release: talks, ten points, three features, release
            foreach (var audience in ProductIdentity.Audiences)
                SafeStep($"Prepare a release ({audience})", () =>
                {
                    menu.Nav("title");
                    QaCompany.Open(menu, profile);
                    var sim = menu.Sim;
                    ProductIdentity.Set(sim.State, "Makasla", 0, 0, "clinic", audience);
                    menu.ManagementMenu.OpenRoute(menu, "studio");
                    Check(menu.Paper.GetComponentsInChildren<Button>().All(b => b.name != "StudioPresetIdeal"), "No button gives the answer away");
                    Check(!QaCompany.Click(menu, "StudioMore_ux"), "Ten points cannot be exceeded");
                    Check(QaCompany.Click(menu, "StudioLess_ux") && !QaCompany.Click(menu, "StudioRelease"), "A release needs all ten points");
                    for (var i = 0; i < 3; i++) Check(QaCompany.Click(menu, "StudioInterview"), $"Talk {i + 1}");
                    Check(sim.Time == 5 && !QaCompany.Click(menu, "StudioInterview"), "Three talks cost three hours", $"time={sim.Time}");
                    QaCompany.PrepareRelease(menu, 3);
                    var draft = ProductStudioPanel.EnsureDraft(menu).GetList("features");
                    Check(draft.Count == 3, "Three features chosen");
                    foreach (var f in new[] { "mobile_ui", "two_factor", "live_reports", "open_api" }.Where(f => !draft.Contains(f)).Take(1)) QaCompany.Click(menu, "StudioFeat_" + f);
                    Check(ProductStudioPanel.EnsureDraft(menu).GetList("features").Count == 3, "A fourth feature is refused");
                    Check(!QaCompany.Click(menu, "StudioDay_4"), "No release on a Saturday");
                    Check(QaCompany.Click(menu, "StudioRelease"), "Release goes out");
                    Check(menu.News.Active && menu.LaunchPending() && menu.Paper.Find(ReleaseNews.Panel) != null, "The news card opens and the clock waits");
                    Check(QaCompany.Click(menu, "NewsClose") && !menu.LaunchPending(), "The news card closes");
                    var score = ProductStudio.Snapshot(sim.State).GetDict("latest").GetInt("score", 0);
                    Check(score >= 45, "Listening pays off", $"score={score}");
                    Check(CustomerTaste.Clues(sim.State, "booking") == 0, "Customers want something new next time");
                    Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Game can be saved after the release");
                    sim.Time = 8;
                    sim.Cash = 5000;
                    menu.Refresh();
                    Check(QaCompany.Click(menu, "StudioDay_2") && QaCompany.Click(menu, "StudioRelease") && ProductStudio.HasPendingQa(sim.State) && !menu.News.Active, "A release can be planned two days ahead");
                    menu.Nav("play");
                    menu.OnTick(0.05f);
                    for (var i = 0; i < 2; i++)
                    {
                        Check(OfficeClock.NextDay(sim.State), $"Day {i + 1} passes");
                        Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Game can be saved while people wait");
                    }
                    menu.OnTick(0.05f);
                    Check(menu.News.Active && ProductStudio.Snapshot(sim.State).GetDict("latest").GetInt("waiting", 0) > 0, "The planned version goes live with a waiting list");
                    menu.News.Close(menu, true);
                    Check(!menu.LaunchPending() && menu.Stage == "company", "The card leads to the leads");
                });

            // 13f. A bad launch opens a goal and a good version closes it
            SafeStep("Comeback", () =>
            {
                menu.Nav("title");
                QaCompany.Open(menu, profile);
                var sim = menu.Sim;
                ProductIdentity.Set(sim.State, "Makasla", 0, 0, "salon", "small");
                sim.Cash = 9000;
                menu.Nav("play");
                Check(menu.Paper.Find("ComebackCard") == null, "No goal without a bad launch");
                ProductStudioPanel.OpenFor(menu, "booking");
                foreach (var axis in new[] { "ux", "perf", "security" })
                    while (QaCompany.Click(menu, "StudioLess_" + axis)) QaCompany.Click(menu, "StudioMore_efficiency");
                Check(QaCompany.Click(menu, "StudioRelease") && Comeback.Urgent(sim.State).HasValue, "A bad version opens the goal");
                Check(QaCompany.Click(menu, "NewsRecover") && !menu.LaunchPending() && menu.Paper.Find(ReleaseNews.Panel) == null, "The card leads to the preparation page");
                var time = sim.Time;
                Check(QaCompany.Click(menu, "StudioInterview") && sim.Time == time, "Unhappy customers cost no hours");
                menu.Nav("play");
                Check(menu.Paper.Find("ComebackCard") != null && QaCompany.Click(menu, "ComebackGo"), "The goal is on the office screen");
                Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Game can be saved with an open goal");
                sim.Queue = 5;
                QaCompany.PrepareRelease(menu, 3);
                Check(QaCompany.Click(menu, "StudioDay_2") && QaCompany.Click(menu, "StudioRelease"), "The next version is planned");
                menu.Nav("play");
                menu.OnTick(0.05f);
                for (var i = 0; i < 2; i++) OfficeClock.NextDay(sim.State);
                menu.OnTick(0.05f);
                var latest = ProductStudio.Snapshot(sim.State).GetDict("latest");
                Check(menu.News.Active && latest.ContainsKey("recovered") && !Comeback.Urgent(sim.State).HasValue, "A good version reaches the goal", $"score={latest.GetInt("score", 0)}");
                menu.News.Close(menu);
                Check(menu.Paper.Find("ComebackCard") == null, "The goal leaves the screen");
                Check(ChapterSave.ReadPath(SavedCopy(sim.State)).Count > 0, "Game can be saved after the comeback");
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

        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);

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
