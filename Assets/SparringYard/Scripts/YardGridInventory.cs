using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Equipment slots beside the Stoneshard-style pack grid.
public enum YardEquipSlot
{
    None,
    Head,
    Chest,
    Hands,
    Legs,
    Feet,
    MainHand,
    OffHand,
    Jewelry
}

public struct YardItemFootprint
{
    public int width;
    public int height;
    public YardEquipSlot equipSlot;

    public YardItemFootprint(int width, int height, YardEquipSlot equipSlot = YardEquipSlot.None)
    {
        this.width = Mathf.Max(1, width);
        this.height = Mathf.Max(1, height);
        this.equipSlot = equipSlot;
    }
}

// Single data table for every existing item's grid footprint (in cells) and equipment slot.
public static class YardItemShapes
{
    static readonly Dictionary<string, YardItemFootprint> table = new Dictionary<string, YardItemFootprint>
    {
        // Weapons and tools (Main Hand)
        { "dagger",       new YardItemFootprint(1, 2, YardEquipSlot.MainHand) },
        { "sword",        new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },
        { "mace",         new YardItemFootprint(1, 3, YardEquipSlot.MainHand) },
        { "axe",          new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },
        { "crudeAxe",     new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },
        { "pick",         new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },
        { "crudePick",    new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },
        { "spear",        new YardItemFootprint(1, 4, YardEquipSlot.MainHand) },
        { "bow",          new YardItemFootprint(2, 3, YardEquipSlot.MainHand) },

        // Off Hand
        { "shield",       new YardItemFootprint(2, 2, YardEquipSlot.OffHand) },

        // Armor (Chest)
        { "mail",         new YardItemFootprint(2, 3, YardEquipSlot.Chest) },
        { "leatherArmor", new YardItemFootprint(2, 3, YardEquipSlot.Chest) },
        { "leatherCap",    new YardItemFootprint(2, 2, YardEquipSlot.Head) },
        { "leatherGloves", new YardItemFootprint(2, 2, YardEquipSlot.Hands) },
        { "leatherPants",  new YardItemFootprint(2, 2, YardEquipSlot.Legs) },
        { "leatherBoots",  new YardItemFootprint(2, 2, YardEquipSlot.Feet) },

        // Consumables and food
        { "berries",      new YardItemFootprint(1, 1) },
        { "driedberries", new YardItemFootprint(1, 1) },
        { "tonic",        new YardItemFootprint(1, 2) },
        { "rawmeat",      new YardItemFootprint(1, 1) },
        { "cookedmeat",   new YardItemFootprint(1, 1) },
        { "bread",        new YardItemFootprint(1, 1) },
        { "heartyMeal",   new YardItemFootprint(2, 1) },
        { "skin",         new YardItemFootprint(1, 2) },

        // Materials, tools and placeables
        { "stone",        new YardItemFootprint(1, 1) },
        { "flint",        new YardItemFootprint(1, 1) },
        { "twig",         new YardItemFootprint(1, 1) },
        { "thatch",       new YardItemFootprint(1, 2) },
        { "bowstring",    new YardItemFootprint(1, 1) },
        { "starter",      new YardItemFootprint(1, 1) },
        { "stick",        new YardItemFootprint(1, 2) },
        { "log",          new YardItemFootprint(1, 2) },
        { "leather",      new YardItemFootprint(2, 2) },
        { "camp",         new YardItemFootprint(2, 2) },

        // Skill books
        { "bookHeartyMeal",   new YardItemFootprint(1, 2) },
        { "bookLeatherArmor", new YardItemFootprint(1, 2) },
        { "bookBow",          new YardItemFootprint(1, 2) },

        // footprints.json sizes for items that previously used the 1x1 default
        { "campWall",     new YardItemFootprint(2, 2) },
        { "campDoor",     new YardItemFootprint(1, 2) },
        { "campBed",      new YardItemFootprint(2, 1) },
        { "campChest",    new YardItemFootprint(2, 2) },
        { "campBench",    new YardItemFootprint(2, 1) },
        { "workbench",    new YardItemFootprint(2, 2) },
        { "chest",        new YardItemFootprint(2, 2) },
        { "dryingRack",   new YardItemFootprint(2, 2) },
        { "hide",         new YardItemFootprint(2, 2) },
        { "hideCloak",    new YardItemFootprint(2, 3) },
        { "arrow",        new YardItemFootprint(1, 3) },
        { "splint",       new YardItemFootprint(1, 2) },
        { "hoe",          new YardItemFootprint(1, 3) },
        { "wheat",        new YardItemFootprint(1, 2) },
        { "snare",        new YardItemFootprint(1, 1) },
        { "caltrops",     new YardItemFootprint(1, 1) },
        { "driedmeat",    new YardItemFootprint(1, 1) },
        { "bandage",      new YardItemFootprint(1, 1) },
        { "turnipSeed",   new YardItemFootprint(1, 1) },
        { "wheatSeed",    new YardItemFootprint(1, 1) },
        { "turnip",       new YardItemFootprint(1, 1) },
    };

    public static YardItemFootprint Get(string id)
    {
        YardItemFootprint fp;
        if (!string.IsNullOrEmpty(id) && table.TryGetValue(id, out fp)) return fp;
        return new YardItemFootprint(1, 1, YardEquipSlot.None);
    }

    public static void Size(string id, bool rotated, out int width, out int height)
    {
        YardItemFootprint fp = Get(id);
        if (rotated)
        {
            width = fp.height;
            height = fp.width;
        }
        else
        {
            width = fp.width;
            height = fp.height;
        }
    }

    public static bool CanRotate(string id)
    {
        YardItemFootprint fp = Get(id);
        return fp.width != fp.height;
    }

    public static bool Accepts(YardEquipSlot slot, string id)
    {
        if (slot == YardEquipSlot.None || string.IsNullOrEmpty(id)) return false;
        return Get(id).equipSlot == slot;
    }

    public static string SlotKey(YardEquipSlot slot)
    {
        switch (slot)
        {
            case YardEquipSlot.Head: return "head";
            case YardEquipSlot.Chest: return "chest";
            case YardEquipSlot.Hands: return "hands";
            case YardEquipSlot.Legs: return "legs";
            case YardEquipSlot.Feet: return "feet";
            case YardEquipSlot.MainHand: return "mainHand";
            case YardEquipSlot.OffHand: return "offHand";
            case YardEquipSlot.Jewelry: return "jewelry";
            default: return "";
        }
    }

    public static YardEquipSlot ParseSlot(string key)
    {
        switch (key)
        {
            case "head": return YardEquipSlot.Head;
            case "chest": return YardEquipSlot.Chest;
            case "hands": return YardEquipSlot.Hands;
            case "legs": return YardEquipSlot.Legs;
            case "feet": return YardEquipSlot.Feet;
            case "mainHand": return YardEquipSlot.MainHand;
            case "offHand": return YardEquipSlot.OffHand;
            case "jewelry": return YardEquipSlot.Jewelry;
            default: return YardEquipSlot.None;
        }
    }

    public static void EquipSlotCellSize(YardEquipSlot slot, out int cols, out int rows)
    {
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        if (g == null) g = new YardTuning.GridInventoryGroup();
        switch (slot)
        {
            case YardEquipSlot.Head:     cols = g.headSlotCols;     rows = g.headSlotRows;     return;
            case YardEquipSlot.Chest:    cols = g.chestSlotCols;    rows = g.chestSlotRows;    return;
            case YardEquipSlot.Hands:    cols = g.handsSlotCols;    rows = g.handsSlotRows;    return;
            case YardEquipSlot.Legs:     cols = g.legsSlotCols;     rows = g.legsSlotRows;     return;
            case YardEquipSlot.Feet:     cols = g.feetSlotCols;     rows = g.feetSlotRows;     return;
            case YardEquipSlot.MainHand: cols = g.mainHandSlotCols; rows = g.mainHandSlotRows; return;
            case YardEquipSlot.OffHand:  cols = g.offHandSlotCols;  rows = g.offHandSlotRows;  return;
            case YardEquipSlot.Jewelry:  cols = g.jewelrySlotCols;  rows = g.jewelrySlotRows;  return;
            default:                     cols = 1;                  rows = 1;                  return;
        }
    }
}

public class YardGridItem
{
    public string id;
    public int count;
    public int x;
    public int y;
    public bool rotated;
    public int fill = -1;
    public int durability = -1;

    public int Width
    {
        get
        {
            int w, h;
            YardItemShapes.Size(id, rotated, out w, out h);
            return w;
        }
    }

    public int Height
    {
        get
        {
            int w, h;
            YardItemShapes.Size(id, rotated, out w, out h);
            return h;
        }
    }

    public bool Covers(int cx, int cy)
    {
        return cx >= x && cx < x + Width && cy >= y && cy < y + Height;
    }

    public YardGridItem Clone()
    {
        return new YardGridItem
        {
            id = id,
            count = count,
            x = x,
            y = y,
            rotated = rotated,
            fill = fill,
            durability = durability
        };
    }
}

// 2D cell-grid container shared by the player's pack and chests.
public class YardGrid
{
    public int Cols { get; private set; }
    public int Rows { get; private set; }
    public readonly List<YardGridItem> Items = new List<YardGridItem>();

    public YardGrid(int cols, int rows)
    {
        Cols = Mathf.Max(1, cols);
        Rows = Mathf.Max(1, rows);
    }

    public void Resize(int cols, int rows)
    {
        Cols = Mathf.Max(1, cols);
        Rows = Mathf.Max(1, rows);
    }

    public void Clear()
    {
        Items.Clear();
    }

    public YardGridItem ItemAt(int cx, int cy)
    {
        if (cx < 0 || cy < 0 || cx >= Cols || cy >= Rows) return null;
        for (int i = 0; i < Items.Count; i++)
            if (Items[i] != null && Items[i].Covers(cx, cy)) return Items[i];
        return null;
    }

    public bool InBounds(int x, int y, int w, int h)
    {
        return x >= 0 && y >= 0 && w > 0 && h > 0 && x + w <= Cols && y + h <= Rows;
    }

    public bool CanPlace(int x, int y, int w, int h, YardGridItem ignore = null)
    {
        if (!InBounds(x, y, w, h)) return false;
        for (int i = 0; i < Items.Count; i++)
        {
            YardGridItem it = Items[i];
            if (it == null || it == ignore) continue;
            if (x < it.x + it.Width && x + w > it.x && y < it.y + it.Height && y + h > it.y)
                return false;
        }
        return true;
    }

    public void OverlappingItems(int x, int y, int w, int h, List<YardGridItem> results)
    {
        results.Clear();
        for (int i = 0; i < Items.Count; i++)
        {
            YardGridItem it = Items[i];
            if (it == null) continue;
            if (x < it.x + it.Width && x + w > it.x && y < it.y + it.Height && y + h > it.y)
                results.Add(it);
        }
    }

    public bool Place(YardGridItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.id) || item.count <= 0) return false;
        int w, h;
        YardItemShapes.Size(item.id, item.rotated, out w, out h);
        if (!CanPlace(item.x, item.y, w, h)) return false;
        Items.Add(item);
        return true;
    }

    public bool Remove(YardGridItem item)
    {
        return Items.Remove(item);
    }

    public bool FindSpot(string id, out int outX, out int outY, out bool outRotated)
    {
        int w, h;
        YardItemShapes.Size(id, false, out w, out h);
        for (int row = 0; row <= Rows - h; row++)
        {
            for (int col = 0; col <= Cols - w; col++)
            {
                if (CanPlace(col, row, w, h))
                {
                    outX = col;
                    outY = row;
                    outRotated = false;
                    return true;
                }
            }
        }
        if (w != h)
        {
            for (int row = 0; row <= Rows - w; row++)
            {
                for (int col = 0; col <= Cols - h; col++)
                {
                    if (CanPlace(col, row, h, w))
                    {
                        outX = col;
                        outY = row;
                        outRotated = true;
                        return true;
                    }
                }
            }
        }
        outX = 0;
        outY = 0;
        outRotated = false;
        return false;
    }

    // Atomic check: returns true if the full count can fit (merging into existing stacks first, then free spots).
    public bool CanAutoPlace(string id, int count, bool stacks, int maxStack)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return false;
        maxStack = Mathf.Max(1, maxStack);
        int left = count;
        if (stacks)
        {
            for (int i = 0; i < Items.Count && left > 0; i++)
            {
                YardGridItem it = Items[i];
                if (it == null || it.id != id || it.count >= maxStack) continue;
                left -= Mathf.Min(left, maxStack - it.count);
            }
        }
        if (left <= 0) return true;

        bool[,] used = new bool[Cols, Rows];
        for (int i = 0; i < Items.Count; i++)
        {
            YardGridItem it = Items[i];
            if (it == null) continue;
            int iw = it.Width;
            int ih = it.Height;
            for (int dx = 0; dx < iw; dx++)
                for (int dy = 0; dy < ih; dy++)
                    if (it.x + dx >= 0 && it.x + dx < Cols && it.y + dy >= 0 && it.y + dy < Rows)
                        used[it.x + dx, it.y + dy] = true;
        }

        int w, h;
        YardItemShapes.Size(id, false, out w, out h);
        int perSlot = stacks ? maxStack : 1;
        while (left > 0)
        {
            int px, py, pw, ph;
            if (!FindSpotOnMask(used, w, h, out px, out py, out pw, out ph))
                return false;
            for (int dx = 0; dx < pw; dx++)
                for (int dy = 0; dy < ph; dy++)
                    used[px + dx, py + dy] = true;
            left -= Mathf.Min(left, perSlot);
        }
        return true;
    }

    bool FindSpotOnMask(bool[,] used, int w, int h, out int px, out int py, out int pw, out int ph)
    {
        for (int row = 0; row <= Rows - h; row++)
        {
            for (int col = 0; col <= Cols - w; col++)
            {
                if (FitsOnMask(used, col, row, w, h))
                {
                    px = col; py = row; pw = w; ph = h;
                    return true;
                }
            }
        }
        if (w != h)
        {
            for (int row = 0; row <= Rows - w; row++)
            {
                for (int col = 0; col <= Cols - h; col++)
                {
                    if (FitsOnMask(used, col, row, h, w))
                    {
                        px = col; py = row; pw = h; ph = w;
                        return true;
                    }
                }
            }
        }
        px = py = pw = ph = 0;
        return false;
    }

    bool FitsOnMask(bool[,] used, int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (used[x + dx, y + dy]) return false;
        return true;
    }

    public bool TryAutoPlace(string id, int count, int fill, int durability, bool stacks, int maxStack)
    {
        if (!CanAutoPlace(id, count, stacks, maxStack)) return false;
        maxStack = Mathf.Max(1, maxStack);
        int left = count;
        if (stacks)
        {
            for (int i = 0; i < Items.Count && left > 0; i++)
            {
                YardGridItem it = Items[i];
                if (it == null || it.id != id || it.count >= maxStack) continue;
                int add = Mathf.Min(left, maxStack - it.count);
                if (YardSpoilage.Perishable(id)) it.durability = Mathf.Max(it.durability, durability);
                it.count += add;
                left -= add;
            }
        }
        int perSlot = stacks ? maxStack : 1;
        while (left > 0)
        {
            int x, y;
            bool rot;
            if (!FindSpot(id, out x, out y, out rot)) return false;
            int chunk = Mathf.Min(left, perSlot);
            Items.Add(new YardGridItem
            {
                id = id,
                count = chunk,
                x = x,
                y = y,
                rotated = rot,
                fill = fill,
                durability = durability
            });
            left -= chunk;
        }
        return true;
    }

    public int Count(string id)
    {
        int total = 0;
        for (int i = 0; i < Items.Count; i++)
            if (Items[i] != null && Items[i].id == id) total += Items[i].count;
        return total;
    }

    public int Drain(string id, int left)
    {
        for (int i = Items.Count - 1; i >= 0 && left > 0; i--)
        {
            YardGridItem it = Items[i];
            if (it == null || it.id != id) continue;
            int take = Mathf.Min(left, it.count);
            it.count -= take;
            left -= take;
            if (it.count <= 0) Items.RemoveAt(i);
        }
        return left;
    }
}

// Reusable UI widget for a Stoneshard-style cell grid (used by both YardPack and YardChest).
public class YardGridWidget : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    YardGrid grid;
    YardPack pack;
    IYardGridOwner chest;
    Font font;
    RectTransform rootRt;
    RectTransform itemsLayer;
    RectTransform highlightLayer;

    Image[,] cellFrames;
    Image[,] cellInteriors;
    Image[,] highlightCells;
    readonly List<GameObject> itemViews = new List<GameObject>();
    class HotbarSelectionView
    {
        public YardGridItem item;
        public Image image;
    }
    readonly List<HotbarSelectionView> hotbarSelections = new List<HotbarSelectionView>();
    int shownHotbarSelection = -2;
    readonly List<YardGridItem> scratchOverlap = new List<YardGridItem>();

    bool pointerInside;
    int hoverCol = -1;
    int hoverRow = -1;

    public YardGrid Grid { get { return grid; } }
    public RectTransform Root { get { return rootRt; } }
    public bool PointerInside { get { return pointerInside; } }

    public static Vector2 GridPixelSize(int cols, int rows)
    {
        YardTuning.GridInventoryGroup g = Tuning();
        int pitch = g.CellPitch;
        int gutter = Mathf.Max(0, g.cellGutter);
        return new Vector2(cols * pitch - gutter, rows * pitch - gutter);
    }

    static YardTuning.GridInventoryGroup Tuning()
    {
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        return g != null ? g : new YardTuning.GridInventoryGroup();
    }

    public void Init(YardGrid targetGrid, YardPack ownerPack, IYardGridOwner ownerChest, Font uiFont)
    {
        grid = targetGrid;
        pack = ownerPack;
        chest = ownerChest;
        font = uiFont;
        rootRt = GetComponent<RectTransform>();
        if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();

        // Invisible raycast catcher covering the whole grid so pointer hover/clicks work cleanly.
        Image catcher = GetComponent<Image>();
        if (catcher == null) catcher = gameObject.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);
        catcher.raycastTarget = true;

        BuildCells();
        RebuildItems();
    }

    void BuildCells()
    {
        YardTuning.GridInventoryGroup g = Tuning();
        int cellSize = g.EffectiveCellSize;
        int border = Mathf.Max(0, g.cellBorder);
        int pitch = g.CellPitch;
        int outer = cellSize + border * 2;
        int cols = grid.Cols;
        int rows = grid.Rows;

        rootRt.sizeDelta = GridPixelSize(cols, rows);

        var cellsGo = new GameObject("Cells");
        cellsGo.transform.SetParent(transform, false);
        var cellsRt = cellsGo.AddComponent<RectTransform>();
        cellsRt.anchorMin = Vector2.zero;
        cellsRt.anchorMax = Vector2.one;
        cellsRt.offsetMin = Vector2.zero;
        cellsRt.offsetMax = Vector2.zero;

        cellFrames = new Image[cols, rows];
        cellInteriors = new Image[cols, rows];

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                var frameGo = new GameObject("Cell_" + col + "_" + row);
                frameGo.transform.SetParent(cellsGo.transform, false);
                var frame = frameGo.AddComponent<Image>();
                frame.color = g.cellBorderColor;
                frame.raycastTarget = false;
                var frt = frame.rectTransform;
                frt.anchorMin = new Vector2(0f, 1f);
                frt.anchorMax = new Vector2(0f, 1f);
                frt.pivot = new Vector2(0f, 1f);
                frt.anchoredPosition = new Vector2(col * pitch, -row * pitch);
                frt.sizeDelta = new Vector2(outer, outer);
                cellFrames[col, row] = frame;
                bool hotbarRow = row == 0 && chest == null && pack != null && grid == pack.Grid;
                string cellArt = hotbarRow && YardInventoryArt.HdUi ? "grid/cell_hotbar" : "grid/cell_normal";
                if (YardInventoryArt.Apply(frame, cellArt, false))
                {
                    // Art cells are the full cell, placed on the pitch.
                    frt.sizeDelta = new Vector2(cellSize, cellSize);
                }

                var innerGo = new GameObject("Inner");
                innerGo.transform.SetParent(frameGo.transform, false);
                var inner = innerGo.AddComponent<Image>();
                inner.color = g.cellColor;
                inner.raycastTarget = false;
                var irt = inner.rectTransform;
                irt.anchorMin = new Vector2(0f, 1f);
                irt.anchorMax = new Vector2(0f, 1f);
                irt.pivot = new Vector2(0f, 1f);
                irt.anchoredPosition = new Vector2(border, -border);
                irt.sizeDelta = new Vector2(cellSize, cellSize);
                cellInteriors[col, row] = inner;
                if (frame.sprite != null) inner.enabled = false;

                // Only the player's top row is the hotbar. Reuse the existing cell graphics.
                if (row == 0 && chest == null && pack != null && grid == pack.Grid)
                {
                    if (frame.sprite != null && YardInventoryArt.HdUi)
                    {
                        frame.color = Color.white;
                    }
                    else if (frame.sprite != null)
                    {
                        frame.color = new Color(1f, 0.84f, 0.52f, 1f);
                    }
                    else
                    {
                        frame.color = new Color(0.83f, 0.66f, 0.30f, 1f);
                        inner.color = new Color(0.29f, 0.25f, 0.14f, 1f);
                    }
                    var markGo = new GameObject("HotbarMark_" + (col + 1), typeof(RectTransform));
                    markGo.transform.SetParent(frameGo.transform, false);
                    Image mark = markGo.AddComponent<Image>();
                    if (frame.sprite != null)
                    {
                        mark.sprite = frame.sprite;
                        mark.type = frame.type;
                    }
                    mark.color = YardInventoryArt.HdUi ? Color.clear : new Color(0.90f, 0.68f, 0.25f, 0.25f);
                    mark.raycastTarget = false;
                    RectTransform mrt = mark.rectTransform;
                    mrt.anchorMin = Vector2.zero;
                    mrt.anchorMax = Vector2.one;
                    mrt.offsetMin = Vector2.zero;
                    mrt.offsetMax = Vector2.zero;
                    if (!YardInventoryArt.HdUi)
                    {
                        Outline outline = markGo.AddComponent<Outline>();
                        outline.effectColor = new Color(0.88f, 0.69f, 0.30f, 0.9f);
                        outline.effectDistance = new Vector2(1f, -1f);
                    }

                    Text key = MakeLabel("HotbarKey", frameGo.transform, (col + 1).ToString(), 13, TextAnchor.UpperLeft);
                    RectTransform krt = key.rectTransform;
                    krt.anchorMin = Vector2.zero;
                    krt.anchorMax = Vector2.one;
                    krt.offsetMin = new Vector2(4f, 0f);
                    krt.offsetMax = new Vector2(0f, -2f);
                }
            }
        }

        var itemsGo = new GameObject("Items");
        itemsGo.transform.SetParent(transform, false);
        itemsLayer = itemsGo.AddComponent<RectTransform>();
        itemsLayer.anchorMin = Vector2.zero;
        itemsLayer.anchorMax = Vector2.one;
        itemsLayer.offsetMin = Vector2.zero;
        itemsLayer.offsetMax = Vector2.zero;

        var hlGo = new GameObject("Highlights");
        hlGo.transform.SetParent(transform, false);
        highlightLayer = hlGo.AddComponent<RectTransform>();
        highlightLayer.anchorMin = Vector2.zero;
        highlightLayer.anchorMax = Vector2.one;
        highlightLayer.offsetMin = Vector2.zero;
        highlightLayer.offsetMax = Vector2.zero;

        highlightCells = new Image[cols, rows];
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                var hGo = new GameObject("HL_" + col + "_" + row);
                hGo.transform.SetParent(highlightLayer, false);
                var img = hGo.AddComponent<Image>();
                img.color = Color.clear;
                img.raycastTarget = false;
                var hrt = img.rectTransform;
                hrt.anchorMin = new Vector2(0f, 1f);
                hrt.anchorMax = new Vector2(0f, 1f);
                hrt.pivot = new Vector2(0f, 1f);
                bool artCells = cellFrames[col, row] != null && cellFrames[col, row].sprite != null;
                hrt.anchoredPosition = artCells
                    ? new Vector2(col * pitch, -row * pitch)
                    : new Vector2(col * pitch + border, -(row * pitch + border));
                hrt.sizeDelta = new Vector2(cellSize, cellSize);
                img.gameObject.SetActive(false);
                highlightCells[col, row] = img;
            }
        }

        // Draw hotbar key numbers above items so occupied cells still show their keys.
        if (YardInventoryArt.HdUi && chest == null && pack != null && grid == pack.Grid && rows > 0)
        {
            var keysGo = new GameObject("HotbarKeys", typeof(RectTransform));
            keysGo.transform.SetParent(transform, false);
            var keysRt = keysGo.GetComponent<RectTransform>();
            keysRt.anchorMin = Vector2.zero;
            keysRt.anchorMax = Vector2.one;
            keysRt.offsetMin = Vector2.zero;
            keysRt.offsetMax = Vector2.zero;
            for (int col = 0; col < cols; col++)
            {
                Transform oldKey = cellFrames[col, 0].transform.Find("HotbarKey");
                if (oldKey == null) continue;
                oldKey.SetParent(keysGo.transform, false);
                RectTransform krt = oldKey.GetComponent<RectTransform>();
                krt.anchorMin = krt.anchorMax = new Vector2(0f, 1f);
                krt.pivot = new Vector2(0f, 1f);
                krt.anchoredPosition = new Vector2(col * pitch + 3f, -2f);
                krt.sizeDelta = new Vector2(Mathf.Max(1f, cellSize - 6f), 18f);
                Text key = oldKey.GetComponent<Text>();
                key.alignment = TextAnchor.UpperLeft;
                key.color = new Color(232f / 255f, 223f / 255f, 200f / 255f, 1f);
                Outline outline = oldKey.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.04f, 0.06f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);
            }
        }
    }

    public void RebuildItems()
    {
        if (itemsLayer == null || grid == null) return;
        for (int i = 0; i < itemViews.Count; i++)
            if (itemViews[i] != null) Destroy(itemViews[i]);
        itemViews.Clear();
        hotbarSelections.Clear();

        YardPack p = pack != null ? pack : Object.FindObjectOfType<YardPack>();
        YardTuning.GridInventoryGroup g = Tuning();
        int border = Mathf.Max(0, g.cellBorder);
        int pitch = g.CellPitch;

        for (int i = 0; i < grid.Items.Count; i++)
        {
            YardGridItem item = grid.Items[i];
            if (item == null || string.IsNullOrEmpty(item.id) || item.count <= 0) continue;

            int w = item.Width;
            int h = item.Height;
            float pxW = g.ItemPixelWidth(w);
            float pxH = g.ItemPixelHeight(h);

            var tileGo = new GameObject("Item_" + item.id + "_" + item.x + "_" + item.y);
            tileGo.transform.SetParent(itemsLayer, false);
            var bg = tileGo.AddComponent<Image>();
            bg.color = g.itemFillColor;
            bg.raycastTarget = false;
            bool artCell = cellFrames != null && cellFrames.Length > 0 && cellFrames[0, 0] != null && cellFrames[0, 0].sprite != null;
            int inset = artCell ? 0 : border;
            bool hd = YardInventoryArt.HdUi;
            bool onHotbar = hd && chest == null && pack != null && grid == pack.Grid && item.y == 0;
            if (artCell && (hd || w > 1 || h > 1))
            {
                string backdrop = onHotbar ? "grid/occupied_block_hotbar_backdrop_9slice" : "grid/occupied_block_backdrop_9slice";
                if (!YardInventoryArt.Apply(bg, backdrop, true))
                    bg.color = g.itemFillColor;
                if (YardCozyArt.UiEnabled)
                {
                    var outlineGo = new GameObject("Outline");
                    outlineGo.transform.SetParent(tileGo.transform, false);
                    var outlineImg = outlineGo.AddComponent<Image>();
                    outlineImg.raycastTarget = false;
                    var ort = outlineImg.rectTransform;
                    ort.anchorMin = Vector2.zero;
                    ort.anchorMax = Vector2.one;
                    ort.offsetMin = Vector2.zero;
                    ort.offsetMax = Vector2.zero;
                    string outlineArt = onHotbar ? "grid/occupied_block_hotbar_outline_9slice" : "grid/occupied_block_outline_9slice";
                    if (!YardInventoryArt.Apply(outlineImg, outlineArt, true))
                        Object.Destroy(outlineGo);
                }
            }
            else if (artCell)
            {
                bg.color = Color.clear;
            }
            var trt = bg.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(0f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(item.x * pitch + inset, -(item.y * pitch + inset));
            trt.sizeDelta = new Vector2(pxW, pxH);

            // The selected frame sits above the item backing and below the item icon.
            if (onHotbar)
            {
                var selectedGo = new GameObject("HotbarSelected");
                selectedGo.transform.SetParent(tileGo.transform, false);
                Image selected = selectedGo.AddComponent<Image>();
                selected.raycastTarget = false;
                YardInventoryArt.Apply(selected, "grid/cell_hotbar_selected", false);
                RectTransform srt = selected.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0f, 1f);
                srt.sizeDelta = new Vector2(g.EffectiveCellSize, g.EffectiveCellSize);
                selectedGo.SetActive(false);
                hotbarSelections.Add(new HotbarSelectionView { item = item, image = selected });
            }

            // Icon scaled into the (52*W - 4) x (52*H - 4) rect; rotated 90 deg when item.rotated is true.
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(tileGo.transform, false);
            var icon = iconGo.AddComponent<Image>();
            icon.raycastTarget = false;
            var irt = icon.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = Vector2.zero;
            float cozyIcon = YardCozyArt.UiEnabled ? g.EffectiveIconSize : 0f;
            float iw = cozyIcon > 0f && w == 1 && h == 1 ? cozyIcon : (cozyIcon > 0f ? Mathf.Max(cozyIcon, pxW - 8f) : pxW);
            float ih = cozyIcon > 0f && w == 1 && h == 1 ? cozyIcon : (cozyIcon > 0f ? Mathf.Max(cozyIcon, pxH - 8f) : pxH);
            bool hdIcon = hd && p != null && p.HasHdIcon(item.id);
            if (hdIcon)
            {
                // The image rect stays in the unrotated canvas orientation; rotating about its centre fills the rotated footprint.
                int uw, uh;
                YardItemShapes.Size(item.id, false, out uw, out uh);
                irt.sizeDelta = new Vector2(g.ItemPixelWidth(uw), g.ItemPixelHeight(uh));
                irt.pivot = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = Vector2.zero;
                irt.localRotation = item.rotated ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
            }
            else if (item.rotated)
            {
                irt.sizeDelta = new Vector2(ih, iw);
                irt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
            else
            {
                irt.sizeDelta = new Vector2(iw, ih);
                irt.localRotation = Quaternion.identity;
            }

            Text mark = MakeLabel("Mark", iconGo.transform, "", 22, TextAnchor.MiddleCenter);
            var mrt = mark.rectTransform;
            mrt.anchorMin = Vector2.zero;
            mrt.anchorMax = Vector2.one;
            mrt.offsetMin = Vector2.zero;
            mrt.offsetMax = Vector2.zero;

            if (p != null)
                p.PaintGridIcon(item.id, icon, mark, item.fill);

            // Stack count in lower right (always upright).
            if (item.count > 1)
            {
                float digitH = g.digitHeight;
                bool drewDigits = YardInventoryArt.DrawDigits(tileGo.transform, item.count.ToString(), pxW - 3f, pxH - digitH - 2f, true);
                if (!drewDigits)
                {
                    Text count = MakeLabel("Count", tileGo.transform, item.count.ToString(), 15, TextAnchor.LowerRight);
                    var crt = count.rectTransform;
                    crt.anchorMin = Vector2.zero;
                    crt.anchorMax = Vector2.one;
                    crt.offsetMin = new Vector2(0f, 2f);
                    crt.offsetMax = new Vector2(-4f, 0f);
                    var outline = count.gameObject.AddComponent<Outline>();
                    outline.effectColor = Color.black;
                    outline.effectDistance = new Vector2(1f, -1f);
                }
            }

            // Water skin bar along bottom.
            if (item.id == "skin")
            {
                int maxDrinks = Mathf.Max(1, YardTuning.Current.consumables.waterSkinDrinks);
                int drinks = item.fill < 0 ? maxDrinks : Mathf.Clamp(item.fill, 0, maxDrinks);
                float frac = (float)drinks / maxDrinks;
                var wBackGo = new GameObject("WaterBar");
                wBackGo.transform.SetParent(tileGo.transform, false);
                var wBack = wBackGo.AddComponent<Image>();
                wBack.color = new Color(0.05f, 0.07f, 0.10f, 0.9f);
                wBack.raycastTarget = false;
                var wbrt = wBack.rectTransform;
                wbrt.anchorMin = new Vector2(0.08f, 0.03f);
                wbrt.anchorMax = new Vector2(0.92f, 0.09f);
                wbrt.offsetMin = Vector2.zero;
                wbrt.offsetMax = Vector2.zero;

                var wFillGo = new GameObject("WaterFill");
                wFillGo.transform.SetParent(wBackGo.transform, false);
                var wFill = wFillGo.AddComponent<Image>();
                wFill.color = new Color(0.22f, 0.55f, 0.95f, 1f);
                wFill.raycastTarget = false;
                var wfrt = wFill.rectTransform;
                wfrt.anchorMin = Vector2.zero;
                wfrt.anchorMax = new Vector2(frac, 1f);
                wfrt.offsetMin = Vector2.zero;
                wfrt.offsetMax = Vector2.zero;
            }

            // Durability bar along bottom for tools.
            if (YardDurability.IsTool(item.id))
                YardDurability.PaintBar(tileGo.transform, item.id, item.durability);

            itemViews.Add(tileGo);
        }
        shownHotbarSelection = -2;
        RefreshHotbarSelection();
    }

    void LateUpdate()
    {
        RefreshHotbarSelection();
    }

    void RefreshHotbarSelection()
    {
        if (!YardInventoryArt.HdUi || cellFrames == null || grid == null || chest != null || pack == null || grid != pack.Grid) return;
        if (grid.Rows <= 0) return;
        int selected = pack.SelectedHotbarIndex;
        if (selected == shownHotbarSelection) return;
        shownHotbarSelection = selected;
        int pitch = Tuning().CellPitch;
        for (int col = 0; col < grid.Cols; col++)
            YardInventoryArt.Apply(cellFrames[col, 0], col == selected ? "grid/cell_hotbar_selected" : "grid/cell_hotbar", false);
        for (int i = 0; i < hotbarSelections.Count; i++)
        {
            HotbarSelectionView view = hotbarSelections[i];
            if (view.image == null || view.item == null) continue;
            bool show = view.item.Covers(selected, 0);
            if (show)
            {
                int inset = cellFrames[0, 0] != null && cellFrames[0, 0].sprite != null ? 0 : Mathf.Max(0, Tuning().cellBorder);
                view.image.rectTransform.anchoredPosition = new Vector2((selected - view.item.x) * pitch - inset, inset);
            }
            if (view.image.gameObject.activeSelf != show) view.image.gameObject.SetActive(show);
        }
    }

    Text MakeLabel(string name, Transform parent, string text, int size, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = align;
        label.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        label.raycastTarget = false;
        return label;
    }

    void Update()
    {
        if (!pointerInside || grid == null)
        {
            ClearHighlights();
            return;
        }

        int cx, cy;
        if (!ScreenToCell(Input.mousePosition, out cx, out cy))
        {
            hoverCol = -1;
            hoverRow = -1;
            ClearHighlights();
            YardPack pOut = pack != null ? pack : Object.FindObjectOfType<YardPack>();
            if (pOut != null) pOut.HideName();
            return;
        }

        hoverCol = cx;
        hoverRow = cy;

        YardPack p = pack != null ? pack : Object.FindObjectOfType<YardPack>();
        if (p == null)
        {
            ClearHighlights();
            return;
        }

        if (p.Holding)
        {
            p.HideName();
            int ox, oy, w, h;
            bool valid = EvaluateHeldPlacement(p, cx, cy, out ox, out oy, out w, out h);
            PaintHighlight(ox, oy, w, h, valid);
        }
        else
        {
            ClearHighlights();
            PaintHover(cx, cy);
            YardGridItem hovered = grid.ItemAt(cx, cy);
            if (hovered != null) p.ShowItemFull(hovered.id, hovered.durability, rootRt);
            else p.HideName();
        }
    }

    public bool ScreenToCell(Vector2 screenPos, out int col, out int row)
    {
        col = -1;
        row = -1;
        if (rootRt == null || grid == null) return false;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screenPos, null, out local))
            return false;
        // Root pivot is (0, 1): local.x is [0..width], local.y is [-height..0].
        float x = local.x;
        float y = -local.y;
        int pitch = Tuning().CellPitch;
        col = Mathf.FloorToInt(x / pitch);
        row = Mathf.FloorToInt(y / pitch);
        if (col < 0 || col >= grid.Cols || row < 0 || row >= grid.Rows) return false;
        return true;
    }

    public bool EvaluateHeldPlacement(YardPack p, int cursorCol, int cursorRow, out int originX, out int originY, out int w, out int h)
    {
        YardItemShapes.Size(p.HeldId, p.HeldRotated, out w, out h);
        originX = cursorCol - (w - 1) / 2;
        originY = cursorRow - (h - 1) / 2;
        if (!grid.InBounds(originX, originY, w, h)) return false;
        grid.OverlappingItems(originX, originY, w, h, scratchOverlap);
        if (scratchOverlap.Count == 0) return true;
        if (scratchOverlap.Count == 1)
        {
            YardGridItem other = scratchOverlap[0];
            if (other.id == p.HeldId && p.Stacks(p.HeldId))
            {
                int maxStack = Mathf.Max(1, Tuning().stackLimit);
                if (other.count < maxStack) return true;
            }
            // Single-item swap is valid!
            return true;
        }
        return false;
    }

    void PaintHighlight(int originX, int originY, int w, int h, bool valid)
    {
        if (highlightCells == null) return;
        YardTuning.GridInventoryGroup g = Tuning();
        Color col = valid ? g.validHighlightColor : g.invalidHighlightColor;
        for (int r = 0; r < grid.Rows; r++)
        {
            for (int c = 0; c < grid.Cols; c++)
            {
                bool inside = c >= originX && c < originX + w && r >= originY && r < originY + h;
                Image img = highlightCells[c, r];
                if (img == null) continue;
                if (inside)
                {
                    string art = valid ? "grid/cell_valid" : "grid/cell_invalid";
                    if (!YardInventoryArt.Apply(img, art, false))
                        img.color = col;
                    img.gameObject.SetActive(true);
                }
                else if (img.gameObject.activeSelf)
                {
                    img.gameObject.SetActive(false);
                }
            }
        }
    }

    void PaintHover(int col, int row)
    {
        if (highlightCells == null || grid == null) return;
        if (col < 0 || row < 0 || col >= grid.Cols || row >= grid.Rows) return;
        Image img = highlightCells[col, row];
        if (img == null) return;
        if (!YardInventoryArt.Apply(img, "grid/cell_hover", false)) return;
        img.gameObject.SetActive(true);
    }

    public void ClearHighlights()
    {
        if (highlightCells == null || grid == null) return;
        for (int r = 0; r < grid.Rows; r++)
            for (int c = 0; c < grid.Cols; c++)
                if (highlightCells[c, r] != null && highlightCells[c, r].gameObject.activeSelf)
                    highlightCells[c, r].gameObject.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        hoverCol = -1;
        hoverRow = -1;
        ClearHighlights();
        YardPack p = pack != null ? pack : Object.FindObjectOfType<YardPack>();
        if (p != null) p.HideName();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        YardPack p = pack != null ? pack : Object.FindObjectOfType<YardPack>();
        if (p == null || grid == null || p.DropPickerOpen) return;
        int cx, cy;
        if (!ScreenToCell(Input.mousePosition, out cx, out cy)) return;

        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (p.DropGridRightClick(grid, chest, cx, cy)) return;
            if (chest == null && p.SalvageGridRightClick(grid, cx, cy)) return;
            if (chest != null) p.RightClickGrid(grid, chest, cx, cy);
            else p.RightClickGrid(grid, null, cx, cy);
            return;
        }
        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (shift && !p.Holding)
        {
            if (chest != null) p.ShiftClickGrid(grid, chest, cx, cy);
            else p.ShiftClickGrid(grid, null, cx, cy);
            return;
        }

        bool wasEmpty = !p.Holding;
        if (chest != null) p.LeftClickGrid(grid, chest, cx, cy);
        else p.LeftClickGrid(grid, null, cx, cy);
        p.BeginDropGesture(wasEmpty);
    }
}
