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
    static Sprite branchSprite;
    static bool branchNativeScale;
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

        branchSprite = Resources.Load<Sprite>("World/FallenBranch");
        branchNativeScale = branchSprite != null;
        if (branchSprite == null) branchSprite = Resources.Load<Sprite>("Items/Stick");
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
        Fill(items, rng, taken, minX, maxX, minY, maxY, tile, clearOrigin, "Branch", "stick", tile * 0.65f, 4.2f, 1f, 0.4f, 0.7f, ref pickupId);

        return items;
    }

    public static List<PlannedItem> PlanChunk(int worldSeed, int cx, int cy, float chunkWorld, float tile, bool biomes)
    {
        if (!biomes) return PlanChunk(worldSeed, cx, cy, chunkWorld, tile);
        var items = new List<PlannedItem>(180);
        var taken = new List<Vector4>(180);
        YardTuning.BiomeGroup t = YardTuning.Current.biomes ?? new YardTuning.BiomeGroup();

        if (cx == 0 && cy == 0)
            AddStartingResources(items, taken, worldSeed, tile);

        float deepTrees = Mathf.Max(1f, t.deepWoodsTrees);
        float hillRocks = Mathf.Max(1f, t.hillsRocks);
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Tree", "tree", 6.3f, 3.4f, 1.15f, 0.3125f,
            1f, deepTrees, Mathf.Max(0f, t.plainsTrees), Mathf.Max(0f, t.hillsTrees));
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Boulder", "boulder", 0.95f, 5.4f, 0.85f, 1f,
            1f, 0.55f, 0.15f, hillRocks);
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Bush", "bush", 1.05f, 3.8f, 0.7f, 0.8f,
            1f, 1.1f, 0.4f, 0.3f);
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Stone", "stone", 0.42f, 3.1f, 0.45f, 0.72f,
            1f, 0.6f, 0.5f, hillRocks);
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Flint", "flint", 0.36f, 4.6f, 0.4f, 0.55f,
            1f, 0.6f, 0.65f, hillRocks);
        BiomeFill(items, taken, worldSeed, cx, cy, chunkWorld, tile, "Branch", "stick", 0.65f, 4.2f, 0.4f, 0.7f,
            1f, 1.3f, 0.25f, 0.35f);
        return items;
    }

    // A small, deterministic supply near every starting clearing keeps the first day playable.
    static void AddStartingResources(List<PlannedItem> items, List<Vector4> taken, int seed, float tile)
    {
        var rng = new System.Random(ChunkSeed(seed ^ 0x51A7, 0, 0));
        string[] kinds = { "tree", "bush", "boulder", "stone", "flint", "tree", "bush", "stone" };
        string[] names = { "Tree", "Bush", "Boulder", "Stone", "Flint", "Tree", "Bush", "Stone" };
        float[] heights = { 6.3f, 1.05f, 0.95f, 0.42f, 0.36f, 6.3f, 1.05f, 0.42f };
        float[] radii = { 1.15f, 0.7f, 0.85f, 0.45f, 0.4f, 1.15f, 0.7f, 0.45f };
        int trees = 0, bushes = 0, boulders = 0, pickups = 0;
        // Mirror the arrangement by seed, while keeping it north or south of the chest and dummy.
        float rotate = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int i = 0; i < kinds.Length; i++)
        {
            float angle = rotate + i * Mathf.PI * 2f / kinds.Length;
            float distance = 5.2f + (float)rng.NextDouble() * 1.2f;
            var p = new Vector2(Mathf.Cos(angle) * distance * tile, Mathf.Sin(angle) * distance * tile);
            int id;
            string kind = kinds[i];
            if (kind == "tree") id = trees++;
            else if (kind == "bush") id = bushes++;
            else if (kind == "boulder") id = boulders++;
            else id = pickups++;
            items.Add(new PlannedItem { name = names[i], kind = kind, spawnId = id, worldPos = p, height = heights[i] * tile });
            taken.Add(new Vector4(p.x, p.y, radii[i] * tile, 0f));
        }
    }

    static void BiomeFill(List<PlannedItem> items, List<Vector4> taken, int seed, int cx, int cy,
        float chunkWorld, float tile, string name, string kind, float height, float spacing, float radius,
        float chance, float forest, float deep, float plains, float hills)
    {
        int id = 0;
        for (int i = 0; i < items.Count; i++)
        {
            string k = items[i].kind;
            bool pickup = (kind == "stone" || kind == "flint" || kind == "stick") && (k == "stone" || k == "flint" || k == "stick");
            if (k == kind || pickup) id = Mathf.Max(id, items[i].spawnId + 1);
        }

        int salt = kind == "tree" ? 101 : kind == "boulder" ? 102 : kind == "bush" ? 103 : kind == "stone" ? 104 : kind == "flint" ? 105 : 106;
        var rng = new System.Random(ChunkSeed(unchecked(seed + salt * 7919), cx, cy));
        float most = Mathf.Max(0.01f, Mathf.Max(Mathf.Max(forest, deep), Mathf.Max(plains, hills)));
        // A uniform candidate grid avoids seams; biome weights change the chance at each position.
        float maxChance = Mathf.Min(1f, chance * most);
        float step = Mathf.Max(0.8f, spacing / Mathf.Sqrt(Mathf.Max(1f, chance * most / maxChance)));
        int cells = Mathf.Max(1, Mathf.RoundToInt(chunkWorld / tile / step));
        float cell = chunkWorld / cells;
        float expected = chance * most * (cell / tile) * (cell / tile) / (spacing * spacing);
        float minX = cx * chunkWorld - chunkWorld * 0.5f;
        float minY = cy * chunkWorld - chunkWorld * 0.5f;

        for (int y = 0; y < cells; y++)
        {
            for (int x = 0; x < cells; x++)
            {
                float roll = (float)rng.NextDouble();
                float px = minX + (x + 0.08f + 0.84f * (float)rng.NextDouble()) * cell;
                float py = minY + (y + 0.08f + 0.84f * (float)rng.NextDouble()) * cell;
                if (cx == 0 && cy == 0 && (px * px + py * py < tile * tile * 3.3f * 3.3f)) continue;
                YardWorldGen.Sample biome = YardWorldGen.At(seed, px / tile, py / tile);
                if (biome.water > 0.05f || biome.shore > 0.55f) continue;
                float density = biome.Weight(forest, deep, plains, hills);
                float localChance = Mathf.Clamp01(expected * density / most);
                if (roll >= localChance) continue;
                float need = radius * tile;
                bool blocked = false;
                for (int i = 0; i < taken.Count; i++)
                {
                    Vector4 spot = taken[i];
                    float dx = spot.x - px;
                    float dy = spot.y - py;
                    float minD = spot.z + need;
                    if (dx * dx + dy * dy < minD * minD) { blocked = true; break; }
                }
                if (blocked) continue;
                items.Add(new PlannedItem
                {
                    name = name, kind = kind, spawnId = id++,
                    worldPos = new Vector2(px, py), height = height * tile
                });
                taken.Add(new Vector4(px, py, need, 0f));
            }
        }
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
                if (clearOrigin && (p.magnitude < clear)) continue;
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

    // Filtering at spawn time preserves the IDs of every other generated object.
    public static bool InStartingTreeClearance(Vector2 pos, float tile)
    {
        YardTuning tune = YardTuning.Current;
        YardTuning.QaFixesGroup q = tune.qaFixes;
        tile = Mathf.Max(0.0001f, tile);
        Vector2 p = pos / tile;
        if (CoversStartingPoint(p, Vector2.zero, q)) return true;
        if (CoversStartingPoint(p, q.startingChestPositionTiles, q)) return true;
        if (CoversStartingPoint(p, tune.durability.workbenchOffsetTiles, q)) return true;
        // Clear every selectable starting area so the world doesn't depend on loading order.
        foreach (YardCharacterData.SpawnAreaDef area in YardCharacterData.SpawnAreas)
            if (CoversStartingPoint(p, area.offsetTiles, q)) return true;
        return false;
    }

    static bool CoversStartingPoint(Vector2 tree, Vector2 target, YardTuning.QaFixesGroup q)
    {
        Vector2 d = tree - target;
        if (d.sqrMagnitude < q.startingTreeClearRadiusTiles * q.startingTreeClearRadiusTiles) return true;
        // Tall foliage extends upward from a tree rooted below the target.
        return d.y < 0f && -d.y < q.startingTreeFoliageHeightTiles &&
            Mathf.Abs(d.x) < q.startingTreeFoliageHalfWidthTiles;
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
            go.transform.localScale = (item.kind == "stick" && branchNativeScale) ? Vector3.one : new Vector3(s, s, 1f);
            sr.sortingOrder = YardFit.FootOrder(sr.bounds.min.y);
        }
        if (item.kind == "stone" || item.kind == "flint" || item.kind == "stick")
        {
            var pickup = go.AddComponent<YardStone>();
            pickup.itemId = item.kind;
        }
        else if (item.kind == "bush")
        {
            go.transform.localScale = Vector3.one;
            YardBush bushComp = go.AddComponent<YardBush>();
            int hx = Mathf.RoundToInt(go.transform.position.x * 100f);
            int hy = Mathf.RoundToInt(go.transform.position.y * 100f);
            unchecked
            {
                int bh = (hx * 73856093) ^ (hy * 19349663) ^ ((YardChunks.Current != null ? YardChunks.Current.WorldSeed : 0) * 83492791);
                if (bh < 0) bh = -bh;
                if (bh % 3 == 0) bushComp.MakeBerry();
            }
        }
        else if (item.kind == "boulder") go.AddComponent<YardBoulder>();
        else go.AddComponent<YardTree>();
        YardCozyArt.AttachProp(go, item.kind);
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
        YardStump stump = go.AddComponent<YardStump>();
        YardCozyArt.AttachProp(go, "stump");
        return stump;
    }

    static Sprite SpriteForKind(string kind)
    {
        if (kind == "tree") return treeSprite;
        if (kind == "boulder") return boulderSprite;
        if (kind == "bush") return bushSprite;
        if (kind == "flint") return flintSprite;
        if (kind == "stick") return branchSprite;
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
