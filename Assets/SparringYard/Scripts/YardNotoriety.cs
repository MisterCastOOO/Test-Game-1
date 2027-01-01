using System.Collections.Generic;
using UnityEngine;

// Stealing and notoriety.
// Generated towns have town-owned containers (placeholder crates). Taking from one raises notoriety,
// more if a townsfolk sees it. Sneaking shortens how far townsfolk notice the player.
// Notoriety is saved and slowly decays. Townsfolk warn, known criminals pay more, and
// above the refusal threshold trainers, the tavern and notice boards refuse service.
public class YardNotoriety : MonoBehaviour
{
    public static YardNotoriety Current { get; private set; }

    class Container
    {
        public string id;
        public string townId;
        public Vector2 position;
        public string itemId;
        public int count;
        public bool emptied;
        public GameObject go;
    }

    static float value;
    static readonly HashSet<string> emptiedIds = new HashSet<string>();
    readonly List<Container> containers = new List<Container>();
    readonly List<YardGeneratedTowns.Town> towns = new List<YardGeneratedTowns.Town>();
    TopDownWalker player;
    float lastMinutes = -1f;
    float warnTimer;
    float scanTimer;
    TextMesh prompt;
    Container nearest;

    public static YardTuning.NotorietyGroup T
    {
        get
        {
            if (YardTuning.Current.notoriety == null) YardTuning.Current.notoriety = new YardTuning.NotorietyGroup();
            return YardTuning.Current.notoriety;
        }
    }

    public static float Value { get { return value; } }
    public static bool IsKnownCriminal { get { return YardTuning.ForestOnly.notoriety && T.enabled && value >= T.criminalThreshold; } }
    public static bool RefusesService { get { return YardTuning.ForestOnly.notoriety && T.enabled && value >= T.refuseServiceThreshold; } }

    public static int PriceFor(int baseCost)
    {
        if (!IsKnownCriminal || baseCost <= 0) return baseCost;
        return Mathf.Max(baseCost + 1, Mathf.CeilToInt(baseCost * Mathf.Max(1f, T.criminalPriceMultiplier)));
    }

    public static string StatusText()
    {
        if (RefusesService) return "Towns refuse to serve you.";
        if (IsKnownCriminal) return "Known criminal: towns charge higher item prices.";
        if (value >= T.warnThreshold) return "Townsfolk are wary of you.";
        return "Minor suspicion.";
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
        if (YardSave.InMenu())
        {
            value = 0f;
            emptiedIds.Clear();
            return;
        }
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.notoriety) return;
        if (FindObjectOfType<YardNotoriety>() != null) return;
        new GameObject("YardNotoriety").AddComponent<YardNotoriety>();
    }

    void Awake() { Current = this; }
    void OnDestroy() { if (Current == this) Current = null; }

    static float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    void Update()
    {
        if (!YardTuning.ForestOnly.notoriety) return;
        if (!T.enabled) return;
        if (player == null) player = FindObjectOfType<TopDownWalker>();
        Decay();

        scanTimer -= Time.deltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = 0.5f;
            SyncContainers();
        }

        nearest = null;
        float best = Mathf.Max(0.5f, T.containerRangeTiles) * Tile;
        if (player != null)
        {
            foreach (Container c in containers)
            {
                if (c.emptied || c.go == null) continue;
                float d = Vector2.Distance(player.Feet(), c.position);
                if (d <= best) { best = d; nearest = c; }
            }
        }

        if (nearest != null && Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.Crate) && !YardInteract.BlocksWorldE
            && !YardTownServices.AnyWindowOpen && !YardContracts.AnyWindowOpen)
        {
            YardInteract.ConsumeE();
            Steal(nearest);
        }

        UpdatePrompt();
        Warn();
    }

    public static bool TryNearestContainerDistance(Vector2 playerPos, out float distance)
    {
        distance = 0f;
        if (Current == null || !T.enabled) return false;
        float best = Mathf.Max(0.5f, T.containerRangeTiles) * Tile;
        bool found = false;
        foreach (Container c in Current.containers)
        {
            if (c.emptied || c.go == null) continue;
            float d = Vector2.Distance(playerPos, c.position);
            if (d <= best) { best = d; found = true; }
        }
        distance = best;
        return found;
    }

    void Decay()
    {
        if (YardTime.Current == null) return;
        float now = YardTime.Current.GameMinutes;
        if (lastMinutes < 0f) { lastMinutes = now; return; }
        float delta = now - lastMinutes;
        lastMinutes = now;
        if (delta <= 0f || value <= 0f) return;
        value = Mathf.Max(0f, value - delta / 1440f * Mathf.Max(0f, T.decayPerGameDay));
    }

    // One container per generated town, beside the notice board.
    void SyncContainers()
    {
        if (YardGeneratedTowns.Current == null) return;
        YardGeneratedTowns.Current.CopyActiveTowns(towns);
        var activeIds = new HashSet<string>();
        foreach (YardGeneratedTowns.Town town in towns)
        {
            activeIds.Add(town.id);
            if (containers.Exists(c => c.townId == town.id)) continue;
            Vector2 board;
            if (!YardGeneratedTowns.Current.TryGetNoticeBoard(town, out board)) continue;
            string id = town.id + "_container";
            var c = new Container
            {
                id = id,
                townId = town.id,
                position = board + new Vector2(-1.6f, -1.2f) * Tile,
                itemId = "bread",
                count = 2,
                emptied = emptiedIds.Contains(id)
            };
            c.go = MakeCrate(c);
            containers.Add(c);
        }
        for (int i = containers.Count - 1; i >= 0; i--)
        {
            if (activeIds.Contains(containers[i].townId)) continue;
            if (containers[i].go != null) Destroy(containers[i].go);
            containers.RemoveAt(i);
        }
    }

    static Sprite crateSprite;
    GameObject MakeCrate(Container c)
    {
        var go = new GameObject("TownContainer_" + c.townId);
        go.transform.SetParent(transform, false);
        go.transform.position = c.position;
        var sr = go.AddComponent<SpriteRenderer>();
        if (crateSprite == null)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            crateSprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        }
        sr.sprite = crateSprite;
        sr.color = c.emptied ? new Color(0.35f, 0.28f, 0.20f, 1f) : new Color(0.58f, 0.40f, 0.22f, 1f);
        go.transform.localScale = new Vector3(Tile * 0.9f, Tile * 0.7f, 1f);
        sr.sortingOrder = YardFit.FootOrder(c.position.y);

        var lbl = new GameObject("Label");
        lbl.transform.SetParent(go.transform, false);
        lbl.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        lbl.transform.localScale = new Vector3(1f / 0.9f, 1f / 0.7f, 1f);
        var tm = lbl.AddComponent<TextMesh>();
        tm.text = c.emptied ? "Empty crate" : "Town crate";
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.characterSize = 0.05f * Tile;
        tm.fontSize = 32;
        tm.color = new Color(0.98f, 0.95f, 0.85f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) tm.font = font;
        MeshRenderer mr = tm.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 7900;
        return go;
    }

    void Steal(Container c)
    {
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null) return;
        if (!pack.CanFit(c.itemId, c.count))
        {
            YardHud.ShowMessage("Your pack has no room. Nothing was taken.");
            return;
        }
        pack.Give(c.itemId, c.count);
        c.emptied = true;
        emptiedIds.Add(c.id);
        if (c.go != null)
        {
            Destroy(c.go);
            c.go = MakeCrate(c);
        }

        bool seen = false;
        foreach (YardRoutine npc in YardRoutine.ActiveNpcs)
        {
            if (npc == null || npc.IsHiddenAtHome || string.IsNullOrEmpty(npc.NpcId) || !npc.NpcId.StartsWith(c.townId + "_")) continue;
            if (YardDetection.NoticesPlayer(npc.transform.position, T.witnessRangeTiles)) { seen = true; break; }
        }
        float add = seen ? T.witnessedTheftNotoriety : T.theftNotoriety;
        value = Mathf.Clamp(value + Mathf.Max(0f, add), 0f, 100f);
        YardHud.ShowMessage((seen ? "A townsfolk saw you steal " : "You stole ") + c.count + " bread. Notoriety " + Mathf.RoundToInt(value) + ".");
    }

    void UpdatePrompt()
    {
        if (nearest == null)
        {
            if (prompt != null) prompt.gameObject.SetActive(false);
            return;
        }
        if (prompt == null)
        {
            var go = new GameObject("TownContainerPrompt");
            go.transform.SetParent(transform, false);
            prompt = go.AddComponent<TextMesh>();
            prompt.anchor = TextAnchor.MiddleCenter;
            prompt.alignment = TextAlignment.Center;
            prompt.characterSize = 0.05f * Tile;
            prompt.fontSize = 32;
            prompt.color = Color.white;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) prompt.font = font;
            MeshRenderer mr = prompt.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 8000;
        }
        prompt.gameObject.SetActive(true);
        prompt.text = "Press E to take from the town crate";
        prompt.transform.position = nearest.position + new Vector2(0f, -1.1f) * Tile;
    }

    // Townsfolk warn a player who is known to have stolen.
    void Warn()
    {
        warnTimer -= Time.deltaTime;
        if (warnTimer > 0f || player == null || value < T.warnThreshold || YardGeneratedTowns.Current == null) return;
        YardGeneratedTowns.Current.CopyActiveTowns(towns);
        float range = Mathf.Max(1f, T.townWarningRangeTiles) * Tile;
        foreach (YardGeneratedTowns.Town town in towns)
        {
            if (Vector2.Distance(player.Feet(), town.centerTiles * Tile) > range) continue;
            foreach (YardRoutine npc in town.npcs)
            {
                if (npc == null || npc.IsHiddenAtHome) continue;
                YardHud.ShowMessage(npc.DisplayName + (RefusesService ? ": Criminal! We won't serve you." : ": We're watching you, thief."));
                warnTimer = Mathf.Max(1f, T.warningCooldownSeconds);
                return;
            }
        }
    }

    public static void Capture(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.notoriety = value;
        slot.emptiedTownContainers = new List<string>(emptiedIds);
    }

    public static void Restore(YardSave.Slot slot)
    {
        value = slot != null && !float.IsNaN(slot.notoriety) ? Mathf.Clamp(slot.notoriety, 0f, 100f) : 0f;
        emptiedIds.Clear();
        if (slot != null && slot.emptiedTownContainers != null)
            foreach (string id in slot.emptiedTownContainers)
                if (!string.IsNullOrEmpty(id)) emptiedIds.Add(id);
        if (Current != null)
        {
            foreach (Container c in Current.containers) if (c.go != null) Destroy(c.go);
            Current.containers.Clear();
            Current.lastMinutes = -1f;
        }
    }
}
