using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;
using SysVector3 = System.Numerics.Vector3;
using CoreV2Int = SaaSGame.Core.Vector2Int;
using CoreRect2i = SaaSGame.Core.Rect2i;

namespace SaaSGame.Office
{
    /// <summary>
    /// Builds and updates the playable 3D office scene: procedural floors, rooms,
    /// freeform walls, doors, windows, equipment mounts, modular racks, heatmap,
    /// placement previews, picking, and placement juice VFX.
    /// </summary>
    public class StudioScene : MonoBehaviour
    {
        [NonSerialized] public Shift Sim;
        [NonSerialized] public OfficeCourtyard Courtyard;
        [NonSerialized] public OfficeCrew Crew;

        [NonSerialized] public GameObject Shell;
        [NonSerialized] public GameObject Placed;
        [NonSerialized] public GameObject Overlay;
        [NonSerialized] public GameObject GridLines;
        [NonSerialized] public GameObject OfficeGrid;
        [NonSerialized] public GameObject FloorTiledRoot;
        [NonSerialized] public GameObject FloorSeamNode;
        [NonSerialized] public GameObject FloorTilesRoot;
        [NonSerialized] public GameObject HeatmapNode;
        [NonSerialized] public GameObject Marker;
        [NonSerialized] public GameObject Chair;
        [NonSerialized] public GameObject Leaf;

        [NonSerialized] public Dictionary<string, GameObject> Objects = new Dictionary<string, GameObject>();
        [NonSerialized] public List<(string id, GameObject node, Vector3 basePos)> Vents = new List<(string, GameObject, Vector3)>();
        [NonSerialized] public List<(string id, GameObject node)> Lamps = new List<(string, GameObject)>();
        [NonSerialized] public List<(string id, GameObject node, string tag, Vector3 basePos)> OwnedIndicators = new List<(string, GameObject, string, Vector3)>();
        [NonSerialized] public List<(GameObject leaf, Vector3 doorAt)> RoomLeaves = new List<(GameObject, Vector3)>();
        [NonSerialized] public Dictionary<string, (GameObject node, string kind, int tier, string deskId)> DisplayNodes =
            new Dictionary<string, (GameObject, string, int, string)>();
        [NonSerialized] public Dictionary<string, GameObject> RackLenses = new Dictionary<string, GameObject>();
        [NonSerialized] public Dictionary<string, Dictionary<string, object>> LiveRacks = new Dictionary<string, Dictionary<string, object>>();
        [NonSerialized] public Dictionary<string, string> LiveDisplays = new Dictionary<string, string>();
        [NonSerialized] public Dictionary<string, GameObject> ModularRackMounts = new Dictionary<string, GameObject>();

        [NonSerialized] public StudioHardware Hardware = new StudioHardware();
        [NonSerialized] public Dictionary<string, object> Previous = new Dictionary<string, object>();
        [NonSerialized] public string StructureKey = "";
        [NonSerialized] public readonly WallView Walls = new WallView();
        [NonSerialized] private Transform _wallRoot;
        [NonSerialized] private readonly Dictionary<string, (WallView.Piece wall, Vector3 lowered)> _hangers = new Dictionary<string, (WallView.Piece, Vector3)>();
        [NonSerialized] private Dictionary<string, object> _drawn = new Dictionary<string, object>();
        [NonSerialized] private bool _openLot;
        [NonSerialized] private readonly HashSet<CoreV2Int> _roomCells = new HashSet<CoreV2Int>();
        [NonSerialized] public string FixtureSignature = "";
        [NonSerialized] private readonly Dictionary<string, string> _rackUnitSigs = new Dictionary<string, string>();
        [NonSerialized] public string GridScope = "";
        [NonSerialized] public string FloorTilesSig = "";
        [NonSerialized] public string GhostKey = "";
        [NonSerialized] public bool HeatmapEnabled;
        [NonSerialized] public Vector3 DoorAt = Vector3.zero;

        [NonSerialized] public Dictionary<string, object> ActiveFloorOpt = new Dictionary<string, object>();
        [NonSerialized] public Dictionary<string, object> ActiveWallOpt = new Dictionary<string, object>();

        [NonSerialized] private readonly Dictionary<string, Material> _sharedMaterials = new Dictionary<string, Material>();
        [NonSerialized] private readonly List<(GameObject node, int col, int row)> _baseTiles = new List<(GameObject, int, int)>();
        [NonSerialized] private readonly Dictionary<string, RackAlertState> _rackAlerts = new Dictionary<string, RackAlertState>();
        [NonSerialized] private readonly Dictionary<string, string> _previousItemJson = new Dictionary<string, string>();
        [NonSerialized] private readonly Dictionary<string, int> _deskSeatTierMeta = new Dictionary<string, int>();
        [NonSerialized] private readonly Dictionary<string, bool> _pcExtDisplayMeta = new Dictionary<string, bool>();
        [NonSerialized] private readonly Dictionary<GameObject, string> _screenModes = new Dictionary<GameObject, string>();
        [NonSerialized] private readonly Dictionary<string, (string mode, int segments)> _rackStates = new Dictionary<string, (string, int)>();
        [NonSerialized] private readonly HashSet<string> _preciseMeshPickItems = new HashSet<string>();
        [NonSerialized] private readonly HashSet<Renderer> _excludePickRenderers = new HashSet<Renderer>();
        [NonSerialized] private readonly HashSet<Renderer> _shellFloorRenderers = new HashSet<Renderer>();
        [NonSerialized] private readonly Dictionary<Renderer, string> _shellStyleRoles = new Dictionary<Renderer, string>();
        [NonSerialized] private readonly Dictionary<Renderer, string> _shellEdgeByRenderer = new Dictionary<Renderer, string>();
        [NonSerialized] private readonly Dictionary<Renderer, string> _shellRoomByRenderer = new Dictionary<Renderer, string>();
        [NonSerialized] private readonly Dictionary<Mesh, Vector3[]> _pickFacesCache = new Dictionary<Mesh, Vector3[]>();

        [NonSerialized] private float _nextHardwareSampleTime;
        [NonSerialized] private float _nextHeatmapSampleTime;
        [NonSerialized] private string _currentOwnedDrawId;
        [NonSerialized] private Menu080 _menuHost;
        [NonSerialized] private MaterialPropertyBlock _mpb;

        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        private sealed class RackAlertState
        {
            public GameObject Root;
            public GameObject Beacon;
            public List<GameObject> Puffs;
            public bool Active;
            public bool Fault;
        }

        private sealed class WallPillarSpec
        {
            public float T;
            public float CapT;
            public Color Body;
            public Color Cap;
            public float Rough;
            public float CapRough;
            public string Role;
            public string CapRole;
            public bool Mullion;
        }

        private sealed class VertexPillarMeta
        {
            public int HCount;
            public int VCount;
            public readonly HashSet<string> Types = new HashSet<string>();
            public readonly List<WallView.Piece> Walls = new List<WallView.Piece>();
            public WallPillarSpec Best;
        }

        private MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();

        private static Color Hex(string html)
        {
            if (string.IsNullOrEmpty(html)) return Color.white;
            var s = html.StartsWith("#", StringComparison.Ordinal) ? html : "#" + html;
            return ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.white;
        }

        private static Color Darken(Color c, float amount)
        {
            var f = Mathf.Clamp01(1f - amount);
            return new Color(c.r * f, c.g * f, c.b * f, c.a);
        }

        private static float CellSize() => (float)StudioLayout.C.GetDouble("cell", 0.6);
        private static Vector3 ToUnity(SysVector3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Vector3 GroundUnity(float x, float z) => ToUnity(StudioLayout.Ground(new System.Numerics.Vector2(x, z)));
        private static Vector3 GroundUnity(CoreV2Int c) => GroundUnity(c.X, c.Y);

        private Material GetOpaqueMaterial(Color color, float metallic = 0f, float smoothness = 0.2f, Texture2D tex = null, bool emission = false)
        {
            var c32 = (Color32)color;
            var texId = tex != null ? tex.name : "";
            var key = $"op:{c32.r:X2}{c32.g:X2}{c32.b:X2}{c32.a:X2}:{metallic:F2}:{smoothness:F2}:{texId}:{(emission ? 1 : 0)}";
            if (_sharedMaterials.TryGetValue(key, out var cached) && cached != null) return cached;

            var mat = NodeHelpers.CreateStandardMaterial(color, metallic, smoothness);
            mat.hideFlags = HideFlags.HideAndDontSave;
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor(EmissionColorPropId, color);
            }
            _sharedMaterials[key] = mat;
            return mat;
        }

        private Material GetTransparentMaterial(Color color, float metallic = 0f, float smoothness = 0.3f, bool emission = false, Color? emissionColor = null)
        {
            var c32 = (Color32)color;
            var ec32 = emissionColor.HasValue ? (Color32)emissionColor.Value : default;
            var key = $"tr:{c32.r:X2}{c32.g:X2}{c32.b:X2}{c32.a:X2}:{metallic:F2}:{smoothness:F2}:{(emission ? 1 : 0)}:{ec32.r:X2}{ec32.g:X2}{ec32.b:X2}";
            if (_sharedMaterials.TryGetValue(key, out var cached) && cached != null) return cached;

            var mat = NodeHelpers.CreateStandardMaterial(color, metallic, smoothness);
            NodeHelpers.SetStandardTransparency(mat, color);
            mat.hideFlags = HideFlags.HideAndDontSave;
            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor(EmissionColorPropId, emissionColor ?? color);
            }
            _sharedMaterials[key] = mat;
            return mat;
        }

        private void OnDestroy()
        {
            foreach (var mat in _sharedMaterials.Values)
            {
                if (mat != null) NodeHelpers.SafeDestroy(mat);
            }
            _sharedMaterials.Clear();
        }

        private void ClearChildren(GameObject parent)
        {
            if (parent == null) return;
            NodeHelpers.ClearChildren(parent.transform);
            _excludePickRenderers.RemoveWhere(r => r == null);
        }

        private GameObject House(string name) => NodeHelpers.CreateNode3D(name, transform);

        private void MarkExcludePick(GameObject go)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                _excludePickRenderers.Add(r);
        }

        private void MarkShellMetadata(GameObject go, string styleRole = "", string edgeKey = "", string roomId = "", bool isFloor = false)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!string.IsNullOrEmpty(styleRole)) _shellStyleRoles[r] = styleRole;
                if (!string.IsNullOrEmpty(edgeKey)) _shellEdgeByRenderer[r] = edgeKey;
                if (!string.IsNullOrEmpty(roomId)) _shellRoomByRenderer[r] = roomId;
                if (isFloor) _shellFloorRenderers.Add(r);
            }
        }

        private void ClearShellMetadata()
        {
            _shellStyleRoles.Clear();
            _shellEdgeByRenderer.Clear();
            _shellRoomByRenderer.Clear();
            _shellFloorRenderers.Clear();
        }

        public GameObject Box(Vector3 pos, Vector3 size, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Box";
            go.transform.SetParent(parent ?? transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var col = go.GetComponent<Collider>();
            if (col != null) NodeHelpers.SafeDestroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = GetOpaqueMaterial(color, 0f, 0.25f);
            return go;
        }

        public GameObject Ball(Vector3 pos, Vector3 scale, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ball";
            go.transform.SetParent(parent ?? transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) NodeHelpers.SafeDestroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = GetOpaqueMaterial(color, 0f, 0.25f);
            return go;
        }

        public bool AddAsset(string assetName, Vector3 pos, float heightMeters, float yawRad, Transform parent)
        {
            if (string.IsNullOrEmpty(assetName)) return false;
            if (Main.PlaceAsset(assetName, pos, heightMeters, yawRad, parent)) return true;
            var fallback = Box(pos + Vector3.up * (heightMeters * 0.5f), new Vector3(0.45f, Mathf.Max(0.05f, heightMeters), 0.45f), StudioHardware.Slate, parent);
            fallback.name = assetName;
            fallback.transform.localRotation = Quaternion.AngleAxis(yawRad * Mathf.Rad2Deg, Vector3.up);
            return true;
        }

        public void RegisterOwnedClimateStatus(GameObject node)
        {
            if (node == null) return;
            var id = !string.IsNullOrEmpty(_currentOwnedDrawId) ? _currentOwnedDrawId : "office_cooler";
            var mr = node.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = GetOpaqueMaterial(Hex("#79c6c1"), 0f, 0.4f, null, true);
            OwnedIndicators.Add((id, node, "OwnedClimateStatus", node.transform.localPosition));
        }

        public void RegisterOwnedAirflow(GameObject node)
        {
            if (node == null) return;
            var id = !string.IsNullOrEmpty(_currentOwnedDrawId) ? _currentOwnedDrawId : "office_cooler";
            OwnedIndicators.Add((id, node, "OwnedAirflow", node.transform.localPosition));
        }

        public void RegisterOwnedHostStatus(GameObject node)
        {
            if (node == null) return;
            if (!string.IsNullOrEmpty(_currentOwnedDrawId))
            {
                node.transform.localPosition = new Vector3(0f, 0.847f, 0.267f);
                InstallPanel(_currentOwnedDrawId, node);
            }
            else
            {
                OwnedIndicators.Add(("annex_rack", node, "OwnedHostStatus", node.transform.localPosition));
            }
        }

        public void Setup(Shift sim, OfficeCourtyard courtyard = null, OfficeCrew crew = null)
        {
            Sim = sim;
            Courtyard = courtyard;
            Crew = crew;
            _menuHost = GetComponentInParent<Menu080>();
            AddFloor();
            Shell = House("Shell");
            Placed = House("Placed");
            Overlay = House("Overlay");
            GridLines = House("GridLines");
            OfficeGrid = House("OfficeGrid");
            OfficeGrid.SetActive(false);

            var bound = StudioLayout.Bounds();
            var zEnd = GroundUnity(bound.End.X, bound.End.Y).z;
            var xEnd = GroundUnity(bound.End.X, bound.End.Y).x;
            var start = GroundUnity(0f, 0f);
            for (var i = 0; i <= bound.Size.X; i++)
            {
                var at = GroundUnity(i, 0f).x;
                var glx = Box(new Vector3(at, 0.040f, (zEnd + start.z) * 0.5f), new Vector3(0.016f, 0.004f, zEnd - start.z), Hex("#528491"), GridLines.transform);
                glx.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(glx);
            }
            for (var j = 0; j <= bound.Size.Y; j++)
            {
                var at = GroundUnity(0f, j).z;
                var glz = Box(new Vector3((xEnd + start.x) * 0.5f, 0.040f, at), new Vector3(xEnd - start.x, 0.004f, 0.016f), Hex("#528491"), GridLines.transform);
                glz.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(glz);
            }
            GridLines.SetActive(false);
        }

        private static (float rough, float metal) FloorMaterialParams(string fid)
        {
            switch (fid)
            {
                case "wood": return (0.58f, 0f);
                case "tech_tile":
                case "concrete": return (0.56f, 0.08f);
                case "acoustic_carpet":
                case "carpet": return (0.95f, 0f);
                case "stone_path":
                case "stone": return (0.86f, 0f);
                case "marble": return (0.28f, 0.04f);
                default: return (0.84f, 0f);
            }
        }

        private void AddFloor()
        {
            FloorTiledRoot = House("FloorTiledRoot");
            _baseTiles.Clear();
            var colors = new[] { Hex("#DDC5A3"), Hex("#DDC5A3"), Hex("#DDC5A3") };
            var b = StudioLayout.Bounds();
            for (var j = 0; j < b.Size.Y; j++)
            {
                for (var i = 0; i < b.Size.X; i++)
                {
                    var at = GroundUnity(i + 0.5f, j + 0.5f);
                    at.y = -0.030f;
                    var tile = Box(at, new Vector3(0.6f, 0.060f, 0.6f), colors[(i * 7 + j * 3 + i * j) % 3], FloorTiledRoot.transform);
                    tile.GetComponent<MeshFilter>().sharedMesh = FloorSheets.TileMesh(i, j);
                    MarkExcludePick(tile);
                    _baseTiles.Add((tile, i, j));
                }
            }
            FloorSeamNode = Box(new Vector3(0.15f, -0.040f, 3.00f), new Vector3(6.90f, 0.040f, 0.06f), Hex("#5e6d70"), transform);
            FloorSeamNode.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(FloorSeamNode);
        }

        public void SyncPlayerFloors(Dictionary<string, object> d)
        {
            var rawFloors = d.GetDict("floors");
            var sig = string.Join(";", rawFloors.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}:{kv.Value}"));
            if (sig == FloorTilesSig) return;
            FloorTilesSig = sig;
            if (FloorTilesRoot == null) FloorTilesRoot = House("FloorTilesRoot");
            ClearChildren(FloorTilesRoot);
            if (rawFloors.Count == 0) return;

            var cs = CellSize();
            foreach (var kv in rawFloors.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var fid = kv.Value?.ToString() ?? "";
                var sp = FloorTiles.Spec(fid);
                if (sp == null || sp.Count == 0) continue;
                var c = FloorTiles.ParseKey(kv.Key);
                if (c.X == -9999) continue;
                var mp = FloorMaterialParams(fid);
                var pt = GroundUnity(c.X + 0.5f, c.Y + 0.5f);
                pt.y = 0.004f;
                var color = Hex(sp.GetString("color", "#9E9B92"));
                var tile = Box(pt, new Vector3(cs, 0.008f, cs), color, FloorTilesRoot.transform);
                tile.name = $"FloorTile_{fid}_{c.X}_{c.Y}";
                tile.GetComponent<MeshFilter>().sharedMesh = FloorSheets.TileMesh(c.X, c.Y);
                var r = tile.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterial = GetOpaqueMaterial(color, mp.metal, Mathf.Clamp01(1f - mp.rough), FloorSheets.Texture(fid));
                MarkExcludePick(tile);
            }
        }

        private Color RoomWallColor() => ActiveWallOpt.Count == 0 ? Hex("#E9ECEE") : Hex(ActiveWallOpt.GetString("room_wall", "#E9ECEE"));

        private Color OfficeRoomWallColor()
        {
            return Hex(ActiveWallOpt.GetString("side_color", "#F1F1EF"));
        }

        public void ApplyStyle(Dictionary<string, object> floorOpt, Dictionary<string, object> wallOpt)
        {
            ActiveFloorOpt = floorOpt ?? new Dictionary<string, object>();
            ActiveWallOpt = wallOpt ?? new Dictionary<string, object>();
            var tColors = ActiveFloorOpt.GetList("tile_colors");
            if (tColors.Count == 0) tColors = new List<object> { "#DDC5A3" };
            var rough = (float)ActiveFloorOpt.GetDouble("tile_roughness", 0.88);
            var smooth = Mathf.Clamp01(1f - rough);
            var tex = FloorSheets.Texture(ActiveFloorOpt.GetString("id", "wood"));
            foreach (var entry in _baseTiles)
            {
                if (entry.node == null) continue;
                var r = entry.node.GetComponent<MeshRenderer>();
                if (r == null) continue;
                var cIdx = (entry.col * 7 + entry.row * 3 + entry.col * entry.row) % tColors.Count;
                var col = Hex(tColors[cIdx]?.ToString() ?? "#DDC5A3");
                r.sharedMaterial = GetOpaqueMaterial(col, 0f, smooth, tex);
            }
            if (Shell != null)
            {
                var rw = RoomWallColor();
                var ow = OfficeRoomWallColor();
                foreach (var r in Shell.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!_shellStyleRoles.TryGetValue(r, out var role)) continue;
                    if (role == "room_wall")
                    {
                        r.sharedMaterial = GetOpaqueMaterial(rw, 0f, 0.14f);
                    }
                    else if (role == "office_room_wall")
                    {
                        r.sharedMaterial = GetOpaqueMaterial(ow, 0f, 0.14f);
                    }
                }
            }
        }

        public void SyncGrid(Dictionary<string, object> d)
        {
            var sig = $"{d.GetInt("scope", 0)}:{d.GetBool("annex_floor", false)}:{d.GetBool("open_floor", false)}";
            if (sig == GridScope) return;
            GridScope = sig;
            ClearChildren(OfficeGrid);

            var bounds = StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("office"));
            var annexR = StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("annex"));
            var bAll = StudioLayout.Bounds();
            var minX = Math.Min(Math.Min(bounds.Position.X, annexR.Position.X), bAll.Position.X);
            var minY = Math.Min(Math.Min(bounds.Position.Y, annexR.Position.Y), bAll.Position.Y);
            var maxX = Math.Max(Math.Max(bounds.End.X, annexR.End.X), bAll.End.X);
            var maxY = Math.Max(Math.Max(bounds.End.Y, annexR.End.Y), bAll.End.Y);
            var cs = CellSize();
            var lineColor = Hex("#627d89");

            for (var y = minY; y < maxY; y++)
            {
                for (var x = minX; x < maxX; x++)
                {
                    var c = new CoreV2Int(x, y);
                    if (!StudioLayout.WorkFloor(d, c)) continue;
                    foreach (var edge in new[] { CoreV2Int.Left, CoreV2Int.Up, CoreV2Int.Right, CoreV2Int.Down })
                    {
                        if ((edge == CoreV2Int.Right || edge == CoreV2Int.Down) && StudioLayout.WorkFloor(d, c + edge))
                            continue;
                        var ax = (float)x + (edge == CoreV2Int.Right ? 1f : 0f);
                        var ay = (float)y + (edge == CoreV2Int.Down ? 1f : 0f);
                        var horiz = edge.Y != 0;
                        var pt = GroundUnity(ax + (horiz ? 0.5f : 0f), ay + (horiz ? 0f : 0.5f)) + Vector3.up * 0.042f;
                        var size = horiz ? new Vector3(cs, 0.003f, 0.014f) : new Vector3(0.014f, 0.003f, cs);
                        var seg = Box(pt, size, lineColor, OfficeGrid.transform);
                        seg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        MarkExcludePick(seg);
                    }
                }
            }
        }

        private static Vector3 WallBoxSize(bool horiz, float segLen, float h, float thick)
            => horiz ? new Vector3(segLen, h, thick) : new Vector3(thick, h, segLen);

        private WallPillarSpec GetWallPillarSpec(string wtype, string kind)
        {
            if (wtype == "office_glass")
            {
                return new WallPillarSpec
                {
                    T = 0.060f, CapT = 0.085f, Body = Hex("#2B2F35"), Cap = Hex("#2B2F35"),
                    Rough = 0.45f, CapRough = 0.45f, Role = "", CapRole = "office_room_cap", Mullion = true
                };
            }
            if (wtype == "office_half_glass")
            {
                return new WallPillarSpec
                {
                    T = 0.085f, CapT = 0.105f, Body = Hex("#34383F"), Cap = Hex("#34383F"),
                    Rough = 0.52f, CapRough = 0.52f, Role = "", CapRole = "office_room_cap", Mullion = true
                };
            }
            if (wtype == "office_std")
            {
                return new WallPillarSpec
                {
                    T = 0.085f, CapT = 0.105f, Body = Hex("#F1F1EF"), Cap = Hex("#E3E6E8"),
                    Rough = 0.88f, CapRough = 0.62f, Role = "office_room_wall", CapRole = "office_room_cap", Mullion = false
                };
            }
            if (kind == "office")
            {
                return new WallPillarSpec
                {
                    T = 0.085f, CapT = 0.105f, Body = OfficeRoomWallColor(), Cap = Hex("#E3E6E8"),
                    Rough = 0.86f, CapRough = 0.62f, Role = "office_room_wall", CapRole = "office_room_cap", Mullion = false
                };
            }
            return new WallPillarSpec
            {
                T = 0.105f, CapT = 0.125f, Body = RoomWallColor(), Cap = Hex("#5B8DC4"),
                Rough = 0.86f, CapRough = 0.58f, Role = "room_wall", CapRole = "room_wall_cap", Mullion = false
            };
        }

        private Transform WallRoot => _wallRoot != null ? _wallRoot : Shell.transform;

        private GameObject WallNode(string name, Action draw)
        {
            var node = NodeHelpers.CreateNode3D(name, Shell.transform);
            _wallRoot = node.transform;
            draw();
            _wallRoot = null;
            return node;
        }

        /// <summary>A wall in both heights. Glass stays standing between two indoor spaces: one can see through it.</summary>
        private WallView.Piece StandingWall(Vector3 a, Vector3 b, WallPillarSpec ps, bool glass, string edgeKey, string roomId, Action tall, bool window = false)
        {
            var alongX = Mathf.Abs(a.x - b.x) >= Mathf.Abs(a.z - b.z);
            var (negative, positive, negativeFloor, positiveFloor) = WallSides(a, b, alongX);
            if (glass && negativeFloor && positiveFloor) negative = positive = false;
            var tallNode = WallNode("WallStanding", tall);
            var lowNode = WallNode("WallLowered", () =>
            {
                var len = alongX ? Mathf.Abs(a.x - b.x) : Mathf.Abs(a.z - b.z);
                var at = (a + b) * 0.5f;
                const float h = WallView.LowHeight;
                var body = Box(at + Vector3.up * (h * 0.5f), WallBoxSize(alongX, len, h, ps.T), ps.Body, WallRoot);
                body.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(ps.Body, 0f, Mathf.Clamp01(1f - ps.Rough));
                MarkShellMetadata(body, ps.Role, edgeKey, roomId);
                var capC = window ? Hex("#9CC7DC") : ps.Cap;
                var cap = Box(at + Vector3.up * h, WallBoxSize(alongX, len, 0.03f, ps.CapT), capC, WallRoot);
                cap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(capC, 0f, Mathf.Clamp01(1f - ps.CapRough));
                MarkShellMetadata(cap, window ? "" : ps.CapRole, edgeKey, roomId);
            });
            return Walls.Add(tallNode, lowNode, alongX, negative, positive);
        }

        /// <summary>A door in both heights: lowered, only its threshold and two short posts stay.</summary>
        private WallView.Piece StandingDoor(Vector3 at, bool alongX, float width, string edgeKey, string roomId, Action tall)
        {
            var half = (alongX ? Vector3.right : Vector3.forward) * (width * 0.5f);
            var (negative, positive, _, _) = WallSides(at - half, at + half, alongX);
            var tallNode = WallNode("DoorStanding", tall);
            var lowNode = WallNode("DoorLowered", () =>
            {
                var dark = Hex("#34383F");
                foreach (var side in new[] { -1f, 1f })
                {
                    var post = Box(at + half * side * 1.12f + Vector3.up * 0.11f, new Vector3(0.07f, 0.22f, 0.07f), dark, WallRoot);
                    MarkShellMetadata(post, "", edgeKey, roomId);
                }
                var sill = Box(at + Vector3.up * 0.014f, WallBoxSize(alongX, width, 0.022f, 0.14f), Hex("#C6CBD1"), WallRoot);
                sill.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                MarkShellMetadata(sill, "", edgeKey, roomId);
            });
            return Walls.Add(tallNode, lowNode, alongX, negative, positive);
        }

        private void StandingPost(Vector3 at, WallPillarSpec ps, string roomId, List<WallView.Piece> walls)
        {
            Walls.AddPost(
                WallNode("PostStanding", () => DrawWallPillar(at, WallView.Height, ps, roomId)),
                WallNode("PostLowered", () => DrawWallPillar(at, WallView.LowHeight, ps, roomId)),
                walls);
        }

        /// <summary>What lies on the two sides of a wall: a closed room, and floor at all (not the outdoors).</summary>
        private (bool roomNegative, bool roomPositive, bool floorNegative, bool floorPositive) WallSides(Vector3 a, Vector3 b, bool alongX)
        {
            var cs = CellSize();
            var origin = GroundUnity(0f, 0f);
            var line = Mathf.RoundToInt(((alongX ? a.z : a.x) - (alongX ? origin.z : origin.x)) / cs);
            var lo = ((alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z)) - (alongX ? origin.x : origin.z)) / cs;
            var hi = ((alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z)) - (alongX ? origin.x : origin.z)) / cs;
            bool roomNegative = false, roomPositive = false, floorNegative = false, floorPositive = false;
            for (var i = Mathf.FloorToInt(lo + 0.01f); i < hi - 0.01f; i++)
            {
                var negative = alongX ? new CoreV2Int(i, line - 1) : new CoreV2Int(line - 1, i);
                var positive = alongX ? new CoreV2Int(i, line) : new CoreV2Int(line, i);
                roomNegative |= _roomCells.Contains(negative);
                roomPositive |= _roomCells.Contains(positive);
                floorNegative |= _roomCells.Contains(negative) || (!_openLot && StudioLayout.WorkFloor(_drawn, negative));
                floorPositive |= _roomCells.Contains(positive) || (!_openLot && StudioLayout.WorkFloor(_drawn, positive));
            }
            return (roomNegative, roomPositive, floorNegative, floorPositive);
        }

        /// <summary>A hanging AC or lamp comes down onto the curb while the wall that carries it is lowered, so it stays visible and clickable.</summary>
        private void AddHanger(Dictionary<string, object> d, string id, Dictionary<string, object> e)
        {
            var side = EquipmentRules.WallSide(d, e);
            if (side == Int2.Zero) return;
            var cell = new Int2(StudioLayout.Footprint(e).Position.X, StudioLayout.Footprint(e).Position.Y);
            var alongX = side.Y != 0;
            var toWall = new Vector3(side.X, 0f, side.Y);
            var half = (alongX ? Vector3.right : Vector3.forward) * (CellSize() * 0.5f);
            var edge = Center(e) + toWall * (CellSize() * 0.5f);
            var (negative, positive, negativeFloor, positiveFloor) = WallSides(edge - half, edge + half, alongX);
            var wall = d.GetDict("walls").GetDict(FreeformWalls.EdgeBetween(cell, cell + side));
            if (wall.Count > 0 && FreeformWalls.WallTypeFor(wall) == "office_glass" && negativeFloor && positiveFloor) negative = positive = false;
            if (!_openLot && !StudioLayout.WorkFloor(d, cell + side))
            {
                negative = side.X > 0 || side.Y > 0;
                positive = !negative;
            }
            var ac = StudioLayout.WallAc(e);
            var down = WallView.LowHeight + 0.015f - (ac ? WallView.AcY : e.GetString("kind", "") == "painting" ? WallView.PaintingY : WallView.LampY - 0.12f);
            _hangers[id] = (Walls.Add(null, null, alongX, negative, positive), toWall * (ac ? 0.142f : 0.03f) + Vector3.up * down);
        }

        private void PlaceHangers()
        {
            foreach (var kv in _hangers)
                if (Objects.TryGetValue(kv.Key, out var item) && item != null)
                    item.transform.localPosition = kv.Value.wall.Lowered ? kv.Value.lowered : Vector3.zero;
        }

        /// <summary>The garage shell stands a little outside the floor grid: how far its wall is from the edge of the last cell.</summary>
        private static float OuterWallGap(Dictionary<string, object> d, Int2 cell, Int2 side)
        {
            if (d.GetBool("empty_lot", false) || StudioLayout.WorkFloor(d, cell + side)) return 0f;
            if (side.X < 0 && cell.Y < 0) return 0.30f;
            return side.Y < 0 && cell.Y < -1 ? 0.61f : 0f;
        }

        private void CollectRoomCells(Dictionary<string, object> d)
        {
            _drawn = d;
            _openLot = d.GetBool("empty_lot", false);
            _roomCells.Clear();
            _roomCells.UnionWith(RoomCells(d));
        }

        /// <summary>Every floor cell that lies inside a closed room.</summary>
        public static HashSet<CoreV2Int> RoomCells(Dictionary<string, object> d)
        {
            var cells = new HashSet<CoreV2Int>();
            foreach (var rm in StudioLayout.AllRooms(d))
            {
                var r = StudioLayout.Rect(rm.GetList("rect"));
                for (var x = r.Position.X; x < r.End.X; x++)
                    for (var y = r.Position.Y; y < r.End.Y; y++)
                        cells.Add(new CoreV2Int(x, y));
            }
            foreach (var rm in FreeformWalls.DetectRooms(d, typeof(StudioLayout)))
                foreach (var c in ExtractRoomCells(rm)) cells.Add(c);
            return cells;
        }

        /// <summary>Turns the cutaway towards the camera.</summary>
        public void SetWallView(bool pov, Vector3 toCamera)
        {
            Walls.Look(pov, toCamera);
            PlaceHangers();
        }

        private void DrawWallPillar(Vector3 pt, float wallH, WallPillarSpec ps, string roomId = "")
        {
            var t = ps.T + 0.002f;
            var capT = ps.CapT + 0.002f;
            var body = Box(pt + Vector3.up * (wallH * 0.5f), new Vector3(t, wallH, t), ps.Body, WallRoot);
            body.name = "WallPillar";
            body.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(ps.Body, 0f, Mathf.Clamp01(1f - ps.Rough));
            MarkShellMetadata(body, ps.Role, "", roomId);

            var cap = Box(pt + Vector3.up * (wallH - 0.014f), new Vector3(capT, 0.056f, capT), ps.Cap, WallRoot);
            cap.name = "WallPillarCap";
            cap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(ps.Cap, 0f, Mathf.Clamp01(1f - ps.CapRough));
            MarkShellMetadata(cap, ps.CapRole, "", roomId);
        }

        private void AddBaseboard(Transform parent, Vector3 pos, bool horiz, float segLen, float wallT, string kind, string wtype)
        {
            if (segLen < 0.04f || wtype == "office_glass") return;
            var bc = Hex("#C6CBD1");
            if (wtype == "office_half_glass") bc = Hex("#34383F");
            else if (wtype == "office_std" || kind == "office") bc = Hex("#DADDE0");
            var bb = Box(pos + Vector3.down * 0.005f, WallBoxSize(horiz, segLen, 0.085f, wallT + 0.012f), bc, parent);
            bb.name = "Baseboard";
            var mr = bb.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.sharedMaterial = GetOpaqueMaterial(bc, 0f, 0.28f);
            MarkExcludePick(bb);
        }

        private static float WindowWidth(float segLen) => Mathf.Max(0.16f, segLen - 0.10f);

        private void DrawWindowWallSeg(Vector3 a, Vector3 b, float wallH, Color c, string kind = "server", string wallType = "", string edgeKey = "", string roomId = "",
            bool joinA = false, bool joinB = false)
        {
            var dx = Mathf.Abs(a.x - b.x);
            var dz = Mathf.Abs(a.z - b.z);
            var horiz = dx >= dz;
            var segLen = Mathf.Max(dx, dz);
            if (segLen < 0.025f) return;

            var center = (a + b) * 0.5f;
            var t = 0.105f;
            var capT = 0.125f;
            var bodyC = c;
            var capC = Hex("#5B8DC4");
            var bodyRough = 0.86f;
            var capRough = 0.58f;
            var bodyRole = "room_wall";
            var capRole = "room_wall_cap";
            if (wallType == "office_std")
            {
                t = 0.085f; capT = 0.105f; bodyC = Hex("#F1F1EF"); capC = Hex("#E3E6E8");
                bodyRough = 0.88f; capRough = 0.62f; bodyRole = "office_room_wall"; capRole = "office_room_cap";
            }
            else if (wallType == "office_half_glass")
            {
                t = 0.085f; capT = 0.105f; bodyC = Hex("#EDEFF0"); capC = Hex("#34383F");
                bodyRough = 0.80f; capRough = 0.52f; bodyRole = "office_room_wall"; capRole = "office_room_cap";
            }
            else if (wallType == "office_glass")
            {
                t = 0.060f; capT = 0.085f; bodyC = Hex("#2B2F35"); capC = Hex("#2B2F35");
                bodyRough = 0.45f; capRough = 0.45f; bodyRole = ""; capRole = "office_room_cap";
            }
            else if (kind == "office")
            {
                t = 0.085f; capT = 0.105f; bodyC = c; capC = Hex("#E3E6E8");
                bodyRough = 0.86f; capRough = 0.62f; bodyRole = "office_room_wall"; capRole = "office_room_cap";
            }

            var winNode = NodeHelpers.CreateNode3D("WindowWallSeg", WallRoot);
            winNode.transform.localPosition = center;
            winNode.transform.localRotation = Quaternion.AngleAxis(horiz ? 0f : 90f, Vector3.up);

            // Neighbouring windows share one opening: the glass runs on past the joint, with only a thin bar there.
            var wide = joinA || joinB;
            var aIsLeft = Vector3.Dot(winNode.transform.localRotation * Vector3.right, a - center) < 0f;
            var joinLeft = aIsLeft ? joinA : joinB;
            var joinRight = aIsLeft ? joinB : joinA;
            var winBot = wide ? WallView.WideWindowBottom : WallView.WindowBottom;
            var winTop = wide ? WallView.WideWindowTop : WallView.WindowTop;
            var winH = winTop - winBot;
            var winMidY = (winBot + winTop) * 0.5f;
            var winW = WindowWidth(segLen);
            var pierW = (segLen - winW) * 0.5f;
            var left = joinLeft ? -segLen * 0.5f : -winW * 0.5f;
            var right = joinRight ? segLen * 0.5f : winW * 0.5f;
            var winMidX = (left + right) * 0.5f;
            winW = right - left;

            var bodyMat = GetOpaqueMaterial(bodyC, 0f, Mathf.Clamp01(1f - bodyRough));
            var capMat = GetOpaqueMaterial(capC, 0f, Mathf.Clamp01(1f - capRough));

            // 1. Lower sill wall
            var sillWall = Box(new Vector3(0f, winBot * 0.5f, 0f), new Vector3(segLen, winBot, t), bodyC, winNode.transform);
            sillWall.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            MarkShellMetadata(sillWall, bodyRole, edgeKey, roomId);
            AddBaseboard(winNode.transform, new Vector3(0f, 0.0475f, 0f), true, segLen, t, kind, wallType);

            // 2. Upper header wall + cap strip
            var headerH = Mathf.Max(0.04f, wallH - 0.03f - winTop);
            var headerWall = Box(new Vector3(0f, winTop + headerH * 0.5f, 0f), new Vector3(segLen, headerH, t), bodyC, winNode.transform);
            headerWall.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            MarkShellMetadata(headerWall, bodyRole, edgeKey, roomId);

            var capStrip = Box(new Vector3(0f, wallH - 0.015f, 0f), new Vector3(segLen, 0.055f, capT), capC, winNode.transform);
            capStrip.GetComponent<MeshRenderer>().sharedMaterial = capMat;
            MarkShellMetadata(capStrip, capRole, edgeKey, roomId);

            // 3. Left & Right solid piers
            if (pierW > 0.01f)
            {
                foreach (var sx in new[] { -1f, 1f })
                {
                    if (sx < 0f ? joinLeft : joinRight) continue;
                    var pier = Box(new Vector3(sx * (segLen * 0.5f - pierW * 0.5f), winMidY, 0f), new Vector3(pierW, winH, t), bodyC, winNode.transform);
                    pier.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
                    MarkShellMetadata(pier, bodyRole, edgeKey, roomId);
                }
            }

            // 4. Thin window frame + transparent glass pane
            var frameD = t + 0.012f;
            const float ft = 0.026f;
            var frameC = Hex("#34383F");
            var fBot = Box(new Vector3(winMidX, winBot + ft * 0.5f, 0f), new Vector3(winW, ft, frameD), frameC, winNode.transform);
            var fTop = Box(new Vector3(winMidX, winTop - ft * 0.5f, 0f), new Vector3(winW, ft, frameD), frameC, winNode.transform);
            var innerH = Mathf.Max(0.04f, winH - ft * 2f);
            // At a joint each half draws half of the bar between the panes.
            var leftBar = joinLeft ? ft * 0.4f : ft;
            var rightBar = joinRight ? ft * 0.4f : ft;
            var fLeft = Box(new Vector3(left + leftBar * 0.5f, winMidY, 0f), new Vector3(leftBar, innerH, frameD), frameC, winNode.transform);
            var fRight = Box(new Vector3(right - rightBar * 0.5f, winMidY, 0f), new Vector3(rightBar, innerH, frameD), frameC, winNode.transform);
            foreach (var fp in new[] { fBot, fTop, fLeft, fRight }) MarkShellMetadata(fp, "", edgeKey, roomId);

            var innerW = Mathf.Max(0.04f, winW - leftBar - rightBar);
            var paneColor = new Color(0.80f, 0.90f, 0.95f, 0.16f);
            var pane = Box(new Vector3(winMidX + (leftBar - rightBar) * 0.5f, winMidY, 0f), new Vector3(innerW, innerH, 0.018f), paneColor, winNode.transform);
            pane.name = "WindowGlassPane";
            var paneR = pane.GetComponent<MeshRenderer>();
            paneR.sharedMaterial = GetTransparentMaterial(paneColor, 0f, 0.92f);
            paneR.shadowCastingMode = ShadowCastingMode.Off;
            MarkShellMetadata(pane, "", edgeKey, roomId);
        }

        /// <summary>True when the window on this edge runs on into the window past the given corner point: same line, same wall, no other wall meeting there.</summary>
        private static bool WindowJoins(Dictionary<string, object> walls, Dictionary<string, object> wall, CoreV2Int at, CoreV2Int other)
        {
            var step = at - other;
            var next = FreeformWalls.EdgeFromPoints(at, at + step);
            if (!walls.TryGetValue(next, out var raw) || raw is not Dictionary<string, object> w) return false;
            if (!w.GetBool("window", false) || w.GetBool("door", false) || FreeformWalls.WallTypeFor(w) != FreeformWalls.WallTypeFor(wall)
                || w.GetString("kind", "") != wall.GetString("kind", "") || w.ContainsKey("type") != wall.ContainsKey("type")) return false;
            var side = new CoreV2Int(step.Y, step.X);
            return !walls.ContainsKey(FreeformWalls.EdgeFromPoints(at, at + side)) && !walls.ContainsKey(FreeformWalls.EdgeFromPoints(at, at - side));
        }

        private void WallSeg(Vector3 a, Vector3 b, float h, Color c, string kind = "server", string wallType = "", string edgeKey = "", string roomId = "")
        {
            if (Vector3.Distance(a, b) < 0.025f) return;
            var dx = Mathf.Abs(a.x - b.x);
            var dz = Mathf.Abs(a.z - b.z);
            var horiz = dx >= dz;
            var segLen = Mathf.Max(dx, dz);
            var center = (a + b) * 0.5f;

            if (wallType == "office_glass")
            {
                var glassColor = new Color(0.78f, 0.88f, 0.93f, 0.17f);
                var glassPanel = Box(center + Vector3.up * (h * 0.5f), WallBoxSize(horiz, segLen, h - 0.06f, 0.036f), glassColor, WallRoot);
                glassPanel.name = "office_room_glass";
                var gr = glassPanel.GetComponent<MeshRenderer>();
                gr.sharedMaterial = GetTransparentMaterial(glassColor, 0f, 0.88f);
                gr.shadowCastingMode = ShadowCastingMode.Off;
                MarkShellMetadata(glassPanel, "office_room_glass", edgeKey, roomId);

                var gcap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, 0.085f), Hex("#2B2F35"), WallRoot);
                gcap.name = "office_room_cap";
                gcap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#2B2F35"), 0f, 0.55f);
                MarkShellMetadata(gcap, "office_room_cap", edgeKey, roomId);
                return;
            }

            if (wallType == "office_half_glass")
            {
                var lowerH = h * 0.50f;
                var lower = Box(center + Vector3.up * (lowerH * 0.5f), WallBoxSize(horiz, segLen, lowerH, 0.085f), Hex("#EDEFF0"), WallRoot);
                lower.name = "office_room_wall";
                lower.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#EDEFF0"), 0f, 0.20f);
                MarkShellMetadata(lower, "office_room_wall", edgeKey, roomId);

                var upperH = Mathf.Max(0.06f, h - lowerH - 0.05f);
                var upperColor = new Color(0.80f, 0.89f, 0.93f, 0.18f);
                var upper = Box(center + Vector3.up * (lowerH + upperH * 0.5f), WallBoxSize(horiz, segLen, upperH, 0.036f), upperColor, WallRoot);
                upper.name = "office_room_glass";
                var ur = upper.GetComponent<MeshRenderer>();
                ur.sharedMaterial = GetTransparentMaterial(upperColor, 0f, 0.86f);
                ur.shadowCastingMode = ShadowCastingMode.Off;
                MarkShellMetadata(upper, "office_room_glass", edgeKey, roomId);

                var hcap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, 0.105f), Hex("#34383F"), WallRoot);
                hcap.name = "office_room_cap";
                hcap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#34383F"), 0f, 0.48f);
                MarkShellMetadata(hcap, "office_room_cap", edgeKey, roomId);

                AddBaseboard(WallRoot, center + Vector3.up * 0.0475f, horiz, segLen, 0.085f, kind, wallType);
                return;
            }

            if (wallType == "office_std")
            {
                var stdPanel = Box(center + Vector3.up * (h * 0.5f), WallBoxSize(horiz, segLen, h, 0.085f), Hex("#F1F1EF"), WallRoot);
                stdPanel.name = "office_room_wall";
                stdPanel.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#F1F1EF"), 0f, 0.12f);
                MarkShellMetadata(stdPanel, "office_room_wall", edgeKey, roomId);

                var scap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, 0.105f), Hex("#E3E6E8"), WallRoot);
                scap.name = "office_room_cap";
                scap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#E3E6E8"), 0f, 0.38f);
                MarkShellMetadata(scap, "office_room_cap", edgeKey, roomId);

                AddBaseboard(WallRoot, center + Vector3.up * 0.0475f, horiz, segLen, 0.085f, kind, wallType);
                return;
            }

            if (kind == "office")
            {
                var baseH = Mathf.Min(h, 0.88f);
                var basePanel = Box(center + Vector3.up * (baseH * 0.5f), WallBoxSize(horiz, segLen, baseH, 0.085f), c, WallRoot);
                basePanel.name = "office_room_wall";
                basePanel.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(c, 0f, 0.14f);
                MarkShellMetadata(basePanel, "office_room_wall", edgeKey, roomId);

                if (h > baseH + 0.12f)
                {
                    var glassH = h - baseH - 0.06f;
                    var gCol = new Color(0.82f, 0.90f, 0.93f, 0.18f);
                    var glass = Box(center + Vector3.up * (baseH + glassH * 0.5f), WallBoxSize(horiz, segLen, glassH, 0.036f), gCol, WallRoot);
                    var gr = glass.GetComponent<MeshRenderer>();
                    gr.sharedMaterial = GetTransparentMaterial(gCol, 0f, 0.86f);
                    gr.shadowCastingMode = ShadowCastingMode.Off;
                    MarkShellMetadata(glass, "", edgeKey, roomId);
                }

                var cap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, 0.105f), Hex("#E3E6E8"), WallRoot);
                cap.name = "office_room_cap";
                cap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#E3E6E8"), 0f, 0.38f);
                MarkShellMetadata(cap, "office_room_cap", edgeKey, roomId);

                AddBaseboard(WallRoot, center + Vector3.up * 0.0475f, horiz, segLen, 0.085f, kind, wallType);
                return;
            }

            var panel = Box(center + Vector3.up * (h * 0.5f), WallBoxSize(horiz, segLen, h, 0.105f), c, WallRoot);
            panel.name = "room_wall";
            panel.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(c, 0f, 0.14f);
            MarkShellMetadata(panel, "room_wall", edgeKey, roomId);

            var rcap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, 0.125f), Hex("#5B8DC4"), WallRoot);
            rcap.name = "room_wall_cap";
            rcap.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(Hex("#5B8DC4"), 0f, 0.42f);
            MarkShellMetadata(rcap, "room_wall_cap", edgeKey, roomId);

            AddBaseboard(WallRoot, center + Vector3.up * 0.0475f, horiz, segLen, 0.105f, kind, wallType);
        }

        private static (Vector3 pos, float yaw) DoorTransform(Vector3 door, float gap, string side)
        {
            switch (side)
            {
                case "south": return (door + new Vector3(gap * 0.5f, 0f, gap), Mathf.PI);
                case "west": return (door + new Vector3(0f, 0f, gap * 0.5f), Mathf.PI * 0.5f);
                case "east": return (door + new Vector3(gap, 0f, gap * 0.5f), -Mathf.PI * 0.5f);
                default: return (door + new Vector3(gap * 0.5f, 0f, 0f), 0f);
            }
        }

        private GameObject DrawDoorAssembly(Vector3 pos, float yaw, float segW, float wallH, float doorH, float leafH,
            float wallT, float capT, Color bodyC, Color capC, string bodyRole, string capRole,
            string kind, string dtId, Dictionary<string, object> dspec = null, string edgeKey = "", string roomId = "")
        {
            const float doorW = 0.74f;
            const float jambW = 0.042f;
            var jambD = wallT + 0.030f;
            const float lintelH = 0.060f;
            var lintelTop = doorH + lintelH;
            var hasDt = !string.IsNullOrEmpty(dtId) && dspec != null && dspec.Count > 0;
            var lintelC = Hex("#34383F");
            var jambC = Hex("#34383F");
            var slabC = hasDt ? Hex(dspec.GetString("color", "#8B6B4A")) : (kind == "office" ? Hex("#D2B184") : Hex("#8E98A3"));
            var isGlassDoor = dtId == "glass";
            if (isGlassDoor) slabC.a = 0.58f;

            var doorFrame = NodeHelpers.CreateNode3D("DoorFrame", WallRoot);
            doorFrame.transform.localPosition = pos;
            doorFrame.transform.localRotation = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up);

            var lintel = Box(new Vector3(0f, doorH + lintelH * 0.5f, 0f), new Vector3(doorW, lintelH, jambD + 0.010f), lintelC, doorFrame.transform);
            var jambL = Box(new Vector3(-doorW * 0.5f + jambW * 0.5f, doorH * 0.5f, 0f), new Vector3(jambW, doorH, jambD), jambC, doorFrame.transform);
            var jambR = Box(new Vector3(doorW * 0.5f - jambW * 0.5f, doorH * 0.5f, 0f), new Vector3(jambW, doorH, jambD), jambC, doorFrame.transform);
            foreach (var fp in new[] { lintel, jambL, jambR }) MarkShellMetadata(fp, "", edgeKey, roomId);

            var sill = Box(new Vector3(0f, 0.012f, 0f), new Vector3(doorW - jambW * 2f, 0.020f, jambD + 0.025f), Hex("#C6CBD1"), doorFrame.transform);
            sill.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkShellMetadata(sill, "", edgeKey, roomId);

            var headerH = Mathf.Max(0.04f, wallH - 0.03f - lintelTop);
            var headerWall = Box(new Vector3(0f, lintelTop + headerH * 0.5f, 0f), new Vector3(segW, headerH, wallT), bodyC, doorFrame.transform);
            if (bodyC.a < 0.99f)
            {
                var hmr = headerWall.GetComponent<MeshRenderer>();
                hmr.sharedMaterial = GetTransparentMaterial(bodyC, 0f, 0.85f);
                hmr.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                headerWall.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(bodyC, 0f, 0.14f);
            }
            MarkShellMetadata(headerWall, bodyRole, edgeKey, roomId);

            var capStrip = Box(new Vector3(0f, wallH - 0.015f, 0f), new Vector3(segW, 0.055f, capT), capC, doorFrame.transform);
            capStrip.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(capC, 0f, kind == "office" ? 0.38f : 0.42f);
            MarkShellMetadata(capStrip, capRole, edgeKey, roomId);

            var curLeaf = NodeHelpers.CreateNode3D("DoorLeaf", doorFrame.transform);
            curLeaf.transform.localPosition = new Vector3(-doorW * 0.5f + jambW, 0f, 0f);
            curLeaf.transform.localRotation = Quaternion.identity;

            var leafW = doorW - jambW * 2f - 0.006f;
            var leafCy = doorH - leafH * 0.5f;
            var leafMesh = Box(new Vector3(leafW * 0.5f + 0.003f, leafCy, 0f), new Vector3(leafW, leafH, 0.042f), slabC, curLeaf.transform);
            if (isGlassDoor)
            {
                var lmr = leafMesh.GetComponent<MeshRenderer>();
                lmr.sharedMaterial = GetTransparentMaterial(slabC, 0f, 0.88f);
                lmr.shadowCastingMode = ShadowCastingMode.Off;
            }
            MarkShellMetadata(leafMesh, "", edgeKey, roomId);

            if (!isGlassDoor)
            {
                var panelC = Darken(slabC, 0.12f);
                var panelM = Box(new Vector3(leafW * 0.5f + 0.003f, leafCy + 0.06f, 0f), new Vector3(leafW - 0.14f, leafH * 0.58f, 0.048f), panelC, curLeaf.transform);
                panelM.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(panelM);
            }
            var plateM = Box(new Vector3(leafW - 0.065f, leafCy, 0f), new Vector3(0.026f, 0.072f, 0.052f), Hex("#C8D0D8"), curLeaf.transform);
            plateM.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(plateM);

            var leverM = Box(new Vector3(leafW - 0.095f, leafCy + 0.010f, 0f), new Vector3(0.092f, 0.016f, 0.076f), Hex("#B9BFC6"), curLeaf.transform);
            leverM.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(leverM);

            return curLeaf;
        }

        private void DrawSingleRoom(Dictionary<string, object> rm)
        {
            var room = StudioLayout.Rect(rm.GetList("rect"));
            if (!room.HasArea()) return;
            var rid = rm.GetString("id", "");
            var kind = rm.GetString("kind", "server");
            var side = StudioLayout.RoomDoorSide(rm);
            var dc = StudioLayout.RoomDoor(rm);
            var door = GroundUnity(dc.X, dc.Y);
            var color = kind == "office" ? OfficeRoomWallColor() : RoomWallColor();
            const float wallH = WallView.Height;
            var cs = CellSize();

            var floorCenter = GroundUnity(room.Position.X + room.Size.X * 0.5f, room.Position.Y + room.Size.Y * 0.5f);
            var floorColor = kind == "server" ? Hex("#DCE1E6") : Hex("#DDC5A3");
            var slab = Box(floorCenter + Vector3.up * 0.010f, new Vector3(room.Size.X * cs - 0.14f, 0.020f, room.Size.Y * cs - 0.14f), floorColor, Shell.transform);
            slab.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            slab.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(floorColor, 0f, 0.12f);
            MarkShellMetadata(slab, kind == "office" ? "office_room_floor" : "room_floor", "", rid, true);

            var roomPs = GetWallPillarSpec("", kind);
            var runs = new List<(Vector3 a, Vector3 b, WallView.Piece piece)>();
            foreach (var run in StudioNavigation.WallRuns(room, dc, side))
            {
                if (run.Count < 2) continue;
                var a = ToUnity((SysVector3)run[0]);
                var b = ToUnity((SysVector3)run[1]);
                if (Vector3.Distance(a, b) < 0.025f) continue;
                runs.Add((a, b, StandingWall(a, b, roomPs, false, "", rid, () => WallSeg(a, b, wallH, color, kind, "", "", rid))));
            }

            foreach (var corner in new[]
            {
                new CoreV2Int(room.Position.X, room.Position.Y),
                new CoreV2Int(room.End.X, room.Position.Y),
                new CoreV2Int(room.Position.X, room.End.Y),
                new CoreV2Int(room.End.X, room.End.Y),
            })
            {
                var at = GroundUnity(corner);
                StandingPost(at, roomPs, rid, runs.Where(r => Vector3.Distance(r.a, at) < 0.05f || Vector3.Distance(r.b, at) < 0.05f).Select(r => r.piece).ToList());
            }

            var wallT = kind == "office" ? 0.085f : 0.105f;
            var capT = kind == "office" ? 0.105f : 0.125f;
            var capC = kind == "office" ? Hex("#E3E6E8") : Hex("#5B8DC4");
            var bodyRole = kind == "office" ? "office_room_wall" : "room_wall";
            var capRole = kind == "office" ? "office_room_cap" : "room_wall_cap";
            var (curDoorAt, yaw) = DoorTransform(door, cs, side);
            GameObject curLeaf = null;
            StandingDoor(curDoorAt, side == "north" || side == "south", cs, "", rid, () =>
                curLeaf = DrawDoorAssembly(curDoorAt, yaw, cs, wallH, WallView.DoorHeight, WallView.LeafHeight, wallT, capT, color, capC, bodyRole, capRole, kind, "", null, "", rid));
            RoomLeaves.Add((curLeaf, curDoorAt));
            if (Leaf == null) { Leaf = curLeaf; DoorAt = curDoorAt; }
        }

        private static List<CoreV2Int> ExtractRoomCells(Dictionary<string, object> frm)
        {
            var result = new List<CoreV2Int>();
            if (!frm.TryGetValue("cells", out var rawCells) || rawCells == null) return result;
            if (rawCells is IEnumerable<Int2> int2Enum)
            {
                foreach (var c in int2Enum) result.Add(c);
                return result;
            }
            if (rawCells is IEnumerable<CoreV2Int> typed)
            {
                result.AddRange(typed);
                return result;
            }
            if (rawCells is IEnumerable<object> list)
            {
                foreach (var rc in list)
                {
                    if (rc is Int2 iv) result.Add(iv);
                    else if (rc is CoreV2Int cv) result.Add(cv);
                    else if (rc is List<object> pair && pair.Count == 2)
                        result.Add(new CoreV2Int(Convert.ToInt32(pair[0]), Convert.ToInt32(pair[1])));
                }
            }
            return result;
        }

        private void DrawFreeformWalls(Dictionary<string, object> d)
        {
            var walls = d.GetDict("walls");
            if (walls.Count == 0) return;
            var cs = CellSize();
            const float wallH = WallView.Height;

            var edgeToRoomId = new Dictionary<string, string>();
            foreach (var frm in FreeformWalls.DetectRooms(d, typeof(StudioLayout)))
            {
                var rid = frm.GetString("id", "");
                var fkind = frm.GetString("kind", "server");
                var floorColor = fkind == "server" ? Hex("#DCE1E6") : Hex("#DDC5A3");
                var role = fkind == "office" ? "office_room_floor" : "room_floor";
                var cells = ExtractRoomCells(frm);
                var cellSet = new HashSet<CoreV2Int>(cells);
                foreach (var c in cells)
                {
                    foreach (var dir in new[] { CoreV2Int.Left, CoreV2Int.Right, CoreV2Int.Up, CoreV2Int.Down })
                    {
                        var n = c + dir;
                        if (cellSet.Contains(n)) continue;
                        var ek = FreeformWalls.EdgeBetween(c, n);
                        if (!string.IsNullOrEmpty(ek) && !edgeToRoomId.ContainsKey(ek))
                            edgeToRoomId[ek] = rid;
                    }
                    if (FloorTiles.FloorAt(d, c) != "") continue;
                    var fc = GroundUnity(c.X + 0.5f, c.Y + 0.5f);
                    var slab = Box(fc + Vector3.up * 0.010f, new Vector3(cs, 0.020f, cs), floorColor, Shell.transform);
                    slab.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    slab.GetComponent<MeshFilter>().sharedMesh = FloorSheets.TileMesh(c.X, c.Y);
                    slab.GetComponent<MeshRenderer>().sharedMaterial = GetOpaqueMaterial(floorColor, 0f, 0.4f, FloorSheets.Texture(fkind == "server" ? "tech_tile" : "wood"));
                    MarkShellMetadata(slab, role, "", rid, true);
                }
            }

            var doorVerts = new HashSet<CoreV2Int>();
            var vertMeta = new Dictionary<CoreV2Int, VertexPillarMeta>();
            foreach (var kv in walls.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (kv.Value is not Dictionary<string, object> w) continue;
                var edgeKey = kv.Key;
                var pts = FreeformWalls.EdgeEndpoints(edgeKey);
                if (pts.Count != 2) continue;
                var a = GroundUnity(pts[0]);
                var b = GroundUnity(pts[1]);
                var wtype = FreeformWalls.WallTypeFor(w);
                var spec = FreeformWalls.WallSpec(wtype);
                var kind = w.GetString("kind", spec.GetString("kind", "server"));
                var color = kind == "office" ? OfficeRoomWallColor() : RoomWallColor();
                var effWtype = w.ContainsKey("type") ? wtype : "";
                edgeToRoomId.TryGetValue(edgeKey, out var roomId);

                if (!w.GetBool("door", false))
                {
                    var isH = pts[0].Y == pts[1].Y;
                    var ps = GetWallPillarSpec(effWtype, kind);
                    var hasWindow = w.GetBool("window", false);
                    var piece = StandingWall(a, b, ps, effWtype == "office_glass", edgeKey, roomId, () =>
                    {
                        if (hasWindow) DrawWindowWallSeg(a, b, wallH, color, kind, effWtype, edgeKey, roomId,
                            WindowJoins(walls, w, pts[0], pts[1]), WindowJoins(walls, w, pts[1], pts[0]));
                        else WallSeg(a, b, wallH, color, kind, effWtype, edgeKey, roomId);
                    }, hasWindow);
                    var typeKey = !string.IsNullOrEmpty(effWtype) ? effWtype : kind;
                    foreach (var vp in pts)
                    {
                        if (!vertMeta.TryGetValue(vp, out var vm))
                        {
                            vm = new VertexPillarMeta { Best = ps };
                            vertMeta[vp] = vm;
                        }
                        if (isH) vm.HCount++;
                        else vm.VCount++;
                        vm.Types.Add(typeKey);
                        vm.Walls.Add(piece);
                        if (ps.T > vm.Best.T) vm.Best = ps;
                    }
                    continue;
                }

                doorVerts.Add(pts[0]);
                doorVerts.Add(pts[1]);
                var mid = (a + b) * 0.5f;
                var horiz = pts[0].Y == pts[1].Y;
                var psDoor = GetWallPillarSpec(effWtype, kind);
                var dtRaw = w.GetString("door_type", "");
                var hasDt = w.ContainsKey("door_type") && FreeformWalls.DoorTypes.Contains(dtRaw);
                var dtId = hasDt ? FreeformWalls.DoorTypeFor(w) : "";
                var dspec = hasDt ? FreeformWalls.DoorSpec(dtId) : null;
                var bodyC = !string.IsNullOrEmpty(effWtype) ? psDoor.Body : color;
                if (effWtype == "office_glass") bodyC = new Color(0.78f, 0.88f, 0.93f, 0.17f);
                else if (effWtype == "office_half_glass") bodyC = Hex("#EDEFF0");

                GameObject curLeaf = null;
                StandingDoor(mid, horiz, cs, edgeKey, roomId, () =>
                    curLeaf = DrawDoorAssembly(mid, horiz ? 0f : Mathf.PI * 0.5f, cs, wallH, WallView.DoorHeight, WallView.LeafHeight,
                        psDoor.T, psDoor.CapT, bodyC, psDoor.Cap, psDoor.Role, psDoor.CapRole, kind, dtId, dspec, edgeKey, roomId));
                RoomLeaves.Add((curLeaf, mid));
                if (Leaf == null) { Leaf = curLeaf; DoorAt = mid; }
            }

            foreach (var kv in vertMeta)
            {
                if (doorVerts.Contains(kv.Key)) continue;
                var vm = kv.Value;
                var straightSame = ((vm.HCount == 2 && vm.VCount == 0) || (vm.VCount == 2 && vm.HCount == 0)) && vm.Types.Count == 1;
                if (straightSame && !vm.Best.Mullion) continue;
                StandingPost(GroundUnity(kv.Key), vm.Best, "", vm.Walls);
            }
        }

        private void WallsAll(Dictionary<string, object> d)
        {
            Leaf = null;
            RoomLeaves.Clear();
            ClearShellMetadata();
            Walls.Clear();
            _hangers.Clear();
            CollectRoomCells(d);
            foreach (var rm in StudioLayout.AllRooms(d)) DrawSingleRoom(rm);
            DrawFreeformWalls(d);
            foreach (var kv in d.GetDict("items"))
                if (kv.Value is Dictionary<string, object> e && StudioLayout.WallHung(e)) AddHanger(d, kv.Key, e);
            Walls.Apply();
        }

        public Vector3 Center(Dictionary<string, object> e)
        {
            var f = StudioLayout.Footprint(e);
            return GroundUnity(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f);
        }

        /// <summary>Puts a wall lamp or a wall AC against the wall that carries it, facing the room.</summary>
        private static void WallHungPose(Dictionary<string, object> d, Dictionary<string, object> e, ref Vector3 at, ref float angle)
        {
            var ac = StudioLayout.WallAc(e);
            var side = EquipmentRules.WallSide(d, e);
            at.y = ac ? WallView.AcY : e.GetString("kind", "") == "painting" ? WallView.PaintingY : WallView.LampY;
            if (side == Int2.Zero) return;
            var cell = new Int2(StudioLayout.Footprint(e).Position.X, StudioLayout.Footprint(e).Position.Y);
            var toWall = new Vector3(side.X, 0f, side.Y);
            at += toWall * (CellSize() * 0.5f - (ac ? 0.142f : 0.044f) + OuterWallGap(d, cell, side));
            angle = Mathf.Atan2(-toWall.x, -toWall.z);
        }

        private GameObject Equipment(string kind, int tier, Vector3 target, float angle, Transform parent, string ownerItemId = "", string mode = "project")
        {
            var go = Hardware.InstantiateModel(kind, tier, parent, mode);
            go.transform.localPosition = target;
            go.transform.localRotation = Quaternion.AngleAxis((angle + Mathf.PI) * Mathf.Rad2Deg, Vector3.up);
            if (!string.IsNullOrEmpty(ownerItemId))
                _preciseMeshPickItems.Add(ownerItemId);
            return go;
        }

        private void DrawFixtureGlb(string kind, Vector3 target, float angle, Transform parent, string ownerItemId = "")
        {
            var asset = StudioLayout.C.GetDict("assets").GetDict(kind);
            var meshName = asset.GetString("mesh", kind);
            var heightM = (float)asset.GetDouble("height", 1.5);
            if (!AddAsset(meshName, target, heightM, angle + Mathf.PI, parent))
                Debug.LogError($"Missing or invalid {kind}.glb");
            if (!string.IsNullOrEmpty(ownerItemId))
                _preciseMeshPickItems.Add(ownerItemId);
        }

        private void DrawCloud(string kind, int level, Vector3 target, float angle, Transform parent, string ownerItemId = "")
        {
            var baseAsset = StudioLayout.C.GetDict("assets").GetDict(kind);
            var targetAsset = baseAsset;
            if (level > 0)
            {
                var upgrades = baseAsset.GetList("upgrades");
                if (level - 1 < upgrades.Count && upgrades[level - 1] is Dictionary<string, object> upg)
                    targetAsset = upg;
            }
            var meshName = targetAsset.GetString("mesh", kind);
            var heightM = (float)targetAsset.GetDouble("height", 1.0);
            if (!AddAsset(meshName, target, heightM, angle, parent))
                Debug.LogError($"Missing cloud equipment model: {meshName}");
            if (!string.IsNullOrEmpty(ownerItemId))
                _preciseMeshPickItems.Add(ownerItemId);
        }

        private GameObject DrawMount(string kind, int tier, Vector3 at, float angle, Transform parent, bool externalDisplay = false, string ownerItemId = "")
        {
            var cs = CellSize();
            if (kind == "chair")
            {
                var off = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up) * Vector3.forward * (1.15f * cs + StudioHardware.ChairSetback);
                return Equipment("chair", tier, at + off, angle + Mathf.PI, parent, ownerItemId);
            }
            at.y = 0.76f;
            return Equipment(kind == "pc" && externalDisplay ? "pc_base" : kind, tier, at, angle, parent, ownerItemId);
        }

        private void InstallPanel(string id, GameObject panel)
        {
            if (panel == null) return;
            panel.transform.localScale = new Vector3(0.34f, 0.020f, 0.014f);
            var mr = panel.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.sharedMaterial = GetOpaqueMaterial(Hex("#3b6468"), 0f, 0.25f, null, true);
            }
            MarkExcludePick(panel);
            RackLenses[id] = panel;
            _rackStates.Remove(id);
            InstallRackAlert(id, panel);
        }

        private void InstallRackAlert(string id, GameObject panel)
        {
            if (panel == null || panel.transform.parent == null) return;
            var alertRoot = NodeHelpers.CreateNode3D($"RackAlert_{id}", panel.transform.parent);
            alertRoot.transform.localPosition = panel.transform.localPosition + new Vector3(0f, 0.065f, 0f);
            alertRoot.SetActive(false);

            var beaconColor = new Color(1.0f, 0.22f, 0.18f, 0.95f);
            var beacon = Ball(Vector3.zero, new Vector3(0.072f, 0.072f, 0.072f), beaconColor, alertRoot.transform);
            beacon.name = "AlertBeacon";
            var bmr = beacon.GetComponent<MeshRenderer>();
            if (bmr != null)
            {
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.sharedMaterial = GetTransparentMaterial(beaconColor, 0f, 0.2f, true, beaconColor);
            }
            MarkExcludePick(beacon);

            var smokeRoot = NodeHelpers.CreateNode3D("AlertSmoke", alertRoot.transform);
            smokeRoot.transform.localPosition = new Vector3(0f, 0.04f, -0.14f);
            var smokeColor = new Color(0.92f, 0.44f, 0.30f, 0.34f);
            var smokeMat = GetTransparentMaterial(smokeColor, 0f, 0.05f);
            var puffs = new List<GameObject>(3);
            for (var k = 0; k < 3; k++)
            {
                var puff = Ball(Vector3.zero, new Vector3(0.136f, 0.105f, 0.136f), smokeColor, smokeRoot.transform);
                puff.name = $"AlertPuff_{k}";
                var pmr = puff.GetComponent<MeshRenderer>();
                if (pmr != null)
                {
                    pmr.shadowCastingMode = ShadowCastingMode.Off;
                    pmr.sharedMaterial = smokeMat;
                }
                MarkExcludePick(puff);
                puffs.Add(puff);
            }

            _rackAlerts[id] = new RackAlertState
            {
                Root = alertRoot,
                Beacon = beacon,
                Puffs = puffs,
                Active = false,
                Fault = false,
            };
        }

        private bool HostEquipmentFault()
        {
            if (_menuHost != null) return _menuHost.EquipmentFault();
            if (Sim == null) return false;
            return Sim.Hosts.Count > 0
                ? Sim.Hosts.GetBool("base_fault", false)
                : Sim.Management.GetString("mode", "") == "fault";
        }

        private bool HostEquipmentOn()
        {
            if (_menuHost != null) return _menuHost.EquipmentOn();
            if (Sim == null) return false;
            if (Sim.Hosts.Count > 0) return Sim.Hosts.GetBool("base_on", false);
            var m = Sim.Management.GetString("mode", "");
            return Sim.Management.Count > 0 && (m == "normal" || m == "repaired");
        }

        public void Draw(Dictionary<string, object> d, string selected = "")
        {
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (FloorTiledRoot != null) FloorTiledRoot.SetActive(!isEmptyLot);
            if (FloorSeamNode != null) FloorSeamNode.SetActive(!isEmptyLot);
            SyncPlayerFloors(d);
            if (Courtyard != null) Courtyard.SyncEmptyLot(isEmptyLot);

            var sigList = Sim != null ? StudioOwnedProps.Signature(Sim) : new List<object>();
            sigList.Add(Sim != null && Sim.Phase == 8 && Sim.Product);
            var sig = string.Join("|", sigList);
            var gearChanged = sig != FixtureSignature;
            FixtureSignature = sig;

            var items = d.GetDict("items");
            var wallAttachKey = string.Join(";", items
                .Where(kv => kv.Value is Dictionary<string, object> it && StudioLayout.WallHung(it))
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Key}:{JsonHelper.Stringify(kv.Value)}"));
            var roomsStr = JsonHelper.Stringify(d.GetDict("rooms"));
            var wallsStr = JsonHelper.Stringify(d.GetDict("walls"));
            var key = $"{JsonHelper.Stringify(d.GetList("room"))}|{d.GetString("room_door_side", "")}|{roomsStr}|{wallsStr}|{wallAttachKey}";
            if (!string.IsNullOrEmpty(wallsStr) && wallsStr != "{}")
                key += "|" + JsonHelper.Stringify(d.GetDict("floors"));

            if (key != StructureKey)
            {
                StructureKey = key;
                ClearChildren(Shell);
                WallsAll(d);
            }

            foreach (var id in new List<string>(Objects.Keys))
            {
                Dictionary<string, object> curItem = null;
                var same = items.TryGetValue(id, out var curObj)
                    && (curItem = curObj as Dictionary<string, object>) != null
                    && _previousItemJson.TryGetValue(id, out var prevJson)
                    && prevJson == JsonHelper.Stringify(curItem);

                if (same && curItem.GetString("kind", "") == "desk")
                {
                    var expectedSeatTier = StudioLayout.SeatTier(d, id);
                    same = _deskSeatTierMeta.TryGetValue(id, out var prevSeatTier) && prevSeatTier == expectedSeatTier;
                }
                if (same && gearChanged)
                {
                    var k = curItem.GetString("kind", "");
                    if (StudioOwnedProps.Fixture(k) || k == "rack" || k == "ac") same = false;
                }
                if (same && StudioLayout.MountedKind(curItem.GetString("kind", "")))
                {
                    var deskId = curItem.GetString("desk", "");
                    same = items.TryGetValue(deskId, out var deskObj)
                        && _previousItemJson.TryGetValue(deskId, out var prevDeskJson)
                        && prevDeskJson == JsonHelper.Stringify(deskObj);
                    if (same && curItem.GetString("kind", "") == "pc")
                    {
                        var ext = StudioLayout.Component(d, deskId, "monitor").Count > 0;
                        same = _pcExtDisplayMeta.TryGetValue(id, out var prevExt) && prevExt == ext;
                    }
                }

                if (same) continue;

                if (Objects[id] != null) NodeHelpers.SafeDestroy(Objects[id]);
                Objects.Remove(id);
                _preciseMeshPickItems.Remove(id);
                _deskSeatTierMeta.Remove(id);
                _pcExtDisplayMeta.Remove(id);
                if (DisplayNodes.TryGetValue(id, out var dRow) && dRow.node != null)
                    _screenModes.Remove(dRow.node);
                DisplayNodes.Remove(id);
                RackLenses.Remove(id);
                _rackStates.Remove(id);
                _rackAlerts.Remove(id);
                LiveRacks.Remove(id);
                ModularRackMounts.Remove(id);
                _excludePickRenderers.RemoveWhere(r => r == null);
                Vents.RemoveAll(v => v.id == id);
                Lamps.RemoveAll(l => l.id == id);
                OwnedIndicators.RemoveAll(o => o.id == id);
            }

            if (Marker != null) Marker.SetActive(false);
            if (items.ContainsKey(selected))
            {
                var sel = items.GetDict(selected);
                if (StudioLayout.MountedKind(sel.GetString("kind", ""))) sel = items.GetDict(sel.GetString("desk", ""));
                if (sel.Count > 0)
                {
                    if (Marker == null)
                    {
                        Marker = Box(Vector3.zero, Vector3.one, Hex("#43d6cc"), transform);
                        Marker.name = "SelectionMarker";
                        Marker.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        MarkExcludePick(Marker);
                    }
                    var cs = CellSize();
                    var sz = StudioLayout.Footprint(sel).Size;
                    Marker.transform.localScale = new Vector3(sz.X * cs, 0.008f, sz.Y * cs);
                    Marker.transform.localPosition = Center(sel) + Vector3.up * 0.034f;
                    Marker.SetActive(true);
                }
            }

            Previous = new Dictionary<string, object>();
            _previousItemJson.Clear();
            foreach (var kv in items)
            {
                var json = JsonHelper.Stringify(kv.Value);
                _previousItemJson[kv.Key] = json;
                Previous[kv.Key] = kv.Value is Dictionary<string, object> rawD ? JsonHelper.ParseDict(json) : kv.Value;
            }

            foreach (var kv in items)
            {
                var id = kv.Key;
                if (Objects.ContainsKey(id)) continue;
                var e = items.GetDict(id);
                var kind = e.GetString("kind", "");
                if (kind == "chair" || RetiredEquipment.Is(kind)) continue;

                var f = StudioLayout.Footprint(e);
                var target = StudioLayout.MountedKind(kind) ? Center(items.GetDict(e.GetString("desk", ""))) : Center(e);
                var root = NodeHelpers.CreateNode3D($"Item_{id}", Placed.transform);
                Objects[id] = root;
                var angle = (float)e.GetDouble("rot", 0.0) * Mathf.PI * 0.5f;
                if (StudioLayout.MountedKind(kind))
                    angle = (float)items.GetDict(e.GetString("desk", "")).GetDouble("rot", 0.0) * Mathf.PI * 0.5f;

                if (kind == "coffee")
                {
                    Box(target + new Vector3(0f, 0.305f, 0f), new Vector3(0.44f, 0.61f, 0.42f), Hex("#EEF0F1"), root.transform);
                    Box(target + new Vector3(0f, 0.625f, 0f), new Vector3(0.47f, 0.03f, 0.45f), Hex("#D8B488"), root.transform);
                    target.y = 0.64f;
                }

                if (StudioLayout.WallHung(e)) WallHungPose(d, e, ref target, ref angle);

                var modelParent = root.transform;
                if (StudioOwnedProps.Fixture(kind) || kind.StartsWith("decor_", StringComparison.Ordinal))
                {
                    _currentOwnedDrawId = id;
                    StudioOwnedProps.Draw(this, e, root.transform, target, angle);
                    _currentOwnedDrawId = null;
                }
                else if (kind == "rack" || kind == "ac")
                {
                    DrawCloud(kind, e.GetInt("tier", 0), target, angle, modelParent, id);
                }
                else if (kind == "project_board" || kind == "ops_kiosk")
                {
                    DrawFixtureGlb(kind, target, angle, root.transform, id);
                }
                else if (StudioLayout.MountedKind(kind))
                {
                    var deskId = e.GetString("desk", "");
                    var ext = StudioLayout.Component(d, deskId, "monitor").Count > 0;
                    _pcExtDisplayMeta[id] = ext;
                    var node = DrawMount(kind, e.GetInt("tier", 0), target, angle, root.transform, ext, id);
                    if (kind == "monitor" || (kind == "pc" && !ext))
                    {
                        DisplayNodes[id] = (node, kind, e.GetInt("tier", 0), deskId);
                        _screenModes[node] = "project";
                    }
                }
                else
                {
                    var item = Equipment(kind, e.GetInt("tier", 0), target, angle, modelParent, id);
                    var cabin = item.GetComponent<ToiletCabin>();
                    if (cabin != null) cabin.ItemId = id;
                    if (kind == "floor_lamp" || kind == "wall_lamp") AreaLamp.Attach(item, kind == "wall_lamp");
                    if (kind == "desk")
                    {
                        var seatTier = StudioLayout.SeatTier(d, id);
                        _deskSeatTierMeta[id] = seatTier;
                        var ch = DrawMount("chair", seatTier, target, angle, root.transform, false, id);
                        if (ch != null) ch.name = "BundledChair";
                    }
                }

                if (kind == "rack")
                {
                    var mount = NodeHelpers.CreateNode3D("RackMount", root.transform);
                    mount.transform.localPosition = target;
                    mount.transform.localRotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up);
                    if (Sim != null)
                    {
                        foreach (var h in new[] { "annex", "rack" })
                        {
                            if (PhysicalPlant.Bound(Sim.Hosts, h) != id) continue;
                            RackUnit("server_2u", 0, 2, "#35e08c", mount.transform);
                            if (h == "annex") RackUnit("server_1u", 2, 1, "#35e08c", mount.transform);
                        }
                    }
                    var panel = Box(RackView.HeaderAt(e.GetInt("tier", 0)), Vector3.one, Hex("#75dad7"), mount.transform);
                    panel.name = "RackStatusPanel";
                    InstallPanel(id, panel);
                }

                if (kind == "ac")
                {
                    var isWall = StudioLayout.WallAc(e);
                    var rotQ = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up);
                    var airflowColor = new Color(0.49f, 0.82f, 0.90f, 0.27f);
                    var airflowMat = GetTransparentMaterial(airflowColor, 0f, 0.2f, true, airflowColor * 0.5f);
                    for (var i = 0; i < 4; i++)
                    {
                        var strip = Box(Vector3.zero, new Vector3(0.075f, 0.004f, 0.48f), airflowColor, modelParent);
                        strip.name = $"AcAirflow_{i}";
                        var smr = strip.GetComponent<MeshRenderer>();
                        smr.sharedMaterial = airflowMat;
                        smr.shadowCastingMode = ShadowCastingMode.Off;
                        MarkExcludePick(strip);
                        var vx = isWall ? (-0.14f + i * 0.093f) : (-0.18f + i * 0.12f);
                        var vy = isWall ? 0.03f : 0.52f;
                        var vz = isWall ? 0.17f : 0.18f;
                        var basePos = target + rotQ * new Vector3(vx, vy, vz);
                        strip.transform.localPosition = basePos;
                        strip.transform.localRotation = rotQ * Quaternion.Euler(-22f, (i - 1.5f) * 8f, 0f);
                        Vents.Add((id, strip, basePos));
                    }

                    var lampOff = isWall ? new Vector3(0.20f, 0.24f, 0.094f) : new Vector3(0.18f, 0.74f, 0.145f);
                    var lamp = Box(target + rotQ * lampOff, new Vector3(0.046f, 0.028f, 0.030f), Hex("#75dad7"), modelParent);
                    lamp.name = "AcStatusLamp";
                    lamp.transform.localRotation = rotQ;
                    var lmr = lamp.GetComponent<MeshRenderer>();
                    lmr.shadowCastingMode = ShadowCastingMode.Off;
                    lmr.sharedMaterial = GetOpaqueMaterial(Hex("#75dad7"), 0f, 0.35f, null, true);
                    MarkExcludePick(lamp);
                    Lamps.Add((id, lamp));
                }
            }

            PlaceHangers();
            SyncModularRacks(d);
        }

        /// <summary>Puts every unit the player installed on its own shelf; an empty cabinet stays empty.</summary>
        public void SyncModularRacks(Dictionary<string, object> d)
        {
            if (Sim == null) return;
            var racks = Sim.ModularRacksBook.GetDict("racks");
            var items = d.GetDict("items");
            foreach (var rid in ModularRackMounts.Keys.Where(k => !racks.ContainsKey(k) || !items.ContainsKey(k)).ToList())
            {
                NodeHelpers.SafeDestroy(ModularRackMounts[rid]);
                ModularRackMounts.Remove(rid);
                _rackUnitSigs.Remove(rid);
            }
            foreach (var kv in racks)
            {
                var rid = kv.Key;
                if (!Objects.TryGetValue(rid, out var obj) || obj == null || !items.ContainsKey(rid)) continue;
                var rack = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                var e = items.GetDict(rid);
                var sig = RackView.Signature(rack);
                if (ModularRackMounts.TryGetValue(rid, out var old) && old != null)
                {
                    if (_rackUnitSigs.TryGetValue(rid, out var seen) && seen == sig) continue;
                    NodeHelpers.SafeDestroy(old);
                }
                _rackUnitSigs[rid] = sig;
                var mount = NodeHelpers.CreateNode3D("ModularRackMount", obj.transform);
                mount.transform.localPosition = Center(e);
                mount.transform.localRotation = Quaternion.AngleAxis((float)e.GetDouble("rot", 0.0) * 90f, Vector3.up);
                ModularRackMounts[rid] = mount;

                var maxU = rack.GetInt("max_u", 4);
                foreach (var row in RackView.Units(rack))
                {
                    var unit = (Dictionary<string, object>)row.Value;
                    var slot = unit.GetInt("slot", 0);
                    var size = unit.GetInt("u", 1);
                    if (slot < 0 || slot + size > maxU) continue;
                    RackUnit(unit.GetString("type", "server_1u"), slot, size, RackView.LightColor(unit), mount.transform);
                }
            }
        }

        private void RackUnit(string type, int slot, int size, string light, Transform mount)
        {
            var node = NodeHelpers.CreateNode3D($"RackUnit_{type}_{slot}", mount);
            node.transform.localPosition = new Vector3(0f, RackView.ShelfY(slot), 0f);
            var height = RackView.UnitHeight(size);
            AddAsset("unit_" + type, new Vector3(0f, 0f, 0.0075f), height, 0f, node.transform);
            var lamp = Box(new Vector3(0.187f, height * 0.5f, RackView.FrontZ), new Vector3(0.030f, 0.060f, 0.012f), Hex(light), node.transform);
            lamp.name = "RackUnitLight";
            var mr = lamp.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.sharedMaterial = GetOpaqueMaterial(Hex(light), 0f, 0.3f, null, true);
            MarkExcludePick(node);
        }

        public void SetHeatmapEnabled(bool enabled, Dictionary<string, object> d = null)
        {
            HeatmapEnabled = enabled;
            if (!enabled)
            {
                if (HeatmapNode != null) HeatmapNode.SetActive(false);
                return;
            }
            if (d != null && d.Count > 0) SyncHeatmap(d, true);
        }

        private static Color HeatmapColor(float intensity)
        {
            var t = Mathf.Clamp01(intensity);
            if (t < 0.25f) return Color.Lerp(Hex("#3b82f6"), Hex("#22c55e"), t / 0.25f);
            if (t < 0.55f) return Color.Lerp(Hex("#22c55e"), Hex("#eab308"), (t - 0.25f) / 0.30f);
            if (t < 0.80f) return Color.Lerp(Hex("#eab308"), Hex("#f97316"), (t - 0.55f) / 0.25f);
            return Color.Lerp(Hex("#f97316"), Hex("#ef4444"), (t - 0.80f) / 0.20f);
        }

        public void SyncHeatmap(Dictionary<string, object> d, bool force = false)
        {
            if (!HeatmapEnabled || Sim == null)
            {
                if (HeatmapNode != null) HeatmapNode.SetActive(false);
                return;
            }
            if (!force && Time.time < _nextHeatmapSampleTime) return;
            _nextHeatmapSampleTime = Time.time + 0.25f;
            if (HeatmapNode == null) HeatmapNode = House("HeatmapOverlay");
            HeatmapNode.SetActive(true);
            ClearChildren(HeatmapNode);

            var s = Sim.State;
            var openHw = CloudDatacenter.OpenHardware(d, s);
            var officeTemp = (float)CloudDatacenter.OfficeClimate(s, openHw);
            var annexTemp = (float)Sim.Hosts.GetDouble("temp", Sim.Management.GetDouble("temp", 22.0));
            var plantTemp = (float)Sim.Hosts.GetDict("plant").GetDouble("temp", 22.0);
            var items = d.GetDict("items");

            var emitters = new List<(Vector2 pos, string zone, string kind, float temp)>();
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> e) continue;
                var kind = e.GetString("kind", "");
                if (kind != "rack" && kind != "office_rack" && kind != "annex_rack" && kind != "annex_rack2" && kind != "ac" && kind != "desk")
                    continue;
                var fp = StudioLayout.Footprint(e);
                var ec = new Vector2(fp.Position.X + fp.Size.X * 0.5f, fp.Position.Y + fp.Size.Y * 0.5f);
                var ez = WorkstationConditions.Zone(d, e);
                if (kind == "ac")
                {
                    if (e.GetBool("power", true) && !e.GetBool("fault", false) && !EquipmentMaintenance.IsItemFaulted(s, kv.Key, e))
                        emitters.Add((ec, ez, "ac", 0f));
                }
                else if (kind == "desk")
                {
                    emitters.Add((ec, ez, "desk", 0f));
                }
                else
                {
                    var rTemp = LiveRacks.TryGetValue(kv.Key, out var rInfo) ? (float)rInfo.GetDouble("temperature", 22.0) : 22f;
                    var activeRack = e.GetBool("power", true) && !e.GetBool("fault", false);
                    if (activeRack || rTemp >= 26f)
                        emitters.Add((ec, ez, "rack", rTemp));
                }
            }

            var targetCells = new List<CoreV2Int>();
            var seenCells = new HashSet<CoreV2Int>();
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (isEmptyLot)
            {
                foreach (var rm in StudioLayout.AllRooms(d))
                {
                    var r = StudioLayout.Rect(rm.GetList("rect"));
                    for (var y = r.Position.Y; y < r.End.Y; y++)
                    {
                        for (var x = r.Position.X; x < r.End.X; x++)
                        {
                            var c = new CoreV2Int(x, y);
                            if (StudioLayout.EMPTY_LOT_RECT.Contains(c) && seenCells.Add(c)) targetCells.Add(c);
                        }
                    }
                }
                foreach (var frm in FreeformWalls.DetectRooms(d, typeof(StudioLayout)))
                {
                    foreach (var c in ExtractRoomCells(frm))
                    {
                        if (StudioLayout.EMPTY_LOT_RECT.Contains(c) && seenCells.Add(c)) targetCells.Add(c);
                    }
                }
                foreach (var fk in d.GetDict("floors").Keys)
                {
                    var c = FloorTiles.ParseKey(fk);
                    if (StudioLayout.EMPTY_LOT_RECT.Contains(c) && seenCells.Add(c)) targetCells.Add(c);
                }
                foreach (var kv in items)
                {
                    if (kv.Value is not Dictionary<string, object> e) continue;
                    var kind = e.GetString("kind", "");
                    if (kind != "rack" && kind != "office_rack" && kind != "annex_rack" && kind != "annex_rack2" && kind != "ac" && kind != "desk")
                        continue;
                    var fp = StudioLayout.Footprint(e);
                    for (var y = fp.Position.Y; y < fp.End.Y; y++)
                    {
                        for (var x = fp.Position.X; x < fp.End.X; x++)
                        {
                            var c = new CoreV2Int(x, y);
                            if (StudioLayout.EMPTY_LOT_RECT.Contains(c) && seenCells.Add(c)) targetCells.Add(c);
                        }
                    }
                }
            }
            else
            {
                var offR = StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("office"));
                var annR = StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("annex"));
                var bAll = StudioLayout.Bounds();
                var minX = Math.Min(Math.Min(offR.Position.X, annR.Position.X), bAll.Position.X);
                var minY = Math.Min(Math.Min(offR.Position.Y, annR.Position.Y), bAll.Position.Y);
                var maxX = Math.Max(Math.Max(offR.End.X, annR.End.X), bAll.End.X);
                var maxY = Math.Max(Math.Max(offR.End.Y, annR.End.Y), bAll.End.Y);
                for (var y = minY; y < maxY; y++)
                {
                    for (var x = minX; x < maxX; x++)
                    {
                        var c = new CoreV2Int(x, y);
                        if (StudioLayout.WorkFloor(d, c)) targetCells.Add(c);
                    }
                }
            }

            var cs = CellSize();
            var annexRect = StudioLayout.Rect(StudioLayout.C.GetDict("regions").GetList("annex"));
            foreach (var c in targetCells)
            {
                var cz = "office";
                var temp = officeTemp;
                var rm = StudioLayout.RoomAt(d, c);
                if (rm != null && rm.Count > 0)
                {
                    var rid = rm.GetString("id", "");
                    cz = rid == "legacy" ? "plant" : $"room:{rid}";
                    if (rid == "legacy") temp = plantTemp;
                    else if (rm.GetString("kind", "") == "server" && Sim.Phase == 8 && Sim.Product)
                        temp = (float)CloudDatacenter.RoomTemperature(s, rid);
                    else temp = 22f;
                }
                else if (!isEmptyLot && annexRect.Contains(c))
                {
                    cz = "annex";
                    temp = annexTemp;
                }

                var noise = 0f;
                var cellP = new Vector2(c.X + 0.5f, c.Y + 0.5f);
                foreach (var em in emitters)
                {
                    if (em.zone != cz) continue;
                    var dist = Vector2.Distance(cellP, em.pos);
                    if (dist > 6f) continue;
                    var near = Mathf.Max(0f, 1f - dist / 6f);
                    switch (em.kind)
                    {
                        case "rack":
                            noise += cz == "office" ? (0.35f + 0.45f / (1f + dist / 4f)) : 0.72f * near;
                            if (em.temp > temp) temp = Mathf.Max(temp, Mathf.Lerp(temp, em.temp, near));
                            break;
                        case "ac":
                            temp -= 2f * near;
                            break;
                        case "desk":
                            noise += 0.14f * near;
                            break;
                    }
                }

                var heatNorm = Mathf.Clamp01((temp - 20f) / 15f);
                var noiseNorm = Mathf.Clamp01(noise / 0.85f);
                var intensity = Mathf.Clamp01(Mathf.Max(heatNorm, noiseNorm * 0.92f));
                var col = HeatmapColor(intensity);
                col.a = 0.42f;

                var tile = Box(GroundUnity(cellP.x, cellP.y) + Vector3.up * 0.025f, new Vector3(cs * 0.94f, 0.004f, cs * 0.94f), col, HeatmapNode.transform);
                tile.name = $"HeatmapTile_{c.X}_{c.Y}";
                var r = tile.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterial = GetTransparentMaterial(col, 0f, 0.1f);
                MarkExcludePick(tile);
            }
        }

        public void RefreshHardware(Dictionary<string, object> d)
        {
            if (Sim == null) return;
            LiveDisplays = LiveHardware.DeskModes(new Dictionary<string, object> { ["sim"] = Sim.State })
                .ToDictionary(kv => kv.Key, kv => kv.Value?.ToString() ?? "idle");

            foreach (var row in DisplayNodes.Values)
            {
                if (row.node == null) continue;
                var mode = LiveDisplays.TryGetValue(row.deskId, out var m) ? m : "idle";
                if (_screenModes.TryGetValue(row.node, out var curMode) && curMode == mode) continue;
                _screenModes[row.node] = mode;

                Hardware.ApplyScreenMaterial(row.node, row.tier, mode, false);
            }

            var items = d.GetDict("items");
            var cloud = new Dictionary<string, object>();
            foreach (var id in RackLenses.Keys)
            {
                var panel = RackLenses[id];
                if (panel == null) continue;
                if (cloud.Count == 0 && Sim.Phase == 8 && Sim.Product && items.GetDict(id).GetString("kind", "") == "rack")
                    cloud = CloudDatacenter.Snapshot(Sim.State);

                var reading = LiveHardware.RackReading(Sim.State, d, id, cloud);
                LiveRacks[id] = reading;
                var mode = reading.GetString("mode", "off");
                var itemE = items.GetDict(id);
                var isFault = mode == "fault" || EquipmentMaintenance.IsItemFaulted(Sim.State, id, itemE);
                var isHot = mode == "warning" || reading.GetDouble("temperature", 0.0) >= 28.0;

                if (_rackAlerts.TryGetValue(id, out var alert))
                {
                    alert.Active = isFault || isHot;
                    alert.Fault = isFault;
                    if (!alert.Active && alert.Root != null) alert.Root.SetActive(false);
                }

                var n = Mathf.Clamp(1 + Mathf.CeilToInt(5f * (float)reading.GetDouble("load", 0.0)), 1, 6);
                if (ShownLoad >= 0f && mode != "off" && mode != "fault")
                {
                    mode = ShownLoad >= 0.99f ? "fault" : ShownLoad > 0.8f ? "warning" : "normal";
                    n = Mathf.Clamp(1 + Mathf.CeilToInt(5f * ShownLoad), 1, 6);
                }
                if (mode == "off") n = 0;
                if (mode == "fault") n = 6;
                if (_rackStates.TryGetValue(id, out var prevState) && prevState.mode == mode && prevState.segments == n)
                    continue;
                _rackStates[id] = (mode, n);

                var tone = Hex("#60e5bd");
                if (mode == "off") tone = Hex("#2c3f44");
                else if (mode == "normal" && n == 1) tone = Hex("#63b8d2");
                else if (mode == "warning") tone = Hex("#ffc05d");
                else if (mode == "fault") tone = Hex("#ff675f");

                var r = panel.GetComponent<MeshRenderer>();
                if (r != null)
                {
                    var mpb = Mpb;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(ColorPropId, tone);
                    mpb.SetColor(BaseColorPropId, tone);
                    mpb.SetColor(EmissionColorPropId, mode == "off" ? tone * 0.15f : tone);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        /// <summary>0..1 while a launch shows its own traffic on the cabinets, negative otherwise.</summary>
        [NonSerialized] public float ShownLoad = -1f;

        public void Signals(Dictionary<string, object> d, Vector3 actor, bool immediate = true)
        {
            var now = Time.time;
            if (immediate || now >= _nextHardwareSampleTime)
            {
                RefreshHardware(d);
                SyncModularRacks(d);
                _nextHardwareSampleTime = now + 0.1f;
            }
            SyncHeatmap(d, immediate);

            var pulseT = now;
            foreach (var alert in _rackAlerts.Values)
            {
                if (!alert.Active || alert.Root == null) continue;
                alert.Root.SetActive(true);
                var blink = 0.5f + 0.5f * Mathf.Sin(pulseT * (alert.Fault ? 9f : 5f));
                if (alert.Beacon != null)
                {
                    alert.Beacon.transform.localScale = Vector3.one * (0.072f * (0.85f + 0.35f * blink));
                    var bmr = alert.Beacon.GetComponent<MeshRenderer>();
                    if (bmr != null)
                    {
                        var col = alert.Fault
                            ? new Color(1f, 0.20f, 0.16f, 0.35f + 0.65f * blink)
                            : new Color(1f, 0.52f, 0.18f, 0.30f + 0.60f * blink);
                        var mpb = Mpb;
                        bmr.GetPropertyBlock(mpb);
                        mpb.SetColor(ColorPropId, col);
                        mpb.SetColor(BaseColorPropId, col);
                        mpb.SetColor(EmissionColorPropId, col);
                        bmr.SetPropertyBlock(mpb);
                    }
                }
                for (var idx = 0; idx < alert.Puffs.Count; idx++)
                {
                    var puff = alert.Puffs[idx];
                    if (puff == null) continue;
                    var ph = (pulseT * 0.75f + idx * 0.333f) % 1f;
                    puff.transform.localPosition = new Vector3(
                        Mathf.Sin(pulseT * 2.2f + idx * 2.1f) * 0.05f,
                        ph * 0.50f,
                        Mathf.Cos(pulseT * 1.8f + idx * 1.7f) * 0.04f);
                    var scVal = 0.55f + ph * 0.85f;
                    puff.transform.localScale = new Vector3(0.136f * scVal, 0.105f * scVal * 0.85f, 0.136f * scVal);
                }
            }

            var t = now * 2f;
            var faultState = HostEquipmentFault();
            var onState = HostEquipmentOn();
            foreach (var ind in OwnedIndicators)
            {
                if (ind.node == null) continue;
                var on = onState;
                var fault = faultState;
                if (ind.id == "office_cooler")
                {
                    on = true;
                    fault = false;
                }
                else if (ind.id == "annex_extra" && Sim != null)
                {
                    on = Sim.Hosts.GetString("extra", "") != "";
                    fault = false;
                }

                if (ind.tag == "OwnedAirflow")
                {
                    ind.node.SetActive(on && !fault);
                    ind.node.transform.localPosition = ind.basePos + new Vector3(0f, -0.009f * Mathf.Sin(t), 0.027f * Mathf.Sin(t));
                }
                else
                {
                    var mr = ind.node.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        var col = fault ? Hex("#fb7353") : on ? Hex("#73ddd1") : Hex("#50616a");
                        var mpb = Mpb;
                        mr.GetPropertyBlock(mpb);
                        mpb.SetColor(ColorPropId, col);
                        mpb.SetColor(BaseColorPropId, col);
                        mpb.SetColor(EmissionColorPropId, col);
                        mr.SetPropertyBlock(mpb);
                    }
                }
            }

            var items = d.GetDict("items");
            foreach (var pair in Vents)
            {
                if (pair.node == null) continue;
                var e = items.GetDict(pair.id);
                pair.node.SetActive(e.GetBool("power", false) && !e.GetBool("fault", false));
                pair.node.transform.localPosition = pair.basePos + new Vector3(0f, Mathf.Sin(t) * 0.018f, Mathf.Sin(t * 1.3f) * 0.054f);
            }

            foreach (var pair in Lamps)
            {
                if (pair.node == null) continue;
                var e = items.GetDict(pair.id);
                var col = e.GetBool("fault", false) ? Hex("#f36d51")
                    : e.GetBool("power", false) ? Hex("#84dad3")
                    : Hex("#627685");
                var mr = pair.node.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var mpb = Mpb;
                    mr.GetPropertyBlock(mpb);
                    mpb.SetColor(ColorPropId, col);
                    mpb.SetColor(BaseColorPropId, col);
                    mpb.SetColor(EmissionColorPropId, col);
                    mr.SetPropertyBlock(mpb);
                }
            }

            var peoplePos = new List<Vector3> { actor };
            if (Crew != null && Crew.gameObject.activeInHierarchy)
            {
                foreach (var p in Crew.People)
                {
                    if (p != null && p.activeInHierarchy) peoplePos.Add(p.transform.position);
                }
            }
            foreach (var pair in RoomLeaves)
            {
                if (pair.leaf == null) continue;
                var minDist = float.PositiveInfinity;
                foreach (var pp in peoplePos)
                    minDist = Mathf.Min(minDist, Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(pair.doorAt.x, pair.doorAt.z)));
                var targetRot = minDist <= 1.35f ? 83f : 0f;
                var cur = pair.leaf.transform.localEulerAngles.y;
                pair.leaf.transform.localRotation = Quaternion.AngleAxis(Mathf.LerpAngle(cur, targetRot, 0.22f), Vector3.up);
            }
        }

        private void TintPreview(GameObject node, Material tintMat)
        {
            if (node == null || tintMat == null) return;
            foreach (var mr in node.GetComponentsInChildren<Renderer>(true))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var mats = mr.sharedMaterials;
                var count = (mats != null && mats.Length > 0) ? mats.Length : 1;
                var arr = new Material[count];
                for (var i = 0; i < count; i++) arr[i] = tintMat;
                mr.sharedMaterials = arr;
                _excludePickRenderers.Add(mr);
            }
        }

        public void Preview(Dictionary<string, object> d, Dictionary<string, object> a, bool valid, bool design)
        {
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (GridLines != null) GridLines.SetActive(design && !isEmptyLot);
            if (OfficeGrid != null)
            {
                OfficeGrid.SetActive(design && !isEmptyLot && (d.GetInt("scope", 0) == 1 || d.GetBool("open_floor", false)));
                if (OfficeGrid.activeSelf) SyncGrid(d);
            }

            var changed = $"{(a != null ? JsonHelper.Stringify(a) : "{}")}|{valid}|{design}";
            if (changed == GhostKey) return;
            GhostKey = changed;
            ClearChildren(Overlay);
            if (a == null || a.Count == 0) return;

            var opName = a.GetString("op", "");
            if (opName == "free_door") opName = "set_wall_door";
            else if (opName == "free_window") opName = "set_wall_window";

            if (opName == "install" || opName == "upgrade")
            {
                var asset = d.GetDict("depot").GetDict(a.GetString("id", ""));
                if (asset.Count == 0) return;
                var deskId = a.GetString("desk", "");
                var target = d.GetDict("items").GetDict(deskId);
                var assetKind = asset.GetString("kind", "");
                if ((StudioLayout.MountedKind(assetKind) || opName == "upgrade") && target.Count == 0) return;
                a = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = assetKind,
                    ["tier"] = asset.GetInt("tier", 0),
                    ["desk"] = deskId,
                    ["rot"] = target.Count > 0 ? target.GetInt("rot", 0) : a.GetInt("rot", 0),
                    ["pos"] = target.Count > 0 ? target.GetList("pos") : a.GetList("pos"),
                };
                opName = "put";
            }

            var cs = CellSize();

            if (opName == "bulldoze")
            {
                var bdFloors = a.GetList("floors");
                if (bdFloors.Count > 0)
                {
                    var bfColor = new Color(0.95f, 0.25f, 0.22f, 0.52f);
                    var bfMat = GetTransparentMaterial(bfColor, 0f, 0.15f);
                    foreach (var rc in bdFloors)
                    {
                        if (rc is not List<object> pair || pair.Count != 2) continue;
                        var pt = GroundUnity(Convert.ToInt32(pair[0]) + 0.5f, Convert.ToInt32(pair[1]) + 0.5f);
                        pt.y = 0.048f;
                        var fBox = Box(pt, new Vector3(cs - 0.01f, 0.016f, cs - 0.01f), bfColor, Overlay.transform);
                        var fmr = fBox.GetComponent<MeshRenderer>();
                        fmr.sharedMaterial = bfMat;
                        fmr.shadowCastingMode = ShadowCastingMode.Off;
                        MarkExcludePick(fBox);
                    }
                }

                var bdWalls = a.GetList("walls");
                var bwBodyColor = new Color(0.95f, 0.24f, 0.20f, 0.62f);
                var bwBodyMat = GetTransparentMaterial(bwBodyColor, 0f, 0.2f);
                var bwRailMat = GetOpaqueMaterial(Hex("#FF7B6B"), 0f, 0.3f);
                foreach (var rawEk in bdWalls)
                {
                    var bdH = ShownHeight(rawEk?.ToString() ?? "") + 0.03f;
                    var pts = FreeformWalls.EdgeEndpoints(rawEk?.ToString() ?? "");
                    if (pts.Count != 2) continue;
                    var wa = GroundUnity(pts[0]);
                    var wb = GroundUnity(pts[1]);
                    var mid = (wa + wb) * 0.5f;
                    var horiz = Mathf.Abs(wa.x - wb.x) >= Mathf.Abs(wa.z - wb.z);
                    var segLen = Mathf.Max(Mathf.Abs(wa.x - wb.x), Mathf.Abs(wa.z - wb.z));

                    var wBody = Box(mid + Vector3.up * (bdH * 0.5f), WallBoxSize(horiz, segLen + 0.02f, bdH, 0.145f), bwBodyColor, Overlay.transform);
                    var wmr = wBody.GetComponent<MeshRenderer>();
                    wmr.sharedMaterial = bwBodyMat;
                    wmr.shadowCastingMode = ShadowCastingMode.Off;
                    MarkExcludePick(wBody);

                    var wRail = Box(mid + Vector3.up * bdH, WallBoxSize(horiz, segLen + 0.03f, 0.06f, 0.165f), Hex("#FF7B6B"), Overlay.transform);
                    var rmr = wRail.GetComponent<MeshRenderer>();
                    rmr.sharedMaterial = bwRailMat;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                    MarkExcludePick(wRail);
                }

                var itemsDict = d.GetDict("items");
                var biColor = new Color(0.95f, 0.24f, 0.20f, 0.48f);
                var biMat = GetTransparentMaterial(biColor, 0f, 0.2f);
                foreach (var rawId in a.GetList("items"))
                {
                    var itemId = rawId?.ToString() ?? "";
                    if (!itemsDict.ContainsKey(itemId)) continue;
                    var it = itemsDict.GetDict(itemId);
                    var fp = StudioLayout.Footprint(it);
                    var centerV = GroundUnity(fp.Position.X + fp.Size.X * 0.5f, fp.Position.Y + fp.Size.Y * 0.5f);
                    var ikind = it.GetString("kind", "");
                    var boxH = (ikind == "rack" || ikind == "ac" || ikind == "project_board") ? 1.38f : 0.92f;
                    var ibox = Box(centerV + Vector3.up * (boxH * 0.5f + 0.02f), new Vector3(fp.Size.X * cs - 0.06f, boxH, fp.Size.Y * cs - 0.06f), biColor, Overlay.transform);
                    var imr = ibox.GetComponent<MeshRenderer>();
                    imr.sharedMaterial = biMat;
                    imr.shadowCastingMode = ShadowCastingMode.Off;
                    MarkExcludePick(ibox);
                }
                return;
            }

            if (opName == "set_floors" || opName == "remove_floors")
            {
                var rawCells = a.GetList("cells");
                if (rawCells.Count == 0) return;
                var floorId = a.GetString("floor", a.GetString("floor_type", "wood"));
                var baseC = (!valid || opName == "remove_floors")
                    ? new Color(0.93f, 0.33f, 0.23f, 0.48f)
                    : Hex(FloorTiles.Spec(floorId).GetString("color", "#B89B78"));
                if (opName == "set_floors" && valid) baseC.a = 0.58f;
                var fMat = GetTransparentMaterial(baseC, 0f, 0.12f);
                foreach (var rc in rawCells)
                {
                    if (rc is not List<object> pair || pair.Count != 2) continue;
                    var pt = GroundUnity(Convert.ToInt32(pair[0]) + 0.5f, Convert.ToInt32(pair[1]) + 0.5f);
                    pt.y = 0.044f;
                    var floorTile = Box(pt, new Vector3(cs - 0.01f, 0.012f, cs - 0.01f), baseC, Overlay.transform);
                    var tmr = floorTile.GetComponent<MeshRenderer>();
                    tmr.sharedMaterial = fMat;
                    tmr.shadowCastingMode = ShadowCastingMode.Off;
                    MarkExcludePick(floorTile);
                }
                return;
            }

            if (opName == "box_room")
            {
                var edgeList = new List<object>();
                if (a.ContainsKey("edges"))
                {
                    edgeList = a.GetList("edges");
                }
                else if (a.ContainsKey("rect"))
                {
                    var br = StudioLayout.Rect(a.GetList("rect"));
                    if (br.HasArea())
                    {
                        for (var x = br.Position.X; x < br.End.X; x++)
                        {
                            edgeList.Add(FreeformWalls.EdgeKey("h", x, br.Position.Y));
                            edgeList.Add(FreeformWalls.EdgeKey("h", x, br.End.Y));
                        }
                        for (var y = br.Position.Y; y < br.End.Y; y++)
                        {
                            edgeList.Add(FreeformWalls.EdgeKey("v", br.Position.X, y));
                            edgeList.Add(FreeformWalls.EdgeKey("v", br.End.X, y));
                        }
                    }
                }
                if (edgeList.Count > 0)
                {
                    PreviewWallEdges(d, a, valid, edgeList, false, false, false);
                }
                return;
            }

            if (opName == "add_wall" || opName == "remove_wall" || opName == "set_wall_door" || opName == "set_wall_window"
                || opName == "add_walls" || opName == "remove_walls")
            {
                var edgeList = (opName == "add_walls" || opName == "remove_walls")
                    ? a.GetList("edges")
                    : opName == "set_wall_window" ? StudioLayout.WindowEdges(a).ConvertAll(x => (object)x)
                    : new List<object> { a.GetString("edge", "") };
                if (opName == "set_wall_window" && edgeList.Count > 1)
                {
                    WideWindowGhost(edgeList, !valid, !a.GetBool("window", true));
                    return;
                }
                PreviewWallEdges(d, a, valid, edgeList, opName == "remove_wall" || opName == "remove_walls", opName == "set_wall_door", opName == "set_wall_window");
                return;
            }

            CoreRect2i f;
            var roomKind = "server";
            var roomDoorSide = "north";
            if (opName == "room" || opName == "add_room" || opName == "resize_room")
            {
                f = StudioLayout.Rect(a.GetList("rect"));
                if (opName == "add_room")
                {
                    roomKind = a.GetString("kind", "server");
                    roomDoorSide = a.GetString("door_side", "north");
                }
                else if (opName == "resize_room")
                {
                    var targetRm = StudioLayout.RoomById(d, a.GetString("id", ""));
                    roomKind = targetRm.GetString("kind", "server");
                    roomDoorSide = a.GetString("door_side", StudioLayout.RoomDoorSide(targetRm));
                }
                else
                {
                    roomDoorSide = a.GetString("door_side", d.GetString("room_door_side", "north"));
                }
                if (!StudioLayout.DOOR_SIDES.Contains(roomDoorSide)) roomDoorSide = "north";
            }
            else if (opName == "remove_room")
            {
                var rm = StudioLayout.RoomById(d, a.GetString("id", ""));
                if (rm.Count == 0) return;
                f = StudioLayout.Rect(rm.GetList("rect"));
                roomKind = rm.GetString("kind", "server");
                roomDoorSide = StudioLayout.RoomDoorSide(rm);
            }
            else if (opName == "put" || opName == "move")
            {
                var kind = opName == "move" ? d.GetDict("items").GetDict(a.GetString("id", "")).GetString("kind", "") : a.GetString("kind", "");
                f = StudioLayout.Footprint(new Dictionary<string, object>
                {
                    ["kind"] = kind,
                    ["pos"] = a.GetList("pos"),
                    ["rot"] = a.GetInt("rot", 0),
                });
            }
            else
            {
                return;
            }

            var c = (!valid || opName == "remove_room")
                ? new Color(0.93f, 0.33f, 0.23f, 0.47f)
                : ((opName == "add_room" || opName == "resize_room") && roomKind == "office")
                    ? new Color(0.89f, 0.68f, 0.28f, 0.40f)
                    : new Color(0.19f, 0.79f, 0.72f, 0.43f);
            var ghostMat = GetTransparentMaterial(c, 0f, 0.25f);
            var pos = GroundUnity(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f);
            var tile = Box(pos + new Vector3(0f, 0.044f, 0f), new Vector3(f.Size.X * cs, 0.016f, f.Size.Y * cs), c, Overlay.transform);
            var tileMr = tile.GetComponent<MeshRenderer>();
            tileMr.sharedMaterial = ghostMat;
            tileMr.shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(tile);

            if (opName == "put" || opName == "move")
            {
                var itemsDict = d.GetDict("items");
                var itemId = a.GetString("id", "");
                var kind = opName == "move" ? itemsDict.GetDict(itemId).GetString("kind", "") : a.GetString("kind", "");
                var deskId = a.GetString("desk", "");
                var hasDesk = StudioLayout.MountedKind(kind) && itemsDict.ContainsKey(deskId);
                if (hasDesk) pos = Center(itemsDict.GetDict(deskId));

                var rootModel = NodeHelpers.CreateNode3D("GhostModel", Overlay.transform);
                var modelParent = rootModel.transform;
                pos.y = kind == "coffee" ? 0.62f : 0f;
                var source = opName == "move" ? itemsDict.GetDict(itemId) : a;
                var angle = (float)a.GetDouble("rot", 0.0) * Mathf.PI * 0.5f;
                if (hasDesk) angle = (float)itemsDict.GetDict(deskId).GetDouble("rot", 0.0) * Mathf.PI * 0.5f;

                var hanging = new Dictionary<string, object>
                {
                    ["kind"] = kind, ["tier"] = source.GetInt("tier", 0), ["pos"] = a.GetList("pos"), ["rot"] = a.GetInt("rot", 0),
                };
                if (StudioLayout.WallHung(hanging)) WallHungPose(d, hanging, ref pos, ref angle);

                var level = source.GetInt("tier", 0);
                if (StudioOwnedProps.Fixture(kind) || kind.StartsWith("decor_", StringComparison.Ordinal))
                {
                    StudioOwnedProps.Draw(this, source, modelParent, pos, angle);
                }
                else if (kind == "rack" || kind == "ac")
                {
                    DrawCloud(kind, level, pos, angle, modelParent);
                }
                else if (kind == "project_board" || kind == "ops_kiosk")
                {
                    DrawFixtureGlb(kind, pos, angle, modelParent);
                }
                else
                {
                    GameObject previewNode;
                    if (StudioLayout.MountedKind(kind))
                    {
                        var hasMonitor = hasDesk && StudioLayout.Component(d, deskId, "monitor").Count > 0;
                        previewNode = DrawMount(kind, level, pos, angle, modelParent, hasMonitor);
                    }
                    else
                    {
                        previewNode = Equipment(kind, level, pos, angle, modelParent);
                    }
                    TintPreview(previewNode, ghostMat);
                }

                if (kind == "desk")
                {
                    var st = opName == "move" ? StudioLayout.SeatTier(d, itemId) : source.GetInt("tier", 0);
                    var ch = DrawMount("chair", st, pos, angle, modelParent);
                    TintPreview(ch, ghostMat);
                }

                if (a.ContainsKey("pc_tier"))
                {
                    var extras = a.GetDict("parts");
                    var pcPrev = DrawMount("pc", a.GetInt("pc_tier", 0), pos, angle, modelParent, extras.ContainsKey("monitor"));
                    TintPreview(pcPrev, ghostMat);
                    foreach (var ekv in extras)
                    {
                        if (ekv.Key == "chair") continue;
                        var eTier = 0;
                        if (ekv.Value != null) int.TryParse(ekv.Value.ToString(), out eTier);
                        var extraNode = DrawMount(ekv.Key, eTier, pos, angle, modelParent);
                        TintPreview(extraNode, ghostMat);
                    }
                }

                if (kind == "desk" && opName == "move")
                {
                    var hasDisplay = StudioLayout.Component(d, itemId, "monitor").Count > 0;
                    foreach (var rawPart in itemsDict.Values)
                    {
                        if (rawPart is not Dictionary<string, object> part) continue;
                        var pkind = part.GetString("kind", "");
                        if (!StudioLayout.MountedKind(pkind) || pkind == "chair" || part.GetString("desk", "") != itemId)
                            continue;
                        var extraNode = DrawMount(pkind, part.GetInt("tier", 0), pos, angle, modelParent, hasDisplay);
                        TintPreview(extraNode, ghostMat);
                    }
                }

                if (!valid)
                    TintPreview(rootModel, ghostMat);
                else
                    MarkExcludePick(rootModel);
            }

            if (opName == "room" || opName == "add_room" || opName == "resize_room" || opName == "remove_room")
                RoomWireframe(f, ghostMat, valid && opName != "remove_room", roomKind, roomDoorSide);
        }

        private void WideWindowGhost(List<object> edges, bool invalid, bool taken)
        {
            var lo = new Vector3(float.MaxValue, 0f, float.MaxValue);
            var hi = new Vector3(float.MinValue, 0f, float.MinValue);
            foreach (var raw in edges)
                foreach (var pt in FreeformWalls.EdgeEndpoints(raw.ToString()))
                {
                    var at = GroundUnity(pt);
                    lo = Vector3.Min(lo, at);
                    hi = Vector3.Max(hi, at);
                }
            var alongX = hi.x - lo.x >= hi.z - lo.z;
            OpeningGhost((lo + hi) * 0.5f, alongX, Mathf.Max(hi.x - lo.x, hi.z - lo.z), true, invalid, taken, "", edges.Count);
        }

        private void PreviewWallEdges(Dictionary<string, object> d, Dictionary<string, object> a, bool valid,
            List<object> edgeList, bool isRemove, bool isDoor, bool isWin)
        {
            if (edgeList == null || edgeList.Count == 0) return;
            var wallsD = d.GetDict("walls");
            foreach (var rawEk in edgeList)
            {
                var edgeKey = rawEk?.ToString() ?? "";
                if (string.IsNullOrEmpty(edgeKey)) continue;
                var pts = FreeformWalls.EdgeEndpoints(edgeKey);
                if (pts.Count != 2) continue;
                var wa = GroundUnity(pts[0]);
                var wb = GroundUnity(pts[1]);
                var mid = (wa + wb) * 0.5f;
                var horiz = Mathf.Abs(wa.x - wb.x) >= Mathf.Abs(wa.z - wb.z);
                var segLen = Mathf.Max(Mathf.Abs(wa.x - wb.x), Mathf.Abs(wa.z - wb.z));
                if (isWin || isDoor)
                {
                    OpeningGhost(mid, horiz, segLen, isWin, !valid, !a.GetBool(isWin ? "window" : "door", true), a.GetString("door_type", ""));
                    continue;
                }
                var hPrev = isRemove ? ShownHeight(edgeKey) + 0.02f : WallView.Height;
                var existingW = wallsD.GetDict(edgeKey);
                var prevWtype = a.GetString("type", a.GetString("wall_type", existingW.GetString("type", "")));
                var isOffice = a.GetString("kind", existingW.GetString("kind", "server")) == "office"
                    || prevWtype == "office_std" || prevWtype == "office_half_glass" || prevWtype == "office_glass";
                var tPrev = prevWtype == "office_glass" ? 0.036f : (isOffice ? 0.085f : 0.105f);
                var capTPrev = prevWtype == "office_glass" ? 0.085f : (isOffice ? 0.105f : 0.125f);

                var pColor = (!valid || isRemove) ? new Color(0.93f, 0.33f, 0.23f, 0.60f)
                    : isOffice ? new Color(0.95f, 0.75f, 0.32f, 0.58f)
                    : new Color(0.19f, 0.79f, 0.72f, 0.58f);

                var body = Box(mid + Vector3.up * (hPrev * 0.5f), WallBoxSize(horiz, segLen, hPrev, tPrev), pColor, Overlay.transform);
                var bmr = body.GetComponent<MeshRenderer>();
                bmr.sharedMaterial = GetTransparentMaterial(pColor, 0f, 0.25f);
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(body);

                var railC = (!valid || isRemove) ? Hex("#ff816d")
                    : isOffice ? Hex("#E3E6E8") : Hex("#5B8DC4");
                var rail = Box(mid + Vector3.up * (hPrev - 0.015f), WallBoxSize(horiz, segLen, 0.055f, capTPrev), railC, Overlay.transform);
                var rmr = rail.GetComponent<MeshRenderer>();
                rmr.sharedMaterial = GetOpaqueMaterial(railC, 0f, 0.35f);
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(rail);
            }
        }

        /// <summary>Height at which the wall on this edge is drawn right now.</summary>
        private float ShownHeight(string edgeKey)
        {
            foreach (var kv in _shellEdgeByRenderer)
                if (kv.Value == edgeKey && kv.Key != null && kv.Key.gameObject.activeInHierarchy && kv.Key.bounds.max.y > 0.5f)
                    return WallView.Height;
            return WallView.LowHeight;
        }

        /// <summary>Ghost of the window or door itself, in the place it will take in the wall.</summary>
        private void OpeningGhost(Vector3 at, bool alongX, float segLen, bool window, bool invalid, bool taken, string doorType, int panes = 1)
        {
            var node = NodeHelpers.CreateNode3D(window ? "WindowGhost" : "DoorGhost", Overlay.transform);
            node.transform.localPosition = at;
            node.transform.localRotation = Quaternion.AngleAxis(alongX ? 0f : 90f, Vector3.up);
            var bad = invalid || taken;
            var frameC = bad ? Hex("#E8503E") : Hex("#2F6FD0");
            var fillC = bad ? new Color(0.93f, 0.33f, 0.23f, 0.55f) : new Color(0.45f, 0.76f, 0.96f, 0.62f);
            if (!window && !bad)
            {
                fillC = doorType == "glass" ? fillC : Hex(FreeformWalls.DoorSpec(doorType).GetString("color", "#8B6B4A"));
                fillC.a = 0.85f;
            }
            const float depth = 0.16f, bar = 0.05f;
            var w = window ? WindowWidth(segLen) + 0.06f : 0.74f;
            var bottom = window ? (panes > 1 ? WallView.WideWindowBottom : WallView.WindowBottom) - 0.03f : 0f;
            var top = window ? (panes > 1 ? WallView.WideWindowTop : WallView.WindowTop) + 0.03f : WallView.DoorHeight + 0.04f;
            var h = top - bottom;
            var mid = (top + bottom) * 0.5f;

            void Part(Vector3 pos, Vector3 size, Color c)
            {
                var part = Box(pos, size, c, node.transform);
                var mr = part.GetComponent<MeshRenderer>();
                mr.sharedMaterial = c.a < 0.99f ? GetTransparentMaterial(c, 0f, 0.4f) : GetOpaqueMaterial(c, 0f, 0.35f);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(part);
            }

            Part(new Vector3(0f, mid, 0f), new Vector3(w - bar * 2f, h - bar * 2f, depth * 0.8f), fillC);
            Part(new Vector3(-w * 0.5f + bar * 0.5f, mid, 0f), new Vector3(bar, h, depth), frameC);
            Part(new Vector3(w * 0.5f - bar * 0.5f, mid, 0f), new Vector3(bar, h, depth), frameC);
            Part(new Vector3(0f, top - bar * 0.5f, 0f), new Vector3(w - bar * 2f, bar, depth), frameC);
            if (window)
            {
                Part(new Vector3(0f, bottom + bar * 0.5f, 0f), new Vector3(w - bar * 2f, bar, depth), frameC);
                for (var i = 1; i < Mathf.Max(2, panes); i++)
                    Part(new Vector3(-segLen * 0.5f + segLen * i / Mathf.Max(2, panes), mid, 0f), new Vector3(bar * 0.6f, h - bar * 2f, depth * 0.9f), frameC);
            }
            else Part(new Vector3(w * 0.5f - 0.13f, 0.95f, 0f), new Vector3(0.09f, 0.03f, depth * 1.2f), Hex("#E3E6E8"));
            // Mark on the floor, so that the spot is clear when the wall itself is lowered or missing.
            Part(new Vector3(0f, 0.03f, 0f), new Vector3(segLen, 0.02f, 0.22f), frameC);
        }

        private void RoomWireframe(CoreRect2i room, Material tint, bool valid, string kind = "server", string doorSide = "north")
        {
            if (!room.HasArea()) return;
            var side = StudioLayout.DOOR_SIDES.Contains(doorSide) ? doorSide : "north";
            var edge = !valid ? Hex("#ff816d") : (kind == "office" ? Hex("#f2c572") : Hex("#69edd3"));
            const float h = 0.48f;
            var railMat = GetOpaqueMaterial(edge, 0f, 0.35f);

            foreach (var run in StudioNavigation.WallRuns(room, null, side))
            {
                if (run.Count < 2) continue;
                var a = ToUnity((SysVector3)run[0]);
                var b = ToUnity((SysVector3)run[1]);
                var span = new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), Mathf.Abs(b.z - a.z));
                if (span.magnitude < 0.025f) continue;
                var mid = (a + b) * 0.5f;

                var body = Box(mid + Vector3.up * (h * 0.5f), span + new Vector3(0.05f, h, 0.05f), edge, Overlay.transform);
                var bmr = body.GetComponent<MeshRenderer>();
                bmr.sharedMaterial = tint;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(body);

                var rail = Box(mid + Vector3.up * h, span + new Vector3(0.055f, 0.025f, 0.055f), edge, Overlay.transform);
                var rmr = rail.GetComponent<MeshRenderer>();
                rmr.sharedMaterial = railMat;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(rail);
            }

            var doorCell = StudioLayout.DoorForSide(room, side);
            var door = GroundUnity(doorCell.X, doorCell.Y);
            var width = CellSize();
            var accent = valid ? (kind == "office" ? Hex("#ffe3a8") : Hex("#f0c88b")) : edge;
            var accentMat = GetOpaqueMaterial(accent, 0f, 0.35f);
            var (doorPos, yaw) = DoorTransform(door, width, side);
            var doorPrev = NodeHelpers.CreateNode3D("DoorPreview", Overlay.transform);
            doorPrev.transform.localPosition = doorPos;
            doorPrev.transform.localRotation = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up);

            foreach (var x in new[] { -width * 0.5f, width * 0.5f })
            {
                var post = Box(new Vector3(x, 0.42f, 0f), new Vector3(0.06f, 0.84f, 0.085f), accent, doorPrev.transform);
                post.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
                post.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(post);
            }
            var top = Box(new Vector3(0f, 0.84f, 0f), new Vector3(width + 0.06f, 0.06f, 0.085f), accent, doorPrev.transform);
            top.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
            top.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(top);

            var thresh = Box(new Vector3(0f, 0.046f, 0f), new Vector3(width - 0.10f, 0.018f, 0.23f), accent, doorPrev.transform);
            thresh.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
            thresh.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkExcludePick(thresh);
        }

        public void PreviewArea(Dictionary<string, object> d, Dictionary<string, object> command, Dictionary<string, object> report)
        {
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (GridLines != null) GridLines.SetActive(!isEmptyLot);
            if (OfficeGrid != null)
            {
                OfficeGrid.SetActive(!isEmptyLot && (d.GetInt("scope", 0) == 1 || d.GetBool("open_floor", false)));
                if (OfficeGrid.activeSelf) SyncGrid(d);
            }

            var signature = $"area:{JsonHelper.Stringify(command)}|{report.GetString("reason", "")}|{JsonHelper.Stringify(report.GetList("candidates"))}";
            if (signature == GhostKey) return;
            GhostKey = signature;
            ClearChildren(Overlay);

            var spec = report.GetDict("spec");
            var goodColor = new Color(0.26f, 0.92f, 0.63f, 0.66f);
            var badColor = new Color(1f, 0.34f, 0.27f, 0.74f);
            var goodMat = GetTransparentMaterial(goodColor, 0f, 0.07f, true, new Color(0.03f, 0.12f, 0.07f) * 0.45f);
            var badMat = GetTransparentMaterial(badColor, 0f, 0.07f, true, new Color(0.19f, 0.03f, 0.03f) * 0.45f);
            var cs = CellSize();

            var op = command.GetString("op", "");
            if (op == "copy_bp")
            {
                var a = command.GetList("from");
                var b = command.GetList("to");
                var ax = a.Count >= 2 ? Convert.ToInt32(a[0]) : 0;
                var ay = a.Count >= 2 ? Convert.ToInt32(a[1]) : 0;
                var bx = b.Count >= 2 ? Convert.ToInt32(b[0]) : 0;
                var by = b.Count >= 2 ? Convert.ToInt32(b[1]) : 0;
                var loX = Math.Min(ax, bx);
                var loY = Math.Min(ay, by);
                var szX = Math.Max(ax, bx) - loX + 1;
                var szY = Math.Max(ay, by) - loY + 1;
                var selColor = new Color(0.28f, 0.65f, 0.98f, 0.48f);
                var selMat = GetTransparentMaterial(selColor, 0f, 0.07f, true, new Color(0.04f, 0.10f, 0.18f));
                var cpos = GroundUnity(loX + szX * 0.5f, loY + szY * 0.5f);
                var slab = Box(cpos + Vector3.up * 0.048f, new Vector3(szX * cs, 0.018f, szY * cs), selColor, Overlay.transform);
                var smr = slab.GetComponent<MeshRenderer>();
                smr.sharedMaterial = selMat;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                MarkExcludePick(slab);
                return;
            }

            var candidates = report.GetList("candidates");
            var allSpatialOk = true;
            foreach (var rawSpot in candidates)
            {
                if (rawSpot is Dictionary<string, object> sp && sp.GetString("reason", "") != "")
                {
                    allSpatialOk = false;
                    break;
                }
            }

            var isBlueprint = op == "place_blueprint";
            var reportReason = report.GetString("reason", "");

            foreach (var rawSpot in candidates)
            {
                if (rawSpot is not Dictionary<string, object> spot) continue;
                var ghost = NodeHelpers.CreateNode3D("AreaGhost", Overlay.transform);
                var invalid = spot.GetString("reason", "") != "" || (allSpatialOk && reportReason != "");
                var tintMat = invalid ? badMat : goodMat;
                var tintColor = invalid ? badColor : goodColor;
                var skind = isBlueprint ? spot.GetString("kind", "desk") : "desk";
                var rotInt = spot.GetInt("rot", 0);
                var item = new Dictionary<string, object>
                {
                    ["kind"] = skind,
                    ["pos"] = spot.GetList("pos"),
                    ["rot"] = rotInt,
                };
                var fp = StudioLayout.Footprint(item);
                var at = Center(item);
                var angle = rotInt * Mathf.PI * 0.5f;

                var slab = Box(at + Vector3.up * 0.044f, new Vector3(fp.Size.X * cs, 0.016f, fp.Size.Y * cs), tintColor, ghost.transform);
                var smr = slab.GetComponent<MeshRenderer>();
                smr.sharedMaterial = tintMat;
                smr.shadowCastingMode = ShadowCastingMode.Off;

                if (skind == "desk")
                {
                    var dtier = isBlueprint ? spot.GetInt("tier", 0) : spec.GetInt("tier", 0);
                    var ptier = isBlueprint ? spot.GetInt("pc_tier", 0) : spec.GetInt("pc_tier", 0);
                    var extras = isBlueprint ? spot.GetDict("parts") : spec.GetDict("parts");
                    Equipment("desk", dtier, at, angle, ghost.transform);
                    DrawMount("chair", dtier, at, angle, ghost.transform);
                    DrawMount("pc", ptier, at, angle, ghost.transform, extras.ContainsKey("monitor"));
                    foreach (var ekv in extras)
                    {
                        if (ekv.Key == "chair") continue;
                        var eTier = 0;
                        if (ekv.Value != null) int.TryParse(ekv.Value.ToString(), out eTier);
                        DrawMount(ekv.Key, eTier, at, angle, ghost.transform);
                    }
                }
                else
                {
                    Equipment(skind, spot.GetInt("tier", 0), at, angle, ghost.transform);
                }

                TintPreview(ghost, tintMat);
            }
        }

        public string Pick(Ray ray)
        {
            var hit = PickItem(ray, false);
            return hit.GetString("id", "");
        }

        private static bool RayIntersectsLocalMeshBounds(Renderer renderer, Ray worldRay, out float worldDist)
        {
            worldDist = float.PositiveInfinity;
            var mf = renderer.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var w2l = renderer.transform.worldToLocalMatrix;
                var localRay = new Ray(w2l.MultiplyPoint3x4(worldRay.origin), w2l.MultiplyVector(worldRay.direction));
                if (!mf.sharedMesh.bounds.IntersectRay(localRay, out var localT) || localT < 0f)
                    return false;
                var hitWorld = renderer.transform.localToWorldMatrix.MultiplyPoint3x4(localRay.origin + localRay.direction * localT);
                worldDist = Vector3.Distance(worldRay.origin, hitWorld);
                return true;
            }
            if (renderer.bounds.IntersectRay(worldRay, out var bDist))
            {
                worldDist = bDist;
                return true;
            }
            return false;
        }

        private bool TryPreciseMeshHit(Renderer renderer, Ray worldRay, out float worldDist)
        {
            worldDist = float.PositiveInfinity;
            var mf = renderer.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) return false;

            if (!RayIntersectsLocalMeshBounds(renderer, worldRay, out var boundsDist))
                return false;

            if (!mesh.isReadable || mesh.vertexCount > 10000)
            {
                worldDist = boundsDist;
                return true;
            }

            if (!_pickFacesCache.TryGetValue(mesh, out var faces))
            {
                var tris = mesh.triangles;
                var verts = mesh.vertices;
                if (tris == null || verts == null || tris.Length > 30000)
                {
                    faces = Array.Empty<Vector3>();
                }
                else
                {
                    faces = new Vector3[tris.Length];
                    for (var i = 0; i < tris.Length; i++)
                        faces[i] = verts[tris[i]];
                }
                _pickFacesCache[mesh] = faces;
            }

            if (faces.Length < 3)
            {
                worldDist = boundsDist;
                return true;
            }

            var w2l = renderer.transform.worldToLocalMatrix;
            var l2w = renderer.transform.localToWorldMatrix;
            var orig = w2l.MultiplyPoint3x4(worldRay.origin);
            var dir = w2l.MultiplyVector(worldRay.direction);
            var hitAny = false;

            for (var j = 0; j + 2 < faces.Length; j += 3)
            {
                if (!RayIntersectsTriangle(orig, dir, faces[j], faces[j + 1], faces[j + 2], out var localHit))
                    continue;
                var d = Vector3.Distance(worldRay.origin, l2w.MultiplyPoint3x4(localHit));
                if (d < worldDist)
                {
                    worldDist = d;
                    hitAny = true;
                }
            }
            return hitAny;
        }

        private static bool RayIntersectsTriangle(Vector3 orig, Vector3 dir, Vector3 v0, Vector3 v1, Vector3 v2, out Vector3 hitPoint)
        {
            hitPoint = default;
            var e1 = v1 - v0;
            var e2 = v2 - v0;
            var pvec = Vector3.Cross(dir, e2);
            var det = Vector3.Dot(e1, pvec);
            if (Mathf.Abs(det) < 1e-6f) return false;
            var invDet = 1f / det;
            var tvec = orig - v0;
            var u = Vector3.Dot(tvec, pvec) * invDet;
            if (u < 0f || u > 1f) return false;
            var qvec = Vector3.Cross(tvec, e1);
            var v = Vector3.Dot(dir, qvec) * invDet;
            if (v < 0f || u + v > 1f) return false;
            var t = Vector3.Dot(e2, qvec) * invDet;
            if (t < 0f) return false;
            hitPoint = orig + dir * t;
            return true;
        }

        private Dictionary<string, object> PickItem(Ray ray, bool withKeepsakes)
        {
            var first = float.PositiveInfinity;
            var chosen = "";
            foreach (var kv in Objects)
            {
                var id = kv.Key;
                var root = kv.Value;
                if (root == null || !root.activeInHierarchy) continue;
                var precise = _preciseMeshPickItems.Contains(id);
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (_excludePickRenderers.Contains(r)) continue;

                    float dist;
                    if (precise)
                    {
                        if (!TryPreciseMeshHit(r, ray, out dist)) continue;
                    }
                    else
                    {
                        if (!RayIntersectsLocalMeshBounds(r, ray, out dist)) continue;
                    }

                    if (dist < first)
                    {
                        first = dist;
                        chosen = id;
                    }
                }
            }

            if (string.IsNullOrEmpty(chosen)) return new Dictionary<string, object>();
            var itemKind = Previous.TryGetValue(chosen, out var rawItem) && rawItem is Dictionary<string, object> itemD
                ? itemD.GetString("kind", "")
                : "";
            return new Dictionary<string, object>
            {
                ["kind"] = "item",
                ["id"] = chosen,
                ["item_kind"] = itemKind,
                ["distance"] = first,
            };
        }

        private static float PersonDistance(GameObject actor, Ray ray, float limit)
        {
            var nearest = limit;
            var hitSkinned = false;
            foreach (var r in actor.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                hitSkinned = true;
                if (r.bounds.IntersectRay(ray, out var dist) && dist < nearest)
                    nearest = dist;
            }
            if (!hitSkinned)
            {
                var bounds = new Bounds(actor.transform.position + Vector3.up * 0.9f, new Vector3(0.55f, 1.8f, 0.55f));
                if (bounds.IntersectRay(ray, out var dist) && dist < nearest)
                    nearest = dist;
            }
            return nearest;
        }

        /// <summary>The wall under the ray: the point hit and the direction from the wall towards the viewer.</summary>
        public bool PickWall(Ray ray, out Vector3 point, out Vector3 facing)
        {
            point = facing = Vector3.zero;
            var best = float.PositiveInfinity;
            foreach (var piece in Walls.Pieces)
            {
                var node = piece.Lowered ? piece.Low : piece.Tall;
                if (node == null) continue;
                foreach (var r in node.GetComponentsInChildren<Renderer>(false))
                {
                    if (!RayIntersectsLocalMeshBounds(r, ray, out var dist) || dist >= best) continue;
                    best = dist;
                    facing = piece.AlongX
                        ? new Vector3(0f, 0f, ray.direction.z > 0f ? -1f : 1f)
                        : new Vector3(ray.direction.x > 0f ? -1f : 1f, 0f, 0f);
                }
            }
            if (float.IsPositiveInfinity(best)) return false;
            point = ray.GetPoint(best);
            point.y = 0f;
            return true;
        }

        /// <summary>
        /// Typed 3D subject raycast used by Menu080.ClickStudio.
        /// Returns empty dictionary on miss/floor, or typed hit:
        /// - Employee: { kind="worker", id=workerId, distance }
        /// - Desk/Fixture/Equipment: { kind="item", id=itemId, item_kind=kind, distance }
        /// - Freeform wall/door/window: { kind="wall", id=edgeKey, edge=edgeKey, room_id=roomId, distance }
        /// - Room perimeter wall/door: { kind="room", id=roomId, room_id=roomId, distance }
        /// </summary>
        public Dictionary<string, object> PickSubject(Ray ray, OfficeCrew crew)
        {
            var subject = PickItem(ray, true);
            var closest = subject.Count > 0 ? (float)subject.GetDouble("distance", double.PositiveInfinity) : float.PositiveInfinity;

            if (crew != null && crew.gameObject.activeInHierarchy)
            {
                var count = Mathf.Min(crew.People.Count, crew.Members.Count);
                for (var i = 0; i < count; i++)
                {
                    var id = crew.Members[i].GetString("id", "");
                    var actor = crew.People[i];
                    if (string.IsNullOrEmpty(id) || actor == null || !actor.activeInHierarchy) continue;
                    var dist = PersonDistance(actor, ray, closest);
                    if (dist < closest)
                    {
                        closest = dist;
                        subject = new Dictionary<string, object>
                        {
                            ["kind"] = "worker",
                            ["id"] = id,
                            ["distance"] = dist,
                        };
                    }
                }
            }

            if (Shell != null)
            {
                var wallMountedItem = subject.Count > 0
                    && subject.GetString("kind", "") == "item"
                    && Previous.TryGetValue(subject.GetString("id", ""), out var prevObj)
                    && prevObj is Dictionary<string, object> prevDict
                    && StudioLayout.WallHung(prevDict);

                var bestShellDist = float.PositiveInfinity;
                Renderer bestShellRenderer = null;

                foreach (var r in Shell.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (_excludePickRenderers.Contains(r)) continue;

                    if (!RayIntersectsLocalMeshBounds(r, ray, out var hitDist)) continue;
                    if (hitDist < closest)
                    {
                        if (wallMountedItem && (closest - hitDist) < 0.40f
                            && _shellStyleRoles.TryGetValue(r, out var role)
                            && (role == "room_wall" || role == "room_wall_cap" || role == "office_room_wall" || role == "office_room_cap"))
                        {
                            continue;
                        }
                        if (hitDist < bestShellDist)
                        {
                            bestShellDist = hitDist;
                            bestShellRenderer = r;
                        }
                    }
                }

                if (bestShellRenderer != null)
                {
                    if (_shellFloorRenderers.Contains(bestShellRenderer))
                        return new Dictionary<string, object>();

                    _shellRoomByRenderer.TryGetValue(bestShellRenderer, out var roomId);
                    if (_shellEdgeByRenderer.TryGetValue(bestShellRenderer, out var edgeKey) && !string.IsNullOrEmpty(edgeKey))
                    {
                        return new Dictionary<string, object>
                        {
                            ["kind"] = "wall",
                            ["id"] = edgeKey,
                            ["edge"] = edgeKey,
                            ["room_id"] = roomId ?? "",
                            ["distance"] = bestShellDist,
                        };
                    }
                    if (!string.IsNullOrEmpty(roomId))
                    {
                        return new Dictionary<string, object>
                        {
                            ["kind"] = "room",
                            ["id"] = roomId,
                            ["room_id"] = roomId,
                            ["distance"] = bestShellDist,
                        };
                    }
                    return new Dictionary<string, object>();
                }
            }

            return subject;
        }

        public void PlayPlaceJuice(Vector3 worldPos, GameObject targetNode = null)
        {
            if (Application.isBatchMode) return;
            if (targetNode != null && gameObject.activeInHierarchy)
                StartCoroutine(PlaceJuiceRoutine(worldPos, targetNode));
        }

        private System.Collections.IEnumerator PlaceJuiceRoutine(Vector3 worldPos, GameObject targetNode)
        {
            var pivot = new Vector3(worldPos.x, 0f, worldPos.z);
            var elapsed = 0f;
            const float dur = 0.22f;
            while (elapsed < dur && targetNode != null)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / dur);
                var s = t < 0.45f
                    ? Vector3.Lerp(new Vector3(1.13f, 0.78f, 1.13f), new Vector3(0.95f, 1.07f, 0.95f), t / 0.45f)
                    : Vector3.Lerp(new Vector3(0.95f, 1.07f, 0.95f), Vector3.one, (t - 0.45f) / 0.55f);
                targetNode.transform.localScale = s;
                targetNode.transform.localPosition = Vector3.Scale(pivot, Vector3.one - s);
                yield return null;
            }
            if (targetNode != null)
            {
                targetNode.transform.localScale = Vector3.one;
                targetNode.transform.localPosition = Vector3.zero;
            }
        }
    }
}
