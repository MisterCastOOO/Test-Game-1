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
        YardFit.ResetTileWorld();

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

        Color grass = new Color(67f / 255f, 140f / 255f, 14f / 255f, 1f);
        Sprite sprite = GrassSprite();
        if (sprite == null)
        {
            var blank = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            blank.filterMode = FilterMode.Point;
            blank.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = grass;
            blank.SetPixels(pixels);
            blank.Apply();
            sprite = Sprite.Create(blank, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
        }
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

    static Sprite GrassSprite()
    {
        TextAsset file = Resources.Load<TextAsset>("World/GrassTile");
        if (file == null || file.bytes == null || file.bytes.Length == 0) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(file.bytes)) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;
        float unit = Mathf.Max(1f, tex.width);
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), unit, 0, SpriteMeshType.FullRect);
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
