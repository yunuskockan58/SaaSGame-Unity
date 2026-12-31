using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CoreInt2 = SaaSGame.Core.Int2;

public static class CaptureUnityScreens
{
    private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Screens"));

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
            menu.BeginOffice(profile, "garage", true);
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
        }
    }

    private static Camera FindEnabledCamera(Menu080 menu)
    {
        if (menu.CreationCam != null && menu.CreationCam.enabled) return menu.CreationCam;
        if (menu.StageCam != null && menu.StageCam.enabled) return menu.StageCam;
        if (menu.IsoCamera != null && menu.IsoCamera.enabled) return menu.IsoCamera;
        return Camera.main;
    }

    private static void Capture(Menu080 menu, Canvas canvas, Camera cam, string fileName)
    {
        if (cam == null) return;
        const int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;

        RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
        Camera prevWorldCam = null;
        float prevPlane = 1f;
        if (canvas != null)
        {
            prevMode = canvas.renderMode;
            prevWorldCam = canvas.worldCamera;
            prevPlane = canvas.planeDistance;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.5f;
        }

        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        menu?.ScaleUi();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();

        var path = Path.Combine(OutDir, fileName);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[CAPTURE] Saved {path} (cam={cam.name})");

        if (canvas != null)
        {
            canvas.renderMode = prevMode;
            canvas.worldCamera = prevWorldCam;
            canvas.planeDistance = prevPlane;
        }
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
    }
}
