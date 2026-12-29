using System.IO;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

public static class BuildMigrationScenes
{
    public static void CreateAndVerify()
    {
        const string scenesDir = "Assets/Scenes";
        if (!Directory.Exists(scenesDir))
            Directory.CreateDirectory(scenesDir);

        // 1. Menu.unity (entry point — hosts Menu080)
        var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var menuRoot = new GameObject("MenuRoot");
        menuRoot.AddComponent<Menu080>();
        CreateEventSystem();
        var menuPath = $"{scenesDir}/Menu.unity";
        EditorSceneManager.SaveScene(menuScene, menuPath);
        Debug.Log($"[BuildMigrationScenes] Saved {menuPath}");

        // 2. Main.unity (base office shell — hosts Main)
        var mainScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var mainRoot = new GameObject("MainRoot");
        mainRoot.AddComponent<Main>();
        CreateEventSystem();
        var mainPath = $"{scenesDir}/Main.unity";
        EditorSceneManager.SaveScene(mainScene, mainPath);
        Debug.Log($"[BuildMigrationScenes] Saved {mainPath}");

        // 3. Register both in Build Settings (Menu index 0, Main index 1)
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(menuPath, true),
            new EditorBuildSettingsScene(mainPath, true),
        };
        AssetDatabase.SaveAssets();

        // 4. Verify both scenes reopen cleanly in Editor
        var checkMenu = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
        var checkMenuComp = Object.FindAnyObjectByType<Menu080>();
        if (checkMenuComp == null)
            throw new System.InvalidOperationException("Menu.unity is missing Menu080 component.");
        Debug.Log($"[BuildMigrationScenes] Verified {checkMenu.path} (Menu080 OK)");

        var checkMain = EditorSceneManager.OpenScene(mainPath, OpenSceneMode.Single);
        var checkMainComp = Object.FindAnyObjectByType<Main>();
        if (checkMainComp == null)
            throw new System.InvalidOperationException("Main.unity is missing Main component.");
        Debug.Log($"[BuildMigrationScenes] Verified {checkMain.path} (Main OK)");

        Debug.Log("[BuildMigrationScenes] ALL_SCENES_OK");
    }

    private static void CreateEventSystem()
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }
}
