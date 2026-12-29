using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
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
        public Shift Sim;
        public OfficeCourtyard Courtyard;
        public OfficeCrew Crew;

        public GameObject Shell;
        public GameObject Placed;
        public GameObject Overlay;
        public GameObject GridLines;
        public GameObject OfficeGrid;
        public GameObject FloorTiledRoot;
        public GameObject FloorSeamNode;
        public GameObject FloorTilesRoot;
        public GameObject HeatmapNode;
        public GameObject Marker;
        public GameObject Chair;
        public GameObject Leaf;

        public Dictionary<string, GameObject> Objects = new Dictionary<string, GameObject>();
        public List<(string id, GameObject node, Vector3 basePos)> Vents = new List<(string, GameObject, Vector3)>();
        public List<(string id, GameObject node)> Lamps = new List<(string, GameObject)>();
        public List<(string id, GameObject node, string tag, Vector3 basePos)> OwnedIndicators = new List<(string, GameObject, string, Vector3)>();
        public List<(GameObject leaf, Vector3 doorAt)> RoomLeaves = new List<(GameObject, Vector3)>();
        public Dictionary<string, (GameObject node, string kind, int tier, string deskId)> DisplayNodes =
            new Dictionary<string, (GameObject, string, int, string)>();
        public Dictionary<string, GameObject> RackLenses = new Dictionary<string, GameObject>();
        public Dictionary<string, Dictionary<string, object>> LiveRacks = new Dictionary<string, Dictionary<string, object>>();
        public Dictionary<string, string> LiveDisplays = new Dictionary<string, string>();
        public Dictionary<string, GameObject> ModularRackMounts = new Dictionary<string, GameObject>();
        public Dictionary<string, GameObject> PersonalNodes = new Dictionary<string, GameObject>();

        public StudioHardware Hardware = new StudioHardware();
        public Dictionary<string, object> Previous = new Dictionary<string, object>();
        public string StructureKey = "";
        public string FixtureSignature = "";
        public string ModularRackSig = "";
        public string GridScope = "";
        public string FloorTilesSig = "";
        public string GhostKey = "";
        public bool HeatmapEnabled;
        public Vector3 DoorAt = Vector3.zero;
        public bool OutletOn;
        public bool OutletFault;

        public Dictionary<string, object> ActiveFloorOpt = new Dictionary<string, object>();
        public Dictionary<string, object> ActiveWallOpt = new Dictionary<string, object>();

        private readonly Dictionary<string, Texture2D> _floorTextures = new Dictionary<string, Texture2D>();
        private readonly List<(GameObject node, int col, int row)> _baseTiles = new List<(GameObject, int, int)>();
        private readonly Dictionary<string, (GameObject root, GameObject beacon, List<GameObject> puffs, bool active, bool fault)> _rackAlerts =
            new Dictionary<string, (GameObject, GameObject, List<GameObject>, bool, bool)>();
        private float _nextHardwareSampleTime;
        private float _nextHeatmapSampleTime;
        private int _personalRevision = -1;
        private string _personalWindow = "";
        private Dictionary<string, object> _personalLayout;

        private static Color Hex(string html)
        {
            var s = html.StartsWith("#") ? html : "#" + html;
            return ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.white;
        }

        private static Vector3 ToUnity(SysVector3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Vector3 GroundUnity(float x, float z) => ToUnity(StudioLayout.Ground(new System.Numerics.Vector2(x, z)));

        private static void ClearChildren(GameObject parent)
        {
            if (parent == null) return;
            for (var i = parent.transform.childCount - 1; i >= 0; i--)
                Destroy(parent.transform.GetChild(i).gameObject);
        }

        private GameObject House(string name) => NodeHelpers.CreateNode3D(name, transform);

        public GameObject Box(Vector3 pos, Vector3 size, Color color, Transform parent = null)
        {
            var go = NodeHelpers.CreateBox("Box", size, color, parent ?? transform);
            go.transform.localPosition = pos;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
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
            if (col != null) Destroy(col);
            go.GetComponent<MeshRenderer>().sharedMaterial = NodeHelpers.CreateStandardMaterial(color);
            return go;
        }

        public bool AddAsset(string assetName, Vector3 pos, float heightMeters, float yawRad, Transform parent)
        {
            var mesh = Resources.Load<Mesh>($"ekipman/{assetName}");
            if (mesh != null)
            {
                var go = new GameObject(assetName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.AngleAxis(yawRad * Mathf.Rad2Deg, Vector3.up);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = NodeHelpers.CreateStandardMaterial(StudioHardware.Silver, 0.25f, 0.55f);
                return true;
            }
            var fallback = Box(pos + Vector3.up * (heightMeters * 0.5f), new Vector3(0.45f, Mathf.Max(0.05f, heightMeters), 0.45f), StudioHardware.Slate, parent);
            fallback.name = assetName;
            fallback.transform.localRotation = Quaternion.AngleAxis(yawRad * Mathf.Rad2Deg, Vector3.up);
            return true;
        }

        public void RegisterOwnedClimateStatus(GameObject node)
        {
            OwnedIndicators.Add(("office_cooler", node, "OwnedClimateStatus", node.transform.localPosition));
        }

        public void RegisterOwnedAirflow(GameObject node)
        {
            OwnedIndicators.Add(("office_cooler", node, "OwnedAirflow", node.transform.localPosition));
        }

        public void RegisterOwnedHostStatus(GameObject node)
        {
            OwnedIndicators.Add(("annex_rack", node, "OwnedHostStatus", node.transform.localPosition));
        }

        public void Setup(Shift sim, OfficeCourtyard courtyard = null, OfficeCrew crew = null)
        {
            Sim = sim;
            Courtyard = courtyard;
            Crew = crew;
            for (var tier = 0; tier < 3; tier++)
            {
                Hardware.Model("pc", tier);
                Hardware.Model("desk", tier);
                Hardware.Model("chair", tier);
            }
            Hardware.Model("rack", 0);
            Hardware.Model("ac", 0);
            Hardware.Model("coffee", 0);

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
            }
            for (var j = 0; j <= bound.Size.Y; j++)
            {
                var at = GroundUnity(0f, j).z;
                var glz = Box(new Vector3((xEnd + start.x) * 0.5f, 0.040f, at), new Vector3(xEnd - start.x, 0.004f, 0.016f), Hex("#528491"), GridLines.transform);
                glz.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            GridLines.SetActive(false);
        }

        private Texture2D FloorTextureFor(string fid)
        {
            if (_floorTextures.TryGetValue(fid, out var cached)) return cached;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            uint seed = (uint)(Math.Abs(fid.GetHashCode()) % 100000 + 137);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    unchecked { seed = seed * 1664525u + 1013904223u; }
                    var n = ((seed >> 16) & 0xff) / 255f;
                    var v = 1f;
                    switch (fid)
                    {
                        case "wood":
                            var plank = (y % 16 == 0) ? 0.92f : 1f;
                            var grain = Mathf.Sin(x * 0.22f + Mathf.Sin(y * 0.35f) * 1.6f) * 0.045f;
                            v = Mathf.Clamp((0.94f + grain + (n - 0.5f) * 0.04f) * plank, 0.78f, 1f);
                            break;
                        case "tech_tile":
                        case "concrete":
                            var seam = (x == 0 || y == 0 || x == size - 1 || y == size - 1) ? 0.88f : 1f;
                            v = Mathf.Clamp((0.95f + (n - 0.5f) * 0.06f) * seam, 0.80f, 1f);
                            break;
                        case "acoustic_carpet":
                        case "carpet":
                            var weave = ((x + y) % 2 == 0) ? 0.035f : -0.035f;
                            v = Mathf.Clamp(0.92f + weave + (n - 0.5f) * 0.07f, 0.78f, 1f);
                            break;
                        case "stone_path":
                        case "stone":
                            var mottling = Mathf.Sin(x * 0.18f) * Mathf.Cos(y * 0.19f) * 0.05f;
                            var border = (x <= 1 || y <= 1) ? 0.90f : 1f;
                            v = Mathf.Clamp((0.93f + mottling + (n - 0.5f) * 0.06f) * border, 0.78f, 1f);
                            break;
                        case "marble":
                            var vein = Mathf.Abs(Mathf.Sin((x * 0.11f + y * 0.14f) + Mathf.Sin(x * 0.08f) * 1.5f));
                            v = Mathf.Clamp(0.97f + (vein < 0.12f ? -0.09f : 0f) + (n - 0.5f) * 0.025f, 0.82f, 1f);
                            break;
                        default:
                            v = Mathf.Clamp(0.95f + (n - 0.5f) * 0.05f, 0.82f, 1f);
                            break;
                    }
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }
            tex.Apply(true, false);
            _floorTextures[fid] = tex;
            return tex;
        }

        private static (float rough, float metal) FloorMaterialParams(string fid)
        {
            switch (fid)
            {
                case "wood": return (0.62f, 0.02f);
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
            var colors = new[] { Hex("#566577"), Hex("#596a7d"), Hex("#546476") };
            var b = StudioLayout.Bounds();
            for (var j = 0; j < b.Size.Y; j++)
            {
                for (var i = 0; i < b.Size.X; i++)
                {
                    var at = GroundUnity(i + 0.5f, j + 0.5f);
                    at.y = -0.030f;
                    var tile = Box(at, new Vector3(0.592f, 0.060f, 0.592f), colors[(i * 7 + j * 3 + i * j) % 3], FloorTiledRoot.transform);
                    _baseTiles.Add((tile, i, j));
                }
            }
            FloorSeamNode = Box(new Vector3(0.15f, -0.040f, 3.00f), new Vector3(6.90f, 0.040f, 0.06f), Hex("#5e6d70"), transform);
            FloorSeamNode.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        public void SyncPlayerFloors(Dictionary<string, object> d)
        {
            var rawFloors = d.GetDict("floors");
            var sig = string.Join(";", rawFloors.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}"));
            if (sig == FloorTilesSig) return;
            FloorTilesSig = sig;
            if (FloorTilesRoot == null) FloorTilesRoot = House("FloorTilesRoot");
            ClearChildren(FloorTilesRoot);
            if (rawFloors.Count == 0) return;
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
            foreach (var kv in rawFloors.OrderBy(k => k.Key))
            {
                var fid = kv.Value?.ToString() ?? "";
                var sp = FloorTiles.Spec(fid);
                if (sp.Count == 0) continue;
                var c = FloorTiles.ParseKey(kv.Key);
                if (c.X == -9999) continue;
                var alt = ((c.X + c.Y) % 2) != 0;
                var hex = alt ? sp.GetString("alt_color", sp.GetString("color", "#9E9B92")) : sp.GetString("color", "#9E9B92");
                var mp = FloorMaterialParams(fid);
                var pt = GroundUnity(c.X + 0.5f, c.Y + 0.5f);
                pt.y = 0.004f;
                var tile = Box(pt, new Vector3(cs - 0.004f, 0.008f, cs - 0.004f), Hex(hex), FloorTilesRoot.transform);
                var r = tile.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                var mat = r.material;
                mat.mainTexture = FloorTextureFor(fid);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - mp.rough));
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", mp.metal);
            }
        }

        private Color RoomWallColor() => ActiveWallOpt.Count == 0 ? Hex("#516c78") : Hex(ActiveWallOpt.GetString("room_wall", "#516c78"));
        private Color OfficeRoomWallColor()
        {
            if (ActiveWallOpt.Count == 0) return Hex("#c4a882");
            return Color.Lerp(Hex(ActiveWallOpt.GetString("side_color", "#cbb99e")), Hex("#c4a882"), 0.35f);
        }

        public void ApplyStyle(Dictionary<string, object> floorOpt, Dictionary<string, object> wallOpt)
        {
            ActiveFloorOpt = floorOpt ?? new Dictionary<string, object>();
            ActiveWallOpt = wallOpt ?? new Dictionary<string, object>();
            var tColors = ActiveFloorOpt.GetList("tile_colors");
            if (tColors.Count == 0) tColors = new List<object> { "#566577", "#596a7d", "#546476" };
            var rough = (float)ActiveFloorOpt.GetDouble("tile_roughness", 0.88);
            var tex = FloorTextureFor(ActiveFloorOpt.GetString("id", "wood"));
            foreach (var entry in _baseTiles)
            {
                if (entry.node == null) continue;
                var r = entry.node.GetComponent<MeshRenderer>();
                var cIdx = (entry.col * 7 + entry.row * 3 + entry.col * entry.row) % tColors.Count;
                r.material.color = Hex(tColors[cIdx]?.ToString() ?? "#566577");
                r.material.mainTexture = tex;
                if (r.material.HasProperty("_Smoothness")) r.material.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough));
            }
            if (Shell != null)
            {
                var rw = RoomWallColor();
                var ow = OfficeRoomWallColor();
                foreach (var r in Shell.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.gameObject.name == "room_wall") r.material.color = rw;
                    else if (r.gameObject.name == "office_room_wall") r.material.color = ow;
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
            bounds = new SaaSGame.Core.Rect2i(minX, minY, maxX - minX, maxY - minY);
            for (var y = bounds.Position.Y; y < bounds.End.Y; y++)
            {
                for (var x = bounds.Position.X; x < bounds.End.X; x++)
                {
                    var c = new CoreV2Int(x, y);
                    if (!StudioLayout.WorkFloor(d, c)) continue;
                    var pt = GroundUnity(x + 0.5f, y + 0.5f);
                    pt.y = 0.042f;
                    var line = Box(pt, new Vector3(0.58f, 0.002f, 0.58f), Hex("#627d89"), OfficeGrid.transform);
                    line.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static Vector3 WallBoxSize(bool horiz, float segLen, float h, float thick)
            => horiz ? new Vector3(segLen, h, thick) : new Vector3(thick, h, segLen);

        private void WallSeg(Vector3 a, Vector3 b, float h, Color c, string mountedItem = "", string kind = "server", string wallType = "")
        {
            if (Vector3.Distance(a, b) < 0.025f) return;
            var dx = Mathf.Abs(a.x - b.x);
            var dz = Mathf.Abs(a.z - b.z);
            var horiz = dx >= dz;
            var segLen = Mathf.Max(dx, dz);
            var center = (a + b) * 0.5f;

            var thick = (wallType == "office_glass") ? 0.036f : (kind == "office" || wallType.StartsWith("office_")) ? 0.085f : 0.105f;
            var capColor = (kind == "office" || wallType == "office_std") ? Hex("#C49354") : wallType == "office_glass" ? Hex("#36414C") : Hex("#2EA4DC");
            var body = Box(center + Vector3.up * (h * 0.5f), WallBoxSize(horiz, segLen, h, thick), c, Shell.transform);
            body.name = kind == "office" ? "office_room_wall" : "room_wall";
            if (wallType == "office_glass")
            {
                var mat = body.GetComponent<MeshRenderer>().material;
                mat.color = new Color(0.66f, 0.80f, 0.85f, 0.34f);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                body.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var cap = Box(center + Vector3.up * (h - 0.015f), WallBoxSize(horiz, segLen, 0.055f, thick + 0.02f), capColor, Shell.transform);
            cap.name = kind == "office" ? "office_room_cap" : "room_wall_cap";
        }

        private void DrawSingleRoom(Dictionary<string, object> rm, bool full)
        {
            var room = StudioLayout.Rect(rm.GetList("rect"));
            if (!room.HasArea()) return;
            var kind = rm.GetString("kind", "server");
            var side = StudioLayout.RoomDoorSide(rm);
            var dc = StudioLayout.RoomDoor(rm);
            var color = kind == "office" ? OfficeRoomWallColor() : RoomWallColor();
            var wallH = full ? 2.15f : 1.65f;
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);

            var floorCenter = GroundUnity(room.Position.X + room.Size.X * 0.5f, room.Position.Y + room.Size.Y * 0.5f);
            var floorColor = kind == "server" ? Hex("#5E748A") : Hex("#D1C4B2");
            var slab = Box(floorCenter + Vector3.up * 0.010f, new Vector3(room.Size.X * cs - 0.14f, 0.020f, room.Size.Y * cs - 0.14f), floorColor, Shell.transform);
            slab.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            foreach (var run in StudioNavigation.WallRuns(room, dc, side))
            {
                if (run.Count < 2) continue;
                var a = ToUnity((SysVector3)run[0]);
                var b = ToUnity((SysVector3)run[1]);
                WallSeg(a, b, wallH, color, "", kind);
            }

            var doorPos = GroundUnity(dc.X, dc.Y);
            var (pos, yaw) = DoorTransform(doorPos, cs, side);
            var doorFrame = NodeHelpers.CreateNode3D("DoorFrame", Shell.transform);
            doorFrame.transform.localPosition = pos;
            doorFrame.transform.localRotation = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up);
            var curLeaf = NodeHelpers.CreateNode3D("DoorLeaf", doorFrame.transform);
            var leafH = full ? 1.79f : 1.29f;
            Box(new Vector3(0.32f, leafH * 0.5f, 0f), new Vector3(0.65f, leafH, 0.042f), kind == "office" ? Hex("#a67c52") : Hex("#467e81"), curLeaf.transform);
            RoomLeaves.Add((curLeaf, pos));
            if (Leaf == null) { Leaf = curLeaf; DoorAt = pos; }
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

        private void DrawFreeformWalls(Dictionary<string, object> d, bool full)
        {
            var walls = d.GetDict("walls");
            if (walls.Count == 0) return;
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
            var wallH = full ? 2.15f : 1.65f;
            foreach (var frm in FreeformWalls.DetectRooms(d, typeof(StudioLayout)))
            {
                var fkind = frm.GetString("kind", "server");
                var floorColor = fkind == "server" ? Hex("#5E748A") : Hex("#D1C4B2");
                foreach (var rawC in frm.GetList("cells"))
                {
                    if (rawC is not CoreV2Int c) continue;
                    if (FloorTiles.FloorAt(d, c) != "") continue;
                    var fc = GroundUnity(c.X + 0.5f, c.Y + 0.5f);
                    var slab = Box(fc + Vector3.up * 0.010f, new Vector3(cs, 0.020f, cs), floorColor, Shell.transform);
                    slab.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            foreach (var kv in walls.OrderBy(k => k.Key))
            {
                if (kv.Value is not Dictionary<string, object> w) continue;
                var pts = FreeformWalls.EdgeEndpoints(kv.Key);
                if (pts.Count != 2) continue;
                var a = GroundUnity(pts[0].X, pts[0].Y);
                var b = GroundUnity(pts[1].X, pts[1].Y);
                var wtype = FreeformWalls.WallTypeFor(w);
                var kind = w.GetString("kind", FreeformWalls.WallSpec(wtype).GetString("kind", "server"));
                var color = kind == "office" ? OfficeRoomWallColor() : RoomWallColor();
                if (!w.GetBool("door", false))
                {
                    WallSeg(a, b, wallH, color, "", kind, w.ContainsKey("type") ? wtype : "");
                }
                else
                {
                    var mid = (a + b) * 0.5f;
                    var curLeaf = NodeHelpers.CreateNode3D("FreeformDoorLeaf", Shell.transform);
                    curLeaf.transform.localPosition = mid;
                    Box(new Vector3(0.32f, 0.65f, 0f), new Vector3(0.65f, 1.3f, 0.042f), kind == "office" ? Hex("#a67c52") : Hex("#467e81"), curLeaf.transform);
                    RoomLeaves.Add((curLeaf, mid));
                    if (Leaf == null) { Leaf = curLeaf; DoorAt = mid; }
                }
            }
        }

        private void WallsAll(Dictionary<string, object> d, bool full)
        {
            Leaf = null;
            RoomLeaves.Clear();
            foreach (var rm in StudioLayout.AllRooms(d)) DrawSingleRoom(rm, full);
            DrawFreeformWalls(d, full);
        }

        public Vector3 Center(Dictionary<string, object> e)
        {
            var f = StudioLayout.Footprint(e);
            return GroundUnity(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f);
        }

        private GameObject Equipment(string kind, int tier, Vector3 target, float angle, Transform parent)
        {
            var go = new GameObject($"{kind}_{tier}", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = target;
            go.transform.localRotation = Quaternion.AngleAxis((angle + (StudioHardware.Imported(kind) ? Mathf.PI : 0f)) * Mathf.Rad2Deg, Vector3.up);
            go.GetComponent<MeshFilter>().sharedMesh = Hardware.Model(kind, tier);
            go.GetComponent<MeshRenderer>().sharedMaterial = NodeHelpers.CreateStandardMaterial(StudioHardware.Slate);
            return go;
        }

        private GameObject DrawMount(string kind, int tier, Vector3 at, float angle, Transform parent, bool externalDisplay = false)
        {
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
            if (kind == "chair")
            {
                var off = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up) * Vector3.forward * (1.15f * cs + StudioHardware.ChairSetback);
                return Equipment("chair", tier, at + off, angle + Mathf.PI, parent);
            }
            at.y = 0.76f;
            if (StudioHardware.Mounts.TryGetValue(kind, out var m))
                at += Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up) * m;
            return Equipment(kind == "pc" && externalDisplay ? "pc_base" : kind, tier, at, angle, parent);
        }

        private bool CloudModel(string kind, int level)
            => (kind == "rack" || kind == "ac") && (level > 0 || (Sim != null && Sim.Phase == 8 && Sim.Product));

        public void Draw(Dictionary<string, object> d, bool full, string selected = "")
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

            var key = $"{d.GetOrDefault("room")}:{d.GetString("room_door_side", "")}:{d.GetDict("rooms").Count}:{d.GetDict("walls").Count}:{full}";
            if (key != StructureKey)
            {
                StructureKey = key;
                ClearChildren(Shell);
                WallsAll(d, full);
            }

            var items = d.GetDict("items");
            foreach (var id in new List<string>(Objects.Keys))
            {
                if (items.ContainsKey(id) && !gearChanged) continue;
                if (Objects[id] != null) Destroy(Objects[id]);
                Objects.Remove(id);
                DisplayNodes.Remove(id);
                RackLenses.Remove(id);
                _rackAlerts.Remove(id);
                LiveRacks.Remove(id);
                ModularRackMounts.Remove(id);
                Vents.RemoveAll(v => v.id == id);
                Lamps.RemoveAll(l => l.id == id);
                OwnedIndicators.RemoveAll(o => o.id == id);
            }

            if (Marker != null) Marker.SetActive(false);
            if (items.ContainsKey(selected))
            {
                var sel = items.GetDict(selected);
                if (StudioLayout.MountedKind(sel.GetString("kind", ""))) sel = items.GetDict(sel.GetString("desk", ""));
                if (Marker == null)
                {
                    Marker = Box(Vector3.zero, Vector3.one, Hex("#43d6cc"), transform);
                    Marker.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                var sz = StudioLayout.Footprint(sel).Size;
                Marker.transform.localScale = new Vector3(sz.X * 0.6f, 0.008f, sz.Y * 0.6f);
                Marker.transform.localPosition = Center(sel) + Vector3.up * 0.034f;
                Marker.SetActive(true);
            }

            Previous = new Dictionary<string, object>(items);
            foreach (var kv in items)
            {
                var id = kv.Key;
                if (Objects.ContainsKey(id)) continue;
                var e = items.GetDict(id);
                var kind = e.GetString("kind", "");
                if (kind == "chair") continue;

                var f = StudioLayout.Footprint(e);
                var target = StudioLayout.MountedKind(kind) ? Center(items.GetDict(e.GetString("desk", ""))) : Center(e);
                var root = NodeHelpers.CreateNode3D($"Item_{id}", Placed.transform);
                Objects[id] = root;
                var angle = (float)e.GetDouble("rot", 0.0) * Mathf.PI * 0.5f;
                if (StudioLayout.MountedKind(kind)) angle = (float)items.GetDict(e.GetString("desk", "")).GetDouble("rot", 0.0) * Mathf.PI * 0.5f;
                if (kind == "coffee")
                {
                    Box(target + new Vector3(0f, 0.32f, 0f), new Vector3(0.39f, 0.64f, 0.40f), Hex("#293849"), root.transform);
                    target.y = 0.64f;
                }
                if (StudioOwnedProps.Fixture(kind) || kind.StartsWith("decor_"))
                {
                    StudioOwnedProps.Draw(this, e, root.transform, target, angle);
                }
                else if (StudioLayout.MountedKind(kind))
                {
                    var ext = StudioLayout.Component(d, e.GetString("desk", ""), "monitor").Count > 0;
                    var node = DrawMount(kind, e.GetInt("tier", 0), target, angle, root.transform, ext);
                    if (kind == "monitor" || (kind == "pc" && !ext))
                        DisplayNodes[id] = (node, kind, e.GetInt("tier", 0), e.GetString("desk", ""));
                }
                else
                {
                    Equipment(kind, e.GetInt("tier", 0), target, angle, root.transform);
                    if (kind == "desk")
                        DrawMount("chair", StudioLayout.SeatTier(d, id), target, angle, root.transform).name = "BundledChair";
                }

                if (kind == "rack")
                {
                    var mount = NodeHelpers.CreateNode3D("RackMount", root.transform);
                    mount.transform.localPosition = target;
                    mount.transform.localRotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up);
                    var panel = Box(new Vector3(0f, e.GetInt("tier", 0) > 0 ? 1.50f : 0.936f, 0.18f), new Vector3(0.40f, 0.052f, 0.09f), Hex("#75dad7"), mount.transform);
                    panel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    RackLenses[id] = panel;
                }
                if (kind == "ac")
                {
                    var lamp = Box(target + new Vector3(0.24f, 0.74f, 0.145f), new Vector3(0.046f, 0.028f, 0.030f), Hex("#75dad7"), root.transform);
                    Lamps.Add((id, lamp));
                }
            }
            SyncModularRacks(d);
        }

        public void SyncModularRacks(Dictionary<string, object> d)
        {
            if (Sim == null) return;
            var mr = Sim.ModularRacksBook;
            var sig = mr != null ? mr.GetDict("racks").Count.ToString() : "";
            if (sig == ModularRackSig) return;
            ModularRackSig = sig;
            foreach (var m in ModularRackMounts.Values) if (m != null) Destroy(m);
            ModularRackMounts.Clear();
            if (mr == null || mr.Count == 0) return;

            var items = d.GetDict("items");
            foreach (var kv in mr.GetDict("racks"))
            {
                var rid = kv.Key;
                if (!Objects.ContainsKey(rid) || !items.ContainsKey(rid)) continue;
                var e = items.GetDict(rid);
                var mount = NodeHelpers.CreateNode3D("ModularRackMount", Objects[rid].transform);
                mount.transform.localPosition = Center(e);
                mount.transform.localRotation = Quaternion.AngleAxis((float)e.GetDouble("rot", 0.0) * 90f, Vector3.up);
                ModularRackMounts[rid] = mount;
                var rack = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                var maxU = rack.GetInt("max_u", 4);
                foreach (var mkv in rack.GetDict("modules"))
                {
                    if (mkv.Value is not Dictionary<string, object> m) continue;
                    var uSize = m.GetInt("u", 1);
                    var slot = m.GetInt("slot", 0);
                    if (slot < 0 || slot >= maxU) continue;
                    var y = 0.22f + slot * 0.14f + (uSize >= 2 ? 0.045f : 0.022f);
                    AddAsset(uSize >= 2 ? "server_2u" : "server_1u", new Vector3(0f, y, 0.10f), uSize >= 2 ? 0.088f : 0.044f, 0f, mount.transform);
                    var ledColor = !m.GetBool("power", true) ? Hex("#50616a")
                        : (m.GetBool("fault", false) || m.GetBool("overheat", false)) ? Hex("#ff675f")
                        : m.GetInt("temp", 2200) >= 3400 ? Hex("#ffc05d") : Hex("#60e5bd");
                    var led = Box(new Vector3(0.14f, y, 0.205f), new Vector3(0.055f, 0.016f, 0.012f), ledColor, mount.transform);
                    led.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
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

            var openHw = CloudDatacenter.OpenHardware(d, Sim.State);
            var officeTemp = (float)CloudDatacenter.OfficeClimate(Sim.State, openHw);
            var bounds = StudioLayout.Bounds();
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
            for (var y = bounds.Position.Y; y < bounds.End.Y; y++)
            {
                for (var x = bounds.Position.X; x < bounds.End.X; x++)
                {
                    var c = new CoreV2Int(x, y);
                    if (!StudioLayout.WorkFloor(d, c)) continue;
                    var heatNorm = Mathf.Clamp01((officeTemp - 20f) / 15f);
                    var col = HeatmapColor(heatNorm);
                    col.a = 0.42f;
                    var tile = Box(GroundUnity(x + 0.5f, y + 0.5f) + Vector3.up * 0.025f, new Vector3(cs * 0.94f, 0.004f, cs * 0.94f), col, HeatmapNode.transform);
                    var r = tile.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r.material.HasProperty("_Surface")) r.material.SetFloat("_Surface", 1f);
                }
            }
        }

        public void RefreshHardware(Dictionary<string, object> d)
        {
            if (Sim == null) return;
            LiveDisplays = LiveHardware.DeskModes(new Dictionary<string, object> { ["sim"] = Sim.State })
                .ToDictionary(kv => kv.Key, kv => kv.Value?.ToString() ?? "idle");
            foreach (var row in DisplayNodes.Values)
            {
                var mode = LiveDisplays.TryGetValue(row.deskId, out var m) ? m : "idle";
                var mf = row.node.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = Hardware.Model(row.kind, row.tier, mode);
            }
            var cloud = new Dictionary<string, object>();
            foreach (var id in RackLenses.Keys)
            {
                if (cloud.Count == 0 && Sim.Phase == 8 && Sim.Product && d.GetDict("items").GetDict(id).GetString("kind", "") == "rack")
                    cloud = CloudDatacenter.Snapshot(Sim.State);
                var reading = LiveHardware.RackReading(Sim.State, d, id, cloud);
                LiveRacks[id] = reading;
                var mode = reading.GetString("mode", "off");
                var tone = mode == "fault" ? Hex("#ff675f") : mode == "warning" ? Hex("#ffc05d") : Hex("#60e5bd");
                var r = RackLenses[id].GetComponent<MeshRenderer>();
                if (r != null) r.material.color = tone;
            }
        }

        public void Signals(Dictionary<string, object> d, Vector3 actor, bool immediate = true)
        {
            if (immediate || Time.time >= _nextHardwareSampleTime)
            {
                RefreshHardware(d);
                SyncModularRacks(d);
                _nextHardwareSampleTime = Time.time + 0.1f;
            }
            SyncHeatmap(d, immediate);

            var peoplePos = new List<Vector3> { actor };
            if (Crew != null && Crew.gameObject.activeInHierarchy)
            {
                foreach (var p in Crew.People)
                    if (p != null && p.activeInHierarchy) peoplePos.Add(p.transform.position);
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

        public void Preview(Dictionary<string, object> d, Dictionary<string, object> a, bool valid, bool design)
        {
            var isEmptyLot = d.GetBool("empty_lot", false);
            if (GridLines != null) GridLines.SetActive(design && !isEmptyLot);
            if (OfficeGrid != null)
            {
                OfficeGrid.SetActive(design && !isEmptyLot && (d.GetInt("scope", 0) == 1 || d.GetBool("open_floor", false)));
                if (OfficeGrid.activeSelf) SyncGrid(d);
            }
            var changed = $"{a?.Count}:{a?.GetString("op", "")}:{valid}:{design}";
            if (changed == GhostKey) return;
            GhostKey = changed;
            ClearChildren(Overlay);
            if (a == null || a.Count == 0) return;
            var op = a.GetString("op", "");
            if (op == "put" || op == "move")
            {
                var kind = op == "move" ? d.GetDict("items").GetDict(a.GetString("id", "")).GetString("kind", "") : a.GetString("kind", "");
                var fp = StudioLayout.Footprint(new Dictionary<string, object> { ["kind"] = kind, ["pos"] = a.GetList("pos"), ["rot"] = a.GetInt("rot", 0) });
                var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);
                var c = valid ? new Color(0.19f, 0.79f, 0.72f, 0.43f) : new Color(0.93f, 0.33f, 0.23f, 0.47f);
                var pos = GroundUnity(fp.Position.X + fp.Size.X * 0.5f, fp.Position.Y + fp.Size.Y * 0.5f);
                var slab = Box(pos + new Vector3(0f, 0.044f, 0f), new Vector3(fp.Size.X * cs, 0.016f, fp.Size.Y * cs), c, Overlay.transform);
                var r = slab.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.material.HasProperty("_Surface")) r.material.SetFloat("_Surface", 1f);
            }
        }

        public void SitChair(Vector3 at, float heading)
        {
            if (Chair == null)
            {
                Chair = House("FounderChair");
                Equipment("chair", 0, Vector3.zero, 0f, Chair.transform);
            }
            var off = Quaternion.AngleAxis(heading * Mathf.Rad2Deg, Vector3.up) * Vector3.back * StudioHardware.ChairSetback;
            Chair.transform.localPosition = at + off;
            Chair.transform.localRotation = Quaternion.AngleAxis(heading * Mathf.Rad2Deg, Vector3.up);
            Chair.SetActive(true);
        }

        public string Pick(Ray ray)
        {
            var hit = PickSubject(ray, null);
            return hit.GetString("id", "");
        }

        public Dictionary<string, object> PickSubject(Ray ray, OfficeCrew crew)
        {
            var bestDist = float.PositiveInfinity;
            var bestId = "";
            var bestKind = "";
            foreach (var kv in Objects)
            {
                if (kv.Value == null) continue;
                foreach (var r in kv.Value.GetComponentsInChildren<Renderer>(false))
                {
                    if (r.bounds.IntersectRay(ray, out var dist) && dist < bestDist)
                    {
                        bestDist = dist; bestId = kv.Key; bestKind = "item";
                    }
                }
            }
            if (crew != null && crew.gameObject.activeInHierarchy)
            {
                var count = Mathf.Min(crew.People.Count, crew.Members.Count);
                for (var i = 0; i < count; i++)
                {
                    var id = crew.Members[i].GetString("id", "");
                    var actor = crew.People[i];
                    if (string.IsNullOrEmpty(id) || actor == null || !actor.activeInHierarchy) continue;
                    var bounds = new Bounds(actor.transform.position + Vector3.up * 0.9f, new Vector3(0.55f, 1.8f, 0.55f));
                    if (bounds.IntersectRay(ray, out var dist) && dist < bestDist)
                    {
                        bestDist = dist; bestId = id; bestKind = "worker";
                    }
                }
            }
            return string.IsNullOrEmpty(bestId)
                ? new Dictionary<string, object>()
                : new Dictionary<string, object> { ["kind"] = bestKind, ["id"] = bestId, ["distance"] = bestDist };
        }

        public void PlayPlaceJuice(Vector3 worldPos, GameObject targetNode = null)
        {
            if (Application.isBatchMode) return;
            if (targetNode != null)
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
