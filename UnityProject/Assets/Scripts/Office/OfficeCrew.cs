using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

namespace SaaSGame.Office
{
    /// <summary>
    /// 3D office staff simulation presentation, path-following, animation state,
    /// appearance customization, overhead reaction badges, and save validator.
    /// </summary>
    public class OfficeCrew : MonoBehaviour
    {
        public event Action<int> DeliveryCompleted;

        public const float Quantum = 0.25f;
        public static readonly string[] Duties = { "auto", "support_first", "project_first", "support", "project", "off" };
        public static readonly string[] Modes = { "away", "walking", "work", "break", "idle" };
        public static readonly string[] Goals = { "desk", "coffee", "rest", "window", "aisle", "entry", "exit", "sofa", "snack" };

        public static readonly Vector3[] Rest = { new Vector3(1.54f, 0f, 0.78f), new Vector3(-0.53f, 0f, 1.55f) };
        public static readonly Vector3[] Window = { new Vector3(1.68f, 0f, -0.31f), new Vector3(-0.48f, 0f, -0.20f) };
        public static readonly Vector3[] Aisle = { new Vector3(1.12f, 0f, 2.10f), new Vector3(-0.10f, 0f, 2.36f) };
        public static readonly Vector3 Coffee = new Vector3(1.12f, 0f, -0.38f);
        public static readonly Vector3 Entry = new Vector3(0f, 0f, 2.64f);
        public static readonly Color[] Colors = { Hex("#ca7238"), Hex("#8655ae") };

        public const float HeadYawMax = 0.42f;
        public const float HeadPitchMax = 0.18f;
        public const float HeadLookRange = 2.4f;
        public const float SocialRange = 2.2f;
        public const float CoffeeCarrySeconds = 12.0f;

        private static readonly Dictionary<string, Color> RoleCoats = new Dictionary<string, Color>
        {
            ["sales"] = Hex("#d79852"),
            ["support"] = Hex("#24ae9c"),
            ["network"] = Hex("#437cc9"),
        };

        private static readonly Color[] HairPalette = { Hex("#241b17"), Hex("#42352f"), Hex("#6a4630"), Hex("#8d4f2f"), Hex("#b8915d"), Hex("#565c66") };
        private static readonly Color[] SkinPalette = { Hex("#f0cbb0"), Hex("#e5b895"), Hex("#dda886"), Hex("#c58a66"), Hex("#a46b4d") };
        private static readonly Color[] AccessoryPalette = { Hex("#263342"), Hex("#5e4835"), Hex("#3d6175"), Hex("#b0864a") };
        private static readonly Dictionary<string, Sprite> OverheadSprites = new Dictionary<string, Sprite>();
        private static Material _chairSharedMaterial;
        private static RuntimeAnimatorController _founderController;

        [NonSerialized] public List<int> MentorIndices = new List<int>();
        [NonSerialized] public List<int> WorkOrder = new List<int>();
        [NonSerialized] public Dictionary<int, List<int>> NearbyMentors = new Dictionary<int, List<int>>();

        [NonSerialized] public Dictionary<string, object> SocialItems = new Dictionary<string, object>();
        [NonSerialized] public Dictionary<string, List<string>> SocialIds = new Dictionary<string, List<string>>
        {
            ["sofa"] = new List<string>(),
            ["snack"] = new List<string>(),
        };

        [NonSerialized] public List<GameObject> People = new List<GameObject>();
        [NonSerialized] public List<GameObject> Cups = new List<GameObject>();
        [NonSerialized] public List<string> VisualDuties = new List<string>();
        [NonSerialized] public List<Vector3> VisualPos = new List<Vector3>();
        [NonSerialized] public List<bool> VisualValid = new List<bool>();
        [NonSerialized] public List<float> VisualSpeed = new List<float>();
        [NonSerialized] public List<Vector3> VisualOffsets = new List<Vector3>();
        [NonSerialized] public List<Vector2> HeadLookAngles = new List<Vector2>();
        [NonSerialized] public List<float> CoffeeCarryTimer = new List<float>();
        [NonSerialized] public List<bool> PrevDrinkingCoffee = new List<bool>();
        [NonSerialized] public List<int> SocialPartners = new List<int>();
        [NonSerialized] public List<float> ChairSlideT = new List<float>();
        [NonSerialized] public List<SpriteRenderer> OverheadIcons = new List<SpriteRenderer>();
        [NonSerialized] public List<string> WorkerComplaints = new List<string>();
        [NonSerialized] public List<string> CoatRoles = new List<string>();

        [NonSerialized] private readonly List<string> _queuedClips = new List<string>();
        [NonSerialized] private readonly List<bool> _animFresh = new List<bool>();

        [NonSerialized] public float VisualTime;
        [NonSerialized] private bool _cachedUrgent;
        [NonSerialized] private float _cachedInsolvencyBoost;
        [NonSerialized] public float WalkStepPhase;
        [NonSerialized] private bool _pendingStepPulse;
        [NonSerialized] private float _pendingStepCadence = 1.0f;
        [NonSerialized] public Vector3 FounderVisualPos = InfVec();
        [NonSerialized] public bool FounderVisualActive;

        [NonSerialized] public Dictionary<string, object> CachedStudio = new Dictionary<string, object>();
        [NonSerialized] public List<GameObject> Desks = new List<GameObject>();
        [NonSerialized] public List<GameObject> Chairs = new List<GameObject>();
        [NonSerialized] public List<Animator> Animators = new List<Animator>();
        [NonSerialized] public List<Dictionary<string, object>> Records = new List<Dictionary<string, object>>();

        [NonSerialized] public List<Vector3> Seats = new List<Vector3> { InfVec(), InfVec() };
        [NonSerialized] public List<float> Headings = new List<float> { Mathf.PI, Mathf.PI };
        [NonSerialized] public List<float> Rates = new List<float> { 1.0f, 1.0f };
        [NonSerialized] public List<string> StationIds = new List<string>();
        [NonSerialized] public List<List<Vector3>> Paths = new List<List<Vector3>> { new List<Vector3>(), new List<Vector3>() };
        [NonSerialized] public int Revision = -1;
        [NonSerialized] public string StationWindow = "";
        [NonSerialized] public Dictionary<string, bool> Scheduled = new Dictionary<string, bool>();
        [NonSerialized] public Dictionary<string, bool> LunchHere = new Dictionary<string, bool>();
        [NonSerialized] public List<Dictionary<string, object>> Fit = new List<Dictionary<string, object>>();

        [NonSerialized] public StudioHardware Hardware = new StudioHardware();
        [NonSerialized] public List<Dictionary<string, object>> Members = new List<Dictionary<string, object>>();
        [NonSerialized] public int CachedRosterSize = -1;
        [NonSerialized] public int CachedHrRevision = -1;
        [NonSerialized] public bool CachedSys;
        [NonSerialized] public bool CachedDev;
        [NonSerialized] public bool HasWorkers;
        [NonSerialized] public int CoffeeUser = -1;
        [NonSerialized] public GameObject ModelPrefab;

        static OfficeCrew()
        {
            RegisterCoreHooks();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterCoreHooks()
        {
            ChapterSave.OfficeCrewValid = (d, layout) =>
                Valid(d as Dictionary<string, object>, layout as Dictionary<string, object>);
            Shift.OfficeCrewVacantRecord = VacantRecord;
            LiveHardware.CrewProjectedTask = (simDict, slot) =>
            {
                if (simDict == null) return "";
                var s = new Shift(simDict);
                var crew = FindAnyObjectByType<OfficeCrew>();
                return crew != null ? crew.ProjectedTask(s, slot) : "";
            };
        }

        private static Vector3 InfVec() => new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        private static SysVector3 ToSys(Vector3 v) => new SysVector3(v.x, v.y, v.z);
        private static Vector3 ToUnity(SysVector3 v) => new Vector3(v.X, v.Y, v.Z);

        private static Color Hex(string html)
        {
            return ColorUtility.TryParseHtmlString(html, out var c) ? c : Color.white;
        }

        private static int PosMod(int x, int m)
        {
            var r = x % m;
            return r < 0 ? r + m : r;
        }

        private static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= Mathf.PI * 2f;
            while (a < -Mathf.PI) a += Mathf.PI * 2f;
            return a;
        }

        private static int StableSeed(string key)
        {
            unchecked
            {
                long h = 2166136261L;
                foreach (var b in Encoding.UTF8.GetBytes(key ?? ""))
                    h = ((h ^ b) * 16777619L) & 0x7fffffffL;
                return (int)h;
            }
        }

        public static Dictionary<string, object> AppearanceFor(string workerId, string role, int slot = 0)
        {
            var basisId = !string.IsNullOrEmpty(workerId) ? workerId : $"slot:{slot}:{role}";
            var seedVal = StableSeed(basisId);
            Color baseTint;
            if (RoleCoats.TryGetValue(role ?? "", out var rc)) baseTint = rc;
            else if (slot < 2) baseTint = Colors[slot];
            else baseTint = Color.HSVToRGB((0.61f * slot) % 0.99f, 0.55f, 0.87f);

            var jacket = baseTint;
            if (!string.IsNullOrEmpty(workerId))
            {
                Color.RGBToHSV(baseTint, out var h, out var s, out var v);
                var hOff = (PosMod(seedVal, 15) - 7) * 0.0045f;
                var vOff = (PosMod(seedVal >> 4, 11) - 5) * 0.015f;
                jacket = Color.HSVToRGB(((h + hOff) % 1f + 1f) % 1f, Mathf.Clamp(s, 0.35f, 0.82f), Mathf.Clamp(v + vOff, 0.42f, 0.92f));
            }

            var seam = new Color(jacket.r * 0.72f, jacket.g * 0.72f, jacket.b * 0.72f, jacket.a);
            return new Dictionary<string, object>
            {
                ["seed"] = seedVal,
                ["hair_color"] = HairPalette[PosMod(seedVal >> 3, HairPalette.Length)],
                ["skin_color"] = SkinPalette[PosMod(seedVal >> 7, SkinPalette.Length)],
                ["jacket_color"] = jacket,
                ["seam_color"] = seam,
                ["hair_style"] = PosMod(seedVal >> 11, 4),
                ["accessory"] = PosMod(seedVal >> 13, 4),
                ["accessory_color"] = AccessoryPalette[PosMod(seedVal >> 15, AccessoryPalette.Length)],
            };
        }

        private static float LerpAngleRad(float a, float b, float t) => a + WrapAngle(b - a) * Mathf.Clamp01(t);

        private static Transform FindRigBone(GameObject body, string baseName)
        {
            if (body == null || string.IsNullOrEmpty(baseName)) return null;
            var prefix = baseName + "_";
            foreach (var skinned in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = skinned.bones;
                if (bones == null) continue;
                for (var b = 0; b < bones.Length; b++)
                {
                    if (bones[b] != null && bones[b].name == baseName) return bones[b];
                }
                for (var b = 0; b < bones.Length; b++)
                {
                    if (bones[b] != null && bones[b].name.StartsWith(prefix, StringComparison.Ordinal)) return bones[b];
                }
            }
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == baseName) return t;
            }
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith(prefix, StringComparison.Ordinal)) return t;
            }
            return null;
        }

        public void Setup(GameObject ownerScene)
        {
            ModelPrefab = Resources.Load<GameObject>("kurucu_03/kurucu_03");
            if (_founderController == null)
                _founderController = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController");
            EnsurePeople(2);
            ResetCrew();
        }

        public void EnsurePeople(int count)
        {
            while (People.Count < count)
            {
                var kind = People.Count;
                var placeholder = NodeHelpers.CreateNode3D($"WorkerSlot_{kind}", transform);
                placeholder.SetActive(false);
                People.Add(placeholder);
                Cups.Add(null);
                Animators.Add(null);
                VisualDuties.Add("");
                VisualPos.Add(Vector3.zero);
                VisualValid.Add(false);
                VisualSpeed.Add(0f);
                VisualOffsets.Add(Vector3.zero);
                HeadLookAngles.Add(Vector2.zero);
                CoffeeCarryTimer.Add(0f);
                PrevDrinkingCoffee.Add(false);
                SocialPartners.Add(-1);
                ChairSlideT.Add(0f);
                OverheadIcons.Add(null);
                WorkerComplaints.Add("");
                CoatRoles.Add("");
                _queuedClips.Add("");
                _animFresh.Add(true);

                if (ModelPrefab != null && (kind >= Members.Count || Members[kind].Count > 0))
                {
                    SpawnBody(kind);
                    ApplyCoat(kind, "base");
                }

                var baseGo = NodeHelpers.CreateNode3D($"WorkerDeskAnchor_{kind}", transform);
                var chairGo = new GameObject($"WorkerChair_{kind}", typeof(MeshFilter), typeof(MeshRenderer));
                chairGo.transform.SetParent(baseGo.transform, false);
                chairGo.GetComponent<MeshFilter>().sharedMesh = Hardware.Model("chair", 0);
                if (_chairSharedMaterial == null)
                {
                    _chairSharedMaterial = NodeHelpers.CreateStandardMaterial(StudioHardware.Slate);
                    _chairSharedMaterial.hideFlags = HideFlags.HideAndDontSave;
                }
                chairGo.GetComponent<MeshRenderer>().sharedMaterial = _chairSharedMaterial;
                baseGo.SetActive(false);
                Desks.Add(baseGo);
                Chairs.Add(chairGo);
            }
        }

        private void SpawnBody(int i)
        {
            if (ModelPrefab == null) ModelPrefab = Resources.Load<GameObject>("kurucu_03/kurucu_03");
            if (ModelPrefab == null) return;
            if (People[i] != null) NodeHelpers.SafeDestroy(People[i]);
            var body = Instantiate(ModelPrefab, transform);
            body.name = $"WorkerBody_{i}";
            body.SetActive(false);
            People[i] = body;

            var cup = OfficeMug.AttachTo(body);
            if (cup != null)
            {
                var handBone = FindRigBone(body, "HandR");
                if (handBone != null && cup.transform.parent != handBone)
                    cup.transform.SetParent(handBone, false);
            }
            Cups[i] = cup;

            var iconGo = new GameObject("OverheadReaction");
            iconGo.transform.SetParent(body.transform, false);
            var sr = iconGo.AddComponent<SpriteRenderer>();
            sr.shadowCastingMode = ShadowCastingMode.Off;
            iconGo.SetActive(false);
            if (i < OverheadIcons.Count) OverheadIcons[i] = sr;
            else OverheadIcons.Add(sr);

            if (_founderController == null)
                _founderController = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController");
            var anim = body.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                if (_founderController != null) anim.runtimeAnimatorController = _founderController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.enabled = false;
                anim.Rebind();
                if (anim.gameObject.activeInHierarchy) anim.Update(0f);
            }
            Animators[i] = anim;
            while (_queuedClips.Count <= i) _queuedClips.Add("");
            while (_animFresh.Count <= i) _animFresh.Add(true);
            _queuedClips[i] = "";
            _animFresh[i] = true;
        }

        private void RetireBody(int i)
        {
            if (i >= People.Count || Animators[i] == null) return;
            var placeholder = NodeHelpers.CreateNode3D($"WorkerSlot_{i}", transform);
            placeholder.SetActive(false);
            if (People[i] != null) NodeHelpers.SafeDestroy(People[i]);
            People[i] = placeholder;
            Animators[i] = null;
            Cups[i] = null;
            if (i < OverheadIcons.Count) OverheadIcons[i] = null;
            if (i < WorkerComplaints.Count) WorkerComplaints[i] = "";
            VisualDuties[i] = "";
            if (i < _queuedClips.Count) _queuedClips[i] = "";
            if (i < _animFresh.Count) _animFresh[i] = true;
            if (i < VisualValid.Count)
            {
                VisualValid[i] = false;
                VisualSpeed[i] = 0f;
                VisualOffsets[i] = Vector3.zero;
            }
            if (i < HeadLookAngles.Count) HeadLookAngles[i] = Vector2.zero;
            if (i < CoffeeCarryTimer.Count)
            {
                CoffeeCarryTimer[i] = 0f;
                PrevDrinkingCoffee[i] = false;
            }
            if (i < SocialPartners.Count) SocialPartners[i] = -1;
            if (i < ChairSlideT.Count) ChairSlideT[i] = 0f;
            CoatRoles[i] = "";
        }

        private void ApplyCoat(int i, string role, string workerId = "")
        {
            var key = $"{role}:{workerId}";
            if (i >= People.Count || CoatRoles[i] == key) return;
            if (Animators[i] == null && ModelPrefab != null) SpawnBody(i);
            CoatRoles[i] = key;
            var look = AppearanceFor(workerId, role, i);
            var hairStyle = look.GetInt("hair_style", 0);
            var jacketColor = (Color)look["jacket_color"];
            var seamColor = (Color)look["seam_color"];
            var hairColor = (Color)look["hair_color"];
            var skinColor = (Color)look["skin_color"];

            foreach (var r in People[i].GetComponentsInChildren<Renderer>(true))
            {
                var n = r.gameObject.name;
                if (n == "Dalga sac") r.enabled = hairStyle != 3;
                else if (n == "Dalga sac_001" || n == "Dalga sac.001") r.enabled = hairStyle != 2;
                else if (n == "Dalga sac_002" || n == "Dalga sac.002") r.enabled = hairStyle != 1;
                else if (n == "Dalga sac_003" || n == "Dalga sac.003") r.enabled = hairStyle == 0 || hairStyle == 2;

                NodeHelpers.SetGltfTint(r, jacketColor, "jacket");
                NodeHelpers.SetGltfTint(r, seamColor, "seam");
                NodeHelpers.SetGltfTint(r, hairColor, "hair");
                NodeHelpers.SetGltfTint(r, skinColor, "skin");

                var shared = r.sharedMaterials;
                if (shared != null)
                {
                    for (var s = 0; s < shared.Length; s++)
                    {
                        var m = shared[s];
                        if (m == null) continue;
                        var mname = m.name ?? "";
                        if (mname.IndexOf("warm", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            var baseWarm = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor")
                                : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color);
                            NodeHelpers.SetGltfTint(r, Color.Lerp(skinColor, baseWarm, 0.58f), "warm");
                            break;
                        }
                    }
                }
            }
            AttachAccessory(People[i], look.GetInt("accessory", 0), (Color)look["accessory_color"], jacketColor);
        }

        private static void AttachAccessory(GameObject body, int kind, Color tint, Color accent)
        {
            if (body == null) return;
            var head = FindRigBone(body, "Head");
            if (head == null) return;
            var existing = head.Find("HeadAccessory");
            if (existing != null) NodeHelpers.SafeDestroy(existing.gameObject);
            if (kind == 0) return;

            var attach = NodeHelpers.CreateNode3D("HeadAccessory", head);
            var mat = NodeHelpers.CreateStandardMaterial(tint, 0.42f, 0.62f);
            mat.hideFlags = HideFlags.HideAndDontSave;
            if (kind == 1)
            {
                foreach (var sx in new[] { -1f, 1f })
                {
                    var cx = 0.071f * sx;
                    foreach (var y in new[] { 0.09f, 0.188f })
                        AccBox(attach.transform, new Vector3(cx, y, 0.182f), new Vector3(0.104f, 0.007f, 0.007f), mat);
                    foreach (var dx in new[] { -0.050f, 0.050f })
                        AccBox(attach.transform, new Vector3(cx + dx, 0.139f, 0.182f), new Vector3(0.007f, 0.100f, 0.007f), mat);
                    AccBox(attach.transform, new Vector3(0.158f * sx, 0.153f, 0.121f), new Vector3(0.008f, 0.008f, 0.149f), mat, new Vector3(0f, -sx * 0.51f, 0f));
                }
                AccBox(attach.transform, new Vector3(0f, 0.151f, 0.181f), new Vector3(0.045f, 0.007f, 0.007f), mat);
            }
            else if (kind == 2)
            {
                var dotMat = NodeHelpers.CreateStandardMaterial(accent, 0f, 0.68f);
                dotMat.hideFlags = HideFlags.HideAndDontSave;
                AccBox(attach.transform, new Vector3(0.205f, 0.100f, 0.018f), new Vector3(0.028f, 0.056f, 0.044f), mat);
                AccBox(attach.transform, new Vector3(0.221f, 0.100f, 0.018f), new Vector3(0.006f, 0.025f, 0.022f), dotMat);
                AccBox(attach.transform, new Vector3(0.178f, 0.081f, 0.081f), new Vector3(0.008f, 0.008f, 0.138f), mat, new Vector3(0.27f, -0.42f, 0f));
            }
            else if (kind == 3)
            {
                var bandMat = NodeHelpers.CreateStandardMaterial(Color.Lerp(accent, Color.white, 0.12f), 0f, 0.45f);
                bandMat.hideFlags = HideFlags.HideAndDontSave;
                foreach (var y in new[] { 0.247f, 0.264f })
                    AccBox(attach.transform, new Vector3(0.121f, y, 0.125f), new Vector3(0.066f, 0.009f, 0.012f), bandMat, new Vector3(0f, 0.55f, 0.21f));
            }
        }

        private static void AccBox(Transform parent, Vector3 pos, Vector3 size, Material mat, Vector3 rotRad = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (rotRad != Vector3.zero) go.transform.localEulerAngles = rotRad * Mathf.Rad2Deg;
            var col = go.GetComponent<Collider>();
            if (col != null) NodeHelpers.SafeDestroy(col);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static Dictionary<string, object> VacantRecord()
        {
            return new Dictionary<string, object>
            {
                ["x"] = (double)Entry.x,
                ["z"] = (double)Entry.z,
                ["goal"] = "entry",
                ["mode"] = "away",
                ["work"] = 0.0,
                ["speed"] = 0.0,
                ["pause"] = 0.0,
                ["need"] = 0.0,
                ["worker_id"] = "",
            };
        }

        public static bool SupportRole(string role) => role == "systems" || role == "support";

        public static double TaskFactor(string role, bool isProject)
        {
            switch (role)
            {
                case "sales": return 0.0;
                case "support": return isProject ? 0.30 : 1.45;
                case "network": return isProject ? 0.68 : 0.72;
                case "systems": return isProject ? 0.2 : 1.0;
                default: return isProject ? 1.0 : 0.2;
            }
        }

        private static bool IsNum(object v, double low, double high)
        {
            if (v is int i) return i >= low && i <= high;
            if (v is long l) return l >= low && l <= high;
            if (v is float f) return float.IsFinite(f) && f >= low && f <= high;
            if (v is double d) return double.IsFinite(d) && d >= low && d <= high;
            return false;
        }

        private static bool ValidPoint(object p, Dictionary<string, object> layout = null)
        {
            if (p is not List<object> list || list.Count != 2) return false;
            if (!IsNum(list[0], -1e6, 1e6) || !IsNum(list[1], -1e6, 1e6)) return false;
            return StudioNavigation.SavedPoint(layout, Convert.ToDouble(list[0]), Convert.ToDouble(list[1]));
        }

        public static bool Valid(Dictionary<string, object> d, Dictionary<string, object> layout = null)
        {
            if (d == null || d.Count == 0) return true;
            if (d.Count != 2 || !d.TryGetValue("day", out var dayObj) || !IsNum(dayObj, 1, 1e9)) return false;
            var dayD = Convert.ToDouble(dayObj);
            if (Math.Floor(dayD) != dayD) return false;
            if (!d.TryGetValue("workers", out var workersObj) || workersObj is not List<object> workers || workers.Count < 2) return false;

            var coffee = false;
            var claimed = new HashSet<string>();
            var optionalKeys = new[]
            {
                "completed", "duty", "nav", "defer_until", "needs", "credits", "bank",
                "work_task", "ot", "social_id", "snack_after", "worker_id",
                "sales_remainder", "lead_sales_remainder", "feature_bank",
            };

            foreach (var rawW in workers)
            {
                if (rawW is not Dictionary<string, object> w) return false;
                var optional = 0;
                foreach (var key in optionalKeys) if (w.ContainsKey(key)) optional++;

                if (w.ContainsKey("feature_bank") && !OfficeClock.ValidFeatureBank(w["feature_bank"])) return false;
                if (w.ContainsKey("worker_id"))
                {
                    if (w["worker_id"] is not string wid) return false;
                    if (wid != "" && !Hiring.ValidId(wid)) return false;
                }
                if (w.ContainsKey("needs") && !CrewNeeds.Valid(w["needs"])) return false;
                var widStr = w.GetString("worker_id", "");
                var rolePrefix = widStr.Split('_')[0];
                if (w.ContainsKey("lead_sales_remainder"))
                {
                    if (rolePrefix != "sales" || !IsNum(w["lead_sales_remainder"], 0, 19)) return false;
                    var lv = Convert.ToDouble(w["lead_sales_remainder"]);
                    if ((int)lv != lv) return false;
                }
                if (w.ContainsKey("sales_remainder"))
                {
                    if (rolePrefix != "sales" || !IsNum(w["sales_remainder"], 0, 24)) return false;
                    var sv = Convert.ToDouble(w["sales_remainder"]);
                    if ((int)sv != sv) return false;
                }
                if (w.ContainsKey("snack_after") && !IsNum(w["snack_after"], 0, 1440)) return false;
                if (w.ContainsKey("credits"))
                {
                    if (w["credits"] is not Dictionary<string, object> credits) return false;
                    foreach (var kv in credits)
                        if ((kv.Key != "support" && kv.Key != "project") || kv.Value is not bool b || !b) return false;
                }
                if (w.ContainsKey("ot"))
                {
                    var ot = w["ot"]?.ToString();
                    if (ot != "weekend" && ot != "afterhours") return false;
                }
                if (w.ContainsKey("work_task"))
                {
                    var wt = w["work_task"]?.ToString();
                    if (wt != "" && wt != "support" && wt != "project" && wt != "marketing") return false;
                }
                if (w.GetString("work_task", "") == "marketing" && rolePrefix != "sales") return false;
                if (rolePrefix == "sales")
                {
                    var dty = w.GetString("duty", "auto");
                    var wt = w.GetString("work_task", "");
                    if ((dty != "auto" && dty != "off") || (wt != "" && wt != "marketing")
                        || w.GetDouble("work", 0.0) != 0.0 || w.GetDict("credits").Count > 0
                        || (w.ContainsKey("bank") && w["bank"] is not Dictionary<string, object>)
                        || (w.ContainsKey("bank") && w.GetDict("bank").Count > 0)) return false;
                }
                if (w.ContainsKey("bank"))
                {
                    if (w["bank"] is not Dictionary<string, object> bank) return false;
                    foreach (var kv in bank)
                    {
                        if ((kv.Key != "support" && kv.Key != "project") || kv.Key == w.GetString("work_task", "")
                            || !IsNum(kv.Value, 0, 60) || Convert.ToDouble(kv.Value) >= 60.0) return false;
                    }
                }
                if (w.Count != 8 + optional || Array.IndexOf(Duties, w.GetString("duty", "auto")) < 0
                    || (w.ContainsKey("completed") && w["completed"] is not bool)
                    || Array.IndexOf(Modes, w.GetString("mode", "")) < 0) return false;

                var goal = w.GetString("goal", "");
                if (goal == "sofa" || goal == "snack")
                {
                    if (!w.TryGetValue("social_id", out var sidObj) || sidObj is not string sid
                        || string.IsNullOrEmpty(sid) || sid.Length > 128 || claimed.Contains(sid)) return false;
                    var mode = w.GetString("mode", "");
                    if (mode != "walking" && mode != "break") return false;
                    claimed.Add(sid);
                }
                else if (w.ContainsKey("social_id")) return false;

                if (Array.IndexOf(Goals, goal) < 0) return false;
                if (!IsNum(w.GetOrDefault("work", -1), 0, 60) || w.GetDouble("work", 0) >= 60.0) return false;
                if (!IsNum(w.GetOrDefault("need", -1), 0, 200)) return false;
                if (!IsNum(w.GetOrDefault("pause", -1), 0, 50) || !IsNum(w.GetOrDefault("speed", -1), 0, 1)) return false;
                if (!ValidPoint(new List<object> { w.GetOrDefault("x"), w.GetOrDefault("z") }, layout)) return false;
                if (w.ContainsKey("defer_until") && !IsNum(w["defer_until"], 0, 1212)) return false;

                if (w.ContainsKey("nav"))
                {
                    if (w["nav"] is not Dictionary<string, object> n) return false;
                    if (n.Count != 4 + (n.ContainsKey("blocked") ? 1 : 0) || !IsNum(n.GetOrDefault("revision", -1), 0, 1e9)) return false;
                    if (n.ContainsKey("blocked") && (n["blocked"] is not bool bl || !bl)) return false;
                    if (!ValidPoint(n.GetOrDefault("target"), layout)) return false;
                    if (n.GetOrDefault("path") is not List<object> pathList || pathList.Count > 1600) return false;
                    if (Array.IndexOf(Goals, n.GetString("goal", "")) < 0) return false;
                    foreach (var pt in pathList) if (!ValidPoint(pt, layout)) return false;
                }
                if (goal == "coffee")
                {
                    if (coffee) return false;
                    coffee = true;
                }
            }
            return true;
        }

        public void ResetCrew()
        {
            CoffeeUser = -1;
            Revision = -1;
            CachedStudio = new Dictionary<string, object>();
            FounderVisualPos = InfVec();
            FounderVisualActive = false;
            VisualTime = 0f;
            _cachedUrgent = false;
            _cachedInsolvencyBoost = 0f;
            WalkStepPhase = 0f;
            _pendingStepPulse = false;
            _pendingStepCadence = 1f;
            for (var i = 0; i < VisualValid.Count; i++)
            {
                VisualValid[i] = false;
                VisualSpeed[i] = 0f;
                VisualOffsets[i] = Vector3.zero;
            }
            for (var i = 0; i < HeadLookAngles.Count; i++) HeadLookAngles[i] = Vector2.zero;
            for (var i = 0; i < CoffeeCarryTimer.Count; i++)
            {
                CoffeeCarryTimer[i] = 0f;
                PrevDrinkingCoffee[i] = false;
            }
            for (var i = 0; i < SocialPartners.Count; i++) SocialPartners[i] = -1;
            for (var i = 0; i < ChairSlideT.Count; i++) ChairSlideT[i] = 0f;
            for (var i = 0; i < VisualDuties.Count; i++) VisualDuties[i] = "";
            for (var i = 0; i < _queuedClips.Count; i++) _queuedClips[i] = "";
            for (var i = 0; i < _animFresh.Count; i++) _animFresh[i] = true;
            gameObject.SetActive(false);
            Records.Clear();
            foreach (var anim in Animators)
            {
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    anim.Rebind();
                    if (anim.gameObject.activeInHierarchy) anim.Update(0f);
                }
            }
        }

        private void EnsurePresentArrays(int kind)
        {
            while (VisualValid.Count <= kind)
            {
                var idx = VisualValid.Count;
                var fb = idx < Records.Count
                    ? new Vector3((float)Records[idx].GetDouble("x", 0), 0f, (float)Records[idx].GetDouble("z", 0))
                    : Vector3.zero;
                VisualPos.Add(fb);
                VisualValid.Add(false);
                VisualSpeed.Add(0f);
                VisualOffsets.Add(Vector3.zero);
            }
            while (HeadLookAngles.Count <= kind) HeadLookAngles.Add(Vector2.zero);
            while (CoffeeCarryTimer.Count <= kind) CoffeeCarryTimer.Add(0f);
            while (PrevDrinkingCoffee.Count <= kind) PrevDrinkingCoffee.Add(false);
            while (SocialPartners.Count <= kind) SocialPartners.Add(-1);
            while (ChairSlideT.Count <= kind) ChairSlideT.Add(0f);
            while (OverheadIcons.Count <= kind) OverheadIcons.Add(null);
            while (WorkerComplaints.Count <= kind) WorkerComplaints.Add("");
            while (VisualDuties.Count <= kind) VisualDuties.Add("");
            while (_queuedClips.Count <= kind) _queuedClips.Add("");
            while (_animFresh.Count <= kind) _animFresh.Add(true);
        }

        private static void PxDot(Texture2D tex, int cx, int cy, float r, Color col)
        {
            var ri = Mathf.CeilToInt(r);
            for (var dy = -ri; dy <= ri; dy++)
            {
                for (var dx = -ri; dx <= ri; dx++)
                {
                    var px = cx + dx;
                    var py = cy + dy;
                    if (px < 0 || py < 0 || px >= 32 || py >= 32) continue;
                    if (dx * dx + dy * dy <= r * r) tex.SetPixel(px, 31 - py, col);
                }
            }
        }

        private static void PxRect(Texture2D tex, int x0, int y0, int w, int h, Color col)
        {
            for (var py = Mathf.Max(0, y0); py < Mathf.Min(32, y0 + h); py++)
                for (var px = Mathf.Max(0, x0); px < Mathf.Min(32, x0 + w); px++)
                    tex.SetPixel(px, 31 - py, col);
        }

        private static Sprite OverheadSprite(string kind)
        {
            if (OverheadSprites.TryGetValue(kind, out var cached) && cached != null) return cached;
            var ring = Hex("#38bdf8");
            switch (kind)
            {
                case "heat": ring = Hex("#ef4444"); break;
                case "noise": ring = Hex("#f59e0b"); break;
                case "both": ring = Hex("#f43f5e"); break;
                case "coffee": ring = Hex("#d97706"); break;
                case "social": ring = Hex("#14b8a6"); break;
            }
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            var clearPixels = new Color[size * size];
            tex.SetPixels(clearPixels);

            PxDot(tex, 16, 16, 14.5f, ring);
            PxDot(tex, 16, 16, 12.2f, new Color(0.09f, 0.13f, 0.20f, 0.92f));
            switch (kind)
            {
                case "heat":
                    PxRect(tex, 14, 7, 4, 12, Hex("#fca5a5"));
                    PxDot(tex, 16, 21, 4.2f, Hex("#ef4444"));
                    PxRect(tex, 15, 11, 2, 9, Hex("#ef4444"));
                    break;
                case "noise":
                    PxRect(tex, 8, 13, 4, 6, Hex("#fde68a"));
                    PxRect(tex, 12, 10, 2, 12, Hex("#fde68a"));
                    PxDot(tex, 19, 16, 2.2f, Hex("#f59e0b"));
                    PxRect(tex, 21, 11, 2, 10, Hex("#fbbf24"));
                    PxRect(tex, 24, 8, 2, 16, Hex("#f59e0b"));
                    break;
                case "both":
                    PxRect(tex, 10, 8, 3, 11, Hex("#fca5a5"));
                    PxDot(tex, 11, 21, 3.3f, Hex("#ef4444"));
                    PxRect(tex, 18, 10, 2, 12, Hex("#fbbf24"));
                    PxRect(tex, 22, 8, 2, 16, Hex("#f59e0b"));
                    break;
                case "coffee":
                    PxRect(tex, 10, 14, 11, 10, Hex("#fef3c7"));
                    PxRect(tex, 21, 16, 3, 5, Hex("#fcd34d"));
                    PxRect(tex, 11, 15, 9, 3, Hex("#92400e"));
                    PxRect(tex, 12, 9, 2, 3, Hex("#e2e8f0"));
                    PxRect(tex, 17, 8, 2, 4, Hex("#e2e8f0"));
                    break;
                case "social":
                    PxRect(tex, 8, 10, 16, 11, Hex("#ccfbf1"));
                    PxRect(tex, 11, 21, 4, 3, Hex("#ccfbf1"));
                    PxDot(tex, 12, 15, 1.3f, Hex("#0f766e"));
                    PxDot(tex, 16, 15, 1.3f, Hex("#0f766e"));
                    PxDot(tex, 20, 15, 1.3f, Hex("#0f766e"));
                    break;
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            OverheadSprites[kind] = sp;
            return sp;
        }

        public static Dictionary<string, object> GaitProfile(Dictionary<string, object> needs, bool urgent = false, float distressBoost = 0f)
        {
            var energy = needs != null ? (float)needs.GetDouble("energy", 80.0) : 80f;
            var stress = needs != null ? (float)needs.GetDouble("stress", 20.0) : 20f;
            if (!float.IsFinite(energy)) energy = 80f;
            if (!float.IsFinite(stress)) stress = 20f;
            energy = Mathf.Clamp(energy, 0f, 100f);
            stress = Mathf.Clamp(stress, 0f, 100f);
            var boost = float.IsFinite(distressBoost) ? Mathf.Max(0f, distressBoost) : 0f;
            var effectiveStress = Mathf.Clamp(stress + boost, 0f, 100f);
            if (urgent)
                return new Dictionary<string, object> { ["cadence"] = 1.24f, ["lean_x"] = 0.085f, ["slouch"] = 0f, ["tag"] = "urgent" };
            if (boost >= 12f)
            {
                var anxiety = Mathf.Clamp(Mathf.Max((45f - energy) / 45f, Mathf.Max((effectiveStress - 50f) / 50f, boost / 40f)), 0.2f, 1f);
                return new Dictionary<string, object>
                {
                    ["cadence"] = Mathf.Lerp(0.88f, 0.80f, anxiety),
                    ["lean_x"] = Mathf.Lerp(0.04f, 0.072f, anxiety),
                    ["slouch"] = Mathf.Lerp(0.025f, 0.052f, anxiety),
                    ["tag"] = boost >= 20f ? "anxious" : "tired",
                };
            }
            if (energy <= 45f || effectiveStress >= 55f)
            {
                var fatigue = Mathf.Clamp01(Mathf.Max((45f - energy) / 45f, (effectiveStress - 55f) / 45f));
                return new Dictionary<string, object>
                {
                    ["cadence"] = Mathf.Lerp(0.89f, 0.82f, fatigue),
                    ["lean_x"] = Mathf.Lerp(0.035f, 0.065f, fatigue),
                    ["slouch"] = Mathf.Lerp(0.02f, 0.045f, fatigue),
                    ["tag"] = "tired",
                };
            }
            if (energy >= 75f && effectiveStress <= 25f)
                return new Dictionary<string, object> { ["cadence"] = 1.10f, ["lean_x"] = 0.02f, ["slouch"] = 0f, ["tag"] = "energetic" };
            return new Dictionary<string, object> { ["cadence"] = 1.0f, ["lean_x"] = 0.015f, ["slouch"] = 0f, ["tag"] = "normal" };
        }

        public static Vector2 ComputeHeadLook(Vector3 origin, float heading, Vector3 target, float maxRange = HeadLookRange)
        {
            if (!IsFinite(origin) || !IsFinite(target) || !float.IsFinite(heading) || maxRange <= 0f)
                return Vector2.zero;
            var to = target - origin;
            var horizSq = to.x * to.x + to.z * to.z;
            if (horizSq < 0.0004f || horizSq > maxRange * maxRange) return Vector2.zero;
            var desiredYaw = Mathf.Atan2(to.x, to.z);
            var relYaw = WrapAngle(desiredYaw - heading);
            if (Mathf.Abs(relYaw) > 1.75f) return Vector2.zero;
            var pitch = Mathf.Atan2(-to.y, Mathf.Max(Mathf.Sqrt(horizSq), 0.25f));
            return new Vector2(Mathf.Clamp(relYaw, -HeadYawMax, HeadYawMax), Mathf.Clamp(pitch, -HeadPitchMax, HeadPitchMax));
        }

        public float ConsumeStepPulse()
        {
            if (!_pendingStepPulse) return 0f;
            _pendingStepPulse = false;
            return _pendingStepCadence;
        }

        public Vector3 GetVisualPos(int kind)
        {
            if (kind >= 0 && kind < VisualValid.Count && VisualValid[kind])
                return VisualPos[kind] + VisualOffsets[kind];
            if (kind >= 0 && kind < Records.Count)
                return new Vector3((float)Records[kind].GetDouble("x", 0), 0f, (float)Records[kind].GetDouble("z", 0));
            return Vector3.zero;
        }

        public void SetFounderVisualPos(Vector3 pos, bool active = true)
        {
            if (active && IsFinite(pos))
            {
                FounderVisualPos = new Vector3(pos.x, 0f, pos.z);
                FounderVisualActive = true;
            }
            else
            {
                FounderVisualPos = InfVec();
                FounderVisualActive = false;
            }
        }

        public bool ReserveFounderCoffee()
        {
            if (CoffeeUser >= 0) return false;
            CoffeeUser = -2;
            return true;
        }

        public void ReleaseFounderCoffee()
        {
            if (CoffeeUser == -2) CoffeeUser = -1;
        }

        public Vector3 WaitingPlace(int i)
        {
            if (i < 2) return Rest[i];
            var n = i - 2;
            return new Vector3(-0.52f + (n % 5) * 0.58f, 0f, 0.43f + ((n / 5) % 5) * 0.48f);
        }

        public string Status(int kind)
        {
            if (!gameObject.activeSelf || kind < 0 || kind >= Records.Count || kind >= Members.Count || Members[kind].Count == 0)
                return "away";
            return Records[kind].GetString("mode", "away");
        }

        public bool Active(int kind) => (Status(kind) == "work" || Status(kind) == "walking") && Records[kind].GetString("goal", "") == "desk";

        public bool Busy()
        {
            for (var i = 0; i < Records.Count; i++) if (Active(i)) return true;
            return false;
        }

        public float Progress(int kind) => Status(kind) != "away" ? (float)(Records[kind].GetDouble("work", 0.0) / 60.0) : 0f;

        public string DutyFor(int i) => (i >= 0 && i < Records.Count) ? Records[i].GetString("duty", "auto") : "auto";

        public static bool LedShift(Shift sim) => sim.Phase <= 8 && sim.Office.Count > 0 && CeoPolicies.Leader(sim.State) != "";

        public string ProjectedTask(Shift sim, int i)
        {
            if (i < 0 || i >= Records.Count || i >= Members.Count || Members[i].Count == 0) return "";
            var duty = DutyFor(i);
            var role = Members[i].GetString("role", "");
            if (role == "sales") return (duty == "auto" && MarketingSales.Available(sim.State)) ? "marketing" : "";
            var credits = Records[i].GetDict("credits");
            var canSupport = sim.Phase == 8 && sim.Queue > 0 && !credits.ContainsKey("support");
            var job = sim.Office.GetString("job", "");
            var canProject = sim.Phase == 8
                ? (sim.FeaturePoints() < 6 && !credits.ContainsKey("project"))
                : (job == "client" || job == "custom" || job == "product" || job == "contract");

            if (duty == "off") return "";
            if (duty == "support") return canSupport ? "support" : "";
            if (duty == "project") return canProject ? "project" : "";
            if (duty == "auto" && sim.Phase == 8 && (LedShift(sim) || CeoPolicies.SupportRoutingActive(sim.State)))
            {
                if (canSupport && (sim.Queue >= 4 || Records[i].GetString("work_task", "") == "support")) return "support";
                if (canProject) return "project";
                return canSupport ? "support" : "";
            }
            if (duty == "auto" && sim.Phase == 8)
            {
                var preferSupport = SupportRole(role);
                if (canSupport && preferSupport) return "support";
                if (canProject && !preferSupport) return "project";
                if (!canSupport && !canProject) return "";
                for (var j = 0; j < Members.Count; j++)
                {
                    if (j == i || Members[j].Count == 0 || j >= Seats.Count || !IsFinite(Seats[j])) continue;
                    var oRole = Members[j].GetString("role", "");
                    if (oRole == "sales" || SupportRole(oRole) == preferSupport) continue;
                    var oDuty = DutyFor(j);
                    if (oDuty != "off" && oDuty != (preferSupport ? "support" : "project")) return "";
                }
            }
            var supportFirst = duty == "support_first" || (duty == "auto" && SupportRole(role));
            if (canSupport && (supportFirst || !canProject)) return "support";
            return canProject ? "project" : "";
        }

        private static void SwitchTask(Dictionary<string, object> w, string task)
        {
            var cur = w.GetString("work_task", "");
            if (cur == task) return;
            var bank = w.GetDict("bank");
            var work = w.GetDouble("work", 0.0);
            if ((cur == "support" || cur == "project") && work > 0.0) bank[cur] = work;
            w["work"] = bank.GetDouble(task, 0.0);
            bank.Remove(task);
            w["bank"] = bank;
            w["work_task"] = task;
        }

        public bool SetDuty(Shift sim, string id, string duty)
        {
            if (sim.Phase > 8 || Array.IndexOf(Duties, duty) < 0) return false;
            Sync(sim, gameObject.activeSelf);
            for (var i = 0; i < Members.Count; i++)
            {
                if (i < Records.Count && !string.IsNullOrEmpty(id) && Members[i].GetString("id", "") == id)
                {
                    if (Members[i].GetString("role", "") == "sales" && duty != "auto" && duty != "off") return false;
                    Records[i]["duty"] = duty;
                    if (sim.Phase == 8) SwitchTask(Records[i], IsFinite(Seats[i]) ? ProjectedTask(sim, i) : "");
                    return true;
                }
            }
            return false;
        }

        public double StationRate(Shift sim, int i, double minute = -1.0)
        {
            if (i < 0 || i >= StationIds.Count || !IsFinite(Seats[i]) || Members[i].Count == 0) return 0.0;
            return Capacity(sim, i, WorkstationConditions.Measure(sim.State, StationIds[i], minute, Members[i].GetString("trait", "")), MentorFor(i) >= 0);
        }

        private double Capacity(Shift sim, int i, Dictionary<string, object> reading, bool mentored)
        {
            var bonus = mentored ? StaffTraits.Catalog.GetDict("mentor").GetDouble("speed", 1.0) : 1.0;
            return Members[i].GetDouble("rate", 1.0)
                * CompanyEvents.SpeedFactor(sim.State)
                * CrisisDirector.ProductivityMultiplier(sim.State, Members[i].GetString("id", ""))
                * reading.GetDouble("net_speed", 1.0)
                * CrewNeeds.Efficiency(Records[i].GetDict("needs"))
                * Fit[i].GetDouble("factor", 1.0)
                * bonus
                * (LedShift(sim) ? 1.05 : 1.0);
        }

        private Dictionary<string, object> NewWorker(int kind, int day)
        {
            return new Dictionary<string, object>
            {
                ["x"] = (double)Entry.x,
                ["z"] = (double)Entry.z,
                ["goal"] = "entry",
                ["mode"] = "away",
                ["work"] = 0.0,
                ["speed"] = 0.0,
                ["pause"] = 0.0,
                ["need"] = 42.0 * OfficeSchedule.Variation(day, kind, 0),
                ["needs"] = CrewNeeds.Seed(),
                ["work_task"] = "",
                ["bank"] = new Dictionary<string, object>(),
                ["credits"] = new Dictionary<string, object>(),
            };
        }

        public static Dictionary<string, object> ShiftTimes(int day, int i) => OfficeSchedule.ShiftTimes(day, i);

        private void ClearSocial(Dictionary<string, object> w)
        {
            if (!w.ContainsKey("social_id")) return;
            w.Remove("social_id");
            w.Remove("nav");
            w["goal"] = "rest";
            w["mode"] = "idle";
            w["pause"] = 0.0;
        }

        private void Release(int i)
        {
            if (CoffeeUser == i) CoffeeUser = -1;
            if (i < Records.Count) ClearSocial(Records[i]);
        }

        private void OffSlot(int i, Dictionary<string, object> w)
        {
            Release(i);
            if (w.GetString("mode", "") == "away") { w["goal"] = "entry"; return; }
            var p = new Vector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0));
            if (Vector3.Distance(p, Entry) < 0.001f)
            {
                w["mode"] = "away"; w["goal"] = "entry"; w.Remove("nav"); return;
            }
            if (w.GetString("goal", "") != "exit")
            {
                w["goal"] = "exit"; w["mode"] = "walking"; w["pause"] = 0.0; w.Remove("nav");
            }
        }

        public List<int> MentorsNear(Dictionary<string, object> d, string desk)
        {
            var matches = new List<int>();
            foreach (var m in MentorIndices)
            {
                if (m < Members.Count && IsFinite(Seats[m]) && WorkstationConditions.WithinMentorRange(d, desk, StationIds[m]))
                    matches.Add(m);
            }
            return matches;
        }

        public bool AtWork(int i) => Records[i].GetString("mode", "") == "work" && Records[i].GetString("goal", "") == "desk" && DutyFor(i) != "off";

        public int MentorFor(int i)
        {
            if (NearbyMentors.TryGetValue(i, out var list) && AtWork(i))
            {
                foreach (var m in list) if (AtWork(m)) return m;
            }
            return -1;
        }

        public void SyncStations(Shift sim, double minute)
        {
            var d = sim.Studio;
            CachedStudio = d;
            var day = sim.Office.GetInt("day", 1);
            var band = d.GetDict("desk_slots").Count == 0
                ? "dedicated"
                : $"{day}/{HybridDesk.Window(day, minute)}{(minute >= 720.0 && minute < 780.0 ? "/lunch" : "")}";
            var version = d.GetList("log").Count;
            if (Revision == version && StationWindow == band) return;

            StationWindow = band;
            SocialItems = d.GetDict("items");
            SocialIds = new Dictionary<string, List<string>> { ["sofa"] = new List<string>(), ["snack"] = new List<string>() };
            foreach (var kv in SocialItems)
            {
                if (kv.Value is Dictionary<string, object> item)
                {
                    var k = item.GetString("kind", "");
                    if (SocialIds.TryGetValue(k, out var list)) list.Add(kv.Key);
                }
            }
            foreach (var list in SocialIds.Values) list.Sort();
            Revision = version;
            Scheduled.Clear();
            LunchHere.Clear();
            foreach (var row in d.GetDict("desk_slots").Values)
            {
                if (row is Dictionary<string, object> rd)
                    foreach (var who in rd.Values) Scheduled[who?.ToString() ?? ""] = true;
            }
            if (minute >= 720.0 && minute < 780.0)
            {
                foreach (var who in Scheduled.Keys)
                {
                    if (HybridDesk.StationFor(d, who, day, 719.0) != "" && HybridDesk.StationFor(d, who, day, 780.0) != "")
                        LunchHere[who] = true;
                }
            }

            for (var i = 0; i < Members.Count; i++)
            {
                while (Seats.Count <= i) { Seats.Add(InfVec()); Headings.Add(Mathf.PI); Rates.Add(0f); Paths.Add(new List<Vector3>()); }
                Seats[i] = InfVec();
                Rates[i] = 0f;
                Paths[i] = new List<Vector3>();
                var who = Members[i].GetString("id", "");
                var id = HybridDesk.StationFor(d, who, day, minute);
                var prev = i < StationIds.Count ? StationIds[i] : "";
                while (Fit.Count <= i) Fit.Add(new Dictionary<string, object>());
                Fit[i] = StaffExpectations.Measure(sim.State, Members[i], id);

                if (prev != id && Records[i].GetDict("nav").Count > 0)
                {
                    var ng = Records[i].GetDict("nav").GetString("goal", "");
                    if ((ng == "desk" || ng == "entry") && (prev != "" || id == ""))
                        Records[i].Remove("nav");
                }
                while (StationIds.Count <= i) StationIds.Add("");
                StationIds[i] = id;
                if (i < Chairs.Count) Chairs[i].SetActive(id == "");

                if (id != "" && StudioLayout.Computer(d, id).Count > 0)
                {
                    var item = d.GetDict("items").GetDict(id);
                    var f = StudioLayout.Footprint(item);
                    var seatSys = StudioNavigation.Scoped(d)
                        ? StudioNavigation.SeatSpot(d, ToSys(Entry), item)
                        : StudioNavigation.Approach(d, ToSys(Entry), f);
                    var seat = ToUnity(seatSys);
                    if (IsFinite(seat))
                    {
                        var face = ToUnity(StudioLayout.Ground(new System.Numerics.Vector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f))) - seat;
                        Seats[i] = seat;
                        Headings[i] = Mathf.Atan2(face.x, face.z);
                        Rates[i] = (float)(StudioLayout.Speed(d, id) * Members[i].GetDouble("rate", 1.0) * Fit[i].GetDouble("factor", 1.0));
                        var n = Records[i].GetDict("nav");
                        var ng = n.GetString("goal", "");
                        if (ng == "desk" || ng == "entry")
                        {
                            var tgt = n.GetList("target");
                            if (tgt.Count == 2)
                            {
                                var tv = new Vector3(Convert.ToSingle(tgt[0]), 0f, Convert.ToSingle(tgt[1]));
                                if (Vector3.Distance(seat, tv) > 0.001f) Records[i].Remove("nav");
                            }
                        }
                    }
                }
                if (IsFinite(Seats[i]) && Records[i].GetString("mode", "") == "work" && Records[i].GetString("goal", "") == "desk")
                {
                    var here = new Vector3((float)Records[i].GetDouble("x", 0), 0f, (float)Records[i].GetDouble("z", 0));
                    if (Vector3.Distance(here, Seats[i]) > 0.001f) { Records[i]["mode"] = "walking"; Records[i].Remove("nav"); }
                }
                if (!IsFinite(Seats[i]) && Records[i].GetString("goal", "") == "desk")
                {
                    Records[i]["mode"] = "idle"; Records[i]["goal"] = "rest";
                }
                if (i < Desks.Count && IsFinite(Seats[i]))
                {
                    Desks[i].transform.localPosition = Seats[i];
                    Desks[i].transform.localRotation = Quaternion.AngleAxis((Headings[i] - Mathf.PI) * Mathf.Rad2Deg, Vector3.up);
                }
            }

            MentorIndices.Clear();
            WorkOrder.Clear();
            NearbyMentors.Clear();
            for (var i = 0; i < Members.Count; i++)
            {
                if (Members[i].GetString("trait", "") == "mentor") MentorIndices.Add(i);
                else if (Members[i].Count > 0) WorkOrder.Add(i);
            }
            foreach (var i in WorkOrder)
            {
                if (IsFinite(Seats[i]) && StaffExpectations.Level(Members[i]) == "junior")
                    NearbyMentors[i] = MentorsNear(d, StationIds[i]);
            }
            var ordered = new List<int>(MentorIndices);
            ordered.AddRange(WorkOrder);
            WorkOrder = ordered;
        }

        public void Sync(Shift sim, bool enabled, double at = -1.0) => SyncInternal(sim, enabled, at, true);

        private void SyncInternal(Shift sim, bool enabled, double at, bool snapVisual)
        {
            var present = sim.Phase <= 8 && (sim.Role || sim.Staff > 0 || sim.Roster.Count > 0) && sim.Office.Count > 0;
            gameObject.SetActive(enabled && present);
            if (!present)
            {
                foreach (var body in People) body.SetActive(false);
                foreach (var baseGo in Desks) baseGo.SetActive(false);
                Members.Clear();
                if (CoffeeUser != -2) CoffeeUser = -1;
                Records.Clear();
                Revision = -1;
                return;
            }
            if (!StudioNavigation.Scoped(sim.Studio)) sim.EnsureLayoutScope();
            var office = sim.Office;
            var day = office.GetInt("day", 1);
            var crewDict = office.GetDict("crew");
            if (crewDict.GetInt("day", 0) != day)
            {
                Revision = -1;
                var prevList = crewDict.GetList("workers");
                var renewed = new List<object>();
                for (var i = 0; i < prevList.Count; i++)
                {
                    var row = NewWorker(i, day);
                    if (prevList[i] is Dictionary<string, object> pw)
                    {
                        if (pw.ContainsKey("worker_id")) row["worker_id"] = pw["worker_id"];
                        if (pw.ContainsKey("duty")) row["duty"] = pw["duty"];
                        if (pw.ContainsKey("needs")) row["needs"] = CrewNeeds.NextDay(pw.GetDict("needs"));
                    }
                    renewed.Add(row);
                }
                crewDict = new Dictionary<string, object> { ["day"] = day, ["workers"] = renewed };
                office["crew"] = crewDict;
            }

            if (Revision < 0 || CachedRosterSize != sim.Roster.Count || CachedHrRevision != sim.HrRevision
                || Members.Count < 2 || CachedSys != sim.Role || CachedDev != (sim.Staff > 0))
            {
                CachedRosterSize = sim.Roster.Count;
                CachedHrRevision = sim.HrRevision;
                CachedSys = sim.Role;
                CachedDev = sim.Staff > 0;
                Members = sim.Employees();
                HasWorkers = Members.Any(p => p.Count > 0);
                EnsurePeople(Members.Count);
                Revision = -1;
            }
            gameObject.SetActive(enabled && HasWorkers);

            var rawWorkers = crewDict.GetList("workers");
            Records = new List<Dictionary<string, object>>();
            foreach (var rw in rawWorkers)
                if (rw is Dictionary<string, object> wd) Records.Add(wd);
            if (Records.Count > Members.Count) Records.RemoveRange(Members.Count, Records.Count - Members.Count);
            while (Records.Count < Members.Count) Records.Add(NewWorker(Records.Count, day));
            crewDict["workers"] = Records.Cast<object>().ToList();

            for (var i = 0; i < Members.Count; i++)
            {
                var id = Members[i].GetString("id", "");
                var w = Records[i];
                if (id == "")
                {
                    if (i >= 2 || (i < CoatRoles.Count && CoatRoles[i] != "" && CoatRoles[i] != "base")) RetireBody(i);
                    if (w.GetString("worker_id", null) != "" || w.GetString("mode", "") != "away" || w.ContainsKey("needs"))
                        Records[i] = VacantRecord();
                    if (i < Paths.Count) Paths[i].Clear();
                    continue;
                }
                if (w.ContainsKey("worker_id") && w.GetString("worker_id", "") != id) Records[i] = NewWorker(i, day);
                Records[i]["worker_id"] = id;
                ApplyCoat(i, Members[i].GetString("role", ""), id);
            }

            if (at < 0.0) at = office.GetDouble("minute", 540.0);
            _cachedUrgent = IsUrgent(sim, at);
            _cachedInsolvencyBoost = (float)InsolvencyTracker.StressBoost(sim.State);
            if (snapVisual) { WalkStepPhase = 0f; _pendingStepPulse = false; _pendingStepCadence = 1f; }
            SyncStations(sim, at);
            if (CoffeeUser != -2) CoffeeUser = -1;

            for (var i = 0; i < Members.Count; i++)
            {
                var w = Records[i];
                if (Members[i].Count == 0) { ClearSocial(w); continue; }
                if (!w.ContainsKey("credits"))
                    w["credits"] = w.GetBool("completed", false)
                        ? new Dictionary<string, object> { ["support"] = true, ["project"] = true }
                        : new Dictionary<string, object>();
                if (!w.ContainsKey("needs")) w["needs"] = CrewNeeds.Seed();
                OfficeClock.ApplyOvertimeCost(sim.State, w, Members[i]);
                if (w.ContainsKey("social_id"))
                {
                    if (SocialItems.GetDict(w.GetString("social_id", "")).GetString("kind", "") != w.GetString("goal", ""))
                        ClearSocial(w);
                    else if (w.GetDict("nav").GetInt("revision", -1) != Revision)
                        w["mode"] = "walking";
                }
                if (ProductPortfolio.Pending(sim.State).Count > 0 || sim.Phase == 7
                    || (CalendarLedger.IsWeekend(day) && !OfficeClock.OnOvertime(sim.State, Members[i].GetString("id", ""), "weekend")))
                {
                    Release(i);
                    w["mode"] = "away"; w["goal"] = "entry"; w["x"] = (double)Entry.x; w["z"] = (double)Entry.z; w.Remove("nav");
                }
                else if (Scheduled.ContainsKey(Members[i].GetString("id", "")) && StationIds[i] == "" && !LunchHere.ContainsKey(Members[i].GetString("id", "")))
                {
                    OffSlot(i, w);
                }
                if (!w.ContainsKey("bank")) w["bank"] = new Dictionary<string, object>();
                if (!w.ContainsKey("work_task"))
                {
                    var old = w.GetString("duty", "auto");
                    w["work_task"] = w.GetDouble("work", 0.0) > 0.0
                        ? ((old == "support" || old == "project") ? old : (SupportRole(Members[i].GetString("role", "")) ? "support" : "project"))
                        : "";
                }
                if (!Scheduled.ContainsKey(Members[i].GetString("id", "")) && !w.ContainsKey("nav")
                    && w.GetString("mode", "") != "away" && at >= OfficeClock.Close)
                {
                    Release(i);
                    w["mode"] = "away"; w["goal"] = "exit"; w["x"] = (double)Entry.x; w["z"] = (double)Entry.z;
                }
                if (w.GetString("mode", "") == "away")
                {
                    var g = w.GetString("goal", "");
                    if (g != "entry" && g != "exit") { w["goal"] = "entry"; w["x"] = (double)Entry.x; w["z"] = (double)Entry.z; }
                }
                if (w.GetString("goal", "") == "coffee") CoffeeUser = i;
            }
            crewDict["workers"] = Records.Cast<object>().ToList();

            if (snapVisual)
            {
                for (var i = 0; i < People.Count; i++)
                {
                    EnsurePresentArrays(i);
                    CoffeeCarryTimer[i] = 0f;
                    PrevDrinkingCoffee[i] = false;
                    HeadLookAngles[i] = Vector2.zero;
                    SocialPartners[i] = -1;
                }
            }
            RefreshSocialPartners();
            for (var i = 0; i < People.Count; i++)
            {
                var hired = i < Members.Count && Members[i].Count > 0;
                if (i < WorkerComplaints.Count)
                {
                    WorkerComplaints[i] = (hired && enabled && i < StationIds.Count && StationIds[i] != "")
                        ? WorkstationConditions.Measure(sim.State, StationIds[i], at, Members[i].GetString("trait", "")).GetString("complaint", "")
                        : "";
                }
                People[i].SetActive(hired && Records[i].GetString("mode", "away") != "away");
                if (i < Desks.Count) Desks[i].SetActive(hired && i < Seats.Count && IsFinite(Seats[i]));
                if (hired && enabled) DrawWorker(i, 0f, snapVisual);
            }
        }

        public Dictionary<string, object> GetGaitProfile(int kind)
        {
            if (kind < 0 || kind >= Records.Count) return GaitProfile(null, false, _cachedInsolvencyBoost);
            return GaitProfile(Records[kind].GetDict("needs"), _cachedUrgent, _cachedInsolvencyBoost);
        }

        public Vector2 GetHeadLook(int kind) => (kind >= 0 && kind < HeadLookAngles.Count) ? HeadLookAngles[kind] : Vector2.zero;

        public bool IsCarryingCoffee(int kind) => kind >= 0 && kind < CoffeeCarryTimer.Count && CoffeeCarryTimer[kind] > 0f;

        public int GetSocialPartner(int kind) => (kind >= 0 && kind < SocialPartners.Count) ? SocialPartners[kind] : -1;

        public Vector3 GetPassingOffset(int kind) => (kind >= 0 && kind < VisualOffsets.Count) ? VisualOffsets[kind] : Vector3.zero;

        private static bool ApplyBoneEulerOffset(Transform bone, Vector3 eulerOffsetRad, Vector3? posOffset = null)
        {
            if (bone == null || !IsFinite(eulerOffsetRad)) return false;
            var deltaQ = Quaternion.Euler(eulerOffsetRad * Mathf.Rad2Deg);
            bone.localRotation = (bone.localRotation * deltaQ).normalized;
            if (posOffset.HasValue && IsFinite(posOffset.Value) && posOffset.Value.sqrMagnitude > 0f)
                bone.localPosition += posOffset.Value;
            return true;
        }

        private void UpdateCoffeeCarry(int kind, Dictionary<string, object> w, float delta, bool snap)
        {
            EnsurePresentArrays(kind);
            if (snap)
            {
                CoffeeCarryTimer[kind] = 0f;
                PrevDrinkingCoffee[kind] = false;
                return;
            }
            var mode = w.GetString("mode", "away");
            var goal = w.GetString("goal", "");
            var atCoffee = mode == "break" && goal == "coffee";
            if (atCoffee)
            {
                PrevDrinkingCoffee[kind] = true;
                CoffeeCarryTimer[kind] = 0f;
                return;
            }
            var carryGoal = goal == "desk" || goal == "sofa" || goal == "rest" || goal == "window" || goal == "aisle";
            var stoppedCarrying = mode == "work" || mode == "away" || goal == "exit" || goal == "snack"
                || (mode == "break" && (goal == "sofa" || goal == "snack")) || !carryGoal;
            if (stoppedCarrying)
            {
                CoffeeCarryTimer[kind] = 0f;
                PrevDrinkingCoffee[kind] = false;
                return;
            }
            if (PrevDrinkingCoffee[kind])
            {
                PrevDrinkingCoffee[kind] = false;
                if (mode == "walking" && carryGoal)
                    CoffeeCarryTimer[kind] = CoffeeCarrySeconds;
            }
            if (CoffeeCarryTimer[kind] > 0f && delta > 0f)
            {
                CoffeeCarryTimer[kind] = Mathf.Max(0f, CoffeeCarryTimer[kind] - delta);
                if (mode == "idle" && CoffeeCarryTimer[kind] <= 0f)
                    CoffeeCarryTimer[kind] = 0f;
            }
        }

        private Vector2 HeadLookTarget(int kind, Dictionary<string, object> w, Vector3 basePos, float heading)
        {
            var mode = w.GetString("mode", "away");
            var goal = w.GetString("goal", "");
            if (mode == "walking")
            {
                var best = Vector2.zero;
                var bestDist = HeadLookRange + 0.0001f;
                if (FounderVisualActive && IsFinite(FounderVisualPos))
                {
                    var df = Vector3.Distance(basePos, FounderVisualPos);
                    if (df <= HeadLookRange && df > 0.05f)
                    {
                        var lookF = ComputeHeadLook(basePos, heading, FounderVisualPos, HeadLookRange);
                        if (lookF.sqrMagnitude > 0.0001f)
                        {
                            best = lookF;
                            bestDist = df;
                        }
                    }
                }
                for (var other = 0; other < Records.Count; other++)
                {
                    if (other == kind || Records[other].GetString("mode", "away") == "away") continue;
                    if (other < Members.Count && Members[other].Count == 0) continue;
                    var oPos = GetVisualPos(other);
                    var d = Vector3.Distance(basePos, oPos);
                    if (d <= HeadLookRange && d < bestDist && d > 0.05f)
                    {
                        var lookO = ComputeHeadLook(basePos, heading, oPos, HeadLookRange);
                        if (lookO.sqrMagnitude > 0.0001f)
                        {
                            best = lookO;
                            bestDist = d;
                        }
                    }
                }
                return best;
            }
            var partner = GetSocialPartner(kind);
            if (partner >= 0)
                return ComputeHeadLook(basePos, heading, GetVisualPos(partner), SocialRange + 0.2f);
            if (mode == "work")
            {
                var phase = VisualTime * 0.75f + kind * 1.73f;
                return new Vector2(
                    Mathf.Clamp(Mathf.Sin(phase) * 0.09f, -HeadYawMax, HeadYawMax),
                    Mathf.Clamp(0.06f + Mathf.Sin(phase * 0.6f) * 0.04f, -HeadPitchMax, HeadPitchMax));
            }
            if (mode == "idle" || goal == "window" || goal == "rest" || goal == "aisle" || mode == "break")
            {
                var phase = VisualTime * 0.52f + kind * 2.17f;
                var yawAmp = goal == "window" ? 0.22f : 0.16f;
                return new Vector2(
                    Mathf.Clamp(Mathf.Sin(phase) * yawAmp, -HeadYawMax, HeadYawMax),
                    Mathf.Clamp(Mathf.Cos(phase * 0.7f) * 0.05f, -HeadPitchMax, HeadPitchMax));
            }
            return Vector2.zero;
        }

        private Vector3 Target(int kind, string goal)
        {
            if (goal == "exit") return Entry;
            if (goal == "entry") return (kind < Seats.Count && IsFinite(Seats[kind])) ? Seats[kind] : WaitingPlace(kind);
            if ((goal == "coffee" || goal == "sofa" || goal == "snack") && kind < Records.Count)
            {
                var n = Records[kind].GetDict("nav");
                if (n.GetString("goal", "") == goal && n.GetInt("revision", -1) == Revision)
                {
                    var tgt = n.GetList("target");
                    if (tgt.Count == 2)
                        return new Vector3(Convert.ToSingle(tgt[0]), 0f, Convert.ToSingle(tgt[1]));
                }
            }
            if (goal == "desk") return kind < Seats.Count ? Seats[kind] : InfVec();
            if (kind >= 2 && goal != "coffee") return WaitingPlace(kind) + new Vector3(0f, 0f, goal == "aisle" ? 0.15f : 0f);
            if (goal == "window") return Window[kind];
            if (goal == "aisle") return Aisle[kind];
            return goal == "coffee" ? Coffee : Rest[kind];
        }

        private Vector3 CoffeeSpot(Dictionary<string, object> layout, Vector3 pos) => CoffeeDevice(layout, pos).spot;

        private (Vector3 spot, string id) CoffeeDevice(Dictionary<string, object> layout, Vector3 pos)
        {
            var items = layout.GetDict("items");
            var keys = items.Keys.ToList();
            keys.Sort(StringComparer.Ordinal);
            foreach (var id in keys)
            {
                var item = items.GetDict(id);
                if (item.GetString("kind", "") == "coffee" && item.GetBool("power", true) && !item.GetBool("fault", false))
                {
                    var spot = ToUnity(StudioNavigation.InteractionSpot(layout, ToSys(pos), item));
                    if (IsFinite(spot)) return (spot, id);
                }
            }
            return (Coffee, "");
        }

        private bool ClaimSocial(Shift sim, Dictionary<string, object> w, string kind, double duration)
        {
            if (!SocialIds.TryGetValue(kind, out var ids)) return false;
            foreach (var id in ids)
            {
                var occupied = false;
                foreach (var other in Records)
                {
                    if (other.GetString("social_id", "") == id)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (occupied) continue;
                var pos = new Vector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0));
                var item = SocialItems.GetDict(id);
                var dest = ToUnity(StudioNavigation.SocialSpot(sim.Studio, ToSys(pos), item));
                if (!IsFinite(dest)) continue;
                var trail = WalkPath(sim.Studio, pos, dest);
                if (trail.Count == 0) continue;
                var pts = new List<object>(trail.Count);
                foreach (var p in trail) pts.Add(new List<object> { (double)p.x, (double)p.z });
                w["social_id"] = id;
                w["goal"] = kind;
                w["mode"] = "walking";
                w["pause"] = duration;
                w["nav"] = new Dictionary<string, object>
                {
                    ["goal"] = kind,
                    ["target"] = new List<object> { (double)dest.x, (double)dest.z },
                    ["revision"] = Revision,
                    ["path"] = pts,
                };
                w.Remove("defer_until");
                return true;
            }
            return false;
        }

        private List<Vector3> WalkPath(Dictionary<string, object> floorPlan, Vector3 pos, Vector3 dest)
        {
            var sysTrail = StudioNavigation.InteractionPath(floorPlan, ToSys(pos), ToSys(dest));
            var trail = new List<Vector3>(sysTrail.Count);
            foreach (var p in sysTrail) trail.Add(ToUnity(p));
            if (trail.Count > 0 || Vector3.Distance(pos, Coffee) > 0.001f) return trail;

            foreach (var near in new[] { new Vector3(1.20f, 0f, -0.24f), new Vector3(0.96f, 0f, -0.24f), new Vector3(1.44f, 0f, -0.24f) })
            {
                if (!StudioNavigation.Open(floorPlan, ToSys(pos), ToSys(near))) continue;
                var nextSys = StudioNavigation.InteractionPath(floorPlan, ToSys(near), ToSys(dest));
                if (nextSys.Count > 0)
                {
                    trail.Add(near);
                    foreach (var p in nextSys) trail.Add(ToUnity(p));
                    break;
                }
            }
            return trail;
        }

        private bool Travel(Shift sim, int i, Dictionary<string, object> w, double dt, double minute)
        {
            var pos = new Vector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0));
            var goal = w.GetString("goal", "");
            var n = w.GetDict("nav");
            var dest = Target(i, goal);
            var cached = w.ContainsKey("nav") && n.GetString("goal", "") == goal && n.GetInt("revision", -1) == Revision;
            if (cached)
            {
                var tgt = n.GetList("target");
                if (tgt.Count == 2)
                    dest = new Vector3(Convert.ToSingle(tgt[0]), 0f, Convert.ToSingle(tgt[1]));
            }
            if (!cached)
            {
                var floorPlan = sim.Studio.Count > 0 ? sim.Studio : StudioLayout.Seed();
                if (goal == "coffee") dest = CoffeeSpot(floorPlan, pos);
                if (goal == "sofa" || goal == "snack")
                {
                    var item = floorPlan.GetDict("items").GetDict(w.GetString("social_id", ""));
                    dest = item.GetString("kind", "") == goal
                        ? ToUnity(StudioNavigation.SocialSpot(floorPlan, ToSys(pos), item))
                        : InfVec();
                    if (!IsFinite(dest))
                    {
                        ClearSocial(w);
                        return false;
                    }
                }
                var trail = WalkPath(floorPlan, pos, dest);
                if (trail.Count == 0 && goal == "coffee" && Vector3.Distance(dest, Coffee) <= 0.001f)
                {
                    foreach (var near in new[] { new Vector3(1.20f, 0f, -0.24f), new Vector3(0.96f, 0f, -0.24f), new Vector3(1.44f, 0f, -0.24f) })
                    {
                        var via = WalkPath(floorPlan, pos, near);
                        if (via.Count == 0) continue;
                        trail = via;
                        if (StudioNavigation.Open(floorPlan, ToSys(near), ToSys(Coffee))) trail.Add(Coffee);
                        else dest = near;
                        break;
                    }
                }
                if (trail.Count == 0 && (goal == "rest" || goal == "window" || goal == "aisle" || (goal == "entry" && !(i < Seats.Count && IsFinite(Seats[i])))))
                {
                    foreach (var alt in new[] { WaitingPlace(i), Aisle[i % 2], Window[i % 2], Entry, pos })
                    {
                        trail = WalkPath(floorPlan, pos, alt);
                        if (trail.Count > 0)
                        {
                            dest = alt;
                            break;
                        }
                    }
                }
                var pts = new List<object>(trail.Count);
                foreach (var p in trail) pts.Add(new List<object> { (double)p.x, (double)p.z });
                n = new Dictionary<string, object>
                {
                    ["goal"] = goal,
                    ["target"] = new List<object> { (double)dest.x, (double)dest.z },
                    ["revision"] = Revision,
                    ["path"] = pts,
                };
                if (trail.Count == 0) n["blocked"] = true;
                w["nav"] = n;
            }

            var remaining = n.GetList("path");
            while (Paths.Count <= i) Paths.Add(new List<Vector3>());
            Paths[i].Clear();
            if (remaining.Count == 0)
            {
                if (n.GetBool("blocked", false) || Vector3.Distance(pos, dest) > 0.001f)
                {
                    w["speed"] = 0.0;
                    w["mode"] = "idle";
                    if (goal == "sofa" || goal == "snack") ClearSocial(w);
                    if (goal == "coffee")
                    {
                        Release(i);
                        w["goal"] = "rest";
                        w["defer_until"] = minute + 4.0;
                    }
                    return false;
                }
                w["speed"] = 0.0;
                return true;
            }

            w["mode"] = "walking";
            var speed = (i % 2 == 0) ? 1.64f : 1.46f;
            var curSpeed = (float)w.GetDouble("speed", 0.0);
            var targetSpeed = IsFinite(dest) ? Mathf.Clamp(Vector3.Distance(pos, dest) * 2.1f, 0.45f, 1.0f) : 0.45f;
            curSpeed = Mathf.MoveTowards(curSpeed, targetSpeed, (float)(dt * 3.6));
            w["speed"] = (double)curSpeed;
            var budget = speed * curSpeed * (float)dt;
            if (goal == "exit")
            {
                var distance = 0f;
                var prev = pos;
                foreach (var rawPt in remaining)
                {
                    if (rawPt is List<object> pt && pt.Count == 2)
                    {
                        var next = new Vector3(Convert.ToSingle(pt[0]), 0f, Convert.ToSingle(pt[1]));
                        distance += Vector3.Distance(prev, next);
                        prev = next;
                    }
                }
                budget = Mathf.Max(budget, distance * (float)dt / Mathf.Max((float)dt, (float)(1080.0 - minute - dt)));
            }

            while (remaining.Count > 0 && budget > 0.000001f)
            {
                if (remaining[0] is not List<object> pt || pt.Count != 2)
                {
                    remaining.RemoveAt(0);
                    continue;
                }
                var point = new Vector3(Convert.ToSingle(pt[0]), 0f, Convert.ToSingle(pt[1]));
                var dist = Vector3.Distance(pos, point);
                if (dist > budget)
                {
                    pos = Vector3.MoveTowards(pos, point, budget);
                    break;
                }
                pos = point;
                budget -= dist;
                remaining.RemoveAt(0);
            }
            w["x"] = (double)pos.x;
            w["z"] = (double)pos.z;
            var lookCount = Mathf.Min(remaining.Count, 12);
            for (var stepIdx = 0; stepIdx < lookCount; stepIdx++)
            {
                if (remaining[stepIdx] is List<object> lpt && lpt.Count == 2)
                    Paths[i].Add(new Vector3(Convert.ToSingle(lpt[0]), 0f, Convert.ToSingle(lpt[1])));
            }
            if (goal == "exit" && remaining.Count == 0) w["mode"] = "away";
            return false;
        }

        private Vector3 PassingOffset(int kind, Vector3 basePos, Vector3 travelDir)
        {
            if (kind < 0 || kind >= Records.Count || Records[kind].GetString("mode", "away") != "walking" || CachedStudio.Count == 0)
                return Vector3.zero;
            const float radius = 0.75f;
            const float maxShift = 0.26f;
            var fwd = new Vector3(travelDir.x, 0f, travelDir.z);
            if (fwd.sqrMagnitude > 0.0001f) fwd = fwd.normalized;
            else fwd = new Vector3(0f, 0f, 1f);
            var rightSide = new Vector3(-fwd.z, 0f, fwd.x);
            var total = Vector3.zero;

            for (var other = 0; other < Records.Count; other++)
            {
                if (other == kind || other >= People.Count || !People[other].activeSelf) continue;
                if (Records[other].GetString("mode", "away") == "away") continue;
                var otherPos = (other < VisualValid.Count && VisualValid[other])
                    ? VisualPos[other]
                    : new Vector3((float)Records[other].GetDouble("x", 0), 0f, (float)Records[other].GetDouble("z", 0));
                var away = new Vector3(basePos.x - otherPos.x, 0f, basePos.z - otherPos.z);
                var d = away.magnitude;
                if (d >= radius) continue;
                var falloff = 1f - d / radius;
                var sideSign = 1f;
                if (d > 0.001f)
                {
                    var lat = Vector3.Dot(away.normalized, rightSide);
                    if (Mathf.Abs(lat) >= 0.15f) sideSign = lat > 0f ? 1f : -1f;
                    else sideSign = kind < other ? 1f : -1f;
                }
                else
                {
                    sideSign = kind < other ? 1f : -1f;
                }
                total += rightSide * (sideSign * falloff * 0.24f);
            }
            if (FounderVisualActive && IsFinite(FounderVisualPos))
            {
                var away = new Vector3(basePos.x - FounderVisualPos.x, 0f, basePos.z - FounderVisualPos.z);
                var d = away.magnitude;
                if (d < radius)
                {
                    var falloff = 1f - d / radius;
                    var sideSign = 1f;
                    if (d > 0.001f)
                    {
                        var lat = Vector3.Dot(away.normalized, rightSide);
                        if (Mathf.Abs(lat) >= 0.15f) sideSign = lat > 0f ? 1f : -1f;
                    }
                    total += rightSide * (sideSign * falloff * 0.24f);
                }
            }
            if (total.magnitude > maxShift) total = total.normalized * maxShift;
            if (total.sqrMagnitude <= 0.000001f) return Vector3.zero;
            if (StudioNavigation.Open(CachedStudio, ToSys(basePos), ToSys(basePos + total))) return total;
            var half = total * 0.5f;
            if (StudioNavigation.Open(CachedStudio, ToSys(basePos), ToSys(basePos + half))) return half;
            return Vector3.zero;
        }

        private static bool IsUrgent(Shift sim, double minute)
        {
            var due = sim.Office.GetDict("deadline");
            return sim.Queue > 3 || (sim.Office.GetString("job", "") != "" && due.Count > 0
                && (due.GetInt("day", 1) - sim.Office.GetInt("day", 1)) * 1440.0 + due.GetDouble("minute", 0.0) - minute <= 60.0);
        }

        private static bool SocialEligible(Dictionary<string, object> w)
        {
            var m = w.GetString("mode", "away");
            var g = w.GetString("goal", "");
            return (m == "break" || m == "idle") && (g == "coffee" || g == "snack" || g == "sofa" || g == "rest" || g == "window" || g == "aisle");
        }

        private void RefreshSocialPartners()
        {
            for (var i = 0; i < Records.Count; i++) { EnsurePresentArrays(i); SocialPartners[i] = -1; }
            for (var i = 0; i < Records.Count; i++)
            {
                if (!SocialEligible(Records[i]) || (i < Members.Count && Members[i].Count == 0)) continue;
                var posI = GetVisualPos(i);
                var best = -1;
                var bestDist = SocialRange + 0.0001f;
                for (var j = 0; j < Records.Count; j++)
                {
                    if (j == i || !SocialEligible(Records[j]) || (j < Members.Count && Members[j].Count == 0)) continue;
                    var d = Vector3.Distance(posI, GetVisualPos(j));
                    if (d <= SocialRange && d < bestDist) { bestDist = d; best = j; }
                }
                SocialPartners[i] = best;
            }
        }

        private void DrawWorker(int kind, float delta, bool snap)
        {
            var body = People[kind];
            var w = Records[kind];
            var logical = new Vector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0));
            EnsurePresentArrays(kind);
            if (delta > 0f && float.IsFinite(delta)) VisualTime += delta;

            var mustSnap = snap || !VisualValid[kind] || w.GetString("mode", "") == "away" || Vector3.Distance(VisualPos[kind], logical) > 1.2f;
            if (mustSnap)
            {
                VisualPos[kind] = logical;
                VisualValid[kind] = true;
                VisualSpeed[kind] = 0f;
                VisualOffsets[kind] = Vector3.zero;
            }
            else if (delta > 0f)
            {
                var prevVis = VisualPos[kind];
                if (w.GetString("mode", "") == "walking")
                {
                    var pace = kind % 2 == 0 ? 2.55f : 2.35f;
                    var oldPace = kind % 2 == 0 ? 1.64f : 1.46f;
                    var alpha = 1f - Mathf.Exp(-delta * 6.8f * pace / oldPace);
                    var candidate = Vector3.MoveTowards(prevVis, Vector3.Lerp(prevVis, logical, alpha), pace * delta);
                    if (CachedStudio.Count > 0 && Vector3.Distance(candidate, prevVis) > 0.001f
                        && !StudioNavigation.Open(CachedStudio, ToSys(prevVis), ToSys(candidate)))
                        candidate = logical;
                    VisualPos[kind] = candidate;
                    VisualSpeed[kind] = Mathf.MoveTowards(VisualSpeed[kind], Vector3.Distance(prevVis, candidate) / Mathf.Max(delta, 0.001f), delta * 5.2f);
                }
                else
                {
                    var candidate = Vector3.Lerp(prevVis, logical, 1f - Mathf.Exp(-delta * 10f));
                    if (Vector3.Distance(candidate, logical) < 0.008f) candidate = logical;
                    VisualPos[kind] = candidate;
                    VisualSpeed[kind] = Mathf.MoveTowards(VisualSpeed[kind], 0f, delta * 6f);
                }
            }

            var basePos = VisualPos[kind];
            var mode = w.GetString("mode", "away");
            var goal = w.GetString("goal", "");
            var lookTarget = Target(kind, goal);
            if (kind < Paths.Count && Paths[kind].Count > 0)
            {
                var ptsObj = new List<object>(Paths[kind].Count);
                foreach (var pt in Paths[kind]) ptsObj.Add(ToSys(pt));
                lookTarget = ToUnity(StudioNavigation.LookAheadPoint(ToSys(basePos), ptsObj, 0.65f));
            }
            var direction = IsFinite(lookTarget) ? (lookTarget - basePos) : Vector3.zero;
            var desiredOffset = mode == "walking" ? PassingOffset(kind, basePos, direction) : Vector3.zero;
            if (mustSnap)
            {
                VisualOffsets[kind] = Vector3.zero;
            }
            else if (delta > 0f)
            {
                var nextOffset = Vector3.Lerp(VisualOffsets[kind], desiredOffset, 1f - Mathf.Exp(-delta * 8.0f));
                if (nextOffset.sqrMagnitude > 0.000001f && CachedStudio.Count > 0
                    && !StudioNavigation.Open(CachedStudio, ToSys(basePos), ToSys(basePos + nextOffset)))
                {
                    nextOffset = StudioNavigation.Open(CachedStudio, ToSys(basePos), ToSys(basePos + desiredOffset))
                        ? desiredOffset
                        : Vector3.zero;
                }
                VisualOffsets[kind] = nextOffset;
            }
            else if (desiredOffset.sqrMagnitude > 0.000001f)
            {
                VisualOffsets[kind] = desiredOffset;
            }

            body.transform.localPosition = basePos + VisualOffsets[kind];

            var heading = goal == "desk" && kind < Headings.Count ? Headings[kind] : Mathf.PI;
            if (direction.x * direction.x + direction.z * direction.z > 0.001f)
                heading = Mathf.Atan2(direction.x, direction.z);
            else if (goal == "rest")
                heading = (kind == 0 ? -1.2f : 1.9f) + 0.24f * Mathf.Sin((float)w.GetDouble("need", 0.0) * 0.37f + kind);
            else if (goal == "aisle")
                heading = 0.26f * Mathf.Sin((float)w.GetDouble("need", 0.0) * 0.19f + kind);

            var partner = GetSocialPartner(kind);
            var lounging = mode == "break" && goal == "sofa" && SocialItems.ContainsKey(w.GetString("social_id", ""));
            if (partner >= 0 && !lounging && (mode == "break" || mode == "idle"))
            {
                var toPartner = GetVisualPos(partner) - basePos;
                if (toPartner.x * toPartner.x + toPartner.z * toPartner.z > 0.0025f)
                    heading = LerpAngleRad(heading, Mathf.Atan2(toPartner.x, toPartner.z), 0.55f);
            }

            var anim = kind < Animators.Count ? Animators[kind] : null;
            var fresh = _animFresh[kind] || (anim != null && !anim.isInitialized);
            var currentBodyRotY = body.transform.localEulerAngles.y * Mathf.Deg2Rad;
            var smoothedHeading = (fresh || mustSnap)
                ? heading
                : LerpAngleRad(currentBodyRotY, heading, 1f - Mathf.Exp(-delta * 8.5f));
            body.transform.localRotation = Quaternion.AngleAxis(smoothedHeading * Mathf.Rad2Deg, Vector3.up);

            var targetChairT = mode == "work" ? 1f : 0f;
            if (fresh || mustSnap) ChairSlideT[kind] = targetChairT;
            else if (delta > 0f) ChairSlideT[kind] = Mathf.MoveTowards(ChairSlideT[kind], targetChairT, delta * 2.4f);
            if (kind < Chairs.Count && Chairs[kind] != null)
            {
                var cp = Chairs[kind].transform.localPosition;
                cp.z = Mathf.Lerp(-0.27f, StudioHardware.ChairSetback, Mathf.SmoothStep(0f, 1f, ChairSlideT[kind]));
                Chairs[kind].transform.localPosition = cp;
            }

            UpdateCoffeeCarry(kind, w, delta, mustSnap);
            var drinking = mode == "break" && (goal == "coffee" || goal == "snack");
            var carryingCoffee = CoffeeCarryTimer[kind] > 0f;
            var clip = mode == "walking" ? "Walk" : mode == "work" ? "Work" : lounging ? "Sit" : drinking ? "Coffee" : "Idle";
            if (kind < Cups.Count && Cups[kind] != null) Cups[kind].SetActive(drinking || carryingCoffee);

            // Inactive rigs cannot be stepped: _animFresh replays the right clip once they are visible again.
            var animReady = anim != null && anim.runtimeAnimatorController != null && anim.gameObject.activeInHierarchy;
            if (VisualDuties[kind] != clip)
            {
                var was = VisualDuties[kind];
                VisualDuties[kind] = clip;
                _queuedClips[kind] = "";
                if (animReady)
                {
                    if (clip == "Sit")
                    {
                        if (fresh || mustSnap) anim.Play("Sit", 0, 0.999f);
                        else anim.CrossFadeInFixedTime("Sit", 0.16f, 0, 0f);
                    }
                    else if (clip == "Work" && !fresh && !mustSnap)
                    {
                        anim.CrossFadeInFixedTime("Sit", 0.16f, 0, 0f);
                        _queuedClips[kind] = "Work";
                    }
                    else if (was == "Work" && !fresh && !mustSnap)
                    {
                        anim.CrossFadeInFixedTime(clip, 0.18f, 0, 0f);
                    }
                    else
                    {
                        if (fresh || mustSnap) anim.Play(clip, 0, 0f);
                        else anim.CrossFadeInFixedTime(clip, 0.20f, 0, 0f);
                    }
                }
            }
            else if (fresh)
            {
                _queuedClips[kind] = "";
                if (animReady)
                    anim.Play(clip, 0, lounging ? 0.999f : 0f);
            }

            var baseRate = 0.93f + (kind % 3) * 0.09f;
            var gait = GaitProfile(w.GetDict("needs"), _cachedUrgent, _cachedInsolvencyBoost);
            var animScale = 1f;
            if (clip == "Walk")
            {
                var visNorm = Mathf.Clamp01(VisualSpeed[kind] / 1.10f);
                var wSpeed = (float)w.GetDouble("speed", 0.0);
                var blended = delta > 0f ? Mathf.Max(wSpeed * 0.55f, visNorm) : wSpeed;
                animScale = Mathf.Lerp(0.46f, 1.15f, Mathf.Clamp01(blended)) * (float)gait.GetDouble("cadence", 1.0);
            }

            var sitT = 1f;
            if (animReady)
            {
                var clipDelta = Mathf.Max(0f, delta) * baseRate * animScale;
                if (lounging)
                {
                    anim.Update(0f);
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    if (st.IsName("Sit"))
                    {
                        var len = Mathf.Max(0.001f, st.length);
                        var rem = Mathf.Max(0f, (0.999f - Mathf.Clamp01(st.normalizedTime)) * len);
                        anim.Update(Mathf.Min(clipDelta, rem));
                        st = anim.GetCurrentAnimatorStateInfo(0);
                        sitT = Mathf.Clamp01(st.normalizedTime);
                    }
                    else
                    {
                        anim.Update(clipDelta);
                    }
                }
                else
                {
                    anim.Update(clipDelta);
                    if (!string.IsNullOrEmpty(_queuedClips[kind]))
                    {
                        var st = anim.GetCurrentAnimatorStateInfo(0);
                        if (st.IsName("Sit") && !anim.IsInTransition(0) && st.normalizedTime >= 0.98f)
                        {
                            var next = _queuedClips[kind];
                            _queuedClips[kind] = "";
                            anim.CrossFadeInFixedTime(next, 0.12f, 0, 0f);
                            anim.Update(0f);
                        }
                    }
                }
                _animFresh[kind] = false;
            }
            else _animFresh[kind] = true;

            var bodyRotRad = body.transform.localEulerAngles.y * Mathf.Deg2Rad;
            var desiredLook = HeadLookTarget(kind, w, basePos, bodyRotRad);
            if (mustSnap || fresh) HeadLookAngles[kind] = desiredLook;
            else if (delta > 0f) HeadLookAngles[kind] = Vector2.Lerp(HeadLookAngles[kind], desiredLook, 1f - Mathf.Exp(-delta * 6.0f));
            HeadLookAngles[kind] = new Vector2(
                Mathf.Clamp(HeadLookAngles[kind].x, -HeadYawMax, HeadYawMax),
                Mathf.Clamp(HeadLookAngles[kind].y, -HeadPitchMax, HeadPitchMax));

            var skinned = body.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var headBone = FindRigBone(body, "Head");
            var hipBone = FindRigBone(body, "Body");
            var upperLBone = FindRigBone(body, "UpperL");
            var upperRBone = FindRigBone(body, "UpperR");

            if (lounging)
            {
                var socialItem = SocialItems.GetDict(w.GetString("social_id", ""));
                body.transform.localPosition = Vector3.Lerp(
                    body.transform.localPosition,
                    ToUnity(StudioNavigation.SocialSeatAnchor(socialItem)),
                    Mathf.SmoothStep(0f, 1f, sitT));
                body.transform.localRotation = Quaternion.AngleAxis(StudioNavigation.SocialHeading(socialItem) * Mathf.Rad2Deg, Vector3.up);
                if (hipBone != null && skinned != null && skinned.bones != null)
                {
                    var hipY = hipBone.localPosition.y;
                    var settle = Mathf.Min(0.04f * Mathf.SmoothStep(0.65f, 1.0f, sitT), hipY - 0.510f);
                    if (settle > 0f)
                    {
                        foreach (var bone in skinned.bones)
                        {
                            if (bone == null) continue;
                            var bname = bone.name ?? "";
                            if (bname.StartsWith("Shin", StringComparison.Ordinal) || bname.StartsWith("Foot", StringComparison.Ordinal))
                                continue;
                            bone.localPosition -= Vector3.up * settle;
                        }
                    }
                }
            }

            if (headBone != null)
            {
                var nod = (partner >= 0 && (mode == "break" || mode == "idle")) ? Mathf.Sin(VisualTime * 3.8f + kind * 1.3f) * 0.065f : 0f;
                var headPitch = Mathf.Clamp(HeadLookAngles[kind].y + nod, -HeadPitchMax, HeadPitchMax);
                ApplyBoneEulerOffset(headBone, new Vector3(headPitch, HeadLookAngles[kind].x, 0f));
            }
            if (clip == "Walk")
            {
                var slouch = (float)gait.GetDouble("slouch", 0.0);
                var leanX = (float)gait.GetDouble("lean_x", 0.0);
                ApplyBoneEulerOffset(hipBone, new Vector3(leanX, 0f, 0f), new Vector3(0f, -slouch * 0.25f, 0f));
                if (slouch > 0f)
                {
                    ApplyBoneEulerOffset(upperLBone, new Vector3(slouch * 1.4f, 0f, -slouch * 0.6f));
                    ApplyBoneEulerOffset(upperRBone, new Vector3(slouch * 1.4f, 0f, slouch * 0.6f));
                }
            }
            else if (mode == "work")
            {
                var breath = Mathf.Sin(VisualTime * 1.35f + kind * 2.1f);
                ApplyBoneEulerOffset(hipBone, new Vector3(breath * 0.022f, 0f, 0f), new Vector3(0f, breath * 0.005f, 0f));
                ApplyBoneEulerOffset(upperLBone, new Vector3(breath * 0.018f, 0f, 0f));
                ApplyBoneEulerOffset(upperRBone, new Vector3(breath * 0.018f, 0f, 0f));
            }

            if (drinking && goal == "snack" && SocialItems.ContainsKey(w.GetString("social_id", "")))
            {
                var snackItem = SocialItems.GetDict(w.GetString("social_id", ""));
                body.transform.localRotation = Quaternion.AngleAxis(StudioNavigation.SocialHeading(snackItem) * Mathf.Rad2Deg, Vector3.up);
            }

            var sr = kind < OverheadIcons.Count ? OverheadIcons[kind] : null;
            if (sr != null)
            {
                var complaint = kind < WorkerComplaints.Count ? WorkerComplaints[kind] : "";
                var iconKey = "";
                if (mode == "work" && goal == "desk" && (complaint == "heat" || complaint == "noise" || complaint == "both"))
                    iconKey = complaint;
                else if (drinking || carryingCoffee)
                    iconKey = "coffee";
                else if (partner >= 0 || (mode == "break" && (goal == "sofa" || goal == "rest")))
                    iconKey = "social";
                if (string.IsNullOrEmpty(iconKey) || mode == "away") sr.gameObject.SetActive(false);
                else
                {
                    sr.sprite = OverheadSprite(iconKey);
                    var baseY = (mode == "work" || lounging) ? 1.66f : 1.98f;
                    sr.transform.localPosition = new Vector3(0f, baseY + Mathf.Sin(VisualTime * 3.2f + kind * 1.7f) * 0.025f, 0f);
                    if (Camera.main != null) sr.transform.rotation = Camera.main.transform.rotation;
                    sr.gameObject.SetActive(true);
                }
            }
        }

        public bool Advance(Shift sim, double minutes, float delta, float elapsedSpeed = -1f)
        {
            var gameSpeed = elapsedSpeed < 0f ? (float)sim.Office.GetDouble("speed", 1.0) : elapsedSpeed;
            if (!gameObject.activeSelf || minutes <= 0.0 || !double.IsFinite(minutes) || gameSpeed <= 0f) return false;
            var before = Records.Select(r => r.GetString("mode", "away")).ToList();
            var end = Math.Min(OfficeClock.CloseFor(sim.State), sim.Office.GetDouble("minute", 540.0));
            SyncInternal(sim, true, Math.Max(540.0, end - minutes), false);
            if (!gameObject.activeSelf) return true;

            var changed = false;
            var first = (int)Math.Floor((Math.Max(540.0, end - minutes) + 1e-7) / Quantum);
            var last = (int)Math.Floor((end + 1e-7) / Quantum);
            for (var tick = first; tick < last; tick++)
            {
                SyncStations(sim, tick * Quantum);
                foreach (var kind in WorkOrder)
                    if (Step(sim, kind, tick * Quantum, Quantum)) changed = true;
            }
            if (sim.Studio.GetDict("desk_slots").Count > 0)
            {
                var day = sim.Office.GetInt("day", 1);
                var ending = $"{day}/{HybridDesk.Window(day, end)}{(end >= 720.0 && end < 780.0 ? "/lunch" : "")}";
                if (StationWindow != ending) Sync(sim, true, end);
            }
            _cachedUrgent = IsUrgent(sim, end);
            _cachedInsolvencyBoost = (float)InsolvencyTracker.StressBoost(sim.State);
            RefreshSocialPartners();

            var drawDelta = Mathf.Min(Mathf.Max(0f, delta) * gameSpeed, (float)(minutes * 1.5));
            var bestCadence = 0f;
            for (var kind = 0; kind < People.Count; kind++)
            {
                var vis = Status(kind) != "away";
                People[kind].SetActive(vis);
                if (vis)
                {
                    DrawWorker(kind, drawDelta, false);
                    if (kind < Records.Count && Records[kind].GetString("mode", "") == "walking")
                    {
                        var g = GaitProfile(Records[kind].GetDict("needs"), _cachedUrgent, _cachedInsolvencyBoost);
                        bestCadence = Mathf.Max(bestCadence, (float)g.GetDouble("cadence", 1.0));
                    }
                }
            }
            if (bestCadence > 0f && delta > 0f)
            {
                WalkStepPhase += Mathf.Min(delta, 0.12f) * bestCadence * 2f;
                if (WalkStepPhase >= 1f)
                {
                    WalkStepPhase %= 1f;
                    _pendingStepPulse = true;
                    _pendingStepCadence = bestCadence;
                }
            }
            var after = Records.Select(r => r.GetString("mode", "away")).ToList();
            return changed || !before.SequenceEqual(after);
        }

        private static double ClockFactor(Dictionary<string, object> s, int stage, string role)
        {
            var planning = ((stage == 0 || stage == 1) && WorkstationConditions.MeetingAccess(s.GetDict("studio")))
                ? WorkstationConditions.MEETING_SPEED
                : 1.0;
            var office = s.GetDict("office");
            if (role == "support" || role == "network")
            {
                if (office.GetString("job", "") == "contract")
                {
                    var profile = ContractBoard.Active(s).GetString("profile", "");
                    if (role == "support" && profile == "urgent") return planning * 1.65;
                    if (role == "network" && (profile == "migration" || profile == "cloud_setup")) return planning * 1.75;
                }
                return planning * (OfficeClock.StaffStage.TryGetValue(role, out var arrRole) ? arrRole[stage] : 1.0);
            }
            if (!office.ContainsKey("deadline"))
                return planning * (role == "systems" ? 0.2 : 1.0);
            return planning * (OfficeClock.StaffStage.TryGetValue(role, out var arr) ? arr[stage] : 1.0);
        }

        private bool Step(Shift sim, int kind, double minute, double dt)
        {
            var w = Records[kind];
            var day = sim.Office.GetInt("day", 1);
            var who = Members[kind].GetString("id", "");
            if (sim.Phase == 7 || (CalendarLedger.IsWeekend(day) && !OfficeClock.OnOvertime(sim.State, who, "weekend")))
                return false;
            if (Scheduled.ContainsKey(who) && StationIds[kind] == "" && !LunchHere.ContainsKey(who))
            {
                OffSlot(kind, w);
                if (w.GetString("mode", "") != "away")
                    Travel(sim, kind, w, dt, minute);
                if (sim.Phase == 8) SwitchTask(w, "");
                return false;
            }
            var readings = WorkstationConditions.Measure(sim.State, StationIds[kind], minute, Members[kind].GetString("trait", ""));
            if (kind < WorkerComplaints.Count) WorkerComplaints[kind] = readings.GetString("complaint", "");
            readings["trait"] = Members[kind].GetString("trait", "");
            readings["equipment_fit"] = Fit[kind].GetDouble("coverage", 1.0);
            var task = IsFinite(Seats[kind]) ? ProjectedTask(sim, kind) : "";
            if (sim.Phase == 8) SwitchTask(w, task);
            var due = sim.Office.GetDict("deadline");
            var urgentDue = sim.Office.GetString("job", "") != "" && due.Count > 0
                && (due.GetInt("day", 1) - day) * 1440.0 + due.GetDouble("minute", 0.0) - minute <= 60.0;
            var queue = sim.Queue;
            var role = Members[kind].GetString("role", "");
            var matched = task == "marketing" || TaskFactor(role, task == "project") >= 0.9;
            if (task == "project" && sim.Phase != 8 && sim.Office.ContainsKey("deadline"))
            {
                var stage = OfficeClock.Stage(sim.Office.GetDouble("done", 0.0), OfficeClock.ProjectSize(sim.State), OfficeClock.Edges(sim.State));
                var other = role == "dev" ? "systems" : "dev";
                matched = ClockFactor(sim.State, stage, role) >= ClockFactor(sim.State, stage, other);
            }

            var changed = Act(sim, kind, minute, dt, readings, task);
            var activity = w.GetString("mode", "away");
            if (activity == "walking") activity = "walk";
            if (activity == "break")
            {
                var g = w.GetString("goal", "");
                activity = g == "snack" ? "snack" : g == "sofa" ? (minute >= 720.0 && minute < 780.0 ? "sofa_lunch" : "sofa") : (minute >= 720.0 && minute < 780.0 ? "lunch" : "coffee");
            }
            CrewNeeds.Advance(w.GetDict("needs"), dt, activity, readings, queue, urgentDue, matched);
            return changed;
        }

        private bool Act(Shift sim, int kind, double minute, double dt, Dictionary<string, object> conditions, string task)
        {
            var w = Records[kind];
            var day = sim.Office.GetInt("day", 1);
            var who = Members[kind].GetString("id", "");
            var hybrid = Scheduled.ContainsKey(who);
            var schedule = WorkstationConditions.Attendance(sim.Studio, who, day, kind, minute, hybrid);
            if (hybrid)
            {
                if (w.GetString("mode", "") == "away" && w.GetString("goal", "") == "exit"
                    && minute >= schedule.GetDouble("arrival", 540.0) && minute < schedule.GetDouble("departure", 1080.0))
                {
                    w["goal"] = "entry";
                }
            }
            else if (minute >= OfficeClock.Close && OfficeClock.OnOvertime(sim.State, who, "afterhours"))
            {
                schedule = new Dictionary<string, object>
                {
                    ["arrival"] = OfficeClock.Close,
                    ["departure"] = OfficeClock.ExtraClose - 4.0,
                };
            }

            var available = task != "";
            var schedArrival = schedule.GetDouble("arrival", 540.0);
            var schedDeparture = schedule.GetDouble("departure", 1080.0);
            if (minute < schedArrival && w.GetString("mode", "") != "away")
            {
                Release(kind);
                w["mode"] = "away";
                w["goal"] = "entry";
                w["x"] = (double)Entry.x;
                w["z"] = (double)Entry.z;
                w.Remove("nav");
            }
            if (w.GetString("mode", "") == "away")
            {
                if (w.GetString("goal", "") == "exit" || minute < schedArrival || minute >= schedDeparture)
                    return false;
                w["goal"] = "entry";
                w["mode"] = "walking";
            }

            var wrapUp = w.GetString("mode", "") == "work" && available
                && (sim.Phase == 8
                    ? w.GetDouble("work", 0.0) >= 57.0
                    : sim.Office.ContainsKey("done") && OfficeClock.Left(sim.State) <= 3.0 * Rates[kind]);
            if (minute >= schedDeparture && (!wrapUp || minute >= schedDeparture + 3.0))
            {
                Release(kind);
                if (w.GetString("goal", "") != "exit" && StudioNavigation.Scoped(sim.Studio))
                {
                    w["goal"] = "exit";
                    w["mode"] = "walking";
                    w["pause"] = 1.0;
                    w.Remove("nav");
                    return false;
                }
                w["goal"] = "exit";
            }
            if (w.GetString("goal", "") == "exit")
            {
                var arrived = Travel(sim, kind, w, dt, minute);
                var pauseVal = w.GetDouble("pause", 0.0);
                if (StudioNavigation.Scoped(sim.Studio) && pauseVal > 0.0 && minute < 1079.75)
                {
                    w["pause"] = Math.Max(0.0, pauseVal - dt);
                    if (arrived || w.GetString("mode", "") == "away") w["mode"] = "walking";
                }
                else if (arrived)
                {
                    w["mode"] = "away";
                }
                return false;
            }
            if (w.GetString("goal", "") == "entry")
            {
                if (Travel(sim, kind, w, dt, minute))
                {
                    w["mode"] = "idle";
                    w["goal"] = available ? "desk" : "rest";
                }
                return false;
            }

            var lunch = minute >= 720.0 && minute < 780.0;
            var needs = w.GetDict("needs");
            var limit = (71.0 + 21.0 * OfficeSchedule.Variation(day, kind, minute < 720.0 ? 1 : 2)) * CrewNeeds.BreakFactor(needs);
            if (w.ContainsKey("social_id") && w.GetString("mode", "") == "break" && w.GetDouble("pause", 0.0) <= 0.0)
            {
                ClearSocial(w);
                w["need"] = 0.0;
            }
            if (!w.ContainsKey("social_id") && w.GetString("goal", "") != "coffee")
            {
                var tired = needs.GetDouble("energy", 82.0) <= 65.0 || needs.GetDouble("stress", 22.0) >= 39.0;
                var hungry = needs.GetDouble("hunger", 18.0) >= 39.0;
                var wantsSofa = tired && (lunch || w.GetDouble("need", 0.0) >= limit);
                var wantsSnack = hungry && !lunch && minute >= w.GetDouble("snack_after", 0.0);
                var hasSofa = SocialIds.TryGetValue("sofa", out var sofaList) && sofaList.Count > 0;
                var hasSnack = SocialIds.TryGetValue("snack", out var snackList) && snackList.Count > 0;
                if ((wantsSofa && hasSofa) || (wantsSnack && hasSnack))
                {
                    if (!lunch && available && IsUrgent(sim, minute) && !w.ContainsKey("defer_until"))
                        w["defer_until"] = minute + 12.0;
                    if (!wrapUp && (lunch || minute >= w.GetDouble("defer_until", 0.0)))
                    {
                        if (wantsSnack) ClaimSocial(sim, w, "snack", 7.0);
                        if (wantsSofa && !w.ContainsKey("social_id")) ClaimSocial(sim, w, "sofa", 12.0);
                    }
                }
            }
            if (w.ContainsKey("social_id"))
            {
                if (!Travel(sim, kind, w, dt, minute)) return false;
                if (w.GetString("goal", "") == "snack" && w.GetString("mode", "") != "break")
                    w["snack_after"] = minute + 45.0;
                w["mode"] = "break";
                w["pause"] = Math.Max(0.0, w.GetDouble("pause", 0.0) - dt);
                w["need"] = 0.0;
                CompanyInventory.SocialUse(sim.State, w.GetString("social_id", ""), dt);
                return false;
            }
            if (lunch)
            {
                Release(kind);
                w["goal"] = "rest";
                w["pause"] = 0.0;
                w["need"] = 0.0;
                w.Remove("defer_until");
            }
            else if (w.GetString("goal", "") != "coffee")
            {
                var dueBreak = w.GetDouble("need", 0.0) >= limit;
                if (dueBreak && available && IsUrgent(sim, minute) && !w.ContainsKey("defer_until"))
                    w["defer_until"] = minute + 12.0;
                if (dueBreak && !wrapUp && CoffeeUser == -1 && minute >= w.GetDouble("defer_until", 0.0))
                {
                    CoffeeUser = kind;
                    w["goal"] = "coffee";
                    var coffeePause = 6.0 + (kind % 2) + 6.0 * OfficeSchedule.Variation(day, kind, (int)(minute / 30.0) + 3);
                    if (conditions.GetString("trait", "") == "coffee_lover" && conditions.GetBool("coffee_access", false))
                        coffeePause *= StaffTraits.Catalog.GetDict("coffee_lover").GetDouble("duration", 1.0);
                    w["pause"] = coffeePause;
                    w.Remove("defer_until");
                }
                else if (available)
                {
                    w["goal"] = "desk";
                    w["pause"] = 0.0;
                }
                else if (w.GetString("goal", "") == "desk")
                {
                    w["goal"] = "rest";
                    w["pause"] = 0.0;
                }
                else if (w.GetString("mode", "") == "idle" && w.GetDouble("pause", 0.0) <= 0.0)
                {
                    var evt = (int)minute + 100;
                    if (w.GetString("goal", "") == "rest")
                        w["goal"] = OfficeSchedule.Variation(day, kind, evt) > 0.5 ? "window" : "aisle";
                    else
                        w["goal"] = "rest";
                    w["pause"] = 14.0 + 29.0 * OfficeSchedule.Variation(day, kind, evt + 1);
                }
            }

            if (!Travel(sim, kind, w, dt, minute)) return false;

            var goalAfter = w.GetString("goal", "");
            if (goalAfter == "coffee")
            {
                if (w.GetString("mode", "") != "break" && sim.Studio.ContainsKey("items"))
                    CompanyInventory.CupUsed(sim.State, CoffeeDevice(sim.Studio, new Vector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0))).id);
                w["mode"] = "break";
                var nextPause = Math.Max(0.0, w.GetDouble("pause", 0.0) - dt);
                w["pause"] = nextPause;
                if (nextPause <= 0.0)
                {
                    CoffeeUser = -1;
                    w["need"] = 0.0;
                    w["goal"] = "rest";
                }
            }
            else if (goalAfter == "desk")
            {
                w["mode"] = "work";
                var mentored = MentorFor(kind) >= 0;
                Rates[kind] = (float)Capacity(sim, kind, conditions, mentored);
                var role = Members[kind].GetString("role", "");
                w["need"] = Math.Min(200.0, w.GetDouble("need", 0.0) + dt * (((kind == 0 || role == "support") && sim.Queue > 3) ? 1.5 : 1.12) * conditions.GetDouble("need_rate", 1.0));
                if (role == "sales")
                {
                    if (task == "marketing")
                    {
                        var interval = WorkstationConditions.SalesInterval(conditions.GetString("complaint", ""));
                        if (interval == 0 || PosMod(Mathf.RoundToInt((float)(minute * 4.0)), interval) != 0)
                        {
                            var earned = dt;
                            if (mentored)
                            {
                                var mentorBoost = (int)Math.Round((StaffTraits.Catalog.GetDict("mentor").GetDouble("speed", 1.0) - 1.0) * 25.0);
                                var remainder = w.GetInt("sales_remainder", 0) + mentorBoost;
                                if (remainder >= 25) earned += Quantum;
                                w["sales_remainder"] = remainder % 25;
                            }
                            if (LedShift(sim))
                            {
                                var carry = w.GetInt("lead_sales_remainder", 0) + (int)Math.Round(earned / Quantum);
                                if (carry >= 20) earned += Quantum;
                                w["lead_sales_remainder"] = carry % 20;
                            }
                            MarketingSales.SalesWork(sim.State, who, earned);
                            sim.HrContribute(who, day, dt, mentored);
                        }
                        CompanyInventory.RecordUse(sim.State, StationIds[kind], dt);
                    }
                    return false;
                }
                var isProject = task == "project";
                var effort = dt * Rates[kind] * TaskFactor(role, isProject) * StaffTraits.TaskRate(conditions.GetString("trait", ""), task);
                if (sim.Phase != 8)
                {
                    var was = sim.Office.GetString("job", "");
                    var cash = sim.Cash;
                    var used = OfficeClock.Produce(sim.State, dt * Rates[kind], true, 1.0, role, conditions.GetString("trait", ""));
                    var actual = used / Math.Max(0.001, Rates[kind]);
                    if (actual > 0.0) sim.HrContribute(who, day, actual, mentored);
                    CompanyInventory.RecordUse(sim.State, StationIds[kind], actual);
                    if (sim.Cash > cash) OfficeClock.AfterReceipt(sim.State, sim.Cash - cash);
                    if ((was == "client" || was == "custom" || was == "product" || was == "contract") && sim.Office.GetString("job", "") == "")
                        DeliveryCompleted?.Invoke(kind);
                    return sim.Office.GetString("job", "") != was;
                }
                CompanyInventory.RecordUse(sim.State, StationIds[kind], dt);
                sim.HrContribute(who, day, dt, mentored);
                var work = w.GetDouble("work", 0.0) + effort;
                if (work >= 60.0)
                {
                    sim.TeamWork(isProject ? 1 : 0, true, true);
                    var creds = w.GetDict("credits");
                    creds[task] = true;
                    w["credits"] = creds;
                    w["completed"] = true;
                    w["work"] = 0.0;
                    return true;
                }
                w["work"] = work;
            }
            else
            {
                w["mode"] = lunch ? "break" : "idle";
                if (!lunch)
                {
                    w["pause"] = Math.Max(0.0, w.GetDouble("pause", 0.0) - dt);
                    w["need"] = Math.Min(200.0, w.GetDouble("need", 0.0) + dt * 0.52);
                }
            }
            return false;
        }

        public Dictionary<string, object> AdvanceOffice(Shift sim, double delta, bool producing, double rate = 1.0, string deskId = "")
        {
            var changed = false;
            if (delta <= 0.0 || !double.IsFinite(delta))
                return new Dictionary<string, object> { ["minutes"] = 0.0, ["changed"] = false };
            if (sim.Phase == 7)
            {
                var state = sim.Office.GetDict("night").GetString("status", "running");
                var used = OfficeClock.Advance(sim.State, delta, false);
                return new Dictionary<string, object> { ["minutes"] = used, ["changed"] = sim.Phase != 7 || state != sim.Office.GetDict("night").GetString("status", "") };
            }
            if (!gameObject.activeSelf)
                return new Dictionary<string, object> { ["minutes"] = OfficeClock.Advance(sim.State, delta, producing, rate, deskId), ["changed"] = false };
            var speed = sim.Office.GetDouble("speed", 1.0);
            if (speed <= 0.0) return new Dictionary<string, object> { ["minutes"] = 0.0, ["changed"] = false };
            var start = sim.Office.GetDouble("minute", 540.0);
            var end = Math.Min(OfficeClock.CloseFor(sim.State), start + delta * speed / 1.5);
            var pos = start;
            while (pos < end - 1e-9)
            {
                var edge = Math.Min(end, (Math.Floor((pos + 1e-7) / Quantum) + 1.0) * Quantum);
                var slice = (edge - pos) * 1.5 / speed;
                var used = OfficeClock.Advance(sim.State, slice, producing, rate, deskId);
                if (used <= 0.0) break;
                if (Advance(sim, used, (float)slice, (float)speed)) changed = true;
                if (sim.Phase == 8) OfficeClock.Sync(sim.State);
                pos = sim.Office.GetDouble("minute", pos);
            }
            return new Dictionary<string, object> { ["minutes"] = pos - start, ["changed"] = changed };
        }
    }
}
