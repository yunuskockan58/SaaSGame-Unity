using UnityEditor;
using UnityEditor.SceneManagement;

public static class PlayGame
{
    public const string GameScene = "Assets/Scenes/Menu.unity";

    [MenuItem("SaaSGame/Oyunu Başlat", priority = 0)]
    public static void Play()
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
}
