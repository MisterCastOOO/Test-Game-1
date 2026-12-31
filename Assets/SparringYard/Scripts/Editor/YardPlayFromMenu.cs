using UnityEditor;
using UnityEditor.SceneManagement;

// The menu stays first in a built game. In the editor, Play uses whatever
// scene is open so testing does not stop on New Game.
[InitializeOnLoad]
public static class YardPlayFromMenu
{
    static YardPlayFromMenu()
    {
        EditorSceneManager.playModeStartScene = null;
    }
}
