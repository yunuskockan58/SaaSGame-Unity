using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.UI
{
    /// <summary>
    /// Root scene controller translated from scripts/ui/main.gd.
    /// Hosts the base 3D studio scene, camera switching, display/language selectors,
    /// founder animation rig, annex room visuals, and virtual lifecycle hooks overridden by Menu071..Menu080.
    /// </summary>
    public class Main : MonoBehaviour
    {
        [NonSerialized] public Shift Sim = new Shift();
        [NonSerialized] protected bool InputHandled;
        [NonSerialized] protected readonly Dictionary<GameObject, string> ActionTags = new Dictionary<GameObject, string>();
        public string SaveInfo = "";
        public Camera IsoCamera;
        public Camera PovCamera;
        public float CursorYaw = 0.34f;
        public bool Walk = false;
        public bool Working = false;
        public bool Evening = false;
        public Transform Panel;
        public GameObject Person;
        public GameObject FounderMesh;
        public GameObject OfficeChair;
        public List<GameObject> StarterProps = new List<GameObject>();
        public GameObject Annex;
        public Material AnnexIndicatorMat;
        public GameObject AnnexChassis;
        public Animator FounderAnimator;
        public bool Acting = false;
        public Light NightLight;
        public TMP_Dropdown ResolutionPicker;
        public TextMeshProUGUI ResolutionHint;
        public int ActiveTab = 0;
        public int PreviewGroup = -1;
        public Transform GearScene;

        // Proxies consumed by Menu071..Menu080 subclasses.
        public string Locale => DisplayText.Locale;
        public bool DisplayPrefsGuideVisible => DisplayPrefs.GuideVisible;

        private void Start()
        {
            OnReady();
        }

        private void Update()
        {
            OnTick(Time.deltaTime);
            InputHandled = false;
            OnInput();
            if (!InputHandled) OnUnhandledKeyInput();
        }

        protected static bool IsInputFieldFocused()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            var input = es.currentSelectedGameObject.GetComponent<TMP_InputField>();
            return input != null && input.isFocused;
        }

        public virtual void OnInput()
        { }

        public virtual void OnReady()
        {
            DisplayText.ReadLanguage();
            DisplayPrefs.Read();
            var args = new HashSet<string>(Environment.GetCommandLineArgs());
            if (!args.Contains("--pref-no-apply")) DisplayPrefs.Apply();
            MakeRoom();
            SetupFounderRig();
            var gearGo = new GameObject("GearScene");
            gearGo.transform.SetParent(transform, false);
            GearScene = gearGo.transform;
            SyncGearScene();
            Refresh();
        }

        public virtual void SetActiveCamera(Camera target)
        {
            if (target == null) return;
            if (IsoCamera != null) IsoCamera.enabled = IsoCamera == target;
            if (PovCamera != null) PovCamera.enabled = PovCamera == target;
            target.enabled = true;
        }

        protected GameObject MakeBox(Vector3 pos, Vector3 size, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var col = go.GetComponent<Collider>();
            if (col != null) NodeHelpers.SafeDestroy(col);
            var mat = NodeHelpers.CreateStandardMaterial(color, 0f, 0.32f);
            mat.hideFlags = HideFlags.HideAndDontSave;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        protected Light MakeLamp(Vector3 pos, Color tint, float intensity, Transform parent = null)
        {
            var go = new GameObject("Lamp");
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = tint;
            light.intensity = intensity * 0.3f; // values were tuned for the old, softer falloff
            light.range = 6f;
            return light;
        }

        public virtual void Refresh() { }

        public void MakeRoom()
        {
            RenderLook.Setup(transform);
            RenderLook.SetAmbient(MenuStyle071.Hex("#e6eaee") * 0.78f);

            var dirGo = new GameObject("NightLight");
            dirGo.transform.SetParent(transform, false);
            dirGo.transform.localEulerAngles = new Vector3(52f, -28f, 0f);
            NightLight = dirGo.AddComponent<Light>();
            NightLight.type = LightType.Directional;
            NightLight.color = MenuStyle071.Hex("#fff6e8");
            NightLight.intensity = 1.15f;
            NightLight.shadows = LightShadows.Soft;
            NightLight.shadowStrength = 0.82f;

            StarterProps.Add(TitleOffice.Build(transform));

            Person = new GameObject("Person");
            Person.transform.SetParent(transform, false);
            Person.transform.localPosition = new Vector3(-1.55f, 0f, 0.3f);
            Person.transform.localEulerAngles = new Vector3(0f, 15f, 0f);

            OfficeChair = new GameObject("OfficeChair");
            OfficeChair.transform.SetParent(transform, false);
            OfficeChair.transform.localPosition = new Vector3(-1.55f, 0f, 0.47f);
            var chairPrefab = Resources.Load<GameObject>("ekipman/chair_0");
            if (chairPrefab != null) Instantiate(chairPrefab, OfficeChair.transform, false);

            var isoGo = new GameObject("IsoCamera");
            isoGo.transform.SetParent(transform, false);
            IsoCamera = isoGo.AddComponent<Camera>();
            RenderLook.Grade(IsoCamera);
            IsoCamera.orthographic = true;
            IsoCamera.orthographicSize = 5.0f;
            IsoCamera.backgroundColor = MenuStyle071.Hex("#b7cbca");
            IsoCamera.clearFlags = CameraClearFlags.SolidColor;
            IsoCamera.transform.localPosition = new Vector3(8.8f, 6.8f, 9.8f);
            IsoCamera.transform.LookAt(new Vector3(1.7f, 0.53f, -0.10f));
            isoGo.tag = "MainCamera";
            isoGo.AddComponent<AudioListener>();

            var povGo = new GameObject("PovCamera");
            povGo.transform.SetParent(transform, false);
            PovCamera = povGo.AddComponent<Camera>();
            RenderLook.Grade(PovCamera);
            PovCamera.orthographic = false;
            PovCamera.fieldOfView = DisplayPrefs.Fov;
            PovCamera.transform.localPosition = new Vector3(-0.78f, 1.57f, 1.76f);
            PovCamera.transform.localEulerAngles = new Vector3(0f, CursorYaw * Mathf.Rad2Deg, 0f);
            SetActiveCamera(IsoCamera);
        }

        public void LoadChapter()
        {
            if (ChapterSave.LoadInto(Sim.State))
            {
                Evening = Sim.Phase == 7;
                SyncGearScene();
                SyncAnnex();
                SaveInfo = "Vardiya geri yüklendi.";
            }
            else
            {
                SaveInfo = "Geçerli kayıt yok. Açık vardiya değişmedi.";
            }
            Refresh();
        }

        public void ResetDay()
        {
            Sim = new Shift();
            Evening = false;
            ActiveTab = 0;
            PreviewGroup = -1;
            SyncGearScene();
            SyncAnnex();
        }

        public bool CalmVariant()
        {
            foreach (var arg in Environment.GetCommandLineArgs())
                if (arg == "--calm") return true;
            return false;
        }

        public virtual void OnUnhandledKeyInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && Screen.fullScreen)
            {
                SetDisplayChoice(1);
                return;
            }
            if (!Working)
            {
                if (Input.GetKeyDown(KeyCode.F5))
                {
                    SaveInfo = ChapterSave.SaveFrom(Sim.State) ? "Vardiya kaydedildi." : DisplayText.L("Kayıt yazılamadı; önceki kayıt korundu.");
                    Refresh();
                }
                else if (Input.GetKeyDown(KeyCode.F9))
                {
                    LoadChapter();
                }
            }
            if (Input.GetKeyDown(KeyCode.V))
            {
                Walk = !Walk;
                if (Person != null) Person.SetActive(!Walk || Acting);
                SetActiveCamera(Walk ? PovCamera : IsoCamera);
                Refresh();
            }
        }

        public virtual void OnTick(float delta)
        {
            if (!Walk || PovCamera == null) return;
            if (Input.GetKey(KeyCode.LeftArrow)) CursorYaw -= delta;
            if (Input.GetKey(KeyCode.RightArrow)) CursorYaw += delta;
            var e = PovCamera.transform.localEulerAngles;
            e.y = CursorYaw * Mathf.Rad2Deg;
            PovCamera.transform.localEulerAngles = e;

            var v = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) v += PovCamera.transform.forward;
            if (Input.GetKey(KeyCode.S)) v -= PovCamera.transform.forward;
            if (Input.GetKey(KeyCode.D)) v += PovCamera.transform.right;
            if (Input.GetKey(KeyCode.A)) v -= PovCamera.transform.right;
            v.y = 0f;
            if (v.sqrMagnitude > 0.000001f) v.Normalize();
            MoveView(PovCamera.transform.position + v * delta * 1.8f);
        }

        public virtual void MoveView(Vector3 proposed)
        {
            if (PovCamera == null) return;
            var extra = Annex != null && Annex.activeSelf;
            var before = PovCamera.transform.position;
            proposed.y = before.y;
            var crosses = (before.x < 3.61f && proposed.x >= 3.61f) || (before.x >= 3.61f && proposed.x < 3.61f);
            if (extra && crosses && (proposed.z < -0.39f || proposed.z > 0.86f)) return;
            if (proposed.x > -2.0f && proposed.x < -1.1f && proposed.z > 0.11f && proposed.z < 0.98f) return;
            if (proposed.x > 1.88f && proposed.x < 2.98f && proposed.z > 1.0f && proposed.z < 2.08f) return;
            proposed.x = Mathf.Clamp(proposed.x, -3.1f, extra ? 6.36f : 3.05f);
            proposed.z = Mathf.Clamp(proposed.z, extra && proposed.x > 3.7f ? -2.29f : -0.46f, extra && proposed.x > 3.7f ? 1.65f : 2.6f);
            PovCamera.transform.position = proposed;
        }

        private static void EncapsulateTransformedBounds(ref Bounds bounds, ref bool hasBounds, Matrix4x4 matrix, Bounds localMeshBounds)
        {
            var c = localMeshBounds.center;
            var e = localMeshBounds.extents;
            for (var sx = -1; sx <= 1; sx += 2)
            {
                for (var sy = -1; sy <= 1; sy += 2)
                {
                    for (var sz = -1; sz <= 1; sz += 2)
                    {
                        var pt = matrix.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                        if (!hasBounds)
                        {
                            bounds = new Bounds(pt, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(pt);
                        }
                    }
                }
            }
        }

        public bool AddAsset(string id, Vector3 target, float height, float angle = 0f, Transform parent = null)
            => PlaceAsset(id, target, height, angle, parent != null ? parent : GearScene);

        /// <summary>Puts an equipment model on the target point, centred and scaled to the given height.</summary>
        public static bool PlaceAsset(string id, Vector3 target, float height, float angle, Transform host)
        {
            var prefab = Resources.Load<GameObject>($"ekipman/{id}");
            if (prefab == null) return false;
            if (host == null) return false;
            var item = Instantiate(prefab, host, false);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = Vector3.one;

            var invItem = item.transform.worldToLocalMatrix;
            var bounds = new Bounds();
            var hasBounds = false;
            foreach (var mf in item.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                EncapsulateTransformedBounds(ref bounds, ref hasBounds, invItem * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            }
            foreach (var smr in item.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                EncapsulateTransformedBounds(ref bounds, ref hasBounds, invItem * smr.transform.localToWorldMatrix, smr.sharedMesh.bounds);
            }
            if (!hasBounds)
            {
                var renderers = item.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) { NodeHelpers.SafeDestroy(item); return false; }
                bounds = renderers[0].bounds;
                for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                bounds.center = invItem.MultiplyPoint3x4(bounds.center);
            }

            var k = height / Mathf.Max(0.02f, bounds.size.y);
            var rot = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            item.transform.localScale = Vector3.one * k;
            item.transform.localRotation = rot;
            var center = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            item.transform.localPosition = target - (rot * center) * k;
            return true;
        }

        public void SyncGearScene()
        {
            if (GearScene == null) return;
            NodeHelpers.ClearChildren(GearScene);
            var active = Sim.GearEnabled;
            var rackName = Sim.RackTier != 1 ? "rack_compact" : "rack_industrial";
            var hasRack = (Sim.RackTier >= 0 || !active) && AddAsset(rackName, new Vector3(2.30f, 0f, -1.97f), Sim.RackTier == 1 ? 1.94f : 0.80f);
            if (active && Sim.UnitTier >= 0 && Sim.UnitTier < EquipmentCatalog.SERVER.Count)
            {
                var unit = EquipmentCatalog.SERVER[Sim.UnitTier];
                float[] heights = { 0.51f, 0.044f, 0.088f };
                AddAsset(unit.GetString("id", "server_1u"), new Vector3(2.3f, hasRack && Sim.UnitTier > 0 ? 0.42f : 0f, -1.73f), heights[Sim.UnitTier]);
            }
            else if (!active && hasRack)
            {
                AddAsset("server_1u", new Vector3(2.3f, 0.46f, -1.66f), 0.044f);
            }
            if (active && Sim.CoolerTier >= 0)
                AddAsset(Sim.CoolerTier == 0 ? "cooler_wall" : "cooler_floor", new Vector3(2.82f, Sim.CoolerTier == 0 ? 2.20f : 0f, -2.91f), Sim.CoolerTier == 0 ? 0.34f : 0.95f);
            else if (!active)
                AddAsset("cooler_wall", new Vector3(2.62f, 2.17f, -2.91f), 0.32f);
        }

        public void SetDisplayChoice(int choice)
        {
            DisplayPrefs.Choice(choice);
            UpdateDisplayControls();
        }

        public void UpdateDisplayControls()
        {
            if (ResolutionPicker == null) return;
            ResolutionPicker.ClearOptions();
            ResolutionPicker.AddOptions(new List<string>
            {
                DisplayText.L("1080p • Yerel çözünürlük"),
                DisplayText.L("720p • Küçük pencere"),
            });
            ResolutionPicker.SetValueWithoutNotify(DisplayPrefs.Desired == 2 ? 0 : DisplayPrefs.Desired);
            ResolutionPicker.RefreshShownValue();
            if (ResolutionHint != null)
            {
                if (DisplayPrefs.Fallback) ResolutionHint.text = DisplayText.L("Ekrana sığan düşük mod etkin.");
                else ResolutionHint.text = Screen.fullScreen ? DisplayText.L("Tam ekrandan çıkmak için Esc.") : "";
            }
        }

        public void SetupFounderRig()
        {
            var prefab = Resources.Load<GameObject>("kurucu_03/kurucu_03");
            if (prefab == null || Person == null) return;
            FounderMesh = Instantiate(prefab, Person.transform, false);
            Person.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            FounderAnimator = FounderMesh.GetComponentInChildren<Animator>(true);
            if (FounderAnimator == null)
            {
                NodeHelpers.SafeDestroy(FounderMesh);
                FounderMesh = null;
                return;
            }
            var controller = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController");
            if (controller != null) FounderAnimator.runtimeAnimatorController = controller;
            FounderAnimator.Play("Idle");
        }

        public void SyncAnnex()
        {
            var currentSite = Sim.OperationsSite();
            var room = currentSite.GetInt("room", 0);
            if (room == 0)
            {
                if (Annex != null) Annex.SetActive(false);
                if (IsoCamera != null)
                {
                    IsoCamera.orthographicSize = 5.0f;
                    IsoCamera.transform.localPosition = new Vector3(8.8f, 6.8f, 9.8f);
                    IsoCamera.transform.LookAt(new Vector3(1.7f, 0.53f, -0.10f));
                }
                return;
            }
            if (Annex == null)
            {
                Annex = new GameObject("Annex");
                Annex.transform.SetParent(transform, false);
                MakeBox(new Vector3(5.12f, -0.105f, -0.35f), new Vector3(3.04f, 0.205f, 4.25f), MenuStyle071.Hex("#667c7b"), Annex.transform);
                for (var i = 0; i < 7; i++)
                    MakeBox(new Vector3(5.12f, 0.003f, -2.15f + i * 0.61f), new Vector3(3.03f, 0.006f, 0.025f), MenuStyle071.Hex("#84928a"), Annex.transform);
                MakeBox(new Vector3(6.65f, 1.09f, -0.35f), new Vector3(0.10f, 2.2f, 4.25f), MenuStyle071.Hex("#355567"), Annex.transform);
                MakeBox(new Vector3(5.12f, 1.09f, -2.52f), new Vector3(3.08f, 2.2f, 0.09f), MenuStyle071.Hex("#526f76"), Annex.transform);
                MakeBox(new Vector3(3.61f, 0.86f, -1.45f), new Vector3(0.10f, 1.76f, 2.08f), MenuStyle071.Hex("#415b67"), Annex.transform);
                MakeBox(new Vector3(3.61f, 0.86f, 1.35f), new Vector3(0.10f, 1.76f, 0.96f), MenuStyle071.Hex("#415b67"), Annex.transform);
                MakeBox(new Vector3(3.62f, 1.71f, 0.22f), new Vector3(0.11f, 0.13f, 1.51f), MenuStyle071.Hex("#c0a476"), Annex.transform);
                MakeBox(new Vector3(5.43f, 0.06f, -1.58f), new Vector3(1.53f, 0.12f, 1.2f), MenuStyle071.Hex("#323f43"), Annex.transform);
                AddAsset("rack_compact", new Vector3(5.43f, 0.12f, -1.58f), 0.88f, 0f, Annex.transform);
                AddAsset("cooler_wall", new Vector3(6.01f, 1.66f, -2.43f), 0.33f, 0f, Annex.transform);
                var indicator = MakeBox(new Vector3(5.43f, 0.94f, -1.25f), new Vector3(0.27f, 0.051f, 0.04f), MenuStyle071.Hex("#719b9f"), Annex.transform);
                AnnexIndicatorMat = indicator.GetComponent<Renderer>().sharedMaterial;
                if (AnnexIndicatorMat != null) AnnexIndicatorMat.EnableKeyword("_EMISSION");
                MakeLamp(new Vector3(5.1f, 1.8f, -0.6f), MenuStyle071.Hex("#9bc1db"), 1.4f, Annex.transform);
            }
            Annex.SetActive(true);
            if (AnnexChassis == null && room == 2)
            {
                AnnexChassis = new GameObject("AnnexChassis");
                AnnexChassis.transform.SetParent(Annex.transform, false);
                AddAsset("server_1u", new Vector3(5.43f, 0.66f, -1.29f), 0.044f, 0f, AnnexChassis.transform);
                AddAsset("server_2u", new Vector3(5.43f, 0.50f, -1.285f), 0.088f, 0f, AnnexChassis.transform);
            }
            if (AnnexChassis != null) AnnexChassis.SetActive(room == 2);
            if (AnnexIndicatorMat != null)
            {
                var emit = currentSite.GetString("location", "") == "annex"
                    ? MenuStyle071.Hex("#66eac7")
                    : (room == 2 ? MenuStyle071.Hex("#e1b873") : MenuStyle071.Hex("#667677"));
                AnnexIndicatorMat.SetColor("_EmissionColor", emit);
            }
            if (IsoCamera != null)
            {
                IsoCamera.orthographicSize = 6.85f;
                IsoCamera.transform.localPosition = new Vector3(11.4f, 8.5f, 12.2f);
                IsoCamera.transform.LookAt(new Vector3(3.45f, 0.55f, -0.24f));
            }
        }
    }
}
