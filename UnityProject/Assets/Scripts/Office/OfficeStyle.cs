using System;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.Office
{
    /// <summary>
    /// Purely cosmetic office customization (floor, wall & lighting).
    /// Zero impact on cash, economy, grid, A* navigation, heat, or staff stats.
    /// </summary>
    public class OfficeStyle
    {
        public const string CatalogPath = "Data/office_style_catalog.json";
        public static readonly string[] Categories = { "floor", "wall", "lighting" };

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();
        private static readonly Dictionary<string, Dictionary<string, Dictionary<string, object>>> _index =
            new Dictionary<string, Dictionary<string, Dictionary<string, object>>>();

        private static readonly Dictionary<int, Color> BaseColors = new Dictionary<int, Color>();
        private static readonly Dictionary<int, float> BaseEnergies = new Dictionary<int, float>();

        static OfficeStyle()
        {
            RegisterCoreHooks();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterCoreHooks()
        {
            ChapterSave.OfficeStyleValid = ValidSave;
        }

        public static Dictionary<string, object> Catalog()
        {
            if (_cache.Count > 0) return _cache;
            string text = "";
            if (JsonHelper.DataFileExists(CatalogPath))
            {
                text = JsonHelper.ReadDataFile(CatalogPath);
            }
            else
            {
                text = JsonLoader.ReadText("office_style_catalog.json");
            }
            if (string.IsNullOrEmpty(text))
            {
                Debug.LogError("Missing office style catalog: " + CatalogPath);
                return new Dictionary<string, object>();
            }
            var parsed = JsonHelper.ParseDict(text);
            if (parsed == null || parsed.Count == 0)
            {
                Debug.LogError("Invalid office style catalog JSON");
                return new Dictionary<string, object>();
            }
            _cache = parsed;
            _index.Clear();
            foreach (var cat in Categories)
            {
                var map = new Dictionary<string, Dictionary<string, object>>();
                foreach (var rawEntry in _cache.GetList(cat))
                {
                    if (rawEntry is Dictionary<string, object> entry && entry.ContainsKey("id"))
                    {
                        map[entry.GetString("id", "")] = entry;
                    }
                }
                _index[cat] = map;
            }
            return _cache;
        }

        public static List<object> Options(string category) => Catalog().GetList(category);

        public static Dictionary<string, object> Option(string category, string id)
        {
            Catalog();
            if (_index.TryGetValue(category, out var map) && map.TryGetValue(id, out var entry))
                return entry;
            return new Dictionary<string, object>();
        }

        public static bool HasOption(string category, string id)
        {
            Catalog();
            return _index.TryGetValue(category, out var map) && map.ContainsKey(id);
        }

        public static Dictionary<string, object> Defaults()
        {
            var d = Catalog().GetDict("defaults");
            return new Dictionary<string, object>
            {
                ["floor"] = d.GetString("floor", "wood"),
                ["wall"] = d.GetString("wall", "sand"),
                ["lighting"] = d.GetString("lighting", "neutral"),
            };
        }

        public static Dictionary<string, object> Current(Dictionary<string, object> style)
        {
            var outDict = Defaults();
            if (style == null) return outDict;
            foreach (var cat in Categories)
            {
                if (style.ContainsKey(cat))
                {
                    var id = style.GetString(cat, "");
                    if (HasOption(cat, id)) outDict[cat] = id;
                }
            }
            return outDict;
        }

        public static bool IsDefault(Dictionary<string, object> style)
        {
            if (style == null || style.Count == 0) return true;
            var d = Defaults();
            foreach (var kv in style)
            {
                if (Array.IndexOf(Categories, kv.Key) < 0) return false;
                if (kv.Value is not string s || s != d.GetString(kv.Key, "")) return false;
            }
            return true;
        }

        public static bool ValidSave(object raw)
        {
            if (raw is not Dictionary<string, object> dict || dict.Count == 0) return false;
            foreach (var kv in dict)
            {
                if (Array.IndexOf(Categories, kv.Key) < 0) return false;
                if (kv.Value is not string s || !HasOption(kv.Key, s)) return false;
            }
            return true;
        }

        public static bool SetChoice(Shift sim, string category, string id)
        {
            if (sim == null || Array.IndexOf(Categories, category) < 0 || !HasOption(category, id))
                return false;
            var next = Current(sim.OfficeStyle);
            next[category] = id;
            sim.OfficeStyle = IsDefault(next) ? new Dictionary<string, object>() : next;
            return true;
        }

        public static void ResetDefault(Shift sim)
        {
            if (sim != null) sim.OfficeStyle = new Dictionary<string, object>();
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }

        public static Color RoomWallColor(Dictionary<string, object> style)
        {
            var cur = Current(style);
            var wallOpt = Option("wall", cur.GetString("wall", "sand"));
            return ParseHex(wallOpt.GetString("room_wall", "#516c78"), new Color(0.32f, 0.42f, 0.47f));
        }

        public static Color OfficeRoomWallColor(Dictionary<string, object> style)
        {
            var cur = Current(style);
            var wallOpt = Option("wall", cur.GetString("wall", "sand"));
            var side = ParseHex(wallOpt.GetString("side_color", "#cbb99e"), new Color(0.8f, 0.73f, 0.62f));
            var warm = ParseHex("#c4a882", side);
            return Color.Lerp(side, warm, 0.35f);
        }

        public static void Apply(GameObject sceneNode, Dictionary<string, object> style,
            StudioScene studioSet = null, OfficeCourtyard courtyard = null,
            Light sun = null)
        {
            if (sceneNode == null) return;
            var cur = Current(style);
            var floorOpt = Option("floor", cur.GetString("floor", "wood"));
            var wallOpt = Option("wall", cur.GetString("wall", "sand"));
            var lightOpt = Option("lighting", cur.GetString("lighting", "neutral"));

            if (courtyard != null) courtyard.ApplyStyle(floorOpt, wallOpt, lightOpt);
            if (studioSet != null) studioSet.ApplyStyle(floorOpt, wallOpt);

            ApplyLighting(sceneNode, style, false, sun, courtyard);
        }

        public static void ApplyLighting(GameObject sceneNode, Dictionary<string, object> style,
            bool updateSunBase = false, Light sun = null,
            OfficeCourtyard courtyard = null)
        {
            if (sceneNode == null) return;
            var cur = Current(style);
            var lightOpt = Option("lighting", cur.GetString("lighting", "neutral"));
            var sunTint = ParseHex(lightOpt.GetString("sun_tint", "#ffffff"), Color.white);
            var sunEnergy = (float)lightOpt.GetDouble("sun_energy", 1.0);

            if (sun != null)
            {
                var id = sun.GetEntityId().GetHashCode();
                if (updateSunBase || !BaseColors.ContainsKey(id))
                {
                    BaseColors[id] = sun.color;
                    BaseEnergies[id] = sun.intensity;
                }
                sun.color = BaseColors[id] * sunTint;
                sun.intensity = BaseEnergies[id] * sunEnergy;
            }

            if (courtyard != null) courtyard.ApplyLightingStyle(lightOpt);
        }
    }
}
