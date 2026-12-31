using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class YardPlayFromMenu
{
    static YardPlayFromMenu()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
        if (scene != null)
            EditorSceneManager.playModeStartScene = scene;
    }
}
