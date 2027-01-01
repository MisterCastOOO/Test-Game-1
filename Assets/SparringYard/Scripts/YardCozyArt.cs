using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Optional cozy low-res forest art (Resources/WorldCozy, 16 PPU).
// Visuals only: gameplay sprites stay on the original renderers, which are hidden,
// so sprite bounds used for collision, reach and sorting do not change.
public static partial class YardCozyArt
{
    public static bool Enabled
    {
        get { return YardTuning.Current != null && YardTuning.Current.cozyForestArt; }
    }

    // Phase 2 UI art (HUD, inventory, crafting, hotbar, containers). Needs Cozy Forest Art too.
    public static bool UiEnabled
    {
        get { return Enabled && YardTuning.Current.cozyUI; }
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

    static int sessionZoom;

    // Stepped pixel-perfect zoom, 3x..6x at 1080p. Remembered for the session.
    public static int Zoom
    {
        get
        {
            if (sessionZoom >= 3 && sessionZoom <= 6) return sessionZoom;
            int z = YardTuning.Current != null ? YardTuning.Current.cozyForestZoom : 4;
            return z >= 5 ? 5 : 4;
        }
    }

    public static void StepZoom(float wheel)
    {
        if (Mathf.Abs(wheel) < 0.01f) return;
        int next = Zoom + (wheel > 0f ? 1 : -1);
        sessionZoom = Mathf.Clamp(next, 3, 6);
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

    // Ground foliage overlays. Visual only, no colliders.
    // Old foliage names map to the cozy sprites listed for each.
    static readonly string[][] foliageSets =
    {
        new[] { "Foliage/Ground/grass_clump_small_01", "Foliage/Ground/grass_clump_small_02", "Foliage/Ground/grass_tuft_short_01" },
        new[] { "Foliage/Ground/grass_tuft_medium_01", "Foliage/Ground/grass_tuft_medium_02", "Foliage/Ground/grass_clump_wide_01", "Foliage/Ground/grass_clump_autumn_01" },
        new[] { "Foliage/Ground/grass_tuft_tall_01", "Foliage/Ground/grass_tuft_tall_02", "Foliage/Ground/grass_tuft_tall_autumn_01" },
        new[] { "Foliage/Ground/fern_01", "Foliage/Ground/fern_02", "Foliage/Ground/fern_autumn_01" },
        new[] { "Foliage/Ground/weed_01", "Foliage/Ground/weed_02", "Foliage/Ground/weed_autumn_01" },
        new[] { "Foliage/Ground/clover_patch_01", "Foliage/Ground/clover_patch_02" },
        new[] { "Foliage/flowers_01", "Foliage/flowers_02", "Foliage/flowers_03" },
        new[] { "Foliage/bush_green" }
    };

    public static void BuildFlowers(Transform ground, int seed, int cx, int cy, int size, float tile)
    {
        if (!Enabled || ground == null) return;
        int startX = cx * size;
        int startY = cy * size;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int gx = startX + x;
            int gy = startY + y;
            if (YardGrass.Variant(seed ^ 0x5f3759df, gx, gy, 7) != 0) continue;
            float wx = (cx * size - size * 0.5f + x + 0.5f) * tile;
            float wy = (cy * size - size * 0.5f + y + 0.5f) * tile;
            if (YardWorldGen.At(seed, wx / Mathf.Max(0.0001f, tile), wy / Mathf.Max(0.0001f, tile)).water >= 0.45f) continue;
            int setIndex = YardGrass.Variant(seed ^ 0x2545f491, gx, gy, foliageSets.Length);
            // Flowers and leafy bushes are less common than grass tufts.
            if (setIndex >= 6 && YardGrass.Variant(seed ^ 0x1234abcd, gx, gy, 2) == 0) setIndex = 1;
            string[] set = foliageSets[setIndex];
            string path = set[YardGrass.Variant(seed, gx, gy, set.Length)];
            Sprite sprite = Load(path);
            if (sprite == null) continue;
            var go = new GameObject("CozyFoliage");
            go.transform.SetParent(ground, false);
            go.transform.position = new Vector3(wx, wy - 0.3f * tile, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = YardFit.FootOrder(go.transform.position.y);
            YardCozySway sway = go.AddComponent<YardCozySway>();
            sway.Setup(path, sprite, YardGrass.Variant(seed ^ 0x6d2b79f5, gx, gy, 8) * 0.18f);
        }
    }

    // Bounds of the visible cozy sprite when one is drawn, otherwise the original renderer's bounds.
    public static Bounds VisibleBounds(SpriteRenderer source)
    {
        if (source == null) return new Bounds();
        if (Enabled)
        {
            Transform t = source.transform.Find("CozyVisual");
            SpriteRenderer v = t != null ? t.GetComponent<SpriteRenderer>() : null;
            if (v != null && v.enabled && v.sprite != null) return v.bounds;
        }
        return source.bounds;
    }

    public static void AttachProp(GameObject go, string kind)
    {
        if (!Enabled || go == null) return;
        YardCozyProp prop = go.GetComponent<YardCozyProp>();
        if (prop == null) prop = go.AddComponent<YardCozyProp>();
        prop.kind = kind;
    }

    // Lake and ocean shores on the dual grid, offset half a tile.
    // Bits: NW=8, NE=4, SW=2, SE=1. A set bit means that corner is water.
    public static void DecorateWater(Transform chunkRoot, int seed, Vector2 centerTiles, float sizeTiles, float tile)
    {
        if (!Enabled || chunkRoot == null) return;
        var shore = new Tile[16];
        bool any = false;
        for (int i = 0; i < 16; i++)
        {
            Sprite sprite = Load("Water/shore_dg_" + (i < 10 ? "0" : "") + i);
            if (sprite == null) continue;
            shore[i] = MakeTile(sprite);
            any = true;
        }
        if (!any) return;
        Sprite deep = Load("Water/water_deep");
        Sprite ocean = Load("Water/water_deep_ocean");
        Tile deepTile = deep != null ? MakeTile(deep) : null;
        Tile oceanTile = ocean != null ? MakeTile(ocean) : null;

        int size = Mathf.Max(1, Mathf.RoundToInt(sizeTiles));
        float originX = centerTiles.x - sizeTiles * 0.5f;
        float originY = centerTiles.y - sizeTiles * 0.5f;

        var go = new GameObject("CozyWater");
        go.transform.SetParent(chunkRoot, false);
        go.transform.position = new Vector3((originX - 0.5f) * tile, (originY - 0.5f) * tile, 0f);
        if (Mathf.Abs(tile - 1f) > 0.0001f) go.transform.localScale = new Vector3(tile, tile, 1f);
        Grid grid = go.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 1f);
        Tilemap map = go.AddComponent<Tilemap>();
        TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
        renderer.mode = TilemapRenderer.Mode.Chunk;
        renderer.sortingOrder = -18;
        map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);

        bool drew = false;
        for (int j = 0; j <= size; j++)
        for (int i = 0; i <= size; i++)
        {
            float x = originX + i;
            float y = originY + j;
            int mask = 0;
            if (Wet(seed, x - 0.5f, y + 0.5f)) mask |= 8;
            if (Wet(seed, x + 0.5f, y + 0.5f)) mask |= 4;
            if (Wet(seed, x - 0.5f, y - 0.5f)) mask |= 2;
            if (Wet(seed, x + 0.5f, y - 0.5f)) mask |= 1;
            if (mask == 0) continue;
            Tile chosen = shore[mask];
            if (mask == 15)
            {
                bool deepHere = YardWorldGen.At(seed, x, y).water >= 0.75f;
                if (deepHere && YardWorldBounds.IsDeepOceanBorder(new Vector2(x * tile, y * tile)) && oceanTile != null) chosen = oceanTile;
                else if (deepHere && deepTile != null) chosen = deepTile;
            }
            if (chosen == null) chosen = shore[mask] != null ? shore[mask] : shore[15];
            if (chosen == null) continue;
            map.SetTile(new Vector3Int(i, j, 0), chosen);
            drew = true;
        }

        WaterDecorations(chunkRoot, seed, centerTiles, sizeTiles, tile);

        // Hide the old water art only when the cozy shore set was drawn.
        if (!drew) return;
        foreach (YardWaterV2 water in chunkRoot.GetComponentsInChildren<YardWaterV2>(true))
        {
            foreach (SpriteRenderer sr in water.GetComponentsInChildren<SpriteRenderer>(true))
                sr.enabled = false;
        }
    }

    static bool Wet(int seed, float x, float y)
    {
        return YardWorldGen.At(seed, x, y).water >= 0.5f;
    }

    static Tile MakeTile(Sprite sprite)
    {
        Tile t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = sprite;
        t.color = Color.white;
        t.colliderType = Tile.ColliderType.None;
        return t;
    }

    public static string DropSprite(string id, string spritePath, int fill = -1)
    {
        if (id == "skin") return fill == 0 ? "Resources/waterskin_empty_pickup" : "Resources/waterskin_full_pickup";
        if (id == "arrow") return "Resources/arrow_flight";
        if (id == "flint") return "Resources/flint_pickup";
        if (id == "stone") return "Resources/stone_pickup";
        if (id == "twig") return "Resources/twigs";
        if (id == "stick") return spritePath != null && spritePath.Contains("FallenBranch") ? "Resources/fallen_branch" : "Resources/stick";
        if (id == "log") return "Resources/log";
        if (id == "firewood") return "Resources/firewood";
        if (id == "thatch") return "Resources/thatch";
        if (id == "berries") return "Resources/berries";
        return null;
    }

    public static Sprite Icon(string id)
    {
        if (!Enabled || string.IsNullOrEmpty(id)) return null;
        string name = null;
        if (id == "stone") name = "stone";
        else if (id == "flint") name = "flint";
        else if (id == "twig") name = "twig";
        else if (id == "stick") name = "stick";
        else if (id == "branch") name = "branch";
        else if (id == "log") name = "log";
        else if (id == "firewood") name = "firewood";
        else if (id == "thatch") name = "thatch";
        else if (id == "berries") name = "berries";
        else if (id == "driedberries" || id == "dried_berries") name = "dried_berries";
        else if (id == "rawmeat" || id == "raw_meat") name = "raw_meat";
        else if (id == "cookedmeat" || id == "cooked_meat") name = "cooked_meat";
        else if (id == "crudeAxe") name = "crude_axe";
        else if (id == "crudePick") name = "crude_pickaxe";
        else if (id == "hide") name = "hide";
        else if (id == "starter") name = "starter";
        else if (id == "skin") name = "waterskin";
        if (name != null) return Load("Items/" + name + "_icon");
        return Phase1Icon(id) ?? Phase3Icon(id);
    }

    // Pixel-perfect camera: exact 4x (or 5x) at 1080p, integer scale at other heights.
    public static void ApplyCamera(Camera cam, float tile)
    {
        if (cam == null) return;
        if (!Enabled) return;
        int zoom = Zoom;
        // The zoom step is the integer pixel scale at every resolution. Scaling it by
        // screen height and rounding made 4x and 5x both land on 3x at 720p.
        int scale = Mathf.Clamp(zoom, 3, 6);
        float size = Screen.height / (2f * 16f * scale);
        cam.orthographic = true;
        cam.orthographicSize = size;
        float pixel = 1f / (16f * scale);
        Vector3 p = cam.transform.position;
        p.x = Mathf.Round(p.x / pixel) * pixel;
        p.y = Mathf.Round(p.y / pixel) * pixel;
        cam.transform.position = p;
    }


public static void SpawnBurst(Vector3 position, bool pine, int order)
    {
        if (!Enabled) return;
        string prefix = pine ? "Trees/needle_burst_0" : "Trees/leaf_burst_0";
        var frames = new Sprite[3];
        int n = 0;
        for (int i = 1; i <= 3; i++)
        {
            frames[i - 1] = Load(prefix + i);
            if (frames[i - 1] != null) n++;
        }
        if (n == 0) return;
        var go = new GameObject("CozyLeafBurst");
        go.transform.position = position + new Vector3(0f, 1.2f, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingOrder = order;
        go.AddComponent<YardCozyBurst>().Setup(frames);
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
    YardBoulder boulder;
    YardTwig drop;
    YardStone pickup;
    YardCamp camp;
    YardChest chest;
    YardBuild build;
    string treeArt;
    bool burstDone;
    SpriteRenderer treeShadow;
    bool treeShadowChecked;
    Vector3 treeBase;

    void OnDestroy()
    {
        if (treeShadow != null) Destroy(treeShadow.gameObject);
    }

    void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        tree = GetComponent<YardTree>();
        bush = GetComponent<YardBush>();
        boulder = GetComponent<YardBoulder>();
        drop = GetComponent<YardTwig>();
        pickup = GetComponent<YardStone>();
        camp = GetComponent<YardCamp>();
        chest = GetComponent<YardChest>();
        build = GetComponent<YardBuild>();
    }

    void LateUpdate()
    {
        if (source == null) return;
        Sprite sprite = YardCozyArt.Enabled ? Pick() : null;
        if (kind == "tree")
        {
            if (!treeShadowChecked)
            {
                treeShadowChecked = true;
                treeBase = transform.position;
            }
            if (treeShadow == null && sprite != null && tree != null && !tree.IsFalling && !tree.Down &&
                !YardCozyArt.HasBakedTreeShadow(sprite))
                treeShadow = YardCozyArt.CreateTreeShadow(transform.parent, treeArt, sprite, treeBase);
            if (treeShadow != null)
                treeShadow.enabled = YardCozyArt.Enabled && tree != null && !tree.IsFalling && !tree.Down;
        }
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
        if (visual.sprite != null && (kind == "bush" || kind == "boulder" || kind == "camp" || kind == "rock"))
        {
            // Sort these props by the bottom of the cozy sprite so a player standing south draws in front.
            int order = YardFit.FootOrder(visual.bounds.min.y);
            source.sortingOrder = order;
            visual.sortingOrder = order;
        }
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
            if (treeArt == null)
            {
                string[] trees = { "tree_pine_lg", "tree_pine_sm", "tree_decid_green", "tree_decid_orange", "tree_decid_red_gold" };
                treeArt = trees[variant % trees.Length];
            }
            if (tree != null && tree.IsCleared) return null;
            if (tree != null && (tree.IsFalling || tree.Down))
            {
                if (!burstDone && tree.IsFalling)
                {
                    burstDone = true;
                    YardCozyArt.SpawnBurst(transform.position, treeArt.Contains("pine"), source.sortingOrder + 1);
                }
                if (tree.Down) return YardCozyArt.Load("Trees/fallen_log");
                int count = Mathf.Max(1, tree.FallFrameCount - 1);
                int step = Mathf.Clamp(Mathf.RoundToInt(tree.FallFrame * 5f / count) + 1, 1, 6);
                Sprite fall = YardCozyArt.Load("Trees/" + treeArt + "_fall_0" + step);
                if (fall != null) return fall;
                return null;
            }
            return YardCozyArt.Load("Trees/" + treeArt);
        }
        if (kind == "stump") return YardCozyArt.Load(variant % 2 == 0 ? "Trees/stump_pine" : "Trees/stump_decid");
        if (kind == "bush")
        {
            if (bush != null && bush.IsBerry)
                return YardCozyArt.Load(source.sprite != null && source.sprite.name.Contains("Bare") ? "Foliage/bush_berry_picked" : "Foliage/bush_berry_full");
            return YardCozyArt.Load("Foliage/bush_green");
        }
        if (kind == "boulder")
        {
            string size = variant % 3 == 0 ? "sm" : variant % 3 == 1 ? "md" : "lg";
            string stage = "";
            if (boulder != null && boulder.Dying) stage = "_depleted";
            else if (boulder != null && boulder.HitsLeft < Mathf.Max(1, YardTuning.Current.gathering.boulderHits)) stage = "_cracked";
            Sprite rock = YardCozyArt.Load("Resources/rock_node_" + size + stage);
            if (rock == null) rock = YardCozyArt.Load("Resources/rock_node_" + size);
            return rock;
        }
        if (kind == "stone") return YardCozyArt.Load("Resources/stone_pickup");
        if (kind == "flint") return YardCozyArt.Load("Resources/flint_pickup") ?? YardCozyArt.Load("Items/flint_pickup");
        if (kind == "stick") return YardCozyArt.Load("Resources/fallen_branch");
        if (kind == "drop" && drop != null)
        {
            string path = YardCozyArt.DropSprite(drop.ItemId, drop.SpritePath, drop.DroppedFill);
            return path == null ? null : YardCozyArt.Load(path);
        }
        if (kind == "camp" && camp != null)
        {
            if (camp.IsLit)
            {
                int frame = Mathf.FloorToInt(Time.time * 6f) % 4 + 1;
                return YardCozyArt.Load("Camp/campfire_lit_0" + frame);
            }
            return YardCozyArt.Load(camp.IsBurnt ? "Camp/campfire_burnt" : "Camp/campfire_fresh");
        }
        if (kind == "workbench") return YardCozyArt.Load("Camp/workbench");
        if (kind == "chest" && chest != null)
            return YardCozyArt.Load((chest.IsOpen || chest.AnimFrame > 0) ? "Camp/chest_open" : "Camp/chest_closed");
        if (kind == "campWall" && build != null) return YardCozyArt.Load(build.CozyWallPath());
        if (kind == "campDoor" && build != null) return YardCozyArt.Load(build.IsOpen ? "Camp/camp_door_open" : "Camp/camp_door_closed");
        if (kind == "campBed") return YardCozyArt.Load("Camp/camp_bed");
        if (kind == "campRoof") return YardCozyArt.Load("Camp/camp_roof_tile");
        if (kind == "deathBag") return YardCozyArt.Load("Resources/death_bag");
        if (kind == "arrowFlight") return YardCozyArt.Load("Resources/arrow_flight");
        if (kind == "dryingRack") return YardCozyArt.ExtraSprite("dryingRack");
        if (kind == "snare") return YardCozyArt.ExtraSprite("snare");
        if (kind == "caltrops") return YardCozyArt.ExtraSprite("caltrops");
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

public class YardCozySway : MonoBehaviour
{
    SpriteRenderer sr;
    Sprite rest;
    Sprite lean;
    float phase;

    public void Setup(string path, Sprite sprite, float phaseOffset)
    {
        sr = GetComponent<SpriteRenderer>();
        rest = sprite;
        phase = phaseOffset;
        Sprite a = YardCozyArt.Load(path + "_sway_01");
        Sprite b = YardCozyArt.Load(path + "_sway_02");
        if (a != null) rest = a;
        lean = b;
    }

    void LateUpdate()
    {
        if (sr == null) return;
        if (!YardCozyArt.Enabled)
        {
            sr.enabled = false;
            return;
        }
        sr.enabled = true;
        if (lean == null) return;
        // Two frames: rest, then lean. 180 ms per frame.
        bool leaning = Mathf.FloorToInt((Time.time + phase) / 0.18f) % 2 == 1;
        Sprite next = leaning ? lean : rest;
        if (sr.sprite != next) sr.sprite = next;
    }
}

public class YardCozyBurst : MonoBehaviour
{
    SpriteRenderer sr;
    Sprite[] frames;
    float age;

    public void Setup(Sprite[] set)
    {
        sr = GetComponent<SpriteRenderer>();
        frames = set;
    }

    void Update()
    {
        if (sr == null || frames == null) return;
        age += Time.deltaTime;
        int i = Mathf.FloorToInt(age / 0.08f);
        if (i >= frames.Length) { Destroy(gameObject); return; }
        if (frames[i] != null) sr.sprite = frames[i];
    }
}
