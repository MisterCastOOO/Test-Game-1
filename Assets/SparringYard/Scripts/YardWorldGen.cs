using System;
using System.Globalization;
using UnityEngine;

// Pure function of the seed and world position, so neighboring chunks and any
// loading order give the same biomes.
public static partial class YardWorldGen
{
    public const int LegacyGenerator = 0;
    public const int BiomeGenerator = 1;
    public const int LegacySeed = 41;

    public enum Biome { Forest, DeepWoods, Plains, Hills, Water }

    public struct Sample
    {
        public float forest;
        public float deep;
        public float plains;
        public float hills;
        public float water;
        public float shore;

        public float Weight(float f, float d, float p, float h)
        {
            return forest * f + deep * d + plains * p + hills * h;
        }

        public Biome Dominant
        {
            get
            {
                Biome b = Biome.Forest;
                float best = forest;
                if (deep > best) { best = deep; b = Biome.DeepWoods; }
                if (plains > best) { best = plains; b = Biome.Plains; }
                if (hills > best) { best = hills; b = Biome.Hills; }
                if (water > best) { b = Biome.Water; }
                return b;
            }
        }
    }

    static YardTuning.BiomeGroup Tuning
    {
        get { return YardTuning.Current.biomes ?? fallback; }
    }
    static readonly YardTuning.BiomeGroup fallback = new YardTuning.BiomeGroup();

    public static bool TryParseSeed(string text, out int seed)
    {
        seed = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed)) return true;
        // FNV-1a over UTF-16 code units is stable across platforms and sessions.
        uint h = 2166136261u;
        unchecked
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                h = (h ^ (byte)(c & 0xff)) * 16777619u;
                h = (h ^ (byte)(c >> 8)) * 16777619u;
            }
        }
        seed = (int)(h % 999999999u) + 1;
        return true;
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

    static float Lattice(int seed, int x, int y, int salt)
    {
        unchecked
        {
            uint h = Mix((uint)seed ^ Mix((uint)salt + 0x9e3779b9u));
            h = Mix(h ^ (uint)x * 0x85ebca6bu);
            h = Mix(h ^ (uint)y * 0xc2b2ae35u);
            return (h & 0x00ffffffu) / 16777215f;
        }
    }

    static float Smooth(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float Noise(int seed, float x, float y, int salt)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float u = fx * fx * (3f - 2f * fx);
        float v = fy * fy * (3f - 2f * fy);
        float a = Lattice(seed, ix, iy, salt);
        float b = Lattice(seed, ix + 1, iy, salt);
        float c = Lattice(seed, ix, iy + 1, salt);
        float d = Lattice(seed, ix + 1, iy + 1, salt);
        float top = a + (b - a) * u;
        float bottom = c + (d - c) * u;
        return top + (bottom - top) * v;
    }

    // Two octaves, stretched a little because averaged noise clusters near 0.5.
    static float Field(int seed, float x, float y, int salt)
    {
        float n = Noise(seed, x, y, salt) * 0.72f
            + Noise(seed, x * 2.07f + 17.3f, y * 2.07f - 9.1f, salt + 1) * 0.28f;
        return Mathf.Clamp01(0.5f + (n - 0.5f) * 1.45f);
    }

    static float RouteDistance(float along, float across, int seed, int salt, float spacing)
    {
        float shift = (Noise(seed, along / 45f, 0.37f, salt) - 0.5f) * spacing * 0.16f;
        float origin = (Noise(seed, 0f, 0.37f, salt) - 0.5f) * spacing * 0.16f;
        float v = across - (shift - origin);
        float nearest = Mathf.Floor(v / spacing + 0.5f) * spacing;
        return Mathf.Abs(v - nearest);
    }

    public static Sample At(int seed, float x, float y)
    {
        return YardWorldBounds.ApplyOcean(LandAt(seed, x, y), x, y);
    }

    static Sample LandAt(int seed, float x, float y)
    {
        YardTuning.BiomeGroup t = Tuning;
        float scale = Mathf.Max(8f, t.biomeSizeTiles);
        float nx = x / scale;
        float ny = y / scale;
        float elevation = Field(seed, nx, ny, 11);
        float moisture = Field(seed, nx * 0.91f + 31.7f, ny * 0.91f - 12.4f, 23);

        float waterLevel = Mathf.Clamp(t.waterLevel, 0.05f, 0.7f);
        float lakes = 1f - Smooth(waterLevel - 0.035f, waterLevel + 0.015f, elevation);
        float lakeShore = 1f - Smooth(waterLevel, waterLevel + 0.045f, elevation);

        float riverNoise = Field(seed, nx * 0.8f - 44.2f, ny * 0.8f + 8.6f, 37);
        float riverMask = Smooth(0.50f, 0.64f, Noise(seed, nx * 0.65f, ny * 0.65f, 41));
        float riverDistance = Mathf.Abs(riverNoise - 0.5f);
        float riverWidth = 0.035f * riverMask;
        float rivers = riverMask > 0.01f ? riverMask * (1f - Smooth(riverWidth * 0.65f, riverWidth + 0.001f, riverDistance)) : 0f;
        float riverShore = riverMask > 0.01f ? 1f - Smooth(riverWidth, riverWidth + 0.025f * riverMask + 0.001f, riverDistance) : 0f;

        float water = Mathf.Max(lakes, rivers);
        float shore = Mathf.Max(lakeShore, riverShore);

        // Connected dry routes pass through the starting area and keep every region reachable.
        float spacing = Mathf.Max(24f, t.landRouteSpacingTiles);
        // Bend the dry crossings so they look like natural strips of land.
        float warp = Mathf.Min(12f, spacing * 0.18f);
        float rx = x + warp * 2f * (Noise(seed, x / 32f, y / 32f, 61) - Noise(seed, 0f, 0f, 61));
        float ry = y + warp * 2f * (Noise(seed, x / 32f + 8.2f, y / 32f - 3.7f, 67) - Noise(seed, 8.2f, -3.7f, 67));
        float route = Mathf.Min(
            RouteDistance(rx, ry, seed, 53, spacing),
            RouteDistance(ry, rx, seed, 59, spacing));
        route /= 1f + 0.6f * Noise(seed, x / 18f, y / 18f, 71);
        float half = Mathf.Max(1.5f, t.landRouteWidthTiles * 0.5f);
        water *= Smooth(half, half + 1.5f, route);
        shore *= Smooth(half - 0.5f, half + 1.5f, route);

        float start = Mathf.Max(4f, t.startingAreaRadiusTiles);
        float outside = Smooth(start, start + Mathf.Max(1f, t.startingBlendTiles), Mathf.Sqrt(x * x + y * y));
        water *= outside;
        shore *= outside;

        float hillLevel = Mathf.Clamp(t.hillLevel, 0.4f, 0.9f);
        float hills = Smooth(hillLevel - 0.06f, hillLevel + 0.06f, elevation);
        float plains = 1f - Smooth(0.35f, 0.45f, moisture);
        float deep = Smooth(0.55f, 0.65f, moisture);
        float forest = Mathf.Max(0f, 1f - plains - deep);

        var s = new Sample();
        float land = 1f - water;
        s.forest = forest * (1f - hills) * land;
        s.deep = deep * (1f - hills) * land;
        s.plains = plains * (1f - hills) * land;
        s.hills = hills * land;
        s.water = water;
        s.shore = Mathf.Max(0f, shore - water);

        if (outside < 1f)
        {
            // Water and shore already fade out near the start.
            float target = 1f - outside;
            s.forest = s.forest * outside + target * (1f - water);
            s.deep *= outside;
            s.plains *= outside;
            s.hills *= outside;
        }
        return s;
    }

    public static bool IsVisibleWater(int seed, Vector2 world, float tile, float threshold)
    {
        float t = Mathf.Max(0.0001f, tile);
        return At(seed, world.x / t, world.y / t).water >= threshold;
    }

    public static bool IsDeepWater(int seed, Vector2 world, float tile)
    {
        float t = Mathf.Max(0.0001f, tile);
        float tx = world.x / t, ty = world.y / t;
        if (At(seed, tx, ty).water < 0.75f) return false;
        // Only inland bridges are walkable. Never bridge the ocean border.
        if (YardTuning.ForestOnly.worldPlacement && YardChunks.Current != null && YardChunks.Current.UsesBiomes &&
            YardChunks.Current.WorldSeed == seed &&
            PlacementInside(tx, ty, 0f) && GetPlan(seed).IsOnRoad(tx, ty, 0.15f))
            return false;
        return true;
    }

    // Transparent overlay above the existing grass. Colors are mixed with alpha,
    // so the original grass texture remains visible on land.
    public static Color GroundColor(Sample s)
    {
        Color deep = new Color(0.05f, 0.20f, 0.06f, 0.43f);
        Color plains = new Color(0.67f, 0.69f, 0.25f, 0.32f);
        Color hills = new Color(0.48f, 0.43f, 0.34f, 0.68f);
        Color shore = new Color(0.72f, 0.65f, 0.43f, 0.78f);
        Color shallow = new Color(0.22f, 0.49f, 0.58f, 0.93f);
        Color deepWater = new Color(0.12f, 0.32f, 0.52f, 1f);
        Color water = MixColor(shallow, deepWater, Smooth(0.55f, 1f, s.water));

        float r = 0f, g = 0f, b = 0f, a = 0f;
        Add(deep, s.deep, ref r, ref g, ref b, ref a);
        Add(plains, s.plains, ref r, ref g, ref b, ref a);
        Add(hills, s.hills, ref r, ref g, ref b, ref a);
        // Water and muddy banks are rendered per-chunk by YardWaterV2 (sortingOrder -18).
        if (a <= 0.0001f) return Color.clear;
        return new Color(r / a, g / a, b / a, Mathf.Clamp01(a));
    }

    static void Add(Color c, float w, ref float r, ref float g, ref float b, ref float a)
    {
        float k = c.a * w;
        r += c.r * k;
        g += c.g * k;
        b += c.b * k;
        a += k;
    }

    static Color MixColor(Color a, Color b, float t)
    {
        return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t,
            a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
    }

    static Sample MixSample(Sample a, Sample b, float t)
    {
        return new Sample
        {
            forest = a.forest + (b.forest - a.forest) * t,
            deep = a.deep + (b.deep - a.deep) * t,
            plains = a.plains + (b.plains - a.plains) * t,
            hills = a.hills + (b.hills - a.hills) * t,
            water = a.water + (b.water - a.water) * t,
            shore = a.shore + (b.shore - a.shore) * t
        };
    }

    public static SpriteRenderer MakeGround(Transform parent, int seed, Vector2 centerTiles, float sizeTiles, float tile,
        out Texture2D texture, out Sprite sprite)
    {
        int cells = Mathf.Max(1, Mathf.RoundToInt(sizeTiles));
        // Integer world-aligned samples make adjacent chunks share their border values.
        int n = cells + 1;
        var grid = new Sample[n * n];
        float minX = centerTiles.x - sizeTiles * 0.5f;
        float minY = centerTiles.y - sizeTiles * 0.5f;
        float step = sizeTiles / cells;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                grid[y * n + x] = At(seed, minX + x * step, minY + y * step);

        const int pixelsPerCell = 2;
        int size = cells * pixelsPerCell;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float fy = (y + 0.5f) / pixelsPerCell;
            int iy = (int)fy;
            float ty = fy - iy;
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / pixelsPerCell;
                int ix = (int)fx;
                float tx = fx - ix;
                Sample bottom = MixSample(grid[iy * n + ix], grid[iy * n + ix + 1], tx);
                Sample top = MixSample(grid[(iy + 1) * n + ix], grid[(iy + 1) * n + ix + 1], tx);
                pixels[y * size + x] = GroundColor(MixSample(bottom, top, ty));
            }
        }

        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(pixels);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            size / (sizeTiles * tile), 0, SpriteMeshType.FullRect);
        var go = new GameObject("BiomeGround");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(centerTiles.x * tile, centerTiles.y * tile, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = -19;
        return sr;
    }
}
