using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public class YardChest : MonoBehaviour, IYardStore
{
    const float OpenTime = 0.9f;
    const int LootSlots = 20;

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

    public bool IsOpen { get { return panel != null && panel.activeSelf; } }
    public RectTransform PanelRoot { get { return panel != null ? panel.GetComponent<RectTransform>() : null; } }

    public List<YardSave.SlotItem> CaptureLoot()
    {
        var items = new List<YardSave.SlotItem>();
        for (int i = 0; i < LootSlots; i++)
        {
            if (string.IsNullOrEmpty(lootId[i]) || lootCount[i] <= 0) continue;
            items.Add(new YardSave.SlotItem { slot = i, id = lootId[i], count = lootCount[i], hasFill = true, fill = lootFill[i], hasDurability = true, durability = lootDurability[i] });
        }
        return items;
    }

    public void RestoreLoot(List<YardSave.SlotItem> items)
    {
        for (int i = 0; i < LootSlots; i++)
        {
            lootId[i] = null;
            lootCount[i] = 0;
            lootFill[i] = -1;
            lootDurability[i] = -1;
        }
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                YardSave.SlotItem item = items[i];
                if (item == null || item.slot < 0 || item.slot >= LootSlots) continue;
                if (string.IsNullOrEmpty(item.id) || item.count <= 0) continue;
                lootId[item.slot] = item.id;
                lootCount[item.slot] = item.count;
                lootFill[item.slot] = item.hasFill ? item.fill : -1;
                lootDurability[item.slot] = item.hasDurability ? item.durability : -1;
            }
        }
        PaintLoot();
    }

    public bool StoreOpen { get { return IsOpen; } }
    public RectTransform StorePanel { get { return PanelRoot; } }
    public void CloseStore() { CloseFromKey(); }

    public void CloseFromKey()
    {
        if (phase == Phase.Opening || phase == Phase.Open) BeginClose();
    }

    string[] lootId = new string[LootSlots];
    int[] lootCount = new int[LootSlots];
    // Drinks left in a water skin stored in this slot (-1 = full). Kept so a used skin
    // does not refill itself by being put in the chest and taken out again.
    int[] lootFill = NewFills();

    static int[] NewFills()
    {
        var fills = new int[LootSlots];
        for (int i = 0; i < fills.Length; i++) fills[i] = -1;
        return fills;
    }

    // Remaining durability of the tool in each chest slot (-1 = full).
    int[] lootDurability = NewDurabilities();

    static int[] NewDurabilities()
    {
        var values = new int[LootSlots];
        for (int i = 0; i < values.Length; i++) values[i] = -1;
        return values;
    }
    Image[] lootIcon = new Image[LootSlots];
    Text[] lootMark = new Text[LootSlots];
    Text[] lootCountText = new Text[LootSlots];
    GameObject panel;
    Text prompt;
    Font font;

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
            if (c != null && c.isStarter) return c;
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
        body = GetComponent<SpriteRenderer>();
        frames = Resources.LoadAll<Sprite>("ChestOpen/south");
        if (frames != null && frames.Length > 0)
            System.Array.Sort(frames, (a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        player = Object.FindObjectOfType<TopDownWalker>();
        tile = YardFit.TileWorld();
        if (isStarter)
        {
            // Always keep the starter chest in the origin chunk (0, 0).
            transform.position = new Vector3(-tile * 2.6f, tile * 0.2f, 0f);
        }
        Show(0);
        if (body != null && body.sprite != null)
            YardFit.FitPixels(transform, transform, 70f, body.sprite.pixelsPerUnit);

        if (!isStarter)
        {
            BuildUi();
            return;
        }

        lootId[0] = "tonic";
        lootCount[0] = 2;
        lootId[1] = "axe";
        lootCount[1] = 1;
        lootId[4] = "pick";
        lootCount[4] = 1;
        lootId[2] = "skin";
        lootCount[2] = 1;
        lootId[3] = "bread";
        lootCount[3] = 2;
        // TEMPORARY test supply for the cooking card. Raw meat will come from hunting and
        // berries from berry bushes once those cards exist; remove these two lines then.
        lootId[5] = "rawmeat";
        lootCount[5] = 3;
        lootId[6] = "berries";
        lootCount[6] = 3;
        // Test supply for the weapon types card: one of each weapon, plus materials to craft a dagger and a spear.
        lootId[7] = "sword";
        lootCount[7] = 1;
        lootId[8] = "dagger";
        lootCount[8] = 1;
        lootId[9] = "mace";
        lootCount[9] = 1;
        lootId[10] = "spear";
        lootCount[10] = 1;
        lootId[11] = "twig";
        lootCount[11] = 6;
        lootId[12] = "flint";
        lootCount[12] = 2;
        lootId[13] = "thatch";
        lootCount[13] = 4;
        AddSkillBookLoot();
        BuildUi();
    }

    bool skillBooksAdded;

    // Filled once, when the chest is created. Opening the chest again never rerolls.
    void AddSkillBookLoot()
    {
        if (skillBooksAdded) return;
        skillBooksAdded = true;
        YardTuning.SkillBooksGroup tuning = YardTuning.Current.skillBooks;
        if (tuning == null) tuning = new YardTuning.SkillBooksGroup();
        if (tuning.testSupply)
        {
            // TEST SUPPLY: towns, merchants, and generated loot chests do not exist yet.
            // Turn off Skill Books > Test Supply in YardTuning to use the random roll instead.
            for (int i = 0; i < YardSkillBooks.Count; i++)
                AddStartingLoot(YardSkillBooks.Get(i).item, tuning.testBooksPerRecipe);
            AddStartingLoot("leather", tuning.testLeather);
            AddStartingLoot("bowstring", tuning.testBowstrings);
            AddStartingLoot("log", tuning.testLogs);
        }
        else
        {
            string book = YardSkillBooks.RollLootBook();
            if (book != null) AddStartingLoot(book, 1);
        }
    }

    void AddStartingLoot(string id, int count)
    {
        if (count <= 0) return;
        for (int i = 0; i < LootSlots; i++)
        {
            if (!string.IsNullOrEmpty(lootId[i]) && lootCount[i] > 0) continue;
            lootId[i] = id;
            lootCount[i] = count;
            return;
        }
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        bool near = Near();
        if (YardDeath.InDeath) return;
        if (Input.GetKeyDown(KeyCode.E) && !YardCamp.ClaimedE && !YardDeathBag.ClaimedE && !YardSkills.BlocksInput)
        {
            if (phase == Phase.Idle && near && IsNearestNear()) BeginOpen();
            else if (phase == Phase.Opening || phase == Phase.Open) BeginClose();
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
            prompt.gameObject.SetActive(phase == Phase.Idle && near && IsNearestNear());
    }

    void LateUpdate()
    {
        if (body == null || player == null) return;
        float mine = body.bounds.min.y;
        if (body.sprite != null) mine += body.bounds.size.y * (7f / 48f);
        // Sort by the chest's own base, like trees, bushes and the player, so whatever
        // stands lower on screen (a tree in front of the chest) draws in front of it.
        body.sortingOrder = YardFit.FootOrder(mine);
        if (panel != null && panel.activeSelf) AlignToPack();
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
        float gridW = 5f * 70f + 4f * 8f;
        float gridH = 4f * 70f + 3f * 8f;
        rt.sizeDelta = new Vector2(gridW + 32f, gridH + 32f);
        rt.anchoredPosition = pr.anchoredPosition + new Vector2(0f, -(pr.sizeDelta.y + 8f));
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
        PaintLoot();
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
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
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

        var root = NewImage("Loot", canvasGo.transform);
        var rt = root.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(28f, -480f);
        rt.sizeDelta = new Vector2(5f * 70f + 4f * 8f + 32f, 4f * 70f + 3f * 8f + 32f);
        root.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        var rim = root.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);
        panel = root.gameObject;
        panel.SetActive(false);

        float slot = 70f;
        float gap = 8f;
        float gridH = 4f * slot + 3f * gap;
        float height = gridH + 32f;
        for (int i = 0; i < LootSlots; i++)
        {
            int col = i % 5;
            int row = i / 5;
            var frame = NewImage("Slot" + i, root.transform);
            var fr = frame.rectTransform;
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(0f, 0f);
            fr.pivot = new Vector2(0.5f, 0.5f);
            fr.anchoredPosition = new Vector2(16f + col * (slot + gap) + slot * 0.5f, height - 16f - row * (slot + gap) - slot * 0.5f);
            fr.sizeDelta = new Vector2(slot, slot);
            frame.color = new Color(0.227f, 0.227f, 0.227f, 1f);
            var click = frame.gameObject.AddComponent<ChestSlot>();
            click.chest = this;
            click.index = i;

            var icon = NewImage("Icon", frame.transform);
            icon.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
            icon.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
            icon.rectTransform.offsetMin = Vector2.zero;
            icon.rectTransform.offsetMax = Vector2.zero;
            icon.color = new Color(0.80f, 0.16f, 0.13f);
            icon.raycastTarget = false;
            lootIcon[i] = icon;

            Text mark = MakeText("Mark", icon.transform, "T", 28, TextAnchor.MiddleCenter);
            mark.rectTransform.anchorMin = Vector2.zero;
            mark.rectTransform.anchorMax = Vector2.one;
            mark.rectTransform.offsetMin = Vector2.zero;
            mark.rectTransform.offsetMax = Vector2.zero;
            mark.raycastTarget = false;
            lootMark[i] = mark;

            Text count = MakeText("Count", frame.transform, "2", 16, TextAnchor.LowerRight);
            count.rectTransform.anchorMin = Vector2.zero;
            count.rectTransform.anchorMax = Vector2.one;
            count.rectTransform.offsetMin = new Vector2(0f, 2f);
            count.rectTransform.offsetMax = new Vector2(-4f, 0f);
            count.raycastTarget = false;
            lootCountText[i] = count;
        }
        PaintLoot();
    }

    public void ShiftClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ShiftFromChest(index);
    }

    public void Click(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ClickChest(index);
    }

    public void AltClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.AltClickChest(index);
    }

    public bool Peek(int index, out string id, out int count)
    {
        id = null;
        count = 0;
        if (index < 0 || index >= LootSlots) return false;
        if (string.IsNullOrEmpty(lootId[index]) || lootCount[index] <= 0) return false;
        id = lootId[index];
        count = lootCount[index];
        return true;
    }

    // These wrappers carry durability while leaving the original chest methods' signatures unchanged.
    int incomingDurability = -1;

    public int DurabilityAt(int index)
    {
        if (index < 0 || index >= LootSlots) return -1;
        return lootDurability[index];
    }

    public bool PlaceDurable(int index, string id, int count, int durability, out string displacedId, out int displacedCount, out int displacedDurability)
    {
        int displacedFill;
        return PlaceDurable(index, id, count, durability, -1, out displacedId, out displacedCount, out displacedDurability, out displacedFill);
    }

    public bool PlaceDurable(int index, string id, int count, int durability, int fill, out string displacedId, out int displacedCount, out int displacedDurability, out int displacedFill)
    {
        displacedDurability = DurabilityAt(index);
        int previous = incomingDurability;
        incomingDurability = YardDurability.IsTool(id) ? durability : -1;
        bool placed = Place(index, id, count, fill, out displacedId, out displacedCount, out displacedFill);
        incomingDurability = previous;
        return placed;
    }

    public bool PlaceOneDurable(int index, string id, int durability, int fill = -1)
    {
        int previous = incomingDurability;
        incomingDurability = YardDurability.IsTool(id) ? durability : -1;
        bool placed = PlaceOne(index, id, fill);
        incomingDurability = previous;
        return placed;
    }

    public void RestoreDurable(int index, string id, int count, int durability, int fill = -1)
    {
        int previous = incomingDurability;
        incomingDurability = YardDurability.IsTool(id) ? durability : -1;
        Restore(index, id, count, fill);
        incomingDurability = previous;
    }

    public bool LiftOne(int index, out string id)
    {
        int fill;
        return LiftOne(index, out id, out fill);
    }

    public bool LiftOne(int index, out string id, out int fill)
    {
        id = null;
        fill = -1;
        int count;
        if (!Peek(index, out id, out count)) return false;
        fill = lootFill[index];
        lootCount[index] = count - 1;
        if (lootCount[index] <= 0) { lootId[index] = null; lootFill[index] = -1; }
        PaintLoot();
        return true;
    }

    public bool Lift(int index, out string id, out int count)
    {
        int fill;
        return Lift(index, out id, out count, out fill);
    }

    public bool Lift(int index, out string id, out int count, out int fill)
    {
        id = null;
        count = 0;
        fill = -1;
        if (index < 0 || index >= LootSlots) return false;
        if (string.IsNullOrEmpty(lootId[index]) || lootCount[index] <= 0) return false;
        id = lootId[index];
        count = lootCount[index];
        fill = lootFill[index];
        lootId[index] = null;
        lootCount[index] = 0;
        lootFill[index] = -1;
        PaintLoot();
        return true;
    }

    public bool Place(int index, string id, int count, out string displacedId, out int displacedCount)
    {
        int displacedFill;
        return Place(index, id, count, -1, out displacedId, out displacedCount, out displacedFill);
    }

    public bool Place(int index, string id, int count, int fill, out string displacedId, out int displacedCount, out int displacedFill)
    {
        displacedId = null;
        displacedCount = 0;
        displacedFill = -1;
        if (index < 0 || index >= LootSlots || string.IsNullOrEmpty(id) || count <= 0) return false;
        bool filled = !string.IsNullOrEmpty(lootId[index]) && lootCount[index] > 0;
        if (!filled)
        {
            lootId[index] = id;
            lootCount[index] = count;
            lootFill[index] = fill;
            lootDurability[index] = incomingDurability;
            PaintLoot();
            return true;
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (lootId[index] == id && pack != null && pack.Stacks(id))
        {
            lootCount[index] += count;
            PaintLoot();
            return true;
        }
        displacedId = lootId[index];
        displacedCount = lootCount[index];
        displacedFill = lootFill[index];
        lootId[index] = id;
        lootCount[index] = count;
        lootFill[index] = fill;
        lootDurability[index] = incomingDurability;
        PaintLoot();
        return true;
    }

    public bool PlaceOne(int index, string id) { return PlaceOne(index, id, -1); }

    public bool PlaceOne(int index, string id, int fill = -1)
    {
        if (index < 0 || index >= LootSlots || string.IsNullOrEmpty(id)) return false;
        bool filled = !string.IsNullOrEmpty(lootId[index]) && lootCount[index] > 0;
        if (!filled)
        {
            lootId[index] = id;
            lootCount[index] = 1;
            lootFill[index] = fill;
            lootDurability[index] = incomingDurability;
            PaintLoot();
            return true;
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (lootId[index] == id && pack != null && pack.Stacks(id))
        {
            lootCount[index]++;
            PaintLoot();
            return true;
        }
        return false;
    }

    public void Restore(int index, string id, int count) { Restore(index, id, count, -1); }

    public void Restore(int index, string id, int count, int fill = -1)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return;
        if (index >= 0 && index < LootSlots && (string.IsNullOrEmpty(lootId[index]) || lootCount[index] <= 0))
        {
            lootId[index] = id;
            lootCount[index] = count;
            lootFill[index] = fill;
            lootDurability[index] = incomingDurability;
            PaintLoot();
            return;
        }
        for (int i = 0; i < LootSlots; i++)
        {
            if (string.IsNullOrEmpty(lootId[i]) || lootCount[i] <= 0)
            {
                lootId[i] = id;
                lootCount[i] = count;
                lootFill[i] = fill;
                lootDurability[i] = incomingDurability;
                PaintLoot();
                return;
            }
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.GiveDurable(id, count, incomingDurability, fill);
    }

    public void Take(int index)
    {
        if (phase != Phase.Open) return;
        if (index < 0 || index >= LootSlots) return;
        if (string.IsNullOrEmpty(lootId[index]) || lootCount[index] <= 0) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !pack.GiveDurable(lootId[index], lootCount[index], lootDurability[index], lootFill[index])) return;
        lootId[index] = null;
        lootCount[index] = 0;
        lootFill[index] = -1;
        PaintLoot();
    }

    void PaintLoot()
    {
        for (int i = 0; i < LootSlots; i++)
        {
            bool filled = !string.IsNullOrEmpty(lootId[i]) && lootCount[i] > 0;
            if (!filled && lootIcon[i] != null) YardDurability.PaintBar(lootIcon[i].transform.parent, null, -1);
            if (lootIcon[i] != null)
            {
                lootIcon[i].gameObject.SetActive(filled);
                if (filled)
                {
                    YardPack pack = Object.FindObjectOfType<YardPack>();
                    if (pack == null || !pack.PaintItemDurable(lootId[i], lootIcon[i], lootMark[i], lootDurability[i], lootFill[i]))
                    {
                        lootIcon[i].sprite = null;
                        lootIcon[i].color = Color.white;
                        if (lootMark[i] != null) lootMark[i].text = "?";
                    }
                }
                else if (lootMark[i] != null)
                    lootMark[i].text = "";
            }
            if (lootCountText[i] != null)
            {
                lootCountText[i].gameObject.SetActive(filled && lootCount[i] > 1);
                if (filled) lootCountText[i].text = lootCount[i].ToString();
            }
        }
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

public class ChestSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    public YardChest chest;
    public int index;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (chest == null) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift) chest.ShiftClick(index);
            else chest.Click(index);
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
            chest.AltClick(index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (chest == null) return;
        string id;
        int count;
        if (!chest.Peek(index, out id, out count)) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ShowItemDurable(id, chest.DurabilityAt(index), (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.HideName();
    }
}
