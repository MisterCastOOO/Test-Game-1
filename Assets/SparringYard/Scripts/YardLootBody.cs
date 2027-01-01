using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A grid container that the pack can move items in and out of, the same way it does with a chest.
// YardChest and YardLootBody both implement it (card/loot-bodies).
public interface IYardGridOwner
{
    bool IsOpen { get; }
    YardGrid Grid { get; }
    void RefreshGridUi();
}

// Looting enemy bodies (card/loot-bodies).
// When an enemy dies it leaves a body. Stand next to it and press E to open it, like a chest:
// the body grid opens beside the pack, and items move by click, right-click and shift-click.
// Loot comes from YardTuning (Loot Bodies group). Bodies and their contents are saved.
//
// On this branch the enemies are skeletons (debug spawn only) and the DEBUG enemies from
// card/enemy-behaviors (F8).
[DefaultExecutionOrder(-50)]
public class YardLootBody : MonoBehaviour, IYardGridOwner
{
    public static readonly List<YardLootBody> All = new List<YardLootBody>();
    static int claimedFrame = -1;
    public static bool ClaimedE { get { return claimedFrame == Time.frameCount; } }

    public string kind = "skeleton";
    YardGrid grid;
    YardGridWidget widget;
    GameObject panel;
    GameObject canvasGo;
    Text prompt;
    Font font;
    TopDownWalker player;
    bool open;
    bool uiBuilt;

    static YardTuning.LootBodiesGroup T { get { return YardTuning.Current.lootBodies; } }

    public bool IsOpen { get { return open && panel != null && panel.activeSelf; } }
    public YardGrid Grid { get { EnsureGrid(); return grid; } }

    void EnsureGrid()
    {
        if (grid != null) return;
        grid = new YardGrid(Mathf.Max(1, T.bodyCols), Mathf.Max(1, T.bodyRows));
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    public static YardLootBody Opened()
    {
        foreach (YardLootBody b in All)
            if (b != null && b.IsOpen) return b;
        return null;
    }

    // Turns a dead enemy into a lootable body and fills it with that enemy's loot.
    public static YardLootBody MakeBody(GameObject enemy, string kind)
    {
        if (enemy == null) return null;
        YardLootBody body = enemy.GetComponent<YardLootBody>();
        if (body != null) return body;
        body = enemy.AddComponent<YardLootBody>();
        body.kind = kind;
        body.FillLoot();
        return body;
    }

    // A saved body whose enemy is gone: a placeholder body on the ground.
    public static YardLootBody SpawnPlaceholder(string kind, Vector2 at)
    {
        var go = new GameObject("Body (" + kind + ")");
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PlaceholderSprite();
        sr.color = new Color(0.45f, 0.36f, 0.30f, 1f);
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float world = sr.sprite.rect.width / Mathf.Max(1f, sr.sprite.pixelsPerUnit);
        float s = tile * 0.8f / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s * 0.5f, 1f);
        sr.sortingOrder = YardFit.FootOrder(at.y) - 1;
        var body = go.AddComponent<YardLootBody>();
        body.kind = kind;
        return body;
    }

    static Sprite placeholder;
    static Sprite PlaceholderSprite()
    {
        if (placeholder != null) return placeholder;
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[16 * 16];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        placeholder = Sprite.Create(tex, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f), 64f);
        return placeholder;
    }

    void FillLoot()
    {
        EnsureGrid();
        YardPack pack = FindObjectOfType<YardPack>();
        string ids;
        string counts;
        if (kind == "skeleton") { ids = T.skeletonLootIds; counts = T.skeletonLootCounts; }
        else if (kind == "chaser") { ids = T.chaserLootIds; counts = T.chaserLootCounts; }
        else if (kind == "fleer") { ids = T.fleerLootIds; counts = T.fleerLootCounts; }
        else { ids = T.guardLootIds; counts = T.guardLootCounts; }
        if (string.IsNullOrEmpty(ids)) return;
        string[] idList = ids.Split(',');
        string[] countList = (counts ?? "").Split(',');
        for (int i = 0; i < idList.Length; i++)
        {
            string id = idList[i].Trim();
            if (id.Length == 0) continue;
            int n = 1;
            if (i < countList.Length) int.TryParse(countList[i].Trim(), out n);
            if (n <= 0) n = 1;
            bool stacks = pack != null && pack.Stacks(id);
            if (!grid.TryAutoPlace(id, n, -1, -1, stacks, YardPack.StackLimit))
                Debug.LogWarning("Body loot did not fit: " + id);
        }
    }

    public bool AddItem(string id, int count, int fill, int durability, bool stacks)
    {
        EnsureGrid();
        return grid.TryAutoPlace(id, count, fill, durability, stacks, YardPack.StackLimit);
    }

    public List<YardSave.GridItemData> CaptureItems()
    {
        EnsureGrid();
        var list = new List<YardSave.GridItemData>();
        foreach (YardGridItem it in grid.Items)
        {
            if (it == null || string.IsNullOrEmpty(it.id) || it.count <= 0) continue;
            list.Add(new YardSave.GridItemData
            {
                id = it.id,
                count = it.count,
                x = it.x,
                y = it.y,
                rotated = it.rotated,
                hasFill = it.fill >= 0,
                fill = it.fill,
                hasDurability = it.durability >= 0,
                durability = it.durability
            });
        }
        return list;
    }

    public void RestoreItems(List<YardSave.GridItemData> items)
    {
        EnsureGrid();
        grid.Clear();
        if (items == null) return;
        YardPack pack = FindObjectOfType<YardPack>();
        foreach (YardSave.GridItemData d in items)
        {
            if (d == null || string.IsNullOrEmpty(d.id)) continue;
            var gi = new YardGridItem
            {
                id = d.id,
                count = d.count,
                x = d.x,
                y = d.y,
                rotated = d.rotated,
                fill = d.hasFill ? d.fill : -1,
                durability = d.hasDurability ? d.durability : -1
            };
            if (!grid.Place(gi))
                grid.TryAutoPlace(d.id, d.count, gi.fill, gi.durability, pack != null && pack.Stacks(d.id), YardPack.StackLimit);
        }
        RefreshGridUi();
    }

    public void RefreshGridUi()
    {
        if (widget != null) widget.RebuildItems();
    }

    float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    bool Near()
    {
        return player != null && player.Alive && Vector2.Distance(transform.position, player.transform.position) <= Tile * Mathf.Max(0.5f, T.openRangeTiles);
    }

    YardLootBody Nearest()
    {
        YardLootBody best = null;
        float bestD = float.MaxValue;
        if (player == null) return null;
        foreach (YardLootBody b in All)
        {
            if (b == null) continue;
            float d = Vector2.Distance(b.transform.position, player.transform.position);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    bool OtherContainerOpen()
    {
        YardChest chest = FindObjectOfType<YardChest>();
        if (chest != null && chest.IsOpen) return true;
        if (YardCamp.Opened() != null) return true;
        YardDeathBag bag = YardDeathBag.Opened();
        if (bag != null) return true;
        return false;
    }

    void Update()
    {
        if (player == null) player = FindObjectOfType<TopDownWalker>();
        if (!uiBuilt) BuildUi();
        bool near = Near();
        if (prompt != null) prompt.gameObject.SetActive(!open && near && this == Nearest() && !OtherContainerOpen());

        if (YardDeath.InDeath || YardSleep.IsSleeping) return;
        // Runs before the campfire, death bag, chest and ground pickups so they can see ClaimedE.
        if (!Input.GetKeyDown(KeyCode.E) || YardInteract.BlocksWorldE || YardInteract.EConsumed) return;
        if (claimedFrame == Time.frameCount) return;
        if (open)
        {
            Close();
            claimedFrame = Time.frameCount;
            YardInteract.ConsumeE();
            return;
        }
        if (!near || this != Nearest() || OtherContainerOpen()) return;
        // If another E interaction is also in reach and closer, let that one handle E.
        if (OtherECloser() || (player != null && YardInteract.HasCloserTarget(this, player.transform.position, Vector2.Distance(transform.position, player.transform.position)))) return;
        Open();
        claimedFrame = Time.frameCount;
        YardInteract.ConsumeE();
    }


    bool OtherECloser()
    {
        if (player == null) return false;
        Vector2 p = player.transform.position;
        float mine = Vector2.Distance(transform.position, p);
        YardChest c = FindObjectOfType<YardChest>();
        if (c != null)
        {
            float dc = Vector2.Distance(c.transform.position, p);
            if (dc <= Tile * 1.25f && dc < mine) return true;
        }
        foreach (YardCamp camp in FindObjectsOfType<YardCamp>())
        {
            float d = Vector2.Distance(camp.transform.position, p);
            if (d <= Tile * 1.35f && d <= mine) return true;
        }
        foreach (YardDeathBag bag in FindObjectsOfType<YardDeathBag>())
        {
            float d = Vector2.Distance(bag.transform.position, p);
            if (d <= Tile * 1.35f && d <= mine) return true;
        }
        foreach (YardStone stone in FindObjectsOfType<YardStone>())
        {
            if (stone == null || stone.IsTaken) continue;
            float d = Vector2.Distance(stone.transform.position, p);
            if (d <= Tile * 1.15f && d <= mine) return true;
        }
        return false;
    }

    void Open()
    {
        open = true;
        if (panel != null) panel.SetActive(true);
        if (prompt != null) prompt.gameObject.SetActive(false);
        RefreshGridUi();
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack != null && !pack.IsOpen) pack.SetOpen(true);
        AlignToPack();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        if (panel != null) panel.SetActive(false);
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
    }

    void LateUpdate()
    {
        if (IsOpen)
        {
            AlignToPack();
            if (player == null || !player.Alive || !Near() || YardDeath.InDeath) Close();
        }
    }

    void AlignToPack()
    {
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null || pack.PanelRoot == null || panel == null) return;
        RectTransform pr = pack.PanelRoot;
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        Vector2 gridPx = YardGridWidget.GridPixelSize(grid.Cols, grid.Rows);
        rt.sizeDelta = new Vector2(gridPx.x + 76f, gridPx.y + 76f);
        rt.anchoredPosition = pr.anchoredPosition + new Vector2(pr.sizeDelta.x + 12f, 0f);
        YardWindowFit.Apply(pack);
    }

    void BuildUi()
    {
        uiBuilt = true;
        EnsureGrid();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }
        canvasGo = new GameObject("BodyCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 115;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        prompt = MakeText("Prompt", canvasGo.transform, "E  Loot body", 22, TextAnchor.MiddleCenter);
        var pr = prompt.rectTransform;
        pr.anchorMin = new Vector2(0.5f, 0f);
        pr.anchorMax = new Vector2(0.5f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 118f);
        pr.sizeDelta = new Vector2(280f, 32f);
        prompt.raycastTarget = false;
        prompt.gameObject.SetActive(false);

        Vector2 gridPx = YardGridWidget.GridPixelSize(grid.Cols, grid.Rows);
        var root = NewImage("BodyLoot", canvasGo.transform);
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

        YardTuning.GridInventoryGroup bodyArt = YardTuning.Current.gridInventory;
        var header = NewImage("Header", root.transform);
        var hrt = header.rectTransform;
        hrt.anchorMin = new Vector2(0.5f, 1f);
        hrt.anchorMax = new Vector2(0.5f, 1f);
        hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, 6f);
        hrt.sizeDelta = new Vector2(bodyArt.headerWidth, bodyArt.headerHeight);
        header.raycastTarget = false;
        if (!YardInventoryArt.Apply(header, "window/header_plate_9slice", true))
            header.color = new Color(0.16f, 0.14f, 0.11f, 0.96f);
        Text title = MakeText("Title", header.transform, "Body", 20, TextAnchor.MiddleCenter);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;
        title.raycastTarget = false;

        var gridGo = new GameObject("BodyGrid");
        gridGo.transform.SetParent(root.transform, false);
        var grt = gridGo.AddComponent<RectTransform>();
        grt.anchorMin = new Vector2(0f, 1f);
        grt.anchorMax = new Vector2(0f, 1f);
        grt.pivot = new Vector2(0f, 1f);
        grt.anchoredPosition = new Vector2(38f, -38f);
        widget = gridGo.AddComponent<YardGridWidget>();
        widget.Init(grid, FindObjectOfType<YardPack>(), this, font);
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

    // ---- Save ----

    public static List<YardSave.BodyData> CaptureAll()
    {
        var list = new List<YardSave.BodyData>();
        foreach (YardLootBody b in All)
        {
            if (b == null) continue;
            list.Add(new YardSave.BodyData
            {
                kind = b.kind,
                x = b.transform.position.x,
                y = b.transform.position.y,
                skeletonCorpse = b.GetComponent<SkeletonEnemy>() != null,
                items = b.CaptureItems()
            });
        }
        return list;
    }

    public static void RestoreAll(List<YardSave.BodyData> bodies)
    {
        // Remove bodies from this session before restoring saved ones.
        var old = new List<YardLootBody>(All);
        foreach (YardLootBody b in old)
        {
            if (b == null) continue;
            b.Close();
            SkeletonEnemy sk = b.GetComponent<SkeletonEnemy>();
            YardActor actor = b.GetComponent<YardActor>();
            if (sk != null) Destroy(sk.gameObject);
            else if (actor != null) Destroy(actor.gameObject);
            else Destroy(b.gameObject);
        }
        All.Clear();
        if (bodies == null) return;
        foreach (YardSave.BodyData d in bodies)
        {
            if (d == null) continue;
            YardLootBody body = SpawnPlaceholder(string.IsNullOrEmpty(d.kind) ? "skeleton" : d.kind, new Vector2(d.x, d.y));
            body.RestoreItems(d.items);
        }
    }
}

// Watches skeletons and debug enemies and turns them into bodies when they die.
public class YardLootWatcher : MonoBehaviour
{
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
        if (FindObjectOfType<YardLootWatcher>() != null) return;
        new GameObject("YardLootWatcher").AddComponent<YardLootWatcher>();
    }

    void Update()
    {
        foreach (SkeletonEnemy sk in FindObjectsOfType<SkeletonEnemy>())
        {
            if (sk != null && !sk.Alive && sk.GetComponent<YardLootBody>() == null)
                YardLootBody.MakeBody(sk.gameObject, "skeleton");
        }
    }
}
