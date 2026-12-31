using System.Collections.Generic;
using UnityEngine;

// Deterministic forest scatter generator for world chunks.
// Driven by YardChunks per chunk coordinate (cx, cy) and worldSeed.
public static class YardScatter
{
    public struct PlannedItem
    {
        public string name;
        public string kind;
        public int spawnId;
        public Vector2 worldPos;
        public float height;
    }

    static Sprite treeSprite;
    static Sprite stoneSprite;
    static Sprite bushSprite;
    static Sprite boulderSprite;
    static Sprite flintSprite;
    static Sprite stumpSprite;
    static bool spritesLoaded;

    public static void EnsureSprites()
    {
        if (spritesLoaded && treeSprite != null && stoneSprite != null && bushSprite != null && boulderSprite != null && flintSprite != null)
            return;
        spritesLoaded = true;
        treeSprite = Resources.Load<Sprite>("World/PineStand");
        if (treeSprite == null) treeSprite = Resources.Load<Sprite>("World/Tree");
        if (treeSprite == null) treeSprite = Block(new Color(0.48f, 0.29f, 0.16f, 1f), 32, 96);

        stoneSprite = Resources.Load<Sprite>("Items/Stone");
        if (stoneSprite == null) stoneSprite = Circle(new Color(0.60f, 0.62f, 0.64f, 1f), 32);

        bushSprite = Resources.Load<Sprite>("World/Bush");
        if (bushSprite == null) bushSprite = Block(new Color(0.32f, 0.55f, 0.24f, 1f), 48, 40);

        boulderSprite = Resources.Load<Sprite>("World/Boulder");
        if (boulderSprite == null) boulderSprite = Block(new Color(0.55f, 0.56f, 0.58f, 1f), 40, 28);

        flintSprite = Resources.Load<Sprite>("Items/Flint");
        if (flintSprite == null) flintSprite = stoneSprite;

        stumpSprite = Resources.Load<Sprite>("World/PineStump");
    }

    // Deterministic 32-bit seed from world seed and integer chunk coordinates (including negatives).
    public static int ChunkSeed(int worldSeed, int cx, int cy)
    {
        unchecked
        {
            uint h = (uint)worldSeed;
            h ^= (uint)cx * 0x9E3779B1u;
            h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
            h ^= (uint)cy * 0xC2B2AE35u;
            h = (h ^ (h >> 13)) * 0x27D4EB2Fu;
            h ^= h >> 16;
            return (int)(h & 0x7FFFFFFFu);
        }
    }

    public static List<PlannedItem> PlanChunk(int worldSeed, int cx, int cy, float chunkWorld, float tile)
    {
        var items = new List<PlannedItem>(160);
        var rng = new System.Random(ChunkSeed(worldSeed, cx, cy));
        var taken = new List<Vector4>(160);

        Vector2 center = new Vector2(cx * chunkWorld, cy * chunkWorld);
        float half = chunkWorld * 0.5f;
        float minX = center.x - half;
        float maxX = center.x + half;
        float minY = center.y - half;
        float maxY = center.y + half;
        bool clearOrigin = (cx == 0 && cy == 0);

        int treeId = 0;
        int boulderId = 0;
        int bushId = 0;
        int pickupId = 0;

        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Tree", "tree", tile * 6.3f, 3.4f, 0.85f, 1.15f, 0.3125f, ref treeId);
        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Boulder", "boulder", tile * 0.95f, 5.4f, 1.05f, 0.85f, 1f, ref boulderId);
        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Bush", "bush", tile * 1.05f, 3.8f, 0.9f, 0.7f, 0.8f, ref bushId);
        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Stone", "stone", tile * 0.42f, 3.1f, 0.8f, 0.45f, 0.72f, ref pickupId);
        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Flint", "flint", tile * 0.36f, 4.6f, 1f, 0.4f, 0.55f, ref pickupId);

        return items;
    }

    static void Fill(
        List<PlannedItem> items,
        System.Random rng,
        List<Vector4> taken,
        float chunkMinX,
        float chunkMaxX,
        float chunkMinY,
        float chunkMaxY,
        float tile,
        bool clearOrigin,
        string name,
        string kind,
        float height,
        float spacing,
        float jitter,
        float radius,
        float chance,
        ref int nextId)
    {
        float clear = tile * 3.3f;
        // Small inset keeps chunk borders blending seamlessly without empty corridors between chunks.
        float inset = tile * 0.55f;
        float step = Mathf.Max(tile, spacing * tile);
        float minX = chunkMinX + inset;
        float maxX = chunkMaxX - inset;
        float minY = chunkMinY + inset;
        float maxY = chunkMaxY - inset;
        if (maxX <= minX || maxY <= minY) return;

        for (float y = minY; y <= maxY + 0.01f; y += step)
        {
            for (float x = minX; x <= maxX + 0.01f; x += step)
            {
                if (rng.NextDouble() > chance) continue;
                float jx = ((float)rng.NextDouble() * 2f - 1f) * jitter * tile;
                float jy = ((float)rng.NextDouble() * 2f - 1f) * jitter * tile;
                var p = new Vector2(
                    Mathf.Clamp(x + jx, minX, maxX),
                    Mathf.Clamp(y + jy, minY, maxY));
                // Only clear the starting yard around (0, 0) in the origin chunk.
                if (clearOrigin && p.magnitude < clear) continue;
                float need = radius * tile;
                bool blocked = false;
                for (int i = 0; i < taken.Count; i++)
                {
                    var spot = taken[i];
                    float dx = spot.x - p.x;
                    float dy = spot.y - p.y;
                    float minD = spot.z + need;
                    if (dx * dx + dy * dy < minD * minD)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;
                items.Add(new PlannedItem
                {
                    name = name,
                    kind = kind,
                    spawnId = nextId++,
                    worldPos = p,
                    height = height
                });
                taken.Add(new Vector4(p.x, p.y, need, 0f));
            }
        }
    }

    public static GameObject SpawnPlanned(PlannedItem item, Transform parent, out SpriteRenderer sr)
    {
        EnsureSprites();
        Sprite sprite = SpriteForKind(item.kind);
        var go = new GameObject(item.name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(item.worldPos.x, item.worldPos.y, 0f);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (sprite != null)
        {
            float world = sprite.rect.height / Mathf.Max(1f, sprite.pixelsPerUnit);
            float s = item.height / Mathf.Max(0.0001f, world);
            go.transform.localScale = new Vector3(s, s, 1f);
            sr.sortingOrder = YardFit.FootOrder(sr.bounds.min.y);
        }
        if (item.kind == "stone" || item.kind == "flint")
        {
            var pickup = go.AddComponent<YardStone>();
            pickup.itemId = item.kind == "flint" ? "flint" : "stone";
        }
        else if (item.kind == "bush") go.AddComponent<YardBush>();
        else if (item.kind == "boulder") go.AddComponent<YardBoulder>();
        else go.AddComponent<YardTree>();
        return go;
    }

    public static YardStump SpawnStumpAt(Vector3 worldPos, Transform parent, float tile)
    {
        EnsureSprites();
        if (stumpSprite == null) return null;
        var go = new GameObject("Stump");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = stumpSprite;
        float world = stumpSprite.rect.height / Mathf.Max(1f, stumpSprite.pixelsPerUnit);
        float s = (tile * 0.82f) / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        return go.AddComponent<YardStump>();
    }

    static Sprite SpriteForKind(string kind)
    {
        if (kind == "tree") return treeSprite;
        if (kind == "boulder") return boulderSprite;
        if (kind == "bush") return bushSprite;
        if (kind == "flint") return flintSprite;
        return stoneSprite;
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
        float r = size * 0.45f;
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                pixels[y * size + x] = dx * dx + dy * dy <= r * r ? color : Color.clear;
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0f), 64f);
    }
}
