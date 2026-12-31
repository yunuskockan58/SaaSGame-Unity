using UnityEditor;
using UnityEngine;

/// <summary>Deletes equipment files left over from the pre-2027 art style. Nothing references them.</summary>
public static class ProjectCleanup
{
    private const string Dir = "Assets/Resources/ekipman/";

    private static readonly string[] Obsolete =
    {
        "chair_0_ChairWeave.png", "chair_1_ChairWeave.png", "chair_2_ChairWeave.png",
        "cooler_floor_0.png", "cooler_wall_0.png", "sofa_SofaWeave.png",
        "desk.glb", "pc.glb", "lamp.glb", "headset.glb",
    };

    [MenuItem("SaaSGame/Remove Old Equipment Files")]
    public static void Run()
    {
        var removed = 0;
        foreach (var file in Obsolete)
            if (AssetDatabase.DeleteAsset(Dir + file)) removed++;
        AssetDatabase.Refresh();
        Debug.Log($"[ProjectCleanup] {removed} old equipment files removed.");
    }
}
