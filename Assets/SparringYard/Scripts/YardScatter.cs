using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class YardScatter : MonoBehaviour
{
    readonly List<SpriteRenderer> trees = new List<SpriteRenderer>();
    TopDownWalker player;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindObjectOfType<YardScatter>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardScatter");
        go.AddComponent<YardScatter>();
    }

    void Start()
    {
        TopDownWalker player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        Vector3 origin = player != null ? player.transform.position : Vector3.zero;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        Sprite tree = Resources.Load<Sprite>("World/PineStand");
        if (tree == null) tree = Resources.Load<Sprite>("World/Tree");
        if (tree == null) tree = Block(new Color(0.48f, 0.29f, 0.16f, 1f), 32, 96);
        Sprite stone = Resources.Load<Sprite>("Items/Stone");
        if (stone == null) stone = Circle(new Color(0.60f, 0.62f, 0.64f, 1f), 32);

        Sprite bush = Resources.Load<Sprite>("World/Bush");
        if (bush == null) bush = Block(new Color(0.32f, 0.55f, 0.24f, 1f), 48, 40);
        Sprite boulder = Resources.Load<Sprite>("World/Boulder");
        if (boulder == null) boulder = Block(new Color(0.55f, 0.56f, 0.58f, 1f), 40, 28);

        Vector2[] trees =
        {
            new Vector2(3.0f, 2.2f),
            new Vector2(-3.2f, 1.8f),
            new Vector2(2.4f, -2.6f),
            new Vector2(-1.8f, 2.8f)
        };
        for (int i = 0; i < trees.Length; i++)
        {
            SpriteRenderer sr = Place("Tree", origin, trees[i], tile, tree, tile * 6.3f, "tree");
            if (sr != null) this.trees.Add(sr);
        }

        Vector2[] stones =
        {
            new Vector2(1.6f, 1.4f),
            new Vector2(-1.2f, -1.6f),
            new Vector2(3.2f, -0.8f)
        };
        for (int i = 0; i < stones.Length; i++)
            Place("Stone", origin, stones[i], tile, stone, tile * 0.42f, "stone");

        Vector2[] flints =
        {
            new Vector2(2.2f, -1.1f),
            new Vector2(-0.8f, 1.7f),
            new Vector2(3.5f, 0.6f)
        };
        Sprite flint = Resources.Load<Sprite>("Items/Flint");
        if (flint == null) flint = stone;
        for (int i = 0; i < flints.Length; i++)
            Place("Flint", origin, flints[i], tile, flint, tile * 0.36f, "flint");

        Vector2[] bushes =
        {
            new Vector2(1.1f, -2.4f),
            new Vector2(-2.5f, -1.6f),
            new Vector2(4.1f, 0.5f)
        };
        for (int i = 0; i < bushes.Length; i++)
            Place("Bush", origin, bushes[i], tile, bush, tile * 1.05f, "bush");

        Vector2[] boulders =
        {
            new Vector2(-4.2f, -0.5f),
            new Vector2(0.3f, 3.4f)
        };
        for (int i = 0; i < boulders.Length; i++)
            Place("Boulder", origin, boulders[i], tile, boulder, tile * 0.95f, "boulder");
    }

    void LateUpdate()
    {
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        for (int i = 0; i < trees.Count; i++)
        {
            SpriteRenderer sr = trees[i];
            if (sr == null || sr.sprite == null) continue;
            sr.sortingOrder = YardFit.FootOrder(sr.bounds.min.y);
            YardTree felled = sr.GetComponent<YardTree>();
            if (felled != null && felled.Down)
            {
                Color solid = sr.color;
                solid.a = 1f;
                sr.color = solid;
                continue;
            }
            float alpha = 1f;
            if (player != null)
            {
                Vector2 feet = player.Feet();
                float rise = feet.y - sr.bounds.min.y;
                float halfW = sr.bounds.extents.x;
                if (sr.sprite.rect.width >= 200f) halfW *= 148f / 256f;
                float height = sr.bounds.size.y;
                // Only while the feet are under the canopy. Standing south stays solid.
                if (rise > tile * 0.08f && rise < height && Mathf.Abs(feet.x - sr.bounds.center.x) < halfW)
                {
                    float nx = Mathf.Abs(feet.x - sr.bounds.center.x) / Mathf.Max(0.0001f, halfW);
                    float ny = rise / Mathf.Max(0.0001f, height);
                    float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    alpha = Mathf.Lerp(0.32f, 1f, dist);
                }
            }
            Color tint = sr.color;
            tint.a = alpha;
            sr.color = tint;
        }
    }

    static SpriteRenderer Place(string name, Vector3 origin, Vector2 tiles, float tile, Sprite sprite, float height, string kind)
    {
        var go = new GameObject(name);
        go.transform.position = origin + new Vector3(tiles.x * tile, tiles.y * tile, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float world = sprite.rect.height / Mathf.Max(1f, sprite.pixelsPerUnit);
        float s = height / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        if (kind == "stone" || kind == "flint")
        {
            var pickup = go.AddComponent<YardStone>();
            pickup.itemId = kind == "flint" ? "flint" : "stone";
        }
        else if (kind == "bush") go.AddComponent<YardBush>();
        else if (kind == "boulder") go.AddComponent<YardBoulder>();
        else go.AddComponent<YardTree>();
        return sr;
    }

    static Sprite Block(Color color, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), 64f);
    }

    static Sprite Circle(Color color, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[size * size];
        float r = size * 0.5f - 1f;
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                pixels[y * size + x] = d <= r ? color : new Color(0f, 0f, 0f, 0f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0f), 64f);
    }
}
