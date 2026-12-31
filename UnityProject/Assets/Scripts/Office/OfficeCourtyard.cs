using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Pure presentation courtyard, neighborhood terrain, street lighting, and
    /// directional cutaway starter shell. No collision, input, clock advance, or save data.
    /// </summary>
    public class OfficeCourtyard : MonoBehaviour
    {
        public const float YMeadowTop = -0.340f;
        public const float YApronTop = -0.300f;
        public const float YCourtyardTop = -0.260f;
        public const float YRoadTop = -0.230f;
        public const float YParkingTop = -0.220f;
        public const float YRoadMarkTop = -0.212f;
        public const float YParkingMarkTop = -0.202f;
        public const float YSidewalkTop = -0.190f;
        public const float YLawnCurbTop = -0.180f;
        public const float YCurbTop = -0.170f;
        public const float YLawnGrassTop = -0.160f;
        public const float YPlinthTop = -0.060f;
        public const float YFloorTop = 0.000f;

        private static readonly HashSet<string> BackWallHexes = new HashSet<string> { "dad0b9", "c9cebd", "ddd3c1", "d7cbb7" };
        private static readonly HashSet<string> SideWallHexes = new HashSet<string> { "b5c2b6", "bcc5b6" };

        private readonly Dictionary<string, List<Matrix4x4>> _batches = new Dictionary<string, List<Matrix4x4>>();
        private readonly Dictionary<string, List<Matrix4x4>> _envBatches = new Dictionary<string, List<Matrix4x4>>();
        private readonly Dictionary<string, Mesh> _shapes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, GameObject> _roots = new Dictionary<string, GameObject>();

        private string _passName = "outside";
        public bool EmptyLotMode;

        private readonly List<Material> _globes = new List<Material>();
        private readonly List<Material> _lampGlows = new List<Material>();
        private readonly List<Material> _winWarmA = new List<Material>();
        private readonly List<Material> _winWarmB = new List<Material>();
        private readonly List<Light> _streetLights = new List<Light>();
        private readonly List<(Light light, float energy)> _hostIndoorLights = new List<(Light, float)>();
        public Light Practical;
        private float _lastT = -1f;

        public GameObject BackScreen;
        public GameObject SideScreen;
        public GameObject FrontScreen;
        public GameObject RightScreen;

        private readonly List<(Material mat, string hex)> _floorEntries = new List<(Material, string)>();
        private readonly List<(Material mat, string hex, string section, Color baseColor)> _wallEntries =
            new List<(Material, string, string, Color)>();

        private Color _styleAmbientTint = Color.white;
        private float _styleAmbientEnergy = 1f;
        private Color _stylePracticalTint = Hex("#f3e6cf");
        private float _stylePracticalEnergy = 1f;
        private float _styleGlobeEnergy = 1f;

        private static Color Hex(string html)
        {
            var s = html.StartsWith("#") ? html : "#" + html;
            return ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.white;
        }

        private static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private Transform EnsureRoot(string section)
        {
            if (!_roots.TryGetValue(section, out var go) || go == null)
            {
                go = NodeHelpers.CreateNode3D(section, transform);
                _roots[section] = go;
            }
            return go.transform;
        }

        public void Box(float x, float y, float z, float sx, float sy, float sz, string c, float twist = 0f)
        {
            Piece("box", new Vector3(x, y, z), new Vector3(sx, sy, sz), c, twist);
        }

        public void Piece(string shape, Vector3 p, Vector3 s, string c, float twist = 0f, float lean = 0f)
        {
            var key = $"{_passName}:{shape}:{c}";
            if (!_batches.TryGetValue(key, out var list))
            {
                list = new List<Matrix4x4>();
                _batches[key] = list;
            }
            var rot = Quaternion.AngleAxis(twist * Mathf.Rad2Deg, Vector3.up)
                    * Quaternion.AngleAxis(lean * Mathf.Rad2Deg, Vector3.back);
            list.Add(Matrix4x4.TRS(p, rot, s));
        }

        public void Prop(string assetName, Vector3 pos, float yawDeg = 0f, float scaleF = 1f)
        {
            var key = $"{_passName}:{assetName}";
            if (!_envBatches.TryGetValue(key, out var list))
            {
                list = new List<Matrix4x4>();
                _envBatches[key] = list;
            }
            list.Add(Matrix4x4.TRS(pos, Quaternion.AngleAxis(yawDeg, Vector3.up), Vector3.one * scaleF));
        }

        public GameObject PbrBox(Vector3 pos, Vector3 size, Material mat, string section = "",
            ShadowCastingMode castShadow = ShadowCastingMode.On)
        {
            var sec = string.IsNullOrEmpty(section) ? _passName : section;
            var parent = EnsureRoot(sec);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PbrBox";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var col = go.GetComponent<Collider>();
            NodeHelpers.SafeDestroy(col);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadow;
            return go;
        }

        private Mesh MeshFor(string kind)
        {
            if (_shapes.TryGetValue(kind, out var cached)) return cached;
            PrimitiveType ptype = (kind == "crown" || kind == "pebble")
                ? PrimitiveType.Sphere
                : (kind == "tube" || kind == "pot")
                    ? PrimitiveType.Cylinder
                    : PrimitiveType.Cube;
            var tmp = GameObject.CreatePrimitive(ptype);
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            NodeHelpers.SafeDestroy(tmp);
            _shapes[kind] = mesh;
            return mesh;
        }

        public void Flush()
        {
            foreach (var kv in _batches)
            {
                var parts = kv.Key.Split(':');
                var section = parts[0];
                var shapeKind = parts[1];
                var hex = parts[2];
                var parent = EnsureRoot(section);
                var mesh = MeshFor(shapeKind);
                var baseColor = Hex(hex);
                var mat = NodeHelpers.CreateStandardMaterial(baseColor, 0f, section == "road_markings" ? 0.06f : 0.10f);
                mat.hideFlags = HideFlags.HideAndDontSave;
                if (hex == "ffe9af" || hex == "ffcc80")
                {
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", baseColor * 0.55f);
                    _globes.Add(mat);
                }
                var castShadow = section == "road_markings" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                var transforms = kv.Value;
                for (var i = 0; i < transforms.Count; i++)
                {
                    var go = new GameObject($"{shapeKind}_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(parent, false);
                    var m = transforms[i];
                    go.transform.localPosition = m.GetColumn(3);
                    go.transform.localRotation = m.rotation;
                    go.transform.localScale = m.lossyScale;
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = castShadow;
                }
                if (section == "office_floor")
                    _floorEntries.Add((mat, hex));
                else if (section == "back" && BackWallHexes.Contains(hex))
                    _wallEntries.Add((mat, hex, section, baseColor));
                else if ((section == "side" || section == "front" || section == "right") && SideWallHexes.Contains(hex))
                    _wallEntries.Add((mat, hex, section, baseColor));
            }
            _batches.Clear();

            foreach (var kv in _envBatches)
            {
                var parts = kv.Key.Split(':');
                var section = parts[0];
                var assetName = parts[1];
                var transforms = kv.Value;
                if (transforms.Count == 0) continue;
                var parent = EnsureRoot(section);
                for (var i = 0; i < transforms.Count; i++)
                {
                    var m = transforms[i];
                    var spawned = EnvironmentAssets.SpawnMesh(parent, assetName, m.GetColumn(3),
                        m.rotation.eulerAngles.y * Mathf.Deg2Rad, m.lossyScale, true, ShadowCastingMode.On);
                    if (spawned != null)
                    {
                        EnvironmentAssets.RegisterNightMaterials(spawned, _lampGlows, _winWarmA, _winWarmB);
                    }
                }
            }
            _envBatches.Clear();
        }

        private void BuildCrosswalk(float cx, float cz, bool alongX, float span)
        {
            var prevPass = _passName;
            _passName = "road_markings";
            const int stripes = 5;
            var step = span / stripes;
            const float markH = 0.008f;
            var markY = YRoadMarkTop - markH * 0.5f;
            for (var i = 0; i < stripes; i++)
            {
                var off = -span * 0.5f + (i + 0.5f) * step;
                if (alongX) Box(cx + off, markY, cz, step * 0.52f, markH, 2.2f, "d6d2be");
                else Box(cx, markY, cz + off, 2.2f, markH, step * 0.52f, "d6d2be");
            }
            _passName = prevPass;
        }

        private void BuildNeighborhoodTerrainAndRoads()
        {
            var grassMat = EnvironmentAssets.PbrMaterial("grass_meadow", 6.5f, Color.white, true, 0.94f, 0.20f);
            var paverMat = EnvironmentAssets.PbrMaterial("paver_courtyard", 2.0f, Color.white, true, 0.90f, 0.72f);
            var asphaltMat = EnvironmentAssets.PbrMaterial("asphalt", 3.8f, Color.white, true, 0.90f, 0.68f);
            var sidewalkMat = EnvironmentAssets.PbrMaterial("sidewalk_stone", 2.2f, Hex("#ebe6dc"), true, 0.90f, 0.62f);
            var plinthMat = EnvironmentAssets.PbrMaterial("sidewalk_stone", 2.2f, Hex("#948a7a"), true, 0.93f, 0.52f);
            var brickMat = EnvironmentAssets.PbrMaterial("brick_warm", 1.8f, Color.white, true, 0.90f, 0.72f);

            var curbMat = NodeHelpers.CreateStandardMaterial(Hex("#bfb9a6"), 0f, 0.08f);
            curbMat.hideFlags = HideFlags.HideAndDontSave;
            var markMat = NodeHelpers.CreateStandardMaterial(Hex("#d6d2be"), 0f, 0.06f);
            markMat.hideFlags = HideFlags.HideAndDontSave;
            var pondBedMat = NodeHelpers.CreateStandardMaterial(Hex("#2e4b52"), 0f, 0.05f);
            pondBedMat.hideFlags = HideFlags.HideAndDontSave;
            var pondWaterMat = NodeHelpers.CreateStandardMaterial(new Color(0.24f, 0.56f, 0.62f, 0.72f), 0.12f, 0.86f);
            NodeHelpers.SetStandardTransparency(pondWaterMat, new Color(0.24f, 0.56f, 0.62f, 0.72f));
            pondWaterMat.hideFlags = HideFlags.HideAndDontSave;
            var soilMat = NodeHelpers.CreateStandardMaterial(Hex("#5a5146"), 0f, 0.04f);
            soilMat.hideFlags = HideFlags.HideAndDontSave;

            _passName = "outside";
            PbrBox(new Vector3(8f, YMeadowTop - 0.25f, 9f), new Vector3(240f, 0.50f, 240f), grassMat, "outside", ShadowCastingMode.Off);

            // Empty-lot ground
            var outerMeadowMat = NodeHelpers.CreateStandardMaterial(Hex("#59754D"), 0f, 0.04f);
            outerMeadowMat.hideFlags = HideFlags.HideAndDontSave;
            PbrBox(new Vector3(8f, -0.032f - 0.12f, 9f), new Vector3(240f, 0.24f, 240f), outerMeadowMat, "empty_lot_ground", ShadowCastingMode.Off);
            var elRect = StudioLayout.EMPTY_LOT_RECT;
            var elMin = StudioLayout.Ground(new System.Numerics.Vector2(elRect.Position.X, elRect.Position.Y));
            var elMax = StudioLayout.Ground(new System.Numerics.Vector2(elRect.End.X, elRect.End.Y));
            var elCx = (elMin.X + elMax.X) * 0.5f;
            var elCz = (elMin.Z + elMax.Z) * 0.5f;
            var elW = elMax.X - elMin.X;
            var elD = elMax.Z - elMin.Z;
            var lotGrassMat = new Material(grassMat) { hideFlags = HideFlags.HideAndDontSave };
            lotGrassMat.mainTextureScale = new Vector2(Mathf.Max(2f, elW * 0.45f), Mathf.Max(2f, elD * 0.45f));
            PbrBox(new Vector3(elCx, -0.008f - 0.012f, elCz), new Vector3(elW, 0.024f, elD), lotGrassMat, "empty_lot_ground", ShadowCastingMode.Off);

            var lotBorderMat = NodeHelpers.CreateStandardMaterial(Hex("#E6E1D3"), 0f, 0.10f);
            lotBorderMat.hideFlags = HideFlags.HideAndDontSave;
            var lotPostMat = NodeHelpers.CreateStandardMaterial(Hex("#D8D2C5"), 0f, 0.12f);
            lotPostMat.hideFlags = HideFlags.HideAndDontSave;
            var lotCapMat = NodeHelpers.CreateStandardMaterial(Hex("#A89882"), 0f, 0.18f);
            lotCapMat.hideFlags = HideFlags.HideAndDontSave;
            const float bw = 0.14f;
            const float bh = 0.020f;
            var by = 0.012f - bh * 0.5f;
            PbrBox(new Vector3(elCx, by, elMin.Z - bw * 0.5f), new Vector3(elW + bw * 2f, bh, bw), lotBorderMat, "empty_lot_ground", ShadowCastingMode.Off);
            PbrBox(new Vector3(elCx, by, elMax.Z + bw * 0.5f), new Vector3(elW + bw * 2f, bh, bw), lotBorderMat, "empty_lot_ground", ShadowCastingMode.Off);
            PbrBox(new Vector3(elMin.X - bw * 0.5f, by, elCz), new Vector3(bw, bh, elD), lotBorderMat, "empty_lot_ground", ShadowCastingMode.Off);
            PbrBox(new Vector3(elMax.X + bw * 0.5f, by, elCz), new Vector3(bw, bh, elD), lotBorderMat, "empty_lot_ground", ShadowCastingMode.Off);
            foreach (var corner in new[]
            {
                new Vector2(elMin.X - bw * 0.5f, elMin.Z - bw * 0.5f),
                new Vector2(elMax.X + bw * 0.5f, elMin.Z - bw * 0.5f),
                new Vector2(elMin.X - bw * 0.5f, elMax.Z + bw * 0.5f),
                new Vector2(elMax.X + bw * 0.5f, elMax.Z + bw * 0.5f),
            })
            {
                PbrBox(new Vector3(corner.x, 0.012f + 0.21f, corner.y), new Vector3(0.18f, 0.42f, 0.18f), lotPostMat, "empty_lot_ground", ShadowCastingMode.Off);
                PbrBox(new Vector3(corner.x, 0.012f + 0.42f + 0.025f, corner.y), new Vector3(0.22f, 0.05f, 0.22f), lotCapMat, "empty_lot_ground", ShadowCastingMode.Off);
            }

            // Courtyard pavers
            const float pavH = 0.12f;
            var pavY = YCourtyardTop - pavH * 0.5f;
            PbrBox(new Vector3(0.20f, pavY, 2.60f), new Vector3(10.00f, pavH, 13.60f), paverMat, "starter_lot_hardscape", ShadowCastingMode.Off);
            PbrBox(new Vector3(0.20f, pavY, 11.30f), new Vector3(10.00f, pavH, 3.80f), paverMat, "starter_lot_hardscape", ShadowCastingMode.Off);
            PbrBox(new Vector3(6.00f, pavY, 18.50f), new Vector3(2.40f, pavH, 10.60f), paverMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(15.10f, pavY, 5.00f), new Vector3(19.80f, pavH, 2.00f), paverMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(9.30f, pavY, 21.60f), new Vector3(4.20f, pavH, 2.00f), paverMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(-0.86f, pavY, 18.90f), new Vector3(11.32f, pavH, 1.80f), paverMat, "outside", ShadowCastingMode.Off);

            // Starter building foundation plinth
            var plinthH = YPlinthTop - YMeadowTop;
            var plinthY = YMeadowTop + plinthH * 0.5f;
            PbrBox(new Vector3(0f, plinthY, -0.08f), new Vector3(7.20f, plinthH, 6.16f), plinthMat, "starter_lot_hardscape");
            PbrBox(new Vector3(0.60f, plinthY, 6.00f), new Vector3(7.80f, plinthH, 6.00f), plinthMat, "starter_lot_hardscape");

            // South access road & visitor parking bay
            const float roadH = 0.12f;
            var roadY = YRoadTop - roadH * 0.5f;
            PbrBox(new Vector3(0f, roadY, 28.80f), new Vector3(240f, roadH, 6.80f), asphaltMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(13.70f, roadY, 24.575f), new Vector3(3.40f, roadH, 1.65f), asphaltMat, "outside", ShadowCastingMode.Off);
            const float parkH = 0.08f;
            var parkY = YParkingTop - parkH * 0.5f;
            PbrBox(new Vector3(16.95f, parkY, 21.75f), new Vector3(11.10f, parkH, 4.00f), asphaltMat, "outside", ShadowCastingMode.Off);

            // Road markings & crosswalk
            const float markH = 0.008f;
            var markY = YRoadMarkTop - markH * 0.5f;
            for (var x = -116; x < 118; x += 4)
            {
                if (x >= 3 && x <= 9) continue;
                PbrBox(new Vector3(x, markY, 28.80f), new Vector3(1.80f, markH, 0.13f), markMat, "road_markings", ShadowCastingMode.Off);
            }
            PbrBox(new Vector3(-58.25f, markY, 25.85f), new Vector3(123.50f, markH, 0.11f), markMat, "road_markings", ShadowCastingMode.Off);
            PbrBox(new Vector3(10.25f, markY, 25.85f), new Vector3(3.50f, markH, 0.11f), markMat, "road_markings", ShadowCastingMode.Off);
            PbrBox(new Vector3(67.70f, markY, 25.85f), new Vector3(104.60f, markH, 0.11f), markMat, "road_markings", ShadowCastingMode.Off);
            PbrBox(new Vector3(-58.25f, markY, 31.75f), new Vector3(123.50f, markH, 0.11f), markMat, "road_markings", ShadowCastingMode.Off);
            PbrBox(new Vector3(64.25f, markY, 31.75f), new Vector3(111.50f, markH, 0.11f), markMat, "road_markings", ShadowCastingMode.Off);
            BuildCrosswalk(6f, 28.80f, false, 5.20f);

            // Parking bay stall stripes & wheel stops
            var pmarkY = YParkingMarkTop - 0.004f;
            for (var i = 0; i < 5; i++)
                PbrBox(new Vector3(12.1f + i * 2.45f, pmarkY, 21.75f), new Vector3(0.09f, 0.008f, 3.60f), markMat, "road_markings", ShadowCastingMode.Off);
            for (var i = 0; i < 4; i++)
                PbrBox(new Vector3(13.32f + i * 2.45f, YParkingTop + 0.055f, 20.35f), new Vector3(1.45f, 0.11f, 0.18f), curbMat, "outside");

            // Sidewalks & stone curbs
            const float swH = 0.12f;
            var swY = YSidewalkTop - swH * 0.5f;
            PbrBox(new Vector3(-54f, swY, 24.60f), new Vector3(132f, swH, 1.60f), sidewalkMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(67.7f, swY, 24.60f), new Vector3(104.6f, swH, 1.60f), sidewalkMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(0f, swY, 33.00f), new Vector3(240f, swH, 1.60f), sidewalkMat, "outside", ShadowCastingMode.Off);

            const float curbH = 0.12f;
            var curbY = YCurbTop - curbH * 0.5f;
            PbrBox(new Vector3(-54f, curbY, 25.35f), new Vector3(132f, curbH, 0.22f), curbMat, "outside");
            PbrBox(new Vector3(67.7f, curbY, 25.35f), new Vector3(104.6f, curbH, 0.22f), curbMat, "outside");
            PbrBox(new Vector3(0f, curbY, 32.25f), new Vector3(240f, curbH, 0.22f), curbMat, "outside");

            // Decorative pond
            PbrBox(new Vector3(-8.65f, YMeadowTop + 0.011f, 18.75f), new Vector3(3.70f, 0.022f, 3.50f), pondBedMat, "outside", ShadowCastingMode.Off);
            PbrBox(new Vector3(-8.65f, YMeadowTop + 0.044f, 18.75f), new Vector3(3.70f, 0.024f, 3.50f), pondWaterMat, "outside", ShadowCastingMode.Off);
            var pondCurbH = YSidewalkTop - YMeadowTop;
            var pondCurbY = YMeadowTop + pondCurbH * 0.5f;
            PbrBox(new Vector3(-10.64f, pondCurbY, 18.75f), new Vector3(0.28f, pondCurbH, 4.06f), curbMat, "outside");
            PbrBox(new Vector3(-6.66f, pondCurbY, 18.75f), new Vector3(0.28f, pondCurbH, 4.06f), curbMat, "outside");
            PbrBox(new Vector3(-8.65f, pondCurbY, 16.86f), new Vector3(3.70f, pondCurbH, 0.28f), curbMat, "outside");
            PbrBox(new Vector3(-8.65f, pondCurbY, 20.64f), new Vector3(3.70f, pondCurbH, 0.28f), curbMat, "outside");

            // North brick planter
            _passName = "starter_lot_hardscape";
            PbrBox(new Vector3(0f, -0.06f, -4.65f), new Vector3(5.40f, 0.40f, 0.72f), brickMat, "starter_lot_hardscape");
            PbrBox(new Vector3(0f, 0.165f, -4.65f), new Vector3(5.48f, 0.050f, 0.80f), curbMat, "starter_lot_hardscape");
            PbrBox(new Vector3(0f, 0.201f, -4.65f), new Vector3(5.20f, 0.022f, 0.58f), soilMat, "starter_lot_hardscape");
            Prop("shrub_cluster", new Vector3(-1.75f, 0.210f, -4.65f), 18f, 0.56f);
            Prop("shrub_cluster", new Vector3(0.00f, 0.210f, -4.65f), 132f, 0.60f);
            Prop("shrub_cluster", new Vector3(1.75f, 0.210f, -4.65f), 255f, 0.54f);
            _passName = "outside";
        }

        private static bool IsClearForFoliage(float px, float pz)
        {
            if (px >= -5.2f && px <= 6.2f && pz >= -4.8f && pz <= 10.6f) return false;
            if (px >= -7.0f && px <= 1.0f && pz >= -10.0f && pz <= 18.0f) return false;
            if (px >= 12.0f && px <= 22.0f && pz >= -1.0f && pz <= 18.0f) return false;
            if (px >= -1.0f && px <= 14.0f && pz >= 9.0f && pz <= 18.0f) return false;
            if (px >= 24.0f && px <= 42.0f && pz >= -1.0f && pz <= 11.0f) return false;
            if (px >= 1.0f && px <= 21.0f && pz >= 20.0f && pz <= 34.0f) return false;
            if (px >= 12.0f && px <= 26.0f && pz >= 3.0f && pz <= 7.0f) return false;
            if (px >= 4.0f && px <= 8.0f && pz >= 9.0f && pz <= 22.0f) return false;
            if (px >= -5.8f && px <= 6.0f && pz >= 9.0f && pz <= 14.0f) return false;
            if (px >= -12.0f && px <= -5.8f && pz >= 15.8f && pz <= 21.8f) return false;
            if (px >= -7.2f && px <= 5.5f && pz >= 17.2f && pz <= 20.6f) return false;
            if (px >= 10.4f && px <= 23.5f && pz >= 18.8f && pz <= 24.2f) return false;
            if (pz >= 23.4f && pz <= 34.2f) return false;
            return true;
        }

        private void BuildNeighborhoodArchitectureAndProps()
        {
            _passName = "outside";
            const float yPlaza = YCourtyardTop;
            const float yWalk = YSidewalkTop;
            const float yMeadow = YMeadowTop;

            Prop("car_hatchback", new Vector3(13.30f, YParkingTop, 21.90f), 90f, 1f);
            Prop("car_sedan", new Vector3(15.75f, YParkingTop, 21.90f), -90f, 1f);
            Prop("car_hatchback", new Vector3(20.65f, YParkingTop, 21.90f), 90f, 1f);
            Prop("barrier_post", new Vector3(11.85f, yWalk, 24.10f), 0f, 1f);
            Prop("barrier_post", new Vector3(15.55f, yWalk, 24.10f), 0f, 1f);

            foreach (var lx in new[] { -32f, -18f, -4f, 10f, 26f, 42f })
                Prop("street_lamp", new Vector3(lx, yWalk, 24.95f), 180f, 1f);
            foreach (var lx in new[] { -24f, -10f, 4f, 18f, 34f })
                Prop("street_lamp", new Vector3(lx, yWalk, 32.65f), 0f, 1f);

            Prop("bench_park", new Vector3(-6.05f, yPlaza, 18.90f), 90f, 0.95f);
            Prop("bench_park", new Vector3(-8.65f, yMeadow, 16.05f), 0f, 0.95f);
            Prop("shrub_cluster", new Vector3(-11.20f, yMeadow, 17.50f), 25f, 0.88f);
            Prop("shrub_cluster", new Vector3(-11.30f, yMeadow, 19.60f), 145f, 0.94f);
            Prop("shrub_cluster", new Vector3(-9.90f, yMeadow, 21.35f), 210f, 0.82f);
            Prop("shrub_cluster", new Vector3(-7.40f, yMeadow, 21.35f), 310f, 0.86f);
            Prop("bollard_light", new Vector3(-6.20f, yPlaza, 17.55f), 0f, 1f);
            Prop("bollard_light", new Vector3(-6.20f, yPlaza, 20.25f), 0f, 1f);
            Prop("bollard_light", new Vector3(-11.05f, yMeadow, 16.55f), 0f, 1f);

            Prop("bollard_light", new Vector3(4.55f, yPlaza, 14.20f), 0f, 1f);
            Prop("bollard_light", new Vector3(4.55f, yPlaza, 17.20f), 0f, 1f);
            Prop("bollard_light", new Vector3(4.55f, yPlaza, 20.60f), 0f, 1f);
            Prop("bollard_light", new Vector3(7.45f, yPlaza, 14.20f), 0f, 1f);
            Prop("bollard_light", new Vector3(7.45f, yPlaza, 19.80f), 0f, 1f);
            Prop("bollard_light", new Vector3(11.05f, yPlaza, 20.25f), 0f, 1f);
            Prop("bench_park", new Vector3(-3.10f, yPlaza, 10.80f), 180f, 0.95f);
            Prop("bench_park", new Vector3(3.25f, yPlaza, 10.65f), -90f, 0.95f);
            Prop("bike_rack", new Vector3(8.50f, yPlaza, 22.90f), 0f, 1f);
            Prop("bike_rack", new Vector3(10.80f, yPlaza, 22.90f), 0f, 1f);
            Prop("trash_bin", new Vector3(4.55f, yPlaza, 10.05f), 0f, 1f);
            Prop("trash_bin", new Vector3(7.45f, yPlaza, 23.10f), 0f, 1f);
            Prop("trash_bin", new Vector3(-5.55f, yPlaza, 17.80f), 0f, 1f);
            Prop("planter_concrete", new Vector3(-4.45f, yPlaza, 12.70f), 0f, 0.95f);
            Prop("planter_concrete", new Vector3(4.55f, yPlaza, 12.70f), 0f, 0.95f);
            Prop("planter_concrete", new Vector3(4.45f, yPlaza, 23.25f), 0f, 0.95f);
            Prop("planter_concrete", new Vector3(7.55f, yPlaza, 23.25f), 0f, 0.95f);

            var rng = new SeededRandom(31026);
            var treePool = new[] { "tree_lime", "tree_cypress", "tree_maple_ornamental" };
            var bands = new[]
            {
                (-46f, -9.5f, -24f, 22f, 44),
                (-18f, 46f, -34f, -11.5f, 46),
                (23.5f, 56f, -18f, 22.5f, 38),
                (-44f, 52f, 35.5f, 56f, 48),
            };
            foreach (var band in bands)
            {
                for (var i = 0; i < band.Item5; i++)
                {
                    var px = (float)rng.RandfRange(band.Item1, band.Item2);
                    var pz = (float)rng.RandfRange(band.Item3, band.Item4);
                    if (!IsClearForFoliage(px, pz)) continue;
                    var asset = treePool[rng.RandiRange(0, treePool.Length - 1)];
                    Prop(asset, new Vector3(px, yMeadow, pz), (float)rng.RandfRange(0f, 360f), (float)rng.RandfRange(0.86f, 1.24f));
                    if (rng.Randf() < 0.55)
                    {
                        var sx = px + (float)rng.RandfRange(-2.2f, 2.2f);
                        var sz = pz + (float)rng.RandfRange(-2.2f, 2.2f);
                        if (IsClearForFoliage(sx, sz))
                            Prop("shrub_cluster", new Vector3(sx, yMeadow, sz), (float)rng.RandfRange(0f, 360f), (float)rng.RandfRange(0.75f, 1.15f));
                    }
                }
            }
        }

        private void BuildStarterEntranceSteps()
        {
            _passName = "starter_lot_hardscape";
            for (var x = -3; x < 5; x++)
            {
                Box(x, -0.250f, 9.90f, 0.97f, 0.020f, 0.11f, "687c77");
                for (var i = 0; i < 7; i++)
                    Box(x - 0.43f + i * 0.14f, -0.231f, 9.90f, 0.035f, 0.018f, 0.10f, "a6ad9c");
            }
            for (var xx = 0; xx < 4; xx++)
            {
                Box(-1.2f + xx * 0.81f, -0.180f, 9.17f, 0.79f, 0.160f, 0.30f, "8e9c96");
                Box(-1.2f + xx * 0.81f, -0.220f, 9.45f, 0.79f, 0.080f, 0.26f, "9ca69f");
            }
            _passName = "outside";
        }

        private GameObject BuildStarterOfficeShell()
        {
            _passName = "office_floor";
            var plankH = YFloorTop - YPlinthTop;
            var plankY = YPlinthTop + plankH * 0.5f;
            var startOffsets = new[] { 0.65f, 1.17f, 1.76f };
            var plankHexes = new[] { "ab947c", "b29b83", "a58f77", "b7a189" };
            for (var row = 0; row < 20; row++)
            {
                var z = -2.85f + row * 0.30f;
                var start = -3.595f;
                var i = 0;
                while (start < 3.58f)
                {
                    var len = Mathf.Min(i > 0 ? 1.84f : startOffsets[row % 3], 3.595f - start);
                    Box(start + len * 0.5f, plankY, z, Mathf.Max(0.001f, len - 0.006f), plankH, 0.296f, plankHexes[(row * 7 + i * 3) % 4]);
                    start += len;
                    i++;
                }
            }

            const float wallH = 1.16f;
            const float capH = 0.06f;
            const float capY = wallH + capH * 0.5f;

            _passName = "back";
            Box(0f, 0.34f, -3.07f, 7.42f, 0.68f, 0.22f, "dad0b9");
            Box(-2.895f, 0.92f, -3.07f, 1.63f, 0.48f, 0.22f, "dad0b9");
            Box(3.03f, 0.92f, -3.07f, 1.36f, 0.48f, 0.22f, "dad0b9");
            foreach (var x in new[] { -2.08f, -0.60f, 0.88f, 2.35f })
                Box(x, 0.92f, -3.07f, 0.08f, 0.48f, 0.24f, "486360");
            Box(0.135f, 0.68f, -2.99f, 4.58f, 0.06f, 0.32f, "b39470");
            Box(0f, 0.07f, -2.95f, 7.26f, 0.14f, 0.06f, "899486");
            Box(0f, capY, -3.07f, 7.48f, capH, 0.26f, "5a746d");

            var paneMat = NodeHelpers.CreateStandardMaterial(new Color(0.57f, 0.77f, 0.80f, 0.16f), 0f, 0.72f);
            NodeHelpers.SetStandardTransparency(paneMat, new Color(0.57f, 0.77f, 0.80f, 0.16f));
            paneMat.hideFlags = HideFlags.HideAndDontSave;
            var panes = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panes.name = "BackWindowPane";
            panes.transform.localPosition = new Vector3(0.135f, 0.92f, -3.074f);
            panes.transform.localScale = new Vector3(4.42f, 0.44f, 0.014f);
            var col = panes.GetComponent<Collider>();
            NodeHelpers.SafeDestroy(col);
            var pr = panes.GetComponent<MeshRenderer>();
            pr.sharedMaterial = paneMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;

            _passName = "side";
            Box(-3.66f, wallH * 0.5f, -0.09f, 0.22f, wallH, 6.18f, "b5c2b6");
            Box(-3.53f, 0.07f, -0.09f, 0.06f, 0.14f, 6.16f, "839488");
            Box(-3.66f, capY, -0.09f, 0.26f, capH, 6.22f, "5a746d");

            _passName = "front";
            Box(0.62f, wallH * 0.5f, 9.04f, 8.04f, wallH, 0.20f, "bcc5b6");
            Box(0.62f, 0.07f, 8.93f, 7.98f, 0.14f, 0.06f, "839488");
            Box(0.62f, capY, 9.04f, 8.08f, capH, 0.24f, "8f9f98");
            foreach (var x in new[] { -3.35f, -1.36f, 0.72f, 2.75f, 4.43f })
                Box(x, wallH * 0.5f, 9.04f, 0.10f, wallH, 0.23f, "5a746d");

            _passName = "right";
            Box(4.54f, wallH * 0.5f, 6.07f, 0.20f, wallH, 6.14f, "bcc5b6");
            Box(4.43f, 0.07f, 6.07f, 0.06f, 0.14f, 6.10f, "839488");
            Box(4.54f, capY, 6.07f, 0.24f, capH, 6.18f, "8f9f98");
            foreach (var z in new[] { 3.05f, 5.05f, 7.05f, 9.04f })
                Box(4.54f, wallH * 0.5f, z, 0.23f, wallH, 0.10f, "5a746d");

            _passName = "outside";
            return panes;
        }

        public void Setup(GameObject host)
        {
            name = "Courtyard";
            BuildNeighborhoodTerrainAndRoads();
            BuildNeighborhoodArchitectureAndProps();
            BuildStarterEntranceSteps();
            var panes = BuildStarterOfficeShell();
            Flush();

            if (_roots.TryGetValue("empty_lot_ground", out var elg)) elg.SetActive(false);
            BackScreen = _roots["back"];
            SideScreen = _roots["side"];
            panes.transform.SetParent(BackScreen.transform, false);
            FrontScreen = _roots["front"];
            RightScreen = _roots["right"];

            var practicalGo = new GameObject("PracticalLight");
            practicalGo.transform.SetParent(transform, false);
            practicalGo.transform.localPosition = new Vector3(-1.70f, 2.6f, -1.7f);
            Practical = practicalGo.AddComponent<Light>();
            Practical.type = LightType.Point;
            Practical.color = Hex("#f3e6cf");
            Practical.range = 4.3f;
            Practical.intensity = 0.14f;

            foreach (var pos in new[]
            {
                new Vector3(-9f, 4f, 5f),
                new Vector3(16f, 4f, 6f),
                new Vector3(3f, 4f, 19f),
                new Vector3(16.5f, 4f, 22f),
            })
            {
                var slGo = new GameObject("StreetLight");
                slGo.transform.SetParent(transform, false);
                slGo.transform.localPosition = pos;
                var sl = slGo.AddComponent<Light>();
                sl.type = LightType.Point;
                sl.color = Hex("#ffcf87");
                sl.range = 14f;
                sl.intensity = 0f;
                sl.shadows = LightShadows.None;
                _streetLights.Add(sl);
            }

            _hostIndoorLights.Clear();
            if (host != null)
            {
                foreach (Transform child in host.transform)
                {
                    var l = child.GetComponent<Light>();
                    if (l != null && l.type == LightType.Point && l != Practical && !_streetLights.Contains(l))
                    {
                        l.intensity *= 0.22f;
                        _hostIndoorLights.Add((l, l.intensity));
                    }
                }
            }

            RenderLook.SetAmbient(Hex("#e6eaee") * 0.78f);
            SetTime(720f);
            SetView(false, new Vector3(20.6f, 21.2f, 20.6f), new Vector3(0.45f, 0.20f, 2.75f));
        }

        private void ApplyOpenings()
        {
            if (_roots.TryGetValue("empty_lot_ground", out var elg)) elg.SetActive(EmptyLotMode);
            if (_roots.TryGetValue("outside", out var outGo)) outGo.SetActive(!EmptyLotMode);
            if (_roots.TryGetValue("road_markings", out var rm)) rm.SetActive(!EmptyLotMode);
            if (_roots.TryGetValue("starter_lot_hardscape", out var slh)) slh.SetActive(!EmptyLotMode);
            if (EmptyLotMode)
            {
                if (RightScreen != null) RightScreen.SetActive(false);
                if (FrontScreen != null) FrontScreen.SetActive(false);
                if (SideScreen != null) SideScreen.SetActive(false);
                if (BackScreen != null) BackScreen.SetActive(false);
            }
            if (_roots.TryGetValue("office_floor", out var of)) of.SetActive(!EmptyLotMode);
            foreach (var entry in _hostIndoorLights)
            {
                if (entry.light != null) entry.light.intensity = EmptyLotMode ? 0f : entry.energy;
            }
        }

        public void SyncEmptyLot(bool enabled)
        {
            if (EmptyLotMode == enabled) return;
            EmptyLotMode = enabled;
            ApplyOpenings();
            var prev = _lastT;
            _lastT = -999f;
            SetTime(prev >= 0f ? prev : 720f);
        }

        public void SetView(bool pov, Vector3 cameraPos, Vector3? focusOpt = null)
        {
            if (BackScreen == null) return;
            if (EmptyLotMode)
            {
                if (_roots.TryGetValue("empty_lot_ground", out var elg)) elg.SetActive(true);
                BackScreen.SetActive(false);
                SideScreen.SetActive(false);
                FrontScreen.SetActive(false);
                RightScreen.SetActive(false);
                return;
            }
            if (pov)
            {
                BackScreen.SetActive(true);
                SideScreen.SetActive(true);
                FrontScreen.SetActive(true);
                RightScreen.SetActive(true);
                return;
            }
            var focus = focusOpt ?? new Vector3(0.45f, 0f, 2.95f);
            var h = new Vector3(cameraPos.x - focus.x, 0f, cameraPos.z - focus.z);
            if (h.sqrMagnitude < 0.0001f) h = new Vector3(cameraPos.x - 0.45f, 0f, cameraPos.z - 2.95f);
            if (h.sqrMagnitude < 0.0001f) h = new Vector3(1f, 0f, 1f);
            var viewDir = h.normalized;
            const float cutawayDot = 0.15f;
            BackScreen.SetActive(Vector3.Dot(new Vector3(0f, 0f, -1f), viewDir) <= cutawayDot);
            SideScreen.SetActive(Vector3.Dot(new Vector3(-1f, 0f, 0f), viewDir) <= cutawayDot);
            FrontScreen.SetActive(Vector3.Dot(new Vector3(0f, 0f, 1f), viewDir) <= cutawayDot);
            RightScreen.SetActive(Vector3.Dot(new Vector3(1f, 0f, 0f), viewDir) <= cutawayDot);
        }

        public void SetTime(float minute)
        {
            if (Mathf.Abs(_lastT - minute) < 2f) return;
            _lastT = minute;
            var mod = ((minute % 1440f) + 1440f) % 1440f;
            var hour = mod / 60f;
            var sun = Mathf.Clamp01(Mathf.Sin(Mathf.PI * (hour - 8f) / 12f));
            var night = hour >= 12f
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 21f, hour))
                : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 8.5f, hour));
            var dusk = Mathf.Clamp01((1f - sun) * 0.65f + night * 0.75f);

            var bg = Color.Lerp(Color.Lerp(Hex("#b4a697"), Hex("#c9d3da"), sun), Hex("#28394e"), night);
            if (Camera.main != null) Camera.main.backgroundColor = bg;
            var amb = Color.Lerp(Color.Lerp(Hex("#dadde2"), Hex("#e6eaee"), sun), Hex("#8fa2c6"), night) * _styleAmbientTint;
            RenderLook.SetAmbient(amb * Mathf.Lerp(0.83f + 0.05f * sun, 0.50f, night) * _styleAmbientEnergy);
            AreaLamp.SetDusk(Mathf.Max(night, 0.6f * (1f - sun)));

            if (Practical != null)
            {
                Practical.color = _stylePracticalTint;
                Practical.intensity = (0.10f + 0.24f * (1f - sun) + 0.12f * night) * _stylePracticalEnergy;
            }
            var globeMult = (0.3f + 1.1f * (1f - sun) + 0.4f * night) * _styleGlobeEnergy;
            foreach (var m in _globes)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", m.color * globeMult);
            }
            var lampCol = Color.Lerp(Hex("#ffe6b0"), Hex("#ffca76"), night);
            var lampMult = Mathf.Lerp(0.12f, 2.65f, dusk) * _styleGlobeEnergy;
            foreach (var m in _lampGlows)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", lampCol * lampMult);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", lampCol * lampMult);
            }
            var winAMult = Mathf.Lerp(0f, 1.05f, dusk) * _styleGlobeEnergy;
            foreach (var m in _winWarmA)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Hex("#ffd592") * winAMult);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Hex("#ffd592") * winAMult);
            }
            var winBCol = Color.Lerp(Hex("#c8dff0"), Hex("#ffe2b0"), night * 0.5f);
            var winBMult = Mathf.Lerp(0f, 0.52f, dusk) * _styleGlobeEnergy;
            foreach (var m in _winWarmB)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", winBCol * winBMult);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", winBCol * winBMult);
            }
            foreach (var sl in _streetLights)
            {
                sl.color = Color.Lerp(Hex("#ffcf87"), _stylePracticalTint, 0.35f);
                sl.intensity = EmptyLotMode ? 0f : Mathf.Lerp(0f, 0.58f, dusk) * _stylePracticalEnergy;
            }
        }

        public void ApplyLightingStyle(Dictionary<string, object> lightOpt)
        {
            if (lightOpt == null) return;
            var nextTint = Hex(lightOpt.GetString("ambient_tint", "#ffffff"));
            var nextEnergy = (float)lightOpt.GetDouble("ambient_energy", 1.0);
            var nextPTint = Hex(lightOpt.GetString("practical_tint", "#ffe3b3"));
            var nextPEnergy = (float)lightOpt.GetDouble("practical_energy", 1.0);
            var nextGEnergy = (float)lightOpt.GetDouble("globe_energy", 1.0);
            if (_styleAmbientTint == nextTint && Mathf.Approximately(_styleAmbientEnergy, nextEnergy)
                && _stylePracticalTint == nextPTint && Mathf.Approximately(_stylePracticalEnergy, nextPEnergy)
                && Mathf.Approximately(_styleGlobeEnergy, nextGEnergy)) return;

            _styleAmbientTint = nextTint;
            _styleAmbientEnergy = nextEnergy;
            _stylePracticalTint = nextPTint;
            _stylePracticalEnergy = nextPEnergy;
            _styleGlobeEnergy = nextGEnergy;
            var prev = _lastT;
            _lastT = -999f;
            SetTime(prev >= 0f ? prev : 720f);
        }

        public void ApplyStyle(Dictionary<string, object> floorOpt, Dictionary<string, object> wallOpt, Dictionary<string, object> lightOpt)
        {
            var fColors = floorOpt.GetList("courtyard_colors");
            var fRough = (float)floorOpt.GetDouble("courtyard_roughness", 0.88);
            var origOrder = new[] { "ab947c", "b29b83", "a58f77", "b7a189" };
            var smooth = Mathf.Clamp01(1f - fRough);
            foreach (var entry in _floorEntries)
            {
                var idx = Array.IndexOf(origOrder, entry.hex);
                if (idx >= 0 && idx < fColors.Count)
                    entry.mat.color = Hex(fColors[idx]?.ToString() ?? entry.hex);
                if (entry.mat.HasProperty("_Glossiness")) entry.mat.SetFloat("_Glossiness", smooth);
                if (entry.mat.HasProperty("_Smoothness")) entry.mat.SetFloat("_Smoothness", smooth);
            }

            var preserveWall = wallOpt.GetBool("preserve_original", false);
            var backTarget = Hex(wallOpt.GetString("back_color", "#dad0b9"));
            var sideTarget = Hex(wallOpt.GetString("side_color", "#b5c2b6"));
            var backRefLum = Luminance(Hex("#dad0b9"));
            var sideRefLum = Luminance(Hex("#b5c2b6"));
            foreach (var entry in _wallEntries)
            {
                if (preserveWall)
                {
                    entry.mat.color = entry.baseColor;
                }
                else if (entry.section == "back")
                {
                    var ratio = Mathf.Clamp(Luminance(entry.baseColor) / backRefLum, 0.82f, 1.15f);
                    entry.mat.color = new Color(Mathf.Clamp01(backTarget.r * ratio), Mathf.Clamp01(backTarget.g * ratio), Mathf.Clamp01(backTarget.b * ratio), 1f);
                }
                else
                {
                    var ratio = Mathf.Clamp(Luminance(entry.baseColor) / sideRefLum, 0.86f, 1.12f);
                    entry.mat.color = new Color(Mathf.Clamp01(sideTarget.r * ratio), Mathf.Clamp01(sideTarget.g * ratio), Mathf.Clamp01(sideTarget.b * ratio), 1f);
                }
            }
            ApplyLightingStyle(lightOpt);
        }
    }
}
