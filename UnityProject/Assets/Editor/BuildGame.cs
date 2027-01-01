using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using SaaSGame.Adapters;

/// <summary>Makes the Windows game that starts with a double click.</summary>
public static class BuildGame
{
    private const string Keep = "Assets/Resources/ShaderKeep";

    [MenuItem("SaaSGame/Windows Sürümünü Hazırla", priority = 20)]
    public static void Windows()
    {
        if (EditorApplication.isPlaying) return;
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-buildOut");
        var folder = at >= 0 ? args[at + 1] : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Build", "SaaSGame"));
        var (company, product, resizable) = (PlayerSettings.companyName, PlayerSettings.productName, PlayerSettings.resizableWindow);
        try
        {
            PlayerSettings.companyName = "SaaSGame";
            PlayerSettings.productName = "SaaSGame";
            PlayerSettings.resizableWindow = true;
            KeepShaders();
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PlayGame.GameScene },
                locationPathName = Path.Combine(folder, "SaaSGame.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException($"Build failed: {report.summary.totalErrors} errors");

            // The rules and prices are plain files next to the game's own data.
            var data = Path.Combine(folder, "SaaSGame_Data", "Data");
            Directory.CreateDirectory(data);
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "Data"), "*.json"))
                File.Copy(file, Path.Combine(data, Path.GetFileName(file)), true);
            var debug = Path.Combine(folder, "SaaSGame_BackUpThisFolder_ButDontShipItWithYourGame");
            if (Directory.Exists(debug)) Directory.Delete(debug, true); // only for finding errors in Unity's own code
            Debug.Log($"[BUILD_OK] {folder} {report.summary.totalSize / 1048576} MB, {report.summary.totalTime.TotalSeconds:0} s, {Directory.GetFiles(data).Length} data files");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(Path.Combine(folder, "SaaSGame.exe"));
        }
        finally
        {
            AssetDatabase.DeleteAsset(Keep);
            PlayerSettings.companyName = company;
            PlayerSettings.productName = product;
            PlayerSettings.resizableWindow = resizable;
        }
    }

    /// <summary>
    /// The office makes its materials while the game runs. Unity leaves out shader versions no saved material uses,
    /// so one saved material per needed version goes along with the build.
    /// </summary>
    private static void KeepShaders()
    {
        if (!AssetDatabase.IsValidFolder(Keep)) AssetDatabase.CreateFolder("Assets/Resources", "ShaderKeep");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var words = new[] { "_NORMALMAP", "_EMISSION", "_SURFACE_TYPE_TRANSPARENT" };
        var bump = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Resources/environment/textures/asphalt_normal.png");
        if (bump == null) throw new InvalidOperationException("No normal map to keep");
        for (var i = 0; i < 1 << words.Length; i++)
        {
            var mat = new Material(shader);
            // Unity works the keywords out again from these values when it saves the material.
            if ((i & 1) != 0) mat.SetTexture("_BumpMap", bump);
            if ((i & 2) != 0)
            {
                mat.SetColor("_EmissionColor", Color.white);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            mat.SetFloat("_BlendModePreserveSpecular", 0f);
            if ((i & 4) != 0) NodeHelpers.SetStandardTransparency(mat, new Color(1f, 1f, 1f, 0.5f));
            foreach (var word in words.Where((_, bit) => (i & 1 << bit) != 0)) mat.EnableKeyword(word);
            AssetDatabase.CreateAsset(mat, $"{Keep}/Lit{i}.mat");
        }
        AssetDatabase.SaveAssets();
        for (var i = 0; i < 1 << words.Length; i++)
        {
            var path = $"{Keep}/Lit{i}.mat";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var kept = AssetDatabase.LoadAssetAtPath<Material>(path).shaderKeywords.Where(words.Contains).ToList();
            var wanted = words.Where((_, bit) => (i & 1 << bit) != 0).ToList();
            if (!kept.OrderBy(w => w).SequenceEqual(wanted.OrderBy(w => w)) || AssetDatabase.LoadAssetAtPath<Material>(path).IsKeywordEnabled("_ALPHAPREMULTIPLY_ON"))
                throw new InvalidOperationException($"{path} keeps the wrong shader version: {string.Join(" ", kept)}");
        }
    }
}
