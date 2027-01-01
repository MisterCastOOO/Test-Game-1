using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Streams the open world in square chunks around the player.
// Each chunk is generated deterministically from (WorldSeed, cx, cy) using YardScatter
// and saves/restores its own changes both on unload/reload and across Continue.
public partial class YardChunks : MonoBehaviour
{
    public readonly struct ChunkCoord : IEquatable<ChunkCoord>
    {
        public readonly int x;
        public readonly int y;

        public ChunkCoord(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public bool Equals(ChunkCoord other) { return x == other.x && y == other.y; }
        public override bool Equals(object obj) { return obj is ChunkCoord other && Equals(other); }
        public override int GetHashCode()
        {
            unchecked { return (x * 397) ^ y; }
        }
        public static bool operator ==(ChunkCoord a, ChunkCoord b) { return a.x == b.x && a.y == b.y; }
        public static bool operator !=(ChunkCoord a, ChunkCoord b) { return !(a == b); }
        public override string ToString() { return "(" + x + "," + y + ")"; }
    }

    public class LoadedChunk
    {
        public Texture2D placementTexture;
        public Sprite placementSprite;
        public ChunkCoord coord;
        public GameObject root;
        public Renderer ground;
        public Texture2D biomeTexture;
        public Sprite biomeSprite;
        public bool biomePending;
        public List<YardScatter.PlannedItem> plan;
        public int nextPlanIndex;

        public readonly Dictionary<int, YardSave.TreeData> savedTrees = new Dictionary<int, YardSave.TreeData>();
        public readonly HashSet<int> clearedTreeIds = new HashSet<int>();
        public readonly HashSet<int> savedBrokenBushes = new HashSet<int>();
        public readonly HashSet<int> savedBrokenBoulders = new HashSet<int>();
        public readonly HashSet<int> savedTakenPickups = new HashSet<int>();

        public readonly Dictionary<int, YardTree> treesById = new Dictionary<int, YardTree>();
        public readonly Dictionary<int, YardBush> bushesById = new Dictionary<int, YardBush>();
        public readonly Dictionary<int, YardBoulder> bouldersById = new Dictionary<int, YardBoulder>();
        public readonly Dictionary<int, YardStone> pickupsById = new Dictionary<int, YardStone>();

        public readonly List<YardTree> trees = new List<YardTree>();
        public readonly List<SpriteRenderer> treeRenderers = new List<SpriteRenderer>();
        public readonly List<YardBush> bushes = new List<YardBush>();
        public readonly List<YardBoulder> boulders = new List<YardBoulder>();
        public readonly List<YardStump> stumps = new List<YardStump>();
        public readonly List<YardStone> pickups = new List<YardStone>();

        // Older saved objects in what is now ocean stay in the save without being spawned.
        public readonly List<YardSave.CampData> hiddenOceanCamps = new List<YardSave.CampData>();
        public readonly List<YardSave.DropData> hiddenOceanDrops = new List<YardSave.DropData>();

        public readonly List<YardSave.AnimalData> animals = new List<YardSave.AnimalData>();
        public List<YardAnimal> animalViews = new List<YardAnimal>();
        public readonly List<YardSave.AreaEnemyData> areaEnemies = new List<YardSave.AreaEnemyData>();

        public bool FullySpawned { get { return plan == null || nextPlanIndex >= plan.Count; } }
    }

    public static YardChunks Current { get; private set; }

    public int WorldSeed { get; private set; }
    public int GeneratorVersion { get; private set; }
    public bool UsesBiomes { get { return GeneratorVersion == YardWorldGen.BiomeGenerator; } }
    bool seedChosen;

    void ResolveLegacyStart()
    {
        WorldSeed = YardWorldGen.LegacySeed;
        GeneratorVersion = YardWorldGen.LegacyGenerator;
    }
    public bool RoutineWorldReady { get { return started; } }
    public int LoadedCount { get { return loadedChunks.Count; } }

    readonly Dictionary<ChunkCoord, LoadedChunk> loadedChunks = new Dictionary<ChunkCoord, LoadedChunk>();
    readonly Dictionary<ChunkCoord, YardSave.ChunkData> savedChunks = new Dictionary<ChunkCoord, YardSave.ChunkData>();
    readonly List<LoadedChunk> canopyChunks = new List<LoadedChunk>(9);
    readonly List<LoadedChunk> spawnQueue = new List<LoadedChunk>(16);

    TopDownWalker player;
    float tile = 1f;
    bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != YardSave.YardScene) return;
        if (YardSave.InMenu()) return;
        if (UnityEngine.Object.FindObjectOfType<YardChunks>() != null) return;
        var go = new GameObject("YardChunks");
        go.AddComponent<YardChunks>();
    }

    void Awake()
    {
        Current = this;
        ResolveLegacyStart();
    }

    void OnDestroy()
    {
        foreach (var kvp in loadedChunks)
        {
            ReleaseBiomeGround(kvp.Value);
            RetireAreaEnemies(kvp.Value);
        }
        if (Current == this) Current = null;
    }

    static void ReleaseBiomeGround(LoadedChunk chunk)
    {
        if (chunk.placementSprite != null) Destroy(chunk.placementSprite);
        if (chunk.placementTexture != null) Destroy(chunk.placementTexture);
        chunk.placementSprite = null;
        chunk.placementTexture = null;
        if (chunk.biomeSprite != null) Destroy(chunk.biomeSprite);
        if (chunk.biomeTexture != null) Destroy(chunk.biomeTexture);
        chunk.biomeSprite = null;
        chunk.biomeTexture = null;
    }

    public bool IsDeepWater(Vector2 world)
    {
        return UsesBiomes && YardWorldGen.IsDeepWater(WorldSeed, world, tile);
    }

    void LogSeed()
    {
        Debug.Log("World seed: " + WorldSeed + (UsesBiomes ? " (biomes)" : " (original forest)"));
        if (UsesBiomes && YardTuning.ForestOnly.worldPlacement)
        {
            YardWorldGen.WorldPlan worldPlan = YardWorldGen.GetPlan(WorldSeed);
            var sb = new System.Text.StringBuilder("World placement: ");
            sb.Append(YardWorldBounds.WorldSizeChunks).Append("x").Append(YardWorldBounds.WorldSizeChunks).Append(" chunks;");
            foreach (YardSave.LocationData loc in worldPlan.locations)
                sb.Append(" ").Append(loc.label).Append("@(").Append(Mathf.RoundToInt(loc.x)).Append(",").Append(Mathf.RoundToInt(loc.y)).Append(");");
            Debug.Log(sb.ToString());
        }
    }

    void Start()
    {
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        // If Continue is pending, wait for YardSaveRunner to move the player and call RestoreFromSave.
        if (!YardSave.PendingLoad)
            EnsureStarted();
    }

    public void EnsureStarted()
    {
        if (started) return;
        if (!seedChosen)
        {
            int seed;
            if (YardSave.TakeNewWorld(out seed))
            {
                WorldSeed = seed;
                GeneratorVersion = YardWorldGen.BiomeGenerator;
            }
            else if (!YardSave.LoadFailed && !YardSave.PendingLoad)
            {
                // Pressing Play directly in SampleScene starts a fresh world too.
                int previous;
                bool hadPrevious = YardSave.SavedWorldSeed(out previous);
                WorldSeed = YardSave.RollWorldSeed(previous, hadPrevious);
                GeneratorVersion = YardWorldGen.BiomeGenerator;
            }
            seedChosen = true;
            LogSeed();
        }
        started = true;
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        Vector2 pos = player != null ? player.Feet() : Vector2.zero;
        ChunkCoord pc = WorldToChunk(pos);
        // Load the player's starting chunk synchronously so they never spawn on bare grass.
        LoadedChunk center = BeginLoadChunk(pc);
        FinishSpawning(center);
        StreamAround(pos);
        EnsureOceanBackdrop();
        LogWorldBounds();
    }

    // Uses the deterministic world plan, so the result does not depend on which Start runs first.
    public Vector3 FindCharacterSpawn(Vector3 original, Vector3 target)
    {
        int seed;
        bool biomes;
        if (started && seedChosen)
        {
            seed = WorldSeed;
            biomes = UsesBiomes;
        }
        else if (YardSave.PeekNewWorld(out seed))
            biomes = true;
        else
            return original;
        return FindCharacterSpawn(original, target, seed, biomes);
    }

    public Vector3 FindCharacterSpawn(Vector3 original, Vector3 target, int seed, bool biomes)
    {
        float t = Mathf.Max(0.0001f, YardFit.TileWorld());
        YardTuning.WorldGroup world = YardTuning.Current.world;
        float cw = (world != null ? Mathf.Max(16, world.chunkSizeTiles) : 32) * t;
        YardTuning.CharacterCreationGroup tuning = YardCharacterData.Tuning();
        int radius = Mathf.Clamp(tuning.spawnSearchRadiusTiles, 0, 40);
        float clearance = Mathf.Max(0f, tuning.spawnClearanceTiles) * t;
        var plans = new Dictionary<ChunkCoord, List<YardScatter.PlannedItem>>();

        for (int ring = 0; ring <= radius; ring++)
        {
            bool found = false;
            float best = float.MaxValue;
            Vector3 chosen = original;
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring) continue;
                    Vector3 candidate = target + new Vector3(dx * t, dy * t, 0f);
                    Vector2 feet = new Vector2(candidate.x, candidate.y - t);
                    var ground = biomes ? YardWorldGen.At(seed, feet.x / t, feet.y / t) : new YardWorldGen.Sample();
                    if (ground.water > tuning.spawnMaxWater) continue;

                    var center = new ChunkCoord(Mathf.FloorToInt(feet.x / cw + 0.5f), Mathf.FloorToInt(feet.y / cw + 0.5f));
                    bool blocked = false;
                    for (int cy = center.y - 1; cy <= center.y + 1 && !blocked; cy++)
                    {
                        for (int cx = center.x - 1; cx <= center.x + 1 && !blocked; cx++)
                        {
                            // Skip neighboring chunks unless the point is close to their border.
                            float localX = (feet.x - center.x * cw);
                            float localY = (feet.y - center.y * cw);
                            if (cx < center.x && localX + cw * 0.5f > clearance) continue;
                            if (cx > center.x && cw * 0.5f - localX > clearance) continue;
                            if (cy < center.y && localY + cw * 0.5f > clearance) continue;
                            if (cy > center.y && cw * 0.5f - localY > clearance) continue;
                            var coord = new ChunkCoord(cx, cy);
                            List<YardScatter.PlannedItem> plan;
                            if (!plans.TryGetValue(coord, out plan))
                            {
                                plan = YardScatter.PlanChunk(seed, cx, cy, cw, t, biomes);
                                plans[coord] = plan;
                            }
                            for (int i = 0; i < plan.Count; i++)
                            {
                                string kind = plan[i].kind;
                                if (kind != "tree" && kind != "boulder" && kind != "bush") continue;
                                if ((plan[i].worldPos - feet).sqrMagnitude < clearance * clearance)
                                {
                                    blocked = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (blocked) continue;
                    float distance = dx * dx + dy * dy;
                    if (!found || distance < best)
                    {
                        found = true;
                        best = distance;
                        chosen = candidate;
                    }
                }
            }
            if (found) return chosen;
        }
        return original;
    }

    public float ChunkWorld()
    {
        YardTuning.WorldGroup world = YardTuning.Current.world;
        int tiles = world != null ? Mathf.Max(16, world.chunkSizeTiles) : 32;
        return tiles * tile;
    }

    public ChunkCoord WorldToChunk(Vector2 worldPos)
    {
        float cw = ChunkWorld();
        int cx = Mathf.FloorToInt(worldPos.x / cw + 0.5f);
        int cy = Mathf.FloorToInt(worldPos.y / cw + 0.5f);
        return new ChunkCoord(cx, cy);
    }

    public static void RegisterStump(YardStump stump, Vector3 worldPos)
    {
        if (Current == null || stump == null) return;
        ChunkCoord coord = Current.WorldToChunk(worldPos);
        LoadedChunk chunk;
        if (Current.loadedChunks.TryGetValue(coord, out chunk))
        {
            if (chunk.root != null && stump.transform.parent == null)
                stump.transform.SetParent(chunk.root.transform, true);
            chunk.stumps.Add(stump);
        }
    }

    // Fills results with loaded chunks whose bounds are within margin of worldPos.
    public void FillNearbyChunks(Vector2 worldPos, float margin, List<LoadedChunk> results)
    {
        results.Clear();
        float cw = ChunkWorld();
        int minCx = Mathf.FloorToInt((worldPos.x - margin) / cw + 0.5f);
        int maxCx = Mathf.FloorToInt((worldPos.x + margin) / cw + 0.5f);
        int minCy = Mathf.FloorToInt((worldPos.y - margin) / cw + 0.5f);
        int maxCy = Mathf.FloorToInt((worldPos.y + margin) / cw + 0.5f);
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                LoadedChunk chunk;
                if (loadedChunks.TryGetValue(new ChunkCoord(cx, cy), out chunk))
                    results.Add(chunk);
            }
        }
    }

    void Update()
    {
        if (!started) return;
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;
        DebugEdgeTeleport();
        StreamAround(player.Feet());
        CheckAnimalRespawns();
        UpdateAreaSpawns();
    }

    GameObject oceanBackdrop;
    static Sprite oceanSprite;

    // A flat deep-ocean color behind every chunk, so anything the camera sees past the
    // loaded ocean border looks like ocean instead of the green camera background.
    void EnsureOceanBackdrop()
    {
        if (!UsesBiomes || oceanBackdrop != null) return;
        if (oceanSprite == null)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            oceanSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }
        oceanBackdrop = new GameObject("OceanBackdrop");
        oceanBackdrop.transform.SetParent(transform, false);
        oceanBackdrop.transform.position = Vector3.zero;
        float span = (YardWorldBounds.OuterMaxTile - YardWorldBounds.OuterMinTile + 4096f) * tile;
        oceanBackdrop.transform.localScale = new Vector3(span, span, 1f);
        var sr = oceanBackdrop.AddComponent<SpriteRenderer>();
        sr.sprite = oceanSprite;
        sr.color = OceanColor;
        sr.sortingOrder = -30;
    }

    // Same as the deep-water color in YardWorldGen.GroundColor.
    static readonly Color OceanColor = new Color(0x2C / 255f, 0x4A / 255f, 0x55 / 255f, 1f);

    void LogWorldBounds()
    {
        if (!UsesBiomes) return;
        Debug.Log("World edge: " + YardWorldBounds.WorldSizeChunks + "x" + YardWorldBounds.WorldSizeChunks
            + " chunks (" + YardWorldBounds.WorldSizeTiles + "x" + YardWorldBounds.WorldSizeTiles + " tiles), land chunks "
            + YardWorldBounds.LandMinChunk + ".." + YardWorldBounds.LandMaxChunk + ", coastline at tiles "
            + YardWorldBounds.LandMinTile + ".." + YardWorldBounds.LandMaxTile + ", ocean border "
            + YardWorldBounds.OceanBorderTiles + " tiles, chunks load " + YardWorldBounds.LoadedMinChunk
            + ".." + YardWorldBounds.LoadedMaxChunk + ".");
    }

    // DEBUG ONLY (YardTuning debug.debugWorldEdgeTeleport): F6 jumps to the east, north, west
    // and south edges in turn, a few tiles inside the coastline; F9 jumps back to spawn.
    int debugEdgeIndex;
    void DebugEdgeTeleport()
    {
        YardTuning.DebugGroup debug = YardTuning.Current.debug;
        if (debug == null || !debug.debugWorldEdgeTeleport || !UsesBiomes || player == null) return;
        if (YardDeath.InDeath || YardWorldMap.BlocksInput) return;
        bool toEdge = Input.GetKeyDown(KeyCode.F6);
        bool toSpawn = Input.GetKeyDown(KeyCode.F7);
        if (!toEdge && !toSpawn) return;

        Vector2 target;
        string label;
        if (toSpawn)
        {
            target = Vector2.zero;
            label = "spawn";
            debugEdgeIndex = 0;
        }
        else
        {
            float inset = 4f;
            float hi = YardWorldBounds.LandMaxTile - inset;
            float lo = YardWorldBounds.LandMinTile + inset;
            int side = debugEdgeIndex % 4;
            debugEdgeIndex = (debugEdgeIndex + 1) % 4;
            if (side == 0) { target = new Vector2(hi, 0f); label = "east edge"; }
            else if (side == 1) { target = new Vector2(0f, hi); label = "north edge"; }
            else if (side == 2) { target = new Vector2(lo, 0f); label = "west edge"; }
            else { target = new Vector2(0f, lo); label = "south edge"; }
        }

        // Step back toward spawn until the spot is dry land.
        Vector2 spot = target;
        for (int i = 0; i < 64 && YardWorldGen.IsDeepWater(WorldSeed, spot * tile, tile); i++)
            spot = Vector2.MoveTowards(spot, Vector2.zero, 1f);

        Vector3 p = player.transform.position;
        player.transform.position = new Vector3(spot.x * tile, spot.y * tile + tile, p.z);
        StreamAround(player.Feet());
        Debug.Log("DEBUG teleport to " + label + " at tile (" + spot.x + ", " + spot.y + ").");
    }

    void StreamAround(Vector2 playerFeet)
    {
        ChunkCoord pc = WorldToChunk(playerFeet);
        float cw = ChunkWorld();

        YardTuning.WorldGroup world = YardTuning.Current.world;
        int baseLoad = world != null ? Mathf.Max(1, world.loadRadiusChunks) : 1;
        int effectiveLoad = baseLoad;

        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * Mathf.Max(1f, cam.aspect);
            int needed = Mathf.CeilToInt((Mathf.Max(halfW, halfH) + tile * 2f) / cw);
            if (needed > effectiveLoad) effectiveLoad = needed;
        }

        // Load chunks ring-by-ring from closest to farthest so the player's neighborhood fills first.
        for (int ring = 0; ring <= effectiveLoad; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring) continue;
                    var coord = new ChunkCoord(pc.x + dx, pc.y + dy);
                    // The finite world: no chunks load beyond the ocean border.
                    if (!YardWorldBounds.ShouldLoadChunk(coord.x, coord.y)) continue;
                    if (!loadedChunks.ContainsKey(coord))
                        BeginLoadChunk(coord);
                }
            }
        }

        // Spread scatter object instantiation across frames to prevent hitching.
        int budget = world != null ? Mathf.Max(1, world.spawnsPerFrame) : 24;
        StepSpawning(pc, budget);

        // Unload far chunks (at most one per frame) with a small border hysteresis to prevent thrashing.
        int unloadDist = world != null ? Mathf.Max(effectiveLoad + 1, world.unloadDistanceChunks) : Mathf.Max(effectiveLoad + 1, 2);
        float unloadWorldThreshold = (unloadDist - 0.5f) * cw + tile * 2f;

        LoadedChunk toUnload = null;
        int farthestDist = -1;
        foreach (var kvp in loadedChunks)
        {
            LoadedChunk chunk = kvp.Value;
            int dist = Mathf.Max(Mathf.Abs(chunk.coord.x - pc.x), Mathf.Abs(chunk.coord.y - pc.y));
            if (dist < unloadDist) continue;
            float dxWorld = Mathf.Abs(playerFeet.x - chunk.coord.x * cw);
            float dyWorld = Mathf.Abs(playerFeet.y - chunk.coord.y * cw);
            if (Mathf.Max(dxWorld, dyWorld) < unloadWorldThreshold) continue;
            if (dist > farthestDist)
            {
                farthestDist = dist;
                toUnload = chunk;
            }
        }
        if (toUnload != null)
            UnloadChunk(toUnload);
    }

    LoadedChunk BeginLoadChunk(ChunkCoord coord)
    {
        if (!YardWorldBounds.ShouldLoadChunk(coord.x, coord.y)) return null;
        float cw = ChunkWorld();
        var chunk = new LoadedChunk();
        chunk.coord = coord;
        chunk.root = new GameObject("Chunk_" + coord.x + "_" + coord.y);
        chunk.root.transform.SetParent(transform, false);

        // Grass ground spawns immediately so the player never sees bare background where a chunk is loading.
        chunk.ground = YardGrass.Build(chunk.root.transform, WorldSeed, coord.x, coord.y,
            Mathf.RoundToInt(cw / tile), tile);
        if (chunk.ground != null)
        {
            YardCozyArt.BuildPaths(chunk.ground.transform, WorldSeed, coord.x, coord.y, Mathf.RoundToInt(cw / tile), tile);
            YardCozyArt.BuildFlowers(chunk.ground.transform, WorldSeed, coord.x, coord.y, Mathf.RoundToInt(cw / tile), tile);
        }
        chunk.biomePending = UsesBiomes;

        // Index saved state for this chunk (if any).
        YardSave.ChunkData saved;
        if (savedChunks.TryGetValue(coord, out saved) && saved != null)
        {
            if (saved.trees != null)
            {
                for (int i = 0; i < saved.trees.Count; i++)
                {
                    YardSave.TreeData td = saved.trees[i];
                    if (td != null) chunk.savedTrees[td.id] = td;
                }
            }
            if (saved.brokenBushes != null)
                for (int i = 0; i < saved.brokenBushes.Count; i++) chunk.savedBrokenBushes.Add(saved.brokenBushes[i]);
            if (saved.brokenBoulders != null)
                for (int i = 0; i < saved.brokenBoulders.Count; i++) chunk.savedBrokenBoulders.Add(saved.brokenBoulders[i]);
            if (saved.takenPickups != null)
                for (int i = 0; i < saved.takenPickups.Count; i++) chunk.savedTakenPickups.Add(saved.takenPickups[i]);

            float minutes = YardTime.Current != null ? YardTime.Current.GameMinutes : YardTuning.Current.time.startHour * 60f;
            if (saved.campfires != null)
            {
                for (int i = 0; i < saved.campfires.Count; i++)
                {
                    YardSave.CampData cd = saved.campfires[i];
                    if (cd == null) continue;
                    if (YardWorldBounds.IsDeepOceanBorder(new Vector2(cd.x, cd.y)))
                        chunk.hiddenOceanCamps.Add(cd);
                    else
                        YardCamp.Restore(cd, minutes, chunk.root.transform);
                }
            }
            if (saved.drops != null)
            {
                for (int i = 0; i < saved.drops.Count; i++)
                {
                    YardSave.DropData dd = saved.drops[i];
                    if (dd == null) continue;
                    if (YardWorldBounds.IsDeepOceanBorder(new Vector2(dd.x, dd.y)))
                        chunk.hiddenOceanDrops.Add(dd);
                    else
                        YardTwig.Restore(dd, dd.droppedByPlayer ? null : chunk.root.transform);
                }
            }
            if (saved.farmPlots != null)
            {
                for (int i = 0; i < saved.farmPlots.Count; i++)
                {
                    YardSave.FarmPlotData fp = saved.farmPlots[i];
                    if (fp != null) YardFarmPlot.Restore(fp, minutes, chunk.root.transform);
                }
            }
            if (saved.buildPieces != null)
            {
                for (int i = 0; i < saved.buildPieces.Count; i++)
                {
                    YardSave.BuildPieceData bp = saved.buildPieces[i];
                    if (bp != null) YardBuild.Restore(bp, chunk.root.transform);
                }
            }
        }

        if (YardTuning.ForestOnly.worldPlacement && UsesBiomes && YardWorldBounds.IsLandChunk(coord.x, coord.y))
        {
            YardWorldGen.WorldPlan worldPlan = YardWorldGen.GetPlan(WorldSeed);
            foreach (YardSave.LocationData loc in worldPlan.locations)
                if (WorldToChunk(new Vector2(loc.x * tile, loc.y * tile)) == coord)
                    YardWorldGen.SpawnLocationPlaceholder(loc, chunk.root.transform, tile);
        }
        chunk.plan = YardScatter.PlanChunk(WorldSeed, coord.x, coord.y, cw, tile, UsesBiomes);
        chunk.nextPlanIndex = 0;
        YardCozyArt.TreeDecorations(chunk.root.transform, WorldSeed, chunk.plan, tile);
        loadedChunks[coord] = chunk;
        LoadAreaSpawns(chunk, saved);
        return chunk;
    }

    void PaintBiome(LoadedChunk chunk)
    {
        if (chunk == null || !chunk.biomePending) return;
        chunk.biomePending = false;
        float sizeTiles = ChunkWorld() / tile;
        Vector2 chunkCenterTiles = new Vector2(chunk.coord.x * sizeTiles, chunk.coord.y * sizeTiles);
        YardWorldGen.MakeGround(chunk.root.transform, WorldSeed, chunkCenterTiles, sizeTiles, tile,
            out chunk.biomeTexture, out chunk.biomeSprite);
        YardWaterV2.BuildChunk(chunk.root.transform, WorldSeed, chunkCenterTiles, sizeTiles, tile);
        YardCozyArt.DecorateWater(chunk.root.transform, WorldSeed, chunkCenterTiles, sizeTiles, tile);
        YardWorldGen.MakePlacementOverlay(chunk.root.transform, WorldSeed, chunkCenterTiles, sizeTiles, tile,
            out chunk.placementTexture, out chunk.placementSprite);
    }

    void FinishSpawning(LoadedChunk chunk)
    {
        if (chunk == null || chunk.plan == null) return;
        PaintBiome(chunk);
        while (chunk.nextPlanIndex < chunk.plan.Count)
            SpawnNextItem(chunk);
    }

    void StepSpawning(ChunkCoord pc, int budget)
    {
        spawnQueue.Clear();
        foreach (var kvp in loadedChunks)
        {
            if (!kvp.Value.FullySpawned || kvp.Value.biomePending) spawnQueue.Add(kvp.Value);
        }
        if (spawnQueue.Count == 0) return;

        // Prioritize chunks closest to the player.
        spawnQueue.Sort((a, b) =>
        {
            int da = Mathf.Abs(a.coord.x - pc.x) + Mathf.Abs(a.coord.y - pc.y);
            int db = Mathf.Abs(b.coord.x - pc.x) + Mathf.Abs(b.coord.y - pc.y);
            return da.CompareTo(db);
        });

        int painted = 0;
        for (int i = 0; i < spawnQueue.Count && painted < 1; i++)
        {
            if (!spawnQueue[i].biomePending) continue;
            PaintBiome(spawnQueue[i]);
            painted++;
        }

        int spawned = 0;
        for (int i = 0; i < spawnQueue.Count && spawned < budget; i++)
        {
            LoadedChunk chunk = spawnQueue[i];
            if (chunk.biomePending) continue;
            while (!chunk.FullySpawned && spawned < budget)
            {
                if (SpawnNextItem(chunk)) spawned++;
            }
        }
    }

    // Returns true if a GameObject was actually instantiated (skipped broken items are free).
    bool SpawnNextItem(LoadedChunk chunk)
    {
        YardScatter.PlannedItem item = chunk.plan[chunk.nextPlanIndex++];
        if (UsesBiomes && !(item.kind == "tree" && chunk.savedTrees.ContainsKey(item.spawnId)))
        {
            YardTuning.PlacementGroup placement = YardTuning.Current.placement;
            float margin = placement != null ? placement.scatterClearanceTiles : 0.5f;
            if ((YardTuning.ForestOnly.worldPlacement || YardTuning.ForestOnly.generatedTowns)
                && YardWorldGen.GetPlan(WorldSeed).BlocksScatter(item.worldPos.x / tile, item.worldPos.y / tile, margin))
                return false;
        }

        if (item.kind == "bush")
        {
            if (chunk.savedBrokenBushes.Contains(item.spawnId)) return false;
            SpriteRenderer sr;
            GameObject go = YardScatter.SpawnPlanned(item, chunk.root.transform, out sr);
            YardBush bush = go.GetComponent<YardBush>();
            chunk.bushesById[item.spawnId] = bush;
            if (bush != null) chunk.bushes.Add(bush);
            return true;
        }

        if (item.kind == "boulder")
        {
            if (chunk.savedBrokenBoulders.Contains(item.spawnId)) return false;
            SpriteRenderer sr;
            GameObject go = YardScatter.SpawnPlanned(item, chunk.root.transform, out sr);
            YardBoulder boulder = go.GetComponent<YardBoulder>();
            chunk.bouldersById[item.spawnId] = boulder;
            if (boulder != null) chunk.boulders.Add(boulder);
            return true;
        }

        if (item.kind == "stone" || item.kind == "flint" || item.kind == "stick")
        {
            if (chunk.savedTakenPickups.Contains(item.spawnId)) return false;
            SpriteRenderer sr;
            GameObject go = YardScatter.SpawnPlanned(item, chunk.root.transform, out sr);
            YardStone pickup = go.GetComponent<YardStone>();
            chunk.pickupsById[item.spawnId] = pickup;
            if (pickup != null) chunk.pickups.Add(pickup);
            return true;
        }

        // Tree
        YardSave.TreeData treeData;
        if (!chunk.savedTrees.ContainsKey(item.spawnId) && YardScatter.InStartingTreeClearance(item.worldPos, tile))
            return false;
        if (chunk.savedTrees.TryGetValue(item.spawnId, out treeData) && treeData != null)
        {
            if (treeData.state == 2)
            {
                chunk.clearedTreeIds.Add(item.spawnId);
                YardStump stump = YardScatter.SpawnStumpAt(new Vector3(item.worldPos.x, item.worldPos.y, 0f), chunk.root.transform, tile);
                if (stump != null) chunk.stumps.Add(stump);
                return true;
            }
            if (treeData.state == 1)
            {
                SpriteRenderer sr;
                GameObject go = YardScatter.SpawnPlanned(item, chunk.root.transform, out sr);
                YardTree felledTree = go.GetComponent<YardTree>();
                if (felledTree != null) felledTree.RestoreFelled(treeData.fallLeft, treeData.logsLeft);
                chunk.treesById[item.spawnId] = felledTree;
                if (felledTree != null) chunk.trees.Add(felledTree);
                if (sr != null) chunk.treeRenderers.Add(sr);
                return true;
            }
        }

        SpriteRenderer treeSr;
        GameObject treeGo = YardScatter.SpawnPlanned(item, chunk.root.transform, out treeSr);
        YardTree tree = treeGo.GetComponent<YardTree>();
        chunk.treesById[item.spawnId] = tree;
        if (tree != null) chunk.trees.Add(tree);
        if (treeSr != null) chunk.treeRenderers.Add(treeSr);
        return true;
    }

    void UnloadChunk(LoadedChunk chunk)
    {
        CaptureChunkIntoMemory(chunk);
        RetireAnimals(chunk);
        RetireAreaEnemies(chunk);

        // Destroy any runtime-placed campfires and dropped items belonging to this chunk.
        for (int i = YardCamp.ActiveCamps.Count - 1; i >= 0; i--)
        {
            YardCamp camp = YardCamp.ActiveCamps[i];
            if (camp != null && WorldToChunk(camp.transform.position) == chunk.coord)
            {
                YardCamp.ActiveCamps.RemoveAt(i);
                Destroy(camp.gameObject);
            }
        }
        for (int i = YardTwig.ActiveDrops.Count - 1; i >= 0; i--)
        {
            YardTwig drop = YardTwig.ActiveDrops[i];
            if (drop != null && WorldToChunk(drop.GroundPos) == chunk.coord)
            {
                YardTwig.ActiveDrops.RemoveAt(i);
                Destroy(drop.gameObject);
            }
        }
        for (int i = YardFarmPlot.ActivePlots.Count - 1; i >= 0; i--)
        {
            YardFarmPlot plot = YardFarmPlot.ActivePlots[i];
            if (plot != null && WorldToChunk(plot.transform.position) == chunk.coord)
            {
                YardFarmPlot.ActivePlots.RemoveAt(i);
                Destroy(plot.gameObject);
            }
        }
        for (int i = YardBuild.ActivePieces.Count - 1; i >= 0; i--)
        {
            YardBuild piece = YardBuild.ActivePieces[i];
            if (piece != null && WorldToChunk(piece.transform.position) == chunk.coord)
            {
                YardBuild.ActivePieces.RemoveAt(i);
                Destroy(piece.gameObject);
            }
        }

        ReleaseBiomeGround(chunk);
        if (chunk.root != null) Destroy(chunk.root);
        loadedChunks.Remove(chunk.coord);
    }

    void CaptureChunkIntoMemory(LoadedChunk chunk)
    {
        var data = new YardSave.ChunkData { cx = chunk.coord.x, cy = chunk.coord.y };

        // 1. Trees: keep already-cleared stumps, spawned tree states, and any unspawned saved trees.
        var recordedTrees = new HashSet<int>();
        foreach (int clearedId in chunk.clearedTreeIds)
        {
            recordedTrees.Add(clearedId);
            data.trees.Add(new YardSave.TreeData { id = clearedId, state = 2, fallLeft = false, logsLeft = 0 });
        }
        foreach (var kvp in chunk.treesById)
        {
            recordedTrees.Add(kvp.Key);
            YardTree tree = kvp.Value;
            if (tree == null || tree.IsCleared)
            {
                data.trees.Add(new YardSave.TreeData { id = kvp.Key, state = 2, fallLeft = false, logsLeft = 0 });
            }
            else if (tree.Down || tree.IsFalling)
            {
                data.trees.Add(new YardSave.TreeData
                {
                    id = kvp.Key,
                    state = 1,
                    fallLeft = tree.FallLeft,
                    logsLeft = Mathf.Max(1, tree.LogsLeft)
                });
            }
        }
        foreach (var kvp in chunk.savedTrees)
        {
            if (!recordedTrees.Contains(kvp.Key) && kvp.Value != null)
                data.trees.Add(kvp.Value);
        }

        // 2. Bushes
        var brokenBushes = new HashSet<int>(chunk.savedBrokenBushes);
        foreach (var kvp in chunk.bushesById)
            if (kvp.Value == null || kvp.Value.IsBroken) brokenBushes.Add(kvp.Key);
        foreach (int id in brokenBushes) data.brokenBushes.Add(id);

        // 3. Boulders
        var brokenBoulders = new HashSet<int>(chunk.savedBrokenBoulders);
        foreach (var kvp in chunk.bouldersById)
            if (kvp.Value == null || kvp.Value.IsBroken) brokenBoulders.Add(kvp.Key);
        foreach (int id in brokenBoulders) data.brokenBoulders.Add(id);

        // 4. Ground pickups (stones and flint)
        var takenPickups = new HashSet<int>(chunk.savedTakenPickups);
        foreach (var kvp in chunk.pickupsById)
            if (kvp.Value == null || kvp.Value.IsTaken) takenPickups.Add(kvp.Key);
        foreach (int id in takenPickups) data.takenPickups.Add(id);

        // 5. Campfires in this chunk
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
        {
            YardCamp camp = YardCamp.ActiveCamps[i];
            if (camp != null && WorldToChunk(camp.transform.position) == chunk.coord)
                data.campfires.Add(camp.Capture());
        }

        // 6. Dropped items in this chunk
        for (int i = 0; i < YardTwig.ActiveDrops.Count; i++)
        {
            YardTwig drop = YardTwig.ActiveDrops[i];
            if (drop != null && !drop.IsCollected && WorldToChunk(drop.GroundPos) == chunk.coord)
                data.drops.Add(drop.Capture());
        }

        data.campfires.AddRange(chunk.hiddenOceanCamps);
        data.drops.AddRange(chunk.hiddenOceanDrops);

        // 7. Animals, alive and dead
        foreach (YardSave.AnimalData animal in chunk.animals)
            data.animals.Add(YardAnimal.Copy(animal));

        CaptureAreaEnemies(chunk, data);

        // 7. Farm plots in this chunk
        for (int i = 0; i < YardFarmPlot.ActivePlots.Count; i++)
        {
            YardFarmPlot plot = YardFarmPlot.ActivePlots[i];
            if (plot != null && WorldToChunk(plot.transform.position) == chunk.coord)
                data.farmPlots.Add(plot.Capture());
        }

        // 7. Player-built camp pieces in this chunk
        for (int i = 0; i < YardBuild.ActivePieces.Count; i++)
        {
            YardBuild piece = YardBuild.ActivePieces[i];
            if (piece != null && WorldToChunk(piece.transform.position) == chunk.coord)
                data.buildPieces.Add(piece.Capture());
        }

        if (data.HasChanges()) savedChunks[chunk.coord] = data;
        else savedChunks.Remove(chunk.coord);
    }

    // Shift unloaded campfires with the clock, keeping any time they still need to catch up.
    public void RewindUnloadedCampfires(float minutes)
    {
        foreach (var kvp in savedChunks)
        {
            if (loadedChunks.ContainsKey(kvp.Key) || kvp.Value == null || kvp.Value.campfires == null) continue;
            foreach (YardSave.CampData camp in kvp.Value.campfires)
            {
                if (camp == null || !camp.hasFuelState) continue;
                if (camp.fuelSavedAt < 0f && !camp.fuelSavedBeforeZero) continue;
                camp.fuelSavedAt -= minutes;
                camp.fuelSavedBeforeZero = camp.fuelSavedAt < 0f;
            }
        }
    }


    // Saved pieces and campfires in chunks that are not currently loaded.
    public void AddUnloadedBuildingData(List<YardSave.BuildPieceData> pieces, List<YardSave.CampData> fires)
    {
        foreach (var kvp in savedChunks)
        {
            if (loadedChunks.ContainsKey(kvp.Key) || kvp.Value == null) continue;
            if (kvp.Value.buildPieces != null)
                foreach (YardSave.BuildPieceData p in kvp.Value.buildPieces)
                    if (p != null) pieces.Add(p);
            if (kvp.Value.campfires != null)
                foreach (YardSave.CampData c in kvp.Value.campfires)
                    if (c != null) fires.Add(c);
        }
    }

    public bool IsPositionLoaded(Vector3 position)
    {
        return loadedChunks.ContainsKey(WorldToChunk(new Vector2(position.x, position.y)));
    }

    public void CaptureAllChunks(YardSave.Slot slot)
    {
        // Refresh memory for every currently loaded chunk without unloading it.
        foreach (var kvp in loadedChunks)
            CaptureChunkIntoMemory(kvp.Value);

        slot.hasCharacterStart = YardCharacterData.hasStartingPoint;
        slot.characterStart = YardCharacterData.startingPoint;
        slot.worldSeed = WorldSeed;
        slot.hasWorldSeed = true;
        slot.generatorVersion = GeneratorVersion;
        slot.hasChunks = true;
        if (UsesBiomes && YardTuning.ForestOnly.worldPlacement)
        {
            YardWorldGen.WorldPlan worldPlan = YardWorldGen.GetPlan(WorldSeed);
            slot.layoutSeed = worldPlan.effectiveSeed;
            slot.hasWorldIndex = true;
            slot.placementWorldSizeChunks = YardWorldBounds.WorldSizeChunks;
            if (slot.locations == null) slot.locations = new List<YardSave.LocationData>();
            worldPlan.CopyLocationsTo(slot.locations);
        }
        slot.chunks.Clear();
        // Write all changed chunks (both currently loaded and previously unloaded).
        foreach (var kvp in savedChunks)
        {
            if (kvp.Value != null && kvp.Value.HasChanges())
                slot.chunks.Add(kvp.Value);
        }
    }

    public void RestoreFromSave(YardSave.Slot slot, float gameMinutes)
    {
        // Clear any existing loaded chunks and stray dynamic objects.
        foreach (var kvp in loadedChunks)
        {
            ReleaseBiomeGround(kvp.Value);
            RetireAnimals(kvp.Value);
            RetireAreaEnemies(kvp.Value);
            if (kvp.Value.root != null) Destroy(kvp.Value.root);
        }
        loadedChunks.Clear();
        savedChunks.Clear();
        if (slot.hasCharacterStart)
        {
            YardCharacterData.hasStartingPoint = true;
            YardCharacterData.startingPoint = slot.characterStart;
        }

        for (int i = YardCamp.ActiveCamps.Count - 1; i >= 0; i--)
        {
            YardCamp camp = YardCamp.ActiveCamps[i];
            YardCamp.ActiveCamps.RemoveAt(i);
            if (camp != null) Destroy(camp.gameObject);
        }
        for (int i = YardTwig.ActiveDrops.Count - 1; i >= 0; i--)
        {
            YardTwig drop = YardTwig.ActiveDrops[i];
            YardTwig.ActiveDrops.RemoveAt(i);
            if (drop != null) Destroy(drop.gameObject);
        }
        for (int i = YardFarmPlot.ActivePlots.Count - 1; i >= 0; i--)
        {
            YardFarmPlot plot = YardFarmPlot.ActivePlots[i];
            YardFarmPlot.ActivePlots.RemoveAt(i);
            if (plot != null) Destroy(plot.gameObject);
        }
        for (int i = YardBuild.ActivePieces.Count - 1; i >= 0; i--)
        {
            YardBuild piece = YardBuild.ActivePieces[i];
            YardBuild.ActivePieces.RemoveAt(i);
            if (piece != null) Destroy(piece.gameObject);
        }

        int restoredSeed;
        int restoredGenerator;
        YardSave.ResolveWorldSeed(slot, out restoredSeed, out restoredGenerator);
        WorldSeed = restoredSeed;
        GeneratorVersion = restoredGenerator;
        seedChosen = true;
        LogSeed();
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        if (slot.hasChunks && slot.chunks != null)
        {
            for (int i = 0; i < slot.chunks.Count; i++)
            {
                YardSave.ChunkData cd = slot.chunks[i];
                if (cd == null || !cd.HasChanges()) continue;
                savedChunks[new ChunkCoord(cd.cx, cd.cy)] = cd;
            }
        }
        else if (slot.hasWorld)
        {
            // Graceful migration from v2 single-yard saves into chunks.
            var origin = new YardSave.ChunkData { cx = 0, cy = 0 };
            if (slot.trees != null) origin.trees.AddRange(slot.trees);
            if (slot.brokenBushes != null) origin.brokenBushes.AddRange(slot.brokenBushes);
            if (slot.brokenBoulders != null) origin.brokenBoulders.AddRange(slot.brokenBoulders);
            if (slot.takenPickups != null) origin.takenPickups.AddRange(slot.takenPickups);
            if (origin.HasChanges()) savedChunks[new ChunkCoord(0, 0)] = origin;

            if (slot.campfires != null)
            {
                for (int i = 0; i < slot.campfires.Count; i++)
                {
                    YardSave.CampData camp = slot.campfires[i];
                    if (camp == null) continue;
                    ChunkCoord cc = WorldToChunk(new Vector2(camp.x, camp.y));
                    YardSave.ChunkData target;
                    if (!savedChunks.TryGetValue(cc, out target))
                    {
                        target = new YardSave.ChunkData { cx = cc.x, cy = cc.y };
                        savedChunks[cc] = target;
                    }
                    target.campfires.Add(camp);
                }
            }
            Debug.Log("Migrated legacy v" + slot.version + " world save into chunk data.");
        }

        started = true;
        player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        if (player != null && UsesBiomes)
        {
            // Saves from before the world edge, or from the larger world, may be outside this world.
            Vector3 saved = player.transform.position;
            var savedFeet = new Vector2(saved.x, saved.y - tile);
            if (YardWorldBounds.IsDeepOceanBorder(savedFeet))
            {
                Vector2 dry = YardWorldBounds.FindDryLandInside(WorldSeed, savedFeet);
                player.transform.position = new Vector3(dry.x, dry.y + tile, saved.z);
                Debug.Log("World edge: the saved player position was outside the world or in the ocean, so the player was moved to nearby land.");
            }
        }
        Vector2 pos = player != null ? player.Feet() : Vector2.zero;
        ChunkCoord pc = WorldToChunk(pos);
        LoadedChunk center = BeginLoadChunk(pc);
        FinishSpawning(center);
        StreamAround(pos);
        EnsureOceanBackdrop();
        LogWorldBounds();
    }

    // Tree canopy fade when the player walks behind a standing pine tree.
    // Only checks chunks near the player rather than every tree in the world.
    void LateUpdate()
    {
        if (!started) return;
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;

        Vector2 feet = player.Feet();
        FillNearbyChunks(feet, tile * 8f, canopyChunks);
        float maxRangeSq = (tile * 10f) * (tile * 10f);

        for (int c = 0; c < canopyChunks.Count; c++)
        {
            LoadedChunk chunk = canopyChunks[c];
            List<SpriteRenderer> renderers = chunk.treeRenderers;
            List<YardTree> treeList = chunk.trees;
            int count = renderers.Count;
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || sr.sprite == null) continue;
                sr.sortingOrder = YardFit.FootOrder(sr.bounds.min.y);
                YardTree felled = i < treeList.Count ? treeList[i] : sr.GetComponent<YardTree>();
                if (felled != null && felled.Down)
                {
                    if (sr.color.a < 0.999f)
                    {
                        Color solid = sr.color;
                        solid.a = 1f;
                        sr.color = solid;
                    }
                    continue;
                }
                float alpha = 1f;
                Vector3 tp = sr.transform.position;
                float dx = feet.x - tp.x;
                float dy = feet.y - tp.y;
                if (dx * dx + dy * dy < maxRangeSq)
                {
                    float rise = feet.y - sr.bounds.min.y;
                    float halfW = sr.bounds.extents.x;
                    if (sr.sprite.rect.width >= 200f) halfW *= 148f / 256f;
                    float height = sr.bounds.size.y;
                    if (rise > tile * 0.08f && rise < height && Mathf.Abs(feet.x - sr.bounds.center.x) < halfW)
                    {
                        float nx = Mathf.Abs(feet.x - sr.bounds.center.x) / Mathf.Max(0.0001f, halfW);
                        float ny = rise / Mathf.Max(0.0001f, height);
                        float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                        alpha = Mathf.Lerp(0.32f, 1f, dist);
                    }
                }
                if (Mathf.Abs(sr.color.a - alpha) > 0.005f)
                {
                    Color tint = sr.color;
                    tint.a = alpha;
                    sr.color = tint;
                }
            }
        }
    }
}
