using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Started only with "-selfCheck folder": the finished game walks through its own screens, saves, loads, and leaves pictures.
    /// Players never see it. The process ends with the number of errors.
    /// </summary>
    public sealed class SelfCheck : MonoBehaviour
    {
        private const int Width = 1600, Height = 900;
        private string _folder;
        private int _errors;
        private Menu080 _menu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-selfCheck");
            if (at < 0 || at + 1 >= args.Length) return;
            new GameObject("SelfCheck").AddComponent<SelfCheck>()._folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            ChapterSave.SaveRoot = _folder; // never the player's own saves
            Application.logMessageReceived += (text, _, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors++; };
            yield return null;
            yield return null;
            _menu = FindAnyObjectByType<Menu080>();
            yield return Shot("1_title");
            _menu.Nav("create");
            yield return Shot("2_founder");
            var profile = new Dictionary<string, object> { ["company"] = "Deneme", ["name"] = "Kurucu", ["skill"] = 0, ["color"] = 1 };
            _menu.BeginOffice(profile, true);
            yield return Shot("3_lot");
            _menu.BeginOffice(profile);
            Company(_menu.Sim);
            _menu.SyncStudio();
            _menu.Nav("play");
            yield return Shot("4_office");
            _menu.ToggleBuild();
            yield return Shot("5_build");
            _menu.ToggleBuild();
            _menu.ToggleStudioCam();
            yield return Shot("6_walk");
            _menu.ToggleStudioCam();
            foreach (var route in new[] { "jobs", "studio", "subscribers", "datacenter", "marketing", "tech", "team", "shop", "finance", "loans", "charts" })
            {
                _menu.ManagementMenu.OpenRoute(_menu, route);
                yield return Shot("7_" + route);
            }
            _menu.Nav("play");
            var cash = _menu.Sim.Cash;
            Expect(ChapterSave.SaveFrom(_menu.Sim.State), "the game saves");
            _menu.Sim.Cash = 1;
            _menu.LoadChapter();
            Expect(_menu.Sim.Cash == cash, "the game loads what it saved");
            yield return Shot("8_loaded");
            Debug.Log($"[SELFCHECK] errors: {_errors}");
            Application.Quit(_errors);
        }

        private static void Company(Shift s)
        {
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true; s.Phase = 8; s.Day = 2; s.Time = 8; s.Cash = 4000; s.Trust = 82; s.Capacity = 2; s.Load = 2;
            s.Sales = 410; s.Selected = 0; s.Invoice = 480; s.Backup = 1;
            s.Subscribers = new Dictionary<string, object>();
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.EnsureLayoutScope();
            SaasSubscribers.OpenDay(s.State);
            ProductPortfolio.InheritBooking(s.State);
            s.Recruit("support", 0);
            s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 6, 2 }, ["rot"] = 1 });
            ModularRacks.StockOldCabinets(s.State);
        }

        private void Expect(bool ok, string what)
        {
            if (!ok) Debug.LogError("[SELFCHECK] failed: " + what);
        }

        private IEnumerator Shot(string name)
        {
            for (var until = Time.realtimeSinceStartup + 0.9f; Time.realtimeSinceStartup < until;) yield return null; // panels and cameras settle
            var cam = Camera.allCameras.Where(c => c.enabled && c.targetTexture == null).OrderByDescending(c => c.depth).First();
            var canvas = _menu.transform.Find("MenuCanvas").GetComponent<Canvas>();
            var scene = new RenderTexture(Width, Height, 24);
            cam.targetTexture = scene;
            // The interface gets its own far-away camera: shot on black and on white, the difference tells how see-through a pixel is.
            var eye = new GameObject("SelfCheckEye").AddComponent<Camera>();
            eye.transform.position = new Vector3(0f, -5000f, 0f);
            eye.orthographic = true;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.farClipPlane = 2f;
            var sheet = new RenderTexture(Width, Height, 24);
            eye.targetTexture = sheet;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 1f;
            for (var i = 0; i < 4; i++) yield return null;
            var image = Read(cam, scene);
            eye.backgroundColor = Color.black;
            var black = Read(eye, sheet);
            eye.backgroundColor = Color.white;
            var white = Read(eye, sheet);
            byte Mix(byte under, byte b, byte w) => (byte)Mathf.Clamp(b + under * (w - b) / 255, 0, 255);
            for (var i = 0; i < image.Length; i++)
                image[i] = new Color32(Mix(image[i].r, black[i].r, white[i].r), Mix(image[i].g, black[i].g, white[i].g), Mix(image[i].b, black[i].b, white[i].b), 255);
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.SetPixels32(image);
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), picture.EncodeToPNG());
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cam.targetTexture = null;
            Destroy(picture);
            Destroy(eye.gameObject);
            Destroy(scene);
            Destroy(sheet);
        }

        private static Color32[] Read(Camera cam, RenderTexture target)
        {
            cam.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            var pixels = texture.GetPixels32();
            Destroy(texture);
            return pixels;
        }
    }
}
