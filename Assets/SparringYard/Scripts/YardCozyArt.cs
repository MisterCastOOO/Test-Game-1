using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Optional cozy low-res forest art (Resources/WorldCozy, 16 PPU).
// Visuals only: gameplay sprites stay on the original renderers, which are hidden,
// so sprite bounds used for collision, reach and sorting do not change.
public static class YardCozyArt
{
    public static bool Enabled
    {
        get { return YardTuning.Current != null && YardTuning.Current.cozyForestArt; }
    }

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Load(string path)
    {
        Sprite s;
        if (cache.TryGetValue(path, out s) && s != null) return s;
        s = Resources.Load<Sprite>("WorldCozy/" + path);
        cache[path] = s;
        return s;
    }

    public static int Zoom
    {
        get
        {
            int z = YardTuning.Current != null ? YardTuning.Current.cozyForestZoom : 4;
            return z >= 5 ? 5 : 4;
        }
    }

    // Grass tiles. Returns null when cozy art is off or none of the cozy grass exists.
    public static Sprite[] GrassSprites()
    {
        if (!Enabled) return null;
        var list = new List<Sprite>();
        for (int i = 1; i <= 8; i++)
        {
            Sprite s = Load("Grass/grass_0" + i);
            if (s != null) list.Add(s);
        }
        return list.Count > 0 ? list.ToArray() : null;
    }

    // Dirt paths on the dual grid, offset half a tile. Bits: NW=8, NE=4, SW=2, SE=1.
    public static void BuildPaths(Transform ground, int seed, int cx, int cy, int size, float tile)
    {
        if (!Enabled || ground == null || !YardTuning.ForestOnly.worldPlacement) return;
        YardWorldGen.WorldPlan plan = YardWorldGen.GetPlan(seed);
        if (plan == null || plan.roads.Count == 0) return;
        var tiles = new Tile[16];
        bool any = false;
        for (int i = 0; i < 16; i++)
        {
            Sprite s = Load("Path/path_dg_" + (i < 10 ? "0" : "") + i);
            if (s == null) continue;
            Tile t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = s;
            t.color = Color.white;
            t.colliderType = Tile.ColliderType.None;
            tiles[i] = t;
            any = true;
        }
        if (!any) return;

        var go = new GameObject("CozyPaths");
        go.transform.SetParent(ground, false);
        // Ground cells are centred on tile centres; shift half a tile so cells sit on corners.
        go.transform.localPosition = new Vector3(-0.5f, -0.5f, 0f);
        Grid grid = go.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 1f);
        Tilemap map = go.AddComponent<Tilemap>();
        TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
        renderer.mode = TilemapRenderer.Mode.Chunk;
        renderer.sortingOrder = -19;
        TilemapRenderer source = ground.GetComponent<TilemapRenderer>();
        if (source != null) renderer.sharedMaterial = source.sharedMaterial;
        map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);

        float originX = cx * size - size * 0.5f;
        float originY = cy * size - size * 0.5f;
        for (int j = 0; j <= size; j++)
        for (int i = 0; i <= size; i++)
        {
            float x = originX + i;
            float y = originY + j;
            int mask = 0;
            if (plan.IsOnRoad(x - 0.5f, y + 0.5f)) mask |= 8;
            if (plan.IsOnRoad(x + 0.5f, y + 0.5f)) mask |= 4;
            if (plan.IsOnRoad(x - 0.5f, y - 0.5f)) mask |= 2;
            if (plan.IsOnRoad(x + 0.5f, y - 0.5f)) mask |= 1;
            if (mask == 0 || tiles[mask] == null) continue;
            map.SetTile(new Vector3Int(i, j, 0), tiles[mask]);
        }
    }

    // Small decorative flowers on a few grass tiles. No colliders.
    public static void BuildFlowers(Transform ground, int seed, int cx, int cy, int size, float tile)
    {
        if (!Enabled || ground == null) return;
        Sprite[] flowers = { Load("Foliage/flowers_01"), Load("Foliage/flowers_02"), Load("Foliage/flowers_03") };
        if (flowers[0] == null && flowers[1] == null && flowers[2] == null) return;
        int startX = cx * size;
        int startY = cy * size;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int gx = startX + x;
            int gy = startY + y;
            if (YardGrass.Variant(seed ^ 0x5f3759df, gx, gy, 23) != 0) continue;
            Sprite s = flowers[YardGrass.Variant(seed, gx, gy, 3)];
            if (s == null) continue;
            float wx = (cx * size - size * 0.5f + x + 0.5f) * tile;
            float wy = (cy * size - size * 0.5f + y + 0.5f) * tile;
            if (YardWorldGen.At(seed, wx / Mathf.Max(0.0001f, tile), wy / Mathf.Max(0.0001f, tile)).water >= 0.45f) continue;
            var go = new GameObject("CozyFlower");
            go.transform.SetParent(ground, false);
            go.transform.position = new Vector3(wx, wy - 0.3f * tile, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = -19;
        }
    }

    public static void AttachProp(GameObject go, string kind)
    {
        if (!Enabled || go == null) return;
        YardCozyProp prop = go.GetComponent<YardCozyProp>();
        if (prop == null) prop = go.AddComponent<YardCozyProp>();
        prop.kind = kind;
    }

    // Pond art: one 64x48 sprite per small water body, with shimmer frames.
    public static void DecorateWater(Transform chunkRoot, int seed, Vector2 centerTiles, float sizeTiles, float tile)
    {
        if (!Enabled || chunkRoot == null) return;
        Sprite pond = Load("Water/pond_base");
        if (pond == null) return;
        YardWaterV2 water = chunkRoot.GetComponentInChildren<YardWaterV2>();
        if (water == null) return;

        int n = Mathf.Max(2, Mathf.RoundToInt(sizeTiles));
        float minX = centerTiles.x - sizeTiles * 0.5f;
        float minY = centerTiles.y - sizeTiles * 0.5f;
        bool[] wet = new bool[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            wet[y * n + x] = YardWorldGen.At(seed, minX + x + 0.5f, minY + y + 0.5f).water >= 0.5f;

        bool[] seen = new bool[n * n];
        var stack = new Stack<int>();
        for (int start = 0; start < wet.Length; start++)
        {
            if (!wet[start] || seen[start]) continue;
            int minBX = n, minBY = n, maxBX = -1, maxBY = -1, count = 0;
            bool edge = false;
            stack.Push(start);
            seen[start] = true;
            while (stack.Count > 0)
            {
                int c = stack.Pop();
                int x = c % n, y = c / n;
                count++;
                minBX = Mathf.Min(minBX, x); maxBX = Mathf.Max(maxBX, x);
                minBY = Mathf.Min(minBY, y); maxBY = Mathf.Max(maxBY, y);
                if (x == 0 || y == 0 || x == n - 1 || y == n - 1) edge = true;
                int[] nx = { x - 1, x + 1, x, x };
                int[] ny = { y, y, y - 1, y + 1 };
                for (int k = 0; k < 4; k++)
                {
                    if (nx[k] < 0 || ny[k] < 0 || nx[k] >= n || ny[k] >= n) continue;
                    int id = ny[k] * n + nx[k];
                    if (!wet[id] || seen[id]) continue;
                    seen[id] = true;
                    stack.Push(id);
                }
            }
            int w = maxBX - minBX + 1;
            int h = maxBY - minBY + 1;
            // Only small ponds that sit fully inside this chunk, and are not the ocean border.
            if (edge || count < 2 || w > 6 || h > 5) continue;
            Vector2 mid = new Vector2(minX + (minBX + maxBX + 1) * 0.5f, minY + (minBY + maxBY + 1) * 0.5f);
            if (YardWorldBounds.IsDeepOceanBorder(mid * tile)) continue;
            var go = new GameObject("CozyPond");
            go.transform.SetParent(water.transform, false);
            go.transform.position = new Vector3(mid.x * tile, mid.y * tile, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pond;
            sr.sortingOrder = -16;
            var shimmer = new GameObject("CozyPondShimmer");
            shimmer.transform.SetParent(go.transform, false);
            var sh = shimmer.AddComponent<SpriteRenderer>();
            sh.sortingOrder = -15;
            shimmer.AddComponent<YardCozyPondShimmer>();
        }
    }

    // Pixel-perfect camera: exact 4x (or 5x) at 1080p, integer scale at other heights.
    public static void ApplyCamera(Camera cam, float tile)
    {
        if (cam == null) return;
        if (!Enabled) return;
        int zoom = Zoom;
        int scale = Mathf.Max(1, Mathf.RoundToInt(Screen.height / 1080f * zoom));
        float size = Screen.height / (2f * 16f * scale);
        cam.orthographic = true;
        cam.orthographicSize = size;
        float pixel = 1f / (16f * scale);
        Vector3 p = cam.transform.position;
        p.x = Mathf.Round(p.x / pixel) * pixel;
        p.y = Mathf.Round(p.y / pixel) * pixel;
        cam.transform.position = p;
    }

}

// Draws a cozy sprite on a child while the original renderer stays for bounds.
public class YardCozyProp : MonoBehaviour
{
    public string kind;
    SpriteRenderer source;
    SpriteRenderer visual;
    YardTree tree;
    YardBush bush;

    void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        tree = GetComponent<YardTree>();
        bush = GetComponent<YardBush>();
    }

    void LateUpdate()
    {
        if (source == null) return;
        Sprite sprite = YardCozyArt.Enabled ? Pick() : null;
        if (sprite == null)
        {
            if (!source.enabled) source.enabled = true;
            if (visual != null && visual.enabled) visual.enabled = false;
            return;
        }
        if (visual == null)
        {
            var go = new GameObject("CozyVisual");
            go.transform.SetParent(transform, false);
            visual = go.AddComponent<SpriteRenderer>();
        }
        source.enabled = false;
        visual.enabled = true;
        if (visual.sprite != sprite) visual.sprite = sprite;
        visual.flipX = source.flipX;
        visual.color = source.color;
        visual.sortingLayerID = source.sortingLayerID;
        visual.sortingOrder = source.sortingOrder;
        float sx = Mathf.Abs(transform.localScale.x) > 0.0001f ? 1f / transform.localScale.x : 1f;
        float sy = Mathf.Abs(transform.localScale.y) > 0.0001f ? 1f / transform.localScale.y : 1f;
        visual.transform.localScale = new Vector3(sx, sy, 1f);
        visual.transform.localPosition = Vector3.zero;
    }

    Sprite Pick()
    {
        int variant = Mathf.Abs(Mathf.RoundToInt(transform.position.x * 7f + transform.position.y * 13f));
        if (kind == "tree")
        {
            if (tree != null && tree.IsCleared) return null;
            if (tree != null && tree.Down) return YardCozyArt.Load("Trees/fallen_log");
            if (tree != null && tree.IsFalling) return null;
            string[] trees = { "Trees/tree_pine_lg", "Trees/tree_pine_sm", "Trees/tree_decid_green", "Trees/tree_decid_orange", "Trees/tree_decid_red_gold" };
            return YardCozyArt.Load(trees[variant % trees.Length]);
        }
        if (kind == "stump") return YardCozyArt.Load(variant % 2 == 0 ? "Trees/stump_pine" : "Trees/stump_decid");
        if (kind == "bush")
        {
            if (bush != null && bush.IsBerry)
                return YardCozyArt.Load(source.sprite != null && source.sprite.name.Contains("Bare") ? "Foliage/bush_berry_picked" : "Foliage/bush_berry_full");
            return YardCozyArt.Load("Foliage/bush_green");
        }
        if (kind == "boulder") return YardCozyArt.Load("Foliage/rock_lg");
        if (kind == "stone") return YardCozyArt.Load(variant % 2 == 0 ? "Foliage/rock_md" : "Foliage/rock_sm");
        return null;
    }
}

public class YardCozyPondShimmer : MonoBehaviour
{
    SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void LateUpdate()
    {
        if (sr == null) return;
        int frame = Mathf.FloorToInt(Time.time / 0.25f) % 3;
        Sprite s = YardCozyArt.Enabled ? YardCozyArt.Load("Water/pond_shimmer_0" + (frame + 1)) : null;
        if (sr.sprite != s) sr.sprite = s;
        sr.enabled = s != null;
    }
}
