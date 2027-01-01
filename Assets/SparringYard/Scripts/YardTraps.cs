using System.Collections.Generic;
using UnityEngine;

// Snares catch small animals (rabbits). Caltrops slow enemies that walk over them.
// Placeholder sprites only.
public class YardTraps : MonoBehaviour
{
    class Trap
    {
        public string kind;
        public Vector2 pos;
        public bool sprung;
        public int usesLeft;
        public GameObject go;
        public SpriteRenderer sr;
    }

    static YardTraps current;
    readonly List<Trap> traps = new List<Trap>();
    float checkTimer;

    public static YardTuning.TrapsGroup T
    {
        get
        {
            if (YardTuning.Current.traps == null) YardTuning.Current.traps = new YardTuning.TrapsGroup();
            return YardTuning.Current.traps;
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
        if (FindObjectOfType<YardTraps>() != null) return;
        current = new GameObject("YardTraps").AddComponent<YardTraps>();
    }

    void Awake() { current = this; }

    static float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    public static bool TryPlace(TopDownWalker walker, string kind)
    {
        if (!T.enabled || walker == null) return false;
        if (current == null) current = FindObjectOfType<YardTraps>();
        if (current == null) return false;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return false;
        if (Vector2.Distance(at, walker.Feet()) > Tile * Mathf.Max(1f, T.placeRangeTiles))
        {
            YardHud.ShowMessage("Too far away to place that.");
            return false;
        }
        current.Add(kind, at, false, kind == "caltrops" ? Mathf.Max(1, T.caltropUses) : 1);
        YardHud.ShowMessage(kind == "snare" ? "Snare set." : "Caltrops placed.");
        return true;
    }

    Trap Add(string kind, Vector2 pos, bool sprung, int uses)
    {
        var go = new GameObject(kind == "snare" ? "Snare" : "Caltrops");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        float size = Tile * 0.7f;
        go.transform.localScale = new Vector3(size, size, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Placeholder(kind);
        sr.sortingOrder = 2;
        YardCozyArt.AttachProp(go, kind == "snare" ? "snare" : "caltrops");
        var trap = new Trap { kind = kind, pos = pos, sprung = sprung, usesLeft = uses, go = go, sr = sr };
        if (sprung) sr.color = new Color(0.7f, 0.55f, 0.45f, 1f);
        traps.Add(trap);
        return trap;
    }

    void Update()
    {
        if (!T.enabled) return;
        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f) return;
        checkTimer = Mathf.Max(0.05f, T.checkSeconds);
        CheckSnares();
        Collect();
    }

    void CheckSnares()
    {
        float radius = Tile * Mathf.Max(0.1f, T.snareRadiusTiles);
        foreach (YardAnimal animal in FindObjectsOfType<YardAnimal>())
        {
            if (animal == null || !animal.Alive || animal.State == null || animal.State.kind == YardAnimal.Deer) continue;
            foreach (Trap trap in traps)
            {
                if (trap.kind != "snare" || trap.sprung) continue;
                Vector2 ground = new Vector2(animal.State.x, animal.State.y);
                if (Vector2.Distance(ground, trap.pos) > radius) continue;
                trap.sprung = true;
                trap.sr.color = new Color(0.7f, 0.55f, 0.45f, 1f);
                animal.Hit(9999);
                break;
            }
        }
    }

    void Collect()
    {
        if (!Input.GetKeyDown(KeyCode.E) || YardInteract.EConsumedFor(YardInteract.EKind.Trap) || YardInteract.BlocksWorldE) return;
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        YardPack pack = FindObjectOfType<YardPack>();
        if (player == null || pack == null) return;
        Trap best = null;
        float bestD = Tile * Mathf.Max(0.5f, T.collectRangeTiles);
        foreach (Trap trap in traps)
        {
            float d = Vector2.Distance(player.Feet(), trap.pos);
            if (d <= bestD) { bestD = d; best = trap; }
        }
        if (best == null) return;
        YardInteract.ConsumeE();
        if (best.kind == "snare" && best.sprung)
        {
            int meat = Mathf.Max(0, T.snareMeat);
            for (int i = 0; i < meat; i++)
                if (!pack.Give("rawmeat", 1)) YardTwig.SpawnDropped(player.Feet(), "rawmeat", 1, -1, -1, null, Color.white);
            if (!pack.Give("snare", 1)) YardTwig.SpawnDropped(player.Feet(), "snare", 1, -1, -1, null, Color.white);
            YardHud.ShowMessage(meat > 0 ? "Collected the snare and " + meat + " raw meat." : "Collected the snare.");
        }
        else
        {
            if (!pack.Give(best.kind, 1)) YardTwig.SpawnDropped(player.Feet(), best.kind, 1, -1, -1, null, Color.white);
            YardHud.ShowMessage(best.kind == "snare" ? "Picked up the snare." : "Picked up the caltrops.");
        }
        Destroy(best.go);
        traps.Remove(best);
    }

    public static bool TryNearestTrapDistance(Vector2 playerPos, out float distance)
    {
        distance = 0f;
        if (!T.enabled || current == null) return false;
        float best = Tile * Mathf.Max(0.5f, T.collectRangeTiles);
        bool found = false;
        foreach (Trap trap in current.traps)
        {
            float d = Vector2.Distance(playerPos, trap.pos);
            if (d <= best) { best = d; found = true; }
        }
        distance = best;
        return found;
    }

    public static float SpeedMultiplier(Vector2 position)
    {
        if (!T.enabled || current == null) return 1f;
        float radius = Tile * Mathf.Max(0.1f, T.caltropRadiusTiles);
        foreach (Trap trap in current.traps)
        {
            if (trap.kind != "caltrops" || trap.usesLeft <= 0) continue;
            if (Vector2.Distance(position, trap.pos) <= radius)
                return Mathf.Clamp(T.caltropSpeedMultiplier, 0.05f, 1f);
        }
        return 1f;
    }

    public static void Capture(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.traps = new List<YardSave.TrapData>();
        if (current == null) return;
        foreach (Trap trap in current.traps)
            slot.traps.Add(new YardSave.TrapData { kind = trap.kind, x = trap.pos.x, y = trap.pos.y, sprung = trap.sprung, usesLeft = trap.usesLeft });
    }

    public static void Restore(YardSave.Slot slot)
    {
        if (current == null) current = FindObjectOfType<YardTraps>();
        if (current == null || slot == null) return;
        foreach (Trap trap in current.traps) if (trap.go != null) Destroy(trap.go);
        current.traps.Clear();
        if (slot.traps == null) return;
        foreach (YardSave.TrapData d in slot.traps)
            if (d != null) current.Add(d.kind, new Vector2(d.x, d.y), d.sprung, d.usesLeft);
    }

    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    static Sprite Placeholder(string kind)
    {
        Sprite s;
        if (sprites.TryGetValue(kind, out s) && s != null) return s;
        const int n = 16;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
        if (kind == "snare")
        {
            Color rope = new Color(0.76f, 0.66f, 0.42f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - 7.5f, dy = y - 7.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 4.2f && r < 6.2f) px[y * n + x] = rope;
                }
        }
        else
        {
            Color iron = new Color(0.35f, 0.35f, 0.38f, 1f);
            int[] cx = { 4, 11, 7, 3, 12 };
            int[] cy = { 4, 5, 8, 11, 12 };
            for (int k = 0; k < cx.Length; k++)
                for (int y = cy[k] - 1; y <= cy[k] + 1; y++)
                    for (int x = cx[k] - 1; x <= cx[k] + 1; x++)
                        if (x >= 0 && y >= 0 && x < n && y < n && (x == cx[k] || y == cy[k])) px[y * n + x] = iron;
        }
        tex.SetPixels(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        sprites[kind] = s;
        return s;
    }
}
