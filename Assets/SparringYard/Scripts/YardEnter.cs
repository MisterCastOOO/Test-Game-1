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
        const float tile = 1f;
        const float play = 32f;
        float halfView = tile * 9f;
        float aspect = 21f / 9f;
        if (Camera.main != null) aspect = Mathf.Max(aspect, Camera.main.aspect);
        float skirt = halfView * aspect + tile * 3f;
        float visual = play * tile + skirt * 2f;
        YardMap.Set(new Vector2(-play * 0.5f * tile, -play * 0.5f * tile), new Vector2(play * 0.5f * tile, play * 0.5f * tile));

        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;
        var pixels = new Color[n * n];
        Color grass = new Color(0.36f, 0.49f, 0.26f, 1f);
        Color dark = new Color(0.27f, 0.39f, 0.19f, 1f);
        Color light = new Color(0.48f, 0.58f, 0.32f, 1f);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int h = (x * 47 + y * 17) & 255;
                Color c = grass;
                if (h < 28) c = dark;
                else if (h > 230) c = light;
                if (x == 0 || y == 0) c = Color.Lerp(c, dark, 0.45f);
                pixels[y * n + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
        sprite.name = "ground";

        var go = new GameObject("Yard");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(visual, visual);
        sr.sortingOrder = -20;
        go.transform.position = Vector3.zero;

        Camera cam = Camera.main;
        if (cam != null) cam.backgroundColor = grass;
    }
}

public static class YardMap
{
    public static bool Ready { get; private set; }
    public static Vector2 Min { get; private set; }
    public static Vector2 Max { get; private set; }

    public static void Set(Vector2 min, Vector2 max)
    {
        Min = min;
        Max = max;
        Ready = true;
    }
}
