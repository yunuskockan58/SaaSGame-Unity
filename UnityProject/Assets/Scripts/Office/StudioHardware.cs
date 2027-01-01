using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.Office
{
    /// <summary>
    /// Equipment GLB prefab instantiator, procedural hardware mesh builder,
    /// live display screen material cache, and offscreen 3D preview renderer.
    /// </summary>
    public class StudioHardware
    {
        public const float ChairSetback = 0.15f;

        public static readonly Color Ink = Hex("#111b2b");
        public static readonly Color Slate = Hex("#304057");
        public static readonly Color Ice = Hex("#e1ecf0");
        public static readonly Color Mint = Hex("#37f4cf");
        public static readonly Color Blue = Hex("#45bafa");
        public static readonly Color Violet = Hex("#ac8aff");
        public static readonly Color Gold = Hex("#ffb453");
        public static readonly Color[] Lights = { Blue, Mint, Violet };
        public Dictionary<string, Material> ScreenMats = new Dictionary<string, Material>();
        private readonly Dictionary<string, Texture2D> _previewCache = new Dictionary<string, Texture2D>();

        private static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var c);
            return c;
        }

        public static string AssetFileName(string kind, int tier)
        {
            if (kind == "chair" || kind == "desk" || kind == "pc" || kind == "pc_base" || kind == "monitor")
                return $"{kind}_{Mathf.Clamp(tier, 0, 2)}";
            var asset = StudioLayout.C.GetDict("assets").GetDict(kind);
            var upgrades = asset.GetList("upgrades");
            if (tier > 0 && tier <= upgrades.Count && upgrades[tier - 1] is Dictionary<string, object> upgrade)
                asset = upgrade;
            return asset.GetString("mesh", kind);
        }

        public GameObject InstantiateModel(string kind, int tier, Transform parent, string mode = "project")
        {
            var asset = AssetFileName(kind, tier);
            var prefab = Resources.Load<GameObject>($"ekipman/{asset}");
            if (prefab == null)
            {
                Debug.LogError($"Missing equipment model: {asset}");
                return NodeHelpers.CreateNode3D($"{kind}_{tier}", parent);
            }
            var go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = $"{kind}_{tier}";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            if (kind == "toilet") ToiletCabin.Attach(go);
            if (kind == "pc" || kind == "monitor")
                ApplyScreenMaterial(go, tier, string.IsNullOrEmpty(mode) ? "project" : mode, false);
            return go;
        }

        public void ApplyScreenMaterial(GameObject instance, int tier, string mode, bool chart)
        {
            if (instance == null) return;
            var safeMode = string.IsNullOrEmpty(mode) ? "project" : mode;

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;
                    var mname = mat.name ?? "";
                    if (mname.StartsWith("ScreenFaceChart", StringComparison.Ordinal))
                    {
                        var target = ScreenMaterial(tier, safeMode, true);
                        if (mats[i] != target)
                        {
                            mats[i] = target;
                            changed = true;
                        }
                    }
                    else if (mname.StartsWith("ScreenFace", StringComparison.Ordinal))
                    {
                        var target = ScreenMaterial(tier, safeMode, chart);
                        if (mats[i] != target)
                        {
                            mats[i] = target;
                            changed = true;
                        }
                    }
                }

                if (!changed)
                {
                    var goName = r.gameObject.name ?? "";
                    if (goName.StartsWith("ScreenFaceChart", StringComparison.Ordinal))
                    {
                        mats[0] = ScreenMaterial(tier, safeMode, true);
                        changed = true;
                    }
                    else if (goName.StartsWith("ScreenFace", StringComparison.Ordinal))
                    {
                        mats[0] = ScreenMaterial(tier, safeMode, chart);
                        changed = true;
                    }
                }

                if (changed)
                    r.sharedMaterials = mats;
            }
        }

        public Material ScreenMaterial(int tier, string mode, bool chart)
        {
            var safeMode = string.IsNullOrEmpty(mode) ? "project" : mode;
            var key = $"{tier}:{safeMode}:{(chart ? "chart" : "code")}";
            if (ScreenMats.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 160;
            const int h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = $"ScreenTex_{tier}_{safeMode}_{(chart ? "chart" : "code")}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var accent = Lights[Mathf.Clamp(tier, 0, 2)];
            if (chart && safeMode == "project") accent = Blue;

            if (safeMode == "idle")
            {
                FillRect(tex, 0, 0, w, h, Hex("#111c2b"));
                FillRect(tex, 4, 4, w - 8, h - 8, Hex("#142233"));
                FillCircle(tex, w / 2, h / 2, 16, Hex("#5a7490"));
                FillCircle(tex, w / 2 + 7, h / 2 - 6, 14, Hex("#142233"));
                FillRect(tex, w - 24, h - 8, 10, 3, Hex("#637482"));
            }
            else if (safeMode == "support")
            {
                FillRect(tex, 0, 0, w, h, Hex("#123449"));
                FillRect(tex, 8, 10, w - 16, 12, Hex("#24566e"));
                FillRect(tex, 14, 14, 44, 4, Ice);
                var laneColors = new[] { Gold, Mint, Blue };
                for (var i = 0; i < 3; i++)
                {
                    var ly = 28 + i * 18;
                    FillRect(tex, 8, ly, 98, 13, Hex("#245367"));
                    FillRect(tex, 13, ly + 3, 6, 7, laneColors[i]);
                    FillRect(tex, 24, ly + 5, 34 + i * 10, 3, Ice);
                }
                for (var i = 0; i < 4; i++)
                {
                    var bh = 16 + ((i + 1) % 3) * 12;
                    FillRect(tex, 114 + i * 10, 80 - bh, 7, bh, Mint);
                }
            }
            else
            {
                FillRect(tex, 0, 0, w, h, Hex("#152940"));
                FillRect(tex, 6, 6, w - 12, 9, Slate);
                var dots = new[] { Gold, Mint, Blue };
                for (var i = 0; i < 3; i++) FillRect(tex, 11 + i * 9, 8, 5, 5, dots[i]);
                FillRect(tex, 18, 22, 4, 62, accent);
                var heights = new[] { 3, 5, 4, 7, 3, 6, 8 };
                var lineColors = new[] { accent, Ice, Gold, Mint };
                if (chart)
                {
                    for (var i = 0; i < 7; i++)
                    {
                        var bh = heights[i] * 7;
                        FillRect(tex, 34 + i * 16, 80 - bh, 11, bh, i < 5 ? accent : Mint);
                    }
                }
                else
                {
                    for (var i = 0; i < 7; i++)
                    {
                        var lw = heights[i] * 12;
                        var lx = 30 + (i % 3) * 7;
                        FillRect(tex, lx, 26 + i * 8, lw, 4, lineColors[i % 4]);
                    }
                }
                FillRect(tex, w - 24, h - 7, 11, 3, Mint);
            }
            tex.Apply(false, false);

            var mat = NodeHelpers.CreateStandardMaterial(Color.white, 0.05f, 0.76f);
            mat.name = chart ? "ScreenFaceChart" : "ScreenFace";
            mat.hideFlags = HideFlags.HideAndDontSave;
            mat.mainTexture = tex;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * (safeMode != "idle" ? 0.62f : 0.30f));
            ScreenMats[key] = mat;
            return mat;
        }

        public Texture2D RenderPreviewTexture(string kind, int tier, int width = 280, int height = 160, Dictionary<string, object> extras = null)
        {
            var w = Mathf.Max(16, width);
            var h = Mathf.Max(16, height);
            var mode = extras != null && extras.TryGetValue("mode", out var modeObj)
                ? modeObj?.ToString() ?? "project"
                : "project";

            var extrasSig = extras == null || extras.Count == 0
                ? ""
                : string.Join(",", extras.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
            var cacheKey = $"{kind}:{tier}:{w}x{h}:{extrasSig}";
            if (_previewCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var isBundle = kind == "desk" && extras != null && extras.Count > 0;
            var previewRoot = new GameObject("HardwarePreviewStage")
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            previewRoot.transform.position = new Vector3(0f, -5000f, 0f);

            var modelsGo = new GameObject("PreviewModels");
            modelsGo.transform.SetParent(previewRoot.transform, false);

            var camGo = new GameObject("PreviewCamera", typeof(Camera));
            camGo.transform.SetParent(previewRoot.transform, false);
            var cam = camGo.GetComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);

            var lightGo = new GameObject("PreviewLight", typeof(Light));
            lightGo.transform.SetParent(previewRoot.transform, false);
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 0.85f;

            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            var prevAmbientMode = RenderSettings.ambientMode;
            var prevAmbientLight = RenderSettings.ambientLight;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = $"Preview_{kind}_{tier}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            try
            {
                if (isBundle)
                {
                    var deskNode = InstantiateModel("desk", tier, modelsGo.transform, mode);
                    deskNode.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);

                    var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
                    var chairTier = extras.GetInt("chair", tier);
                    var chairNode = InstantiateModel("chair", chairTier, modelsGo.transform, mode);
                    chairNode.transform.localPosition = Vector3.forward * (1.15f * cs + ChairSetback);

                    var pcTier = extras.GetInt("pc_tier", tier);
                    var hasMonitor = extras.ContainsKey("monitor");
                    var pcNode = InstantiateModel(hasMonitor ? "pc_base" : "pc", pcTier, modelsGo.transform, mode);
                    pcNode.transform.localPosition = new Vector3(0f, 0.76f, 0f);
                    pcNode.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);

                    foreach (var kv in extras)
                    {
                        if (kv.Key == "chair" || kv.Key == "pc_tier" || kv.Key == "mode" || kv.Key == "station")
                            continue;
                        var extraTier = 0;
                        if (kv.Value != null) int.TryParse(kv.Value.ToString(), out extraTier);
                        var extraNode = InstantiateModel(kv.Key, extraTier, modelsGo.transform, mode);
                        var pos = new Vector3(0f, 0.76f, 0f);
                        extraNode.transform.localPosition = pos;
                        extraNode.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);
                    }

                    cam.orthographicSize = 1.33f * 0.5f;
                    cam.transform.localPosition = new Vector3(1.6f, 1.95f, 3.1f);
                    cam.transform.LookAt(previewRoot.transform.TransformPoint(new Vector3(0f, 0.57f, 0f)));
                    lightGo.transform.localRotation = Quaternion.Euler(45f, 32f, 0f);
                }
                else
                {
                    var item = InstantiateModel(kind, tier, modelsGo.transform, mode);
                    if (kind != "rack" && kind != "ac")
                        item.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);

                    var bounds = new Bounds(previewRoot.transform.position, Vector3.zero);
                    var hasBounds = false;
                    foreach (var r in item.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        if (!hasBounds)
                        {
                            bounds = r.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(r.bounds);
                        }
                    }
                    if (!hasBounds)
                        bounds = new Bounds(previewRoot.transform.position + Vector3.up * 0.3f, Vector3.one * 0.6f);

                    cam.orthographicSize = Mathf.Max(0.15f, bounds.size.magnitude * 0.585f);
                    cam.transform.position = bounds.center + new Vector3(1f, 0.65f, 1.65f).normalized * 3.4f;
                    cam.transform.LookAt(bounds.center);
                    lightGo.transform.localRotation = Quaternion.Euler(52f, -25f, 0f);
                }

                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.62f, 0.65f, 0.69f, 1f);
                    cam.targetTexture = rt;
                    RenderTexture.active = rt;
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply(false, false);
                }
                else
                {
                    tex.Apply(false, false);
                }
            }
            finally
            {
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientLight = prevAmbientLight;
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                NodeHelpers.SafeDestroy(previewRoot);
            }

            _previewCache[cacheKey] = tex;
            return tex;
        }

        private static void FillRect(Texture2D img, int x0, int y0, int w, int h, Color c)
        {
            var xEnd = Mathf.Min(img.width, x0 + w);
            var yEnd = Mathf.Min(img.height, y0 + h);
            for (var y = Mathf.Max(0, y0); y < yEnd; y++)
            {
                var py = img.height - 1 - y;
                for (var x = Mathf.Max(0, x0); x < xEnd; x++)
                    img.SetPixel(x, py, c);
            }
        }

        private static void FillCircle(Texture2D img, int cx, int cy, int r, Color c)
        {
            var r2 = r * r;
            for (var y = Mathf.Max(0, cy - r); y <= Mathf.Min(img.height - 1, cy + r); y++)
            {
                var dy = y - cy;
                var py = img.height - 1 - y;
                for (var x = Mathf.Max(0, cx - r); x <= Mathf.Min(img.width - 1, cx + r); x++)
                {
                    var dx = x - cx;
                    if (dx * dx + dy * dy <= r2) img.SetPixel(x, py, c);
                }
            }
        }
    }
}
