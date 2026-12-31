using System;
using System.Collections.Generic;
using SaaSGame.Adapters;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public static class BuildFounderAnimator
{
    private const string GlbPath = "Assets/Resources/kurucu_03/kurucu_03.glb";
    private const string ControllerPath = "Assets/Resources/kurucu_03/FounderController.controller";

    private static readonly (string Name, bool Loop)[] RequiredStates =
    {
        ("Idle", true),
        ("Walk", true),
        ("Sit", false),
        ("Work", true),
        ("Coffee", true),
    };

    [MenuItem("SaaSGame/Build Founder Animator")]
    public static void Run()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(GlbPath);
        if (assets == null || assets.Length == 0)
            throw new InvalidOperationException($"[BuildFounderAnimator] No assets found at {GlbPath}");

        var clipsByName = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        foreach (var obj in assets)
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                clipsByName[clip.name] = clip;
            }
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        if (controller == null)
            throw new InvalidOperationException($"[BuildFounderAnimator] Failed to create controller at {ControllerPath}");

        var sm = controller.layers[0].stateMachine;
        AnimatorState defaultState = null;

        foreach (var (stateName, wantLoop) in RequiredStates)
        {
            if (!clipsByName.TryGetValue(stateName, out var srcClip) || srcClip == null)
                throw new InvalidOperationException($"[BuildFounderAnimator] Missing clip '{stateName}' in {GlbPath}. Found: {string.Join(", ", clipsByName.Keys)}");

            var clipToUse = srcClip;
            var srcSettings = AnimationUtility.GetAnimationClipSettings(srcClip);
            if (srcSettings.loopTime != wantLoop || srcClip.isLooping != wantLoop)
            {
                var copy = UnityEngine.Object.Instantiate(srcClip);
                copy.name = stateName;
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = wantLoop;
                settings.loopBlend = wantLoop;
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                AssetDatabase.AddObjectToAsset(copy, controller);
                clipToUse = copy;
            }

            var state = sm.AddState(stateName);
            state.motion = clipToUse;
            if (stateName == "Idle") defaultState = state;

            Debug.Log($"[BuildFounderAnimator] State '{stateName}' -> clip='{clipToUse.name}' len={clipToUse.length:F2}s isLooping={clipToUse.isLooping} (expected={wantLoop})");
        }

        if (defaultState != null)
            sm.defaultState = defaultState;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[BuildFounderAnimator] Saved {ControllerPath} with {sm.states.Length} states.");
    }

    public static void VerifyM1()
    {
        // 1. Verify FounderController
        var ctrl = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController") as AnimatorController
            ?? AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null)
            throw new InvalidOperationException("[M1 Verify] FounderController.controller failed to load from Resources.");

        var states = ctrl.layers[0].stateMachine.states;
        if (states.Length != 5)
            throw new InvalidOperationException($"[M1 Verify] Expected 5 states, got {states.Length}");
        foreach (var (name, wantLoop) in RequiredStates)
        {
            AnimatorState found = null;
            foreach (var cs in states)
            {
                if (cs.state.name == name) { found = cs.state; break; }
            }
            if (found == null || !(found.motion is AnimationClip clip))
                throw new InvalidOperationException($"[M1 Verify] Missing state or clip for '{name}'");
            if (clip.isLooping != wantLoop)
                throw new InvalidOperationException($"[M1 Verify] State '{name}' clip.isLooping={clip.isLooping}, expected={wantLoop}");
        }
        Debug.Log("[M1 Verify] FounderController OK (5 states, loop settings verified).");

        // 2. Verify Dynamic LiberationSans SDF + Turkish & arrow glyphs
        var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font == null)
            throw new InvalidOperationException("[M1 Verify] LiberationSans SDF not found in Resources.");
        if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
            throw new InvalidOperationException($"[M1 Verify] LiberationSans SDF atlasPopulationMode={font.atlasPopulationMode}, expected Dynamic.");
        if (font.sourceFontFile == null)
            throw new InvalidOperationException("[M1 Verify] LiberationSans SDF sourceFontFile is null.");

        const string probeChars = "ğĞşŞıİ→↑↓";
        bool added = font.TryAddCharacters(probeChars, out string missing);
        if (!added || !string.IsNullOrEmpty(missing))
            throw new InvalidOperationException($"[M1 Verify] Missing glyphs in LiberationSans SDF: '{missing}'");
        foreach (char ch in probeChars)
        {
            if (!font.HasCharacter(ch, false, true))
                throw new InvalidOperationException($"[M1 Verify] Character U+{(int)ch:X4} ('{ch}') not populated.");
        }
        font.ClearFontAssetData(false);
        Debug.Log($"[M1 Verify] LiberationSans SDF Dynamic OK; populated '{probeChars}'.");

        // 3. Verify AssetLoader.LoadGlb from Resources
        var kurucu = AssetLoader.LoadGlb("kurucu_03/kurucu_03.glb");
        if (kurucu == null)
            throw new InvalidOperationException("[M1 Verify] AssetLoader.LoadGlb('kurucu_03/kurucu_03.glb') returned null.");
        var desk = AssetLoader.LoadGlb("ekipman/desk_0.glb");
        if (desk == null)
            throw new InvalidOperationException("[M1 Verify] AssetLoader.LoadGlb('ekipman/desk_0.glb') returned null.");

        // 4. Verify NodeHelpers.SetGltfTint & SetStandardTransparency
        var renderer = kurucu.GetComponentInChildren<Renderer>(true);
        if (renderer == null)
            throw new InvalidOperationException("[M1 Verify] No Renderer found on kurucu_03.");
        NodeHelpers.SetGltfTint(renderer, Color.cyan, "jacket");

        var mat = NodeHelpers.CreateStandardMaterial(Color.white);
        NodeHelpers.SetStandardTransparency(mat, new Color(0.2f, 0.5f, 0.8f, 0.45f));
        if (Mathf.RoundToInt(mat.GetFloat("_Mode")) != 3 || mat.renderQueue != (int)RenderQueue.Transparent)
            throw new InvalidOperationException("[M1 Verify] SetStandardTransparency did not configure Built-in Standard fade mode.");
        NodeHelpers.SafeDestroy(mat);
        NodeHelpers.SafeDestroy(kurucu);
        NodeHelpers.SafeDestroy(desk);
        Debug.Log("[M1 Verify] AssetLoader & NodeHelpers OK.");

        // 5. Verify UiHelpers.CreateDropdown & CreateScrollRect
        var canvasGo = new GameObject("VerifyCanvas", typeof(RectTransform), typeof(Canvas));
        var dd = UiHelpers.CreateDropdown(canvasGo.transform, "TestDD", new[] { "A", "B", "C" }, Color.white, Color.gray, Color.black);
        if (dd.template == null || dd.captionText == null || dd.itemText == null || dd.options.Count != 3)
            throw new InvalidOperationException("[M1 Verify] UiHelpers.CreateDropdown incomplete.");
        var sr = UiHelpers.CreateScrollRect(canvasGo.transform, "TestScroll");
        if (sr.viewport == null || sr.viewport.GetComponent<RectMask2D>() == null || sr.content == null || sr.movementType != ScrollRect.MovementType.Clamped)
            throw new InvalidOperationException("[M1 Verify] UiHelpers.CreateScrollRect incomplete.");
        NodeHelpers.SafeDestroy(canvasGo);
        Debug.Log("[M1 Verify] UiHelpers OK.");
    }
}
