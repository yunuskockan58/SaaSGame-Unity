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

        public static readonly Dictionary<string, Vector3> Mounts = new Dictionary<string, Vector3>
        {
            ["lamp"] = new Vector3(-0.52f, 0f, -0.208f),
            ["headset"] = new Vector3(-0.472f, 0f, 0.171f),
        };

        public static readonly Color Ink = Hex("#111b2b");
        public static readonly Color Slate = Hex("#304057");
        public static readonly Color Silver = Hex("#aac1d2");
        public static readonly Color Ice = Hex("#e1ecf0");
        public static readonly Color Mint = Hex("#37f4cf");
        public static readonly Color Blue = Hex("#45bafa");
        public static readonly Color Violet = Hex("#ac8aff");
        public static readonly Color Gold = Hex("#ffb453");
        public static readonly Color[] Lights = { Blue, Mint, Violet };

        public Dictionary<string, Mesh> Library = new Dictionary<string, Mesh>();
        public Dictionary<string, Material> ScreenMats = new Dictionary<string, Material>();
        public List<Bounds> PickBoxes = new List<Bounds>();
        public Matrix4x4 Frame = Matrix4x4.identity;

        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Vector3> _norms = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();
        private readonly Dictionary<string, List<Bounds>> _pickBoxCache = new Dictionary<string, List<Bounds>>();
        private readonly Dictionary<string, Texture2D> _previewCache = new Dictionary<string, Texture2D>();

        private static Mesh _unitCube;
        private static Mesh _unitDrum;
        private static Material _proceduralMat;

        private static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var c);
            return c;
        }

        public static bool Imported(string kind)
        {
            return kind == "chair" || kind == "plant" || kind == "desk" || kind == "pc"
                || Mounts.ContainsKey(kind) || StudioNavigation.SocialKind(kind);
        }

        public static string AssetFileName(string kind, int tier)
        {
            var clampedTier = Mathf.Clamp(tier, 0, 2);
            if (kind == "chair" || kind == "desk" || kind == "pc")
                return $"{kind}_{clampedTier}";
            return StudioLayout.C.GetDict("assets").GetDict(kind).GetString("mesh", kind);
        }

        private static void EnsurePrimitives()
        {
            if (_unitCube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _unitCube = tmp.GetComponent<MeshFilter>().sharedMesh;
                NodeHelpers.SafeDestroy(tmp);
            }
            if (_unitDrum == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _unitDrum = tmp.GetComponent<MeshFilter>().sharedMesh;
                NodeHelpers.SafeDestroy(tmp);
            }
        }

        public static Material ProceduralMaterial()
        {
            if (_proceduralMat != null) return _proceduralMat;
            var shader = Shader.Find("Particles/Standard Surface");
            if (shader != null)
            {
                var mat = new Material(shader)
                {
                    name = "StudioHardwareProcedural",
                    color = Color.white,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 0f);
                if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.12f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.47f);
                _proceduralMat = mat;
            }
            else
            {
                var mat = NodeHelpers.CreateStandardMaterial(Slate, 0.12f, 0.47f);
                mat.name = "StudioHardwareProcedural";
                mat.hideFlags = HideFlags.HideAndDontSave;
                _proceduralMat = mat;
            }
            return _proceduralMat;
        }

        public List<Bounds> GetPickBoxes(string key)
        {
            return _pickBoxCache.TryGetValue(key, out var list) ? list : new List<Bounds>();
        }

        public Mesh Model(string kind, int tier, string mode = "project")
        {
            var key = kind + tier + (mode != "project" ? ":" + mode : "");
            if (Library.TryGetValue(key, out var cached) && cached != null) return cached;

            if (Imported(kind))
            {
                var asset = AssetFileName(kind, tier);
                var loaded = Resources.Load<Mesh>($"ekipman/{asset}");
                if (loaded == null)
                {
                    var prefab = Resources.Load<GameObject>($"ekipman/{asset}");
                    if (prefab != null)
                    {
                        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                        if (mf != null) loaded = mf.sharedMesh;
                    }
                }
                if (loaded != null)
                {
                    Library[key] = loaded;
                    return loaded;
                }
            }

            BeginMesh();
            switch (kind)
            {
                case "desk": Desk(tier); break;
                case "pc":
                case "pc_base": Computer(tier, kind == "pc", mode); break;
                case "monitor": Display(tier, mode); break;
                case "rack": Cabinet(); break;
                case "coffee": Espresso(); break;
                case "ac": Cooler(); break;
            }
            return FinishModel(key);
        }

        public GameObject InstantiateModel(string kind, int tier, Transform parent, string mode = "project")
        {
            var safeMode = string.IsNullOrEmpty(mode) ? "project" : mode;
            if (Imported(kind))
            {
                var asset = AssetFileName(kind, tier);
                var prefab = Resources.Load<GameObject>($"ekipman/{asset}");
                if (prefab != null)
                {
                    var go = UnityEngine.Object.Instantiate(prefab, parent, false);
                    go.name = $"{kind}_{tier}";
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                    if (kind == "pc")
                        ApplyScreenMaterial(go, tier, safeMode, false);
                    return go;
                }
            }

            var mesh = Model(kind, tier, safeMode);
            var fallback = new GameObject($"{kind}_{tier}", typeof(MeshFilter), typeof(MeshRenderer));
            if (parent != null) fallback.transform.SetParent(parent, false);
            fallback.transform.localPosition = Vector3.zero;
            fallback.transform.localRotation = Quaternion.identity;
            fallback.transform.localScale = Vector3.one;
            fallback.GetComponent<MeshFilter>().sharedMesh = mesh;
            fallback.GetComponent<MeshRenderer>().sharedMaterial = ProceduralMaterial();
            return fallback;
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
            light.intensity = 1.15f;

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
                    if (Imported("desk"))
                        deskNode.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);

                    var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
                    var chairTier = extras.GetInt("chair", tier);
                    var chairNode = InstantiateModel("chair", chairTier, modelsGo.transform, mode);
                    chairNode.transform.localPosition = Vector3.forward * (1.15f * cs + ChairSetback);

                    var pcTier = extras.GetInt("pc_tier", tier);
                    var hasMonitor = extras.ContainsKey("monitor");
                    var pcNode = InstantiateModel(hasMonitor ? "pc_base" : "pc", pcTier, modelsGo.transform, mode);
                    pcNode.transform.localPosition = new Vector3(0f, 0.76f, 0f);
                    if (!hasMonitor && Imported("pc"))
                        pcNode.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);

                    foreach (var kv in extras)
                    {
                        if (kv.Key == "chair" || kv.Key == "pc_tier" || kv.Key == "mode" || kv.Key == "station")
                            continue;
                        var extraTier = 0;
                        if (kv.Value != null) int.TryParse(kv.Value.ToString(), out extraTier);
                        var extraNode = InstantiateModel(kv.Key, extraTier, modelsGo.transform, mode);
                        var pos = new Vector3(0f, 0.76f, 0f);
                        if (Mounts.TryGetValue(kv.Key, out var mountOff)) pos += mountOff;
                        extraNode.transform.localPosition = pos;
                        if (Imported(kv.Key))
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
                    if (Imported(kind))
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
                    RenderSettings.ambientLight = new Color(0.82f, 0.89f, 0.93f, 1f);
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

        public Mesh PersonalModel(string worker)
        {
            var key = "keepsakes:" + worker;
            if (Library.TryGetValue(key, out var cached) && cached != null) return cached;

            BeginMesh();
            DeskPersonals.Paint(this, worker);
            return FinishModel(key);
        }

        private void BeginMesh()
        {
            EnsurePrimitives();
            _verts.Clear();
            _norms.Clear();
            _colors.Clear();
            _tris.Clear();
            PickBoxes = new List<Bounds>();
            Frame = Matrix4x4.identity;
        }

        public Mesh FinishModel(string key)
        {
            var mesh = new Mesh
            {
                name = key,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(_verts);
            mesh.SetNormals(_norms);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            Library[key] = mesh;
            _pickBoxCache[key] = PickBoxes;
            _verts.Clear();
            _norms.Clear();
            _colors.Clear();
            _tris.Clear();
            return mesh;
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
        {
            var start = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _norms.Add(normal); _norms.Add(normal); _norms.Add(normal);
            _colors.Add(color); _colors.Add(color); _colors.Add(color);
            _tris.Add(start); _tris.Add(start + 1); _tris.Add(start + 2);
        }

        public void Part(Vector3 pos, Vector3 size, Color color, Vector3 rot = default, bool roundPart = false)
        {
            EnsurePrimitives();
            var shape = roundPart ? _unitDrum : _unitCube;
            var sv = shape.vertices;
            var sn = shape.normals;
            var si = shape.triangles;

            var localRot = Quaternion.Euler(rot * Mathf.Rad2Deg);
            var rotMat = Frame * Matrix4x4.TRS(pos, localRot, Vector3.one);
            var extent = roundPart ? new Vector3(size.x, size.y * 2f, size.z) : size;
            PickBoxes.Add(new Bounds(Frame.MultiplyPoint3x4(pos), extent));

            var baseIndex = _verts.Count;
            for (var i = 0; i < sv.Length; i++)
            {
                var scaled = Vector3.Scale(sv[i], size);
                _verts.Add(rotMat.MultiplyPoint3x4(scaled));
                _norms.Add(rotMat.MultiplyVector(sn[i]).normalized);
                _colors.Add(color);
            }
            for (var i = 0; i < si.Length; i++)
            {
                _tris.Add(baseIndex + si[i]);
            }
        }

        public void Disc(float x, float y, float z, float d, float h, Color c, bool front = false)
        {
            Part(new Vector3(x, y, z), new Vector3(d, h * 0.5f, d), c, new Vector3(front ? Mathf.PI * 0.5f : 0f, 0f, 0f), true);
        }

        public void Desk(int t)
        {
            var top = new[] { Hex("#bb9974"), Ice, Slate }[t];
            var trim = Lights[t];
            var spine = t != 1 ? Ink : Silver;
            Part(new Vector3(0f, 0.724f, 0f), new Vector3(1.15f, 0.04f, 0.54f), spine);
            Part(new Vector3(0f, 0.745f, 0f), new Vector3(1.17f, 0.03f, 0.56f), top);
            Part(new Vector3(0f, 0.61f, -0.18f), new Vector3(0.94f, 0.085f, 0.065f), spine);
            Part(new Vector3(0f, 0.69f, -0.21f), new Vector3(0.81f, 0.046f, 0.11f), Ink);
            foreach (var signX in new[] { -1f, 1f })
            {
                var x = 0.49f * signX;
                if (t == 0)
                {
                    foreach (var z in new[] { -0.2f, 0.2f })
                        Part(new Vector3(x, 0.367f, z), new Vector3(0.045f, 0.69f, 0.045f), Ink);
                }
                else
                {
                    Part(new Vector3(x, 0.34f, 0f), new Vector3(0.082f, 0.58f, 0.11f), spine);
                    Part(new Vector3(x, 0.62f, 0f), new Vector3(0.065f, 0.2f, 0.085f), Silver);
                    Part(new Vector3(x, 0.48f, 0f), new Vector3(0.086f, 0.02f, 0.114f), trim);
                }
                Part(new Vector3(x, 0.04f, 0f), new Vector3(0.084f, 0.045f, 0.5f), spine);
                foreach (var z in new[] { -0.19f, 0.19f })
                    Part(new Vector3(x, 0.015f, z), new Vector3(0.06f, 0.03f, 0.067f), Ink);
                Disc(x, 0.761f, -0.21f, 0.056f, 0.005f, Ink);
                if (t == 2)
                {
                    Part(new Vector3(0.415f * signX, 0.38f, -0.003f), new Vector3(0.045f, 0.73f, 0.045f), Slate, new Vector3(0.49f, 0f, signX * 0.17f));
                    Part(new Vector3(x, 0.066f, 0f), new Vector3(0.02f, 0.008f, 0.44f), trim);
                }
            }
            Part(new Vector3(0f, 0.724f, 0.272f), new Vector3(t < 2 ? 0.75f : 1.1f, 0.012f, 0.007f), trim);
            if (t > 0)
            {
                Part(new Vector3(0.359f, 0.689f, 0.243f), new Vector3(0.142f, 0.04f, 0.063f), Ink);
                for (var i = 0; i < 3; i++)
                    Part(new Vector3(0.318f + i * 0.042f, 0.69f, 0.276f), new Vector3(0.024f, 0.012f, 0.005f), trim);
            }
        }

        public void Screen(float x, float w, float h, float yaw, Color accent, bool chart, string mode)
        {
            Frame = Matrix4x4.TRS(new Vector3(x, 0.29f, -0.12f), Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up), Vector3.one);
            Part(Vector3.zero, new Vector3(w, h, 0.029f), Ink);
            Part(new Vector3(0f, 0f, -0.018f), new Vector3(w * 0.72f, h * 0.6f, 0.017f), Slate);
            if (mode == "idle")
            {
                Part(new Vector3(0f, 0.002f, 0.016f), new Vector3(w - 0.02f, h - 0.022f, 0.004f), Hex("#111c2b"));
                Disc(0f, 0f, 0.021f, h * 0.20f, 0.003f, Hex("#50647b"), true);
                Disc(w * 0.018f, h * 0.023f, 0.025f, h * 0.17f, 0.003f, Hex("#111c2b"), true);
                Part(new Vector3(w * 0.39f, -h * 0.475f, 0.016f), new Vector3(0.016f, 0.004f, 0.004f), Hex("#637482"));
                Frame = Matrix4x4.identity;
                return;
            }
            if (mode == "support")
            {
                Part(new Vector3(0f, 0.002f, 0.016f), new Vector3(w - 0.02f, h - 0.022f, 0.004f), Hex("#123449"));
                Part(new Vector3(0f, h * 0.34f, 0.021f), new Vector3(w * 0.90f, h * 0.14f, 0.004f), Hex("#24566e"));
                Part(new Vector3(-w * 0.25f, h * 0.34f, 0.024f), new Vector3(w * 0.27f, h * 0.036f, 0.003f), Ice);
                var laneColors = new[] { Gold, Mint, Blue };
                for (var i = 0; i < 3; i++)
                {
                    var lineY = h * (0.13f - 0.20f * i);
                    Part(new Vector3(-w * 0.12f, lineY, 0.021f), new Vector3(w * 0.64f, h * 0.14f, 0.004f), Hex("#245367"));
                    Part(new Vector3(-w * 0.39f, lineY, 0.025f), new Vector3(w * 0.035f, h * 0.072f, 0.003f), laneColors[i]);
                    Part(new Vector3(-w * 0.19f, lineY, 0.025f), new Vector3(w * (0.21f + 0.04f * i), h * 0.039f, 0.003f), Ice);
                }
                for (var i = 0; i < 4; i++)
                {
                    var bar = h * (0.16f + 0.09f * ((i + 1) % 3));
                    Part(new Vector3(w * (0.255f + 0.047f * i), -h * 0.31f + bar * 0.5f, 0.022f), new Vector3(w * 0.03f, bar, 0.004f), Mint);
                }
                Frame = Matrix4x4.identity;
                return;
            }
            Part(new Vector3(0f, 0.002f, 0.016f), new Vector3(w - 0.02f, h - 0.022f, 0.004f), Hex("#152940"));
            Part(new Vector3(0f, h * 0.39f, 0.02f), new Vector3(w * 0.93f, 0.016f, 0.004f), Slate);
            var dots = new[] { Gold, Mint, Blue };
            for (var i = 0; i < 3; i++)
                Part(new Vector3(w * (-0.42f + i * 0.04f), h * 0.39f, 0.023f), new Vector3(0.009f, 0.009f, 0.004f), dots[i]);
            Part(new Vector3(-w * 0.34f, 0f, 0.021f), new Vector3(w * 0.013f, h * 0.67f, 0.003f), accent);
            var vals = new[] { 3f, 5f, 4f, 7f, 3f, 6f, 8f };
            var codeColors = new[] { accent, Ice, Gold, Mint };
            for (var i = 0; i < 7; i++)
            {
                var a = vals[i];
                if (chart)
                    Part(new Vector3(w * (-0.24f + 0.096f * i), h * (-0.31f + a * 0.037f), 0.022f),
                        new Vector3(0.056f * w, h * a * 0.074f, 0.004f), i < 5 ? accent : Mint);
                else
                {
                    var length = w * a * 0.062f;
                    Part(new Vector3(w * (-0.28f + 0.036f * (i % 3)) + length * 0.5f, h * (0.27f - i * 0.091f), 0.022f),
                        new Vector3(length, 0.011f, 0.004f), codeColors[i % 4]);
                }
            }
            Part(new Vector3(w * 0.39f, -h * 0.475f, 0.016f), new Vector3(0.02f, 0.005f, 0.004f), Mint);
            Frame = Matrix4x4.identity;
        }

        public void Display(int t, string mode)
        {
            var led = Lights[t];
            var x = t == 0 ? 0f : -0.065f;
            Part(new Vector3(x, 0.019f, -0.144f), new Vector3(0.24f, 0.03f, 0.115f), Slate);
            Part(new Vector3(x, 0.17f, -0.165f), new Vector3(0.039f, 0.304f, 0.04f), Silver);
            if (t == 2)
            {
                Part(new Vector3(x, 0.29f, -0.175f), new Vector3(0.54f, 0.042f, 0.036f), Slate);
                Screen(x - 0.217f, 0.427f, 0.27f, 0.22f, led, false, mode);
                Screen(x + 0.217f, 0.427f, 0.27f, -0.22f, Blue, true, mode);
            }
            else
            {
                Screen(x, t == 0 ? 0.52f : 0.72f, t == 0 ? 0.31f : 0.33f, 0f, led, false, mode);
            }
        }

        public void Computer(int t, bool withDisplay, string mode)
        {
            var led = Lights[t];
            var x = t == 0 ? 0f : -0.065f;
            Part(new Vector3(x, 0.006f, 0.118f), new Vector3(0.73f, 0.01f, 0.253f), Hex("#253248"));
            Part(new Vector3(x, 0.014f, 0.241f), new Vector3(0.71f, 0.005f, 0.006f), led);
            if (withDisplay) Display(t, mode);
            if (t > 0)
            {
                Part(new Vector3(0.465f, 0.165f, -0.042f), new Vector3(0.158f, 0.33f, 0.32f), t == 1 ? Ice : Ink);
                Part(new Vector3(0.465f, 0.165f, 0.122f), new Vector3(0.139f, 0.305f, 0.012f), Slate);
                foreach (var y in new[] { 0.097f, 0.225f })
                {
                    Disc(0.465f, y, 0.13f, 0.117f, 0.008f, led, true);
                    Disc(0.465f, y, 0.136f, 0.092f, 0.007f, Ink, true);
                    Disc(0.465f, y, 0.14f, 0.033f, 0.006f, Silver, true);
                }
                for (var i = 0; i < 6; i++)
                    Part(new Vector3(0.545f, 0.236f, -0.14f + 0.032f * i), new Vector3(0.006f, 0.1f, 0.011f), Slate);
            }
            else
            {
                Part(new Vector3(0.39f, 0.046f, -0.09f), new Vector3(0.205f, 0.092f, 0.19f), Slate);
                Part(new Vector3(0.39f, 0.05f, 0.008f), new Vector3(0.16f, 0.009f, 0.01f), led);
            }
            Part(new Vector3(x - 0.05f, 0.026f, 0.12f), new Vector3(0.393f, 0.024f, 0.14f), Ink);
            for (var j = 0; j < 4; j++)
            {
                for (var i = 0; i < 12; i++)
                    Part(new Vector3(x - 0.22f + 0.031f * i, 0.041f, 0.074f + 0.03f * j),
                        new Vector3(0.026f, 0.009f, 0.023f), (i == 11 || (i == 0 && j == 0)) ? led : Silver);
            }
            Part(new Vector3(x + 0.201f, 0.029f, 0.12f), new Vector3(0.062f, 0.037f, 0.094f), Ice);
            Part(new Vector3(x + 0.201f, 0.05f, 0.103f), new Vector3(0.009f, 0.006f, 0.024f), Ink);
        }

        public void Cabinet()
        {
            Part(new Vector3(0f, 0.465f, 0f), new Vector3(0.512f, 0.93f, 0.48f), Ink);
            foreach (var x in new[] { -0.242f, 0.242f })
                Part(new Vector3(x, 0.465f, 0.248f), new Vector3(0.023f, 0.9f, 0.025f), Silver);
            for (var i = 0; i < 9; i++)
            {
                var y = 0.09f + i * 0.095f;
                Part(new Vector3(0f, y, 0.25f), new Vector3(0.43f, 0.076f, 0.027f), Slate);
                for (var j = 0; j < 8; j++)
                    Part(new Vector3(-0.19f + j * 0.035f, y, 0.267f), new Vector3(0.016f, 0.041f, 0.008f), Ink);
                for (var j = 0; j < 3; j++)
                    Part(new Vector3(0.116f + j * 0.033f, y, 0.269f), new Vector3(0.019f, 0.015f, 0.009f), Hex("#425368"));
            }
        }

        public void Espresso()
        {
            Part(new Vector3(0f, 0.105f, -0.071f), new Vector3(0.32f, 0.21f, 0.16f), Ink);
            Part(new Vector3(0f, 0.267f, 0f), new Vector3(0.35f, 0.138f, 0.3f), Silver);
            Part(new Vector3(0f, 0.274f, 0.155f), new Vector3(0.24f, 0.077f, 0.015f), Ink);
            Part(new Vector3(0f, 0.274f, 0.166f), new Vector3(0.11f, 0.049f, 0.009f), Mint);
            Part(new Vector3(0f, 0.017f, 0f), new Vector3(0.34f, 0.034f, 0.32f), Slate);
            Disc(0f, 0.085f, 0.084f, 0.096f, 0.105f, Ice);
            Disc(0f, 0.139f, 0.084f, 0.078f, 0.004f, Hex("#744325"));
            Disc(0f, 0.178f, 0.076f, 0.046f, 0.046f, Ink);
        }

        public void Cooler()
        {
            Part(Vector3.zero, new Vector3(0.554f, 0.24f, 0.18f), Ice);
            Part(new Vector3(0f, -0.053f, 0.093f), new Vector3(0.51f, 0.079f, 0.012f), Ink);
            for (var i = 0; i < 3; i++)
                Part(new Vector3(0f, -0.078f + i * 0.025f, 0.102f), new Vector3(0.48f, 0.009f, 0.023f), Silver);
            Part(new Vector3(-0.14f, 0.058f, 0.094f), new Vector3(0.144f, 0.02f, 0.009f), Blue);
        }
    }
}
