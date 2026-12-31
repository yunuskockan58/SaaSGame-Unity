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
        public TextMeshProUGUI VisualLabel;
        public Material ServerMat;
        public GameObject FounderGroup;
        public GameObject Person;
        public GameObject FounderMesh;
        public GameObject OfficeChair;
        public List<GameObject> StarterProps = new List<GameObject>();
        public Light DeskAccent;
        public Light RackAccent;
        public GameObject Annex;
        public Material AnnexIndicatorMat;
        public GameObject AnnexChassis;
        public Animator FounderAnimator;
        public bool Acting = false;
        public List<GameObject> Hands = new List<GameObject>();
        public List<float> FpsSamples = new List<float>();
        public float CameraBlend = 0f;
        public Light NightLight;
        public string AutoCapture = "";
        public List<Button> LocaleButtons = new List<Button>();
        public TMP_Dropdown ResolutionPicker;
        public TextMeshProUGUI ResolutionHint;
        public TextMeshProUGUI TitleLabel;
        public Button LanguageButton;
        public int ActiveTab = 0;
        public int GearGroup = 0;
        public int PreviewGroup = -1;
        public int PreviewIndex = -1;
        public Transform GearScene;
        public List<GameObject> DeskGeometry = new List<GameObject>();
        public List<GameObject> RackGeometry = new List<GameObject>();

        // Proxies consumed by Menu071..Menu080 subclasses.
        public string Locale => DisplayText.Locale;
        public void ChangeLocale(string code) => DisplayText.Change(code);
        public int DisplayPrefsDesired => DisplayPrefs.Desired;
        public bool DisplayPrefsNativeFullscreen => DisplayPrefs.NativeFullscreen;
        public bool DisplayPrefsGuideVisible => DisplayPrefs.GuideVisible;
        public void SetAudioPrefs(bool enabled, int percent) => DisplayPrefs.SetAudio(enabled, percent);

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
        {
        }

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
            MakeUi();
            Refresh();
            foreach (var arg in DeveloperArgs())
            {
                if (arg.StartsWith("--capture="))
                {
                    AutoCapture = arg.Substring("--capture=".Length);
                    StartCoroutine(CaptureRoutine());
                }
                else if (arg.StartsWith("--uiqa="))
                {
                    StartCoroutine(LocalUiQaRoutine(arg.Substring("--uiqa=".Length)));
                }
                else if (arg.StartsWith("--pref-verify="))
                {
                    var expected = arg.Substring("--pref-verify=".Length);
                    Debug.Log($"LANGUAGE_PREF {DisplayText.Locale}");
                    Application.Quit(DisplayText.Locale == expected ? 0 : 51);
                }
            }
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

        protected GameObject MakeBall(Vector3 pos, Vector3 scaleSize, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scaleSize;
            var col = go.GetComponent<Collider>();
            if (col != null) NodeHelpers.SafeDestroy(col);
            var mat = NodeHelpers.CreateStandardMaterial(color);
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

            Color[] woodPalette =
            {
                MenuStyle071.Hex("#977255"),
                MenuStyle071.Hex("#8d684b"),
                MenuStyle071.Hex("#a07958"),
            };
            for (var z = 0; z < 10; z++)
            {
                for (var x = 0; x < 12; x++)
                    MakeBox(new Vector3(-3.3f + x * 0.6f, -0.11f, -2.7f + z * 0.6f), new Vector3(0.594f, 0.2f, 0.594f), woodPalette[(x + z * 3 + x * z) % 3]);
            }

            var facade = new GameObject("OriginalFacade").transform;
            facade.SetParent(transform, false);
            MakeBox(new Vector3(0f, 1.35f, -3.06f), new Vector3(7.25f, 2.7f, 0.13f), MenuStyle071.Hex("#456170"), facade);
            MakeBox(new Vector3(-3.64f, 1.35f, 0f), new Vector3(0.13f, 2.7f, 6.2f), MenuStyle071.Hex("#54686f"), facade);
            MakeBox(new Vector3(1.0f, 1.69f, -2.97f), new Vector3(3.1f, 1.45f, 0.05f), MenuStyle071.Hex("#1b364f"), facade);
            for (var n = 0; n < 13; n++)
            {
                var lx = -0.35f + n * 0.22f;
                var y = 1.18f + ((n * n + 2 * n) % 6) * 0.15f;
                MakeBox(new Vector3(lx, y, -2.925f), new Vector3(0.13f, 0.23f, 0.025f), MenuStyle071.Hex("#426583"), facade);
                MakeBox(new Vector3(lx + 0.03f, y + 0.025f, -2.9f), new Vector3(0.035f, 0.05f, 0.015f), MenuStyle071.Hex("#ffe4a1"), facade);
            }
            foreach (var fx in new[] { -0.58f, 0.98f, 2.57f })
                MakeBox(new Vector3(fx, 1.69f, -2.9f), new Vector3(0.055f, 1.48f, 0.06f), MenuStyle071.Hex("#27363b"), facade);
            MakeBox(new Vector3(0.99f, 1.12f, -2.88f), new Vector3(3.2f, 0.08f, 0.12f), MenuStyle071.Hex("#27363b"), facade);
            MakeBox(new Vector3(0f, 0.12f, -2.99f), new Vector3(7.18f, 0.22f, 0.09f), MenuStyle071.Hex("#304b56"), facade);
            MakeBox(new Vector3(-3.56f, 0.12f, 0f), new Vector3(0.09f, 0.22f, 6.1f), MenuStyle071.Hex("#394e52"), facade);

            var propsStart = transform.childCount;
            var deskTop = MakeBox(new Vector3(-1.75f, 0.82f, -1.2f), new Vector3(2.25f, 0.12f, 1.07f), MenuStyle071.Hex("#ba895c"));
            DeskGeometry.Add(deskTop);
            foreach (var lx in new[] { -2.7f, -0.8f })
            {
                foreach (var lz in new[] { -1.58f, -0.83f })
                    DeskGeometry.Add(MakeBox(new Vector3(lx, 0.39f, lz), new Vector3(0.075f, 0.78f, 0.075f), MenuStyle071.Hex("#344754")));
            }
            DeskGeometry.Add(MakeBox(new Vector3(-1.76f, 0.74f, -1.2f), new Vector3(2.18f, 0.055f, 1.03f), MenuStyle071.Hex("#a37555")));
            DeskGeometry.Add(MakeBox(new Vector3(-1.75f, 0.788f, -0.665f), new Vector3(2.2f, 0.045f, 0.05f), MenuStyle071.Hex("#d5a475")));

            MakeBox(new Vector3(-1.85f, 1.18f, -1.57f), new Vector3(0.91f, 0.52f, 0.12f), MenuStyle071.Hex("#243340"));
            MakeBox(new Vector3(-1.85f, 1.19f, -1.495f), new Vector3(0.82f, 0.43f, 0.016f), MenuStyle071.Hex("#548c96"));
            for (var j = 0; j < 4; j++)
                MakeBox(new Vector3(-1.93f + (j % 2) * 0.15f, 1.10f + (j / 2) * 0.05f, -1.48f), new Vector3(0.31f, 0.022f, 0.012f), MenuStyle071.Hex("#a8ebd8"));
            MakeBox(new Vector3(-1.79f, 0.790f, -0.94f), new Vector3(0.55f, 0.025f, 0.22f), MenuStyle071.Hex("#283541"));
            MakeBox(new Vector3(-2.66f, 1.1f, -1.52f), new Vector3(0.035f, 0.5f, 0.06f), MenuStyle071.Hex("#b8904f"));
            MakeBox(new Vector3(-2.66f, 1.38f, -1.43f), new Vector3(0.37f, 0.085f, 0.3f), MenuStyle071.Hex("#c79153"));
            MakeBox(new Vector3(-1.85f, 0.845f, -1.53f), new Vector3(0.35f, 0.07f, 0.23f), MenuStyle071.Hex("#26363d"));
            MakeBox(new Vector3(-1.85f, 0.99f, -1.54f), new Vector3(0.065f, 0.26f, 0.08f), MenuStyle071.Hex("#26363d"));
            MakeBox(new Vector3(0.35f, 0.37f, -2.16f), new Vector3(1.50f, 0.74f, 0.42f), MenuStyle071.Hex("#826449"));
            for (var j = 0; j < 3; j++)
            {
                MakeBox(new Vector3(-0.12f + j * 0.48f, 0.41f, -1.939f), new Vector3(0.438f, 0.62f, 0.027f), MenuStyle071.Hex("#a68461"));
                MakeBox(new Vector3(-0.12f + j * 0.48f, 0.60f, -1.912f), new Vector3(0.15f, 0.038f, 0.05f), MenuStyle071.Hex("#e1ba83"));
            }
            Color[] bookCols = { MenuStyle071.Hex("#c87d59"), MenuStyle071.Hex("#699d90"), MenuStyle071.Hex("#c7a46d") };
            for (var j = 0; j < 6; j++)
                MakeBox(new Vector3(-0.15f + j * 0.11f, 0.85f, -2.11f), new Vector3(0.072f, 0.24f + (j % 2) * 0.08f, 0.18f), bookCols[j % 3]);
            MakeBox(new Vector3(-2.30f, 0.92f, -0.89f), new Vector3(0.27f, 0.028f, 0.28f), MenuStyle071.Hex("#e7d8bc"));
            MakeBox(new Vector3(-2.22f, 0.945f, -0.93f), new Vector3(0.035f, 0.02f, 0.25f), MenuStyle071.Hex("#637c80"));
            MakeBox(new Vector3(-2.63f, 0.948f, -1.00f), new Vector3(0.16f, 0.13f, 0.13f), MenuStyle071.Hex("#b0cabb"));

            DeskAccent = MakeLamp(new Vector3(-2.62f, 1.35f, -1.29f), MenuStyle071.Hex("#ffb663"), 2.3f);
            RackAccent = MakeLamp(new Vector3(2.1f, 1.65f, -1.65f), MenuStyle071.Hex("#64bce9"), 2.0f);

            RackGeometry.Add(MakeBox(new Vector3(2.25f, 0.72f, -1.97f), new Vector3(1.0f, 1.44f, 0.85f), MenuStyle071.Hex("#233541")));
            for (var i = 0; i < 5; i++)
            {
                RackGeometry.Add(MakeBox(new Vector3(2.25f, 0.24f + i * 0.23f, -1.526f), new Vector3(0.88f, 0.16f, 0.04f), MenuStyle071.Hex("#3e5764")));
                for (var n = 0; n < 5; n++)
                    RackGeometry.Add(MakeBox(new Vector3(2.26f + n * 0.085f, 0.24f + i * 0.23f, -1.5f), new Vector3(0.046f, 0.033f, 0.018f), MenuStyle071.Hex("#132129")));
                RackGeometry.Add(MakeBox(new Vector3(1.96f, 0.24f + i * 0.23f, -1.497f), new Vector3(0.025f, 0.025f, 0.022f), MenuStyle071.Hex("#8fe0ba")));
            }
            RackGeometry.Add(MakeBox(new Vector3(2.24f, 1.47f, -1.97f), new Vector3(1.06f, 0.065f, 0.92f), MenuStyle071.Hex("#687981")));
            RackGeometry.Add(MakeBox(new Vector3(2.25f, 0.07f, -1.97f), new Vector3(1.06f, 0.12f, 0.92f), MenuStyle071.Hex("#18282e")));
            foreach (var ix in new[] { 1.75f, 2.75f })
                RackGeometry.Add(MakeBox(new Vector3(ix, 0.78f, -1.51f), new Vector3(0.048f, 1.31f, 0.046f), MenuStyle071.Hex("#65808a")));

            var led = MakeBox(new Vector3(1.94f, 1.17f, -1.492f), new Vector3(0.13f, 0.05f, 0.026f), MenuStyle071.Hex("#7dedd3"));
            RackGeometry.Add(led);
            ServerMat = led.GetComponent<Renderer>().sharedMaterial;
            if (ServerMat != null)
            {
                ServerMat.EnableKeyword("_EMISSION");
                ServerMat.SetColor("_EmissionColor", MenuStyle071.Hex("#7dedd3"));
            }

            MakeBox(new Vector3(2.43f, 0.19f, 1.55f), new Vector3(0.73f, 0.38f, 0.73f), MenuStyle071.Hex("#ad6f4e"));
            MakeBall(new Vector3(2.43f, 0.63f, 1.55f), new Vector3(0.78f, 0.75f, 0.7f), MenuStyle071.Hex("#417564"));
            MakeBox(new Vector3(-2.35f, 0.008f, 0.36f), new Vector3(1.84f, 0.024f, 1.56f), MenuStyle071.Hex("#426e6e"));

            for (var i = propsStart; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i).gameObject;
                if (child.GetComponent<MeshRenderer>() != null) StarterProps.Add(child);
            }

            Person = new GameObject("Person");
            Person.transform.SetParent(transform, false);
            Person.transform.localPosition = new Vector3(-1.55f, 0f, 0.3f);
            Person.transform.localEulerAngles = new Vector3(0f, 15f, 0f);

            FounderGroup = new GameObject("FounderGroup");
            FounderGroup.transform.SetParent(Person.transform, false);
            foreach (var fx in new[] { -0.14f, 0.14f })
            {
                MakeBox(new Vector3(fx, 0.34f, 0f), new Vector3(0.19f, 0.54f, 0.23f), MenuStyle071.Hex("#334b62"), FounderGroup.transform);
                MakeBox(new Vector3(fx, 0.075f, -0.07f), new Vector3(0.21f, 0.15f, 0.35f), MenuStyle071.Hex("#302f34"), FounderGroup.transform);
            }
            MakeBall(new Vector3(0f, 0.84f, 0f), new Vector3(0.60f, 0.70f, 0.43f), MenuStyle071.Hex("#bb7352"), FounderGroup.transform);
            MakeBall(new Vector3(0f, 1.31f, 0f), new Vector3(0.46f, 0.48f, 0.43f), MenuStyle071.Hex("#dbad85"), FounderGroup.transform);
            MakeBall(new Vector3(0f, 1.45f, 0.025f), new Vector3(0.49f, 0.28f, 0.44f), MenuStyle071.Hex("#47343a"), FounderGroup.transform);
            foreach (var ax in new[] { -0.29f, 0.29f })
                MakeBall(new Vector3(ax, 0.84f, 0.015f), new Vector3(0.19f, 0.47f, 0.20f), MenuStyle071.Hex("#a9634b"), FounderGroup.transform);

            OfficeChair = new GameObject("OfficeChair");
            OfficeChair.transform.SetParent(transform, false);
            OfficeChair.transform.localPosition = new Vector3(-1.55f, 0f, 0.47f);
            var chairPrefab = Resources.Load<GameObject>("ekipman/chair_0");
            if (chairPrefab != null) Instantiate(chairPrefab, OfficeChair.transform, false);

            foreach (var hx in new[] { -0.17f, 0.17f })
            {
                var hand = new GameObject($"Hand_{hx:F2}");
                hand.transform.SetParent(FounderGroup.transform, false);
                hand.transform.localPosition = new Vector3(hx, 0.68f, -0.28f);
                MakeBall(Vector3.zero, new Vector3(0.155f, 0.155f, 0.18f), MenuStyle071.Hex("#d5a782"), hand.transform);
                Hands.Add(hand);
            }

            MakeLamp(new Vector3(0.25f, 2.42f, 0.25f), MenuStyle071.Hex("#f4ddd0"), 1.34f);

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

        public void MakeUi()
        {
            var canvasGo = new GameObject("MainCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            TitleLabel = UiHelpers.CreateLabel("TitleLabel", canvasGo.transform, DisplayText.L("SAASGAME   /   ATÖLYE"), 24);
            MenuStyle071.Place(TitleLabel.rectTransform, 28, 18, 520, 36);

            VisualLabel = UiHelpers.CreateLabel("VisualLabel", canvasGo.transform, "", 14);
            VisualLabel.color = MenuStyle071.Hex("#b9ccd1");
            MenuStyle071.Place(VisualLabel.rectTransform, 27, 58, 600, 26);

            SetupDisplaySelector(canvasGo.transform);

            var card = UiHelpers.CreatePanel("MainCard", canvasGo.transform, MenuStyle071.Hex("#172633"));
            MenuStyle071.Place(card, 873, 29, 377, 640);
            var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 19, 19);
            layout.spacing = 10f;

            var tabs = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabs.transform.SetParent(card, false);
            tabs.GetComponent<HorizontalLayoutGroup>().spacing = 8f;

            string[] names = { DisplayText.L("Genel Bakış"), DisplayText.L("Operasyon"), DisplayText.L("Ekipman") };
            for (var i = 0; i < names.Length; i++)
            {
                var idx = i;
                var tabBtn = UiHelpers.CreateButton($"Tab_{i}", tabs.transform, names[i], () => GoBaseTab(idx));
                LocaleButtons.Add(tabBtn);
            }
            LanguageButton = UiHelpers.CreateButton("LanguageButton", tabs.transform, "TR / EN", ToggleLanguage);

            var sr = UiHelpers.CreateScrollRect(card, "PanelScroll", 10f);
            var scrollLe = sr.gameObject.AddComponent<LayoutElement>();
            scrollLe.minWidth = 324f;
            scrollLe.minHeight = 400f;
            scrollLe.preferredHeight = 561f;
            scrollLe.flexibleHeight = 1f;
            sr.content.gameObject.name = "Panel";
            Panel = sr.content;
        }

        private static readonly System.Text.RegularExpressions.Regex FmtRegex =
            new System.Text.RegularExpressions.Regex(@"%[+-]?d|%s", System.Text.RegularExpressions.RegexOptions.Compiled);

        protected static string Lf(string key, params object[] args)
        {
            var fmt = DisplayText.L(key);
            if (args == null || args.Length == 0) return fmt;
            var idx = 0;
            return FmtRegex.Replace(fmt, m =>
            {
                if (idx >= args.Length) return m.Value;
                var val = args[idx++];
                if (m.Value == "%+d")
                {
                    var n = Convert.ToInt32(val);
                    return n.ToString("+#;-#;0", System.Globalization.CultureInfo.InvariantCulture);
                }
                if (m.Value == "%d")
                    return Convert.ToInt32(val).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return val?.ToString() ?? "";
            });
        }

        public void Line(string t, int size, Color? tint = null)
        {
            if (Panel == null) return;
            var label = UiHelpers.CreateLabel("Line", Panel, DisplayText.Dollars(t), size);
            label.color = tint ?? MenuStyle071.Hex("#e8eae6");
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        public virtual void Action(string t, Action f, bool disabled = false)
        {
            Action(t, f, disabled, null);
        }

        public virtual void Action(string t, Action f, bool disabled, string methodTag)
        {
            if (Panel == null) return;
            var b = UiHelpers.CreateButton("ActionBtn", Panel, DisplayText.Dollars(t), () =>
            {
                f?.Invoke();
                Refresh();
            });
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.alignment = TextAlignmentOptions.MidlineLeft;
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 39f;
            le.preferredHeight = 39f;
            b.interactable = !disabled;
            if (!string.IsNullOrEmpty(methodTag))
                ActionTags[b.gameObject] = methodTag;
        }

        public void ToggleLanguage()
        {
            DisplayText.Change(DisplayText.Locale == "tr" ? "en" : "tr");
            Refresh();
        }

        public virtual void Refresh()
        {
            UpdateDisplayControls();
            if (TitleLabel != null)
                TitleLabel.text = $"{DisplayText.L("SAASGAME   /   ATÖLYE")}  ·  v{DisplayText.VersionLabel()}";
            string[] tabsNow = { DisplayText.L("Genel Bakış"), DisplayText.L("Operasyon"), DisplayText.L("Ekipman") };
            for (var i = 0; i < LocaleButtons.Count && i < tabsNow.Length; i++)
            {
                var tmp = LocaleButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.text = tabsNow[i];
            }
            if (Panel == null) return;
            ActionTags.Clear();
            NodeHelpers.ClearChildren(Panel);
            if (VisualLabel != null)
                VisualLabel.text = Walk
                    ? DisplayText.L("V • Yönetim görünümü   |   WASD • Hareket   |   ← → • Bakış")
                    : DisplayText.L("V • İzometrik görünüm / birinci şahıs");

            if (NightLight != null)
                NightLight.intensity = Evening && Sim.Phase == 3 ? 0.40f : 1.10f;
            if (ServerMat != null)
                ServerMat.SetColor("_EmissionColor", Sim.Phase == 3 ? MenuStyle071.Hex("#ffc473") : MenuStyle071.Hex("#7dedd3"));

            var section = Evening ? DisplayText.L("KAPANIŞ / İSTEĞE BAĞLI") : DisplayText.L("GÜNDÜZ / İLK FATURA");
            if (Sim.Phase == 8 || Sim.Phase == 9) section = DisplayText.L("EKİP / İŞ KUYRUĞU");
            if (Sim.Phase >= 10 && Sim.Phase <= 12) section = DisplayText.L("HOSTING / KAPASİTE");
            if (Sim.Phase == 13 || Sim.Phase == 14) section = DisplayText.L("BULUT / EK HİZMETLER");
            if (Sim.Phase >= 15) section = DisplayText.L("MÜŞTERİ / YENİLEME");
            if (Sim.Phase >= 18) section = DisplayText.L("OPERASYON / CANLI TAŞIMA");
            if (Sim.Phase >= 21) section = DisplayText.L("OPERASYON / İŞ HAFTASI");
            if (Sim.Phase >= 26) section = DisplayText.L("MÜŞTERİ / YENİLEME");

            Line(section, 16, MenuStyle071.Hex("#90cbb9"));
            Line(Lf("%d USD   /   %d saat", Sim.Cash, Sim.Time), 27);
            Line(Lf("Güven %d   •   Destek kuyruğu %d", Sim.Trust, Sim.Queue), 15, MenuStyle071.Hex("#bcd4db"));

            if (ActiveTab == 2) { GearPanel(); return; }
            if (ActiveTab == 1)
            {
                Line(DisplayText.L("OPERASYON / BUGÜN"), 18, MenuStyle071.Hex("#99d9c8"));
                Line(Lf("Açık iş: %d destek • %d/6 özellik", Sim.Queue, Sim.Feature), 21);
                Line(Lf("Randevu kapasitesi %d/%d · Bordro toplamı %d USD", Sim.Load, Sim.Capacity, Sim.PayrollPaid), 16);
                Line(DisplayText.Saved(Sim.Headline), 16);
                Action(DisplayText.L("İş kararına dön"), () => GoBaseTab(0));
                return;
            }
            Line(DisplayText.Saved(Sim.Headline), 19);
            if (Sim.Invoice > 0) Line(Lf("İlk tahsilat: +%d USD", Sim.Invoice), 15, MenuStyle071.Hex("#9ee3c7"));

            switch (Sim.Phase)
            {
                case 0:
                    if (string.IsNullOrEmpty(AutoCapture)
                        && (ChapterSave.ReadSlot(ChapterSave.DefaultPath, 0).Count > 0
                            || ChapterSave.ReadSlot(ChapterSave.DefaultPath, 1).Count > 0))
                    {
                        Action(DisplayText.L("Devam et • geçerli kayıt"), LoadChapter, false, "load_chapter");
                    }
                    Action(DisplayText.L("Mahalle sitesi • 3 saat / +480 USD"), () => Sim.Offer(0), false, "offer");
                    Action(DisplayText.L("Klinik randevu işi • 4 saat / +720 USD"), () => Sim.Offer(1), false, "offer");
                    break;
                case 1:
                    Action((Working ? DisplayText.L("Çalışıyor") : DisplayText.L("Çalışmaya başla")) + Lf(" • %d saat kaldı", Sim.Remaining), RunBaseWork, Working, "run_work");
                    break;
                case 2:
                    Line(DisplayText.L("Başka bir işletme aynı randevu işlevini istiyor. Önündeki 3 saati özel teslimata ya da yeniden satılabilir bir ürüne ayır."), 17);
                    Action(DisplayText.L("Özel randevu işi • 3 saat / +340 USD"), () => Sim.Branch(false), Sim.Time < 3, "branch");
                    Line(DisplayText.L("Tek teslim, tek ödeme. Abonelik açılmaz."), 14, MenuStyle071.Hex("#bcd4db"));
                    Action(DisplayText.L("Kendi ürünü: randevu • 3 saat / −180 USD"), () => Sim.Branch(true), Sim.Time < 3 || Sim.Cash < 180, "branch");
                    Line(DisplayText.L("Kurulum şimdi ödenir. İlk abone ancak devreye alınca 250 USD öder."), 14, MenuStyle071.Hex("#bcd4db"));
                    break;
                case 5:
                    Line(DisplayText.L("Kurulum tamamlandı; abonelikten henüz tahsilat yok."), 17, MenuStyle071.Hex("#f0c980"));
                    Action(DisplayText.L("İlk aboneliği devreye al • +250 USD"), () => Sim.Activate(), false, "activate");
                    break;
                case 6:
                    Action(DisplayText.L("Sınırlı kapasite • ikinci müşteri beklesin"), () => Sim.CapacityDecision(false), false, "capacity_decision");
                    Action(DisplayText.L("Kısa kapasite kirala • −120 USD / +160 USD"), () => Sim.CapacityDecision(true), false, "capacity_decision");
                    break;
                case 3:
                    if (!Evening)
                    {
                        if (Sim.Product) Line(Lf("Randevu hizmeti • %d/%d kapasite", Sim.Load, Sim.Capacity), 16);
                        Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                        if (Sim.Product)
                        {
                            Action(DisplayText.L("2. güne geç • olağan vardiya"), () => Sim.OpenTeamDay(), false, "open_team_day");
                            Action(DisplayText.L("İsteğe bağlı • akşam kapanışına geç"), OpenEvening, false, "open_evening");
                        }
                    }
                    else if (Sim.Product)
                    {
                        Line(DisplayText.L("Kurucu: müdahale 2 saat; sonraki vardiya −2 saat. Uzman: 1 saat; nöbet 90 USD. Nöbetsiz: açılışa kadar 9 saat."), 15);
                        Action(DisplayText.L("Günlük yedek • 80 USD"), () => Sim.BuyBackup(1), Sim.Backup >= 1 || Sim.Cash < 80, "buy_backup");
                        Action(Lf("Yedek + geri dönüş provası • %d USD", Sim.Backup == 0 ? 145 : 65), () => Sim.BuyBackup(2), Sim.Backup >= 2 || Sim.Cash < (Sim.Backup == 0 ? 145 : 65), "buy_backup");
                        Action(DisplayText.L("Sistemci al • 220 USD"), () => Sim.Hire(), Sim.Role || Sim.Cash < 220, "hire");
                        Action(DisplayText.L("Nöbetsiz kapat • ücretsiz"), () => Sim.Dispatch(0, !CalmVariant()), false, "dispatch");
                        Action(DisplayText.L("Kurucu icapta • ertesi gün efor"), () => Sim.Dispatch(1, !CalmVariant()), false, "dispatch");
                        Action(DisplayText.L("Uzman icapta • 90 USD"), () => Sim.Dispatch(2, !CalmVariant()), !Sim.Role, "dispatch");
                    }
                    else
                    {
                        Action(DisplayText.L("Vardiyayı kapat"), () => Sim.Night(0, false), false, "night");
                    }
                    break;
                case 7:
                    Action(DisplayText.L("Sabah raporunu aç"), () => Sim.ResolveNight(), false, "resolve_night");
                    break;
                case 4:
                    Line(DisplayText.L("İlk vardiya tamamlandı"), 18, MenuStyle071.Hex("#9ee3c7"));
                    Action(DisplayText.L("Yeniden başla"), ResetDay, false, "reset_day");
                    if (Sim.Product) Action(DisplayText.L("2. güne geç • ekip ve iş yükü"), () => Sim.OpenTeamDay(), false, "open_team_day");
                    break;
                case 8:
                    Line(Lf("%d. gün • Destek %d • Yeni özellik %d/6", Sim.Day, Sim.Queue, Sim.Feature), 16);
                    Action(DisplayText.L("Kurucu → destek • 1 saat"), () => Sim.TeamWork(0, false), Sim.Time == 0 || Sim.Queue == 0, "team_work");
                    Action(DisplayText.L("Kurucu → geliştirme • 1 saat"), () => Sim.TeamWork(1, false), Sim.Time == 0 || Sim.Feature == 6, "team_work");
                    Action(DisplayText.L("Sistemci → destek • 3 talep"), () => Sim.TeamWork(0, true), !Sim.Role || Sim.Queue == 0 || Sim.SupportDone % 2 == 1, "team_work");
                    if (Sim.Staff == 0)
                        Action(DisplayText.L("Yazılımcı al • 260 USD / 140 USD günlük"), () => Sim.RecruitDeveloper(), Sim.Cash < 260, "recruit_developer");
                    else
                        Action(DisplayText.L("Yazılımcı → geliştirme • 3 ilerleme"), () => Sim.TeamWork(1, true), Sim.Staff != 1 || Sim.Feature == 6, "team_work");
                    Action(DisplayText.L("Günü kapat • maaş ve tahsilat"), () => Sim.FinishTeamDay(), false, "finish_team_day");
                    break;
                case 9:
                    Line(Lf("Toplam bordro: %d USD", Sim.PayrollPaid), 16);
                    Action(DisplayText.L("Yeniden başla"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Hosting fırsatına bak"), () => Sim.OpenHosting(), false, "open_hosting");
                    break;
                case 10:
                    Action(DisplayText.L("2 gün • kısa süreli yük"), () => Sim.SelectHosting(1), false, "select_hosting");
                    Action(DisplayText.L("9 gün • sürekli yük"), () => Sim.SelectHosting(2), false, "select_hosting");
                    break;
                case 11:
                    Line(Lf("Rack %s • Ağ %s", Sim.RackOwned ? DisplayText.L("hazır") : DisplayText.L("yetersiz"), Sim.Uplink ? DisplayText.L("hazır") : DisplayText.L("yetersiz")), 17);
                    Action(DisplayText.L("Ekipman ve darboğazları incele"), () => GoBaseTab(2), false, "go_tab");
                    Action(DisplayText.L("Hazır rack paketi • 360 USD"), () => Sim.BuyRack(), Sim.RackOwned || Sim.Cash < 360 || Sim.GearEnabled, "buy_rack");
                    Action(DisplayText.L("Uplink al • 110 USD"), () => Sim.BuyUplink(), Sim.Uplink || Sim.Cash < 110 || Sim.GearEnabled, "buy_uplink");
                    Action(Lf("Kiralık kapasite • işletme neti %+d USD", Sim.HostingMargin(true)), () => Sim.RunHosting(true), false, "run_hosting");
                    Action(Lf("Yerel kapasite • işletme neti %+d USD", Sim.HostingMargin(false)), () => Sim.RunHosting(false), false, "run_hosting");
                    break;
                case 12:
                    Action(DisplayText.L("Yeniden başla"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Bulut ek hizmetlerini karşılaştır"), () => Sim.OpenServices(), Sim.HostingServed == 0, "open_services");
                    break;
                case 13:
                    Action(DisplayText.L("Arşiv kurtarma • kurulum 75 USD"), () => Sim.AddService(0), Sim.ArchiveProduct || Sim.Cash < 75, "add_service");
                    Action(DisplayText.L("Yönetilen DB • kurulum 105 USD"), () => Sim.AddService(1), Sim.ManagedDb || Sim.Cash < 105, "add_service");
                    Action(DisplayText.L("Üç günlük sonucu gör"), () => Sim.CloseServices(), false, "close_services");
                    break;
                case 14:
                    Action(DisplayText.L("Yeniden başla"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Müşteri Portföyü • yeni dönem"), () => Sim.StartPortfolio(), false, "start_portfolio");
                    break;
                case 15:
                    Line(DisplayText.L("Mahalle Stüdyosu: gecikme toleransı 4 saat. Klinik: en çok 2 saat ve öncelikli destek ister."), 15);
                    for (var i = 0; i < 2; i++)
                    {
                        var ci = i;
                        foreach (var prior in new[] { false, true })
                        {
                            var cp = prior;
                            var offer = CustomerLifecycle.Offer(ci, cp);
                            Action(Lf("%s • %s • %d USD", DisplayText.L(offer.GetString("name", "")), DisplayText.L(cp ? "Öncelik" : "Ekonomi"), offer.GetInt("price", 0)),
                                () => Sim.SignCustomer(ci, cp), false, "sign_customer");
                        }
                    }
                    break;
                case 16:
                case 17:
                {
                    var terms = CustomerLifecycle.Offer(Sim.Portfolio.GetInt("profile", 0), Sim.Portfolio.GetBool("priority", false));
                    Line($"{DisplayText.L(terms.GetString("name", ""))} · {DisplayText.L(Sim.Portfolio.GetBool("priority", false) ? "Öncelik" : "Ekonomi")}", 19);
                    Line(Lf("Müdahale sözü ≤%d saat · İhlalde olay başına %d USD telafi", terms.GetInt("limit", 0), terms.GetInt("credit", 0)), 14);
                    foreach (var raw in Sim.Portfolio.GetList("records"))
                    {
                        if (raw is Dictionary<string, object> row)
                            Line(Lf("Dönem %d • %d sa • fatura %d USD / gider %d USD / telafi %d USD / net %d USD",
                                row.GetInt("event", 0), row.GetInt("delay", 0), row.GetInt("gross", 0), row.GetInt("cost", 0), row.GetInt("credit", 0), row.GetInt("net", 0)), 15);
                    }
                    if (Sim.Phase == 16)
                    {
                        var normal = Sim.CustomerQuote(false);
                        var reserve = Sim.CustomerQuote(true);
                        Line(Lf("Dönem %d · Yük %d / imza kapasitesi %d · İmza anındaki kuyruk %d/6",
                            normal.GetInt("event", 0), normal.GetInt("demand", 0), Sim.Portfolio.GetInt("cap", 0), Sim.Portfolio.GetInt("queue", 0)), 15);
                        Line(Lf("Beklenen telafi: mevcut %d USD, rezervli %d USD. Rezerv gideri +95 USD.",
                            normal.GetInt("credit", 0), reserve.GetInt("credit", 0)), 14);
                        Action(Lf("Mevcut kaynak • %d sa / net %d USD", normal.GetInt("delay", 0), normal.GetInt("net", 0)),
                            () => Sim.CloseCustomerPeriod(false), Sim.Cash < normal.GetInt("cost", 0), "close_customer_period");
                        Action(Lf("Destek + kapasite rezervi • %d sa / net %d USD", reserve.GetInt("delay", 0), reserve.GetInt("net", 0)),
                            () => Sim.CloseCustomerPeriod(true), Sim.Cash < reserve.GetInt("cost", 0), "close_customer_period");
                    }
                    else
                    {
                        if (OperationsCycle.IsActive(Sim.Portfolio) && Sim.Portfolio.GetInt("cap", 0) < 5)
                            Action(DisplayText.L("Canlı taşımayı karşılaştır"), () => Sim.OpenMigration(), false, "open_migration");
                        Action(DisplayText.L("Doğrudan haftaya geç • yoğun destek"), () => Sim.StartWeek(0), false, "start_week");
                        Action(DisplayText.L("Doğrudan haftaya geç • ürün fırsatı"), () => Sim.StartWeek(1), false, "start_week");
                        Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    }
                    break;
                }
                case 18:
                {
                    Line(Lf("Hizmette %d kapasite; hedef 5. Taşıma tamamlanmadan kapasite ve gelir değişmez.", Sim.CurrentBillableCap()), 16);
                    string[] names = { DisplayText.L("Doğrudan"), DisplayText.L("Bakım penceresi"), DisplayText.L("Paralel kapasite") };
                    for (var i = 0; i < 3; i++)
                    {
                        var mi = i;
                        var quote = Sim.MigrationQuote(mi);
                        Line(Lf("%s: %d iş saati, %d sa kesinti, %d USD telafi",
                            names[mi], quote.GetInt("work", 0), quote.GetInt("outage", 0), quote.GetInt("credit", 0)), 14);
                        Action(Lf("%s · %d USD", names[mi], quote.GetInt("price", 0)),
                            () => Sim.CommitMigration(mi),
                            Sim.Time < quote.GetInt("work", 0) || Sim.Cash < quote.GetInt("price", 0) + quote.GetInt("credit", 0),
                            "commit_migration");
                    }
                    Action(DisplayText.L("Vazgeç • hizmeti koru • 0 USD"), () => Sim.LeaveMigration(), false, "leave_migration");
                    break;
                }
                case 19:
                    Line(Lf("Hizmette %d kapasite · Kalan iş %d saat", Sim.CurrentBillableCap(), Sim.Migration.GetInt("left", 0)), 16);
                    Action(DisplayText.L("1 saat taşıma işi yap"), () => Sim.MigrationWork(), false, "migration_work");
                    Line(DisplayText.L("Hazırlık duraklatılabilir (F5). Tahsilat veya yeni kapasite henüz yok."), 14);
                    break;
                case 20:
                    Line(Lf("Kullanımdaki kapasite: %d", Sim.CurrentBillableCap()), 18);
                    Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Hafta • yoğun destek"), () => Sim.StartWeek(0), false, "start_week");
                    Action(DisplayText.L("Hafta • ürün fırsatı"), () => Sim.StartWeek(1), false, "start_week");
                    break;
                case 21:
                {
                    var w = Sim.Week;
                    Line(Lf("Gün %d/5 · Kurucu %d saat · Destek %d", w.GetInt("day", 1), w.GetInt("hours", 0), w.GetInt("queue", 0)), 17);
                    Line(Lf("Kurumsal %d/5 · Ürün %d/5 · Bakım %d/3", w.GetInt("enterprise", 0), w.GetInt("release", 0), w.GetInt("maintenance", 0)), 15);
                    string[] labels = { DisplayText.L("Destek"), DisplayText.L("Kurumsal teslim"), DisplayText.L("Ürün"), DisplayText.L("Bakım") };
                    for (var i = 0; i < 4; i++)
                    {
                        var ti = i;
                        var done = (ti == 0 && w.GetInt("queue", 0) == 0)
                            || (ti == 1 && w.GetInt("enterprise", 0) >= 5)
                            || (ti == 2 && w.GetInt("release", 0) >= 5)
                            || (ti == 3 && w.GetInt("maintenance", 0) >= 3);
                        var row = new GameObject($"WeekRow{ti}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                        row.transform.SetParent(Panel, false);
                        row.GetComponent<HorizontalLayoutGroup>().spacing = 6f;
                        var rowLe = row.AddComponent<LayoutElement>();
                        rowLe.minHeight = 32f;
                        rowLe.preferredHeight = 32f;

                        var founderBtn = UiHelpers.CreateButton("FounderTask", row.transform, labels[ti] + DisplayText.L(" · Kurucu"), () => { Sim.WeeklyTask(ti); Refresh(); });
                        founderBtn.interactable = !(done || w.GetInt("hours", 0) == 0);
                        var fLe = founderBtn.gameObject.AddComponent<LayoutElement>();
                        fLe.minHeight = 32f;
                        fLe.flexibleWidth = 1f;

                        var isSys = ti == 0 || ti == 3;
                        var expertBtn = UiHelpers.CreateButton("ExpertTask", row.transform, isSys ? DisplayText.L("Sistemci") : DisplayText.L("Yazılımcı"), () => { Sim.WeeklyTask(ti, true); Refresh(); });
                        expertBtn.interactable = !(done || (isSys ? (!w.GetBool("systems", false) || w.GetBool("sys_used", false)) : (!w.GetBool("developer", false) || w.GetBool("dev_used", false))));
                        var eLe = expertBtn.gameObject.AddComponent<LayoutElement>();
                        eLe.minWidth = 92f;
                        eLe.preferredWidth = 92f;
                        eLe.minHeight = 32f;
                    }
                    Line(Lf("Bordro %d USD · Son tahsilat 5. gün", w.GetInt("wages", 0)), 14);
                    Action(DisplayText.L("Günü bordroyla kapat"), () => Sim.CloseWeekDay(), false, "close_week_day");
                    break;
                }
                case 22:
                    Line(Lf("Kalan destek %d · Tahsilat sonrası net %+d USD", Sim.Week.GetInt("queue", 0), Sim.Week.GetInt("cash", 0) - Sim.Week.GetInt("initial_cash", 0)), 17);
                    Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("İkinci haftaya geç"), () => Sim.ExtendedStart(), false, "extended_start");
                    break;
                case 23:
                {
                    var s = Sim.Sustain;
                    var demand = s.GetInt("period", 0) == 2 ? 4 : 5;
                    Line(Lf("Hafta %d / 3 · Kurucu %d saat · Destek %d", s.GetInt("period", 0), s.GetInt("hours", 0), s.GetInt("queue", 0)), 17);
                    Line(Lf("İşlem kapasitesi %d · Ürün %d/5 · Tek seferlik iş %d/3", s.GetInt("cap", 0), s.GetInt("progress", 0), s.GetInt("orders", 0)), 15);
                    if (s.GetBool("active", false))
                        Line(Lf("Süren müşteri: yük %d · Yanıt hedefi %d saat · Dönem faturası %d USD", demand, s.GetInt("term", 0), s.GetInt("fee", 0)), 15);
                    else
                        Line(DisplayText.L("Süren müşteri yok; yinelenen fatura ve yeni müşteri desteği oluşmaz."), 15);
                    string[] names = { DisplayText.L("Destek"), DisplayText.L("Tek seferlik iş"), DisplayText.L("Ürün"), DisplayText.L("Bakım") };
                    for (var task = 0; task < 4; task++)
                    {
                        var tt = task;
                        var done = (tt == 0 && s.GetInt("queue", 0) == 0)
                            || (tt == 1 && s.GetInt("orders", 0) >= 3)
                            || (tt == 2 && s.GetInt("progress", 0) >= 5)
                            || (tt == 3 && s.GetInt("maintenance", 0) >= 2);
                        var group = new GameObject($"SustainRow{tt}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                        group.transform.SetParent(Panel, false);
                        group.GetComponent<HorizontalLayoutGroup>().spacing = 6f;
                        var gLe = group.AddComponent<LayoutElement>();
                        gLe.minHeight = 33f;
                        gLe.preferredHeight = 33f;

                        var founderBtn = UiHelpers.CreateButton("FounderTask", group.transform, names[tt] + DisplayText.L(" · Kurucu"), () => { Sim.ExtendedTask(tt); Refresh(); });
                        founderBtn.interactable = !(done || s.GetInt("hours", 0) <= 0);
                        var fLe = founderBtn.gameObject.AddComponent<LayoutElement>();
                        fLe.minHeight = 33f;
                        fLe.flexibleWidth = 1f;

                        var isSys = tt == 0 || tt == 3;
                        var specBtn = UiHelpers.CreateButton("SpecialistTask", group.transform, isSys ? DisplayText.L("Sistemci") : DisplayText.L("Yazılımcı"), () => { Sim.ExtendedTask(tt + 4); Refresh(); });
                        specBtn.interactable = !(done || (isSys ? (!s.GetBool("systems", false) || s.GetBool("sys_used", false)) : (!s.GetBool("developer", false) || s.GetBool("dev_used", false))));
                        var sLe = specBtn.gameObject.AddComponent<LayoutElement>();
                        sLe.minWidth = 90f;
                        sLe.preferredWidth = 90f;
                        sLe.minHeight = 33f;
                    }
                    Line(Lf("Haftalık bordro %d USD · Önceki borç %d USD", 5 * ((Sim.Role ? 105 : 0) + (Sim.Staff > 0 ? 140 : 0)), s.GetInt("arrears", 0)), 15);
                    Action(DisplayText.L("Dönemi hesaplayıp kapat"), () => Sim.ExtendedClose(), false, "extended_close");
                    break;
                }
                case 24:
                case 25:
                {
                    foreach (var raw in Sim.Sustain.GetList("results"))
                    {
                        if (raw is not Dictionary<string, object> res) continue;
                        Line(Lf("Hafta %d: yinelenen fatura %d USD · Tek seferlik iş %d USD · Telafi %d USD",
                            res.GetInt("period", 0), res.GetInt("invoice", 0), res.GetInt("project", 0), res.GetInt("credit", 0)), 15);
                        Line(Lf("Bordro ödendi %d USD · Kalan borç %d USD", res.GetInt("paid", 0), res.GetInt("arrears", 0)), 15);
                        if (res.GetBool("had_client", false))
                            Line(res.GetBool("retained", false)
                                ? Lf("Müşteri yeniledi • yanıt %d saat", res.GetInt("delay", 0))
                                : Lf("Müşteri ayrıldı • yanıt %d saat, söz aşılmıştı", res.GetInt("delay", 0)), 15);
                    }
                    if (Sim.Phase == 24) Action(DisplayText.L("Üçüncü haftaya geç"), () => Sim.ExtendedNext(), false, "extended_next");
                    else Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    if (Sim.Phase == 25) Action(DisplayText.L("Yeni müşteri teklifine bak"), () => Sim.OpenGrowth(), false, "open_growth");
                    break;
                }
                case 26:
                {
                    var g = Sim.Growth;
                    var quote = GrowthContracts.Forecast(g, g.GetInt("prospect", 0) == 0 ? 0 : 1);
                    Line(DisplayText.L("Rota Atölyesi · yük 2 · müdahale 3 saat · fatura 260 USD"), 16);
                    Line(Lf("Mevcut hesap: %s · Birlikte yük %d / kapasite %d",
                        DisplayText.L(g.GetBool("existing", false) ? "aktif" : "ayrılmış"), quote.GetInt("load", 0), g.GetInt("cap", 0)), 15);
                    Line(Lf("Müdahale öngörüsü %d saat · mevcut telafi %d USD · yeni telafi %d USD",
                        quote.GetInt("delay", 0), quote.GetInt("old_credit", 0), quote.GetInt("new_credit", 0)), 15);
                    if (g.GetInt("prospect", 0) == 0)
                    {
                        Action(DisplayText.L("Teklifi kabul et • kurulum 55 USD"), () => Sim.DecideGrowth(0), Sim.Cash < 55, "decide_growth");
                        Action(DisplayText.L("Ertele • ücretsiz"), () => Sim.DecideGrowth(1), false, "decide_growth");
                        Action(DisplayText.L("Reddet • teklif kapanır"), () => Sim.DecideGrowth(2), false, "decide_growth");
                    }
                    else
                    {
                        Action(DisplayText.L("Mevcut sözleşmelerle dönemi başlat"), () => Sim.DecideGrowth(1), false, "decide_growth");
                    }
                    break;
                }
                case 27:
                {
                    var g = Sim.Growth;
                    Line(Lf("Dönem %d/2 · Kurucu %d saat · Destek %d", g.GetInt("period", 0), g.GetInt("left", 0), g.GetInt("queue", 0)), 17);
                    Line(Lf("Aktif hesap: %d · Yeni tahsilat dönem sonunda", (g.GetBool("existing", false) ? 1 : 0) + (g.GetInt("prospect", 0) == 1 ? 1 : 0)), 15);
                    Action(DisplayText.L("Kurucu • destek kuyruğunu azalt"), FounderGrowthSupport, g.GetInt("left", 0) == 0 || g.GetInt("queue", 0) == 0, "founder_growth_support");
                    Action(DisplayText.L("Sistemci • destek kuyruğunu azalt"), () => Sim.GrowthHelp(4), !g.GetBool("staff", false) || g.GetBool("used_staff", false) || g.GetInt("queue", 0) == 0, "growth_help");
                    Action(DisplayText.L("Hizmet dönemini tamamla ve faturalandır"), () => Sim.GrowthClose(), false, "growth_close");
                    break;
                }
                case 28:
                case 29:
                {
                    var g = Sim.Growth;
                    foreach (var raw in g.GetList("records"))
                    {
                        if (raw is not Dictionary<string, object> row) continue;
                        Line(Lf("Dönem %d · Eski fatura %d USD · Rota faturası %d USD", row.GetInt("period", 0), row.GetInt("old_invoice", 0), row.GetInt("new_invoice", 0)), 16);
                        Line(Lf("Müdahale %d saat · Telafi eski/yeni %d USD / %d USD", row.GetInt("delay", 0), row.GetInt("old_credit", 0), row.GetInt("new_credit", 0)), 14);
                        Line(Lf("Kasa %d USD · Bordro/borç ödemesi %d USD · Kalan borç %d USD", row.GetInt("cash", 0), row.GetInt("paid", 0), row.GetInt("debt", 0)), 14);
                    }
                    if (Sim.Phase == 28) Action(DisplayText.L("Sonraki hizmet dönemine geç"), () => Sim.GrowthNext(), false, "growth_next");
                    else Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    if (Sim.Phase == 29 && g.GetBool("existing", false) && g.GetInt("prospect", 0) == 1)
                        Action(DisplayText.L("İşletme darboğazını çöz"), () => Sim.OpenOperator(), false, "open_operator");
                    break;
                }
                case 30:
                    Line(DisplayText.L("Aynı iki müşteri ve kasa; yalnız zorlayan koşulu seç."), 16);
                    Action(DisplayText.L("Yoğun destek kuyruğu"), () => Sim.OperatorStart(0), false, "operator_start");
                    Action(DisplayText.L("Fiziksel hat sınırı"), () => Sim.OperatorStart(1), false, "operator_start");
                    break;
                case 31:
                {
                    var op = Sim.Operator;
                    var health = OperatorChoice.Forecast(op);
                    var bottleneck = health.GetInt("capacity", 0) < 5
                        ? DisplayText.L("Fiziksel hat")
                        : (op.GetInt("queue", 0) > 2 ? DisplayText.L("Destek") : DisplayText.L("Hizmet hazır"));
                    Line(Lf("Sınır: %s · Yük 5 / canlı kapasite %d · Kuyruk %d", bottleneck, health.GetInt("capacity", 0), op.GetInt("queue", 0)), 17);
                    Line(Lf("Tahmini yanıt %d saat · Kurucu %d saat · Bordro %d USD", health.GetInt("delay", 0), op.GetInt("hours", 0), health.GetInt("wages", 0)), 14);
                    if (op.GetBool("link_bought", false) && !op.GetBool("link_live", false))
                        Line(DisplayText.L("Hat satın alındı, henüz devrede değil."), 15);
                    Action(DisplayText.L("Kurucu • 1 saatte 2 talep"), FounderOperatorSupport, op.GetInt("hours", 0) == 0 || op.GetInt("queue", 0) == 0, "founder_operator_support");
                    Action(DisplayText.L("Sistemci • mevcut vardiyada 3 talep"), () => Sim.OperatorTask(1), !op.GetBool("sys", false) || op.GetBool("sys_used", false) || op.GetInt("queue", 0) == 0, "operator_task");
                    if (!op.GetBool("hire", false))
                    {
                        Line(DisplayText.L("Koordinatör: işe giriş 125 USD / hafta 120 USD"), 14);
                        Action(DisplayText.L("Destek koordinatörü al"), () => Sim.OperatorTask(2), Sim.Cash < 125, "operator_task");
                    }
                    else
                    {
                        Action(DisplayText.L("Koordinatörü desteğe ata • 1 saatte 3 talep"), () => Sim.OperatorTask(3), op.GetInt("hire_hours", 0) == 0 || op.GetInt("queue", 0) == 0, "operator_task");
                    }
                    if (!op.GetBool("link_bought", false))
                        Action(DisplayText.L("Hat yatırımı • 165 USD / işletme 30 USD"), () => Sim.OperatorTask(4), Sim.Cash < 165, "operator_task");
                    else if (!op.GetBool("link_live", false))
                        Action(DisplayText.L("Hattı devreye al • 1 kurucu saati"), () => Sim.OperatorTask(5), op.GetInt("hours", 0) == 0, "operator_task");
                    Action(DisplayText.L("Dönemi kapat • 2 ayrı fatura"), () => Sim.OperatorTask(6), false, "operator_task");
                    if (op.GetList("log").Count == 0)
                        Action(DisplayText.L("Vazgeç • masraf yok"), () => Sim.OperatorCancel(), false, "operator_cancel");
                    break;
                }
                case 32:
                {
                    var bill = Sim.Operator.GetDict("bill");
                    Line(Lf("Eski fatura %d USD · Rota %d USD · Telafi %d USD / %d USD",
                        bill.GetInt("old_invoice", 0), bill.GetInt("new_invoice", 0), bill.GetInt("old_credit", 0), bill.GetInt("new_credit", 0)), 16);
                    Line(Lf("Müşteriler: eski %s · Rota %s · Yanıt %d saat",
                        DisplayText.L(bill.GetBool("old_retained", false) ? "aktif" : "ayrılmış"),
                        DisplayText.L(bill.GetBool("new_retained", false) ? "aktif" : "ayrılmış"),
                        bill.GetInt("delay", 0)), 15);
                    Line(Lf("Bordro %d USD · Hat işletmesi %d USD · Kalan borç %d USD",
                        bill.GetInt("wages", 0), bill.GetInt("link_cost", 0), bill.GetInt("debt", 0)), 14);
                    Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    if (bill.GetBool("old_retained", false) && bill.GetBool("new_retained", false))
                        Action(DisplayText.L("İkinci alanı karşılaştır"), () => Sim.OpenSite(), false, "open_site");
                    break;
                }
                case 33:
                    Line(DisplayText.L("Rota Atölyesi dışında hiçbir hesap yer değiştirmez."), 15);
                    Action(DisplayText.L("2 gün • geçici yük"), () => Sim.SiteStart(2), false, "site_start");
                    Action(DisplayText.L("14 gün • sürekli yük"), () => Sim.SiteStart(14), false, "site_start");
                    break;
                case 34:
                {
                    var st = Sim.Site;
                    var rent = SecondSite.Quote(st, false);
                    var owned = SecondSite.Quote(st, true);
                    var loc = st.GetString("location", "primary");
                    var room = st.GetInt("room", 0);
                    Line(Lf("Aynı %d gün · dış kaynak net %+d USD · kendi alanın %+d USD", st.GetInt("days", 0), rent.GetInt("net", 0), owned.GetInt("net", 0)), 16);
                    Line(Lf("Rota yeri: %s · Paylaşılan destek kuyruğu %d", SiteName(loc), st.GetInt("queue", 0)), 15);
                    if (room == 0 && loc == "primary")
                    {
                        Action(DisplayText.L("Bitişik odayı al • 440 USD"), () => SiteAction(0), Sim.Cash < 440, "site_action");
                        Action(DisplayText.L("Rota için dış kaynak ayır"), () => SiteAction(4), Sim.Cash < 95 * st.GetInt("days", 0), "site_action");
                    }
                    else if (room == 1)
                    {
                        Line(DisplayText.L("Boş oda beklemede; gelir yok."), 15);
                        Action(DisplayText.L("Odayı çalıştır • 120 USD + 1 saat"), () => SiteAction(1), Sim.Cash < 120 || st.GetInt("hours", 0) < 1, "site_action");
                    }
                    else if (st.GetBool("pending", false))
                    {
                        Action(DisplayText.L("Taşımayı tamamla • 65 USD + 1 saat"), () => SiteAction(3), Sim.Cash < 65 || st.GetInt("hours", 0) < 1, "site_action");
                    }
                    else if (room == 2 && loc == "primary")
                    {
                        Action(DisplayText.L("Rota için taşımayı hazırla"), () => SiteAction(2), Sim.Cash < 65, "site_action");
                    }
                    if (loc == "annex" || loc == "vendor")
                    {
                        var runCost = loc == "annex" ? owned.GetInt("running", 0) : rent.GetInt("running", 0);
                        Action(DisplayText.L("Rota hizmetini tamamla ve bir kez faturalandır"), () => SiteAction(5), Sim.Cash < runCost, "site_action");
                    }
                    break;
                }
                case 35:
                {
                    var outcome = Sim.Site.GetDict("bill");
                    Line(Lf("Rota · hizmet yeri %s · %d gün", SiteName(outcome.GetString("site", "")), outcome.GetInt("days", 0)), 17);
                    Line(Lf("Tek fatura %d USD · İşletme %d USD · Yatırım %d USD · Net %+d USD",
                        outcome.GetInt("receipt", 0), outcome.GetInt("running", 0), outcome.GetInt("invested", 0), outcome.GetInt("net", 0)), 15);
                    Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Rakip yenileme teklifine bak"), () => Sim.OpenRival(), false, "open_rival");
                    break;
                }
                case 36:
                    Action(DisplayText.L("Rota Atölyesi • fiyata duyarlı"), () => Sim.RivalPick(0), false, "rival_pick");
                    Action(DisplayText.L("Mevcut müşteri • sürekliliğe duyarlı"), () => Sim.RivalPick(1), false, "rival_pick");
                    break;
                case 37:
                {
                    var buyer = Sim.Rival.GetInt("buyer", 0);
                    Line(Lf("BulutHan rakip teklifi · %d USD / %d saat müdahale", buyer == 0 ? 240 : 300, buyer == 0 ? 4 : 3), 16);
                    var proof = RivalRenewal.Forecast(Sim.Rival, 1);
                    Line(DisplayText.L("Güçlü söz yalnız ölçülebilir kapasite, düşük kuyruk ve hazır ikinci alanla verilir."), 15);
                    Action(DisplayText.L("Ekonomik teklif • 215 USD / 5 saat"), () => Sim.RivalAction(2), false, "rival_action");
                    Action(DisplayText.L("Ölçülü süreklilik • 315 USD / 2 saat"), () => Sim.RivalAction(3), !proof.GetBool("qualified", false) || Sim.Cash < 80, "rival_action");
                    Line(DisplayText.L("Hazır ek kapasite rezervi • 80 USD"), 14);
                    break;
                }
                case 38:
                {
                    var report = Sim.Rival.GetDict("report");
                    if (report.Count == 0)
                    {
                        Action(DisplayText.L("Planlı kesintiyi ölç"), () => Sim.RivalAction(4), false, "rival_action");
                    }
                    else
                    {
                        Line(Lf("Hizmet kesintisi %d saat · Müdahale %d saat", report.GetInt("downtime", 0), report.GetInt("response", 0)), 16);
                        Line(Lf("Arşivden veri dönüşü %d saat · Örnek kayıp %d", report.GetInt("restore", 0), report.GetInt("lost", 0)), 15);
                        Action(DisplayText.L("Müşteri kararını ve faturayı işle"), () => Sim.RivalAction(5), false, "rival_action");
                    }
                    break;
                }
                case 39:
                {
                    var bill = Sim.Rival.GetDict("bill");
                    Line(Lf("Seçilen: %s · Bu sözleşmenin faturası %d USD", DisplayText.L(bill.GetBool("won", false) ? "Bizim teklif" : "BulutHan"), bill.GetInt("invoice", 0)), 17);
                    Line(Lf("Bordro %d USD · Ödenen %d USD · Kalan borç %d USD", bill.GetInt("wage", 0), bill.GetInt("paid", 0), bill.GetInt("debt", 0)), 15);
                    Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    Action(DisplayText.L("Şirket hedefini aç"), () => Sim.OpenGoal(), false, "open_goal");
                    break;
                }
                case 40:
                {
                    var plan = Sim.CampaignSeed();
                    Line(DisplayText.L("Başarı: arka arkaya 2 sağlam dönem; hizmet geliri gideri karşılasın, bordro borcu kalmasın."), 15);
                    Action(DisplayText.L("Paylaşımlı ekonomi • iki hesabı koru"), () => Sim.StartGoal(0), !plan.GetBool("inc", false) || !plan.GetBool("rota", false), "start_goal");
                    Line(DisplayText.L("Mevcut iki fiyat; ortak işletme 35 USD. İki hizmet sözü aynı anda korunur."), 14);
                    Action(DisplayText.L("Uzman premium • yalnız ana müşteri"), () => Sim.StartGoal(1), !plan.GetBool("proof", false) || !plan.GetBool("spare", false) || !plan.GetBool("inc", false), "start_goal");
                    Line(DisplayText.L("Ölçülmüş söz ve hazır oda gerekir. Rota yenilenmez. Doğrulanmış bakım ek bedeli 365 USD; rezerv 80 USD."), 14);
                    break;
                }
                case 41:
                {
                    var g = Sim.Goal;
                    var forecastNow = CompanyGoal.Forecast(g);
                    Line(Lf("Dönem %d/3 · Ardışık hedef %d/2 · Kurucu %d saat", g.GetInt("period", 0), g.GetInt("streak", 0), g.GetInt("hours", 0)), 16);
                    Line(Lf("Yük %d · Destek %d · Olası müdahale %d saat · Eski bordro borcu %d USD",
                        forecastNow.GetInt("demand", 0), g.GetInt("queue", 0), forecastNow.GetInt("response", 0), g.GetInt("debt", 0)), 15);
                    Action(DisplayText.L("Kurucu • hedef desteği"), () => Sim.GoalTask(3), g.GetInt("hours", 0) == 0 || g.GetInt("queue", 0) == 0, "goal_task");
                    Action(DisplayText.L("Sistemci • hedef desteği"), () => Sim.GoalTask(4), !g.GetBool("sys", false) || g.GetBool("sys_used", false) || g.GetInt("queue", 0) == 0, "goal_task");
                    Action(DisplayText.L("Planlı bakım • 1 saat"), () => Sim.GoalTask(5), g.GetInt("hours", 0) == 0 || g.GetBool("maint", false), "goal_task");
                    Action(DisplayText.L("Kısa ücretli iş • 2 saat / 180 USD"), () => Sim.GoalTask(6), g.GetInt("hours", 0) < 2 || g.GetBool("side", false), "goal_task");
                    Action(DisplayText.L("Hedef dönemini kapat"), () => Sim.GoalTask(7), false, "goal_task");
                    break;
                }
                case 42:
                case 43:
                {
                    var g = Sim.Goal;
                    foreach (var raw in g.GetList("records"))
                    {
                        if (raw is not Dictionary<string, object> row) continue;
                        Line(Lf("Dönem %d · Hizmet %d USD / gider %d USD · Bordro borcu %d USD",
                            row.GetInt("period", 0), row.GetInt("service", 0), row.GetInt("costs", 0), row.GetInt("debt", 0)), 15);
                        Line(Lf("Müdahale %d saat · Telafi %d USD · Tek seferlik %d USD",
                            row.GetInt("response", 0), row.GetInt("credit", 0), row.GetInt("oneoff", 0)), 14);
                    }
                    if (Sim.Phase == 42)
                    {
                        Action(DisplayText.L("Sonraki hedef dönemine geç"), () => Sim.GoalNext(), false, "goal_next");
                    }
                    else
                    {
                        Line(DisplayText.L(g.GetInt("status", 0) == 1 ? "Şirket hedefi tamamlandı." : "Üç dönem bitti; şirket hedefi oluşmadı."), 19);
                        Action(DisplayText.L("Baştan dene"), ResetDay, false, "reset_day");
                    }
                    break;
                }
            }

            Line($"{DisplayText.L("PROTOTİP  /  KURMACA ŞİRKET · F5 Kaydet · F9 Yükle")} · v{DisplayText.VersionLabel()} · {DisplayText.L("Para birimi: USD")}", 12, MenuStyle071.Hex("#a0b6c0"));
            if (!string.IsNullOrEmpty(SaveInfo)) Line(DisplayText.L(SaveInfo), 13);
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

        public void OpenEvening() => Evening = true;

        public void RunBaseWork()
        {
            if (Working) return;
            StartCoroutine(BaseWorkRoutine());
        }

        private IEnumerator BaseWorkRoutine()
        {
            Working = true;
            Refresh();
            while (Sim.Phase == 1)
            {
                yield return new WaitForSeconds(0.62f);
                Sim.Work();
                Refresh();
            }
            Working = false;
            Refresh();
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
            if (!string.IsNullOrEmpty(AutoCapture) && delta > 0f)
                FpsSamples.Add(delta * 1000f);

            if (FounderGroup != null)
            {
                var seconds = Time.realtimeSinceStartup;
                var pose = Working ? new Vector3(-0.34f, -0.16f, -0.75f) : Vector3.zero;
                FounderGroup.transform.localPosition = Vector3.Lerp(FounderGroup.transform.localPosition, pose, Mathf.Min(delta * 8.0f, 1.0f));
                var rot = FounderGroup.transform.localEulerAngles;
                rot.x = Mathf.LerpAngle(rot.x, Working ? 0.12f * Mathf.Rad2Deg : 0f, Mathf.Min(delta * 8.0f, 1.0f));
                FounderGroup.transform.localEulerAngles = rot;
                for (var i = 0; i < Hands.Count; i++)
                {
                    var hp = Hands[i].transform.localPosition;
                    hp.y = Working ? (1.02f + 0.035f * Mathf.Sin(seconds * 25.0f + i * 2.0f)) : 0.69f;
                    hp.z = Working ? -0.33f : -0.24f;
                    Hands[i].transform.localPosition = hp;
                }
            }

            if (!Walk || PovCamera == null) return;
            if (Input.GetKey(KeyCode.LeftArrow)) CursorYaw += delta;
            if (Input.GetKey(KeyCode.RightArrow)) CursorYaw -= delta;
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

        private IEnumerator CaptureRoutine()
        {
            yield return new WaitForSeconds(1.0f);
            UnityEngine.ScreenCapture.CaptureScreenshot(Path.Combine(AutoCapture, "01-gunduz-izometrik.png"));
            yield return new WaitForSeconds(0.5f);
            Application.Quit(0);
        }

        private IEnumerator LocalUiQaRoutine(string path)
        {
            yield return new WaitForSeconds(0.45f);
            Debug.Log($"VISIBLE_UI_QA_OK {Screen.width}x{Screen.height}");
            Application.Quit(0);
        }

        public void GoBaseTab(int tab)
        {
            ActiveTab = tab;
            Refresh();
        }

        public void SetPreview(int group, int index)
        {
            PreviewGroup = group;
            PreviewIndex = index;
        }

        public void ConfirmPreview()
        {
            if (Sim.InstallGear(PreviewGroup, PreviewIndex))
            {
                PreviewGroup = -1;
                SyncGearScene();
            }
        }

        public void GearPanel()
        {
            Line(DisplayText.L("EKİPMAN / KURULUM"), 17, MenuStyle071.Hex("#99d9c8"));
            var now = EquipmentCatalog.State(Sim.GearPicks());
            Line(Lf("Yerel %d · Ağ %d · Soğutma %d", now.GetInt("cap", 0), now.GetInt("network", 0), now.GetInt("thermal", 0)), 21);
            Line(Lf("Rack %d/%d yuva · Alan %d/3 · %d USD/gün", now.GetInt("slot_need", 0), now.GetInt("slot_have", 0), now.GetInt("floor", 0), now.GetInt("daily", 0)), 14);
            Line(DisplayText.L("Sınır: ") + DisplayText.L(now.GetString("reason", "")), 16, MenuStyle071.Hex("#f0c980"));
            if (Sim.Phase != 11 || Sim.RackOwned || Sim.Uplink)
            {
                Line(DisplayText.L("Kurulum güncel hosting teklifi içindir. Normal sözleşme ve eski altyapı oyunu aynen sürer."), 15);
                return;
            }
            if (PreviewGroup >= 0)
            {
                var q = Sim.GearQuote(PreviewGroup, PreviewIndex);
                Line($"{DisplayText.L(q.GetString("name", ""))}  /  {q.GetInt("price", 0)} USD", 21);
                Line(Lf("Sonrasında: %d işlem kapasitesi, %d USD/gün, %d/3 alan. Sınır: %s.",
                    q.GetInt("cap", 0), q.GetInt("daily", 0), q.GetInt("floor", 0), DisplayText.L(q.GetString("reason", ""))), 15);
                if (q.GetBool("already", false)) Line(DisplayText.L("Bu parça zaten kurulu; ikinci ücret yok."), 14);
                else if (q.GetInt("floor", 0) > 3) Line(DisplayText.L("Ofis zemini bu yerleşime yetmiyor."), 14);
                else if (Sim.Cash < q.GetInt("price", 0)) Line(DisplayText.L("Kasa bu parçaya yetmiyor."), 14);
                Action(DisplayText.L("Kurulumu onayla"), ConfirmPreview, !q.GetBool("allowed", false), "confirm_preview");
                Action(DisplayText.L("Vazgeç • ücret yok"), () => PreviewGroup = -1, false, "cancel_preview");
                return;
            }
            string[] labels = { DisplayText.L("İşlem"), DisplayText.L("Kabin"), DisplayText.L("Soğutma"), DisplayText.L("Ağ") };
            var picks = Sim.GearPicks();
            for (var group = 0; group < 4; group++)
            {
                var g = group;
                var tiers = EquipmentCatalog.Tiers(group);
                var installed = picks[group] >= 0 && picks[group] < tiers.Count
                    ? DisplayText.L(tiers[picks[group]].GetString("name", ""))
                    : DisplayText.L("Kurulu değil");
                Action($"{labels[group]}   /   {installed}", () => GearGroup = g, GearGroup == g, "select_gear_group");
            }
            Line(Lf("%s seçenekleri", labels[GearGroup]), 15, MenuStyle071.Hex("#99d9c8"));
            var opts = EquipmentCatalog.Tiers(GearGroup);
            for (var idx = 0; idx < opts.Count; idx++)
            {
                var i = idx;
                Action(Lf("%s  ·  %d USD", DisplayText.L(opts[idx].GetString("name", "")), opts[idx].GetInt("price", 0)), () => SetPreview(GearGroup, i), false, "set_preview");
            }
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

            var legacy = Sim.Founder.Count == 0;
            var newDesk = legacy && AddAsset("desk_0", new Vector3(-1.75f, 0f, -1.20f), 0.785f);
            foreach (var node in DeskGeometry)
                if (node != null) node.SetActive(legacy && !newDesk);
            if (legacy)
            {
                AddAsset("pc_0", new Vector3(-2.55f, 0.88f, -1.18f), 0.37f);
                AddAsset("coffee", new Vector3(0.86f, 0.76f, -2.15f), 0.34f, Mathf.PI);
            }
            foreach (var node in RackGeometry)
                if (node != null) node.SetActive(!hasRack);
        }

        public void SetupDisplaySelector(Transform layer)
        {
            ResolutionPicker = UiHelpers.CreateDropdown(
                layer,
                "ResolutionPicker",
                new[]
                {
                    DisplayText.L("1080p • Yerel çözünürlük"),
                    DisplayText.L("720p • Küçük pencere"),
                },
                MenuStyle071.GlassSoft,
                MenuStyle071.Border,
                MenuStyle071.Ink,
                14);
            MenuStyle071.Place(ResolutionPicker.GetComponent<RectTransform>(), 28, 89, 230, 36);
            ResolutionPicker.onValueChanged.AddListener(SetDisplayChoice);

            ResolutionHint = UiHelpers.CreateLabel("ResolutionHint", layer, "", 13);
            ResolutionHint.color = MenuStyle071.Hex("#c6dce1");
            MenuStyle071.Place(ResolutionHint.rectTransform, 30, 130, 260, 24);
            UpdateDisplayControls();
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
            if (FounderGroup != null) FounderGroup.SetActive(false);
        }

        public void FounderGrowthSupport()
        {
            Sim.GrowthHelp(3);
            StartCoroutine(PerformFounderTaskRoutine());
        }

        public void PerformFounderTask()
        {
            StartCoroutine(PerformFounderTaskRoutine());
        }

        private IEnumerator PerformFounderTaskRoutine()
        {
            if (Acting || FounderAnimator == null || Person == null) yield break;
            Acting = true;
            Person.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            FounderAnimator.Play("Walk");
            yield return LerpPair(Person.transform, new Vector3(-1.55f, 0f, -0.49f), OfficeChair != null ? OfficeChair.transform : null, new Vector3(-1.55f, 0f, -0.33f), 0.66f);
            FounderAnimator.Play("Sit");
            yield return new WaitForSeconds(0.65f);
            FounderAnimator.Play("Work");
            yield return new WaitForSeconds(1.15f);
            FounderAnimator.Play("Idle");
            yield return new WaitForSeconds(0.65f);
            Person.transform.localEulerAngles = Vector3.zero;
            FounderAnimator.Play("Walk");
            yield return LerpPair(Person.transform, new Vector3(-1.55f, 0f, 0.3f), OfficeChair != null ? OfficeChair.transform : null, new Vector3(-1.55f, 0f, 0.47f), 0.66f);
            Person.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            FounderAnimator.Play("Idle");
            Acting = false;
        }

        private static IEnumerator LerpPair(Transform a, Vector3 targetA, Transform b, Vector3 targetB, float duration)
        {
            var startA = a.localPosition;
            var startB = b != null ? b.localPosition : Vector3.zero;
            var t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                var u = Mathf.Clamp01(t / duration);
                a.localPosition = Vector3.Lerp(startA, targetA, u);
                if (b != null) b.localPosition = Vector3.Lerp(startB, targetB, u);
                yield return null;
            }
        }

        public void FounderOperatorSupport()
        {
            Sim.OperatorTask(0);
            PerformFounderTask();
        }

        public string SiteName(string key) => key switch
        {
            "annex" => DisplayText.L("Ek oda"),
            "vendor" => DisplayText.L("Dış kaynak"),
            _ => DisplayText.L("Ana oda"),
        };

        public void SiteAction(int action)
        {
            Sim.SiteTask(action);
            SyncAnnex();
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

        public string[] DeveloperArgs()
        {
            return Application.isEditor ? Environment.GetCommandLineArgs() : Array.Empty<string>();
        }
    }
}
