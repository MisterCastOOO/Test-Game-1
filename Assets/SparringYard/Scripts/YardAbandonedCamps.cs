using System.Collections.Generic;
using UnityEngine;

// Generated abandoned traveler camps. Each camp has a note. Reading the note
// reveals the nearest placed landmark on the map. Placeholder visuals only.
public class YardAbandonedCamps : MonoBehaviour
{
    class Camp
    {
        public string id;
        public Vector2 pos;
        public GameObject go;
    }

    static YardAbandonedCamps current;
    readonly List<Camp> camps = new List<Camp>();
    readonly HashSet<string> read = new HashSet<string>();
    bool planned;
    int plannedSeed;
    float refresh;

    public static YardTuning.AbandonedCampsGroup T
    {
        get
        {
            if (YardTuning.Current.abandonedCamps == null) YardTuning.Current.abandonedCamps = new YardTuning.AbandonedCampsGroup();
            return YardTuning.Current.abandonedCamps;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.abandonedCamps) return;
        if (FindObjectOfType<YardAbandonedCamps>() != null) return;
        current = new GameObject("YardAbandonedCamps").AddComponent<YardAbandonedCamps>();
    }

    void Awake() { current = this; }

    void Update()
    {
        if (!YardTuning.ForestOnly.abandonedCamps) return;
        if (!T.enabled) return;
        refresh -= Time.unscaledDeltaTime;
        if (!planned && refresh <= 0f)
        {
            refresh = 1f;
            Plan();
        }
        ReadNote();
    }

    void Plan()
    {
        YardChunks world = YardChunks.Current;
        if (world == null) return;
        planned = true;
        plannedSeed = world.WorldSeed;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        int chunks = YardWorldBounds.WorldSizeChunks;
        float half = chunks * 32f * tile * 0.5f;
        float margin = (24f + Mathf.Max(0f, T.edgeClearanceTiles)) * tile;
        var plan = YardTuning.ForestOnly.worldPlacement || YardTuning.ForestOnly.generatedTowns ? YardWorldGen.GetPlan(world.WorldSeed) : null;
        var rng = new System.Random(unchecked(world.WorldSeed * 486187739 + 9176));
        int count = Mathf.Max(0, T.campsPer32Chunks);
        if (chunks > 32) count *= 4;
        int made = 0;
        for (int attempt = 0; attempt < count * 40 && made < count; attempt++)
        {
            float x = ((float)rng.NextDouble() * 2f - 1f) * (half - margin);
            float y = ((float)rng.NextDouble() * 2f - 1f) * (half - margin);
            Vector2 p = new Vector2(x, y);
            if (YardWorldGen.IsDeepWater(world.WorldSeed, p, tile)) continue;
            if (plan != null && plan.BlocksScatter(x / tile, y / tile, 2f)) continue;
            bool close = false;
            foreach (Camp c in camps)
                if (Vector2.Distance(c.pos, p) < T.minSpacingTiles * tile) close = true;
            if (close) continue;
            Spawn("abandoned-" + made, p);
            made++;
        }
    }

    void Spawn(string id, Vector2 pos)
    {
        var go = new GameObject("AbandonedCamp");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        go.transform.localScale = new Vector3(tile * 1.4f, tile * 1.4f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Placeholder();
        sr.sortingOrder = YardFit.FootOrder(pos.y);
        camps.Add(new Camp { id = id, pos = pos, go = go });
    }

    void ReadNote()
    {
        if (!Input.GetKeyDown(KeyCode.E) || YardInteract.EConsumedFor(YardInteract.EKind.CampNote) || YardInteract.BlocksWorldE) return;
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Camp best = null;
        float bestD = tile * Mathf.Max(0.5f, T.readRangeTiles);
        foreach (Camp c in camps)
        {
            float d = Vector2.Distance(player.Feet(), c.pos);
            if (d <= bestD) { bestD = d; best = c; }
        }
        if (best == null) return;
        YardInteract.ConsumeE();
        YardChunks world = YardChunks.Current;
        var plan = world != null ? YardWorldGen.GetPlan(world.WorldSeed) : null;
        YardSave.LocationData nearest = null;
        float nd = float.MaxValue;
        if (plan != null)
            foreach (YardSave.LocationData loc in plan.locations)
            {
                if (loc == null) continue;
                float d = Vector2.Distance(best.pos, new Vector2(loc.x, loc.y));
                if (d < nd) { nd = d; nearest = loc; }
            }
        read.Add(best.id);
        if (nearest == null)
        {
            YardHud.ShowMessage("A traveler's note. The writing has faded.");
            return;
        }
        YardWorldMap.RevealLocation("note-" + nearest.id, new Vector2(nearest.x, nearest.y), null);
        string name = string.IsNullOrEmpty(nearest.label) ? nearest.type : nearest.label;
        YardHud.ShowMessage("A traveler's note: \"" + name + " lies nearby.\" Marked on your map.");
    }

    public static bool TryNearestCampDistance(Vector2 playerPos, out float distance)
    {
        distance = 0f;
        if (!T.enabled || current == null) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float best = tile * Mathf.Max(0.5f, T.readRangeTiles);
        bool found = false;
        foreach (Camp c in current.camps)
        {
            float d = Vector2.Distance(playerPos, c.pos);
            if (d <= best) { best = d; found = true; }
        }
        distance = best;
        return found;
    }

    public static void Capture(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.readCampNotes = new List<string>();
        if (current == null) return;
        slot.readCampNotes.AddRange(current.read);
    }

    public static void Restore(YardSave.Slot slot)
    {
        if (current == null) current = FindObjectOfType<YardAbandonedCamps>();
        if (current == null || slot == null) return;
        current.read.Clear();
        if (slot.readCampNotes != null) foreach (string id in slot.readCampNotes) current.read.Add(id);
    }

    static Sprite placeholder;
    static Sprite Placeholder()
    {
        if (placeholder != null) return placeholder;
        const int n = 16;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[n * n];
        Color ash = new Color(0.25f, 0.22f, 0.20f, 1f);
        Color cloth = new Color(0.55f, 0.48f, 0.36f, 1f);
        Color paper = new Color(0.90f, 0.84f, 0.66f, 1f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Color.clear;
                float dx = x - 5f, dy = y - 5f;
                if (dx * dx + dy * dy < 7f) c = ash;
                if (x >= 8 && x <= 14 && y >= 7 && y <= 12) c = cloth;
                if (x >= 10 && x <= 13 && y >= 2 && y <= 5) c = paper;
                px[y * n + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        placeholder = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        return placeholder;
    }
}
