using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CoreInt2 = SaaSGame.Core.Int2;

public static class CaptureUnityScreens
{
    // Optional command line switches: -shotWidth 1280 -shotLang en -shotDir Screens720en
    private static string Switch(string name, string fallback)
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
    }

    private static float _aspect = 16f / 9f;
    private static int UiWidth => int.Parse(Switch("-shotWidth", "1600"));
    private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", Switch("-shotDir", "Screens")));

    [MenuItem("SaaSGame/QA/Capture Screens")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        string prevLocale = DisplayText.Locale;
        try
        {
            DisplayText.Change("tr");
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
            if (menu == null) throw new Exception("Menu080 not found");
            menu.OnReady();

            var menuCanvas = menu.transform.Find("MenuCanvas")?.GetComponent<Canvas>();

            // 01_title.png
            Capture(menu, menuCanvas, menu.StageCam, "01_title.png");

            // 02_founder_setup.png
            menu.Nav("create");
            FounderSetup.Paint(menu, 1);
            Capture(menu, menuCanvas, FindEnabledCamera(menu), "02_founder_setup.png");

            // 03_empty_lot_play.png
            var profile = new Dictionary<string, object>
            {
                ["company"] = "BulutLab",
                ["name"] = "Yunus",
                ["skill"] = 0,
                ["color"] = 1,
            };
            menu.BeginOffice(profile, true);
            Capture(menu, menuCanvas, menu.IsoCamera, "03_empty_lot_play.png");

            // 04_build_mode_preview.png
            menu.Building = true;
            menu.BuildCategory = 0;
            menu.Tool = "box_room";
            var pPos = menu.Person != null ? menu.Person.transform.position : Vector3.zero;
            var fCell = StudioLayout.Cell(new System.Numerics.Vector3(pPos.x + 1.8f, 0f, pPos.z + 1.8f));
            var previewEdges = FreeformWalls.BoxEdges(new CoreInt2(fCell.X, fCell.Y), new CoreInt2(fCell.X + 4, fCell.Y + 3));
            var previewEdgeList = new List<object>(previewEdges.Count);
            foreach (var ek in previewEdges) previewEdgeList.Add(ek);
            menu.FreeWallType = "office_half_glass";
            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "add_walls",
                ["edges"] = previewEdgeList,
                ["kind"] = "office",
                ["type"] = "office_half_glass",
            };
            menu.Pinned = true;
            menu.StudioSet.Preview(menu.Data(), menu.Candidate, true, true);
            menu.Refresh();
            Capture(menu, menuCanvas, menu.IsoCamera, "04_build_mode_preview.png");

            // 05_built_studio_play.png (confirm room, add door + window + floor + desk + pc + coffee)
            menu.ConfirmLayout();
            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "set_wall_door",
                ["edge"] = previewEdges[2],
                ["door"] = true,
                ["door_type"] = "glass",
            };
            menu.Pinned = true;
            menu.ConfirmLayout();

            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "set_wall_window",
                ["edge"] = previewEdges[1],
                ["window"] = true,
            };
            menu.Pinned = true;
            menu.ConfirmLayout();

            var floorCells = new List<object>();
            for (int x = fCell.X; x <= fCell.X + 4; x++)
                for (int y = fCell.Y; y <= fCell.Y + 3; y++)
                    floorCells.Add(new List<object> { x, y });
            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "set_floors",
                ["floor"] = "wood",
                ["cells"] = floorCells,
            };
            menu.Pinned = true;
            menu.ConfirmLayout();

            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pos"] = new List<object> { fCell.X + 1, fCell.Y + 1 },
                ["rot"] = 0,
                ["pc_tier"] = 1,
            };
            menu.Pinned = true;
            menu.ConfirmLayout();

            menu.Candidate = new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "coffee",
                ["pos"] = new List<object> { fCell.X + 3, fCell.Y + 1 },
                ["rot"] = 0,
            };
            menu.Pinned = true;
            menu.ConfirmLayout();

            foreach (var (kind, dx, dy) in new[] { ("floor_lamp", 0, 3), ("wall_lamp", 4, 0), ("plant", 4, 3) })
            {
                menu.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = kind,
                    ["pos"] = new List<object> { fCell.X + dx, fCell.Y + dy },
                    ["rot"] = 0,
                };
                menu.Pinned = true;
                menu.ConfirmLayout();
            }

            menu.Building = false;
            menu.SyncStudio();
            menu.Crew?.Sync(menu.Sim, true);
            menu.Refresh();
            Capture(menu, menuCanvas, menu.IsoCamera, "05_built_studio_play.png");

            // 05b_office_close.png: same room without the interface, zoomed in
            var iso = menu.IsoCamera;
            var wideSize = iso.orthographicSize;
            var widePos = iso.transform.position;
            var roomAt = StudioLayout.Ground(new System.Numerics.Vector2(fCell.X + 2.5f, fCell.Y + 2f));
            iso.transform.position = new Vector3(roomAt.X, 0.5f, roomAt.Z) - iso.transform.forward * 20f;
            var wasOrtho = iso.orthographic;
            iso.orthographic = true;
            iso.orthographicSize = 1.9f;
            Capture(menu, null, iso, "05b_office_close.png");
            iso.transform.position = widePos;
            iso.orthographicSize = wideSize;
            iso.orthographic = wasOrtho;

            // 06_jobs_panel.png
            menu.Nav("company");
            menu.Section(0);
            Capture(menu, menuCanvas, menu.IsoCamera, "06_jobs_panel.png");

            // 07_staff_roster.png
            menu.Sim.Recruit("dev", 0, 0);
            menu.Crew?.Sync(menu.Sim, true);
            menu.ManagementMenu.Category = 2;
            menu.Section(3);
            Capture(menu, menuCanvas, menu.IsoCamera, "07_staff_roster.png");

            // 08_shop_panel.png
            menu.ManagementMenu.InventoryActive = false;
            menu.Section(2);
            Capture(menu, menuCanvas, menu.IsoCamera, "08_shop_panel.png");

            // 09_quick_inspector.png
            string deskId = "";
            foreach (var kv in menu.Data().GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> it && it.GetString("kind", "") == "desk")
                {
                    deskId = kv.Key;
                    break;
                }
            }
            menu.Nav("play");
            if (!string.IsNullOrEmpty(deskId))
            {
                menu.Quick.OpenStation(menu, deskId);
                menu.Refresh();
            }
            Capture(menu, menuCanvas, menu.IsoCamera, "09_quick_inspector.png");

            // 10_settings_tr_en.png
            menu.Quick.Clear();
            DisplayText.Change("en");
            menu.Nav("settings");
            Capture(menu, menuCanvas, menu.StageCam != null && menu.StageCam.enabled ? menu.StageCam : menu.IsoCamera, "10_settings_tr_en.png");

            Debug.Log("[CAPTURE_OK] All 10 screenshots saved to " + OutDir);
        }
        finally
        {
            DisplayText.Change(string.IsNullOrEmpty(prevLocale) ? "tr" : prevLocale);
            EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
        }
    }

    /// <summary>Every page of the side panel, plus a list of texts that do not fit their box.</summary>
    [MenuItem("SaaSGame/QA/Capture Management")]
    public static void Management()
    {
        Directory.CreateDirectory(OutDir);
        var prevLocale = DisplayText.Locale;
        _measured = 0;
        var tight = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            DisplayText.Change(Switch("-shotLang", "tr"));
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
            menu.OnReady();
            QaCompany.Open(menu, new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 });
            var canvas = menu.transform.Find("MenuCanvas").GetComponent<Canvas>();
            var m = menu.ManagementMenu;
            void Shot(string name)
            {
                Capture(menu, canvas, menu.IsoCamera, name + ".png");
                CollectTight(menu.Paper, name, tight);
            }

            Shot("30_play");
            menu.OfficeHudRef.ToggleNotifications(menu);
            Shot("31_notifications");
            menu.OfficeHudRef.ToggleNotifications(menu);
            foreach (var route in new[] { "jobs", "studio", "subscribers", "prepaid", "datacenter", "racks", "maintenance", "vps", "managed", "marketing", "fairs", "tech", "milestones", "team", "policies", "shop", "finance", "loans", "charts", "annual" })
            {
                m.OpenRoute(menu, route);
                Shot("40_" + route);
            }
            foreach (var kv in menu.Sim.Studio.GetDict("items"))
            {
                if (!(kv.Value is Dictionary<string, object> row) || row.GetString("kind", "") != "rack") continue;
                var cash = menu.Sim.Cash;
                menu.Sim.Cash = 5000;
                foreach (var type in new[] { "server_1u", "nas_1u" }) ModularRacks.InstallModule(menu.Sim.State, kv.Key, type);
                menu.Sim.Cash = cash;
                menu.StudioSet.SyncModularRacks(menu.Data());
                m.OpenRacks(menu, kv.Key);
                Shot("45_rack_filled");
                menu.Nav("play");
                menu.SelectedItem = kv.Key;
                menu.Refresh();
                Shot("46_rack_card");
                menu.SelectedItem = "";
                break;
            }
            m.OpenRoute(menu, "team");
            m.ShowGroup(menu, 2);
            Shot("41_team_roster");
            m.OpenHybrid(menu);
            Shot("42_team_planner");
            menu.Nav("play");
            menu.ToggleBuild();
            for (var i = 0; i < Menu080.BuildGroups.Length; i++)
            {
                menu.SelectBuildGroup(i);
                Shot("43_build_" + i);
            }
            foreach (var tool in new[] { "free_window", "rug", "kitchen", "toilet" })
            {
                menu.ChooseTool(tool);
                Shot("43_build_" + tool);
            }
            menu.ToggleBuild();
            menu.Order("support");
            menu.OfficeHudRef.JobPopupOpen = true;
            menu.Refresh();
            Shot("44_job");
            Debug.Log($"[CAPTURE_OK] tight texts: {tight.Count} of {_measured}\n" + string.Join("\n", tight));
            File.WriteAllLines(Path.Combine(OutDir, "tight.txt"), tight);
        }
        finally
        {
            DisplayText.Change(string.IsNullOrEmpty(prevLocale) ? "tr" : prevLocale);
            EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
        }
    }

    /// <summary>Setup screen and every moment of the garage launch, in a small one-desk office.</summary>
    public static void Launch()
    {
        Directory.CreateDirectory(OutDir);
        var prevLocale = DisplayText.Locale;
        _measured = 0;
        var tight = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            DisplayText.Change(Switch("-shotLang", "tr"));
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
            menu.OnReady();
            var canvas = menu.transform.Find("MenuCanvas").GetComponent<Canvas>();
            foreach (var (name, aspect) in new[] { ("69_founder", 16f / 9f), ("69_founder_wide", 1474f / 686f) })
            {
                _aspect = aspect;
                menu.Nav("create");
                Capture(menu, canvas, menu.CreationCam, name + ".png");
                CollectTight(menu.Paper, name, tight);
            }
            _aspect = 16f / 9f;
            menu.BeginOffice(new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 }, false);
            void Shot(string name)
            {
                if (menu.Garage.Active(menu))
                {
                    for (var i = 0; i < 60; i++) menu.Orbit.Tick(menu.IsoCamera, 0.1f, menu.Data());
                    menu.FounderAnimator.enabled = false; // otherwise the render poses the body again and hides the gesture
                    menu.FounderAnimator.Update(0.01f);
                    // Editor shots all fall in one frame, so the body has to be told to follow its bones again.
                    foreach (var skin in menu.FounderMesh.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                    if (menu.FounderMesh.TryGetComponent<FounderGesture>(out var gesture)) gesture.Advance(0.9f);
                }
                Capture(menu, canvas, menu.IsoCamera, name + ".png");
                CollectTight(menu.Paper, name, tight);
            }

            var sim = menu.Sim;
            sim.Offer(0);
            OfficeClock.Start(sim.State, "client");
            OfficeClock.Advance(sim.State, 300, true);
            menu.Refresh();
            Shot("70_choose");
            menu.ProductSetup.Open(menu);
            Shot("71_setup_empty");
            ProductIdentity.Set(sim.State, "Şehrin Kuaförleri", 0, 3, "salon", "growing");
            menu.ProductSetup.Close(menu);
            menu.ProductSetup.Open(menu);
            Shot("72_setup_long");
            menu.ProductSetup.Save(menu);
            menu.OfficeHudRef.JobPopupOpen = true;
            menu.Refresh();
            Shot("73_building");
            menu.OfficeHudRef.JobPopupOpen = false;
            OfficeClock.Advance(sim.State, 360, true);
            menu.StopDesk();
            menu.Refresh();
            Shot("74_ready_office");
            menu.Garage.Open(menu);
            Shot("75_ready");
            menu.Garage.Publish(menu);
            menu.Garage.Preview(menu, GarageLaunch.Step.Count, 1.2f);
            Shot("76_count");
            menu.Garage.Preview(menu, GarageLaunch.Step.Wave, 3.6f);
            FounderGesture.Play(menu.FounderMesh, CrewAct.Cheer, 3f);
            Shot("77_wave");
            menu.Garage.Preview(menu, GarageLaunch.Step.Decide, 5f);
            FounderGesture.Play(menu.FounderMesh, CrewAct.Think, 9f);
            Shot("78_decide");
            menu.Garage.Decide(menu, true);
            Shot("79_after");
            menu.Garage.Preview(menu, GarageLaunch.Step.Result, 0f, true);
            Shot("80_result");
            menu.Garage.Close(menu);
            Shot("81_office");
            menu.ProductSetup.Open(menu);
            Shot("82_edit");
            menu.ProductSetup.Close(menu);
            QaCompany.Open(menu, new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 });
            ProductIdentity.Set(menu.Sim.State, "Şehrin Kuaförleri", 0, 3, "salon", "growing");
            foreach (var route in new[] { "jobs", "subscribers", "managed", "marketing", "studio", "datacenter", "milestones" })
            {
                menu.ManagementMenu.OpenRoute(menu, route);
                Shot("83_" + route);
            }
            menu.ManagementMenu.OpenRoute(menu, "studio");
            Shot("86_1_start");
            QaCompany.PrepareRelease(menu, 2);
            Shot("86_2_talks");
            QaCompany.PrepareRelease(menu, 3);
            Shot("86_3_plan");
            QaCompany.Click(menu, "StudioRelease");
            Shot("86_4_released");
            QaCompany.Click(menu, "NewsClose");
            menu.Sim.Time = 8;
            menu.Sim.Cash = 4000;
            QaCompany.PrepareRelease(menu, 3);
            QaCompany.Click(menu, "StudioDay_3");
            Shot("86_5_day");
            QaCompany.Click(menu, "StudioRelease");
            Shot("86_6_planned");
            menu.Nav("play");
            menu.OnTick(0.05f);
            for (var i = 0; i < 3; i++) OfficeClock.NextDay(menu.Sim.State);
            menu.OnTick(0.05f);
            Shot("86_7_news");
            QaCompany.Click(menu, "NewsClose");
            menu.ManagementMenu.OpenRoute(menu, "studio");
            Shot("86_8_after");
            menu.Sim.Time = 8;
            menu.Sim.Cash = 6000;
            menu.Sim.Queue = 5;
            menu.Refresh();
            foreach (var f in new[] { "live_reports", "open_api", "auto_scale" }) QaCompany.Click(menu, "StudioFeat_" + f);
            while (QaCompany.Click(menu, "StudioLess_ux") && QaCompany.Click(menu, "StudioMore_efficiency")) { }
            while (QaCompany.Click(menu, "StudioLess_security") && QaCompany.Click(menu, "StudioMore_efficiency")) { }
            QaCompany.Click(menu, "StudioRelease");
            Shot("87_1_bad");
            menu.News.Close(menu);
            menu.Nav("play");
            menu.Refresh();
            Shot("87_2_office");
            QaCompany.Click(menu, "ComebackGo");
            QaCompany.Click(menu, "StudioInterview");
            Shot("87_3_goal");
            QaCompany.PrepareRelease(menu, 3);
            QaCompany.Click(menu, "StudioDay_3");
            QaCompany.Click(menu, "StudioRelease");
            menu.Nav("play");
            menu.OnTick(0.05f);
            for (var i = 0; i < 5 && ProductStudio.HasPendingQa(menu.Sim.State); i++) OfficeClock.NextDay(menu.Sim.State);
            menu.OnTick(0.05f);
            Shot("87_4_won");
            menu.News.Close(menu);
            menu.Nav("company");
            Debug.Log($"[CAPTURE_OK] tight texts: {tight.Count} of {_measured}\n" + string.Join("\n", tight));
            foreach (var t in tight) Debug.Log("[CAPTURE_TIGHT] " + t);
        }
        finally
        {
            DisplayText.Change(string.IsNullOrEmpty(prevLocale) ? "tr" : prevLocale);
            EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
        }
    }

    private static int _measured;

    private static void CollectTight(Transform root, string page, ISet<string> found)
    {
        foreach (var label in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
        {
            if (string.IsNullOrWhiteSpace(label.text)) continue;
            label.ForceMeshUpdate();
            _measured++;
            if (DisplayText.Locale == "en" && label.text.IndexOfAny("çğışöüÇĞİŞÖÜ".ToCharArray()) >= 0)
                found.Add($"{page} | NOT TRANSLATED | {label.text.Replace("\n", " ")}");
            var box = label.rectTransform.rect;
            var bounds = label.textBounds.size;
            if (!label.isTextTruncated && bounds.x <= box.width + 2f && bounds.y <= box.height + 4f) continue;
            found.Add($"{page} | {label.transform.parent.name}/{label.name} | {label.fontSize:0} px | box {box.width:0}x{box.height:0} text {bounds.x:0}x{bounds.y:0}{(label.isTextTruncated ? " cut" : "")} | {label.text.Replace("\n", " ")}");
        }
    }

    /// <summary>A furnished office on the empty lot, for judging light and materials.</summary>
    [MenuItem("SaaSGame/QA/Capture Showcase")]
    public static void Showcase()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
        menu.OnReady();
        menu.BeginOffice(new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 }, true);
        menu.Sim.Cash = 90000;

        const int X = 4, Y = 0, W = 15, H = 9;
        void Do(Dictionary<string, object> a)
        {
            var why = menu.Sim.StudioReason(a);
            if (why != "" || !menu.Sim.StudioAction(a)) Debug.LogWarning($"[SHOWCASE] {a.GetString("op", "")} {a.GetString("kind", "")}: {why}");
        }
        void Wall(string type, string kind, IEnumerable<string> edges)
        {
            var list = new List<object>();
            foreach (var e in edges) list.Add(e);
            Do(new Dictionary<string, object> { ["op"] = "add_walls", ["edges"] = list, ["kind"] = kind, ["type"] = type });
        }
        IEnumerable<string> Row(int x0, int x1, int y)
        {
            for (var x = x0; x < x1; x++) yield return FreeformWalls.EdgeBetween(new CoreInt2(x, y - 1), new CoreInt2(x, y));
        }
        IEnumerable<string> Column(int y0, int y1, int x)
        {
            for (var y = y0; y < y1; y++) yield return FreeformWalls.EdgeBetween(new CoreInt2(x - 1, y), new CoreInt2(x, y));
        }
        void Put(string kind, int x, int y, int rot = 0, int tier = 0, int pc = -1, int display = -1)
        {
            var a = new Dictionary<string, object> { ["op"] = "put", ["kind"] = kind, ["pos"] = new List<object> { X + x, Y + y }, ["rot"] = rot, ["tier"] = tier, ["freeform"] = true };
            if (pc >= 0) a["pc_tier"] = pc;
            if (display >= 0) a["parts"] = new Dictionary<string, object> { ["monitor"] = display };
            Do(a);
        }

        Wall("office_std", "office", Row(X, X + W, Y));
        Wall("office_std", "office", Column(Y, Y + H, X));
        Wall("office_glass", "office", Row(X, X + W, Y + H));
        Wall("office_glass", "office", Column(Y, Y + H, X + W));
        Wall("office_glass", "office", Column(Y, Y + 4, X + 11));
        Wall("office_glass", "office", Row(X + 11, X + W, Y + 4));
        foreach (var y in new[] { 1, 2, 3, 4, 5 })
            Do(new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X - 1, Y + y), new CoreInt2(X, Y + y)), ["window"] = true });
        Do(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X + 11, Y + 3), new CoreInt2(X + 11, Y + 4)), ["door"] = true, ["door_type"] = "glass" });
        Do(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X + 7, Y + H - 1), new CoreInt2(X + 7, Y + H)), ["door"] = true, ["door_type"] = "glass" });
        var cells = new List<object>();
        for (var x = 0; x < 11; x++)
            for (var y = 0; y < H; y++) cells.Add(new List<object> { X + x, Y + y });
        for (var x = 11; x < W; x++)
            for (var y = 4; y < H; y++) cells.Add(new List<object> { X + x, Y + y });
        Do(new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "wood", ["cells"] = cells });
        var tech = new List<object>();
        for (var x = 11; x < W; x++)
            for (var y = 0; y < 4; y++) tech.Add(new List<object> { X + x, Y + y });
        Do(new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = "tech_tile", ["cells"] = tech });

        Put("plant", 0, 0); Put("kitchen", 1, 0); Put("coffee", 4, 0); Put("project_board", 5, 0);
        Put("painting", 7, 0); Put("painting", 8, 0, 0, 1); Put("toilet", 9, 0);
        Put("wall_lamp", 0, 7, 1); Put("painting", 0, 6, 1, 2); Put("bookshelf", 2, 8, 2);
        Put("rug", 11, 5, 0, 0); Put("rug", 1, 5, 0, 1);
        Put("desk", 1, 2, 0, 0, 0, 1); Put("desk", 4, 2, 0, 1, 1); Put("desk", 7, 2, 0, 2, 2);
        Put("desk", 1, 5, 0, 1, 1); Put("desk", 4, 5, 0, 2, 2, 2);
        Put("floor_lamp", 7, 5); Put("sofa", 9, 7, 2); Put("floor_lamp", 12, 8); Put("plant", 14, 8); Put("plant", 0, 8);
        Put("meeting", 11, 5);
        Put("rack", 12, 0, 0, 1); Put("rack", 13, 0, 0, 1); Put("ac", 14, 1, 0, 1);

        menu.Building = false;
        if (menu.Person != null) menu.Person.transform.position = new Vector3(StudioLayout.Ground(new System.Numerics.Vector2(X + 9f, Y + 4f)).X, 0f, StudioLayout.Ground(new System.Numerics.Vector2(X + 9f, Y + 4f)).Z);
        var at = StudioLayout.Ground(new System.Numerics.Vector2(X + W * 0.5f, Y + H * 0.5f));
        foreach (var (minute, name) in new[] { (690.0, "20_showcase_day.png"), (1170.0, "21_showcase_evening.png") })
        {
            menu.Sim.Office["minute"] = minute;
            menu.SyncStudio();
            menu.Refresh();
            menu.CalendarLight();
            var iso = menu.IsoCamera;
            iso.orthographic = true;
            iso.orthographicSize = 3.7f;
            iso.transform.position = new Vector3(at.X, 0.4f, at.Z) - iso.transform.forward * 24f;
            Capture(menu, null, iso, name);
        }
        Racks(menu);
        Team(menu);
        LaunchDayShots(menu);
        EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
    }

    /// <summary>Close shots of the cabinets: empty, one 1U server, then a fuller one beside it.</summary>
    private static void Racks(Menu080 menu)
    {
        var sim = menu.Sim;
        var phase = sim.Phase; var product = sim.Product; var cash = sim.Cash;
        sim.Phase = 8; sim.Product = true; sim.Cash = 20000;
        sim.Office["minute"] = 690.0;
        var ids = new List<string>();
        foreach (var kv in sim.Studio.GetDict("items"))
            if (kv.Value is Dictionary<string, object> row && row.GetString("kind", "") == "rack") ids.Add(kv.Key);
        void Put(string id, string type)
        {
            var res = ModularRacks.InstallModule(sim.State, id, type);
            if (!res.GetBool("ok", false)) Debug.LogWarning("[RACKS] " + type + ": " + res.GetString("reason", ""));
        }
        void Shot(string name)
        {
            menu.SyncStudio();
            // No frames pass here; in the game the office asks for this ten times a second.
            menu.StudioSet.SyncModularRacks(menu.Data());
            menu.CalendarLight();
            var e = sim.Studio.GetDict("items").GetDict(ids[0]);
            var at = menu.StudioSet.Center(e) + new Vector3(0.3f, 0.75f, 0f);
            var iso = menu.IsoCamera;
            iso.orthographicSize = 1.15f;
            iso.transform.position = at - iso.transform.forward * 24f;
            Capture(menu, null, iso, name);
        }
        Shot("28_rack_empty.png");
        Put(ids[0], "server_1u");
        Shot("28_rack_one.png");
        foreach (var type in new[] { "server_2u", "nas_1u", "switch_1u", "ups_2u", "server_1u" }) Put(ids[1], type);
        Shot("29_rack_mixed.png");
        sim.ModularRacksBook = new Dictionary<string, object>();
        sim.Phase = phase; sim.Product = product; sim.Cash = cash;
        menu.SyncStudio();
        menu.StudioSet.SyncModularRacks(menu.Data());
    }

    /// <summary>The same office with a hired team, a few hours into the day, one worry each.</summary>
    private static void LaunchDayShots(Menu080 menu)
    {
        DisplayText.Change(Switch("-shotLang", "tr"));
        _measured = 0;
        var tight = new SortedSet<string>(StringComparer.Ordinal);
        var canvas = menu.transform.Find("MenuCanvas").GetComponent<Canvas>();
        var sim = menu.Sim;
        void Run(float seconds) { for (var t = 0f; t < seconds; t += 0.05f) menu.OnTick(0.05f); }
        void Shot(string name)
        {
            for (var i = 0; i < 60; i++) menu.Orbit.Tick(menu.IsoCamera, 0.1f, menu.Data());
            menu.StudioSet.Signals(menu.Data(), Vector3.zero);
            menu.FounderAnimator.enabled = false;
            menu.FounderAnimator.Update(0.01f);
            foreach (var skin in menu.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            if (menu.FounderMesh.TryGetComponent<FounderGesture>(out var gesture)) gesture.Advance(1f);
            Capture(menu, canvas, menu.IsoCamera, name + ".png");
            CollectTight(menu.Paper, name, tight);
        }
        void Until(BigLaunch.Step step) { for (var i = 0; i < 900 && menu.Launch.Now != step; i++) menu.OnTick(0.05f); }

        sim.Phase = 8; sim.Product = true; sim.Cash = 20000; sim.Trust = 82; sim.Load = 2; sim.Capacity = 2;
        ProductIdentity.Set(sim.State, "Şehrin Kuaförleri", 0, 3, "salon", "growing");
        SaasSubscribers.OpenDay(sim.State);
        ProductPortfolio.InheritBooking(sim.State);
        foreach (var id in sim.Studio.GetDict("items").Where(kv => kv.Value is Dictionary<string, object> row && row.GetString("kind", "") == "rack").Select(kv => kv.Key).ToList())
            foreach (var part in new[] { "server_1u", "server_2u", "switch_1u" }) ModularRacks.InstallModule(sim.State, id, part);
        menu.SyncStudio();
        menu.Nav("play");
        for (var round = 0; round < 2; round++)
        {
            sim.Queue = round == 0 ? 0 : 9;
            var before = sim.State.GetInt("feature", 0);
            sim.State["feature"] = round == 0 ? 3 : 6;
            ProductPortfolio.ObserveBooking(sim.State, before, true);
            menu.OnTick(0.05f);
            Debug.Log($"[LAUNCHDAY] round {round} step {menu.Launch.Now} staged {menu.Crew.Staged.Count} people {menu.Crew.Records.Count} "
                + string.Join(" ", LaunchDay.Moments.Select(m => m + "=" + LaunchDay.Ready(sim.State, m))));
            var tag = (round == 0 ? "84_" : "85_");
            Run(4f); Shot(tag + "1_ready");
            menu.Launch.Publish(menu);
            Run(1.3f); Shot(tag + "2_count");
            Until(BigLaunch.Step.Wave); Run(1.5f); Shot(tag + "3_wave");
            var k = 0;
            foreach (var option in round == 0 ? new[] { "hold", "fix", "team" } : new[] { "hold", "announce", "founder" })
            {
                Until(BigLaunch.Step.Decide); Run(1f); Shot($"{tag}{4 + k * 2}_ask");
                menu.Launch.Decide(menu, option);
                Run(1.5f); Shot($"{tag}{5 + k++ * 2}_then");
            }
            Until(BigLaunch.Step.Result); Run(0.5f); Shot(tag + "99_result");
            menu.Launch.Close(menu);
            menu.OnTick(0.05f);
            Shot(tag + "99_zoffice");
        }
        Debug.Log($"[CAPTURE_OK] launch day tight texts: {tight.Count} of {_measured}");
        foreach (var t in tight) Debug.Log("[CAPTURE_TIGHT] " + t);
    }

    private static void Team(Menu080 menu)
    {
        var sim = menu.Sim;
        var roles = new[] { "systems", "dev", "support", "network", "sales" };
        for (var i = 0; i < roles.Length; i++) sim.Roster.Add(new List<object> { roles[i], i % 3, 0 });
        sim.HrRevision++;
        sim.Office["minute"] = 560.0;
        sim.Office["speed"] = 1;
        menu.SyncStudio();
        var desks = new List<string>();
        foreach (var kv in sim.Studio.GetDict("items"))
            if (kv.Value is Dictionary<string, object> row && row.GetString("kind", "") == "desk") desks.Add(kv.Key);
        for (var i = 0; i < Mathf.Min(desks.Count, 4); i++)
        {
            var a = new Dictionary<string, object> { ["op"] = "assign", ["id"] = desks[i], ["worker"] = roles[i] };
            if (!sim.StudioAction(a)) Debug.LogWarning("[TEAM] " + sim.StudioReason(a));
        }
        menu.SyncStudio();
        var iso = menu.IsoCamera;
        void Shot(string name, Vector3 centre, float size)
        {
            menu.Refresh();
            menu.CalendarLight();
            // No frames pass in the editor, so ask for the current pose instead of the first one drawn.
            foreach (var skin in menu.Crew.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            iso.orthographicSize = size;
            iso.transform.position = centre - iso.transform.forward * 24f;
            menu.LiveFeedbackRef.Tick(sim, 0.01f, true, "play", false, false, false, menu.Crew, iso);
            Capture(menu, null, iso, name);
        }
        var middle = StudioLayout.Ground(new System.Numerics.Vector2(10.5f, 4.5f));
        var at = new Vector3(middle.X, 0.5f, middle.Z);
        void Run(int steps) { for (var i = 0; i < steps; i++) menu.Crew.AdvanceOffice(sim, 0.1, false); }
        var worries = new[] { ("stress", 90.0), ("energy", 15.0), ("hunger", 90.0), ("motivation", 88.0), ("stress", 10.0) };
        for (var shot = 0; shot < 6; shot++)
        {
            if (shot == 4)
            {
                sim.Offer(0);
                Debug.Log("[TEAM] job " + OfficeClock.Start(sim.State, "client"));
                foreach (var w in menu.Crew.Records) { w["needs"] = CrewNeeds.Seed(); w["need"] = 0.0; }
            }
            Run(shot == 5 ? 60 : 120);
            if (shot == 1)
                for (var i = 0; i < menu.Crew.Records.Count; i++) menu.Crew.Records[i].GetDict("needs")[worries[i % 5].Item1] = worries[i % 5].Item2;
            if (shot == 1 && menu.Crew.Records.Count > 1) menu.Crew.Records[1]["toilet_after"] = sim.Office.GetDouble("minute", 0.0);
            if (shot == 3) menu.Crew.Actors[0]?.Begin(CrewAct.Cheer, 3f);
            if (shot == 5) foreach (var (who, act) in new[] { (0, CrewAct.Stretch), (1, CrewAct.Think), (2, CrewAct.HoldHead) }) menu.Crew.Actors[who]?.Begin(act, 3f);
            if (shot == 3 || shot == 5) Run(10);
            var state = new List<string>();
            for (var i = 0; i < menu.Crew.Records.Count; i++) state.Add($"{menu.Crew.Members[i].GetString("name", "")}:{menu.Crew.Records[i].GetString("mode", "")}/{menu.Crew.Records[i].GetString("goal", "")}/{menu.Crew.Bubble(i, false)}/{menu.Crew.Actors[i]?.Act}");
            if (!OfficeCrew.Valid(sim.Office.GetDict("crew"), sim.Studio)) Debug.LogError($"[CAPTURE_TEAM] shot {shot}: this crew could not be loaded from a save");
            Debug.Log($"[CAPTURE_TEAM] {shot} {sim.Office.GetDouble("minute", 0)} " + string.Join(" | ", state));
            Shot($"2{2 + shot}_team_{shot}.png", at, shot < 2 ? 3.4f : 2.5f);
        }
    }

    /// <summary>Window, door and AC while placing them, and the same room from two sides.</summary>
    public static void Walls()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
        menu.OnReady();
        menu.BeginOffice(new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 }, true);
        menu.Sim.Cash = 90000;
        const int X = 8, Y = 2, W = 8, H = 6;
        void Do(Dictionary<string, object> a)
        {
            var why = menu.Sim.StudioReason(a);
            if (why != "" || !menu.Sim.StudioAction(a)) Debug.LogWarning($"[WALLS] {a.GetString("op", "")} {a.GetString("kind", "")}: {why}");
        }
        Dictionary<string, object> Ac(int x, int y, int rot) => new Dictionary<string, object>
            { ["op"] = "put", ["kind"] = "ac", ["pos"] = new List<object> { x, y }, ["rot"] = rot, ["tier"] = 0, ["freeform"] = true };
        var edges = new List<object>();
        foreach (var e in FreeformWalls.BoxEdges(new CoreInt2(X, Y), new CoreInt2(X + W - 1, Y + H - 1))) edges.Add(e);
        Do(new Dictionary<string, object> { ["op"] = "add_walls", ["edges"] = edges, ["kind"] = "office", ["type"] = "office_std" });
        Do(new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X - 1, Y + 3), new CoreInt2(X, Y + 3)), ["door"] = true, ["door_type"] = "wood" });
        Do(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { X + 3, Y + 2 }, ["rot"] = 0, ["pc_tier"] = 1, ["freeform"] = true });
        Do(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["tier"] = 1, ["pos"] = new List<object> { X + 7, Y }, ["rot"] = 0, ["freeform"] = true });
        Do(new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X + 3, Y - 1), new CoreInt2(X + 3, Y)), ["window"] = true });
        Do(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "wall_lamp", ["pos"] = new List<object> { X + 1, Y }, ["rot"] = 0, ["freeform"] = true });
        Do(Ac(X + 5, Y, 0));
        Do(Ac(X + 2, Y + H - 1, 2));

        var at = StudioLayout.Ground(new System.Numerics.Vector2(X + W * 0.5f, Y + H * 0.5f));
        var person = StudioLayout.Ground(new System.Numerics.Vector2(X + 1.2f, Y + 3.5f));
        if (menu.Person != null) menu.Person.transform.position = new Vector3(person.X, 0f, person.Z);
        void Shot(string name, float yaw, Dictionary<string, object> ghost)
        {
            menu.Orbit.ConfigureIso(menu.IsoCamera, new Vector3(at.X, 0.5f, at.Z), 7.2f, yaw, 36f);
            menu.SyncStudio();
            menu.Refresh();
            menu.SyncWallView(false);
            var valid = ghost != null && menu.Sim.StudioReason(ghost) == "";
            menu.StudioSet.Preview(menu.Data(), ghost ?? new Dictionary<string, object>(), valid, true);
            Capture(menu, null, menu.IsoCamera, name);
        }
        Dictionary<string, object> Window(int x, int y0, int y1) => new Dictionary<string, object>
            { ["op"] = "set_wall_window", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(x, y0), new CoreInt2(x, y1)), ["window"] = true };
        Shot("50_walls.png", 45f, null);
        Shot("51_window_ghost.png", 45f, Window(X + 1, Y - 1, Y));
        Shot("52_window_ghost_near.png", 45f, Window(X + 5, Y + H - 1, Y + H));
        Shot("53_window_ghost_no_wall.png", 45f, Window(X + 5, Y + 3, Y + 4));
        Shot("54_door_ghost.png", 45f, new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = FreeformWalls.EdgeBetween(new CoreInt2(X - 1, Y + 1), new CoreInt2(X, Y + 1)), ["door"] = true, ["door_type"] = "wood" });
        Shot("55_ac_ghost.png", 45f, Ac(X, Y + 4, 1));
        Shot("56_walls_behind.png", 225f, null);
        var wide = Window(X + 3, Y - 1, Y);
        wide["edges"] = new List<object> { $"h:{X + 2},{Y}", $"h:{X + 3},{Y}", $"h:{X + 4},{Y}" };
        Shot("59_wide_window_ghost.png", 45f, wide);
        SaaSGame.Office.WallView.Mode = SaaSGame.Office.WallMode.Up;
        Shot("57_walls_up.png", 45f, null);
        SaaSGame.Office.WallView.Mode = SaaSGame.Office.WallMode.Down;
        Shot("58_walls_down.png", 45f, null);
        SaaSGame.Office.WallView.Mode = SaaSGame.Office.WallMode.Cutaway;
        EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
    }

    /// <summary>A line-up of candidates and of every gesture, close to the camera.</summary>
    public static void Crew()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
        menu.OnReady();
        menu.BeginOffice(new Dictionary<string, object> { ["company"] = "BulutLab", ["name"] = "Yunus", ["skill"] = 0, ["color"] = 1 }, true);
        menu.Sim.Office["minute"] = 690.0;
        menu.SyncStudio();
        menu.Refresh();
        menu.CalendarLight();
        if (menu.Person != null) menu.Person.SetActive(false);
        var stand = new GameObject("LineUp").transform;
        var prefab = Resources.Load<GameObject>("kurucu_03/kurucu_03");
        var clips = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController");
        var at = new Vector3(1.5f, 0f, 6f);
        void Person(int column, int row, CrewLook look, string clip, CrewMoment moment, CrewAct act, float turn)
        {
            var body = UnityEngine.Object.Instantiate(prefab, stand);
            body.transform.position = at + new Vector3((column - 3.5f) * 0.72f, 0f, -row * 1.5f);
            body.transform.rotation = Quaternion.Euler(0f, 180f + turn, 0f);
            var actor = body.AddComponent<CrewActor>();
            actor.Dress(look, column * 31 + row);
            var anim = body.GetComponentInChildren<Animator>(true);
            anim.runtimeAnimatorController = clips;
            anim.applyRootMotion = false;
            anim.enabled = false;
            anim.Rebind();
            anim.Play(clip, 0, 0.3f);
            anim.Update(0f);
            if (act != CrewAct.None) actor.Begin(act, 4f);
            for (var i = 0; i < 12; i++)
            {
                anim.Update(0f);
                actor.Pose(moment, 0.1f);
            }
        }
        void Shot(string name, float pitch, float yaw, float size)
        {
            var cam = menu.IsoCamera;
            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.position = at + new Vector3(0f, 0.72f, -0.75f) - cam.transform.forward * 20f;
            Capture(menu, null, cam, name);
        }
        void Clear() { NodeHelpers.ClearChildren(stand); }

        var roles = new[] { "systems", "dev", "support", "network", "sales" };
        var calm = new CrewMoment { Standing = true, Mood = CrewMood.Calm };
        for (var i = 0; i < 16; i++)
        {
            var who = Hiring.Candidate(roles[i % 5], i / 5, i % 3);
            Person(i % 8, i / 8, CrewLook.For(who.GetString("id", ""), who.GetString("name", ""), who.GetString("role", ""), who.GetInt("years", 0)), "Idle", calm, CrewAct.None, 0f);
        }
        Shot("60_crew.png", 24f, 0f, 1.65f);
        Shot("61_crew_back.png", 24f, 150f, 1.65f);
        Clear();
        for (var i = 0; i < 10; i++)
        {
            var look = CrewLook.For("x" + i, "Ece", roles[i % 5]);
            look.Hair = (CrewHair)i;
            look.Beard = i == 1 || i == 4 ? CrewBeard.Full : i == 3 ? CrewBeard.Moustache : CrewBeard.None;
            look.Extra = i % 3 == 0 ? CrewExtra.Glasses : i % 3 == 1 ? CrewExtra.Headset : CrewExtra.None;
            look.Top = (CrewTop)(i % 5);
            Person(1 + i % 5, i / 5, look, "Idle", new CrewMoment { Standing = true, Mood = i < 4 ? CrewMood.Happy : i < 7 ? CrewMood.Calm : CrewMood.Hungry }, CrewAct.None, i % 2 * 50f);
        }
        Shot("62_hair.png", 14f, 0f, 1.25f);
        Clear();
        var acts = (CrewAct[])Enum.GetValues(typeof(CrewAct));
        for (var i = 1; i < acts.Length; i++)
            Person((i - 1) % 8, (i - 1) / 8, CrewLook.For("g" + i, i % 2 == 0 ? "Ece" : "Mert", roles[i % 5]), "Idle", new CrewMoment { Standing = true, Mood = CrewMood.Calm }, acts[i], 20f);
        Person(3, 1, CrewLook.For("t", "Selin", "dev"), "Idle", new CrewMoment { Standing = true, Talking = true }, CrewAct.None, 40f);
        Person(4, 1, CrewLook.For("t2", "Kaan", "support"), "Idle", new CrewMoment { Standing = true, Listening = true, Mood = CrewMood.Happy }, CrewAct.None, -40f);
        Person(5, 1, CrewLook.For("t3", "Ela", "sales"), "Walk", new CrewMoment { Walking = true, Mood = CrewMood.Tired, Lean = 3f }, CrewAct.None, 50f);
        Person(6, 1, CrewLook.For("t4", "Cem", "network"), "Walk", new CrewMoment { Walking = true, Mood = CrewMood.Happy, Lean = 1f }, CrewAct.None, 50f);
        Shot("63_gestures.png", 18f, 0f, 1.65f);
        Clear();
        UnityEngine.Object.DestroyImmediate(stand.gameObject);
        EditorSceneManager.OpenScene(PlayGame.GameScene, OpenSceneMode.Single);
    }

    private static Camera FindEnabledCamera(Menu080 menu)
    {
        if (menu.CreationCam != null && menu.CreationCam.enabled) return menu.CreationCam;
        if (menu.StageCam != null && menu.StageCam.enabled) return menu.StageCam;
        if (menu.IsoCamera != null && menu.IsoCamera.enabled) return menu.IsoCamera;
        return Camera.main;
    }

    /// <summary>The office with its own camera, then the interface on top, the way the game shows them.</summary>
    private static void Capture(Menu080 menu, Canvas canvas, Camera cam, string fileName)
    {
        if (cam == null) return;
        int w = canvas != null ? UiWidth : 1920, h = canvas != null ? Mathf.RoundToInt(UiWidth / _aspect) : 1080;
        var image = Shoot(cam, w, h);
        if (canvas != null) LayInterface(menu, canvas, image, w, h);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.SetPixels32(image);
        var path = Path.Combine(OutDir, fileName);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log($"[CAPTURE] Saved {path} (cam={cam.name})");
    }

    private static Color32[] Shoot(Camera cam, int w, int h)
    {
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render(); // the first frame after a scene change is not complete yet
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        var pixels = tex.GetPixels32();
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.ReleaseTemporary(rt);
        return pixels;
    }

    private static void LayInterface(Menu080 menu, Canvas canvas, Color32[] image, int w, int h)
    {
        var go = new GameObject("CaptureUiCamera") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.position = new Vector3(0f, -5000f, 0f);
        var ui = go.AddComponent<Camera>();
        ui.orthographic = true;
        ui.clearFlags = CameraClearFlags.SolidColor;
        ui.nearClipPlane = 0.1f;
        ui.farClipPlane = 2f;
        ui.aspect = w / (float)h;
        var size = RenderTexture.GetTemporary(w, h, 24);
        ui.targetTexture = size;
        var mode = canvas.renderMode;
        var world = canvas.worldCamera;
        var plane = canvas.planeDistance;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = ui;
        canvas.planeDistance = 1f;
        // The scaler only follows a new screen size when it is switched on again.
        if (canvas.TryGetComponent<CanvasScaler>(out var scaler))
        {
            scaler.enabled = false;
            scaler.enabled = true;
        }
        Canvas.ForceUpdateCanvases();
        menu.ScaleUi();
        menu.Paper.GetComponent<UiDensity>()?.Apply();
        Canvas.ForceUpdateCanvases();

        // Shot on black and on white, the difference tells how see-through each pixel is.
        ui.backgroundColor = Color.black;
        var onBlack = Shoot(ui, w, h);
        ui.backgroundColor = Color.white;
        var onWhite = Shoot(ui, w, h);
        for (var i = 0; i < image.Length; i++)
        {
            byte Mix(byte under, byte black, byte white) => (byte)Mathf.Clamp(black + under * (white - black) / 255, 0, 255);
            image[i] = new Color32(Mix(image[i].r, onBlack[i].r, onWhite[i].r), Mix(image[i].g, onBlack[i].g, onWhite[i].g), Mix(image[i].b, onBlack[i].b, onWhite[i].b), 255);
        }

        canvas.renderMode = mode;
        canvas.worldCamera = world;
        canvas.planeDistance = plane;
        ui.targetTexture = null;
        RenderTexture.ReleaseTemporary(size);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
