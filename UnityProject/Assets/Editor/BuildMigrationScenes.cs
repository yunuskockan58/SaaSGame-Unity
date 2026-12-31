using System;
using System.IO;
using SaaSGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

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
        var menuComp = menuRoot.AddComponent<Menu080>();
        menuComp.Tool = "box_room";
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

        // 4. Verify both scenes reopen cleanly in Editor with zero missing scripts & clean defaults
        var checkMenu = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
        AssertNoMissingScripts(checkMenu);
        var checkMenuComp = UnityEngine.Object.FindAnyObjectByType<Menu080>();
        if (checkMenuComp == null)
            throw new InvalidOperationException("Menu.unity is missing Menu080 component.");
        if (checkMenuComp.Tool != "box_room")
            throw new InvalidOperationException($"Menu.unity Menu080.Tool expected 'box_room', got '{checkMenuComp.Tool}'.");
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            throw new InvalidOperationException("Menu.unity is missing EventSystem.");
        Debug.Log($"[BuildMigrationScenes] Verified {checkMenu.path} (Menu080 OK, Tool={checkMenuComp.Tool})");

        var checkMain = EditorSceneManager.OpenScene(mainPath, OpenSceneMode.Single);
        AssertNoMissingScripts(checkMain);
        var checkMainComp = UnityEngine.Object.FindAnyObjectByType<Main>();
        if (checkMainComp == null)
            throw new InvalidOperationException("Main.unity is missing Main component.");
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            throw new InvalidOperationException("Main.unity is missing EventSystem.");
        Debug.Log($"[BuildMigrationScenes] Verified {checkMain.path} (Main OK)");

        Debug.Log("[BuildMigrationScenes] ALL_SCENES_OK");
    }

    private static void AssertNoMissingScripts(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                if (missing > 0)
                    throw new InvalidOperationException($"Scene {scene.path} has {missing} missing script(s) on '{tr.name}'.");
            }
        }
    }

    private static void CreateEventSystem()
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }
}
