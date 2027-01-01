using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Full-screen world map with fog of war, opened and closed with M (Esc also closes it).
//
//   Terrain   simple colors sampled from the world generator (biomes, lakes, rivers and the
//             ocean border), one pixel per mapTilesPerPixel tiles, built lazily a few chunks
//             per frame and cached per chunk.
//   Fog       one bit per fog cell (fogCellTiles x fogCellTiles tiles), stored per chunk and
//             saved as base64. Cells within fogRevealRadiusTiles of the player are revealed.
//   Markers   RevealLocation(id, position, icon) puts an icon on the map above the fog.
//   Edge      with the world edge on, the map covers the land plus its ocean border and stops
//             there. Without an edge (old saves from before world seeds) it shows only the
//             explored area.
//
// Depends on card/world-edge-small (YardWorldBounds). Works with card/world-edge-large too,
// because every size comes from YardWorldBounds.
[DefaultExecutionOrder(600)]
public class YardWorldMap : MonoBehaviour
{
    public static YardWorldMap Current { get; private set; }

    static YardSave.Slot pendingRestore;
    static bool pendingRestoreSet;

    static int closedFrame = -1;
    static int openedFrame = -1;

    // True while the map is open, and on the frame it opens or closes, so the same key press
    // or click is not also used by the game underneath.
    public static bool BlocksInput
    {
        get
        {
            if (Current != null && Current.open) return true;
            return closedFrame == Time.frameCount || openedFrame == Time.frameCount;
        }
    }

    public static bool IsOpen { get { return Current != null && Current.open; } }

    static YardTuning.MapGroup T
    {
        get
        {
            YardTuning.MapGroup m = YardTuning.Current.map;
            return m != null ? m : fallback;
        }
    }
    static readonly YardTuning.MapGroup fallback = new YardTuning.MapGroup();

    // ---------------------------------------------------------------- data

    struct ChunkKey : IEquatable<ChunkKey>
    {
        public readonly int x;
        public readonly int y;
        public ChunkKey(int x, int y) { this.x = x; this.y = y; }
        public bool Equals(ChunkKey o) { return x == o.x && y == o.y; }
        public override bool Equals(object o) { return o is ChunkKey k && Equals(k); }
        public override int GetHashCode() { unchecked { return (x * 397) ^ y; } }
    }

    class FogChunk
    {
        public int cells;
        public float cellTiles;
        public int chunkTiles;
        public byte[] bits;
    }

    class Marker
    {
        public string id;
        public Vector2 position;
        public Sprite icon;
        public string iconName;
        public RectTransform rect;
        public Image image;
    }

    readonly Dictionary<ChunkKey, FogChunk> fog = new Dictionary<ChunkKey, FogChunk>();
    readonly Dictionary<ChunkKey, Color[]> terrain = new Dictionary<ChunkKey, Color[]>();
    readonly List<Marker> markers = new List<Marker>();

    bool restored;
    bool fogDirty;
    bool viewDirty = true;
    bool terrainDirty;

    // Fog extent in fog cells (min inclusive, max exclusive), including a margin.
    bool hasExplored;
    int exploredMinX, exploredMinY, exploredMaxX, exploredMaxY;

    // Current view in tiles (min inclusive, max exclusive).
    float viewMinX, viewMinY, viewMaxX, viewMaxY;
    int texW, texH;
    int builtTexW, builtTexH;
    float tilesPerPixel = 2f;
    int terrainChunkPixels = 16;

    Texture2D terrainTexture;
    Texture2D fogTexture;
    Color[] terrainPixels;
    Color[] fogPixels;
    Sprite arrowSprite;
    Texture2D arrowTexture;
    Sprite placeholderIcon;
    Texture2D placeholderTexture;

    bool open;
    TopDownWalker player;
    float revealTimer;

    // UI
    GameObject canvasGo;
    RectTransform area;
    RectTransform mapRect;
    RawImage terrainImage;
    RawImage fogImage;
    RectTransform arrowRect;
    Text hintText;
    Font font;

    // ---------------------------------------------------------------- lifecycle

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
        if (UnityEngine.Object.FindObjectOfType<YardWorldMap>() != null) return;
        var go = new GameObject("YardWorldMap");
        go.AddComponent<YardWorldMap>();
    }

    void Awake()
    {
        Current = this;
    }

    void Start()
    {
        // Runs after YardSaveRunner (execution order 500) has restored a Continue save.
        if (!restored)
        {
            if (pendingRestoreSet)
            {
                pendingRestoreSet = false;
                RestoreFromSave(pendingRestore);
                pendingRestore = null;
            }
            else
            {
                restored = true;
            }
        }
    }

    void OnDestroy()
    {
        if (open) open = false;
        if (Current == this) Current = null;
        ReleaseTexture(ref terrainTexture);
        ReleaseTexture(ref fogTexture);
        if (arrowSprite != null) { Destroy(arrowTexture); Destroy(arrowSprite); }
        if (placeholderIcon != null) { Destroy(placeholderTexture); Destroy(placeholderIcon); }
    }

    static void ReleaseTexture(ref Texture2D t)
    {
        if (t != null) Destroy(t);
        t = null;
    }

    // ---------------------------------------------------------------- public API

    // Puts an icon on the world map at a world position. The icon shows even where the map is
    // still fogged. Calling it again with the same id moves that icon (and replaces its icon
    // when a new one is given). A null icon uses a placeholder marker. Revealed locations are saved.
    public static void RevealLocation(string id, Vector2 position, Sprite icon)
    {
        if (Current == null)
        {
            Debug.LogWarning("RevealLocation: the world map is not running in this scene.");
            return;
        }
        Current.SetMarker(id, position, icon);
    }

    // Removes a previously revealed location. Returns true if it existed.
    public static bool ForgetLocation(string id)
    {
        if (Current == null || string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < Current.markers.Count; i++)
        {
            if (Current.markers[i].id != id) continue;
            if (Current.markers[i].rect != null) Destroy(Current.markers[i].rect.gameObject);
            Current.markers.RemoveAt(i);
            return true;
        }
        return false;
    }

    public static void Open()
    {
        if (Current != null) Current.SetOpen(true);
    }

    public static void Close()
    {
        if (Current != null) Current.SetOpen(false);
    }

    void SetMarker(string id, Vector2 position, Sprite icon)
    {
        if (string.IsNullOrEmpty(id)) id = "location";
        Marker m = null;
        for (int i = 0; i < markers.Count; i++)
            if (markers[i].id == id) { m = markers[i]; break; }
        if (m == null)
        {
            m = new Marker { id = id };
            markers.Add(m);
        }
        m.position = position;
        if (icon != null || m.icon == null)
        {
            m.icon = icon != null ? icon : PlaceholderIcon();
            m.iconName = icon != null ? icon.name : "";
        }
        if (open) viewDirty = true;
    }

    // ---------------------------------------------------------------- update

    void Update()
    {
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();

        // Fog clears as the player explores, whether or not the map is open.
        revealTimer -= Time.deltaTime;
        if (revealTimer <= 0f)
        {
            revealTimer = Mathf.Max(0.05f, T.fogUpdateSeconds);
            RevealAroundPlayer();
        }

        HandleKeys();

        if (!open) return;
        if (player != null && (!player.Alive || YardDeath.InDeath))
        {
            SetOpen(false);
            return;
        }

        BuildTerrainStep();
        if (viewDirty) RebuildView();
        else if (terrainDirty || fogDirty) RefreshTextures();
        UpdateOverlays();
    }

    void HandleKeys()
    {
        YardTuning.DebugGroup debug = YardTuning.Current.debug;
        if (debug != null && debug.debugMapRevealLocation && Input.GetKeyDown(KeyCode.F10))
            DebugReveal();

        bool mPressed = Input.GetKeyDown(KeyCode.M);
        bool escPressed = Input.GetKeyDown(KeyCode.Escape);

        if (open)
        {
            if (mPressed || escPressed) SetOpen(false);
            return;
        }

        if (!mPressed) return;
        if (player == null || !player.Alive || YardDeath.InDeath || YardSleep.IsSleeping) return;
        if (YardSkills.BlocksInput) return;
        SetOpen(true);
    }

    void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        if (value)
        {
            openedFrame = Time.frameCount;
            if (canvasGo == null) BuildUi();
            canvasGo.SetActive(true);
            RevealAroundPlayer();
            viewDirty = true;
        }
        else
        {
            closedFrame = Time.frameCount;
            if (canvasGo != null) canvasGo.SetActive(false);
        }
    }

    // DEBUG ONLY: reveals a test location a short distance from the player.
    int debugRevealCount;
    void DebugReveal()
    {
        if (player == null) return;
        float tile = YardWorldBounds.TileWorld;
        Vector2 dir = player.AimDirection();
        Vector2 pos = (Vector2)player.Feet() + dir * Mathf.Max(1f, T.debugRevealDistanceTiles) * tile;
        debugRevealCount++;
        string id = "debug-" + debugRevealCount;
        RevealLocation(id, pos, null);
        Debug.Log("DEBUG map: RevealLocation(\"" + id + "\") at " + pos + ". Open the map with M to see the marker on top of the fog.");
    }

    // ---------------------------------------------------------------- fog

    static int ChunkTiles { get { return YardWorldBounds.ChunkSizeTiles; } }

    static float FogCellTiles
    {
        get
        {
            float c = Mathf.Max(0.5f, T.fogCellTiles);
            return Mathf.Min(c, ChunkTiles);
        }
    }

    static int FogCellsPerChunk
    {
        get { return Mathf.Max(1, Mathf.CeilToInt(ChunkTiles / FogCellTiles)); }
    }

    static float ChunkMinTile(int c) { return (c - 0.5f) * ChunkTiles; }

    static int FogCellOf(float tileCoord)
    {
        return Mathf.FloorToInt(tileCoord / FogCellTiles);
    }

    bool IsExploredCell(int gx, int gy)
    {
        float cell = FogCellTiles;
        float tx = (gx + 0.5f) * cell;
        float ty = (gy + 0.5f) * cell;
        int cx = YardWorldBounds.TileToChunk(tx);
        int cy = YardWorldBounds.TileToChunk(ty);
        FogChunk fc;
        if (!fog.TryGetValue(new ChunkKey(cx, cy), out fc)) return false;
        int n = fc.cells;
        int lx = Mathf.Clamp(Mathf.FloorToInt((tx - ChunkMinTile(cx)) / fc.cellTiles), 0, n - 1);
        int ly = Mathf.Clamp(Mathf.FloorToInt((ty - ChunkMinTile(cy)) / fc.cellTiles), 0, n - 1);
        int index = ly * n + lx;
        return (fc.bits[index >> 3] & (1 << (index & 7))) != 0;
    }

    void SetExploredCell(int gx, int gy)
    {
        float cell = FogCellTiles;
        float tx = (gx + 0.5f) * cell;
        float ty = (gy + 0.5f) * cell;
        int cx = YardWorldBounds.TileToChunk(tx);
        int cy = YardWorldBounds.TileToChunk(ty);
        var key = new ChunkKey(cx, cy);
        FogChunk fc;
        if (!fog.TryGetValue(key, out fc))
        {
            int n = FogCellsPerChunk;
            fc = new FogChunk { cells = n, cellTiles = cell, chunkTiles = ChunkTiles, bits = new byte[(n * n + 7) / 8] };
            fog[key] = fc;
        }
        int m = fc.cells;
        int lx = Mathf.Clamp(Mathf.FloorToInt((tx - ChunkMinTile(cx)) / fc.cellTiles), 0, m - 1);
        int ly = Mathf.Clamp(Mathf.FloorToInt((ty - ChunkMinTile(cy)) / fc.cellTiles), 0, m - 1);
        int index = ly * m + lx;
        int mask = 1 << (index & 7);
        if ((fc.bits[index >> 3] & mask) != 0) return;
        fc.bits[index >> 3] |= (byte)mask;
        fogDirty = true;
        NoteExplored(gx, gy);
    }

    void NoteExplored(int gx, int gy)
    {
        int margin = Mathf.Max(0, T.exploredMarginCells);
        if (!hasExplored)
        {
            hasExplored = true;
            exploredMinX = gx - margin;
            exploredMinY = gy - margin;
            exploredMaxX = gx + 1 + margin;
            exploredMaxY = gy + 1 + margin;
            viewDirty = true;
            return;
        }
        bool grew = false;
        if (gx - margin < exploredMinX) { exploredMinX = gx - margin; grew = true; }
        if (gy - margin < exploredMinY) { exploredMinY = gy - margin; grew = true; }
        if (gx + 1 + margin > exploredMaxX) { exploredMaxX = gx + 1 + margin; grew = true; }
        if (gy + 1 + margin > exploredMaxY) { exploredMaxY = gy + 1 + margin; grew = true; }
        if (grew && !YardWorldBounds.Enabled) viewDirty = true;
    }

    void RevealAroundPlayer()
    {
        if (player == null || !restored) return;
        if (!player.Alive) return;
        Vector2 p = YardWorldBounds.WorldToTile(player.Feet());
        float radius = Mathf.Max(1f, T.fogRevealRadiusTiles);
        float cell = FogCellTiles;
        int minX = FogCellOf(p.x - radius);
        int maxX = FogCellOf(p.x + radius);
        int minY = FogCellOf(p.y - radius);
        int maxY = FogCellOf(p.y + radius);
        float reach = radius + cell * 0.5f;
        for (int gy = minY; gy <= maxY; gy++)
        {
            for (int gx = minX; gx <= maxX; gx++)
            {
                float dx = (gx + 0.5f) * cell - p.x;
                float dy = (gy + 0.5f) * cell - p.y;
                if (dx * dx + dy * dy > reach * reach) continue;
                if (YardWorldBounds.Enabled)
                {
                    // Nothing beyond the outer ocean edge is ever shown.
                    float cx = (gx + 0.5f) * cell;
                    float cy = (gy + 0.5f) * cell;
                    if (cx < YardWorldBounds.OuterMinTile || cx >= YardWorldBounds.OuterMaxTile) continue;
                    if (cy < YardWorldBounds.OuterMinTile || cy >= YardWorldBounds.OuterMaxTile) continue;
                }
                SetExploredCell(gx, gy);
            }
        }
    }

    static Color Mix(Color a, Color b, float t)
    {
        return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1f);
    }

    // ---------------------------------------------------------------- terrain

    static float SampleTiles
    {
        get { return Mathf.Max(1f, T.mapTilesPerPixel); }
    }

    int TerrainSeed
    {
        get { return YardChunks.Current != null ? YardChunks.Current.WorldSeed : 0; }
    }

    bool BiomeWorld
    {
        get { return YardChunks.Current != null && YardChunks.Current.UsesBiomes; }
    }

    Color TerrainColorAt(float tx, float ty)
    {
        if (!BiomeWorld) return T.legacyGroundColor;
        YardWorldGen.Sample s = YardWorldGen.At(TerrainSeed, tx, ty);
        Color over = YardWorldGen.GroundColor(s);
        Color c = T.grassColor;
        if (over.a > 0f)
        {
            c = new Color(
                c.r + (over.r - c.r) * over.a,
                c.g + (over.g - c.g) * over.a,
                c.b + (over.b - c.b) * over.a,
                1f);
        }
        if (s.water >= 0.75f) c = Mix(c, T.deepWaterColor, 0.6f);
        c.a = 1f;
        return c;
    }

    // Terrain pixels of one chunk, terrainChunkPixels x terrainChunkPixels, row 0 at the bottom.
    Color[] BuildChunkTerrain(ChunkKey key)
    {
        int n = terrainChunkPixels;
        var pixels = new Color[n * n];
        float step = ChunkTiles / (float)n;
        float minX = ChunkMinTile(key.x);
        float minY = ChunkMinTile(key.y);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                pixels[y * n + x] = TerrainColorAt(minX + (x + 0.5f) * step, minY + (y + 0.5f) * step);
        return pixels;
    }

    // Chunk range that covers the current view.
    void ViewChunkRange(out int minCx, out int minCy, out int maxCx, out int maxCy)
    {
        minCx = YardWorldBounds.TileToChunk(viewMinX);
        minCy = YardWorldBounds.TileToChunk(viewMinY);
        maxCx = YardWorldBounds.TileToChunk(viewMaxX - 0.001f);
        maxCy = YardWorldBounds.TileToChunk(viewMaxY - 0.001f);
    }

    void BuildTerrainStep()
    {
        if (terrainTexture == null) return;
        int budget = Mathf.Max(1, T.mapChunksPerFrame);
        int minCx, minCy, maxCx, maxCy;
        ViewChunkRange(out minCx, out minCy, out maxCx, out maxCy);
        for (int cy = minCy; cy <= maxCy && budget > 0; cy++)
        {
            for (int cx = minCx; cx <= maxCx && budget > 0; cx++)
            {
                var key = new ChunkKey(cx, cy);
                if (terrain.ContainsKey(key)) continue;
                terrain[key] = BuildChunkTerrain(key);
                budget--;
                terrainDirty = true;
            }
        }
    }

    // ---------------------------------------------------------------- view

    void ChooseView()
    {
        float cell = FogCellTiles;
        if (YardWorldBounds.Enabled)
        {
            Vector2 min, max;
            YardWorldBounds.GetOuterBoundsTiles(out min, out max);
            viewMinX = min.x;
            viewMinY = min.y;
            viewMaxX = max.x;
            viewMaxY = max.y;
        }
        else
        {
            if (!hasExplored && player != null)
            {
                Vector2 p = YardWorldBounds.WorldToTile(player.Feet());
                int gx = FogCellOf(p.x);
                int gy = FogCellOf(p.y);
                int margin = Mathf.Max(0, T.exploredMarginCells) + 2;
                exploredMinX = gx - margin; exploredMinY = gy - margin;
                exploredMaxX = gx + 1 + margin; exploredMaxY = gy + 1 + margin;
                hasExplored = true;
            }
            // Square view around the explored area so the map keeps its shape.
            float minX = exploredMinX * cell, maxX = exploredMaxX * cell;
            float minY = exploredMinY * cell, maxY = exploredMaxY * cell;
            float size = Mathf.Max(maxX - minX, maxY - minY);
            size = Mathf.Max(size, ChunkTiles);
            float cx = (minX + maxX) * 0.5f;
            float cy = (minY + maxY) * 0.5f;
            viewMinX = cx - size * 0.5f;
            viewMaxX = cx + size * 0.5f;
            viewMinY = cy - size * 0.5f;
            viewMaxY = cy + size * 0.5f;
        }

        float span = Mathf.Max(viewMaxX - viewMinX, viewMaxY - viewMinY);
        int maxSize = Mathf.Clamp(T.mapMaxTextureSize, 128, 4096);
        tilesPerPixel = SampleTiles;
        while (span / tilesPerPixel > maxSize) tilesPerPixel *= 2f;
        texW = Mathf.Max(1, Mathf.CeilToInt((viewMaxX - viewMinX) / tilesPerPixel));
        texH = Mathf.Max(1, Mathf.CeilToInt((viewMaxY - viewMinY) / tilesPerPixel));
        terrainChunkPixels = Mathf.Clamp(Mathf.RoundToInt(ChunkTiles / SampleTiles), 4, 64);
    }

    void RebuildView()
    {
        viewDirty = false;
        float oldMinX = viewMinX, oldMinY = viewMinY, oldMaxX = viewMaxX, oldMaxY = viewMaxY;
        ChooseView();
        bool resized = terrainTexture == null || builtTexW != texW || builtTexH != texH;
        if (resized || oldMinX != viewMinX || oldMinY != viewMinY || oldMaxX != viewMaxX || oldMaxY != viewMaxY || terrainPixels == null)
        {
            if (resized)
            {
                ReleaseTexture(ref terrainTexture);
                ReleaseTexture(ref fogTexture);
                terrainTexture = NewTexture(texW, texH);
                builtTexW = texW;
                builtTexH = texH;
                fogTexture = NewTexture(texW, texH);
                if (terrainImage != null) terrainImage.texture = terrainTexture;
                if (fogImage != null) fogImage.texture = fogTexture;
            }
            terrainPixels = new Color[texW * texH];
            fogPixels = new Color[texW * texH];
            terrainDrawn = false;
        }
        RefreshTextures();
        LayoutMapRect();
    }

    static Texture2D NewTexture(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    void RefreshTextures()
    {
        if (terrainTexture == null || terrainPixels == null) return;
        int n = terrainChunkPixels;
        Color missing = T.unbuiltColor;
        Color fogColor = T.fogColor;
        float cell = FogCellTiles;
        bool wantTerrain = terrainDirty || terrainDrawn == false;
        for (int y = 0; y < texH; y++)
        {
            float ty = viewMinY + (y + 0.5f) * tilesPerPixel;
            int cy = YardWorldBounds.TileToChunk(ty);
            int gy = Mathf.FloorToInt(ty / cell);
            for (int x = 0; x < texW; x++)
            {
                float tx = viewMinX + (x + 0.5f) * tilesPerPixel;
                int i = y * texW + x;
                if (wantTerrain)
                {
                    int cx = YardWorldBounds.TileToChunk(tx);
                    Color[] chunk;
                    if (terrain.TryGetValue(new ChunkKey(cx, cy), out chunk))
                    {
                        int lx = Mathf.Clamp(Mathf.FloorToInt((tx - ChunkMinTile(cx)) / ChunkTiles * n), 0, n - 1);
                        int ly = Mathf.Clamp(Mathf.FloorToInt((ty - ChunkMinTile(cy)) / ChunkTiles * n), 0, n - 1);
                        terrainPixels[i] = chunk[ly * n + lx];
                    }
                    else terrainPixels[i] = missing;
                }
                int gx = Mathf.FloorToInt(tx / cell);
                fogPixels[i] = IsExploredCell(gx, gy) ? Color.clear : fogColor;
            }
        }
        if (wantTerrain)
        {
            terrainTexture.SetPixels(terrainPixels);
            terrainTexture.Apply();
            terrainDrawn = true;
        }
        fogTexture.SetPixels(fogPixels);
        fogTexture.Apply();
        terrainDirty = false;
        fogDirty = false;
    }
    bool terrainDrawn;

    // ---------------------------------------------------------------- UI

    void BuildUi()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        canvasGo = new GameObject("WorldMapCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Mathf.Max(0, T.mapCanvasOrder);
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform bg = MakeRect("Background", canvasGo.transform);
        Stretch(bg, 0f);
        var bgImage = bg.gameObject.AddComponent<Image>();
        bgImage.color = T.backgroundColor;
        bgImage.raycastTarget = true;

        Text title = MakeText("Title", canvasGo.transform, "World Map", 40, TextAnchor.UpperCenter);
        RectTransform tr = title.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.offsetMin = new Vector2(0f, -70f);
        tr.offsetMax = new Vector2(0f, -16f);

        hintText = MakeText("Hint", canvasGo.transform, "", 24, TextAnchor.LowerCenter);
        RectTransform hr = hintText.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.offsetMin = new Vector2(0f, 12f);
        hr.offsetMax = new Vector2(0f, 56f);

        // Square area that holds the map, leaving room for the title and hint.
        area = MakeRect("MapArea", canvasGo.transform);
        area.anchorMin = new Vector2(0.04f, 0.08f);
        area.anchorMax = new Vector2(0.96f, 0.90f);
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
        var fitter = area.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 1f;

        mapRect = MakeRect("Map", area);
        mapRect.anchorMin = new Vector2(0.5f, 0.5f);
        mapRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapRect.pivot = new Vector2(0f, 0f);

        RectTransform terrainRect = MakeRect("Terrain", mapRect);
        Stretch(terrainRect, 0f);
        terrainImage = terrainRect.gameObject.AddComponent<RawImage>();
        terrainImage.raycastTarget = false;
        terrainImage.texture = terrainTexture;

        RectTransform border = MakeRect("Border", mapRect);
        Stretch(border, 4f);
        var borderImage = border.gameObject.AddComponent<Image>();
        borderImage.color = T.borderColor;
        borderImage.raycastTarget = false;
        border.SetAsFirstSibling();

        RectTransform fogRect = MakeRect("Fog", mapRect);
        Stretch(fogRect, 0f);
        fogImage = fogRect.gameObject.AddComponent<RawImage>();
        fogImage.raycastTarget = false;
        fogImage.texture = fogTexture;

        canvasGo.SetActive(false);
    }

    static RectTransform MakeRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.transform as RectTransform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt, float outset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(-outset, -outset);
        rt.offsetMax = new Vector2(outset, outset);
    }

    Text MakeText(string name, Transform parent, string text, int size, TextAnchor anchor)
    {
        RectTransform rt = MakeRect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = anchor;
        t.color = T.textColor;
        t.text = text;
        t.raycastTarget = false;
        return t;
    }

    // Fits the (possibly non-square) view inside the square area, keeping tiles square.
    void LayoutMapRect()
    {
        if (mapRect == null || area == null) return;
        Rect r = area.rect;
        float side = Mathf.Min(r.width, r.height);
        if (side <= 1f) side = 800f;
        float spanX = Mathf.Max(0.001f, viewMaxX - viewMinX);
        float spanY = Mathf.Max(0.001f, viewMaxY - viewMinY);
        float scale = side / Mathf.Max(spanX, spanY);
        float w = spanX * scale;
        float h = spanY * scale;
        mapRect.sizeDelta = new Vector2(w, h);
        mapRect.anchoredPosition = new Vector2(-w * 0.5f, -h * 0.5f);
    }

    Vector2 TileToMapLocal(float tx, float ty)
    {
        Vector2 size = mapRect.sizeDelta;
        float u = (tx - viewMinX) / Mathf.Max(0.001f, viewMaxX - viewMinX);
        float v = (ty - viewMinY) / Mathf.Max(0.001f, viewMaxY - viewMinY);
        return new Vector2(u * size.x, v * size.y);
    }

    RectTransform MakeIcon(string name, Sprite sprite, float size, Color color)
    {
        RectTransform rt = MakeRect(name, mapRect);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return rt;
    }

    void UpdateOverlays()
    {
        if (mapRect == null) return;
        LayoutMapRect();

        // Revealed locations, drawn above the fog.
        float markerSize = Mathf.Max(4f, T.markerSizePixels);
        for (int i = 0; i < markers.Count; i++)
        {
            Marker m = markers[i];
            if (m.rect == null)
            {
                m.rect = MakeIcon("Marker " + m.id, m.icon != null ? m.icon : PlaceholderIcon(), markerSize, Color.white);
                m.image = m.rect.GetComponent<Image>();
            }
            if (m.image != null) m.image.sprite = m.icon != null ? m.icon : PlaceholderIcon();
            Vector2 t = YardWorldBounds.WorldToTile(m.position);
            m.rect.anchoredPosition = TileToMapLocal(t.x, t.y);
            bool inside = t.x >= viewMinX && t.x <= viewMaxX && t.y >= viewMinY && t.y <= viewMaxY;
            if (m.rect.gameObject.activeSelf != inside) m.rect.gameObject.SetActive(inside);
            m.rect.SetAsLastSibling();
        }

        // Player arrow on top, showing position and facing.
        if (arrowRect == null)
        {
            arrowRect = MakeIcon("PlayerArrow", ArrowSprite(), Mathf.Max(4f, T.playerArrowSizePixels), T.playerArrowColor);
        }
        if (player != null)
        {
            Vector2 t = YardWorldBounds.WorldToTile(player.Feet());
            arrowRect.anchoredPosition = TileToMapLocal(t.x, t.y);
            Vector2 face = player.AimDirection();
            float angle = Mathf.Atan2(face.y, face.x) / Mathf.Deg2Rad - 90f;
            arrowRect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
        arrowRect.SetAsLastSibling();

        if (hintText != null)
        {
            string hint = "M or Esc: close the map";
            YardTuning.DebugGroup debug = YardTuning.Current.debug;
            if (debug != null && debug.debugMapRevealLocation) hint += "      DEBUG F10: reveal a test location";
            if (!YardWorldBounds.Enabled) hint += "      (no world edge: showing the explored area)";
            hintText.text = hint;
        }
    }

    // Placeholder arrow pointing up, drawn in code.
    Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size;
                float fy = (y + 0.5f) / size;
                // Triangle from the tip at top center to the two bottom corners, with a notch at the back.
                float halfWidth = (1f - fy) * 0.45f;
                float dx = Mathf.Abs(fx - 0.5f);
                bool inside = fy > 0.08f && dx <= halfWidth;
                bool notch = fy < 0.3f && dx < (0.3f - fy) * 0.8f;
                bool outline = fy > 0.02f && dx <= halfWidth + 0.07f && !(fy < 0.3f && dx < (0.3f - fy) * 0.8f - 0.06f);
                Color c = Color.clear;
                if (outline) c = new Color(0.1f, 0.05f, 0.02f, 1f);
                if (inside && !notch) c = Color.white;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        arrowTexture = tex;
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        arrowSprite.name = "MapPlayerArrow";
        return arrowSprite;
    }

    // Placeholder marker: a yellow diamond with a dark outline, drawn in code.
    Sprite PlaceholderIcon()
    {
        if (placeholderIcon != null) return placeholderIcon;
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - size * 0.5f);
                float dy = Mathf.Abs(y + 0.5f - size * 0.5f);
                float d = dx + dy;
                Color c = Color.clear;
                if (d <= 14f) c = new Color(0.15f, 0.08f, 0.02f, 1f);
                if (d <= 10f) c = new Color(1f, 0.82f, 0.2f, 1f);
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        placeholderTexture = tex;
        placeholderIcon = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        placeholderIcon.name = "MapPlaceholderMarker";
        return placeholderIcon;
    }

    // ---------------------------------------------------------------- saving

    public void CaptureToSave(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.hasMap = true;
        slot.mapFogChunkTiles = ChunkTiles;
        slot.mapFogCellTiles = FogCellTiles;
        slot.mapFog = new List<YardSave.MapFogData>();
        foreach (var kvp in fog)
        {
            FogChunk fc = kvp.Value;
            if (fc == null || fc.bits == null) continue;
            slot.mapFog.Add(new YardSave.MapFogData
            {
                cx = kvp.Key.x,
                cy = kvp.Key.y,
                bits = Convert.ToBase64String(fc.bits)
            });
        }
        slot.mapMarkers = new List<YardSave.MapMarkerData>();
        for (int i = 0; i < markers.Count; i++)
        {
            Marker m = markers[i];
            slot.mapMarkers.Add(new YardSave.MapMarkerData
            {
                id = m.id,
                x = m.position.x,
                y = m.position.y,
                icon = m.iconName ?? ""
            });
        }
    }

    public void RestoreFromSave(YardSave.Slot slot)
    {
        restored = true;
        fog.Clear();
        for (int i = markers.Count - 1; i >= 0; i--)
            if (markers[i].rect != null) Destroy(markers[i].rect.gameObject);
        markers.Clear();
        hasExplored = false;
        fogDirty = true;
        viewDirty = true;

        if (slot != null && slot.hasMap)
        {
            int savedChunkTiles = slot.mapFogChunkTiles > 0 ? slot.mapFogChunkTiles : ChunkTiles;
            float savedCell = slot.mapFogCellTiles > 0f ? slot.mapFogCellTiles : FogCellTiles;
            if (slot.mapFog != null)
            {
                for (int i = 0; i < slot.mapFog.Count; i++)
                {
                    YardSave.MapFogData d = slot.mapFog[i];
                    if (d == null || string.IsNullOrEmpty(d.bits)) continue;
                    byte[] bits;
                    try { bits = Convert.FromBase64String(d.bits); }
                    catch (FormatException) { continue; }
                    RestoreFogChunk(d.cx, d.cy, bits, savedChunkTiles, savedCell);
                }
            }
            if (slot.mapMarkers != null)
            {
                for (int i = 0; i < slot.mapMarkers.Count; i++)
                {
                    YardSave.MapMarkerData d = slot.mapMarkers[i];
                    if (d == null) continue;
                    Sprite icon = null;
                    if (!string.IsNullOrEmpty(d.icon)) icon = Resources.Load<Sprite>(d.icon);
                    SetMarker(d.id, new Vector2(d.x, d.y), icon);
                    if (icon == null && !string.IsNullOrEmpty(d.icon))
                        markers[markers.Count - 1].iconName = d.icon;
                }
            }
        }
        RevealAroundPlayer();
    }

    // Restores one saved chunk. If the fog cell or chunk size changed since the save,
    // the explored cells are re-marked by their tile positions.
    void RestoreFogChunk(int cx, int cy, byte[] bits, int savedChunkTiles, float savedCell)
    {
        int savedCells = Mathf.Max(1, Mathf.CeilToInt(savedChunkTiles / Mathf.Max(0.01f, savedCell)));
        bool sameGrid = savedChunkTiles == ChunkTiles && Mathf.Abs(savedCell - FogCellTiles) < 0.0001f;
        if (sameGrid)
        {
            int n = FogCellsPerChunk;
            var key = new ChunkKey(cx, cy);
            var fc = new FogChunk { cells = n, cellTiles = FogCellTiles, chunkTiles = ChunkTiles, bits = new byte[(n * n + 7) / 8] };
            Array.Copy(bits, fc.bits, Math.Min(bits.Length, fc.bits.Length));
            fog[key] = fc;
            float cell = FogCellTiles;
            for (int ly = 0; ly < n; ly++)
            {
                for (int lx = 0; lx < n; lx++)
                {
                    int index = ly * n + lx;
                    if ((index >> 3) >= fc.bits.Length || (fc.bits[index >> 3] & (1 << (index & 7))) == 0) continue;
                    float tx = ChunkMinTile(cx) + (lx + 0.5f) * cell;
                    float ty = ChunkMinTile(cy) + (ly + 0.5f) * cell;
                    NoteExplored(Mathf.FloorToInt(tx / cell), Mathf.FloorToInt(ty / cell));
                }
            }
            return;
        }

        for (int ly = 0; ly < savedCells; ly++)
        {
            for (int lx = 0; lx < savedCells; lx++)
            {
                int index = ly * savedCells + lx;
                if ((index >> 3) >= bits.Length || (bits[index >> 3] & (1 << (index & 7))) == 0) continue;
                float tx = (cx - 0.5f) * savedChunkTiles + (lx + 0.5f) * savedCell;
                float ty = (cy - 0.5f) * savedChunkTiles + (ly + 0.5f) * savedCell;
                SetExploredCell(FogCellOf(tx), FogCellOf(ty));
            }
        }
    }

    // Called by YardSave. The map may not exist yet when a Continue load restores the scene,
    // so the slot is kept until the map starts.
    public static void CaptureSave(YardSave.Slot slot)
    {
        if (Current != null) Current.CaptureToSave(slot);
    }

    public static void RestoreSave(YardSave.Slot slot)
    {
        if (Current != null)
        {
            Current.RestoreFromSave(slot);
            pendingRestoreSet = false;
            return;
        }
        pendingRestore = slot;
        pendingRestoreSet = true;
    }
}
