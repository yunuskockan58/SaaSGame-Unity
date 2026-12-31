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
        public Shift Sim = new Shift();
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
            OnInput();
            OnUnhandledKeyInput();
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
            if (col != null) Destroy(col);
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            mat.SetFloat("_Glossiness", 0.32f);
            go.GetComponent<Renderer>().material = mat;
            return go;
        }

        protected GameObject MakeBall(Vector3 pos, Vector3 scaleSize, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scaleSize;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            go.GetComponent<Renderer>().material = mat;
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
            light.intensity = intensity;
            light.range = 6f;
            return light;
        }

        public void MakeRoom()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = MenuStyle071.Hex("#cedcd9") * 0.65f;

            var dirGo = new GameObject("NightLight");
            dirGo.transform.SetParent(transform, false);
            dirGo.transform.localEulerAngles = new Vector3(52f, -28f, 0f);
            NightLight = dirGo.AddComponent<Light>();
            NightLight.type = LightType.Directional;
            NightLight.color = MenuStyle071.Hex("#fff6e8");
            NightLight.intensity = 1.05f;
            NightLight.shadows = LightShadows.Soft;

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
            ServerMat = led.GetComponent<Renderer>().material;
            ServerMat.EnableKeyword("_EMISSION");
            ServerMat.SetColor("_EmissionColor", MenuStyle071.Hex("#7dedd3"));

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

            var scrollGo = new GameObject("PanelScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(card, false);
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;
            var content = new GameObject("Panel", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content.GetComponent<RectTransform>();
            Panel = content.transform;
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
            if (Panel == null) return;
            var b = UiHelpers.CreateButton("ActionBtn", Panel, DisplayText.Dollars(t), () =>
            {
                f?.Invoke();
                Refresh();
            });
            b.interactable = !disabled;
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
            NodeHelpers.ClearChildren(Panel);
            if (VisualLabel != null)
                VisualLabel.text = Walk
                    ? DisplayText.L("V • Yönetim görünümü   |   WASD • Hareket   |   ← → • Bakış")
                    : DisplayText.L("V • İzometrik görünüm / birinci şahıs");

            if (NightLight != null)
                NightLight.intensity = Evening && Sim.Phase == 3 ? 0.34f : 0.75f;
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
            Line($"{Sim.Cash} USD   /   {Sim.Time} saat", 27);
            Line($"Güven {Sim.Trust}   •   Destek kuyruğu {Sim.Queue}", 15, MenuStyle071.Hex("#bcd4db"));

            if (ActiveTab == 2) { GearPanel(); return; }
            if (ActiveTab == 1)
            {
                Line(DisplayText.L("OPERASYON / BUGÜN"), 18, MenuStyle071.Hex("#99d9c8"));
                Line($"Açık iş: {Sim.Queue} destek • {Sim.Feature}/6 özellik", 21);
                Line($"Randevu kapasitesi {Sim.Load}/{Sim.Capacity} · Bordro toplamı {Sim.PayrollPaid} USD", 16);
                Line(DisplayText.Saved(Sim.Headline), 16);
                Action(DisplayText.L("İş kararına dön"), () => GoBaseTab(0));
                return;
            }
            Line(DisplayText.Saved(Sim.Headline), 19);
            if (Sim.Invoice > 0) Line($"İlk tahsilat: +{Sim.Invoice} USD", 15, MenuStyle071.Hex("#9ee3c7"));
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
            Line($"Yerel {now.GetInt("cap", 0)} · Ağ {now.GetInt("network", 0)} · Soğutma {now.GetInt("thermal", 0)}", 21);
            Line($"Rack {now.GetInt("slot_need", 0)}/{now.GetInt("slot_have", 0)} yuva · Alan {now.GetInt("floor", 0)}/3 · {now.GetInt("daily", 0)} USD/gün", 14);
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
                Action(DisplayText.L("Kurulumu onayla"), ConfirmPreview, !q.GetBool("allowed", false));
                Action(DisplayText.L("Vazgeç • ücret yok"), () => PreviewGroup = -1);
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
                Action($"{labels[group]}   /   {installed}", () => GearGroup = g, GearGroup == g);
            }
            var opts = EquipmentCatalog.Tiers(GearGroup);
            for (var idx = 0; idx < opts.Count; idx++)
            {
                var i = idx;
                Action($"{DisplayText.L(opts[idx].GetString("name", ""))}  ·  {opts[idx].GetInt("price", 0)} USD", () => SetPreview(GearGroup, i));
            }
        }

        public bool AddAsset(string id, Vector3 target, float height, float angle = 0f, Transform parent = null)
        {
            var prefab = Resources.Load<GameObject>($"ekipman/{id}");
            if (prefab == null) return false;
            var host = parent != null ? parent : GearScene;
            if (host == null) return false;
            var item = Instantiate(prefab, host, false);
            var renderers = item.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Destroy(item); return false; }
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var k = height / Mathf.Max(0.02f, bounds.size.y);
            item.transform.localScale = Vector3.one * k;
            item.transform.localEulerAngles = new Vector3(0f, angle * Mathf.Rad2Deg, 0f);
            item.transform.localPosition = target;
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
            var newDesk = legacy && AddAsset("desk", new Vector3(-1.75f, 0f, -1.20f), 0.785f);
            foreach (var node in DeskGeometry)
                if (node != null) node.SetActive(legacy && !newDesk);
            if (legacy)
            {
                AddAsset("pc", new Vector3(-2.55f, 0.88f, -1.18f), 0.37f);
                AddAsset("coffee", new Vector3(0.86f, 0.76f, -2.15f), 0.34f);
            }
            foreach (var node in RackGeometry)
                if (node != null) node.SetActive(!hasRack);
        }

        public void SetupDisplaySelector(Transform layer)
        {
            var ddGo = new GameObject("ResolutionPicker", typeof(RectTransform), typeof(Image), typeof(TMP_Dropdown));
            ddGo.transform.SetParent(layer, false);
            ResolutionPicker = ddGo.GetComponent<TMP_Dropdown>();
            MenuStyle071.Place(ddGo.GetComponent<RectTransform>(), 28, 89, 230, 36);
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
                Destroy(FounderMesh);
                FounderMesh = null;
                return;
            }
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
                AnnexIndicatorMat = indicator.GetComponent<Renderer>().material;
                AnnexIndicatorMat.EnableKeyword("_EMISSION");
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
