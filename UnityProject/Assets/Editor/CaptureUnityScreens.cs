using System;
using System.Collections.Generic;
using System.IO;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class CaptureUnityScreens
{
    private const string OutDir = "/Users/yunus/.gemini/antigravity/brain/47b90b5f-93a7-448d-a24a-fd4fc804c217/scratch/unity_shots";

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        var menu = UnityEngine.Object.FindAnyObjectByType<Menu080>();
        if (menu == null) throw new Exception("Menu080 not found");
        menu.OnReady();

        var menuCanvas = menu.transform.Find("MenuCanvas")?.GetComponent<Canvas>();

        Capture(menuCanvas, menu.StageCam, "01_title.png");

        menu.Nav("create");
        Capture(menuCanvas, FindEnabledCamera(menu), "02_create.png");

        var profile = new Dictionary<string, object>
        {
            ["company"] = "SaaSGame QA",
            ["name"] = "Yunus",
            ["skill"] = 0,
            ["color"] = 1,
        };
        menu.BeginOffice(profile, "garage", false);
        Capture(menuCanvas, menu.IsoCamera, "03_play_garage.png");

        menu.Building = true;
        menu.StyleOpen = true;
        menu.Refresh();
        Capture(menuCanvas, menu.IsoCamera, "04_play_build_style.png");

        menu.Building = false;
        menu.StyleOpen = false;
        menu.Nav("company");
        Capture(menuCanvas, menu.IsoCamera, "05_company.png");

        menu.Nav("pause");
        Capture(menuCanvas, menu.IsoCamera, "06_pause.png");

        menu.Nav("settings");
        Capture(menuCanvas, menu.IsoCamera, "07_settings.png");

        menu.Nav("title");
        menu.BeginOffice(profile, "turnaround", false);
        Capture(menuCanvas, menu.IsoCamera, "08_turnaround.png");

        menu.Nav("title");
        menu.BeginOffice(profile, "garage", true);
        Capture(menuCanvas, menu.IsoCamera, "09_empty_lot.png");

        Debug.Log("[CAPTURE_OK] All 8 screenshots saved to " + OutDir);
    }

    private static Camera FindEnabledCamera(Menu080 menu)
    {
        if (menu.CreationCam != null && menu.CreationCam.enabled) return menu.CreationCam;
        if (menu.StageCam != null && menu.StageCam.enabled) return menu.StageCam;
        if (menu.IsoCamera != null && menu.IsoCamera.enabled) return menu.IsoCamera;
        return Camera.main;
    }

    private static void Capture(Canvas canvas, Camera cam, string fileName)
    {
        if (cam == null)
        {
            Debug.LogWarning($"[CAPTURE SKIP] {fileName}: camera is null");
            return;
        }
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

        Canvas.ForceUpdateCanvases();
        cam.targetTexture = rt;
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
