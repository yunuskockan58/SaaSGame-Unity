using System;
using System.IO;
using UnityEngine;
using SaaSGame.Office;

namespace SaaSGame.UI
{
    /// <summary>
    /// Persistent display, audio, camera, language, and accessibility preferences.
    /// Reads/writes a safe primitive-scalar INI file at Application.persistentDataPath/display.cfg
    /// and wires live values into SaaSGame.Office.OfficeAudio hooks.
    /// </summary>
    public static class DisplayPrefs
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "display.cfg");

        public static int Desired = 2; // 0: 1080p, 1: 720p, 2: native.
        public static bool NativeFullscreen = true;
        public static bool Fallback = false;
        public static bool SoundEnabled = true;
        public static int VolumePercent = 50;
        public static bool OfficeAmbience = true;
        public static string Language = "tr";
        public static int Fov = 75;
        public static bool CameraBob = true;
        public static bool GuideVisible = true;

        static DisplayPrefs()
        {
            BindAudioHooks();
        }

        /// <summary>Saves live next to display.cfg in the per-user data folder (Godot's user://), never in the working directory.</summary>
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void BindSaveRoot()
        {
            SaaSGame.Core.Sim.ChapterSave.SaveRoot = Application.persistentDataPath;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void BindAudioHooks()
        {
            OfficeAudio.GetVolumePercent = () => VolumePercent;
            OfficeAudio.GetSoundEnabled = () => SoundEnabled;
            OfficeAudio.GetOfficeAmbience = () => OfficeAmbience;
        }

        private static bool TryParseBool(string val, out bool result)
        {
            if (val == "true") { result = true; return true; }
            if (val == "false") { result = false; return true; }
            result = false;
            return false;
        }

        private static System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>> ReadConfig(string path)
        {
            var data = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return data;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length > 65536) return data;
                var text = File.ReadAllText(path);
                string section = "";
                foreach (var raw in text.Split('\n'))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                    if (line.StartsWith("["))
                    {
                        if (!line.EndsWith("]") || line.Length < 3)
                            return new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>>(StringComparer.Ordinal);
                        section = line.Substring(1, line.Length - 2);
                        if (!data.ContainsKey(section))
                            data[section] = new System.Collections.Generic.Dictionary<string, object>(StringComparer.Ordinal);
                        continue;
                    }
                    int sep = line.IndexOf('=');
                    if (section.Length == 0 || sep < 1)
                        return new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>>(StringComparer.Ordinal);
                    string key = line.Substring(0, sep).Trim();
                    string val = line.Substring(sep + 1).Trim();
                    if (TryParseBool(val, out bool bVal))
                    {
                        data[section][key] = bVal;
                    }
                    else if (int.TryParse(val, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int iVal))
                    {
                        data[section][key] = iVal;
                    }
                    else if (val.Length >= 2 && val.StartsWith("\"") && val.EndsWith("\""))
                    {
                        data[section][key] = val.Substring(1, val.Length - 2);
                    }
                    else
                    {
                        return new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>>(StringComparer.Ordinal);
                    }
                }
            }
            catch
            {
                return new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>>(StringComparer.Ordinal);
            }
            return data;
        }

        private static T Field<T>(System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, object>> cfg, string section, string key, T fallbackValue)
        {
            if (cfg.TryGetValue(section, out var sec) && sec.TryGetValue(key, out var raw) && raw is T typed)
                return typed;
            return fallbackValue;
        }

        public static void Read(string path = null)
        {
            var cfg = ReadConfig(string.IsNullOrEmpty(path) ? DefaultPath : path);
            int legacy = Field(cfg, "display", "resolution", 0);
            NativeFullscreen = Field(cfg, "display", "native_fullscreen", legacy == 0);
            int mode = Field(cfg, "display", "size_choice", NativeFullscreen ? 2 : legacy);
            Desired = (mode == 0 || mode == 1 || mode == 2) ? mode : 2;
            SoundEnabled = Field(cfg, "audio", "enabled", true);
            int vol = Field(cfg, "audio", "level_percent", 50);
            VolumePercent = (vol >= 0 && vol <= 100) ? vol : 50;
            OfficeAmbience = Field(cfg, "audio", "office_ambience", true);
            string loc = Field(cfg, "display", "locale", "tr");
            Language = (loc == "tr" || loc == "en") ? loc : "tr";
            int angle = Field(cfg, "camera", "fov", 75);
            Fov = (angle == 65 || angle == 75 || angle == 85) ? angle : 75;
            CameraBob = Field(cfg, "camera", "bob", true);
            GuideVisible = Field(cfg, "accessibility", "guide", true);
            BindAudioHooks();
        }

        public static bool Store(string path = null)
        {
            var target = string.IsNullOrEmpty(path) ? DefaultPath : path;
            try
            {
                var dir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("[display]");
                sb.AppendLine($"resolution={(Desired == 1 ? 1 : 0)}");
                sb.AppendLine($"size_choice={Desired}");
                sb.AppendLine($"native_fullscreen={(NativeFullscreen ? "true" : "false")}");
                sb.AppendLine($"locale=\"{Language}\"");
                sb.AppendLine();
                sb.AppendLine("[audio]");
                sb.AppendLine($"enabled={(SoundEnabled ? "true" : "false")}");
                sb.AppendLine($"level_percent={VolumePercent}");
                sb.AppendLine($"office_ambience={(OfficeAmbience ? "true" : "false")}");
                sb.AppendLine();
                sb.AppendLine("[camera]");
                sb.AppendLine($"fov={Fov}");
                sb.AppendLine($"bob={(CameraBob ? "true" : "false")}");
                sb.AppendLine();
                sb.AppendLine("[accessibility]");
                sb.AppendLine($"guide={(GuideVisible ? "true" : "false")}");
                File.WriteAllText(target, sb.ToString());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"DisplayPrefs.Store failed: {ex.Message}");
                return false;
            }
        }

        public static void SetAudio(bool enabled, int percent)
        {
            SoundEnabled = enabled;
            VolumePercent = Mathf.Clamp(percent, 0, 100);
            Store();
        }

        public static void SetAmbience(bool enabled)
        {
            OfficeAmbience = enabled;
            Store();
        }

        public static bool UsesScreen() => !Application.isBatchMode;

        public static void Choice(int i)
        {
            Desired = Mathf.Clamp(i, 0, 2);
            NativeFullscreen = i == 2;
            Store();
            bool skipApply = false;
            var args = Environment.GetCommandLineArgs();
            for (int k = 0; k < args.Length; k++)
            {
                if (args[k] == "--pref-no-apply") { skipApply = true; break; }
            }
            if (!skipApply) Apply();
        }

        public static bool SupportsHigh(Vector2Int size) => size.x >= 1920 && size.y >= 1080;

        public static Vector2Int FitLow(Vector2Int area)
        {
            int w = Mathf.Min(1280, Mathf.Min(Mathf.Max(160, area.x - 22), Mathf.FloorToInt(Mathf.Max(90, area.y - 64) * 16f / 9f)));
            return new Vector2Int(w, Mathf.FloorToInt(w * 9f / 16f));
        }

        public static void Apply()
        {
            if (!UsesScreen()) return;
            var current = Screen.currentResolution;
            var full = new Vector2Int(Mathf.Max(1, current.width), Mathf.Max(1, current.height));
            Fallback = Desired == 0 && !SupportsHigh(full);
            Vector2Int target = Desired == 2
                ? full
                : (Desired == 0 && !Fallback ? new Vector2Int(1920, 1080) : new Vector2Int(1280, 720));

            QualitySettings.vSyncCount = 1;
            if (NativeFullscreen)
            {
                Screen.SetResolution(target.x, target.y, FullScreenMode.FullScreenWindow);
                return;
            }

            var fitted = FitWindowTarget(full, target);
            Screen.SetResolution(fitted.x, fitted.y, FullScreenMode.Windowed);
        }

        private static Vector2Int FitWindowTarget(Vector2Int area, Vector2Int requested)
        {
            float ratio = Mathf.Min(1f, Mathf.Min(
                (float)area.x / Mathf.Max(requested.x, 1),
                (float)Mathf.Max(90, area.y - 36) / Mathf.Max(requested.y, 1)));
            return new Vector2Int(
                Mathf.Max(160, Mathf.RoundToInt(requested.x * ratio)),
                Mathf.Max(90, Mathf.RoundToInt(requested.y * ratio)));
        }
    }
}
