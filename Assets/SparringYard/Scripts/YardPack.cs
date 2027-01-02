using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class YardPack : MonoBehaviour
{
    const int HotCount = 6;

    class Def
    {
        public string name;
        public string kind;
        public int heal;
        public int drink;
        public int food;
        public Color color;
        public string mark;
        public Sprite sprite;
        public Sprite emptySprite;
        public bool stack;
        public bool usable;
        public string bookRecipe;
    }

    class Stack
    {
        string ownId;
        int ownCount;
        // Drinks left in this one water skin. -1 means "not set yet", which counts as full.
        int ownFill = -1;
        // Remaining hits of this individual tool. -1 means full.
        int ownDurability = -1;
        public YardGridItem gridItem;
        public YardPack gridOwner;
        public bool rotated;

        public string id
        {
            get { return gridItem != null ? gridItem.id : ownId; }
            set { if (gridItem != null) gridItem.id = value; else ownId = value; }
        }
        public int count
        {
            get { return gridItem != null ? gridItem.count : ownCount; }
            set { if (gridItem != null) gridItem.count = value; else ownCount = value; }
        }
        public int fill
        {
            get { return gridItem != null ? gridItem.fill : ownFill; }
            set { if (gridItem != null) gridItem.fill = value; else ownFill = value; }
        }
        public int durability
        {
            get { return gridItem != null ? gridItem.durability : ownDurability; }
            set { if (gridItem != null) gridItem.durability = value; else ownDurability = value; }
        }

        public void Detach()
        {
            if (gridItem == null) return;
            ownId = gridItem.id;
            ownCount = gridItem.count;
            ownFill = gridItem.fill;
            ownDurability = gridItem.durability;
            rotated = gridItem.rotated;
            gridItem = null;
            gridOwner = null;
        }
    }

    class SlotView
    {
        public Image frame;
        public Image icon;
        public Text mark;
        public Text count;
        public string area;
        public int index;
        public Image waterBack;
        public RectTransform waterFill;
        public string artSlot;
    }

    static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
    readonly Dictionary<YardEquipSlot, Stack> equip = new Dictionary<YardEquipSlot, Stack>();
    YardGrid packGrid;
    YardGridWidget packWidget;
    public string EquippedArmorId { get { Stack a = GetEquip(YardEquipSlot.Chest); return a != null && a.count > 0 ? a.id : null; } }

    Stack hand;
    bool handRotated;
    Text tip;

    readonly List<SlotView> views = new List<SlotView>();
    GameObject sheet;
    RectTransform handRt;
    Image handBg;
    Image handIcon;
    Text handMark;
    Text handName;
    Text handCount;
    Font font;
    bool open;
    bool dragging;

    // Origin tracking so canceling or closing returns the held item cleanly.
    enum HandOrigin { None, Grid, Hot, Equip, LegacyStore }
    HandOrigin originKind;
    YardGrid originGrid;
    IYardGridOwner originChest;
    int originX;
    int originY;
    bool originRotated;
    int originIndex;
    YardEquipSlot originEquip;
    IYardStore loot;
    int chestIndex;

    RectTransform panelRt;
    float builtWinH;
    public const float CraftAreaReserve = 184f;
    public const float TabBarHeight = 38f;

    int activeTab;
    GameObject inventoryPage;
    YardHealthPages healthPages;
    Text headerTitleText;
    readonly Image[] tabImages = new Image[3];
    readonly RectTransform[] tabRts = new RectTransform[3];
    readonly Text[] tabLabels = new Text[3];
    static readonly string[] TabNames = { "Inventory", "Health", "Stats" };
    public bool IsInventoryTab { get { return activeTab == 0; } }
    // The cozy frame and footer need more room below the crafting list.
    public const float CozyCraftBottomInset = 30f;

    // Compact spacing belongs only to the player's inventory; chest frames keep their own tuning.
    public static float PackContentInset(YardTuning.GridInventoryGroup g)
    {
        return Mathf.Min(g.windowBorder + g.contentInset, 24f);
    }

    public static float PackContentTop(YardTuning.GridInventoryGroup g)
    {
        return Mathf.Max(PackContentInset(g) + TabBarHeight, g.windowBorder + 44f);
    }

    public static float PackBottomInset(YardTuning.GridInventoryGroup g)
    {
        return YardCozyArt.UiEnabled ? Mathf.Max(24f, CozyCraftBottomInset) : Mathf.Max(24f, Mathf.Min(g.windowBorder, 30f));
    }

    public static float PackEquipGap(YardTuning.GridInventoryGroup g)
    {
        return Mathf.Min(g.equipGap, 6f);
    }

    public static float PackEquipSize(YardTuning.GridInventoryGroup g)
    {
        // Equipment scales with the smaller backpack; backpack cells keep their existing size.
        Vector2 grid = YardGridWidget.GridPixelSize(g.packCols, g.packRows);
        float available = grid.y - 2f * PackEquipGap(g) - 36f - g.weightBarHeight;
        float fitted = Mathf.Clamp(Mathf.Floor(available / 3f), 76f, 84f);
        return Mathf.Min(g.equipColumn, fitted);
    }

    public static float PackGridGap(YardTuning.GridInventoryGroup g)
    {
        return Mathf.Min(g.equipToPackGap, 12f);
    }

    public static float CraftTop(YardTuning.GridInventoryGroup g)
    {
        float ey = PackContentTop(g) + 22f;
        Vector2 gridPx = YardGridWidget.GridPixelSize(g.packCols, g.packRows);
        float weightY = ey + 2f * (PackEquipSize(g) + PackEquipGap(g)) + PackEquipSize(g) + 30f;
        float weightBottom = weightY + 6f + g.weightBarHeight;
        return Mathf.Max(ey + gridPx.y, weightBottom) + 12f;
    }
    int selectedHot;
    public int SelectedHotbarIndex { get { return selectedHot; } }
    int rotatedFrame = -1;
    readonly List<YardGridItem> scratchOverlap = new List<YardGridItem>();

    public bool IsOpen { get { return open; } }
    public RectTransform PanelRoot { get { return panelRt; } }
    public bool Holding { get { return hand != null && hand.count > 0 && !string.IsNullOrEmpty(hand.id); } }
    public string HeldId { get { return hand == null ? null : hand.id; } }
    public int HeldCount { get { return hand == null ? 0 : hand.count; } }
    public bool HeldRotated { get { return handRotated; } }
    public IYardStore HeldFrom { get { return hand == null ? null : (originKind == HandOrigin.LegacyStore ? loot : (originKind == HandOrigin.Grid ? originChest as IYardStore : null)); } }
    public YardGrid Grid { get { return packGrid; } }

    public string MainHandId
    {
        get
        {
            Stack s = GetEquip(YardEquipSlot.MainHand);
            return s != null && s.count > 0 ? s.id : null;
        }
    }

    public string OffHandId
    {
        get
        {
            Stack s = GetEquip(YardEquipSlot.OffHand);
            return s != null && s.count > 0 ? s.id : null;
        }
    }

    static YardTuning.GridInventoryGroup GridTuning
    {
        get
        {
            YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
            return g != null ? g : new YardTuning.GridInventoryGroup();
        }
    }

    public static int StackLimit
    {
        get { return Mathf.Max(1, GridTuning.stackLimit); }
    }

    // Item id worn in an equipment slot, or null. Used by armor (card/armor).
    public string EquippedId(YardEquipSlot slot)
    {
        Stack s = GetEquip(slot);
        return s == null || s.count <= 0 ? null : s.id;
    }

    Stack GetEquip(YardEquipSlot slot)
    {
        Stack s;
        return equip.TryGetValue(slot, out s) ? s : null;
    }

    void SetEquip(YardEquipSlot slot, Stack stack)
    {
        if (slot == YardEquipSlot.None) return;
        equip[slot] = stack;
    }

    void EnsureGrid()
    {
        if (packGrid != null) return;
        YardTuning.GridInventoryGroup g = GridTuning;
        // The player's backpack is always 6x6; row 0 is the hotbar.
        packGrid = new YardGrid(6, 6);
    }

    public void CapturePack(YardSave.Slot slot)
    {
        EnsureGrid();
        slot.bag.Clear();
        slot.hot.Clear();
        slot.gridBag.Clear();
        slot.equip.Clear();
        slot.hasGridPack = true;
        slot.unifiedHotbar = true;

        // Snapshot grid, hotbar, and equipment without mutating live state.
        var gridCopy = new YardGrid(packGrid.Cols, packGrid.Rows);
        for (int i = 0; i < packGrid.Items.Count; i++)
        {
            YardGridItem it = packGrid.Items[i];
            if (it != null && it.count > 0 && !string.IsNullOrEmpty(it.id))
                gridCopy.Items.Add(it.Clone());
        }
        var equipCopy = new Dictionary<YardEquipSlot, Stack>();
        foreach (var kv in equip)
            if (kv.Value != null && kv.Value.count > 0 && !string.IsNullOrEmpty(kv.Value.id))
                equipCopy[kv.Key] = CloneStack(kv.Value);

        slot.heldId = "";
        slot.heldCount = 0;
        slot.heldRotated = false;
        slot.hasHeldFill = false;
        slot.heldFill = -1;
        slot.hasHeldDurability = false;
        slot.heldDurability = -1;

        if (hand != null && hand.count > 0 && !string.IsNullOrEmpty(hand.id))
        {
            bool placed = false;
            if (originKind == HandOrigin.Grid && originGrid == packGrid)
            {
                int w, h;
                YardItemShapes.Size(hand.id, originRotated, out w, out h);
                if (gridCopy.CanPlace(originX, originY, w, h))
                {
                    gridCopy.Items.Add(new YardGridItem
                    {
                        id = hand.id,
                        count = hand.count,
                        x = originX,
                        y = originY,
                        rotated = originRotated,
                        fill = hand.fill,
                        durability = hand.durability
                    });
                    placed = true;
                }
            }
            else if (originKind == HandOrigin.Hot && originIndex >= 0 && originIndex < HotCount)
            {
                bool rotated = hand.rotated;
                int w, h;
                YardItemShapes.Size(hand.id, rotated, out w, out h);
                if (gridCopy.CanPlace(originIndex, 0, w, h))
                {
                    gridCopy.Items.Add(new YardGridItem
                    {
                        id = hand.id, count = hand.count, x = originIndex, y = 0, rotated = rotated,
                        fill = hand.fill, durability = hand.durability
                    });
                    placed = true;
                }
            }
            else if (originKind == HandOrigin.Equip && originEquip != YardEquipSlot.None && !equipCopy.ContainsKey(originEquip))
            {
                equipCopy[originEquip] = CloneStack(hand);
                placed = true;
            }

            if (!placed)
                placed = gridCopy.TryAutoPlace(hand.id, hand.count, hand.fill, hand.durability, Stacks(hand.id), StackLimit);

            if (!placed)
            {
                slot.heldId = hand.id;
                slot.heldCount = hand.count;
                slot.heldRotated = handRotated;
                slot.hasHeldFill = true;
                slot.heldFill = hand.fill;
                slot.hasHeldDurability = true;
                slot.heldDurability = hand.durability;
            }
        }

        for (int i = 0; i < gridCopy.Items.Count; i++)
        {
            YardGridItem it = gridCopy.Items[i];
            slot.gridBag.Add(new YardSave.GridItemData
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

        foreach (var kv in equipCopy)
        {
            slot.equip.Add(new YardSave.EquipSlotData
            {
                slot = YardItemShapes.SlotKey(kv.Key),
                id = kv.Value.id,
                count = kv.Value.count,
                hasFill = true,
                fill = kv.Value.fill,
                hasDurability = true,
                durability = kv.Value.durability
            });
        }

        // Also mirror mainHand/chest into legacy fields for readability.
        Stack mh = equipCopy.ContainsKey(YardEquipSlot.MainHand) ? equipCopy[YardEquipSlot.MainHand] : null;
        Stack ch = equipCopy.ContainsKey(YardEquipSlot.Chest) ? equipCopy[YardEquipSlot.Chest] : null;
        slot.weaponId = mh != null ? mh.id : "";
        slot.weaponCount = mh != null ? mh.count : 0;
        slot.hasWeaponDurability = mh != null;
        slot.weaponDurability = mh != null ? mh.durability : -1;
        slot.armorId = ch != null ? ch.id : "";
        slot.armorCount = ch != null ? ch.count : 0;
        slot.selectedHot = selectedHot;
    }

    public void RestorePack(YardSave.Slot slot)
    {
        ResetDropPicker();
        EnsureGrid();
        if (hand != null) ClearHand();
        DetachHotViews();
        packGrid.Clear();
        equip.Clear();
        pendingOverflow.Clear();
        RestoreGridItems(slot);

        if (slot.version >= 4 && slot.hasGridPack)
        {
            if (slot.equip != null)
            {
                for (int i = 0; i < slot.equip.Count; i++)
                {
                    YardSave.EquipSlotData eq = slot.equip[i];
                    if (eq == null || string.IsNullOrEmpty(eq.id) || eq.count <= 0 || !defs.ContainsKey(eq.id)) continue;
                    YardEquipSlot es = YardItemShapes.ParseSlot(eq.slot);
                    if (es == YardEquipSlot.None || !YardItemShapes.Accepts(es, eq.id) || GetEquip(es) != null)
                    {
                        RestoreOrOverflow(eq.id, eq.count, eq.hasFill ? eq.fill : -1, eq.hasDurability ? eq.durability : -1, Stacks(eq.id), StackLimit);
                        continue;
                    }
                    SetEquip(es, new Stack
                    {
                        id = eq.id,
                        count = eq.count,
                        fill = eq.hasFill ? eq.fill : -1,
                        durability = eq.hasDurability ? eq.durability : -1
                    });
                }
            }
        }
        else
        {
            // Older saves keep legacy equipped weapon and armor fields.
            if (!string.IsNullOrEmpty(slot.weaponId) && slot.weaponCount > 0 && defs.ContainsKey(slot.weaponId))
            {
                int dur = slot.hasWeaponDurability ? slot.weaponDurability : -1;
                if (YardItemShapes.Accepts(YardEquipSlot.MainHand, slot.weaponId))
                    SetEquip(YardEquipSlot.MainHand, new Stack { id = slot.weaponId, count = slot.weaponCount, durability = dur });
                else
                    RestoreOrOverflow(slot.weaponId, slot.weaponCount, -1, dur, Stacks(slot.weaponId), StackLimit);
            }
            if (!string.IsNullOrEmpty(slot.armorId) && slot.armorCount > 0 && defs.ContainsKey(slot.armorId))
            {
                if (YardItemShapes.Accepts(YardEquipSlot.Chest, slot.armorId))
                    SetEquip(YardEquipSlot.Chest, new Stack { id = slot.armorId, count = slot.armorCount });
                else
                    RestoreOrOverflow(slot.armorId, slot.armorCount, -1, -1, Stacks(slot.armorId), StackLimit);
            }
        }

        if (!string.IsNullOrEmpty(slot.heldId) && slot.heldCount > 0 && defs.ContainsKey(slot.heldId))
        {
            hand = new Stack
            {
                id = slot.heldId,
                count = slot.heldCount,
                fill = slot.hasHeldFill ? slot.heldFill : -1,
                durability = slot.hasHeldDurability ? slot.heldDurability : -1
            };
            handRotated = slot.heldRotated;
            originKind = HandOrigin.Grid;
            originGrid = packGrid;
            originChest = null;
            originX = -1;
            originY = -1;
            originRotated = handRotated;
            dragging = true;
        }
        selectedHot = Mathf.Clamp(slot.selectedHot, 0, HotCount - 1);
        Refresh();
    }

    static Stack CloneStack(Stack s)
    {
        return s == null ? null : new Stack { id = s.id, count = s.count, fill = s.fill, durability = s.durability, rotated = s.gridItem != null ? s.gridItem.rotated : s.rotated };
    }

    public void ApplyDefaultStartingItems()
    {
        EnsureGrid();
        SetEquip(YardEquipSlot.Chest, new Stack { id = "mail", count = 1 });
        hot[0] = new Stack { id = "tonic", count = 3 };
        packGrid.TryAutoPlace("tonic", 1, -1, -1, true, StackLimit);
    }

    // Called from Start or when continuing a save made before the first game save.
    public void ApplyStartingCharacter()
    {
        YardCharacterData.MarkPackApplied();
        if (YardCharacterData.Active == null) return;
        EnsureGrid();
        hand = null;
        dragging = false;
        equip.Clear();
        selectedHot = 0;
        for (int i = 0; i < HotCount; i++) hot[i] = null;
        for (int i = packGrid.Items.Count - 1; i >= 0; i--) packGrid.Remove(packGrid.Items[i]);
        if (!YardCharacterData.Active.isWilderness)
        {
            YardCharacterData.PresetDef preset = YardCharacterData.FindPreset(YardCharacterData.Active.presetId);
            if (preset != null && preset.gear != null)
                for (int i = 0; i < preset.gear.Length; i++)
                    Give(preset.gear[i].id, preset.gear[i].count);
        }
        YardTuning.QaFixesGroup q = YardTuning.Current.qaFixes;
        MoveStartingItemToHotbar("sword", q.startingSwordHotbarSlot);
        MoveStartingItemToHotbar("skin", q.startingWaterHotbarSlot);
    }

    void MoveStartingItemToHotbar(string id, int slot)
    {
        if (slot < 0 || slot >= HotCount || hot[slot] != null) return;
        for (int i = 0; i < packGrid.Items.Count; i++)
        {
            YardGridItem item = packGrid.Items[i];
            if (item == null || item.id != id || item.count <= 0) continue;
            bool rotated;
            if (HotPlacement(slot, item.id, item.rotated, item, out rotated))
            {
                item.x = slot;
                item.y = 0;
                item.rotated = rotated;
            }
            else
            {
                var copy = item.Clone();
                packGrid.Remove(item);
                if (!PlaceInTopRow(copy, slot)) packGrid.Items.Add(item);
            }
            Refresh();
            return;
        }
    }

    public void SetOpen(bool value)
    {
        if (dropPending) CancelDropPicker();
        dropDragItem = null;
        if (hand != null) ReturnHeld();
        open = value;
        if (sheet != null) sheet.SetActive(open);
        HideName();
        Refresh();
    }

    // ---- Grid interactions (called by YardGridWidget for both Pack and Chest grids) ----

    public void LeftClickGrid(YardGrid grid, IYardGridOwner chest, int cx, int cy)
    {
        if (grid == null) return;
        if (hand == null)
        {
            YardGridItem item = grid.ItemAt(cx, cy);
            if (item == null) return;
            grid.Remove(item);
            hand = new Stack { id = item.id, count = item.count, fill = item.fill, durability = item.durability };
            handRotated = item.rotated;
            originKind = HandOrigin.Grid;
            originGrid = grid;
            originChest = chest;
            originX = item.x;
            originY = item.y;
            originRotated = item.rotated;
            dragging = true;
            RefreshAll(chest);
            return;
        }

        // Try placing held item at (cx, cy) centered around cursor.
        int w, h;
        YardItemShapes.Size(hand.id, handRotated, out w, out h);
        int ox = cx - (w - 1) / 2;
        int oy = cy - (h - 1) / 2;
        if (!grid.InBounds(ox, oy, w, h)) return;

        grid.OverlappingItems(ox, oy, w, h, scratchOverlap);
        if (scratchOverlap.Count == 0)
        {
            grid.Items.Add(new YardGridItem
            {
                id = hand.id,
                count = hand.count,
                x = ox,
                y = oy,
                rotated = handRotated,
                fill = hand.fill,
                durability = hand.durability
            });
            ClearHand();
            RefreshAll(chest);
            return;
        }

        if (scratchOverlap.Count == 1)
        {
            YardGridItem other = scratchOverlap[0];
            if (other.id == hand.id && Stacks(hand.id))
            {
                int space = StackLimit - other.count;
                if (space > 0)
                {
                    int add = Mathf.Min(space, hand.count);
                    other.count += add;
                    hand.count -= add;
                    if (hand.count <= 0) ClearHand();
                    RefreshAll(chest);
                    return;
                }
            }

            // Swap: remove the single overlapping item, place held item, pick up displaced item into hand.
            grid.Remove(other);
            grid.Items.Add(new YardGridItem
            {
                id = hand.id,
                count = hand.count,
                x = ox,
                y = oy,
                rotated = handRotated,
                fill = hand.fill,
                durability = hand.durability
            });
            hand = new Stack { id = other.id, count = other.count, fill = other.fill, durability = other.durability };
            handRotated = other.rotated;
            originKind = HandOrigin.Grid;
            originGrid = grid;
            originChest = chest;
            originX = other.x;
            originY = other.y;
            originRotated = other.rotated;
            dragging = true;
            RefreshAll(chest);
        }
    }

    public void RightClickGrid(YardGrid grid, IYardGridOwner chest, int cx, int cy)
    {
        if (grid == null) return;
        if (hand != null)
        {
            // Right-click while dragging rotates non-square items; for 1x1 stacks, places one.
            if (YardItemShapes.CanRotate(hand.id))
            {
                RotateHeld();
                return;
            }
            TryPlaceOneOnGrid(grid, chest, cx, cy);
            return;
        }

        YardGridItem item = grid.ItemAt(cx, cy);
        if (item == null || !defs.ContainsKey(item.id)) return;
        Def def = defs[item.id];

        // In the player's pack, right-click uses consumables/books or equips gear.
        if (chest == null)
        {
            if (def.kind == "book")
            {
                HideName();
                if (item.count > 0 && YardSkillBooks.Read(item.id, ItemName(def.bookRecipe)))
                {
                    item.count--;
                    if (item.count <= 0) grid.Remove(item);
                    Refresh();
                }
                return;
            }
            if (def.kind == "potion")
            {
                TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
                if (player != null && player.Heal(def.heal))
                {
                    item.count--;
                    if (item.count <= 0) grid.Remove(item);
                    Refresh();
                }
                return;
            }
            if (def.kind == "food")
            {
                TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
                if (player != null && player.Eat(def.food))
                {
                    YardSpoilage.OnEat(item.id, item.durability);
                    item.count--;
                    if (item.count <= 0) grid.Remove(item);
                    Refresh();
                }
                return;
            }
            if (def.kind == "water")
            {
                int drinks = item.fill < 0 ? SkinCapacity : Mathf.Min(item.fill, SkinCapacity);
                if (drinks > 0)
                {
                    TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
                    if (player != null && player.Drink(def.drink))
                    {
                        item.fill = drinks - 1;
                        Refresh();
                    }
                }
                return;
            }
            YardEquipSlot targetSlot = YardItemShapes.Get(item.id).equipSlot;
            if (targetSlot != YardEquipSlot.None && item.count == 1)
            {
                Stack worn = GetEquip(targetSlot);
                grid.Remove(item);
                SetEquip(targetSlot, new Stack { id = item.id, count = 1, fill = item.fill, durability = item.durability });
                if (worn != null)
                {
                    if (!grid.TryAutoPlace(worn.id, worn.count, worn.fill, worn.durability, Stacks(worn.id), StackLimit))
                    {
                        // Revert if displaced item cannot fit back in pack.
                        SetEquip(targetSlot, worn);
                        grid.Place(item);
                    }
                }
                Refresh();
                return;
            }
        }

        // Right-click on a stackable item picks up 1 from the stack.
        if (item.count > 1 && Stacks(item.id))
        {
            item.count--;
            hand = new Stack { id = item.id, count = 1, fill = item.fill, durability = item.durability };
            handRotated = item.rotated;
            originKind = HandOrigin.Grid;
            originGrid = grid;
            originChest = chest;
            originX = item.x;
            originY = item.y;
            originRotated = item.rotated;
            dragging = true;
            RefreshAll(chest);
        }
    }

    void TryPlaceOneOnGrid(YardGrid grid, IYardGridOwner chest, int cx, int cy)
    {
        if (hand == null || hand.count <= 0) return;
        int w, h;
        YardItemShapes.Size(hand.id, handRotated, out w, out h);
        int ox = cx - (w - 1) / 2;
        int oy = cy - (h - 1) / 2;
        if (!grid.InBounds(ox, oy, w, h)) return;

        grid.OverlappingItems(ox, oy, w, h, scratchOverlap);
        if (scratchOverlap.Count == 0)
        {
            grid.Items.Add(new YardGridItem
            {
                id = hand.id,
                count = 1,
                x = ox,
                y = oy,
                rotated = handRotated,
                fill = hand.fill,
                durability = hand.durability
            });
            hand.count--;
            if (hand.count <= 0) ClearHand();
            RefreshAll(chest);
        }
        else if (scratchOverlap.Count == 1)
        {
            YardGridItem other = scratchOverlap[0];
            if (other.id == hand.id && Stacks(hand.id) && other.count < StackLimit)
            {
                other.count++;
                hand.count--;
                if (hand.count <= 0) ClearHand();
                RefreshAll(chest);
            }
        }
    }

    public void ShiftClickGrid(YardGrid grid, IYardGridOwner chest, int cx, int cy)
    {
        if (hand != null || grid == null) return;
        YardGridItem item = grid.ItemAt(cx, cy);
        if (item == null) return;

        if (chest != null)
        {
            // Transfer from Chest -> Pack grid.
            if (packGrid.TryAutoPlace(item.id, item.count, item.fill, item.durability, Stacks(item.id), StackLimit))
            {
                grid.Remove(item);
                RefreshAll(chest);
            }
            return;
        }

        // From Pack -> open Campfire first, then open Chest.
        YardCamp camp = YardCamp.Opened();
        if (camp != null && camp.AcceptShift(item.id, item.count))
        {
            grid.Remove(item);
            Refresh();
            return;
        }

        // An open enemy body takes shift-clicked pack items, like an open chest (card/loot-bodies).
        YardLootBody openBody = YardLootBody.Opened();
        if (openBody != null && openBody.Grid != null)
        {
            if (openBody.Grid.TryAutoPlace(item.id, item.count, item.fill, item.durability, Stacks(item.id), StackLimit))
            {
                grid.Remove(item);
                RefreshAll(openBody);
            }
            return;
        }

        YardChest openChest = OpenChest();
        if (openChest != null && openChest.Grid != null)
        {
            if (openChest.Grid.TryAutoPlace(item.id, item.count, item.fill, item.durability, Stacks(item.id), StackLimit))
            {
                grid.Remove(item);
                RefreshAll(openChest);
            }
            return;
        }

        // Otherwise move between the hotbar row and the rest of the backpack.
        ShiftWithinPack(item);
    }

    YardChest OpenChest()
    {
        YardChest[] chests = Object.FindObjectsOfType<YardChest>();
        for (int i = 0; i < chests.Length; i++)
            if (chests[i] != null && chests[i].IsOpen) return chests[i];
        return null;
    }

    void ShiftWithinPack(YardGridItem item)
    {
        if (item == null) return;
        int x, y;
        bool rotated;
        if (item.y != 0)
        {
            // Merge into matching hotbar stacks only when the entire stack fits.
            if (Stacks(item.id))
            {
                int room = 0;
                for (int i = 0; i < HotCount; i++)
                {
                    YardGridItem h = HotItem(i);
                    if (h != null && h.id == item.id) room += Mathf.Max(0, StackLimit - h.count);
                }
                if (room >= item.count)
                {
                    int left = item.count;
                    for (int i = 0; i < HotCount && left > 0; i++)
                    {
                        YardGridItem h = HotItem(i);
                        if (h == null || h.id != item.id) continue;
                        int add = Mathf.Min(left, Mathf.Max(0, StackLimit - h.count));
                        if (add <= 0) continue;
                        if (YardSpoilage.Perishable(item.id)) h.durability = Mathf.Max(h.durability, item.durability);
                        h.count += add;
                        left -= add;
                    }
                    packGrid.Remove(item);
                    Refresh();
                    return;
                }
            }
            packGrid.Remove(item);
            if (!PlaceInTopRow(item, -1))
            {
                packGrid.Items.Add(item);
                return;
            }
            Refresh();
            return;
        }

        packGrid.Remove(item);
        if (FindLowerOrTop(item.id, true, out x, out y, out rotated))
        {
            item.x = x;
            item.y = y;
            item.rotated = rotated;
        }
        packGrid.Items.Add(item);
        Refresh();
    }

    public void RotateHeld()
    {
        if (hand == null || !YardItemShapes.CanRotate(hand.id)) return;
        if (rotatedFrame == Time.frameCount) return;
        rotatedFrame = Time.frameCount;
        handRotated = !handRotated;
        RefreshHandVisual();
    }

    void RefreshAll(IYardGridOwner chest)
    {
        Refresh();
        if (chest != null) chest.RefreshGridUi();
        if (originChest != null && originChest != chest) originChest.RefreshGridUi();
    }

    // ---- Hotbar & Equipment slot interactions ----

    public void ShiftClick(string area, int index)
    {
        if (hand != null) return;
        Stack slot = GetSlot(area, index);
        if (slot == null) return;

        if (area == "hot")
        {
            YardCamp camp = YardCamp.Opened();
            if (camp != null && camp.AcceptShift(slot.id, slot.count))
            {
                SetSlot(area, index, null);
                Refresh();
                return;
            }
            YardChest openChest = OpenChest();
            YardLootBody openBody = YardLootBody.Opened();
            if (openBody != null && openBody.Grid != null && openBody.Grid.TryAutoPlace(slot.id, slot.count, slot.fill, slot.durability, Stacks(slot.id), StackLimit))
            {
                SetSlot(area, index, null);
                RefreshAll(openBody);
                return;
            }
            if (openChest != null && openChest.Grid != null && openChest.Grid.TryAutoPlace(slot.id, slot.count, slot.fill, slot.durability, Stacks(slot.id), StackLimit))
            {
                SetSlot(area, index, null);
                RefreshAll(openChest);
                return;
            }
            ShiftWithinPack(HotItem(index));
            return;
        }

        // Shift-click equipment -> unequip into pack grid.
        YardEquipSlot es = YardItemShapes.ParseSlot(area);
        if (es != YardEquipSlot.None)
        {
            if (packGrid.TryAutoPlace(slot.id, slot.count, slot.fill, slot.durability, Stacks(slot.id), StackLimit))
            {
                SetEquip(es, null);
                Refresh();
            }
        }
    }

    public void Click(string area, int index)
    {
        if (hand == null) TakeAllSlot(area, index);
        else DropOnSlot(area, index);
        Refresh();
    }

    public void AltClick(string area, int index)
    {
        if (hand != null)
        {
            if (YardItemShapes.CanRotate(hand.id))
            {
                RotateHeld();
                return;
            }
            if (TryPlaceOneSlot(area, index))
            {
                hand.count--;
                if (hand.count <= 0) ClearHand();
                Refresh();
            }
            return;
        }

        if (area == "hot")
        {
            Stack slot = GetSlot(area, index);
            Def def;
            if (slot != null && defs.TryGetValue(slot.id, out def) && def.kind == "book")
            {
                HideName();
                if (slot.count > 0 && YardSkillBooks.Read(slot.id, ItemName(def.bookRecipe)))
                {
                    slot.count--;
                    if (slot.count <= 0) SetSlot(area, index, null);
                    Refresh();
                }
                return;
            }
            if (slot != null && slot.count > 1 && Stacks(slot.id))
            {
                slot.count--;
                bool splitRotated = slot.gridItem != null ? slot.gridItem.rotated : slot.rotated;
                hand = new Stack { id = slot.id, count = 1, fill = slot.fill, durability = slot.durability, rotated = splitRotated };
                handRotated = splitRotated;
                originKind = HandOrigin.Hot;
                originIndex = index;
                dragging = true;
                Refresh();
            }
        }
    }

    void TakeAllSlot(string area, int index)
    {
        Stack slot = GetSlot(area, index);
        if (slot == null) return;
        hand = slot;
        handRotated = false;
        if (area == "hot")
        {
            YardGridItem item = HotItem(index);
            handRotated = item != null && item.rotated;
            SetGridOrigin(index, 0, handRotated);
            SetSlot(area, index, null);
            dragging = true;
            return;
        }
        else
        {
            originKind = HandOrigin.Equip;
            originEquip = YardItemShapes.ParseSlot(area);
        }
        originGrid = null;
        originChest = null;
        loot = null;
        dragging = true;
        SetSlot(area, index, null);
    }

    void DropOnSlot(string area, int index)
    {
        if (!AcceptsSlot(area, hand)) return;
        if (area == "hot")
        {
            DropHandOnHotbar(index);
            return;
        }
        Stack existing = GetSlot(area, index);
        if (existing == null)
        {
            SetSlot(area, index, hand);
            ClearHand();
            return;
        }
        if (area == "hot" && existing.id == hand.id && Stacks(hand.id))
        {
            int space = StackLimit - existing.count;
            if (space > 0)
            {
                int add = Mathf.Min(space, hand.count);
                existing.count += add;
                hand.count -= add;
                if (hand.count <= 0) ClearHand();
                return;
            }
        }
        // Swap: put held item into slot, pick up displaced item into hand.
        SetSlot(area, index, hand);
        hand = existing;
        handRotated = false;
        if (area == "hot")
        {
            originKind = HandOrigin.Hot;
            originIndex = index;
        }
        else
        {
            originKind = HandOrigin.Equip;
            originEquip = YardItemShapes.ParseSlot(area);
        }
        originGrid = null;
        originChest = null;
        dragging = true;
    }

    bool TryPlaceOneSlot(string area, int index)
    {
        if (hand == null || !AcceptsSlot(area, hand)) return false;
        Stack existing = GetSlot(area, index);
        if (existing == null)
        {
            if (area == "hot")
                return PutHotStack(index, new Stack { id = hand.id, count = 1, fill = hand.fill, durability = hand.durability, rotated = handRotated });
            SetSlot(area, index, new Stack { id = hand.id, count = 1, fill = hand.fill, durability = hand.durability });
            return true;
        }
        if (area == "hot" && existing.id == hand.id && Stacks(hand.id) && existing.count < StackLimit)
        {
            existing.count++;
            return true;
        }
        return false;
    }

    bool AcceptsSlot(string area, Stack stack)
    {
        if (stack == null || !defs.ContainsKey(stack.id)) return false;
        if (area == "hot") return true;
        YardEquipSlot es = YardItemShapes.ParseSlot(area);
        if (es == YardEquipSlot.None) return false;
        return stack.count == 1 && YardItemShapes.Accepts(es, stack.id);
    }

    Stack GetSlot(string area, int index)
    {
        if (area == "hot") return index >= 0 && index < HotCount ? hot[index] : null;
        return GetEquip(YardItemShapes.ParseSlot(area));
    }

    void SetSlot(string area, int index, Stack stack)
    {
        if (area == "hot")
        {
            if (index >= 0 && index < HotCount) hot[index] = stack;
            return;
        }
        SetEquip(YardItemShapes.ParseSlot(area), stack);
    }

    // ---- Legacy IYardStore support (for YardDeathBag) ----

    public void ShiftFromChest(int index)
    {
        ShiftFromStore(YardChest.Relevant(), index);
    }

    public void ShiftFromStore(IYardStore store, int index)
    {
        if (hand != null || store == null) return;
        string id;
        int count;
        int fill;
        if (!store.Peek(index, out id, out count)) return;
        if (!packGrid.CanAutoPlace(id, count, Stacks(id), StackLimit)) return;
        if (!store.Lift(index, out id, out count, out fill)) return;
        if (!packGrid.TryAutoPlace(id, count, fill, -1, Stacks(id), StackLimit))
            store.Restore(index, id, count, fill);
        Refresh();
    }

    public void ClickChest(int index)
    {
        ClickStore(YardChest.Relevant(), index);
    }

    public void ClickStore(IYardStore store, int index)
    {
        if (store == null) return;
        if (hand == null)
        {
            string id;
            int count;
            int fill;
            if (!store.Lift(index, out id, out count, out fill)) return;
            hand = new Stack { id = id, count = count, fill = fill, durability = -1 };
            handRotated = false;
            originKind = HandOrigin.LegacyStore;
            loot = store;
            chestIndex = index;
            dragging = true;
        }
        else
        {
            string displacedId;
            int displacedCount;
            int displacedFill;
            if (store.Place(index, hand.id, hand.count, hand.fill, out displacedId, out displacedCount, out displacedFill))
            {
                if (!string.IsNullOrEmpty(displacedId) && displacedCount > 0)
                {
                    hand = new Stack { id = displacedId, count = displacedCount, fill = displacedFill, durability = -1 };
                    handRotated = false;
                    originKind = HandOrigin.LegacyStore;
                    loot = store;
                    chestIndex = index;
                }
                else ClearHand();
            }
        }
        Refresh();
    }

    public void AltClickChest(int index)
    {
        AltClickStore(YardChest.Relevant(), index);
    }

    public void AltClickStore(IYardStore store, int index)
    {
        if (store == null) return;
        if (hand != null)
        {
            if (store.PlaceOne(index, hand.id, hand.fill))
            {
                hand.count--;
                if (hand.count <= 0) ClearHand();
            }
        }
        else
        {
            string id;
            int fill;
            if (store.LiftOne(index, out id, out fill))
            {
                hand = new Stack { id = id, count = 1, fill = fill, durability = -1 };
                handRotated = false;
                originKind = HandOrigin.LegacyStore;
                loot = store;
                chestIndex = index;
                dragging = true;
            }
        }
        Refresh();
    }

    // ---- Selected item / weapon / hotbar / consumables ----

    public string SelectedItemId()
    {
        if (selectedHot >= 0 && selectedHot < hot.Length && hot[selectedHot] != null)
            return hot[selectedHot].id;
        return MainHandId;
    }

    // Active weapon/tool for combat, chopping, mining and blocking: hotbar weapon if selected, else Main Hand.
    public string ActiveWeaponId()
    {
        if (selectedHot >= 0 && selectedHot < hot.Length && hot[selectedHot] != null)
        {
            string hid = hot[selectedHot].id;
            if (Kind(hid) == "weapon" || hid == "shield") return hid;
        }
        string mh = MainHandId;
        if (!string.IsNullOrEmpty(mh)) return mh;
        return SelectedItemId();
    }

    public bool HasEquippedShield()
    {
        if (OffHandId == "shield") return true;
        if (SelectedItemId() == "shield") return true;
        return Count("shield") > 0;
    }

    public bool UseSelected()
    {
        if (hand != null) return false;
        Stack slot = selectedHot >= 0 && selectedHot < hot.Length ? hot[selectedHot] : null;
        if (slot != null && defs.ContainsKey(slot.id))
        {
            Def def = defs[slot.id];
            if (slot.id == "hoe")
            {
                TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
                YardFarmPlot.TryTill(p);
                return false;
            }
            if (def.kind == "seed")
            {
                TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
                if (YardFarmPlot.TryPlant(p, slot.id))
                {
                    slot.count--;
                    if (slot.count <= 0) hot[selectedHot] = null;
                    Refresh();
                }
                return false;
            }
            if (def.kind == "water" && YardFarmPlot.UnderCursor() != null)
            {
                TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
                YardFarmPlot.TryWaterWithSkin(p, this);
                return false;
            }
            if (def.kind == "book" || def.kind == "treatment")
            {
                // Reading a book or using a bandage/splint never swings.
                ConsumeSelected();
                return false;
            }
            if (def.usable) return !ConsumeSelected();
            return def.kind == "weapon";
        }
        // Empty hotbar slot: swing with Main Hand weapon (or punch if Main Hand is empty).
        return true;
    }

    bool ConsumeSelected()
    {
        if (hand != null) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || !defs.ContainsKey(slot.id)) return false;
        Def def = defs[slot.id];
        if (!def.usable) return false;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (def.kind == "potion")
        {
            if (player == null || !player.Heal(def.heal)) return false;
        }
        else if (def.kind == "water")
        {
            if (SkinDrinks(slot) <= 0) return false;
            if (player == null || !player.Drink(def.drink)) return false;
            slot.fill = SkinDrinks(slot) - 1;
            Refresh();
            return true;
        }
        else if (def.kind == "food")
        {
            if (player == null || !player.Eat(def.food)) return false;
            YardSpoilage.OnEat(slot.id, slot.durability);
            if (slot.id == "rawmeat") YardClean.OnEatRawMeat();
            if (slot.id == "cookedmeat" || slot.id == "driedberries" || slot.id == "heartyMeal")
                YardMind.OnEatCookedFood();
        }
        else if (def.kind == "book")
        {
            if (slot.count <= 0 || !YardSkillBooks.Read(slot.id, ItemName(def.bookRecipe))) return false;
        }
        else if (def.kind == "treatment")
        {
            // Only consumed when it treats a matching wound.
            if (player == null || !player.Alive || YardWounds.Current == null || !YardWounds.Current.TryTreat(slot.id)) return false;
        }
        else return false;
        slot.count--;
        if (slot.count <= 0) hot[selectedHot] = null;
        Refresh();
        return true;
    }

    public bool Stacks(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) && def.stack;
    }

    static readonly Color SlotColor = new Color(0.20f, 0.21f, 0.18f, 1f);
    static readonly Color SlotHover = new Color(0.30f, 0.32f, 0.28f, 1f);
    static readonly Color SlotSelected = new Color(0.46f, 0.40f, 0.18f, 1f);
    static readonly Color Ink = new Color(0.96f, 0.94f, 0.88f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardPack>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardPack");
        go.AddComponent<YardPack>();
    }

    void Awake()
    {
        defs["tonic"] = new Def { name = "Health potion", kind = "potion", heal = YardTuning.Current.consumables.potionHealth, color = new Color(0.80f, 0.16f, 0.13f), mark = "T", stack = true, usable = true };
        defs["sword"] = new Def { name = "Sword", kind = "weapon", color = new Color(0.78f, 0.80f, 0.84f), mark = "S" };
        defs["mail"] = new Def { name = "Mail", kind = "armor", color = new Color(0.42f, 0.55f, 0.64f), mark = "M" };
        defs["stone"] = new Def { name = "Stone", kind = "material", color = new Color(0.60f, 0.62f, 0.64f), mark = "o", stack = true };
        defs["axe"] = new Def { name = "Axe", kind = "weapon", color = new Color(0.55f, 0.56f, 0.58f), mark = "A" };
        defs["pick"] = new Def { name = "Pickaxe", kind = "weapon", color = new Color(0.62f, 0.64f, 0.68f), mark = "P" };
        defs["crudeAxe"] = new Def { name = "Crude axe", kind = "weapon", color = new Color(0.55f, 0.45f, 0.30f), mark = "A" };
        defs["crudePick"] = new Def { name = "Crude pickaxe", kind = "weapon", color = new Color(0.55f, 0.45f, 0.30f), mark = "P" };
        defs["stick"] = new Def { name = "Stick", kind = "material", color = new Color(0.62f, 0.46f, 0.26f), mark = "/", stack = true };
        defs["skin"] = new Def { name = "Water skin", kind = "water", drink = YardTuning.Current.consumables.waterSkinThirst, color = new Color(0.23f, 0.48f, 0.72f), mark = "W", stack = false, usable = true };
        defs["dagger"] = new Def { name = "Dagger", kind = "weapon", color = new Color(0.70f, 0.72f, 0.76f), mark = "D" };
        defs["mace"] = new Def { name = "Mace", kind = "weapon", color = new Color(0.50f, 0.50f, 0.54f), mark = "m" };
        defs["spear"] = new Def { name = "Spear", kind = "weapon", color = new Color(0.60f, 0.45f, 0.25f), mark = "/" };
        defs["bread"] = new Def { name = "Bread", kind = "food", food = YardTuning.Current.consumables.breadHunger, color = new Color(0.72f, 0.48f, 0.22f), mark = "B", stack = true, usable = true };
        defs["twig"] = new Def { name = "Twig", kind = "material", color = new Color(0.55f, 0.36f, 0.18f), mark = "l", stack = true };
        defs["log"] = new Def { name = "Log", kind = "material", color = new Color(0.45f, 0.28f, 0.14f), mark = "L", stack = true };
        defs["thatch"] = new Def { name = "Thatch", kind = "material", color = new Color(0.72f, 0.62f, 0.28f), mark = "h", stack = true };
        defs["flint"] = new Def { name = "Flint", kind = "material", color = new Color(0.35f, 0.36f, 0.38f), mark = "f", stack = true };
        defs["starter"] = new Def { name = "Fire starter", kind = "tool", color = new Color(0.85f, 0.55f, 0.22f), mark = "F", stack = true };
        defs["shield"] = new Def { name = "Shield", kind = "shield", color = new Color(0.62f, 0.45f, 0.26f), mark = "Sh" };
        defs["shield"].sprite = Resources.Load<Sprite>("Items/Shield");
        defs["camp"] = new Def { name = "Campfire", kind = "place", color = new Color(0.55f, 0.32f, 0.16f), mark = "C", stack = true };
        defs["campWall"] = new Def { name = "Wood wall", kind = "place", color = new Color(0.46f, 0.30f, 0.16f), mark = "Wl", stack = true };
        defs["campDoor"] = new Def { name = "Wood door", kind = "place", color = new Color(0.58f, 0.40f, 0.22f), mark = "Dr", stack = true };
        defs["campBed"] = new Def { name = "Camp bed", kind = "place", color = new Color(0.56f, 0.24f, 0.20f), mark = "Bd", stack = true };
        // Legacy aliases kept for save migration (camp-building -> workbench-recipes unification).
        defs["campChest"] = new Def { name = "Chest", kind = "place", color = new Color(0.52f, 0.34f, 0.16f), mark = "CH", stack = true };
        defs["campBench"] = new Def { name = "Workbench", kind = "place", color = new Color(0.62f, 0.42f, 0.22f), mark = "W", stack = true };
        defs["workbench"] = new Def { name = "Workbench", kind = "place", color = new Color(0.62f, 0.42f, 0.22f), mark = "W", stack = true };
        defs["chest"] = new Def { name = "Chest", kind = "place", color = new Color(0.52f, 0.34f, 0.16f), mark = "CH", stack = true };
        defs["snare"] = new Def { name = "Snare", kind = "place", color = new Color(0.76f, 0.66f, 0.42f), mark = "Sn", stack = true };
        defs["caltrops"] = new Def { name = "Caltrops", kind = "place", color = new Color(0.35f, 0.35f, 0.38f), mark = "Ct", stack = true };
        defs["dryingRack"] = new Def { name = "Drying rack", kind = "place", color = new Color(0.45f, 0.30f, 0.16f), mark = "Rk", stack = true };
        defs["driedmeat"] = new Def { name = "Dried meat", kind = "food", food = YardTuning.Current.dryingRack.driedMeatHunger, color = new Color(0.42f, 0.20f, 0.14f), mark = "dm", stack = true, usable = true };
        YardTuning.SkillBooksGroup bookTuning = YardTuning.Current.skillBooks;
        if (bookTuning == null) bookTuning = new YardTuning.SkillBooksGroup();
        defs["hide"] = new Def { name = "Hide", kind = "material", color = new Color(0.78f, 0.61f, 0.40f), mark = "Hi", stack = true, sprite = YardAnimal.HideSprite() };
        defs["leather"] = new Def { name = "Leather", kind = "material", color = new Color(0.60f, 0.38f, 0.20f), mark = "Le", stack = true };
        defs["bowstring"] = new Def { name = "Bowstring", kind = "material", color = new Color(0.72f, 0.70f, 0.58f), mark = "Bs", stack = true };
        defs["heartyMeal"] = new Def { name = "Hearty campfire meal", kind = "food", food = bookTuning.heartyMealHunger, color = new Color(0.70f, 0.30f, 0.16f), mark = "Hm", stack = true, usable = true };
        defs["leatherArmor"] = new Def { name = "Leather armor", kind = "armor", color = new Color(0.52f, 0.32f, 0.18f), mark = "La" };
        defs["hideCloak"] = new Def { name = "Hide cloak", kind = "armor", color = new Color(0.46f, 0.32f, 0.20f), mark = "Hc" };
        // Armor for the other equipment slots (card/armor). Placeholder icons until art exists.
        defs["leatherCap"] = new Def { name = "Leather cap", kind = "armor", color = new Color(0.50f, 0.34f, 0.20f), mark = "Lc" };
        defs["leatherGloves"] = new Def { name = "Leather gloves", kind = "armor", color = new Color(0.56f, 0.38f, 0.22f), mark = "Lg" };
        defs["leatherPants"] = new Def { name = "Leather pants", kind = "armor", color = new Color(0.46f, 0.30f, 0.18f), mark = "Lp" };
        defs["leatherBoots"] = new Def { name = "Leather boots", kind = "armor", color = new Color(0.40f, 0.26f, 0.15f), mark = "Lb" };
        defs["bow"] = new Def { name = "Bow", kind = "weapon", color = new Color(0.65f, 0.48f, 0.28f), mark = "Bw" };
        // Placeholder icon (colored box with "Ar") until arrow art exists.
        defs["arrow"] = new Def { name = "Arrow", kind = "ammo", color = new Color(0.62f, 0.46f, 0.26f), mark = "Ar", stack = true };
        defs["arrow"].sprite = Resources.Load<Sprite>("Items/Arrow");
        Color[] bookColors =
        {
            new Color(0.62f, 0.24f, 0.18f),
            new Color(0.42f, 0.30f, 0.16f),
            new Color(0.20f, 0.42f, 0.30f)
        };
        for (int i = 0; i < YardSkillBooks.Count; i++)
        {
            YardSkillBooks.Book book = YardSkillBooks.Get(i);
            defs[book.item] = new Def
            {
                name = "Book: " + ItemName(book.recipe),
                kind = "book",
                bookRecipe = book.recipe,
                color = bookColors[i % bookColors.Length],
                mark = "Bk",
                stack = true,
                usable = true,
                sprite = Resources.Load<Sprite>(book.sprite)
            };
        }
        // Wound treatments. The colored square is only a fallback if the art fails to load.
        defs["bandage"] = new Def { name = "Bandage", kind = "treatment", color = new Color(0.92f, 0.90f, 0.82f), mark = "+", stack = true, usable = true };
        defs["splint"] = new Def { name = "Splint", kind = "treatment", color = new Color(0.62f, 0.45f, 0.24f), mark = "=", stack = true, usable = true };
        defs["tonic"].sprite = Resources.Load<Sprite>("Items/HealthPotion");
        defs["stone"].sprite = Resources.Load<Sprite>("Items/Stone");
        defs["axe"].sprite = Resources.Load<Sprite>("Items/Axe");
        defs["pick"].sprite = Resources.Load<Sprite>("Items/Pickaxe");
        defs["crudeAxe"].sprite = Resources.Load<Sprite>("Items/CrudeAxe");
        defs["crudePick"].sprite = Resources.Load<Sprite>("Items/CrudePickaxe");
        defs["stick"].sprite = Resources.Load<Sprite>("Items/Stick");
        defs["sword"].sprite = Resources.Load<Sprite>("Items/Sword");
        defs["dagger"].sprite = Resources.Load<Sprite>("Items/Dagger");
        defs["mace"].sprite = Resources.Load<Sprite>("Items/Mace");
        defs["spear"].sprite = Resources.Load<Sprite>("Items/Spear");
        defs["skin"].sprite = Resources.Load<Sprite>("Items/WaterSkin");
        defs["skin"].emptySprite = Resources.Load<Sprite>("Items/WaterSkinEmpty");
        defs["bread"].sprite = Resources.Load<Sprite>("Items/Bread");
        defs["twig"].sprite = Resources.Load<Sprite>("Items/Twig");
        defs["log"].sprite = Resources.Load<Sprite>("Items/Log");
        defs["thatch"].sprite = Resources.Load<Sprite>("Items/Thatch");
        defs["flint"].sprite = Resources.Load<Sprite>("Items/Flint");
        defs["starter"].sprite = Resources.Load<Sprite>("Items/Starter");
        defs["camp"].sprite = Resources.Load<Sprite>("World/CampFresh");
        Sprite benchArt = Resources.Load<Sprite>("World/Workbench");
        defs["workbench"].sprite = benchArt != null ? benchArt : YardWorkbench.PlaceholderSprite();
        Sprite[] chestFrames = Resources.LoadAll<Sprite>("ChestOpen/south");
        if (chestFrames != null && chestFrames.Length > 0)
        {
            System.Array.Sort(chestFrames, (a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
            defs["chest"].sprite = chestFrames[0];
        }
        YardTuning.CookingGroup cook = YardTuning.Current.cooking;
        defs["rawmeat"] = new Def { name = "Raw meat", kind = "food", food = cook.rawMeatHunger, color = new Color(0.80f, 0.30f, 0.30f), mark = "r", stack = true, usable = true };
        defs["cookedmeat"] = new Def { name = "Cooked meat", kind = "food", food = cook.cookedMeatHunger, color = new Color(0.47f, 0.26f, 0.14f), mark = "c", stack = true, usable = true };
        defs["berries"] = new Def { name = "Berries", kind = "food", food = cook.berriesHunger, color = new Color(0.59f, 0.12f, 0.24f), mark = "b", stack = true, usable = true };
        defs["driedberries"] = new Def { name = "Dried berries", kind = "food", food = cook.driedBerriesHunger, color = new Color(0.31f, 0.14f, 0.27f), mark = "d", stack = true, usable = true };
        defs["rawmeat"].sprite = Resources.Load<Sprite>("Items/RawMeat");
        defs["cookedmeat"].sprite = Resources.Load<Sprite>("Items/CookedMeat");
        defs["berries"].sprite = Resources.Load<Sprite>("Items/Berries");
        defs["driedberries"].sprite = Resources.Load<Sprite>("Items/DriedBerries");
        defs["bandage"].sprite = Resources.Load<Sprite>("Items/Bandage");
        defs["splint"].sprite = Resources.Load<Sprite>("Items/Splint");
        EnsureGrid();
        YardTuning.FarmingGroup farm = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
        defs["hoe"] = new Def { name = "Hoe", kind = "tool", color = new Color(0.55f, 0.42f, 0.24f), mark = "Ho", stack = false };
        defs["turnipSeed"] = new Def { name = "Turnip seeds", kind = "seed", color = new Color(0.68f, 0.46f, 0.64f), mark = "ts", stack = true };
        defs["wheatSeed"] = new Def { name = "Wheat seeds", kind = "seed", color = new Color(0.84f, 0.74f, 0.34f), mark = "ws", stack = true };
        defs["turnip"] = new Def { name = "Turnip", kind = "food", food = farm.turnipHunger, color = new Color(0.74f, 0.44f, 0.70f), mark = "Tu", stack = true, usable = true };
        defs["wheat"] = new Def { name = "Wheat", kind = "material", color = new Color(0.90f, 0.76f, 0.24f), mark = "Wh", stack = true };
    }

    void Start()
    {
        EnsureGrid();
        if (YardCharacterData.PendingPack && YardCharacterData.Active != null)
            ApplyStartingCharacter();
        else
            ApplyDefaultStartingItems();

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        // UI at 1x pixel scale (locked with Picasso).
        var canvasGo = new GameObject("PackCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        BuildPack(canvasGo.transform);
        BuildHand(canvasGo.transform);
        sheet.SetActive(false);
        Refresh();
    }

    void Update()
    {
        if (YardDeath.InDeath || YardSkills.BlocksInput || YardWorldMap.BlocksInput || YardPlayerMapMarkers.TypingLabel) return;
        bool pickerWasOpen = dropPending;
        UpdateDropInput();
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            YardCamp fire = YardCamp.Opened();
            if (fire != null)
            {
                fire.Close();
                return;
            }
            YardChest chest = YardChest.Relevant();
            if (chest != null && chest.IsOpen)
            {
                chest.CloseFromKey();
                return;
            }
            YardDeathBag deathBag = YardDeathBag.Opened();
            if (deathBag != null)
            {
                deathBag.CloseStore();
                return;
            }
            YardLootBody lootBody = YardLootBody.Opened();
            if (lootBody != null)
            {
                lootBody.Close();
                return;
            }
            SetOpen(!open);
        }

        if (hand != null && !dropPending && !pickerWasOpen)
        {
            if (Input.GetKeyDown(KeyCode.R))
                RotateHeld();
            else if (Input.GetMouseButtonDown(1) && YardItemShapes.CanRotate(hand.id))
                RotateHeld();
            else if (Input.GetKeyDown(KeyCode.Escape))
                ReturnHeld();
        }

        for (int i = 0; i < HotCount && !dropPending && !pickerWasOpen; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                if (selectedHot == i) ConsumeSelected();
                else selectedHot = i;
                Refresh();
            }
        }

        if (open && activeTab != 0 && healthPages != null)
            healthPages.Refresh();

        if (handRt != null)
        {
            bool show = hand != null;
            handRt.gameObject.SetActive(show);
            if (show)
            {
                RectTransform canvasRt = handRt.parent as RectTransform;
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Input.mousePosition, null, out local);
                handRt.anchoredPosition = local;
            }
        }
    }

    void BuildPack(Transform canvas)
    {
        YardTuning.GridInventoryGroup g = GridTuning;
        // Size both UI styles to their content without changing inventory cell sizes.
        Vector2 packPixels = YardGridWidget.GridPixelSize(g.packCols, g.packRows);
        float sideInset = PackContentInset(g);
        float equipmentWidth = 3f * PackEquipSize(g) + 2f * PackEquipGap(g);
        float winW = sideInset * 2f + equipmentWidth + PackGridGap(g) + packPixels.x;
        // The Stats page and tabs share this window.
        winW = Mathf.Max(winW, sideInset * 2f + 476f);
        float winH = CraftTop(g) + CraftAreaReserve + PackBottomInset(g);
        builtWinH = winH;
        float border = g.windowBorder;
        float contentL = sideInset;
        float contentT = PackContentTop(g);
        float equipCol = PackEquipSize(g);
        float equipGap = PackEquipGap(g);
        float equipW = 3f * equipCol + 2f * equipGap;

        float hotSize = g.EffectiveHotbarSlotSize;
        float hotGap = Mathf.Max(2, g.hotbarGap);

        var rootGo = new GameObject("PackRoot");
        rootGo.transform.SetParent(canvas, false);
        var rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.anchoredPosition = new Vector2(g.windowLeft, -g.windowTop);
        rootRt.sizeDelta = new Vector2(winW, winH);
        panelRt = rootRt;

        var backdrop = NewImage("Pack", rootGo.transform, null);
        var brt = backdrop.rectTransform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;
        if (!YardInventoryArt.Apply(backdrop, "window/window_frame_9slice", true))
        {
            backdrop.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
            var rim = backdrop.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
            rim.effectDistance = new Vector2(2f, -2f);
        }
        sheet = backdrop.gameObject;

        // Header plate centred on the top border.
        var header = NewImage("Header", backdrop.transform, null);
        var hrt = header.rectTransform;
        hrt.anchorMin = new Vector2(0.5f, 1f);
        hrt.anchorMax = new Vector2(0.5f, 1f);
        hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, 6f);
        hrt.sizeDelta = new Vector2(g.headerWidth, g.headerHeight);
        header.raycastTarget = false;
        if (!YardInventoryArt.Apply(header, "window/header_plate_9slice", true))
            header.color = new Color(0.16f, 0.14f, 0.11f, 0.96f);
        Text headerText = MakeText("HeaderText", header.transform, "Inventory", 20, TextAnchor.MiddleCenter);
        headerText.rectTransform.anchorMin = Vector2.zero;
        headerText.rectTransform.anchorMax = Vector2.one;
        headerText.rectTransform.offsetMin = Vector2.zero;
        headerText.rectTransform.offsetMax = Vector2.zero;
        headerText.raycastTarget = false;
        headerTitleText = headerText;

        // Close button in the top-right of the frame.
        var close = NewImage("Close", backdrop.transform, null);
        var crt = close.rectTransform;
        crt.anchorMin = new Vector2(1f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-(border + 4f), -3f);
        crt.sizeDelta = new Vector2(g.closeButtonSize, g.closeButtonSize);
        if (!YardInventoryArt.Apply(close, "window/close_button_normal", false))
            close.color = new Color(0.45f, 0.22f, 0.18f, 1f);
        var closeClick = close.gameObject.AddComponent<YardInventoryClose>();
        closeClick.pack = this;

        // Hotbar stays above the window and remains visible when the pack is closed.
        float hotY = winH + 8f + hotSize * 0.5f;
        for (int i = 0; i < HotCount; i++)
        {
            float x = i * (hotSize + hotGap) + hotSize * 0.5f;
            SlotView view = MakeSlot(rootGo.transform, "hot", i, new Vector2(x, hotY), new Vector2(hotSize, hotSize));
            if (YardInventoryArt.Apply(view.frame, "grid/cell_normal", false))
                view.artSlot = "hot";
            Text key = MakeText("Key", view.frame.transform, (i + 1).ToString(), 13, TextAnchor.UpperLeft);
            var krt = key.rectTransform;
            krt.anchorMin = Vector2.zero;
            krt.anchorMax = Vector2.one;
            krt.offsetMin = new Vector2(3f, 0f);
            krt.offsetMax = new Vector2(0f, -2f);
            key.color = new Color(1f, 1f, 1f, 0.55f);
            key.raycastTarget = false;
        }

        // Inventory / Health / Stats tabs at the top of the window (layout_spec: tab_normal / tab_active, 9-slice border 4).
        float tabY = border + 4f;
        for (int ti = 0; ti < TabNames.Length; ti++)
        {
            var tabImg = NewImage("Tab_" + TabNames[ti], backdrop.transform, null);
            float tx = contentL + ti * 160f;
            PlaceTopLeft(tabImg.rectTransform, tx, tabY, 156f, 34f);
            tabImg.raycastTarget = true;
            var click = tabImg.gameObject.AddComponent<YardInventoryTabClick>();
            click.pack = this;
            click.tabIndex = ti;
            Text lbl = MakeText("Label", tabImg.transform, TabNames[ti], 16, TextAnchor.MiddleCenter);
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;
            lbl.raycastTarget = false;
            tabImages[ti] = tabImg;
            tabRts[ti] = tabImg.rectTransform;
            tabLabels[ti] = lbl;
        }

        inventoryPage = new GameObject("InventoryPage", typeof(RectTransform));
        inventoryPage.transform.SetParent(backdrop.transform, false);
        var invPageRt = inventoryPage.GetComponent<RectTransform>();
        invPageRt.anchorMin = Vector2.zero;
        invPageRt.anchorMax = Vector2.one;
        invPageRt.offsetMin = Vector2.zero;
        invPageRt.offsetMax = Vector2.zero;

        Text equipTitle = MakeText("EquipmentTitle", inventoryPage.transform, "Equipment", 20, TextAnchor.MiddleCenter);
        PlaceTopLeft(equipTitle.rectTransform, contentL, contentT, equipW, 22f);
        equipTitle.raycastTarget = false;

        float ey = contentT + 22f;
        float[] cols = { contentL, contentL + equipCol + equipGap, contentL + 2f * (equipCol + equipGap) };
        float rowPitch = equipCol + equipGap;

        MakeEquipSlot(inventoryPage.transform, "MAIN HAND", YardEquipSlot.MainHand, cols[0], ey, new Vector2(equipCol, equipCol));
        MakeEquipSlot(inventoryPage.transform, "HEAD", YardEquipSlot.Head, cols[1], ey, new Vector2(equipCol, equipCol));
        MakeEquipSlot(inventoryPage.transform, "OFF HAND", YardEquipSlot.OffHand, cols[2], ey, new Vector2(equipCol, equipCol));

        MakeEquipSlot(inventoryPage.transform, "HANDS", YardEquipSlot.Hands, cols[0], ey + rowPitch, new Vector2(equipCol, equipCol));
        MakeEquipSlot(inventoryPage.transform, "CHEST", YardEquipSlot.Chest, cols[1], ey + rowPitch, new Vector2(equipCol, equipCol));
        MakeEquipSlot(inventoryPage.transform, "LEGS", YardEquipSlot.Legs, cols[2], ey + rowPitch, new Vector2(equipCol, equipCol));

        float feetTop = ey + 2f * rowPitch;
        MakeEquipSlot(inventoryPage.transform, "FEET", YardEquipSlot.Feet, cols[1], feetTop, new Vector2(equipCol, equipCol));
        Vector2 jewel = EquipSlotPixels(YardEquipSlot.Jewelry);
        float jewelLeft = cols[0] + (equipCol - jewel.x) * 0.5f;
        float jewelTop = feetTop + (equipCol - jewel.y) * 0.5f;
        MakeEquipSlot(inventoryPage.transform, "JEWELRY", YardEquipSlot.Jewelry, jewelLeft, jewelTop, jewel);

        // Weight bar under the third equipment row.
        float wy = feetTop + equipCol + 30f;
        weightText = MakeWeightText("Weight", inventoryPage.transform, contentL, winH - (wy - 4f), equipW, TextAnchor.MiddleLeft);
        weightWarning = MakeWeightText("WeightWarning", inventoryPage.transform, contentL, winH - (wy + 28f), equipW, TextAnchor.MiddleLeft);
        if (YardCozyArt.UiEnabled)
        {
            // Anchor from the top so the label stays under the equipment column and never rides up over the Backpack heading.
            PlaceTopLeft(weightText.rectTransform, contentL, wy - 16f, equipW, 22f);
            // The unused right-hand part of the third equipment row keeps the warning above the Crafting heading.
            PlaceTopLeft(weightWarning.rectTransform, cols[2], feetTop, equipCol, equipCol);
            weightWarning.alignment = TextAnchor.MiddleCenter;
            weightWarning.horizontalOverflow = HorizontalWrapMode.Wrap;
            weightWarning.verticalOverflow = VerticalWrapMode.Overflow;
        }
        else
        {
            PlaceTopLeft(weightWarning.rectTransform, cols[2], feetTop, equipCol, equipCol);
            weightWarning.alignment = TextAnchor.MiddleCenter;
            weightWarning.horizontalOverflow = HorizontalWrapMode.Wrap;
            weightWarning.verticalOverflow = VerticalWrapMode.Overflow;
            weightText.rectTransform.pivot = new Vector2(0f, 0.5f);
        }
        weightText.fontSize = 15;
        weightWarning.fontSize = equipCol < 90f ? 12 : 14;

        var bar = NewImage("WeightBar", inventoryPage.transform, null);
        weightBarFrame = bar;
        PlaceTopLeft(bar.rectTransform, contentL, wy + 6f, equipW, g.weightBarHeight);
        bar.raycastTarget = false;
        if (!YardInventoryArt.Apply(bar, "extras/weight_bar_frame_9slice", true))
            bar.color = new Color(0.16f, 0.17f, 0.14f, 1f);
        var fill = NewImage("WeightFill", bar.transform, null);
        weightBarFill = fill;
        var frt = fill.rectTransform;
        frt.anchorMin = new Vector2(0f, 0f);
        frt.anchorMax = new Vector2(0f, 1f);
        frt.pivot = new Vector2(0f, 0.5f);
        frt.anchoredPosition = new Vector2(4f, 0f);
        frt.offsetMin = new Vector2(4f, 4f);
        frt.offsetMax = new Vector2(4f, -4f);
        frt.sizeDelta = new Vector2(0f, -8f);
        fill.raycastTarget = false;
        if (!YardInventoryArt.Apply(fill, "extras/weight_bar_fill_normal", false))
            fill.color = new Color(0.72f, 0.62f, 0.38f, 1f);

        // Backpack on the right.
        float gx = contentL + equipW + PackGridGap(g);
        Vector2 gridPx = YardGridWidget.GridPixelSize(packGrid.Cols, packGrid.Rows);
        Text packTitle = MakeText("BackpackTitle", inventoryPage.transform, "Backpack", 20, TextAnchor.MiddleCenter);
        PlaceTopLeft(packTitle.rectTransform, gx, contentT, gridPx.x, 22f);
        packTitle.raycastTarget = false;

        var gridGo = new GameObject("PackGrid");
        gridGo.transform.SetParent(inventoryPage.transform, false);
        var grt = gridGo.AddComponent<RectTransform>();
        grt.anchorMin = new Vector2(0f, 1f);
        grt.anchorMax = new Vector2(0f, 1f);
        grt.pivot = new Vector2(0f, 1f);
        grt.anchoredPosition = new Vector2(gx, -ey);
        packWidget = gridGo.AddComponent<YardGridWidget>();
        packWidget.Init(packGrid, this, null, font);

        // Divider above the crafting area.
        float cy = CraftTop(g);
        var div = NewImage("CraftDivider", inventoryPage.transform, null);
        PlaceTopLeft(div.rectTransform, contentL, cy - 8f, winW - 2f * contentL, 5f);
        div.raycastTarget = false;
        if (!YardInventoryArt.Apply(div, "extras/divider_horizontal_9slice", true))
            div.color = new Color(0.45f, 0.40f, 0.30f, 1f);
        var orn = NewImage("CraftOrnament", inventoryPage.transform, null);
        PlaceTopLeft(orn.rectTransform, contentL + (winW - 2f * contentL) * 0.5f - 4f, cy - 8f, 9f, 5f);
        orn.raycastTarget = false;
        if (!YardInventoryArt.Apply(orn, "extras/divider_ornament", false))
            orn.color = Color.clear;

        Text hint = MakeText("Hint", inventoryPage.transform, "Drag items  |  R / Right-click to rotate  |  Ctrl + Right-click or drag outside to drop  |  1-6 Hotbar", winW < 760f ? 10 : 11, TextAnchor.LowerRight);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(1f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(-contentL, 6f);
        hint.rectTransform.sizeDelta = new Vector2(-contentL * 2f, 16f);
        if (winW < 640f)
        {
            hint.text = "Drag items  |  R / Right-click: rotate  |  Drag outside: drop  |  1-6 Hotbar";
            hint.fontSize = 12;
        }
        hint.color = new Color(0.75f, 0.74f, 0.66f, 1f);
        hint.raycastTarget = false;

        closedWeightWarning = MakeWeightText("ClosedWeightWarning", rootGo.transform, HotCount * (hotSize + hotGap) + 12f, hotY, 360f, TextAnchor.MiddleLeft);
        var warningOutline = closedWeightWarning.gameObject.AddComponent<Outline>();
        warningOutline.effectColor = new Color(0.08f, 0.12f, 0.05f, 1f);
        warningOutline.effectDistance = new Vector2(2f, -2f);
        closedWeightWarning.gameObject.SetActive(false);

        healthPages = backdrop.gameObject.AddComponent<YardHealthPages>();
        float pageW = Mathf.Max(200f, winW - 2f * contentL);
        float pageH = Mathf.Max(200f, winH - contentT - Mathf.Max(border, 20f));
        healthPages.Build(backdrop.transform, font, contentL, contentT, pageW, pageH);
        SelectTab(0);
    }

    public void SelectTab(int tab)
    {
        tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
        if (tab != 0 && hand != null) ReturnHeld();
        activeTab = tab;
        if (inventoryPage != null) inventoryPage.SetActive(tab == 0);
        if (healthPages != null) healthPages.SetActiveTab(tab);
        if (headerTitleText != null) headerTitleText.text = TabNames[tab];
        float border = GridTuning.windowBorder;
        for (int i = 0; i < TabNames.Length; i++)
        {
            if (tabImages[i] == null || tabRts[i] == null) continue;
            bool active = i == tab;
            string art = active ? "tab_active" : "tab_normal";
            if (!YardInventoryArt.Apply(tabImages[i], art, true))
                tabImages[i].color = active ? new Color(0.28f, 0.25f, 0.19f, 1f) : new Color(0.16f, 0.15f, 0.12f, 0.95f);
            float y = active ? border + 2f : border + 6f;
            float h = active ? 38f : 34f;
            tabRts[i].anchoredPosition = new Vector2(tabRts[i].anchoredPosition.x, -y);
            tabRts[i].sizeDelta = new Vector2(156f, h);
            if (tabLabels[i] != null)
            {
                tabLabels[i].color = YardCozyArt.UiEnabled
                    ? (active ? new Color(232f / 255f, 223f / 255f, 200f / 255f, 1f) : new Color(200f / 255f, 190f / 255f, 167f / 255f, 1f))
                    : (active ? Color.white : new Color(0.78f, 0.76f, 0.68f, 1f));
            }
        }
    }

    static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    Vector2 EquipSlotPixels(YardEquipSlot slot)
    {
        int cols, rows;
        YardItemShapes.EquipSlotCellSize(slot, out cols, out rows);
        YardTuning.GridInventoryGroup g = GridTuning;
        return new Vector2(g.ItemPixelWidth(cols), g.ItemPixelHeight(rows));
    }

    void MakeEquipSlot(Transform parent, string label, YardEquipSlot slot, float left, float top, Vector2 size)
    {
        string key = YardItemShapes.SlotKey(slot);
        string art = YardInventoryArt.EquipSlotArt(key);
        float parentH = builtWinH > 0f ? builtWinH : GridTuning.windowHeight;
        float centerX = left + size.x * 0.5f;
        float centerY = parentH - top - size.y * 0.5f;
        SlotView view = MakeSlot(parent, key, 0, new Vector2(centerX, centerY), size);
        if (art != null && YardInventoryArt.Apply(view.frame, "equipment/slot_" + art + "_normal", false))
        {
            view.artSlot = art;
            return;
        }
        Text text = MakeText(label, parent, label, 13, TextAnchor.LowerCenter);
        text.rectTransform.anchorMin = new Vector2(0f, 1f);
        text.rectTransform.anchorMax = new Vector2(0f, 1f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.anchoredPosition = new Vector2(centerX, -top);
        text.rectTransform.sizeDelta = new Vector2(Mathf.Max(size.x, 96f), 16f);
        text.color = new Color(0.84f, 0.83f, 0.76f, 1f);
        text.raycastTarget = false;
        var border = view.frame.gameObject.AddComponent<Outline>();
        border.effectColor = GridTuning.cellBorderColor;
        border.effectDistance = new Vector2(1f, -1f);
    }

    SlotView MakeSlot(Transform parent, string area, int index, Vector2 center, Vector2 size)
    {
        var frame = NewImage(area + index, parent, null);
        var rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        rt.sizeDelta = size;
        frame.color = SlotColor;
        var click = frame.gameObject.AddComponent<PackSlot>();
        click.pack = this;
        click.area = area;
        click.index = index;

        var icon = NewImage("Icon", frame.transform, null);
        icon.rectTransform.anchorMin = new Vector2(0.08f, 0.08f);
        icon.rectTransform.anchorMax = new Vector2(0.92f, 0.92f);
        icon.rectTransform.offsetMin = Vector2.zero;
        icon.rectTransform.offsetMax = Vector2.zero;
        icon.raycastTarget = false;

        Text mark = MakeText("Mark", icon.transform, "", 24, TextAnchor.MiddleCenter);
        mark.rectTransform.anchorMin = Vector2.zero;
        mark.rectTransform.anchorMax = Vector2.one;
        mark.rectTransform.offsetMin = Vector2.zero;
        mark.rectTransform.offsetMax = Vector2.zero;
        mark.raycastTarget = false;

        Text count = MakeText("Count", frame.transform, "", 15, TextAnchor.LowerRight);
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = new Vector2(0f, 2f);
        count.rectTransform.offsetMax = new Vector2(-4f, 0f);
        count.raycastTarget = false;

        var waterBack = NewImage("WaterBar", frame.transform, null);
        var wbrt = waterBack.rectTransform;
        wbrt.anchorMin = new Vector2(0.10f, 0.04f);
        wbrt.anchorMax = new Vector2(0.90f, 0.12f);
        wbrt.offsetMin = Vector2.zero;
        wbrt.offsetMax = Vector2.zero;
        waterBack.color = new Color(0.05f, 0.07f, 0.10f, 0.9f);
        waterBack.raycastTarget = false;
        var waterFill = NewImage("WaterFill", waterBack.transform, null);
        var wfrt = waterFill.rectTransform;
        wfrt.anchorMin = Vector2.zero;
        wfrt.anchorMax = Vector2.one;
        wfrt.offsetMin = Vector2.zero;
        wfrt.offsetMax = Vector2.zero;
        waterFill.color = new Color(0.22f, 0.55f, 0.95f, 1f);
        waterFill.raycastTarget = false;
        waterBack.gameObject.SetActive(false);

        var view = new SlotView { frame = frame, icon = icon, mark = mark, count = count, area = area, index = index, waterBack = waterBack, waterFill = wfrt };
        views.Add(view);
        return view;
    }

    void BuildHand(Transform canvas)
    {
        var handCanvasGo = new GameObject("HandCanvas");
        handCanvasGo.transform.SetParent(canvas.parent, false);
        var handCanvas = handCanvasGo.AddComponent<Canvas>();
        handCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        handCanvas.sortingOrder = 150;
        var handScaler = handCanvasGo.AddComponent<CanvasScaler>();
        handScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        handScaler.scaleFactor = 1f;

        handBg = NewImage("Hand", handCanvasGo.transform, null);
        handRt = handBg.rectTransform;
        handRt.anchorMin = new Vector2(0.5f, 0.5f);
        handRt.anchorMax = new Vector2(0.5f, 0.5f);
        handRt.pivot = new Vector2(0.5f, 0.5f);
        handRt.sizeDelta = new Vector2(48f, 48f);
        handBg.color = new Color(0.20f, 0.22f, 0.18f, 0.72f);
        handBg.raycastTarget = false;

        handIcon = NewImage("Icon", handBg.transform, null);
        handIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        handIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        handIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handIcon.rectTransform.anchoredPosition = Vector2.zero;
        handIcon.raycastTarget = false;

        handMark = MakeText("Mark", handIcon.transform, "", 20, TextAnchor.MiddleCenter);
        handMark.rectTransform.anchorMin = Vector2.zero;
        handMark.rectTransform.anchorMax = Vector2.one;
        handMark.rectTransform.offsetMin = Vector2.zero;
        handMark.rectTransform.offsetMax = Vector2.zero;
        handMark.raycastTarget = false;

        handName = MakeText("Name", handBg.transform, "", 14, TextAnchor.MiddleLeft);
        handName.rectTransform.anchorMin = new Vector2(1f, 0.5f);
        handName.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        handName.rectTransform.pivot = new Vector2(0f, 0.5f);
        handName.rectTransform.anchoredPosition = new Vector2(8f, 0f);
        handName.rectTransform.sizeDelta = new Vector2(180f, 22f);
        handName.alignment = TextAnchor.MiddleLeft;
        handName.raycastTarget = false;

        handCount = MakeText("Count", handBg.transform, "", 15, TextAnchor.LowerRight);
        handCount.rectTransform.anchorMin = Vector2.zero;
        handCount.rectTransform.anchorMax = Vector2.one;
        handCount.rectTransform.offsetMin = new Vector2(0f, 2f);
        handCount.rectTransform.offsetMax = new Vector2(-4f, 0f);
        handCount.raycastTarget = false;

        tip = MakeText("Tip", canvas, "", 16, TextAnchor.MiddleLeft);
        tip.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        tip.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        tip.rectTransform.pivot = new Vector2(0f, 0f);
        tip.rectTransform.sizeDelta = new Vector2(240f, 24f);
        tip.raycastTarget = false;
        tip.gameObject.SetActive(false);
    }

    public string ItemName(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) ? def.name : null;
    }

    public void ShowName(string itemName, RectTransform slot)
    {
        if (tip == null || string.IsNullOrEmpty(itemName) || slot == null)
        {
            HideName();
            return;
        }
        RectTransform canvasRt = tip.rectTransform.parent as RectTransform;
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Input.mousePosition, null, out local);
        tip.text = itemName;
        tip.rectTransform.sizeDelta = itemName.Contains("\n")
            ? new Vector2(YardTuning.Current.durability.tooltipWidth, YardTuning.Current.durability.tooltipHeight)
            : new Vector2(240f, 24f);
        tip.rectTransform.anchoredPosition = local + new Vector2(18f, 12f);
        tip.gameObject.SetActive(true);
    }

    public void ShowItem(string id, RectTransform slot)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def))
        {
            HideName();
            return;
        }
        string label = def.name;
        if (def.kind == "food" && def.food > 0) label += " (+" + def.food + " hunger)";
        else if (def.kind == "potion" && def.heal > 0) label += " (+" + def.heal + " HP)";
        else if (def.kind == "water" && def.drink > 0) label += " (+" + def.drink + " thirst)";
        else if (YardArmor.IsArmor(id)) label += "\nArmor: -" + Mathf.RoundToInt(YardArmor.ReductionPercent(id)) + "% damage";
        ShowName(label, slot);
    }

    public void ShowItemFull(string id, int durability, RectTransform slot)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def))
        {
            HideName();
            return;
        }
        if (YardDurability.IsTool(id))
        {
            ShowItemDurable(id, durability, slot);
            return;
        }
        ShowItem(id, slot);
    }

    public void HideName()
    {
        if (tip != null) tip.gameObject.SetActive(false);
    }

    public void Hover(string area, int index, bool over)
    {
        RectTransform slot = null;
        foreach (var view in views)
        {
            if (view.area != area || view.index != index) continue;
            PaintSlotFrame(view, over);
            slot = view.frame.rectTransform;
        }
        if (!over || slot == null)
        {
            HideName();
            return;
        }
        Stack held = GetSlot(area, index);
        if (held == null) ShowName(null, slot);
        else ShowItemFull(held.id, held.durability, slot);
    }

    void ReturnHeld()
    {
        if (hand == null) return;
        bool placed = false;

        if (originKind == HandOrigin.Grid && originGrid != null)
        {
            int w, h;
            YardItemShapes.Size(hand.id, originRotated, out w, out h);
            if (originGrid.CanPlace(originX, originY, w, h))
            {
                originGrid.Items.Add(new YardGridItem
                {
                    id = hand.id,
                    count = hand.count,
                    x = originX,
                    y = originY,
                    rotated = originRotated,
                    fill = hand.fill,
                    durability = hand.durability
                });
                placed = true;
            }
            else
            {
                placed = originGrid.TryAutoPlace(hand.id, hand.count, hand.fill, hand.durability, Stacks(hand.id), StackLimit);
            }
        }
        else if (originKind == HandOrigin.Hot && originIndex >= 0 && originIndex < HotCount)
        {
            YardGridItem original = packGrid.ItemAt(originIndex, 0);
            bool rotated;
            if (original != null && original.id == hand.id && Stacks(hand.id) && original.count + hand.count <= StackLimit)
            {
                original.count += hand.count;
                placed = true;
            }
            else if (original == null && HotPlacement(originIndex, hand.id, hand.rotated, null, out rotated))
            {
                hand.rotated = rotated;
                placed = PutHotStack(originIndex, hand);
            }
        }
        else if (originKind == HandOrigin.Equip && originEquip != YardEquipSlot.None && GetEquip(originEquip) == null)
        {
            SetEquip(originEquip, hand);
            placed = true;
        }
        else if (originKind == HandOrigin.LegacyStore && loot != null)
        {
            loot.Restore(chestIndex, hand.id, hand.count, hand.fill);
            placed = true;
        }

        if (!placed)
            placed = packGrid.TryAutoPlace(hand.id, hand.count, hand.fill, hand.durability, Stacks(hand.id), StackLimit);

        IYardGridOwner oc = originChest;
        // Keep the item on the cursor if there is nowhere to put it, instead of deleting it.
        if (!placed)
        {
            RefreshAll(oc);
            return;
        }
        ClearHand();
        RefreshAll(oc);
    }

    void ClearHand()
    {
        hand = null;
        handRotated = false;
        dragging = false;
        originKind = HandOrigin.None;
        originGrid = null;
        originChest = null;
        loot = null;
    }

    public void ReturnHeldToOrigin()
    {
        ReturnHeld();
    }

    public void TakeDeathDrop(float share, List<string> ids, List<int> counts)
    {
        EnsureGrid();
        if (hand != null) ReturnHeld();
        var candidates = new List<System.Action>();
        var snap = new List<YardGridItem>(packGrid.Items);
        for (int i = 0; i < snap.Count; i++)
        {
            YardGridItem it = snap[i];
            if (it == null || it.count <= 0) continue;
            candidates.Add(() =>
            {
                ids.Add(it.id);
                counts.Add(it.count);
                packGrid.Remove(it);
            });
        }
        int dropCount = Mathf.RoundToInt(candidates.Count * Mathf.Clamp01(share));
        for (int n = 0; n < dropCount && candidates.Count > 0; n++)
        {
            int pick = Random.Range(0, candidates.Count);
            candidates[pick]();
            candidates.RemoveAt(pick);
        }
        Refresh();
    }

    public void SetHeld(string id, int count)
    {
        if (string.IsNullOrEmpty(id) || count <= 0 || !defs.ContainsKey(id)) return;
        hand = new Stack { id = id, count = count };
        handRotated = false;
        originKind = HandOrigin.None;
        originGrid = null;
        originChest = null;
        loot = null;
        dragging = true;
        Refresh();
    }

    public void ClearHeld()
    {
        ClearHand();
        Refresh();
    }

    public int Count(string id)
    {
        EnsureGrid();
        int n = packGrid.Count(id);
        return n;
    }

    public bool Consume(string id, int count)
    {
        EnsureGrid();
        if (count <= 0) return true;
        if (Count(id) < count) return false;
        int left = packGrid.Drain(id, count);
        Refresh();
        return left <= 0;
    }

    public bool ConsumeSelectedOne()
    {
        if (selectedHot < 0 || selectedHot >= hot.Length) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || slot.count <= 0) return false;
        slot.count--;
        if (slot.count <= 0) hot[selectedHot] = null;
        Refresh();
        return true;
    }

    public bool ConsumeHeldOne()
    {
        if (hand == null || hand.count <= 0) return false;
        hand.count--;
        if (hand.count <= 0) ClearHand();
        Refresh();
        return true;
    }

    public string Kind(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) ? def.kind : null;
    }

    static int Drain(Stack[] slots, string id, int left)
    {
        for (int i = 0; i < slots.Length && left > 0; i++)
        {
            if (slots[i] == null || slots[i].id != id) continue;
            int take = Mathf.Min(left, slots[i].count);
            slots[i].count -= take;
            left -= take;
            if (slots[i].count <= 0) slots[i] = null;
        }
        return left;
    }

    public Sprite ItemSprite(string id)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def)) return null;
        Sprite cozy = YardCozyArt.Icon(id);
        return cozy != null ? cozy : def.sprite;
    }

    // True if the pack grid has room for this item, without changing anything.
    public bool CanFit(string id, int count)
    {
        EnsureGrid();
        if (count <= 0 || !defs.ContainsKey(id)) return false;
        return packGrid.CanAutoPlace(id, count, Stacks(id), StackLimit);
    }

    public bool Give(string id, int count, int fill = -1)
    {
        EnsureGrid();
        if (count <= 0 || !defs.ContainsKey(id)) return false;
        bool placed = packGrid.TryAutoPlace(id, count, fill, givingDurability, Stacks(id), StackLimit);
        if (placed) Refresh();
        return placed;
    }

    // Weight is always derived from what the player carries now, including after loading a save.
    public float TotalWeight
    {
        get
        {
            EnsureGrid();
            decimal total = 0m;
            for (int i = 0; i < packGrid.Items.Count; i++)
            {
                YardGridItem it = packGrid.Items[i];
                if (it != null && it.count > 0 && !string.IsNullOrEmpty(it.id))
                    total += (decimal)UnitWeight(it.id) * it.count;
            }
            foreach (var kv in equip) total += StackWeight(kv.Value);
            total += StackWeight(hand);
            return (float)total;
        }
    }

    decimal StackWeight(Stack stack)
    {
        if (stack == null || stack.count <= 0 || string.IsNullOrEmpty(stack.id)) return 0m;
        return (decimal)UnitWeight(stack.id) * stack.count;
    }

    public float UnitWeight(string id)
    {
        Def def;
        string kind = id != null && defs.TryGetValue(id, out def) ? def.kind : null;
        return YardTuning.Current.carryWeight.WeightOf(id, kind);
    }

    public int CarryLoadLevel
    {
        get
        {
            YardTuning.CarryWeightGroup tuning = YardTuning.Current.carryWeight;
            float total = TotalWeight;
            if (total > tuning.farOverLimitKg + YardCharacterData.CarryLimitBonusKg()) return 2;
            if (total > CarryLimitKg()) return 1;
            return 0;
        }
    }

    public static float CarrySlowdown(int level)
    {
        YardTuning.CarryWeightGroup tuning = YardTuning.Current.carryWeight;
        float slowdown = level == 2 ? tuning.farOverSlowdown : level == 1 ? tuning.overloadSlowdown : 0f;
        return Mathf.Clamp01(slowdown);
    }

    static string FormatKg(float kg)
    {
        return kg.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    Image weightBarFrame;
    Image weightBarFill;

    void UpdateWeightBar(float total, int level)
    {
        if (weightBarFill == null) return;
        float limit = Mathf.Max(0.01f, YardTuning.Current.carryWeight.carryLimitKg);
        float frac = Mathf.Clamp01(total / limit);
        RectTransform rt = weightBarFill.rectTransform;
        float inner = Mathf.Max(0f, PackEquipSize(GridTuning) * 3f + PackEquipGap(GridTuning) * 2f - 8f);
        rt.sizeDelta = new Vector2(inner * frac, -8f);
        string fill = level >= 2 ? "extras/weight_bar_fill_over" : level == 1 ? "extras/weight_bar_fill_heavy" : "extras/weight_bar_fill_normal";
        if (!YardInventoryArt.Apply(weightBarFill, fill, false))
            weightBarFill.color = level >= 2 ? new Color(0.85f, 0.28f, 0.22f, 1f) : level == 1 ? new Color(0.90f, 0.55f, 0.20f, 1f) : new Color(0.72f, 0.62f, 0.38f, 1f);
    }

    Text weightText;
    Text weightWarning;
    Text closedWeightWarning;

    Text MakeWeightText(string name, Transform parent, float x, float y, float width, TextAnchor anchor)
    {
        Text text = MakeText(name, parent, "", 16, anchor);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.zero;
        text.rectTransform.pivot = new Vector2(0f, 0.5f);
        text.rectTransform.anchoredPosition = new Vector2(x, y);
        text.rectTransform.sizeDelta = new Vector2(width, 22f);
        text.raycastTarget = false;
        return text;
    }

    public int HotbarSlotCount { get { return HotCount; } }
    bool hotbarMoved;

    public bool TryGetHotbarScreenRect(out Rect bounds)
    {
        bounds = new Rect(0f, 0f, 0f, 0f);
        if (panelRt == null) return false;
        float scale = Mathf.Max(0.001f, panelRt.localScale.x);
        bool found = false;
        float left = 0f, top = 0f, right = 0f, bottom = 0f;
        for (int i = 0; i < views.Count; i++)
        {
            SlotView v = views[i];
            if (v == null || v.area != "hot" || v.frame == null || !v.frame.gameObject.activeInHierarchy) continue;
            RectTransform rt = v.frame.rectTransform;
            float cx = panelRt.anchoredPosition.x + rt.anchoredPosition.x * scale;
            float cy = (panelRt.sizeDelta.y - rt.anchoredPosition.y) * panelRt.localScale.y - panelRt.anchoredPosition.y;
            float hw = rt.sizeDelta.x * scale * 0.5f;
            float hh = rt.sizeDelta.y * panelRt.localScale.y * 0.5f;
            if (!found)
            {
                left = cx - hw; right = cx + hw; top = cy - hh; bottom = cy + hh;
                found = true;
            }
            else
            {
                left = Mathf.Min(left, cx - hw);
                right = Mathf.Max(right, cx + hw);
                top = Mathf.Min(top, cy - hh);
                bottom = Mathf.Max(bottom, cy + hh);
            }
        }
        bounds = new Rect(left, top, right - left, bottom - top);
        return found;
    }

    public void PlaceHotbar(bool moved, Vector2 screenTopLeft)
    {
        if (panelRt == null || (!moved && !hotbarMoved)) return;
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        float scale = Mathf.Max(0.001f, panelRt.localScale.x);
        for (int i = 0; i < views.Count; i++)
        {
            SlotView v = views[i];
            if (v == null || v.area != "hot" || v.frame == null) continue;
            RectTransform rt = v.frame.rectTransform;
            float size = rt.sizeDelta.x;
            float gap = Mathf.Max(2, g.hotbarGap);
            Vector2 pos;
            if (moved)
            {
                float x = screenTopLeft.x + (v.index * (size + gap) + size * 0.5f) * scale;
                float y = screenTopLeft.y + rt.sizeDelta.y * 0.5f * scale;
                pos = new Vector2((x - panelRt.anchoredPosition.x) / scale,
                    panelRt.sizeDelta.y - (y + panelRt.anchoredPosition.y) / scale);
            }
            else
                pos = new Vector2(v.index * (size + gap) + size * 0.5f,
                    panelRt.sizeDelta.y + 8f + rt.sizeDelta.y * 0.5f);
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        }
        hotbarMoved = moved;
    }

    void LateUpdate()
    {
        YardWindowFit.Apply(this);
        CheckDropLifecycle();
        TickBrokenMessage();
        UpdateWeightUi();
    }

    void UpdateWeightUi()
    {
        if (weightText == null) return;
        float total = TotalWeight;
        int level = CarryLoadLevel;
        string warning = "";
        if (level == 1) warning = "Overloaded: " + FormatKg(CarrySlowdown(level) * 100f) + "% slower";
        else if (level == 2) warning = "Overloaded: " + FormatKg(CarrySlowdown(level) * 100f) + "% slower, can't run";
        Color color = level == 2 ? new Color(0.95f, 0.45f, 0.36f, 1f)
            : level == 1 ? new Color(0.96f, 0.78f, 0.35f, 1f) : Ink;

        SetText(weightText, "Weight: " + FormatKg(total) + " / " + FormatKg(CarryLimitKg()) + " kg");
        UpdateWeightBar(total, level);
        SetText(weightWarning, YardCozyArt.UiEnabled && level > 0
            ? warning.Replace("Overloaded: ", "Overloaded:\n").Replace(", ", "\n")
            : warning);
        Color panelColor = color;
        if (YardCozyArt.UiEnabled)
        {
            panelColor = level == 2 ? new Color(0.42f, 0.02f, 0.02f, 1f)
                : level == 1 ? new Color(0.43f, 0.15f, 0.00f, 1f)
                : new Color(0.20f, 0.12f, 0.06f, 1f);
        }
        weightText.color = panelColor;
        weightWarning.color = panelColor;
        if (YardCozyArt.UiEnabled) weightText.fontSize = 18;
        SetText(closedWeightWarning, warning);
        closedWeightWarning.color = color;
        bool showClosed = !open && level > 0;
        if (closedWeightWarning.gameObject.activeSelf != showClosed)
            closedWeightWarning.gameObject.SetActive(showClosed);
    }

    static void SetText(Text label, string value)
    {
        if (label.text != value) label.text = value;
    }

    public static int SkinCapacity
    {
        get { return Mathf.Max(1, YardTuning.Current.consumables.waterSkinDrinks); }
    }

    static int SkinDrinks(Stack stack)
    {
        if (stack == null) return 0;
        int cap = SkinCapacity;
        if (stack.fill < 0) return cap;
        return Mathf.Min(stack.fill, cap);
    }

    static int SkinDrinks(YardGridItem item)
    {
        if (item == null) return 0;
        int cap = SkinCapacity;
        if (item.fill < 0) return cap;
        return Mathf.Min(item.fill, cap);
    }

    static bool IsSkin(Stack stack) { return stack != null && stack.id == "skin"; }
    static bool IsSkin(YardGridItem item) { return item != null && item.id == "skin"; }

    // Consumes 1 drink from a water skin (preferring selected hotbar slot, then hotbar, then grid pack).
    public bool ConsumeWaterSkinDrink()
    {
        EnsureGrid();
        if (selectedHot >= 0 && selectedHot < hot.Length && IsSkin(hot[selectedHot]) && SkinDrinks(hot[selectedHot]) > 0)
        {
            hot[selectedHot].fill = SkinDrinks(hot[selectedHot]) - 1;
            Refresh();
            return true;
        }
        for (int i = 0; i < hot.Length; i++)
        {
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) > 0)
            {
                hot[i].fill = SkinDrinks(hot[i]) - 1;
                Refresh();
                return true;
            }
        }
        for (int i = 0; i < packGrid.Items.Count; i++)
        {
            if (IsSkin(packGrid.Items[i]) && SkinDrinks(packGrid.Items[i]) > 0)
            {
                packGrid.Items[i].fill = SkinDrinks(packGrid.Items[i]) - 1;
                Refresh();
                return true;
            }
        }
        return false;
    }

    // Checks whether two item grants (e.g. harvested crops + seed) fit in the grid backpack.
    public bool HasFitForTwo(string idA, int countA, string idB, int countB)
    {
        EnsureGrid();
        int used = 0;
        bool hasA = false;
        bool hasB = false;
        for (int i = 0; i < packGrid.Items.Count; i++)
        {
            YardGridItem it = packGrid.Items[i];
            if (it == null) continue;
            used += it.Width * it.Height;
            if (it.id == idA && Stacks(idA)) hasA = true;
            if (it.id == idB && Stacks(idB)) hasB = true;
        }
        int freeCells = Mathf.Max(0, packGrid.Cols * packGrid.Rows - used);
        int needed = 0;
        if (countA > 0 && !string.IsNullOrEmpty(idA))
        {
            if (Stacks(idA)) { if (!hasA) needed++; }
            else needed += countA;
        }
        if (countB > 0 && !string.IsNullOrEmpty(idB))
        {
            if (Stacks(idB)) { if (!hasB && idB != idA) needed++; }
            else needed += countB;
        }
        return freeCells >= needed;
    }

    // True if the pack, hotbar, or cursor holds at least one water skin.
    public static float CarryLimitKg()
    {
        float limit = YardTuning.Current.carryWeight.carryLimitKg + YardCharacterData.CarryLimitBonusKg();
        return YardWounds.Current != null ? limit * YardWounds.Current.CarryLimitMultiplier() : limit;
    }

    public bool HasWaterSkin()
    {
        EnsureGrid();
        if (IsSkin(hand)) return true;
        for (int i = 0; i < packGrid.Items.Count; i++) if (IsSkin(packGrid.Items[i])) return true;
        return false;
    }

    public bool HasRefillableWaterSkin()
    {
        EnsureGrid();
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) return true;
        for (int i = 0; i < packGrid.Items.Count; i++)
            if (IsSkin(packGrid.Items[i]) && SkinDrinks(packGrid.Items[i]) < SkinCapacity) return true;
        return false;
    }

    public int RefillWaterSkins()
    {
        EnsureGrid();
        int filled = 0;
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) { hand.fill = SkinCapacity; filled++; }
        for (int i = 0; i < packGrid.Items.Count; i++)
            if (IsSkin(packGrid.Items[i]) && SkinDrinks(packGrid.Items[i]) < SkinCapacity) { packGrid.Items[i].fill = SkinCapacity; filled++; }
        if (filled > 0) Refresh();
        return filled;
    }

    void PaintWater(SlotView view, Stack stack)
    {
        if (view.waterBack == null) return;
        bool skin = IsSkin(stack);
        view.waterBack.gameObject.SetActive(skin);
        if (!skin || view.waterFill == null) return;
        float frac = SkinDrinks(stack) / (float)SkinCapacity;
        view.waterFill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
        view.waterFill.offsetMin = Vector2.zero;
        view.waterFill.offsetMax = Vector2.zero;
    }

    public void Refresh()
    {
        UpdateWeightUi();
        if (packWidget != null) packWidget.RebuildItems();
        foreach (var view in views)
        {
            Stack s = GetSlot(view.area, view.index);
            Paint(view, s);
            PaintWater(view, s);
        }
        HighlightHotbar();
        RefreshHandVisual();
    }

    void RefreshHandVisual()
    {
        if (handRt == null) return;
        YardDurability.PaintBar(handRt, hand != null ? hand.id : null, hand != null ? hand.durability : -1);
        if (hand == null || !defs.ContainsKey(hand.id)) return;
        Def def = defs[hand.id];
        Sprite hdHand = HdIcon(hand.id);
        if (hdHand != null)
        {
            handIcon.sprite = hdHand;
            handIcon.color = Color.white;
            handIcon.preserveAspect = true;
            handMark.text = "";
        }
        else ApplyIcon(handIcon, handMark, def, hand.fill);

        int w, h;
        YardItemShapes.Size(hand.id, handRotated, out w, out h);
        YardTuning.GridInventoryGroup g = GridTuning;
        float pxW = g.ItemPixelWidth(w);
        float pxH = g.ItemPixelHeight(h);
        handRt.sizeDelta = new Vector2(pxW, pxH);
        if (handRotated)
        {
            handIcon.rectTransform.sizeDelta = new Vector2(pxH, pxW);
            handIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }
        else
        {
            handIcon.rectTransform.sizeDelta = new Vector2(pxW, pxH);
            handIcon.rectTransform.localRotation = Quaternion.identity;
        }
        if (hdHand == null) FitCozyIcon(handIcon, CozyIconFor(def, hand.fill));
        else
        {
            int uw, uh;
            YardItemShapes.Size(hand.id, false, out uw, out uh);
            handIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            handIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            handIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            handIcon.rectTransform.anchoredPosition = Vector2.zero;
            handIcon.rectTransform.sizeDelta = new Vector2(g.ItemPixelWidth(uw), g.ItemPixelHeight(uh));
            handIcon.rectTransform.localRotation = handRotated ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
        }

        handName.text = YardDurability.Describe(hand.id, def.name, hand.durability);
        if (handCount != null)
        {
            handCount.text = hand.count.ToString();
            handCount.gameObject.SetActive(hand.count > 1);
        }
    }

    void HighlightHotbar()
    {
        foreach (var view in views)
        {
            if (view.area == "hot")
                PaintSlotFrame(view, false);
        }
    }


    void PaintSlotFrame(SlotView view, bool over)
    {
        if (view == null || view.frame == null) return;
        if (view.area == "hot")
        {
            string hotArt = view.index == selectedHot ? "grid/cell_selected" : (over ? "grid/cell_hover" : "grid/cell_normal");
            if (YardInventoryArt.Apply(view.frame, hotArt, false))
            {
                view.artSlot = "hot";
                return;
            }
            view.frame.color = FrameColor(view.area, view.index, over);
            return;
        }
        if (string.IsNullOrEmpty(view.artSlot))
        {
            view.frame.color = FrameColor(view.area, view.index, over);
            return;
        }
        view.frame.color = Color.white;
        if (view.area == "hot")
        {
            string hotArt = view.index == selectedHot ? "grid/cell_selected" : (over ? "grid/cell_hover" : "grid/cell_normal");
            YardInventoryArt.Apply(view.frame, hotArt, false);
            return;
        }
        string state = over ? "_hover" : "_normal";
        if (over && hand != null)
        {
            // Keep the slot art, and tint it green or red for the held item.
            YardInventoryArt.Apply(view.frame, "equipment/slot_" + view.artSlot + "_hover", false);
            view.frame.color = AcceptsSlot(view.area, hand) ? GridTuning.validHighlightColor : GridTuning.invalidHighlightColor;
            return;
        }
        YardInventoryArt.Apply(view.frame, "equipment/slot_" + view.artSlot + state, false);
    }

    Color FrameColor(string area, int index, bool over)
    {
        if (area == "hot" && index == selectedHot)
            return over ? new Color(0.56f, 0.48f, 0.22f, 1f) : SlotSelected;
        if (over && hand != null && area != "hot")
            return AcceptsSlot(area, hand) ? GridTuning.validHighlightColor : GridTuning.invalidHighlightColor;
        return over ? SlotHover : SlotColor;
    }

    public bool PaintItem(string id, Image icon, Text mark, int fill = -1)
    {
        Def def;
        if (icon == null || !defs.TryGetValue(id, out def)) return false;
        if (mark == null) return false;
        ApplyIcon(icon, mark, def, fill);
        RectTransform rt = icon.rectTransform;
        Sprite cozyPaint = CozyIconFor(def, fill);
        if (def.sprite != null || IsEmptySkin(def, fill))
        {
            rt.anchorMin = new Vector2(0.08f, 0.08f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
        }
        else
        {
            rt.anchorMin = new Vector2(0.18f, 0.18f);
            rt.anchorMax = new Vector2(0.82f, 0.82f);
        }
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        FitCozyIcon(icon, cozyPaint);
        return true;
    }

    static readonly Dictionary<string, Sprite> hdIcons = new Dictionary<string, Sprite>();

    public Sprite HdIcon(string id)
    {
        if (!YardInventoryArt.HdUi || string.IsNullOrEmpty(id)) return null;
        Sprite sprite;
        if (hdIcons.TryGetValue(id, out sprite)) return sprite;
        sprite = Resources.Load<Sprite>("WorldCozy/ItemsHD/" + id);
        hdIcons[id] = sprite;
        return sprite;
    }

    public bool HasHdIcon(string id)
    {
        return HdIcon(id) != null;
    }

    public bool PaintGridIcon(string id, Image icon, Text mark, int fill = -1)
    {
        Def def;
        if (icon == null || !defs.TryGetValue(id, out def)) return false;
        if (mark == null) return false;
        Sprite hd = HdIcon(id);
        if (hd != null)
        {
            icon.sprite = hd;
            icon.color = Color.white;
            icon.preserveAspect = true;
            icon.type = Image.Type.Simple;
            mark.text = "";
            return true;
        }
        ApplyIcon(icon, mark, def, fill);
        return true;
    }

    void Paint(SlotView view, Stack stack)
    {
        bool filled = stack != null && defs.ContainsKey(stack.id);
        YardDurability.PaintBar(view.frame.transform, filled ? stack.id : null, filled ? stack.durability : -1);
        view.icon.gameObject.SetActive(filled);
        view.count.gameObject.SetActive(filled && stack.count > 1);
        if (!filled) return;
        Def def = defs[stack.id];
        Sprite hdEquip = view.area != "hot" ? HdIcon(stack.id) : null;
        if (hdEquip != null)
        {
            view.icon.sprite = hdEquip;
            view.icon.color = Color.white;
            view.icon.preserveAspect = true;
            view.mark.text = "";
        }
        else ApplyIcon(view.icon, view.mark, def, stack.fill);
        RectTransform rt = view.icon.rectTransform;
        Sprite cozyHot = CozyIconFor(def, stack.fill);
        if (def.sprite != null || IsEmptySkin(def, stack.fill))
        {
            rt.anchorMin = new Vector2(0.08f, 0.08f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
        }
        else
        {
            rt.anchorMin = new Vector2(0.18f, 0.18f);
            rt.anchorMax = new Vector2(0.82f, 0.82f);
        }
        if (hdEquip != null)
        {
            rt.anchorMin = new Vector2(0.08f, 0.08f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localRotation = Quaternion.identity;
        }
        else FitCozyIcon(view.icon, cozyHot);
        view.count.text = stack.count.ToString();
        Transform oldDigits = view.frame.transform.Find("Digits");
        if (oldDigits != null) Destroy(oldDigits.gameObject);
        if (filled && stack.count > 1 && view.artSlot != null)
        {
            RectTransform slotRt = view.frame.rectTransform;
            float sw = slotRt.sizeDelta.x;
            float sh = slotRt.sizeDelta.y;
            if (YardInventoryArt.DrawDigits(view.frame.transform, stack.count.ToString(), sw - 3f, sh - GridTuning.digitHeight - 2f, true))
                view.count.gameObject.SetActive(false);
        }
    }

    static bool IsEmptySkin(Def def, int fill)
    {
        return fill == 0 && def.emptySprite != null;
    }


    static void FitCozyIcon(Image icon, Sprite cozyIcon)
    {
        if (icon == null || cozyIcon == null) return;
        RectTransform rt = icon.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(48f, 48f);
    }

    Sprite CozyIconFor(Def def, int fill)
    {
        bool empty = IsEmptySkin(def, fill);
        foreach (var kv in defs)
            if (kv.Value == def) return empty ? YardCozyArt.EmptyIcon(kv.Key) : YardCozyArt.Icon(kv.Key);
        return null;
    }

    void ApplyIcon(Image icon, Text mark, Def def, int fill = -1)
    {
        Sprite sprite = IsEmptySkin(def, fill) ? def.emptySprite : def.sprite;
        Sprite cozyIcon = YardCozyArt.Enabled ? CozyIconFor(def, fill) : null;
        if (cozyIcon != null) sprite = cozyIcon;
        if (sprite != null)
        {
            RectTransform iconRt = icon.rectTransform;
            if (cozyIcon != null)
            {
                // 16x16 icons at an integer 3x scale, centred, so the item keeps its grid shape.
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.sizeDelta = new Vector2(48f, 48f);
            }
            icon.sprite = sprite;
            icon.color = Color.white;
            icon.preserveAspect = true;
            mark.text = "";
            return;
        }
        icon.sprite = null;
        icon.color = def.color;
        icon.preserveAspect = false;
        mark.text = def.mark;
        mark.color = def.kind == "weapon" ? new Color(0.12f, 0.12f, 0.12f) : Ink;
    }

    Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        return image;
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
        text.color = Ink;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}

public class PackSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    public YardPack pack;
    public string area;
    public int index;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pack == null || pack.DropPickerOpen) return;
        if (eventData.button == PointerEventData.InputButton.Right && pack.DropSlotRightClick(area, index)) return;
        if (eventData.button == PointerEventData.InputButton.Right && pack.SalvageSlotRightClick(area, index)) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool wasEmpty = !pack.Holding;
            if (shift) pack.ShiftClick(area, index);
            else pack.Click(area, index);
            pack.BeginDropGesture(wasEmpty);
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
            pack.AltClick(area, index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (pack != null) pack.Hover(area, index, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (pack != null) pack.Hover(area, index, false);
    }
}
