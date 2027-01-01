using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using static SaaSGame.Core.DictExtensions;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace SaaSGame.Tests.EditMode
{
    public class UnityParityEditModeTests
    {
        private string _savedLocale;

        private static Type GameType(string fullName)
        {
            var t = Type.GetType($"{fullName}, Assembly-CSharp");
            Assert.IsNotNull(t, $"Could not find type '{fullName}' in Assembly-CSharp");
            return t;
        }

        private static object CallStatic(Type t, string method, params object[] args)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            MethodInfo mi = null;
            foreach (var m in t.GetMethods(flags))
            {
                if (m.Name != method) continue;
                var ps = m.GetParameters();
                if (ps.Length == args.Length) { mi = m; break; }
            }
            Assert.IsNotNull(mi, $"Static method {t.Name}.{method}({args.Length} args) not found");
            return mi.Invoke(null, args);
        }

        private static object CallInstance(object obj, string method, params object[] args)
        {
            var t = obj.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            MethodInfo mi = null;
            foreach (var m in t.GetMethods(flags))
            {
                if (m.Name != method) continue;
                var ps = m.GetParameters();
                if (ps.Length == args.Length) { mi = m; break; }
            }
            Assert.IsNotNull(mi, $"Instance method {t.Name}.{method}({args.Length} args) not found");
            return mi.Invoke(obj, args);
        }

        [SetUp]
        public void SetUp()
        {
            var dt = GameType("SaaSGame.UI.DisplayText");
            var localeProp = dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static);
            _savedLocale = localeProp?.GetValue(null) as string ?? "tr";
        }

        [TearDown]
        public void TearDown()
        {
            var dt = GameType("SaaSGame.UI.DisplayText");
            var cur = dt.GetField("Locale", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            if (!string.IsNullOrEmpty(_savedLocale) && cur != _savedLocale)
                CallStatic(dt, "Change", _savedLocale);
        }

        [Test]
        public void CoreHooks_EnsureInitialized_BindsEditModeHooks()
        {
            CoreHooks.EnsureInitialized();
            Assert.IsTrue(CoreHooks.Initialized, "CoreHooks.Initialized should be true");
            Assert.IsNotNull(StudioLayout.HiringValidId, "StudioLayout.HiringValidId should be bound");
            Assert.IsNotNull(LiveHardware.ClockCloseFor, "LiveHardware.ClockCloseFor should be bound");
            Assert.IsNotNull(ChapterSave.OfficeCrewValid, "ChapterSave.OfficeCrewValid should be bound");
            Assert.IsNotNull(ChapterSave.FounderSetupValid, "ChapterSave.FounderSetupValid should be bound");
            Assert.IsNotNull(Shift.OfficeCrewVacantRecord, "Shift.OfficeCrewVacantRecord should be bound");
            Assert.IsNotNull(LiveHardware.CrewProjectedTask, "LiveHardware.CrewProjectedTask should be bound");
        }

        [Test]
        public void Menu080_OnInput_OverridesMain_And_InputHandled_PreventsDoubleDispatch()
        {
            var mainType = GameType("SaaSGame.UI.Main");
            string[] chain =
            {
                "SaaSGame.UI.Menu071", "SaaSGame.UI.Menu080",
            };

            foreach (var name in chain)
            {
                var type = GameType(name);
                var onInput = type.GetMethod("OnInput", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Assert.IsNotNull(onInput, $"{name}.OnInput should exist");
                Assert.AreEqual(mainType, onInput.GetBaseDefinition().DeclaringType,
                    $"{name}.OnInput must override Main.OnInput without hiding (new/virtual)");
                Assert.AreEqual(0, (int)(onInput.Attributes & MethodAttributes.VtableLayoutMask),
                    $"{name}.OnInput must not have NewSlot flag");
            }

            var menu080Type = GameType("SaaSGame.UI.Menu080");
            var m80OnInput = menu080Type.GetMethod("OnInput", BindingFlags.Instance | BindingFlags.Public);
            Assert.AreEqual(menu080Type, m80OnInput.DeclaringType, "Menu080 must declare override OnInput");

            var inputHandledField = mainType.GetField("InputHandled", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(inputHandledField, "Main.InputHandled field must exist");
            Assert.AreEqual(typeof(bool), inputHandledField.FieldType);

            var menu071Type = GameType("SaaSGame.UI.Menu071");
            var unhand = menu071Type.GetMethod("OnUnhandledKeyInput", BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(unhand);
            Assert.AreEqual(mainType, unhand.GetBaseDefinition().DeclaringType);

            // Verify virtual dispatch from Main reference to Menu080 instance
            var go = new GameObject("Menu080DispatchCheck");
            try
            {
                var menuComp = go.AddComponent(menu080Type);
                var del = (Action)Delegate.CreateDelegate(typeof(Action), menuComp, mainType.GetMethod("OnInput"));
                Assert.AreEqual(menu080Type, del.Method.DeclaringType, "Calling Main.OnInput virtually on Menu080 must target Menu080.OnInput");
                inputHandledField.SetValue(menuComp, true);
                Assert.IsTrue((bool)inputHandledField.GetValue(menuComp));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static object Field(object of, string name) => of.GetType().GetField(name).GetValue(of);

        [Test]
        public void CrewLook_SamePersonSameLook_TeamLooksDifferent()
        {
            var type = GameType("SaaSGame.Office.CrewLook");
            var seen = new HashSet<string>();
            var hair = new HashSet<string>();
            string Look(Dictionary<string, object> who)
            {
                var look = CallStatic(type, "For", who["id"], who["name"], who["role"], Convert.ToInt32(who["years"]));
                hair.Add(Field(look, "Hair").ToString());
                return string.Join("|", new[] { "Hair", "Beard", "Top", "Skin", "HairColor", "Extra" }.Select(n => Field(look, n).ToString()));
            }
            foreach (var role in new[] { "systems", "dev", "support", "network", "sales" })
                for (var n = 0; n < 4; n++)
                {
                    var who = SaaSGame.Core.Sim.Hiring.Candidate(role, n, n % 3);
                    var look = Look(who);
                    Assert.AreEqual(look, Look(who));
                    seen.Add(look);
                }
            Assert.GreaterOrEqual(hair.Count, 6);
            Assert.GreaterOrEqual(seen.Count, 18, "Twenty people should almost never look alike");
        }

        [Test]
        public void CrewActor_GesturesMoveTheHands_AndMoodFollowsNeeds()
        {
            var type = GameType("SaaSGame.Office.CrewActor");
            var body = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("kurucu_03/kurucu_03"));
            try
            {
                var actor = body.AddComponent(type);
                var look = CallStatic(GameType("SaaSGame.Office.CrewLook"), "For", "dev", "Ece Kaya", "dev", 0);
                type.GetMethod("Dress").Invoke(actor, new[] { look, (object)1 });
                var hand = (Transform)type.GetMethod("Bone").Invoke(actor, new object[] { "HandR" });
                var before = hand.localPosition;
                var act = Enum.Parse(GameType("SaaSGame.Office.CrewAct"), "Stretch");
                type.GetMethod("Begin").Invoke(actor, new[] { act, (object)3f });
                var moment = Activator.CreateInstance(GameType("SaaSGame.Office.CrewMoment"));
                moment.GetType().GetField("Standing").SetValue(moment, true);
                type.GetMethod("Pose").Invoke(actor, new[] { moment, (object)1f });
                Assert.Greater(hand.localPosition.y, before.y + 0.4f, "Stretching lifts the hands over the head");
                Assert.AreEqual(Mathf.Sign(before.x), Mathf.Sign(hand.localPosition.x), "The hand stays on its own side");
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }

            string Mood(Dictionary<string, object> n, string complaint) => CallStatic(type, "MoodOf", n, complaint).ToString();
            var needs = SaaSGame.Core.Sim.CrewNeeds.Seed();
            Assert.AreEqual("Happy", Mood(needs, ""));
            Assert.AreEqual("Hot", Mood(needs, "heat"));
            needs["energy"] = 10.0;
            Assert.AreEqual("Tired", Mood(needs, "heat"));
            needs["stress"] = 90.0;
            Assert.AreEqual("Stressed", Mood(needs, ""));
        }

        [Test]
        public void OfficeCamera_MovesTheWayTheKeysSay()
        {
            var type = GameType("SaaSGame.Office.OfficeCamera");
            var go = new GameObject("CameraDirectionCheck", typeof(Camera));
            try
            {
                var cam = go.GetComponent<Camera>();
                var orbit = Activator.CreateInstance(type);
                foreach (var yaw in new[] { 45f, 135f, 225f, 315f, 10f })
                {
                    CallInstance(orbit, "ConfigureIso", cam, Vector3.zero, 8f, yaw, 36f, 30f);
                    var from = cam.transform.position;
                    CallInstance(orbit, "PanView", cam, 1f, 0f, null, true);
                    Assert.Greater(Vector3.Dot(cam.transform.position - from, cam.transform.right), 0.9f, $"D moves right at {yaw}");
                    from = cam.transform.position;
                    CallInstance(orbit, "PanView", cam, 0f, 1f, null, true);
                    Assert.Greater(Vector3.Dot(cam.transform.position - from, cam.transform.up), 0.3f, $"W moves up at {yaw}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [TestCase(0.7f, 0.7f, true, true, false, true)]
        [TestCase(0.7f, 0.7f, true, false, true, false)]
        [TestCase(-0.7f, -0.7f, true, false, true, true)]
        [TestCase(0.7f, 0.7f, false, true, false, true)]
        [TestCase(0f, 1f, false, true, true, false)]
        public void WallView_LowersOnlyWallsInFrontOfARoom(float cx, float cz, bool alongX, bool roomNegative, bool roomPositive, bool expected)
        {
            var type = GameType("SaaSGame.Office.WallView");
            var toCamera = new Vector3(cx, 0f, cz);
            Assert.AreEqual(expected, CallStatic(type, "Lowers", false, toCamera, alongX, roomNegative, roomPositive));
            Assert.AreEqual(false, CallStatic(type, "Lowers", true, toCamera, alongX, roomNegative, roomPositive), "first person sees full walls");
        }

        [Test]
        public void LiberationSans_DynamicFont_PopulatesTurkishAndArrowGlyphs()
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            Assert.IsNotNull(font, "LiberationSans SDF should load from Resources");
            Assert.AreEqual(AtlasPopulationMode.Dynamic, font.atlasPopulationMode, "LiberationSans SDF must be Dynamic");
            Assert.IsNotNull(font.sourceFontFile, "LiberationSans SDF sourceFontFile must be assigned");

            const string requiredGlyphs = "ğĞşŞıİ→↑↓";
            // Glyphs are baked into the asset (SaaSGame/Bake Font Glyphs), so they must be there without populating the atlas at runtime.
            Assert.IsTrue(font.HasCharacters(requiredGlyphs), "HasCharacters should return true for all Turkish & arrow glyphs");
        }

        [Test]
        public void FounderController_ExistsWithAllFiveStates()
        {
            var ctrl = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController") as AnimatorController
                ?? AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Resources/kurucu_03/FounderController.controller");
            Assert.IsNotNull(ctrl, "FounderController.controller must exist");

            var states = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (var cs in ctrl.layers[0].stateMachine.states)
            {
                if (cs.state != null) states[cs.state.name] = cs.state.motion as AnimationClip;
            }

            foreach (var (name, wantLoop) in new[] { ("Idle", true), ("Walk", true), ("Sit", false), ("Work", true), ("Coffee", true) })
            {
                Assert.IsTrue(states.TryGetValue(name, out var clip) && clip != null, $"Missing state '{name}'");
                Assert.AreEqual(wantLoop, clip.isLooping, $"State '{name}' loop mismatch");
            }
        }

        [TestCase("painting", 0)]
        [TestCase("painting", 1)]
        [TestCase("painting", 2)]
        [TestCase("rug", 0)]
        [TestCase("rug", 1)]
        [TestCase("rug", 2)]
        [TestCase("bookshelf", 0)]
        [TestCase("kitchen", 0)]
        [TestCase("toilet", 0)]
        public void EnrichmentModels_LoadAndFitTheirFootprint(string kind, int tier)
        {
            var hw = Activator.CreateInstance(GameType("SaaSGame.Office.StudioHardware"));
            var root = new GameObject("EnrichmentRoot");
            try
            {
                var model = CallInstance(hw, "InstantiateModel", kind, tier, root.transform, "project") as GameObject;
                var parts = model.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(parts.Length, 0, "model is missing");
                var box = parts[0].bounds;
                foreach (var part in parts) box.Encapsulate(part.bounds);
                var span = StudioLayout.C.GetDict("assets").GetDict(kind).GetList("span");
                Assert.LessOrEqual(box.size.x, Convert.ToSingle(span[0]) * 0.6f + 0.05f);
                Assert.LessOrEqual(box.size.z, Convert.ToSingle(span[1]) * 0.6f + 0.05f);
                if (kind == "toilet") Assert.IsNotNull(model.transform.Find("ToiletDoor"), "the cabin has no door");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [TestCase("rack_compact", 0.93f)]
        [TestCase("rack_industrial", 1.65f)]
        [TestCase("unit_server_1u", 0.165f)]
        [TestCase("unit_server_2u", 0.35f)]
        [TestCase("unit_nas_1u", 0.165f)]
        [TestCase("unit_ups_2u", 0.35f)]
        [TestCase("unit_switch_1u", 0.165f)]
        public void RackModels_MatchTheShelfSizesTheGameUses(string id, float height)
        {
            var prefab = Resources.Load<GameObject>("ekipman/" + id);
            Assert.IsNotNull(prefab, "model is missing");
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var parts = go.GetComponentsInChildren<Renderer>(true);
                var box = parts[0].bounds;
                foreach (var part in parts) box.Encapsulate(part.bounds);
                Assert.AreEqual(height, box.size.y, 0.01f);
                Assert.LessOrEqual(box.size.x, 0.6f);
                Assert.LessOrEqual(box.size.z, 0.6f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StudioHardware_InstantiateModel_PreservesMultiMaterials_And_RenderPreviewTexture()
        {
            var hwType = GameType("SaaSGame.Office.StudioHardware");
            var nodeHelpersType = GameType("SaaSGame.Adapters.NodeHelpers");
            var hw = Activator.CreateInstance(hwType);
            var root = new GameObject("StudioHardwareTestRoot");
            Texture2D deskTex = null;
            Texture2D pcTex = null;
            try
            {
                var deskGo = CallInstance(hw, "InstantiateModel", "desk", 0, root.transform, "project") as GameObject;
                Assert.IsNotNull(deskGo, "InstantiateModel('desk', 0) returned null");
                var renderers = deskGo.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, "Desk instance should have renderers");

                var matNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var r in renderers)
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m != null) matNames.Add(m.name);
                    }
                }
                Assert.Greater(matNames.Count, 1, "Desk GLB should preserve multiple PBR materials instead of flattening to 1");

                deskTex = CallInstance(hw, "RenderPreviewTexture", "desk", 0, 280, 160, null) as Texture2D;
                Assert.IsNotNull(deskTex, "RenderPreviewTexture('desk') returned null");
                Assert.AreEqual(280, deskTex.width);
                Assert.AreEqual(160, deskTex.height);

                pcTex = CallInstance(hw, "RenderPreviewTexture", "pc", 1, 280, 160, null) as Texture2D;
                Assert.IsNotNull(pcTex, "RenderPreviewTexture('pc') returned null");
                Assert.AreEqual(280, pcTex.width);
                Assert.AreEqual(160, pcTex.height);

                var pixels = deskTex.GetPixels32();
                bool hasVariance = false;
                var first = pixels[0];
                for (int i = 1; i < pixels.Length; i += 17)
                {
                    if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b)
                    {
                        hasVariance = true;
                        break;
                    }
                }
                Assert.IsTrue(hasVariance, "RenderPreviewTexture output should contain rendered geometry pixels");
            }
            finally
            {
                CallStatic(nodeHelpersType, "SafeDestroy", deskTex);
                CallStatic(nodeHelpersType, "SafeDestroy", pcTex);
                CallStatic(nodeHelpersType, "SafeDestroy", root);
            }
        }

        [Test]
        public void NodeHelpers_SetStandardTransparency_And_SetGltfTint_WorkInUrp()
        {
            var nodeHelpersType = GameType("SaaSGame.Adapters.NodeHelpers");
            var stdMat = CallStatic(nodeHelpersType, "CreateStandardMaterial", Color.white, 0f, 0.5f) as Material;
            var tintShader = Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");
            var tintMat = new Material(tintShader) { name = "jacket_tint_test" };
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var targetCol = new Color(0.2f, 0.6f, 0.8f, 0.35f);
                CallStatic(nodeHelpersType, "SetStandardTransparency", stdMat, targetCol);
                Assert.AreEqual(1f, stdMat.GetFloat("_Surface"), 0.001f);
                Assert.AreEqual(0f, stdMat.GetFloat("_ZWrite"), 0.001f);
                Assert.IsTrue(stdMat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
                Assert.AreEqual((int)RenderQueue.Transparent, stdMat.renderQueue);
                Assert.AreEqual(targetCol.a, stdMat.color.a, 0.001f);

                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = tintMat;
                var tintColor = new Color(0.8f, 0.39f, 0.23f, 1f);
                CallStatic(nodeHelpersType, "SetGltfTint", renderer, tintColor, "jacket");

                var mpb = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(mpb);
                var applied = mpb.GetColor("baseColorFactor");
                Assert.AreEqual(tintColor.r, applied.r, 0.01f);
                Assert.AreEqual(tintColor.g, applied.g, 0.01f);
                Assert.AreEqual(tintColor.b, applied.b, 0.01f);
            }
            finally
            {
                CallStatic(nodeHelpersType, "SafeDestroy", go);
                CallStatic(nodeHelpersType, "SafeDestroy", tintMat);
                CallStatic(nodeHelpersType, "SafeDestroy", stdMat);
            }
        }

        [TestCase("Yönetim [Tab]", "Manage [Tab]")]
        [TestCase("İnşa [B]", "Build [B]")]
        [TestCase("Kamera [V]", "Camera [V]")]
        [TestCase("Isı/Gürültü [H]", "Heatmap [H]")]
        [TestCase("İşler & Ürün", "Work & Product")]
        [TestCase("Personel & Ofis", "Staff & Office")]
        [TestCase("Mağaza & Depo", "Shop & Inventory")]
        [TestCase("Sözleşmeler", "Contracts")]
        [TestCase("Finansal Sağlık", "Financial Health")]
        [TestCase("Zemin & Duvar", "Floors & Walls")]
        [TestCase("Bildirim Merkezi", "Notification Center")]
        [TestCase("Ayarlar / Kayıt", "Settings / Save")]
        public void DisplayText_And_LocaleEn_TranslateKeyStrings(string trKey, string expectedEn)
        {
            var dt = GameType("SaaSGame.UI.DisplayText");
            Assert.IsTrue((bool)CallStatic(dt, "Change", "tr"));
            Assert.AreEqual(trKey, CallStatic(dt, "L", trKey));

            Assert.IsTrue((bool)CallStatic(dt, "Change", "en"));
            Assert.AreEqual(expectedEn, CallStatic(dt, "L", trKey));
            Assert.AreEqual("+$500", CallStatic(dt, "Dollars", "+500 USD"));
        }
    }
}
