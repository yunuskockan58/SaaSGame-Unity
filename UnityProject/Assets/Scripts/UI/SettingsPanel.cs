using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Display, language, audio, FOV, head bob, and guide accessibility settings screen.
    /// </summary>
    public static class SettingsPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static void Draw(Menu080 sc, Action back, Action redraw)
        {
            if (sc == null || sc.Paper == null) return;
            MenuStyle071.Fade(sc.Paper, 0.97f, 0.68f);
            sc.Put("SAASGAME   /   " + sc.Tx("TERCİHLER", "PREFERENCES"), 68, 39, 800, 30, 15, MenuStyle071.Lime);
            sc.Put(sc.Tx("Ayarlar", "Settings"), 64, 71, 1050, 64, 44);

            var left = MenuStyle071.Surface(sc.Paper, 64, 160, 565, 390, Hex("#D8E0EAF5"));
            var right = MenuStyle071.Surface(sc.Paper, 650, 160, 565, 390, Hex("#D8E0EAF5"));

            sc.Put("01   /   " + sc.Tx("Görüntü ve dil", "Display and language"), 24, 16, 515, 39, 24, MenuStyle071.Ink, left);
            sc.Put(sc.Tx("PENCERE MODU", "WINDOW MODE"), 25, 73, 515, 22, 14, MenuStyle071.Muted, left);
            Option(sc, left, "Windowed", sc.Tx("Pencere", "Windowed"), 24, 103, 247, !DisplayPrefs.NativeFullscreen, "fullscreen", false, redraw);
            Option(sc, left, "Fullscreen", sc.Tx("Tam ekran", "Fullscreen"), 285, 103, 255, DisplayPrefs.NativeFullscreen, "fullscreen", true, redraw);

            sc.Put(sc.Tx("ÇÖZÜNÜRLÜK", "RESOLUTION"), 25, 176, 515, 22, 14, MenuStyle071.Muted, left);
            string[] resIds = { "Low", "High", "Native" };
            string[] resLabels = { "1280 × 720", "1920 × 1080", sc.Tx("Doğal", "Native") };
            int[] resVals = { 1, 0, 2 };
            for (int i = 0; i < 3; i++)
                Option(sc, left, resIds[i], resLabels[i], 24 + 174 * i, 207, 166, DisplayPrefs.Desired == resVals[i], "desired", resVals[i], redraw);

            sc.Put(sc.Tx("ARAYÜZ DİLİ", "INTERFACE LANGUAGE"), 25, 284, 515, 22, 14, MenuStyle071.Muted, left);
            Option(sc, left, "Locale",
                DisplayText.Locale == "tr" ? "Türkçe   ›   English" : "English   ›   Türkçe",
                24, 316, 516, false, "language", DisplayText.Locale == "tr" ? "en" : "tr", redraw);

            sc.Put("02   /   " + sc.Tx("Ses ve erişilebilirlik", "Sound and accessibility"), 24, 16, 515, 39, 24, MenuStyle071.Ink, right);
            string on = sc.Tx("Açık", "On");
            string off = sc.Tx("Kapalı", "Off");
            sc.Put(sc.Tx("ANA SES DÜZEYİ", "MASTER VOLUME"), 25, 65, 360, 20, 14, MenuStyle071.Muted, right);
            Option(sc, right, "SoundToggle", sc.Tx("Sessiz", "Mute"), 405, 55, 135, !DisplayPrefs.SoundEnabled, "sound_enabled", !DisplayPrefs.SoundEnabled, redraw);
            for (int i = 0; i < 5; i++)
            {
                int pct = i * 25;
                Option(sc, right, $"Volume{pct}", $"{pct}%", 24 + 105 * i, 101, 96, DisplayPrefs.VolumePercent == pct, "volume_percent", pct, redraw);
            }
            Option(sc, right, "AmbienceToggle", sc.Tx("Ofis ambiyansı", "Office ambience") + ": " + (DisplayPrefs.OfficeAmbience ? on : off), 24, 149, 516, DisplayPrefs.OfficeAmbience, "office_ambience", !DisplayPrefs.OfficeAmbience, redraw);

            sc.Put(sc.Tx("BİRİNCİ ŞAHIS GÖRÜŞ AÇISI", "FIRST-PERSON FIELD OF VIEW"), 25, 198, 515, 20, 14, MenuStyle071.Muted, right);
            for (int i = 0; i < 3; i++)
            {
                int v = 65 + 10 * i;
                Option(sc, right, $"Fov{v}", $"{v}°", 24 + 174 * i, 226, 166, DisplayPrefs.Fov == v, "fov", v, redraw);
            }

            sc.Put(sc.Tx("HAREKET VE REHBER", "MOTION AND GUIDE"), 25, 284, 515, 22, 14, MenuStyle071.Muted, right);
            Option(sc, right, "BobToggle", sc.Tx("Adım salınımı", "Head bob") + ": " + (DisplayPrefs.CameraBob ? on : off), 24, 316, 247, DisplayPrefs.CameraBob, "camera_bob", !DisplayPrefs.CameraBob, redraw);
            bool guideOn = DisplayPrefs.GuideVisible && !(sc.PlayingSession && sc.StageBack == "pause" && sc.Sim.GuideMode == "hidden");
            Option(sc, right, "GuideToggle", sc.Tx("Şirket rehberi", "Company guide") + ": " + (guideOn ? on : off), 285, 316, 255, guideOn, "guide_visible", !guideOn, redraw);

            sc.Btn("Back", sc.Tx("Geri", "Back"), back, 64, 590, 220, 48);
        }

        private static void Option(Menu080 sc, Transform parent, string id, string label, int x, int y, int w, bool active, string key, object value, Action redraw)
        {
            var b = sc.Btn(id, label, () => Change(sc, key, value, id, redraw), x, y, w, 42, active, parent);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 12;
                tmp.fontSizeMax = 14;
            }
        }

        private static void Change(Menu080 sc, string key, object value, string id, Action redraw)
        {
            switch (key)
            {
                case "fullscreen": DisplayPrefs.NativeFullscreen = (bool)value; break;
                case "desired": DisplayPrefs.Desired = (int)value; break;
                case "language": DisplayText.Change((string)value); break;
                case "sound_enabled": DisplayPrefs.SoundEnabled = (bool)value; break;
                case "volume_percent": DisplayPrefs.VolumePercent = (int)value; break;
                case "office_ambience": DisplayPrefs.OfficeAmbience = (bool)value; break;
                case "camera_bob": DisplayPrefs.CameraBob = (bool)value; break;
                case "fov": DisplayPrefs.Fov = (int)value; break;
                case "guide_visible":
                    bool gv = (bool)value;
                    DisplayPrefs.GuideVisible = gv;
                    if (gv && sc.PlayingSession && sc.StageBack == "pause" && sc.Sim.GuideMode == "hidden")
                        FounderGuide.SetMode(sc.Sim.State, "expanded");
                    break;
            }
            DisplayPrefs.Store();
            if (key == "desired" || key == "fullscreen") DisplayPrefs.Apply();
            if ((key == "sound_enabled" || key == "volume_percent" || key == "office_ambience") && sc.OfficeAudioRef != null)
                sc.OfficeAudioRef.SyncPreferences();
            if (sc.PovCamera != null) sc.PovCamera.fieldOfView = DisplayPrefs.Fov;
            redraw?.Invoke();
            var found = sc.Paper != null ? FindButton(sc.Paper, id) : null;
            if (found != null) found.Select();
        }

        private static Button FindButton(Transform root, string name)
        {
            if (root.name == name) return root.GetComponent<Button>();
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindButton(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
