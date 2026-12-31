using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Creates the project's URP settings. Safe to run again: it updates the same two assets.</summary>
public static class GraphicsSetup
{
    private const string Dir = "Assets/Settings";
    private const string RendererPath = Dir + "/SaaSGame_Renderer.asset";
    private const string PipelinePath = Dir + "/SaaSGame_URP.asset";

    [MenuItem("SaaSGame/Graphics/Apply Graphics Settings")]
    public static void Apply()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets", "Settings");

        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
        }
        renderer.renderingMode = RenderingMode.ForwardPlus;
        AddAmbientOcclusion(renderer);
        EditorUtility.SetDirty(renderer);

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }
        pipeline.supportsHDR = true;
        pipeline.msaaSampleCount = 4;
        pipeline.shadowDistance = 60f;
        pipeline.shadowCascadeCount = 4;
        pipeline.shadowDepthBias = 0.6f;
        pipeline.shadowNormalBias = 0.6f;
        var so = new SerializedObject(pipeline);
        Set(so, "m_MainLightShadowmapResolution", 4096);
        Set(so, "m_SoftShadowsSupported", 1);
        Set(so, "m_SoftShadowQuality", 3);
        Set(so, "m_AdditionalLightsRenderingMode", 1);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);

        GraphicsSettings.defaultRenderPipeline = pipeline;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        AssetDatabase.SaveAssets();

        // glTF materials are generated for the pipeline that is active at import time.
        foreach (var path in AssetDatabase.GetAllAssetPaths())
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (path.StartsWith("Assets/", StringComparison.Ordinal) && (ext == ".glb" || ext == ".gltf"))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[GraphicsSetup] URP, linear colour, soft shadows and ambient occlusion applied.");
    }

    private static void AddAmbientOcclusion(UniversalRendererData renderer)
    {
        ScriptableRendererFeature feature = null;
        foreach (var f in renderer.rendererFeatures)
            if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") feature = f;
        if (feature == null)
        {
            var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (type == null) { Debug.LogError("[GraphicsSetup] ScreenSpaceAmbientOcclusion not found"); return; }
            feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "Ambient Occlusion";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            var data = new SerializedObject(renderer);
            var list = data.FindProperty("m_RendererFeatures");
            var map = data.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        var so = new SerializedObject(feature);
        Set(so, "m_Settings.Intensity", 1.6f);
        Set(so, "m_Settings.Radius", 0.22f);
        Set(so, "m_Settings.DirectLightingStrength", 0.35f);
        Set(so, "m_Settings.Falloff", 80f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(feature);
    }

    private static void Set(SerializedObject so, string path, float value)
    {
        var p = so.FindProperty(path);
        if (p == null) { Debug.LogWarning($"[GraphicsSetup] missing setting {path}"); return; }
        if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
        else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value > 0f;
        else p.intValue = (int)value;
    }
}
