using UnityEngine;
using UnityEngine.SceneManagement;

// Play starts on the menu. The saved yard scene has no character in it,
// so New Game has to create one when that scene actually loads.
public static class YardEnter
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != YardSave.YardScene) return;
        if (Object.FindObjectOfType<TopDownWalker>() != null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.22f, 0.12f, 1f);
        }

        MakeGround();

        var player = new GameObject("Swordsman");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(player.transform, false);
        var body = visual.AddComponent<SpriteRenderer>();
        body.sortingOrder = 2;
        PixelLibrary.Load();
        Sprite[] stand = PixelLibrary.Clip("walk", "south");
        if (stand.Length > 0) body.sprite = stand[0];
        player.AddComponent<TopDownWalker>();
        player.AddComponent<SwordSwing>();

        var dummy = new GameObject("Dummy");
        dummy.transform.position = new Vector3(2.2f, 0.2f, 0f);
        var dummyRenderer = dummy.AddComponent<SpriteRenderer>();
        dummyRenderer.sortingOrder = 1;
        Sprite idle = PixelLibrary.Single("dummy/idle/south");
        if (idle != null) dummyRenderer.sprite = idle;
        dummy.AddComponent<PracticeDummy>();
        dummy.AddComponent<CircleCollider2D>().radius = 0.35f;
    }

    static void MakeGround()
    {
        const int n = 1024;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[n * n];
        Color dirt = new Color(0.34f, 0.46f, 0.24f, 1f);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = dirt;
        tex.SetPixels(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 64f);
        sprite.name = "ground";

        var go = new GameObject("Yard");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = -20;
    }
}
