using UnityEngine;
using UnityEngine.Tilemaps;

// One batched tilemap per chunk. Shared tiles are loaded once and the ground is
// written only when its chunk loads.
public static class YardGrass
{
    static TileBase[] tiles;
    static Vector3Int[] positions;
    static TileBase[] cells;
    static Material material;
    static int cachedSize;
    static bool missingAll;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        // Enter Play Mode can keep static fields when domain reload is disabled.
        if (tiles != null)
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] != null) Object.Destroy(tiles[i]);
        tiles = null;
        positions = null;
        cells = null;
        material = null;
        missingAll = false;
    }

    static void EnsureTiles()
    {
        if (missingAll) return;
        if (tiles != null && tiles.Length > 0)
        {
            bool alive = true;
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] == null) { alive = false; break; }
            if (alive)
            {
                EnsureMaterial();
                return;
            }
        }

        if (tiles != null)
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] != null) Object.Destroy(tiles[i]);

        Sprite[] cozy = YardCozyArt.GrassSprites();
        var loaded = new Sprite[8];
        int count = 0;
        for (int i = 0; i < 8; i++)
        {
            string path = "World/GrassV3/grass_base_0" + (i + 1);
            Sprite sprite = cozy != null ? cozy[i % cozy.Length] : Resources.Load<Sprite>(path);
            if (sprite != null) loaded[count++] = sprite;
            else Debug.LogWarning("Missing grass sprite: Resources/" + path);
        }
        missingAll = count == 0;
        tiles = new TileBase[count];
        for (int i = 0; i < count; i++)
        {
            Tile t = ScriptableObject.CreateInstance<Tile>();
            t.name = loaded[i].name;
            t.sprite = loaded[i];
            t.color = Color.white;
            t.colliderType = Tile.ColliderType.None;
            tiles[i] = t;
        }
        EnsureMaterial();
    }

    static void EnsureMaterial()
    {
        if (material != null) return;
        // Borrow the same default material the previous SpriteRenderer ground used.
        var temp = new GameObject("GrassMaterial");
        SpriteRenderer sprite = temp.AddComponent<SpriteRenderer>();
        material = sprite.sharedMaterial;
        Object.Destroy(temp);
    }

    static uint Mix(uint h)
    {
        unchecked
        {
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }
    }

    public static int Variant(int seed, int x, int y, int count)
    {
        unchecked
        {
            uint h = Mix((uint)seed ^ 0x9e3779b9u);
            h = Mix(h ^ Mix((uint)x + 0x85ebca6bu));
            h = Mix(h ^ Mix((uint)y + 0xc2b2ae35u));
            return (int)(h % (uint)count);
        }
    }

    public static Renderer Build(Transform parent, int seed, int cx, int cy, int size, float tile)
    {
        EnsureTiles();
        var go = new GameObject("Ground");
        go.transform.SetParent(parent, false);

        if (tiles.Length == 0)
        {
            // Only used if every approved grass sprite is missing.
            go.transform.position = new Vector3(cx * size * tile, cy * size * tile, 0f);
            var fallback = go.AddComponent<SpriteRenderer>();
            fallback.sprite = YardEnter.GetGrassSprite();
            fallback.drawMode = SpriteDrawMode.Tiled;
            fallback.size = new Vector2(size * tile, size * tile);
            fallback.sortingOrder = -20;
            return fallback;
        }

        float half = size * 0.5f;
        go.transform.position = new Vector3((cx * size - half) * tile, (cy * size - half) * tile, 0f);
        Grid grid = go.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 1f);
        if (Mathf.Abs(tile - 1f) > 0.0001f)
            go.transform.localScale = new Vector3(tile, tile, 1f);

        Tilemap map = go.AddComponent<Tilemap>();
        TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
        renderer.mode = TilemapRenderer.Mode.Chunk;
        renderer.sortingOrder = -20;
        if (material != null) renderer.sharedMaterial = material;
        map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);

        int count = size * size;
        if (positions == null || cells == null || cachedSize != size)
        {
            positions = new Vector3Int[count];
            cells = new TileBase[count];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    positions[y * size + x] = new Vector3Int(x, y, 0);
            cachedSize = size;
        }

        // Global cell coordinates keep the pattern stable across chunk borders and reloads.
        int startX = cx * size;
        int startY = cy * size;
        int variants = tiles.Length;
        for (int y = 0; y < size; y++)
        {
            int row = y * size;
            for (int x = 0; x < size; x++)
                cells[row + x] = tiles[Variant(seed, startX + x, startY + y, variants)];
        }
        map.SetTiles(positions, cells);
        return renderer;
    }

}
