using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public class YardChest : MonoBehaviour, IYardStore, IYardGridOwner
{
    const float OpenTime = 0.9f;

    enum Phase { Idle, Opening, Open, Closing }

    static readonly List<YardChest> activeChests = new List<YardChest>();
    public bool isStarter = true;
    SpriteRenderer body;
    Sprite[] frames;
    TopDownWalker player;
    float tile;
    float animT;
    Phase phase = Phase.Idle;
    int frame;
    int closeFrom;

    YardGrid chestGrid;
    YardGridWidget chestWidget;
    GameObject panel;
    GameObject uiCanvas;
    Text prompt;
    Font font;

    public bool isPlaced;
    public bool IsOpen { get { return panel != null && panel.activeSelf; } }
    public bool IsEmpty()
    {
        EnsureGrid();
        return chestGrid.Items.Count == 0;
    }

    void OnDestroy()
    {
        if (uiCanvas != null) Destroy(uiCanvas);
    }

    // Prefer the chest whose window is open, otherwise the one nearest the player.
    public static YardChest Relevant()
    {
        TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
        YardChest best = null;
        float bestD = float.MaxValue;
        foreach (YardChest c in activeChests)
        {
            if (c == null) continue;
            if (c.phase == Phase.Opening || c.phase == Phase.Open) return c;
            float d = p != null ? Vector2.Distance(c.transform.position, p.transform.position) : 0f;
            if (best == null || d < bestD) { best = c; bestD = d; }
        }
        return best;
    }

    public static bool AnyBusy()
    {
        foreach (YardChest c in activeChests)
            if (c != null && (c.phase == Phase.Opening || c.phase == Phase.Open)) return true;
        return false;
    }

    public RectTransform PanelRoot { get { return panel != null ? panel.GetComponent<RectTransform>() : null; } }
    public YardGrid Grid { get { EnsureGrid(); return chestGrid; } }

    public bool StoreOpen { get { return IsOpen; } }
    public RectTransform StorePanel { get { return PanelRoot; } }
    public void CloseStore() { CloseFromKey(); }

    public void CloseFromKey()
    {
        if (phase == Phase.Opening || phase == Phase.Open) BeginClose();
    }

    static YardTuning.GridInventoryGroup GridTuning
    {
        get
        {
            YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
            return g != null ? g : new YardTuning.GridInventoryGroup();
        }
    }

    void EnsureGrid()
    {
        if (chestGrid != null) return;
        YardTuning.GridInventoryGroup g = GridTuning;
        chestGrid = new YardGrid(Mathf.Max(1, g.chestCols), Mathf.Max(1, g.chestRows));
    }

    public List<YardSave.SlotItem> CaptureLoot()
    {
        EnsureGrid();
        var items = new List<YardSave.SlotItem>();
        for (int i = 0; i < chestGrid.Items.Count; i++)
        {
            YardGridItem it = chestGrid.Items[i];
            if (it == null || string.IsNullOrEmpty(it.id) || it.count <= 0) continue;
            items.Add(new YardSave.SlotItem
            {
                slot = i,
                id = it.id,
                count = it.count,
                hasFill = true,
                fill = it.fill,
                hasDurability = true,
                durability = it.durability
            });
        }
        return items;
    }

    public void CaptureGridLoot(YardSave.Slot slot)
    {
        EnsureGrid();
        slot.hasGridChest = true;
        slot.gridChest.Clear();
        for (int i = 0; i < chestGrid.Items.Count; i++)
        {
            YardGridItem it = chestGrid.Items[i];
            if (it == null || string.IsNullOrEmpty(it.id) || it.count <= 0) continue;
            slot.gridChest.Add(new YardSave.GridItemData
            {
                id = it.id,
                count = it.count,
                x = it.x,
                y = it.y,
                rotated = it.rotated,
                hasFill = true,
                fill = it.fill,
                hasDurability = true,
                durability = it.durability
            });
        }
    }

    public void RestoreFromSlot(YardSave.Slot slot)
    {
        EnsureGrid();
        chestGrid.Clear();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        int maxStack = YardPack.StackLimit;

        if (slot != null && slot.version >= 4 && slot.hasGridChest)
        {
            if (slot.gridChest != null)
            {
                for (int i = 0; i < slot.gridChest.Count; i++)
                {
                    YardSave.GridItemData item = slot.gridChest[i];
                    if (item == null || string.IsNullOrEmpty(item.id) || item.count <= 0) continue;
                    int fill = item.hasFill ? item.fill : -1;
                    int dur = item.hasDurability ? item.durability : -1;
                    var gi = new YardGridItem
                    {
                        id = item.id,
                        count = item.count,
                        x = item.x,
                        y = item.y,
                        rotated = item.rotated,
                        fill = fill,
                        durability = dur
                    };
                    bool stacks = pack != null && pack.Stacks(item.id);
                    if (!chestGrid.Place(gi))
                        chestGrid.TryAutoPlace(item.id, item.count, fill, dur, stacks, maxStack);
                }
            }
        }
        else if (slot != null && slot.chest != null)
        {
            RestoreLoot(slot.chest);
            return;
        }
        RefreshGridUi();
    }

    // Migrate v3 (or older) slot-based chest save by auto-placing items into the chest grid.
    public void RestoreLoot(List<YardSave.SlotItem> items)
    {
        EnsureGrid();
        chestGrid.Clear();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        int maxStack = YardPack.StackLimit;
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                YardSave.SlotItem item = items[i];
                if (item == null || string.IsNullOrEmpty(item.id) || item.count <= 0) continue;
                int fill = item.hasFill ? item.fill : -1;
                int dur = item.hasDurability ? item.durability : -1;
                bool stacks = pack != null && pack.Stacks(item.id);
                chestGrid.TryAutoPlace(item.id, item.count, fill, dur, stacks, maxStack);
            }
        }
        RefreshGridUi();
    }

    public void RefreshGridUi()
    {
        if (chestWidget != null) chestWidget.RebuildItems();
    }


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardChest>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("Chest");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;
        go.AddComponent<YardChest>();
    }

    void OnEnable()
    {
        if (!activeChests.Contains(this)) activeChests.Add(this);
    }

    void OnDisable()
    {
        activeChests.Remove(this);
    }

    public static YardChest Starter()
    {
        foreach (YardChest c in activeChests)
            if (c != null && c.isStarter && !c.isPlaced) return c;
        return Object.FindObjectOfType<YardChest>();
    }

    public static bool TryPlace(TopDownWalker walker)
    {
        if (walker == null) return false;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), at) > tile * YardTuning.Current.fire.placementRangeTiles) return false;
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return false;
        foreach (YardChest other in activeChests)
        {
            if (other != null && Vector2.Distance(other.transform.position, at) < tile * 0.75f) return false;
        }
        SpawnPlaced(at, null);
        return true;
    }

    public static YardChest SpawnPlaced(Vector2 at, List<YardSave.SlotItem> savedItems)
    {
        var go = new GameObject("PlacedChest");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;
        var chest = go.AddComponent<YardChest>();
        chest.isStarter = false;
        if (savedItems != null) chest.RestoreLoot(savedItems);
        return chest;
    }

    public static List<YardSave.PlacedChestData> CapturePlaced()
    {
        var list = new List<YardSave.PlacedChestData>();
        foreach (YardChest c in activeChests)
        {
            if (c == null || c.isStarter) continue;
            list.Add(new YardSave.PlacedChestData
            {
                x = c.transform.position.x,
                y = c.transform.position.y,
                items = c.CaptureLoot()
            });
        }
        return list;
    }

    public static void RestorePlaced(List<YardSave.PlacedChestData> items)
    {
        var existing = new List<YardChest>(activeChests);
        foreach (YardChest c in existing)
        {
            if (c != null && !c.isStarter) Destroy(c.gameObject);
        }
        if (items == null) return;
        for (int i = 0; i < items.Count; i++)
        {
            YardSave.PlacedChestData d = items[i];
            if (d == null) continue;
            SpawnPlaced(new Vector2(d.x, d.y), d.items);
        }
    }

    bool IsNearestNear()
    {
        if (player == null) return false;
        float myD = Vector2.Distance(transform.position, player.Feet());
        foreach (YardChest other in activeChests)
        {
            if (other == null || other == this) continue;
            if (other.IsOpen) return false;
            float d = Vector2.Distance(other.transform.position, player.Feet());
            if (d < myD - 0.001f) return false;
        }
        return true;
    }

    void Start()
    {
        EnsureGrid();
        body = GetComponent<SpriteRenderer>();
        frames = Resources.LoadAll<Sprite>("ChestOpen/south");
        if (frames != null && frames.Length > 0)
            System.Array.Sort(frames, (a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        player = Object.FindObjectOfType<TopDownWalker>();
        tile = YardFit.TileWorld();
        // Always keep the starter chest in the origin chunk (0, 0).
        if (isStarter && !isPlaced) transform.position = new Vector3(tile * YardTuning.Current.qaFixes.startingChestPositionTiles.x, tile * YardTuning.Current.qaFixes.startingChestPositionTiles.y, 0f);
        Show(0);
        if (body != null && body.sprite != null)
            YardFit.FitPixels(transform, transform, 70f, body.sprite.pixelsPerUnit);

        if (isStarter && !isPlaced)
        {
        AddStartingLoot("tonic", 2);
        AddStartingLoot("axe", 1);
        AddStartingLoot("pick", 1);
        AddStartingLoot("skin", 1);
        AddStartingLoot("bread", 2);
        AddStartingLoot("rawmeat", 3);
        AddStartingLoot("berries", 3);
        AddStartingLoot("sword", 1);
        AddStartingLoot("dagger", 1);
        AddStartingLoot("mace", 1);
        AddStartingLoot("spear", 1);
        AddStartingLoot("twig", 6);
        AddStartingLoot("flint", 2);
        AddStartingLoot("thatch", 4);
        }
        AddSkillBookLoot();
        BuildUi();
    }

    bool skillBooksAdded;

    void AddSkillBookLoot()
    {
        if (skillBooksAdded) return;
        skillBooksAdded = true;
        YardTuning.SkillBooksGroup tuning = YardTuning.Current.skillBooks;
        if (tuning == null) tuning = new YardTuning.SkillBooksGroup();
        if (tuning.testSupply)
        {
            for (int i = 0; i < YardSkillBooks.Count; i++)
                AddStartingLoot(YardSkillBooks.Get(i).item, tuning.testBooksPerRecipe);
            AddStartingLoot("leather", tuning.testLeather);
            AddStartingLoot("bowstring", tuning.testBowstrings);
            AddStartingLoot("log", tuning.testLogs);
            // TESTING ONLY (card/bow-arrows): arrows for testing the bow. Set Bow > Debug Test Arrows In Chest to 0 to skip.
            AddStartingLoot("arrow", YardTuning.Current.bow.debugTestArrowsInChest);
            // TESTING ONLY (card/armor): one armor piece for each armor slot.
            if (YardTuning.Current.armor.debugTestArmorInChest)
            {
                AddStartingLoot("leatherCap", 1);
                AddStartingLoot("leatherGloves", 1);
                AddStartingLoot("leatherPants", 1);
                AddStartingLoot("leatherBoots", 1);
                AddStartingLoot("leatherArmor", 1);
            }
        }
        else
        {
            string book = YardSkillBooks.RollLootBook();
            if (book != null) AddStartingLoot(book, 1);
        }
    }

    void AddStartingLoot(string id, int count)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool stacks = pack != null && pack.Stacks(id);
        chestGrid.TryAutoPlace(id, count, -1, -1, stacks, YardPack.StackLimit);
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        bool near = Near();
        if (YardDeath.InDeath) return;
        if (Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumed && !YardCamp.ClaimedE && !YardDeathBag.ClaimedE && !YardLootBody.ClaimedE && !YardSkills.BlocksInput && !YardWorldMap.BlocksInput && !YardBuild.ClaimedE && !YardSleep.IsSleeping && (phase != Phase.Idle || !YardBuild.HasPriorityE()))
        {
            TopDownWalker chestPlayer = Object.FindObjectOfType<TopDownWalker>();
            bool townCloser = phase == Phase.Idle && chestPlayer != null
                && YardInteract.HasCloserTownTarget(chestPlayer.Feet(), Vector2.Distance(transform.position, chestPlayer.Feet()));
            if (phase == Phase.Idle && near && this == Relevant() && YardCamp.Opened() == null && YardDeathBag.Opened() == null && !townCloser)
            {
                YardInteract.ConsumeE();
                BeginOpen();
            }
            else if (phase == Phase.Opening || phase == Phase.Open)
            {
                YardInteract.ConsumeE();
                BeginClose();
            }
        }

        if (phase == Phase.Opening)
        {
            animT += Time.deltaTime;
            int last = Last();
            int step = Mathf.Clamp(Mathf.FloorToInt(animT / OpenTime * (last + 1)), 0, last);
            Show(step);
            if (animT >= OpenTime)
            {
                phase = Phase.Open;
                Show(last);
            }
        }
        else if (phase == Phase.Closing)
        {
            int span = Mathf.Max(1, Last());
            float dur = OpenTime * (closeFrom / (float)span);
            if (dur < 0.05f) dur = 0.05f;
            animT += Time.deltaTime;
            float u = Mathf.Clamp01(animT / dur);
            Show(Mathf.RoundToInt(Mathf.Lerp(closeFrom, 0f, u)));
            if (animT >= dur)
            {
                phase = Phase.Idle;
                Show(0);
            }
        }

        if (prompt != null)
            prompt.gameObject.SetActive(phase == Phase.Idle && near && this == Relevant() && !AnyBusy());
    }

    void LateUpdate()
    {
        if (body == null || player == null) return;
        float mine = body.bounds.min.y;
        if (body.sprite != null) mine += body.bounds.size.y * (7f / 48f);
        body.sortingOrder = YardFit.FootOrder(mine);
        AlignToPack();
    }

    void AlignToPack()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.PanelRoot == null || panel == null) return;
        RectTransform pr = pack.PanelRoot;
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        Vector2 gridPx = YardGridWidget.GridPixelSize(chestGrid.Cols, chestGrid.Rows);
        rt.sizeDelta = new Vector2(gridPx.x + 76f, gridPx.y + 76f);
        // Sit right beside the Pack panel so Pack + Chest are side-by-side and Crafting stays under Pack.
        rt.anchoredPosition = pr.anchoredPosition + new Vector2(pr.sizeDelta.x + 12f, 0f);
        YardWindowFit.Apply(pack);
    }

    bool Near()
    {
        if (player == null) return false;
        return Vector2.Distance(transform.position, player.transform.position) <= tile * 1.25f;
    }

    void BeginOpen()
    {
        phase = Phase.Opening;
        animT = 0f;
        if (panel != null) panel.SetActive(true);
        if (prompt != null) prompt.gameObject.SetActive(false);
        RefreshGridUi();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && !pack.IsOpen) pack.SetOpen(true);
        AlignToPack();
    }

    void BeginClose()
    {
        phase = Phase.Closing;
        closeFrom = frame;
        animT = 0f;
        if (panel != null) panel.SetActive(false);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
    }

    int Last()
    {
        return frames == null || frames.Length == 0 ? 0 : frames.Length - 1;
    }

    void Show(int index)
    {
        if (body == null || frames == null || frames.Length == 0) return;
        frame = Mathf.Clamp(index, 0, frames.Length - 1);
        body.sprite = frames[frame];
    }

    void BuildUi()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("ChestCanvas");
        uiCanvas = canvasGo;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 115;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        prompt = MakeText("Prompt", canvasGo.transform, "E  Open chest", 22, TextAnchor.MiddleCenter);
        var pr = prompt.rectTransform;
        pr.anchorMin = new Vector2(0.5f, 0f);
        pr.anchorMax = new Vector2(0.5f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 118f);
        pr.sizeDelta = new Vector2(280f, 32f);
        prompt.raycastTarget = false;
        prompt.gameObject.SetActive(false);

        Vector2 gridPx = YardGridWidget.GridPixelSize(chestGrid.Cols, chestGrid.Rows);
        var root = NewImage("Loot", canvasGo.transform);
        var rt = root.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(820f, -24f);
        rt.sizeDelta = new Vector2(gridPx.x + 76f, gridPx.y + 76f);
        if (!YardInventoryArt.Apply(root, "window/window_frame_9slice", true))
            root.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        if (root.sprite == null)
        {
            var rim = root.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
            rim.effectDistance = new Vector2(2f, -2f);
        }
        panel = root.gameObject;
        YardWindowFit.Register(root.rectTransform);
        panel.SetActive(false);

        YardTuning.GridInventoryGroup chestArt = YardTuning.Current.gridInventory;
        var header = NewImage("Header", root.transform);
        var hrt = header.rectTransform;
        hrt.anchorMin = new Vector2(0.5f, 1f);
        hrt.anchorMax = new Vector2(0.5f, 1f);
        hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, 6f);
        hrt.sizeDelta = new Vector2(chestArt.headerWidth, chestArt.headerHeight);
        header.raycastTarget = false;
        if (!YardInventoryArt.Apply(header, "window/header_plate_9slice", true))
            header.color = new Color(0.16f, 0.14f, 0.11f, 0.96f);
        Text title = MakeText("Title", header.transform, "Chest", 20, TextAnchor.MiddleCenter);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;
        title.raycastTarget = false;

        var gridGo = new GameObject("ChestGrid");
        gridGo.transform.SetParent(root.transform, false);
        var grt = gridGo.AddComponent<RectTransform>();
        grt.anchorMin = new Vector2(0f, 1f);
        grt.anchorMax = new Vector2(0f, 1f);
        grt.pivot = new Vector2(0f, 1f);
        grt.anchoredPosition = new Vector2(38f, -38f);
        chestWidget = gridGo.AddComponent<YardGridWidget>();
        chestWidget.Init(chestGrid, Object.FindObjectOfType<YardPack>(), this, font);
        RefreshGridUi();
    }

    // ---- IYardStore compatibility implementation backed by chestGrid ----

    public bool Peek(int index, out string id, out int count)
    {
        EnsureGrid();
        id = null; count = 0;
        if (index < 0 || index >= chestGrid.Items.Count) return false;
        id = chestGrid.Items[index].id;
        count = chestGrid.Items[index].count;
        return !string.IsNullOrEmpty(id) && count > 0;
    }

    public bool LiftOne(int index, out string id) { int fill; return LiftOne(index, out id, out fill); }

    public bool LiftOne(int index, out string id, out int fill)
    {
        EnsureGrid();
        id = null; fill = -1;
        if (index < 0 || index >= chestGrid.Items.Count) return false;
        YardGridItem it = chestGrid.Items[index];
        id = it.id; fill = it.fill;
        it.count--;
        if (it.count <= 0) chestGrid.Items.RemoveAt(index);
        RefreshGridUi();
        return true;
    }

    public bool Lift(int index, out string id, out int count) { int fill; return Lift(index, out id, out count, out fill); }

    public bool Lift(int index, out string id, out int count, out int fill)
    {
        EnsureGrid();
        id = null; count = 0; fill = -1;
        if (index < 0 || index >= chestGrid.Items.Count) return false;
        YardGridItem it = chestGrid.Items[index];
        id = it.id; count = it.count; fill = it.fill;
        chestGrid.Items.RemoveAt(index);
        RefreshGridUi();
        return true;
    }

    public bool Place(int index, string id, int count, out string displacedId, out int displacedCount)
    {
        int displacedFill;
        return Place(index, id, count, -1, out displacedId, out displacedCount, out displacedFill);
    }

    public bool Place(int index, string id, int count, int fill, out string displacedId, out int displacedCount, out int displacedFill)
    {
        EnsureGrid();
        displacedId = null; displacedCount = 0; displacedFill = -1;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool stacks = pack != null && pack.Stacks(id);
        bool ok = chestGrid.TryAutoPlace(id, count, fill, -1, stacks, YardPack.StackLimit);
        if (ok) RefreshGridUi();
        return ok;
    }

    public bool PlaceOne(int index, string id) { return PlaceOne(index, id, -1); }

    public bool PlaceOne(int index, string id, int fill = -1)
    {
        EnsureGrid();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool stacks = pack != null && pack.Stacks(id);
        bool ok = chestGrid.TryAutoPlace(id, 1, fill, -1, stacks, YardPack.StackLimit);
        if (ok) RefreshGridUi();
        return ok;
    }

    public void Restore(int index, string id, int count) { Restore(index, id, count, -1); }

    public void Restore(int index, string id, int count, int fill = -1)
    {
        EnsureGrid();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool stacks = pack != null && pack.Stacks(id);
        chestGrid.TryAutoPlace(id, count, fill, -1, stacks, YardPack.StackLimit);
        RefreshGridUi();
    }

    Image NewImage(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.AddComponent<Image>();
    }

    Text MakeText(string name, Transform parent, string value, int size, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = align;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}
