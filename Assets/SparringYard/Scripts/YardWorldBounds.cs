using UnityEngine;

// Finite world bounds. The land is a square of WorldSizeChunks x WorldSizeChunks
// streamed chunks placed around the spawn point (chunk 0,0), surrounded by an
// ocean border that the player cannot cross. Everything here is a pure function
// of the tuning values and the chunk grid, so the layout is the same for every
// seed; the seed only decides what is inside the world.
//
// Coordinates:
//   chunk (cx, cy) covers tiles [(cx - 0.5) * chunkSize, (cx + 0.5) * chunkSize] on each axis.
//   Tile coordinates are world units divided by the tile size; spawn is tile (0, 0).
//   Rectangles are min-inclusive and max-exclusive.
//
// For the world map and other systems:
//   Land bounds   = the playable world (LandMinChunk..LandMaxChunk, LandMinTile..LandMaxTile).
//   Loaded bounds = land plus the ocean border chunks that may still load.
//   Nothing loads or spawns outside the loaded bounds.
public static class YardWorldBounds
{
    static YardTuning.WorldGroup World
    {
        get { return YardTuning.Current.world; }
    }

    // Width and height of one chunk, in tiles.
    public static int ChunkSizeTiles
    {
        get
        {
            YardTuning.WorldGroup w = World;
            return w != null ? Mathf.Max(16, w.chunkSizeTiles) : 32;
        }
    }

    // Width and height of the land, in chunks.
    public static int WorldSizeChunks
    {
        get
        {
            YardTuning.WorldGroup w = World;
            return w != null && w.worldSize == YardTuning.WorldSizeChoice.Chunks64x64 ? 64 : 32;
        }
    }

    // Width and height of the land, in tiles.
    public static int WorldSizeTiles { get { return WorldSizeChunks * ChunkSizeTiles; } }

    // Thickness of the ocean border outside the land, in tiles.
    public static float OceanBorderTiles
    {
        get
        {
            YardTuning.WorldGroup w = World;
            return w != null ? Mathf.Max(4f, w.oceanBorderTiles) : 24f;
        }
    }

    // The edge is only applied to generated biome worlds (every New Game and Continue of one).
    public static bool Enabled
    {
        get { return YardChunks.Current != null && YardChunks.Current.UsesBiomes; }
    }

    // Land chunk range, inclusive. Even sizes sit half a chunk toward negative x and y,
    // so the land is as centered on spawn as whole chunks allow.
    public static int LandMinChunk { get { return -(WorldSizeChunks / 2); } }
    public static int LandMaxChunk { get { return LandMinChunk + WorldSizeChunks - 1; } }

    public static float LandMinTile { get { return (LandMinChunk - 0.5f) * ChunkSizeTiles; } }
    public static float LandMaxTile { get { return (LandMaxChunk + 0.5f) * ChunkSizeTiles; } }

    // Chunk range, inclusive, that the land plus its ocean border touches. Nothing loads outside it.
    public static int LoadedMinChunk { get { return TileToChunk(LandMinTile - OceanBorderTiles); } }
    public static int LoadedMaxChunk { get { return TileToChunk(LandMaxTile + OceanBorderTiles - 0.0001f); } }

    public static float OuterMinTile { get { return LandMinTile - OceanBorderTiles; } }
    public static float OuterMaxTile { get { return LandMaxTile + OceanBorderTiles; } }

    public static float TileWorld { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    // Same rounding as YardChunks.WorldToChunk.
    public static int TileToChunk(float tileCoord)
    {
        return Mathf.FloorToInt(tileCoord / ChunkSizeTiles + 0.5f);
    }

    public static Vector2 WorldToTile(Vector2 world)
    {
        float t = TileWorld;
        return new Vector2(world.x / t, world.y / t);
    }

    // True if the chunk is part of the land.
    public static bool IsLandChunk(int cx, int cy)
    {
        int min = LandMinChunk, max = LandMaxChunk;
        return cx >= min && cx <= max && cy >= min && cy <= max;
    }

    // True if the chunk may load: land, or a chunk touched by the ocean border.
    public static bool ShouldLoadChunk(int cx, int cy)
    {
        if (!Enabled) return true;
        int min = LoadedMinChunk, max = LoadedMaxChunk;
        return cx >= min && cx <= max && cy >= min && cy <= max;
    }

    // True if the tile is on the land (inside the coastline).
    public static bool IsInsideWorldTiles(float tx, float ty)
    {
        float min = LandMinTile, max = LandMaxTile;
        return tx >= min && tx < max && ty >= min && ty < max;
    }

    // True if the world position is on the land (inside the coastline).
    public static bool IsInsideWorld(Vector2 world)
    {
        Vector2 t = WorldToTile(world);
        return IsInsideWorldTiles(t.x, t.y);
    }

    // True if the tile is outside the land but inside the ocean border.
    public static bool IsInOceanBorderTiles(float tx, float ty)
    {
        if (IsInsideWorldTiles(tx, ty)) return false;
        float min = OuterMinTile, max = OuterMaxTile;
        return tx >= min && tx < max && ty >= min && ty < max;
    }

    // How far outside the coastline a tile is, in tiles (0 on the land). Square distance, so corners are square.
    public static float DistanceOutsideLandTiles(float tx, float ty)
    {
        float min = LandMinTile, max = LandMaxTile;
        float dx = Mathf.Max(0f, Mathf.Max(min - tx, tx - max));
        float dy = Mathf.Max(0f, Mathf.Max(min - ty, ty - max));
        return Mathf.Max(dx, dy);
    }

    // Land bounds in tiles: min inclusive, max exclusive.
    public static void GetLandBoundsTiles(out Vector2 min, out Vector2 max)
    {
        min = new Vector2(LandMinTile, LandMinTile);
        max = new Vector2(LandMaxTile, LandMaxTile);
    }

    // Land bounds in world units: min inclusive, max exclusive.
    public static void GetLandBoundsWorld(out Vector2 min, out Vector2 max)
    {
        float t = TileWorld;
        min = new Vector2(LandMinTile * t, LandMinTile * t);
        max = new Vector2(LandMaxTile * t, LandMaxTile * t);
    }

    // Land plus ocean border, in tiles: min inclusive, max exclusive.
    public static void GetOuterBoundsTiles(out Vector2 min, out Vector2 max)
    {
        min = new Vector2(OuterMinTile, OuterMinTile);
        max = new Vector2(OuterMaxTile, OuterMaxTile);
    }

    // Land plus ocean border, in world units: min inclusive, max exclusive.
    public static void GetOuterBoundsWorld(out Vector2 min, out Vector2 max)
    {
        float t = TileWorld;
        min = new Vector2(OuterMinTile * t, OuterMinTile * t);
        max = new Vector2(OuterMaxTile * t, OuterMaxTile * t);
    }

    // True in the impassable part of the ocean border, or beyond the world.
    public static bool IsDeepOceanBorder(Vector2 world)
    {
        if (!Enabled) return false;
        float t = TileWorld;
        return DistanceOutsideLandTiles(world.x / t, world.y / t) >= 2.5f;
    }

    // Moves a position in the deep ocean border back to the beach. Other positions are unchanged.
    public static Vector2 KeepAtShore(Vector2 world)
    {
        if (!IsDeepOceanBorder(world)) return world;
        float t = TileWorld;
        float min = LandMinTile - 1f;
        float max = LandMaxTile + 1f;
        return new Vector2(Mathf.Clamp(world.x / t, min, max) * t,
                           Mathf.Clamp(world.y / t, min, max) * t);
    }

    // Nearest dry land for a saved player or respawn point that is now in the ocean border.
    public static Vector2 FindDryLandInside(int seed, Vector2 world)
    {
        float t = TileWorld;
        float min = LandMinTile + 1f;
        float max = LandMaxTile - 1f;
        var start = new Vector2(Mathf.Clamp(world.x / t, min, max), Mathf.Clamp(world.y / t, min, max));
        if (!YardWorldGen.IsDeepWater(seed, start * t, t)) return start * t;

        for (int ring = 1; ring <= 48; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != ring) continue;
                    var p = new Vector2(start.x + dx, start.y + dy);
                    if (!IsLandChunk(TileToChunk(p.x), TileToChunk(p.y))) continue;
                    if (!YardWorldGen.IsDeepWater(seed, p * t, t)) return p * t;
                }
            }
        }
        // The starting area is always dry.
        return Vector2.zero;
    }

    // Turns the ground outside the coastline into beach, then shallow water, then deep ocean.
    // Deep ocean uses the same deep-water values as lakes, so the existing water collision blocks it.
    public static YardWorldGen.Sample ApplyOcean(YardWorldGen.Sample s, float tx, float ty)
    {
        if (!Enabled) return s;
        float d = DistanceOutsideLandTiles(tx, ty);
        if (d <= 0f) return s;

        const float beachTiles = 1.5f;  // walkable sand right at the coast
        const float solidTiles = 2.5f;  // from here out the water is deep enough to be impassable (>= 0.75)
        const float deepTiles = 4f;     // full deep-ocean color from here out

        var o = new YardWorldGen.Sample();
        if (d <= beachTiles)
        {
            // Sandy beach, walkable.
            o.water = 0f;
            o.shore = 1f;
            return o;
        }
        float water = Mathf.Lerp(0.75f, 1f, Mathf.Clamp01((d - solidTiles) / (deepTiles - solidTiles)));
        if (d < solidTiles) water = Mathf.Lerp(0.3f, 0.75f, Mathf.Clamp01((d - beachTiles) / (solidTiles - beachTiles)));
        o.water = Mathf.Clamp01(water);
        o.shore = 1f - Mathf.Clamp01((d - beachTiles) / (deepTiles - beachTiles));
        return o;
    }
}
