using UnityEngine;

// The yard used to be built only by an editor menu, so a Windows build
// loaded a camera and a blue clear color and nothing else.
public class YardWorld : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (YardSave.InMenu()) return;
        PaintCamera();
        if (Object.FindObjectOfType<TopDownWalker>() != null) return;

        MakeGround();

        var player = new GameObject("Swordsman");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(player.transform, false);
        var body = visual.AddComponent<SpriteRenderer>();
        body.sortingOrder = 2;
        PixelLibrary.Load();
        Sprite[] stand = PixelLibrary.Clip("walk", "south");
        if (stand.Length > 0) body.sprite = stand[0];
        UseSpriteShader(body);
        player.AddComponent<TopDownWalker>();
        player.AddComponent<SwordSwing>();

        var dummy = new GameObject("Dummy");
        dummy.transform.position = new Vector3(2.2f, 0.2f, 0f);
        var dummyRenderer = dummy.AddComponent<SpriteRenderer>();
        dummyRenderer.sortingOrder = 1;
        Sprite idle = PixelLibrary.Single("dummy/idle/south");
        if (idle != null) dummyRenderer.sprite = idle;
        UseSpriteShader(dummyRenderer);
        dummy.AddComponent<PracticeDummy>();
        dummy.AddComponent<CircleCollider2D>().radius = 0.35f;
    }

    static void PaintCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
        }
        cam.orthographic = true;
        cam.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.086f, 0.07f, 1f);
    }

    static void MakeGround()
    {
        const int tiles = 24;
        const int px = 64;
        int n = tiles * px;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[n * n];
        Color dirt = new Color(0.34f, 0.46f, 0.24f, 1f);
        Color tuft = new Color(0.28f, 0.38f, 0.18f, 1f);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = dirt;
        for (int t = 0; t < 80; t++)
        {
            int x = (t * 97) % n;
            int y = (t * 53) % n;
            pixels[y * n + x] = tuft;
        }
        tex.SetPixels(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 64f);
        sprite.name = "ground";

        var go = new GameObject("Yard");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = -20;
        UseSpriteShader(sr);
    }

    static void UseSpriteShader(SpriteRenderer sr)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) sr.sharedMaterial = new Material(shader);
    }
}
