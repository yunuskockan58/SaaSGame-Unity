using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CoreInt2 = SaaSGame.Core.Int2;

namespace SaaSGame.Tests.PlayMode
{
    public class EndToEndGameplayPlayModeTests
    {
        private string _savedLocale;
        private string _savedSaveRoot;
        private string _testSaveRoot;
        private readonly List<string> _jobTempWarnings = new List<string>();

        private static Type GameType(string fullName)
        {
            var t = Type.GetType($"{fullName}, Assembly-CSharp");
            Assert.IsNotNull(t, $"Could not find type '{fullName}' in Assembly-CSharp");
            return t;
        }

        private static object GetMember(object obj, string name)
        {
            var t = obj.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var prop = t.GetProperty(name, flags);
            if (prop != null) return prop.GetValue(obj);
            var field = t.GetField(name, flags);
            if (field != null) return field.GetValue(obj);
            Assert.Fail($"Member {t.Name}.{name} not found");
            return null;
        }

        private static void SetMember(object obj, string name, object val)
        {
            var t = obj.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var prop = t.GetProperty(name, flags);
            if (prop != null) { prop.SetValue(obj, val); return; }
            var field = t.GetField(name, flags);
            if (field != null) { field.SetValue(obj, val); return; }
            Assert.Fail($"Member {t.Name}.{name} not found");
        }

        private static object Call(object obj, string method, params object[] args)
        {
            var t = obj.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            MethodInfo exact = null;
            MethodInfo fallback = null;
            foreach (var m in t.GetMethods(flags))
            {
                if (m.Name != method) continue;
                var ps = m.GetParameters();
                if (ps.Length == args.Length)
                {
                    bool typesOk = true;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (args[i] != null && !ps[i].ParameterType.IsAssignableFrom(args[i].GetType()))
                        {
                            typesOk = false;
                            break;
                        }
                    }
                    if (typesOk) { exact = m; break; }
                    fallback = m;
                }
                else if (ps.Length > args.Length && ps[args.Length].HasDefaultValue)
                {
                    fallback = m;
                }
            }
            var mi = exact ?? fallback;
            Assert.IsNotNull(mi, $"Method {t.Name}.{method}({args.Length} args) not found");
            var finalPs = mi.GetParameters();
            var finalArgs = new object[finalPs.Length];
            for (int i = 0; i < finalPs.Length; i++)
                finalArgs[i] = i < args.Length ? args[i] : finalPs[i].DefaultValue;
            return mi.Invoke(obj, finalArgs);
        }

        private static object CallStatic(Type t, string method, params object[] args)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            foreach (var m in t.GetMethods(flags))
            {
                if (m.Name == method && m.GetParameters().Length == args.Length)
                    return m.Invoke(null, args);
            }
            Assert.Fail($"Static method {t.Name}.{method} not found");
            return null;
        }

        [SetUp]
        public void SetUp()
        {
            var dt = GameType("SaaSGame.UI.DisplayText");
            _savedLocale = dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string ?? "tr";
            _jobTempWarnings.Clear();
            // Isolate every save so the run never reads, overwrites or deletes the player's own slots.
            _savedSaveRoot = ChapterSave.SaveRoot;
            _testSaveRoot = System.IO.Path.Combine(Application.temporaryCachePath, "e2e_saves_" + Guid.NewGuid().ToString("N"));
            ChapterSave.SaveRoot = _testSaveRoot;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Time.timeScale = 1f;
            var dt = GameType("SaaSGame.UI.DisplayText");
            var cur = dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            if (!string.IsNullOrEmpty(_savedLocale) && cur != _savedLocale)
                CallStatic(dt, "Change", _savedLocale);
            ChapterSave.SaveRoot = _savedSaveRoot;
            if (!string.IsNullOrEmpty(_testSaveRoot) && System.IO.Directory.Exists(_testSaveRoot))
                System.IO.Directory.Delete(_testSaveRoot, true);
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!string.IsNullOrEmpty(condition) && condition.IndexOf("JobTempAlloc", StringComparison.OrdinalIgnoreCase) >= 0)
                _jobTempWarnings.Add(condition);
        }

        private static Button FindButton(object menu, string name)
        {
            var paper = GetMember(menu, "Paper") as RectTransform;
            if (paper == null) return null;
            foreach (var b in paper.GetComponentsInChildren<Button>(true))
            {
                if (b != null && b.gameObject.name == name) return b;
            }
            return null;
        }

        private static void ClickButton(object menu, string name)
        {
            var b = FindButton(menu, name);
            string stage = GetMember(menu, "Stage") as string;
            Assert.IsNotNull(b, $"Expected button '{name}' in stage '{stage}'");
            Assert.IsTrue(b.interactable, $"Expected button '{name}' to be interactable");
            b.onClick.Invoke();
        }

        private static T FindChildComponent<T>(object menu, string name) where T : Component
        {
            var paper = GetMember(menu, "Paper") as RectTransform;
            if (paper == null) return null;
            foreach (var c in paper.GetComponentsInChildren<T>(true))
            {
                if (c != null && c.gameObject.name == name) return c;
            }
            return null;
        }

        private static void AssertDropdownValid(TMP_Dropdown dd, string label)
        {
            Assert.IsNotNull(dd, $"Dropdown '{label}' should exist");
            Assert.IsNotNull(dd.template, $"Dropdown '{label}' missing template");
            Assert.IsNotNull(dd.captionText, $"Dropdown '{label}' missing captionText");
            Assert.IsNotNull(dd.itemText, $"Dropdown '{label}' missing itemText");
        }

        [UnityTest]
        public IEnumerator GarageLaunch_PlaysFromCountdownToResult_AndTheFounderCheers()
        {
            CallStatic(GameType("SaaSGame.UI.DisplayText"), "Change", "tr");
            yield return SceneManager.LoadSceneAsync("Menu", LoadSceneMode.Single);
            object menu = null;
            for (var wait = 0f; wait < 5f; wait += Time.unscaledDeltaTime)
            {
                menu = UnityEngine.Object.FindAnyObjectByType(GameType("SaaSGame.UI.Menu080"));
                if (menu != null && (GetMember(menu, "Paper") as RectTransform) != null && (GetMember(menu, "StageCam") as Camera) != null) break;
                yield return null;
            }
            Call(menu, "BeginOffice", new Dictionary<string, object> { ["company"] = "E2ECloud", ["name"] = "Ada", ["skill"] = 0, ["color"] = 1 }, false);
            var sim = GetMember(menu, "Sim") as Shift;
            sim.Offer(0);
            OfficeClock.Start(sim.State, "client");
            OfficeClock.Advance(sim.State, 300, true);
            Call(GetMember(menu, "ProductSetup"), "Open", menu);
            yield return null;
            var field = FindChildComponent<TMP_InputField>(menu, "ProductNameField");
            Assert.IsNotNull(field, "The setup screen should ask for a name");
            field.ActivateInputField();
            yield return null;
            field.text = "Makasla";
            ClickButton(menu, "LogoIcon4");
            yield return null;
            Assert.AreEqual("Makasla", FindChildComponent<TMP_InputField>(menu, "ProductNameField").text, "Picking a logo should keep the typed name");
            ClickButton(menu, "SetupSave");
            yield return null;
            Assert.AreEqual("Makasla", ProductIdentity.Name(sim.State, false));
            Assert.IsNull(FindButton(menu, "SetupSave"), "The setup screen should close");
            OfficeClock.Advance(sim.State, 360, true);
            Assert.AreEqual(5, sim.Phase);

            var garage = GetMember(menu, "Garage");
            string Step() => GetMember(garage, "Now").ToString();
            for (var wait = 0f; wait < 6f && Step() != "Ready"; wait += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual("Ready", Step(), "The finished product should ask for its launch");
            ClickButton(menu, "GaragePublish");
            Transform hand = null, head = null;
            foreach (var skin in (GetMember(menu, "FounderMesh") as GameObject).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones)
                {
                    if (bone.name.StartsWith("HandR", StringComparison.Ordinal)) hand = bone;
                    if (bone.name.StartsWith("Head", StringComparison.Ordinal)) head = bone;
                }
            var lowest = float.MaxValue;
            var highest = float.MinValue;
            for (var wait = 0f; wait < 20f && Step() != "Decide"; wait += Time.unscaledDeltaTime)
            {
                yield return null; // the pose drawn last frame: the next animation step has not run yet
                var lift = hand.position.y - head.position.y;
                if (Step() == "Wave") highest = Mathf.Max(highest, lift);
                else lowest = Mathf.Min(lowest, lift);
            }
            Assert.AreEqual("Decide", Step());
            Assert.Greater(highest, 0f, $"The founder should throw the arms up when the product goes live");
            ClickButton(menu, "GarageRent");
            for (var wait = 0f; wait < 10f && Step() != "Result"; wait += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual("Result", Step());
            ClickButton(menu, "GarageDone");
            yield return null;
            Assert.AreEqual("None", Step());
            Assert.AreEqual(3, sim.Phase);
            Assert.AreEqual(2, sim.Load);
        }

        [UnityTest]
        public IEnumerator LaunchDay_GathersTheTeam_AsksThreeTimes_AndPutsEveryoneBack()
        {
            CallStatic(GameType("SaaSGame.UI.DisplayText"), "Change", "tr");
            yield return SceneManager.LoadSceneAsync("Menu", LoadSceneMode.Single);
            object menu = null;
            for (var wait = 0f; wait < 5f; wait += Time.unscaledDeltaTime)
            {
                menu = UnityEngine.Object.FindAnyObjectByType(GameType("SaaSGame.UI.Menu080"));
                if (menu != null && (GetMember(menu, "Paper") as RectTransform) != null && (GetMember(menu, "StageCam") as Camera) != null) break;
                yield return null;
            }
            OpenRunningCompany(menu, new Dictionary<string, object> { ["company"] = "E2ECloud", ["name"] = "Ada", ["skill"] = 0, ["color"] = 1 });
            var sim = GetMember(menu, "Sim") as Shift;
            sim.Cash = 5000;
            sim.Office["speed"] = 4;
            var crew = GetMember(menu, "Crew");
            var records = GetMember(crew, "Records") as List<Dictionary<string, object>>;
            for (var wait = 0f; wait < 40f; wait += Time.unscaledDeltaTime)
            {
                records = GetMember(crew, "Records") as List<Dictionary<string, object>>;
                if (records.Exists(r => r.GetString("mode", "") == "work")) break;
                yield return null;
            }
            var who = records.FindIndex(r => r.GetString("mode", "") == "work");
            Assert.GreaterOrEqual(who, 0, "Someone should be at work before the launch");
            var minute = sim.Office.GetDouble("minute", 0.0);
            var body = (GetMember(crew, "People") as List<GameObject>)[who].transform;
            var desk = body.localPosition;
            Assert.IsTrue(ProductPortfolio.Activate(sim.State, "logpulse").GetBool("ok", false));

            var launch = GetMember(menu, "Launch");
            string Step() => GetMember(launch, "Now").ToString();
            yield return null;
            yield return null;
            Assert.AreEqual("Ready", Step());
            for (var wait = 0f; wait < 6f; wait += Time.unscaledDeltaTime) yield return null;
            Assert.IsTrue(body.gameObject.activeInHierarchy, "Employees should stay for the launch");
            Assert.Greater(Vector3.Distance(body.localPosition, desk), 0.3f, "Employees should walk to the founder");
            ClickButton(menu, "LaunchPublish");
            foreach (var button in new[] { "Launch_rent", "Launch_announce", "Launch_founder" })
            {
                for (var wait = 0f; wait < 15f && Step() != "Decide"; wait += Time.unscaledDeltaTime) yield return null;
                Assert.AreEqual("Decide", Step());
                ClickButton(menu, button);
                yield return null;
            }
            for (var wait = 0f; wait < 10f && Step() != "Result"; wait += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual("Result", Step());
            ClickButton(menu, "LaunchDone");
            yield return null;
            Assert.AreEqual("None", Step());
            Assert.Less(Vector3.Distance(body.localPosition, desk), 0.6f, "Employees should be back at their desk");
            Assert.Less(sim.Office.GetDouble("minute", 0.0) - minute, 30.0, "The office clock should wait during the launch");
        }

        [UnityTest]
        public IEnumerator FullGameplayLoop_TitleToSettings_RunsEndToEndWithZeroErrorsOrLeaks()
        {
            var dt = GameType("SaaSGame.UI.DisplayText");
            var founderSetupType = GameType("SaaSGame.UI.FounderSetup");
            var menu080Type = GameType("SaaSGame.UI.Menu080");

            CallStatic(dt, "Change", "tr");
            yield return SceneManager.LoadSceneAsync("Menu", LoadSceneMode.Single);

            object menu = null;
            float bootWait = 0f;
            while (bootWait < 5f)
            {
                menu = UnityEngine.Object.FindAnyObjectByType(menu080Type);
                if (menu != null && (GetMember(menu, "Paper") as RectTransform) != null && (GetMember(menu, "StageCam") as Camera) != null)
                    break;
                bootWait += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(menu, "Menu080 should boot in Menu.unity");
            Assert.IsNotNull(GetMember(menu, "Paper") as RectTransform, "Menu080.Paper should initialize in Start()");
            Assert.AreEqual("title", GetMember(menu, "Stage"));
            var stageCam = GetMember(menu, "StageCam") as Camera;
            Assert.IsTrue(stageCam != null && stageCam.enabled, "StageCam should be active on title");

            // ------------------------------------------------------------------
            // 1. Title -> New (FounderSetup: coat tint, specialty dropdown, company name) -> empty_lot
            // ------------------------------------------------------------------
            ClickButton(menu, "New");
            yield return null;
            Assert.AreEqual("create", GetMember(menu, "Stage"));

            var companyInput = FindChildComponent<TMP_InputField>(menu, "CompanyName");
            var founderInput = FindChildComponent<TMP_InputField>(menu, "FounderName");
            var specialtyDd = FindChildComponent<TMP_Dropdown>(menu, "Specialty");
            Assert.IsNotNull(companyInput, "CompanyName TMP_InputField missing");
            Assert.IsNotNull(founderInput, "FounderName TMP_InputField missing");
            AssertDropdownValid(specialtyDd, "FounderSetup.Specialty");

            companyInput.text = "E2ECloud";
            founderInput.text = "Ada";
            specialtyDd.value = 1;
            specialtyDd.RefreshShownValue();

            ClickButton(menu, "Jacket2");
            yield return null;
            var founderMesh = GetMember(menu, "FounderMesh") as GameObject;
            Assert.IsNotNull(founderMesh, "FounderMesh should exist during FounderSetup");
            var founderColors = founderSetupType.GetField("Colors", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as Color[];
            Assert.IsNotNull(founderColors);
            bool tintApplied = false;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in founderMesh.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(mpb);
                var col = mpb.GetColor("baseColorFactor");
                if (Mathf.Abs(col.r - founderColors[2].r) < 0.02f
                    && Mathf.Abs(col.g - founderColors[2].g) < 0.02f
                    && Mathf.Abs(col.b - founderColors[2].b) < 0.02f)
                {
                    tintApplied = true;
                    break;
                }
            }
            Assert.IsTrue(tintApplied, "FounderSetup Jacket2 should apply baseColorFactor tint");

            ClickButton(menu, "Found");
            yield return null;
            Assert.AreEqual("play", GetMember(menu, "Stage"));
            var sim = GetMember(menu, "Sim") as Shift;
            Assert.IsNotNull(sim);
            Assert.AreEqual(5000, sim.Cash, "an empty lot starts with $5000");
            var isoCam = GetMember(menu, "IsoCamera") as Camera;
            Assert.IsTrue(isoCam != null && isoCam.enabled);

            // ------------------------------------------------------------------
            // 2. Build Mode: box_room, set_floors, free_door, free_window, put desk+chair+PC + coffee
            // ------------------------------------------------------------------
            Call(menu, "ToggleBuild");
            yield return null;
            Assert.IsTrue((bool)GetMember(menu, "Building"), "Building mode should activate");
            ClickButton(menu, "BuildCat0");
            yield return null;
            Assert.AreEqual("box_room", GetMember(menu, "Tool"), "Selecting BuildCat0 should activate box_room tool");

            int cashBeforeBuild = sim.Cash;
            var personGo = GetMember(menu, "Person") as GameObject;
            var pPos = personGo != null ? personGo.transform.position : Vector3.zero;
            var fCell = StudioLayout.Cell(new System.Numerics.Vector3(pPos.x + 3.0f, 0f, pPos.z + 3.0f));
            var edges = FreeformWalls.BoxEdges(new CoreInt2(fCell.X, fCell.Y), new CoreInt2(fCell.X + 4, fCell.Y + 3));
            var edgeList = new List<object>(edges.Count);
            foreach (var ek in edges) edgeList.Add(ek);
            SetMember(menu, "FreeWallType", "office_glass");
            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "add_walls",
                ["edges"] = edgeList,
                ["kind"] = "office",
                ["type"] = "office_glass",
            });
            SetMember(menu, "Pinned", true);
            var preWhy = Call(menu, "PlacementReason") as string;
            var preCost = sim.StudioAmount(GetMember(menu, "Candidate") as Dictionary<string, object>);
            Call(menu, "ConfirmLayout");
            var postNote = GetMember(menu, "StudioNote") as string;
            yield return null;
            var data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.Less(sim.Cash, cashBeforeBuild, $"box_room should deduct cash (fCell=({fCell.X},{fCell.Y}) pPos={pPos} preWhy={preWhy} preCost={preCost} postNote={postNote})");
            Assert.GreaterOrEqual(FreeformWalls.DetectRooms(data, typeof(StudioLayout)).Count, 1, "box_room should enclose a room");

            int cashBeforeFloor = sim.Cash;
            var floorCells = new List<object>();
            for (int x = fCell.X; x <= fCell.X + 4; x++)
                for (int y = fCell.Y; y <= fCell.Y + 3; y++)
                    floorCells.Add(new List<object> { x, y });
            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "set_floors",
                ["floor"] = "wood",
                ["cells"] = floorCells,
            });
            SetMember(menu, "Pinned", true);
            Call(menu, "ConfirmLayout");
            yield return null;
            Assert.Less(sim.Cash, cashBeforeFloor, "set_floors should deduct cash");

            int cashBeforeDoorWin = sim.Cash;
            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "set_wall_door",
                ["edge"] = edges[2],
                ["door"] = true,
                ["door_type"] = "glass",
            });
            SetMember(menu, "Pinned", true);
            Call(menu, "ConfirmLayout");

            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "set_wall_window",
                ["edge"] = edges[1],
                ["window"] = true,
            });
            SetMember(menu, "Pinned", true);
            Call(menu, "ConfirmLayout");
            yield return null;
            Assert.Less(sim.Cash, cashBeforeDoorWin, "free_door / free_window should deduct cash");

            var studioSet = GetMember(menu, "StudioSet") as Component;
            var shellGo = GetMember(studioSet, "Shell") as GameObject;
            int shellGlassCount = 0;
            foreach (var r in shellGo.GetComponentsInChildren<Renderer>(true))
            {
                var mat = r != null ? r.sharedMaterial : null;
                if (mat != null && mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && mat.color.a < 0.95f)
                    shellGlassCount++;
            }
            Assert.Greater(shellGlassCount, 0, "Glass walls/windows must use URP transparency");

            int cashBeforeDesk = sim.Cash;
            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "desk",
                ["pos"] = new List<object> { fCell.X + 1, fCell.Y + 1 },
                ["rot"] = 0,
                ["pc_tier"] = 0,
            });
            SetMember(menu, "Pinned", true);
            Call(menu, "ConfirmLayout");

            SetMember(menu, "Candidate", new Dictionary<string, object>
            {
                ["op"] = "put",
                ["kind"] = "coffee",
                ["pos"] = new List<object> { fCell.X + 3, fCell.Y + 1 },
                ["rot"] = 0,
            });
            SetMember(menu, "Pinned", true);
            Call(menu, "ConfirmLayout");
            yield return null;

            Assert.Less(sim.Cash, cashBeforeDesk, "put desk+PC and coffee should deduct cash");
            data = Call(menu, "Data") as Dictionary<string, object>;
            string deskId = "";
            foreach (var kv in data.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> it && it.GetString("kind", "") == "desk")
                {
                    deskId = kv.Key;
                    break;
                }
            }
            Assert.IsFalse(string.IsNullOrEmpty(deskId), "Placed desk should exist in items");
            Assert.Greater(StudioLayout.Computer(data, deskId).Count, 0, "Placed workstation should include a PC");

            Call(menu, "ToggleBuild");
            yield return null;
            Assert.IsFalse((bool)GetMember(menu, "Building"), "Building mode should exit cleanly");

            // ------------------------------------------------------------------
            // 3. Camera controls: orbit yaw/zoom, [V] POV toggle, [H] heatmap toggle
            // ------------------------------------------------------------------
            var orbit = GetMember(menu, "Orbit");
            float yawBefore = (float)GetMember(orbit, "Yaw");
            Call(orbit, "RotateView", isoCam, 0.4f, 0f, true);
            Assert.AreNotEqual(yawBefore, (float)GetMember(orbit, "Yaw"), "Orbit yaw should rotate");

            float zoomBefore = isoCam.orthographicSize;
            Call(orbit, "ZoomStepBy", isoCam, -2f, data);
            float zoomIn = isoCam.orthographicSize;
            Call(orbit, "ZoomStepBy", isoCam, 3f, data);
            Assert.Less(zoomIn, zoomBefore, "Zoom in should decrease orthographicSize");
            Assert.Greater(isoCam.orthographicSize, zoomIn, "Zoom out should increase orthographicSize");

            var povCam = GetMember(menu, "PovCamera") as Camera;
            Call(menu, "ToggleStudioCam");
            yield return null;
            Assert.IsTrue((bool)GetMember(menu, "Walk") && povCam.enabled && !isoCam.enabled, "ToggleStudioCam should enable POV camera");
            Vector3 povStart = povCam.transform.position;
            Call(menu, "MoveView", povStart + new Vector3(1.0f, 0f, 0f));
            Assert.Greater(Vector3.Distance(povStart, povCam.transform.position), 0.1f, "MoveView should move POV camera");
            Call(menu, "ToggleStudioCam");
            yield return null;
            Assert.IsTrue(!(bool)GetMember(menu, "Walk") && isoCam.enabled && !povCam.enabled, "Second ToggleStudioCam should restore Iso camera");

            Call(menu, "ToggleHeatmap");
            Call(studioSet, "SyncHeatmap", data, true);
            yield return null;
            var heatNode = GetMember(studioSet, "HeatmapNode") as GameObject;
            Assert.IsTrue((bool)GetMember(menu, "HeatmapEnabled") && heatNode != null && heatNode.activeSelf, "Heatmap should activate");
            Call(menu, "ToggleHeatmap");
            yield return null;
            Assert.IsFalse((bool)GetMember(menu, "HeatmapEnabled"), "Heatmap should deactivate");

            // ------------------------------------------------------------------
            // 5a. Client Job Lifecycle (Jobs -> AcceptOffer0 -> Founder Walk/Sit/Work -> Delivery)
            // ------------------------------------------------------------------
            Call(menu, "Nav", "company");
            Call(menu, "Section", 0);
            yield return null;
            Assert.AreEqual("company", GetMember(menu, "Stage"));
            int cashBeforeJob = sim.Cash;
            ClickButton(menu, "AcceptOffer0");
            yield return null;

            Assert.AreEqual(1, sim.Phase, "AcceptOffer0 must transition Sim.Phase to 1");
            Assert.AreEqual("client", sim.Office.GetString("job", ""), "AcceptOffer0 must start client job");
            Assert.AreEqual("play", GetMember(menu, "Stage"), "AcceptOffer0 should return to play");

            // ------------------------------------------------------------------
            // 4a. QuickInspector on desk via PickSubject + Founder Walk -> Sit -> Work
            // ------------------------------------------------------------------
            var objectsDict = GetMember(studioSet, "Objects") as Dictionary<string, GameObject>;
            GameObject deskObj = null;
            Assert.IsTrue(objectsDict != null && objectsDict.TryGetValue(deskId, out deskObj) && deskObj != null, $"StudioSet.Objects missing desk '{deskId}'");
            var deskCenter = (Vector3)Call(studioSet, "Center", data.GetDict("items").GetDict(deskId)) + new Vector3(0f, 0.38f, 0f);
            var topDownRay = new Ray(deskCenter + Vector3.up * 3.0f, Vector3.down);
            var crew = GetMember(menu, "Crew");
            var deskHit = Call(studioSet, "PickSubject", topDownRay, crew) as Dictionary<string, object>;
            Assert.IsNotNull(deskHit);
            Assert.AreEqual("item", deskHit.GetString("kind", ""), $"PickSubject should detect placed desk (hit={JsonHelper.Stringify(deskHit)} deskPos={deskObj.transform.position} center={deskCenter})");

            var quick = GetMember(menu, "Quick");
            Call(quick, "OpenStation", menu, deskId);
            Call(menu, "Refresh");
            yield return null;
            AssertDropdownValid(FindChildComponent<TMP_Dropdown>(menu, "QuickEmployeePicker"), "QuickInspector.QuickEmployeePicker");
            Assert.IsNotNull(FindButton(menu, "QuickFounder"), "QuickInspector should show QuickFounder");
            Call(quick, "Close", menu);
            yield return null;

            sim.Office["speed"] = 8;
            bool sawFounderWalk = false;
            bool sawFounderSit = false;
            bool sawFounderWork = false;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline && sim.Phase == 1)
            {
                var fAnim = GetMember(menu, "FounderAnimator") as Animator;
                var route = GetMember(menu, "Route") as System.Collections.IList;
                bool sceneWork = (bool)GetMember(menu, "SceneWork");
                bool working = (bool)GetMember(menu, "Working");
                if (fAnim != null)
                {
                    var st = fAnim.GetCurrentAnimatorStateInfo(0);
                    if (st.IsName("Walk") || (route != null && route.Count > 0)) sawFounderWalk = true;
                    if (st.IsName("Sit") || (sceneWork && !working)) sawFounderSit = true;
                    if (st.IsName("Work") || working) sawFounderWork = true;
                }
                if (working) Call(menu, "TickOffice", 0.35f);
                yield return null;
            }
            var pDbg = GetMember(menu, "Person") as GameObject;
            var rDbg = GetMember(menu, "Route") as System.Collections.IList;
            var toastDbg = GetMember(menu, "Toast") as string;
            var diag = $"phase={sim.Phase} pos={(pDbg != null ? pDbg.transform.position.ToString() : "null")} route={(rDbg != null ? rDbg.Count : -1)} toast={toastDbg} sceneWork={GetMember(menu, "SceneWork")} working={GetMember(menu, "Working")} walk={sawFounderWalk} sit={sawFounderSit} work={sawFounderWork}";
            Assert.IsTrue(sawFounderWalk, $"Founder should enter Walk state when heading to desk ({diag})");
            Assert.IsTrue(sawFounderSit, $"Founder should enter Sit state upon reaching desk ({diag})");
            Assert.IsTrue(sawFounderWork, $"Founder should enter Work state at desk ({diag})");
            Assert.AreEqual(2, sim.Phase, $"Client job should complete and advance Sim.Phase to 2 ({diag})");
            Assert.Greater(sim.Cash, cashBeforeJob, "Cash should increase after client job delivery");

            // ------------------------------------------------------------------
            // 6. Shop, Spare Parts Inventory, Hiring Staff, CrewRoster & CrewPriority
            // ------------------------------------------------------------------
            var mgmt = GetMember(menu, "ManagementMenu");
            Call(menu, "Nav", "company");
            Call(menu, "Section", 2); // Shop
            yield return null;
            Assert.IsNotNull(FindChildComponent<RawImage>(menu, "StationPreview"), "Shop should render 3D StationBundle preview");

            ClickButton(menu, "ShopInventory");
            yield return null;
            ClickButton(menu, "OpenStock");
            yield return null;
            ClickButton(menu, "StockKind_monitor");
            yield return null;
            int cashBeforePart = sim.Cash;
            ClickButton(menu, "BuyToInventory");
            yield return null;
            Assert.Less(sim.Cash, cashBeforePart, "Buying spare part should deduct cash");
            data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.Greater(data.GetDict("depot").Count, 0, "Depot should contain purchased spare part");

            ClickButton(menu, "OpenStock");
            yield return null;
            ClickButton(menu, "StockKind_monitor");
            yield return null;
            ClickButton(menu, "BuyToInventory");
            yield return null;
            Assert.IsNotNull(FindChildComponent<RawImage>(menu, "PartPreview"), "InventoryView should show 3D PartPreview");

            int cashBeforeSell = sim.Cash;
            int depotBeforeSell = (Call(menu, "Data") as Dictionary<string, object>).GetDict("depot").Count;
            ClickButton(menu, "ReviewSale");
            yield return null;
            ClickButton(menu, "ConfirmSale");
            yield return null;
            data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.Greater(sim.Cash, cashBeforeSell, "Selling stored part should increase cash");
            Assert.AreEqual(depotBeforeSell - 1, data.GetDict("depot").Count, "Sold part should be removed from depot");

            string remainingDepotId = "";
            foreach (var dk in data.GetDict("depot").Keys) { remainingDepotId = dk; break; }
            Assert.IsFalse(string.IsNullOrEmpty(remainingDepotId));
            string partKind = data.GetDict("depot").GetDict(remainingDepotId).GetString("kind", "monitor");
            Call(mgmt, "OpenUpgrade", menu, deskId, "");
            yield return null;
            Call(mgmt, "TargetTransaction", menu, new Dictionary<string, object> { ["op"] = "install", ["id"] = remainingDepotId, ["desk"] = deskId });
            yield return null;
            data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.Greater(StudioLayout.Component(data, deskId, partKind).Count, 0, "Fitted spare part should be installed on desk");

            // Hire employee & verify CrewRoster + CrewPriority0 dropdown
            SetMember(mgmt, "InventoryActive", false);
            SetMember(mgmt, "TargetDesk", "");
            SetMember(mgmt, "Category", 1);
            Call(menu, "Section", 3);
            yield return null;
            int cashBeforeHire = sim.Cash;
            ClickButton(menu, "HireCandidate0");
            yield return null;
            Assert.Less(sim.Cash, cashBeforeHire, "Hiring employee should deduct hiring fee");
            int hiredCount = 0;
            int hiredIdx = -1;
            string hiredId = "";
            var emps = sim.Employees();
            for (int ei = 0; ei < emps.Count; ei++)
            {
                if (emps[ei] != null && emps[ei].Count > 0)
                {
                    hiredCount++;
                    if (hiredIdx < 0)
                    {
                        hiredIdx = ei;
                        hiredId = emps[ei].GetString("id", "");
                    }
                }
            }
            Assert.AreEqual(1, hiredCount, "Exactly 1 hired employee should exist in Sim.Employees()");

            ClickButton(menu, "StaffGroup2");
            yield return null;
            Assert.IsNotNull(FindChildComponent<ScrollRect>(menu, "CrewRoster"), "CrewRoster scroll view should exist");
            var crewPriority = FindChildComponent<TMP_Dropdown>(menu, $"CrewPriority{hiredIdx}");
            AssertDropdownValid(crewPriority, $"OfficeManagement.CrewPriority{hiredIdx}");
            crewPriority.value = 2; // project_first
            crewPriority.RefreshShownValue();
            Assert.AreEqual("project_first", Call(crew, "DutyFor", hiredIdx), "CrewPriority should update worker duty");

            // ------------------------------------------------------------------
            // 4b. Assign hired employee to desk via QuickInspector & verify OfficeCrew Walk -> Sit -> Work
            // ------------------------------------------------------------------
            Call(menu, "StopDesk");
            Call(menu, "Nav", "play");
            yield return null;
            Call(quick, "OpenStation", menu, deskId);
            Call(menu, "Refresh");
            yield return null;
            var empPicker = FindChildComponent<TMP_Dropdown>(menu, "QuickEmployeePicker");
            AssertDropdownValid(empPicker, "QuickInspector.QuickEmployeePicker");
            empPicker.value = 1;
            empPicker.RefreshShownValue();
            ClickButton(menu, "QuickAssign");
            yield return null;
            data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.AreEqual(hiredId, data.GetDict("items").GetDict(deskId).GetString("worker", ""), $"Employee should be assigned to desk (feedback={GetMember(quick, "Feedback")})");
            Call(quick, "Close", menu);

            sim.Office["minute"] = 560.0;
            sim.Office["speed"] = 4;
            Call(menu, "Order", "custom");
            yield return null;

            bool sawCrewWalk = false;
            bool sawCrewSit = false;
            bool sawCrewWork = false;
            bool verifiedWorkerPick = false;
            float crewDeadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < crewDeadline && !(sawCrewWalk && sawCrewSit && sawCrewWork))
            {
                var records = GetMember(crew, "Records") as List<Dictionary<string, object>>;
                var animators = GetMember(crew, "Animators") as List<Animator>;
                var people = GetMember(crew, "People") as List<GameObject>;
                if (records != null && hiredIdx < records.Count && animators != null && hiredIdx < animators.Count && animators[hiredIdx] != null)
                {
                    if (!verifiedWorkerPick && people != null && hiredIdx < people.Count && people[hiredIdx] != null && people[hiredIdx].activeInHierarchy)
                    {
                        var wPos = people[hiredIdx].transform.position + new Vector3(0f, 0.9f, 0f);
                        var wRay = new Ray(wPos + Vector3.up * 2.5f, Vector3.down);
                        var wHit = Call(studioSet, "PickSubject", wRay, crew) as Dictionary<string, object>;
                        if (wHit != null && wHit.GetString("kind", "") == "worker")
                        {
                            verifiedWorkerPick = true;
                            Call(quick, "OpenWorker", menu, wHit.GetString("id", ""));
                            Call(menu, "Refresh");
                            AssertDropdownValid(FindChildComponent<TMP_Dropdown>(menu, "QuickPriority"), "QuickInspector.QuickPriority");
                            AssertDropdownValid(FindChildComponent<TMP_Dropdown>(menu, "QuickDeskPicker"), "QuickInspector.QuickDeskPicker");
                            Call(quick, "Close", menu);
                        }
                    }

                    var mode = records[hiredIdx].GetString("mode", "");
                    var st = animators[hiredIdx].GetCurrentAnimatorStateInfo(0);
                    if (mode == "walking" || st.IsName("Walk")) sawCrewWalk = true;
                    if (st.IsName("Sit")) sawCrewSit = true;
                    if (st.IsName("Work")) sawCrewWork = true;
                }
                yield return null;
            }
            Assert.IsTrue(verifiedWorkerPick, "PickSubject should detect active OfficeCrew worker");
            Assert.IsTrue(sawCrewWalk, "OfficeCrew employee should transition through Walk");
            Assert.IsTrue(sawCrewSit, "OfficeCrew employee should transition through Sit");
            Assert.IsTrue(sawCrewWork, "OfficeCrew employee should transition into Work");

            // ------------------------------------------------------------------
            // 7. Quicksave / Quickload roundtrip (F5/F9 path + SaveSlots UI), day advance (night_report) & Settings TR <-> EN
            // ------------------------------------------------------------------
            int savedCash = sim.Cash;
            int savedDay = sim.Office.GetInt("day", 1);
            int savedItemCount = data.GetDict("items").Count;
            Assert.IsTrue(ChapterSave.SaveFrom(sim.State, ChapterSave.DefaultPath), "Quicksave (ChapterSave.SaveFrom) should succeed");

            for (int slot = 1; slot <= 3; slot++)
            {
                Assert.IsTrue(SaveSlots.SaveSlot(sim.State, slot), $"Manual slot {slot} should save");
                Assert.AreEqual("healthy", SaveSlots.Inspect(slot).GetString("status", ""), $"Manual slot {slot} should read back");
            }
            Assert.AreEqual("healthy", SaveSlots.Inspect(0).GetString("status", ""), "Quicksave should be listed in the save menu");

            // Mutate state in memory then Quickload via ResumeSlot (F9 path)
            sim.Cash = savedCash - 100;
            Call(menu, "ResumeSlot");
            yield return null;
            Assert.AreEqual("play", GetMember(menu, "Stage"), "Quickload (ResumeSlot) should return to play");
            sim = GetMember(menu, "Sim") as Shift;
            data = Call(menu, "Data") as Dictionary<string, object>;
            Assert.AreEqual(savedCash, sim.Cash, "Quickload should restore exact cash");
            Assert.AreEqual(savedDay, sim.Office.GetInt("day", 1), "Quickload should restore exact day");
            Assert.AreEqual(savedItemCount, data.GetDict("items").Count, "Quickload should restore studio items");

            // Verify SaveSlots UI renders cleanly
            SetMember(menu, "StageBack", "pause");
            Call(menu, "Nav", "slots");
            yield return null;
            Assert.IsNotNull(FindButton(menu, "SlotsBack"), "SaveSlotsPanel should render SlotsBack");
            ClickButton(menu, "SlotsBack");
            yield return null;
            Call(menu, "Nav", "play");
            yield return null;

            Call(menu, "StopDesk");
            sim.Office["minute"] = OfficeClock.CloseFor(sim.State);
            Call(menu, "OfficeAction", "off");
            yield return null;
            for (int i = 0; i < 60 && sim.Phase == 7; i++)
                Call(menu, "TickOffice", 1.0f);
            if (sim.Office.ContainsKey("night_report"))
                Call(menu, "OfficeAction", "morning");
            else if (sim.Phase <= 7)
                Call(menu, "OfficeAction", "next");
            yield return null;
            Assert.GreaterOrEqual(sim.Office.GetInt("day", 1), savedDay + 1, "Day should advance after day close / night_report");

            SetMember(menu, "StageBack", "pause");
            Call(menu, "Nav", "settings");
            yield return null;
            ClickButton(menu, "Locale");
            yield return null;
            Assert.AreEqual("en", dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static)?.GetValue(null), "Settings Locale button should toggle TR -> EN");
            ClickButton(menu, "Locale");
            yield return null;
            Assert.AreEqual("tr", dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static)?.GetValue(null), "Settings Locale button should toggle EN -> TR");

            Assert.AreEqual(0, _jobTempWarnings.Count,
                $"Zero JobTempAlloc warnings expected in PlayMode, got: {string.Join(" | ", _jobTempWarnings)}");
        }

        /// <summary>Clicks a point of the screen the way the mouse does: whatever is on top there gets the click.</summary>
        /// <summary>A company already running: live product, two subscribers, one employee at a desk and a stocked cabinet.</summary>
        private static void OpenRunningCompany(object menu, Dictionary<string, object> profile)
        {
            Call(menu, "BeginOffice", profile, false);
            var s = GetMember(menu, "Sim") as Shift;
            s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
            s.Product = true;
            s.Phase = 8;
            s.Day = 2;
            s.Time = 8;
            s.Cash = 4000;
            s.Trust = 82;
            s.Capacity = 2;
            s.Load = 2;
            s.Sales = 410;
            s.Selected = 0;
            s.Invoice = 480;
            s.Backup = 1;
            s.Queue = 8;
            s.Subscribers = new Dictionary<string, object>();
            OfficeClock.Ensure(s.State);
            s.Office["day"] = 2;
            s.Office["minute"] = 540.0;
            s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
            s.EnsureLayoutScope();
            SaasSubscribers.OpenDay(s.State);
            ProductPortfolio.InheritBooking(s.State);
            var desk = $"i{s.Studio.GetInt("next", 1)}";
            if (!s.Recruit("support", 0)
                || !s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 6, 5 }, ["pc_tier"] = 0, ["rot"] = 0 })
                || !s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = "support" })
                || !s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 6, 2 }, ["rot"] = 1 }))
                Assert.Fail("The running company could not be set up");
            ModularRacks.StockOldCabinets(s.State);
            Call(menu, "SyncStudio");
            Call(menu, "Refresh");
        }

        private static string ClickAt(Vector2 point)
        {
            var system = EventSystem.current;
            Assert.IsNotNull(system, "EventSystem missing");
            var pointer = new PointerEventData(system) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            system.RaycastAll(pointer, hits);
            if (hits.Count == 0) return "";
            var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            if (target == null) return "";
            var name = target.name;
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
            return name;
        }

        private static Vector2 MiddleOf(Component c)
        {
            var corners = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        [UnityTest]
        public IEnumerator ToolbarAndSidePanel_AnswerRealMouseClicks()
        {
            var menuType = GameType("SaaSGame.UI.Menu080");
            yield return SceneManager.LoadSceneAsync("Menu", LoadSceneMode.Single);
            object menu = null;
            for (var i = 0; i < 300; i++)
            {
                menu = UnityEngine.Object.FindAnyObjectByType(menuType);
                if (menu != null && (GetMember(menu, "Paper") as RectTransform) != null && (GetMember(menu, "StageCam") as Camera) != null) break;
                yield return null;
            }
            Assert.IsNotNull(menu);
            OpenRunningCompany(menu, new Dictionary<string, object> { ["company"] = "QA", ["name"] = "Ada", ["skill"] = 0, ["color"] = 1 });
            yield return null;
            yield return null;
            var cam = GetMember(menu, "IsoCamera") as Camera;
            var plain = cam.projectionMatrix;

            foreach (var id in new[] { "Tab0", "TabInfra", "TabMarket", "Tab3", "Tab1" })
            {
                // The toolbar stays usable while a panel is open.
                Assert.AreEqual(id, ClickAt(MiddleOf(FindButton(menu, id))), "toolbar button must be on top");
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual("company", GetMember(menu, "Stage"), id);
                var window = FindChildComponent<Image>(menu, "ManagementWindow");
                Assert.IsNotNull(window, id + " should open the side panel");
                var corners = new Vector3[4];
                window.rectTransform.GetWorldCorners(corners);
                Assert.LessOrEqual(corners[2].x, Screen.width + 1f, id + ": panel must come to rest inside the screen");
                Assert.Greater(corners[0].x, Screen.width * 0.25f, id + ": the office must stay visible next to the panel");
            }
            Assert.AreNotEqual(plain, cam.projectionMatrix, "the office view moves aside for the panel");

            Assert.AreEqual("Close", ClickAt(MiddleOf(FindButton(menu, "Close"))));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual("play", GetMember(menu, "Stage"));
            Assert.AreEqual(plain.m02, cam.projectionMatrix.m02, 0.001f, "the office view returns to the middle");
            Assert.AreEqual(plain.m03, cam.projectionMatrix.m03, 0.001f, "the office view returns to the middle");

            ClickAt(MiddleOf(FindButton(menu, "Tab0")));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual("ManagementScrim", ClickAt(new Vector2(Screen.width * 0.1f, Screen.height * 0.5f)));
            yield return null;
            Assert.AreEqual("play", GetMember(menu, "Stage"), "clicking the office closes the panel");

            Assert.AreEqual("BuildHUD", ClickAt(MiddleOf(FindButton(menu, "BuildHUD"))));
            yield return null;
            Assert.IsTrue((bool)GetMember(menu, "Building"));
        }

        [UnityTest]
        public IEnumerator PointingAtAWall_TakesThatWall()
        {
            var menuType = GameType("SaaSGame.UI.Menu080");
            yield return SceneManager.LoadSceneAsync("Menu", LoadSceneMode.Single);
            object menu = null;
            for (var i = 0; i < 300; i++)
            {
                menu = UnityEngine.Object.FindAnyObjectByType(menuType);
                if (menu != null && (GetMember(menu, "Paper") as RectTransform) != null && (GetMember(menu, "StageCam") as Camera) != null) break;
                yield return null;
            }
            Assert.IsNotNull(menu);
            Call(menu, "BeginOffice", new Dictionary<string, object> { ["company"] = "QA", ["name"] = "Ada", ["skill"] = 0, ["color"] = 1 }, true);
            yield return null;

            // A closed 8 x 6 room from cell (8, 2); its back walls stand, the two near ones are lowered.
            var edges = new List<object>();
            for (var x = 8; x < 16; x++) { edges.Add($"h:{x},2"); edges.Add($"h:{x},8"); }
            for (var y = 2; y < 8; y++) { edges.Add($"v:8,{y}"); edges.Add($"v:16,{y}"); }
            Assert.IsTrue((bool)Call(GetMember(menu, "Sim"), "StudioAction", new Dictionary<string, object> { ["op"] = "add_walls", ["edges"] = edges, ["kind"] = "office", ["type"] = "office_std" }));
            Assert.IsTrue((bool)Call(GetMember(menu, "Sim"), "StudioAction", new Dictionary<string, object> { ["op"] = "set_wall_door", ["edge"] = "v:8,3", ["door"] = true, ["door_type"] = "wood" }));
            Call(menu, "SyncStudio");
            Call(menu, "ToggleBuild");
            yield return new WaitForSecondsRealtime(0.5f);

            var cam = GetMember(menu, "IsoCamera") as Camera;
            Vector3 At(float cx, float y, float cz) => new Vector3(-3.3f + cx * 0.6f, y, 3.0f + cz * 0.6f);
            Dictionary<string, object> Aim(string tool, Vector3 point)
            {
                Call(menu, "ChooseTool", tool);
                Call(menu, "PointDesign", (Vector2)cam.WorldToScreenPoint(point));
                return GetMember(menu, "Candidate") as Dictionary<string, object>;
            }

            Assert.AreEqual("h:11,2", Aim("free_window", At(11.5f, 1.5f, 2f))["edge"], "window on the back wall");
            Assert.AreEqual("v:8,5", Aim("free_door", At(8f, 1.5f, 5.5f))["edge"], "door on the side wall");

            var back = Aim("ac", At(11.5f, 2f, 2f));
            CollectionAssert.AreEqual(new List<object> { 11, 2 }, (List<object>)back["pos"]);
            Assert.AreEqual(0, back["rot"]);
            var side = Aim("ac", At(8f, 2f, 5.5f));
            CollectionAssert.AreEqual(new List<object> { 8, 5 }, (List<object>)side["pos"]);
            Assert.AreEqual(1, side["rot"]);
            Assert.AreEqual("", Call(GetMember(menu, "Sim"), "StudioReason", side));
        }
    }
}
