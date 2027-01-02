using System.Collections.Generic;
using UnityEngine;

// The visible hotbar is only a view of row 0 of the player's backpack.
public partial class YardPack
{
    class HotbarView : IEnumerable<Stack>
    {
        readonly YardPack pack;
        public HotbarView(YardPack pack) { this.pack = pack; }
        public int Length { get { return HotCount; } }
        public Stack this[int index]
        {
            get { return pack.GetHotStack(index); }
            set { pack.PutHotStack(index, value); }
        }
        public IEnumerator<Stack> GetEnumerator()
        {
            for (int i = 0; i < Length; i++) yield return this[i];
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    HotbarView hotView;
    HotbarView hot
    {
        get
        {
            if (hotView == null) hotView = new HotbarView(this);
            return hotView;
        }
    }
    readonly Stack[] hotViews = new Stack[HotCount];
    readonly List<YardGridItem> pendingOverflow = new List<YardGridItem>();

    YardGridItem HotItem(int index)
    {
        if (packGrid == null || index < 0 || index >= HotCount) return null;
        YardGridItem it = packGrid.ItemAt(index, 0);
        return it != null && it.x == index && it.y == 0 ? it : null;
    }

    Stack GetHotStack(int index)
    {
        YardGridItem it = HotItem(index);
        if (it == null) return null;
        Stack cached = hotViews[index];
        if (cached != null && cached.gridItem == it) return cached;
        if (cached != null) cached.Detach();
        cached = new Stack { id = it.id, count = it.count, fill = it.fill, durability = it.durability, rotated = it.rotated };
        cached.gridItem = it;
        cached.gridOwner = this;
        hotViews[index] = cached;
        return cached;
    }

    void DetachHotViews()
    {
        for (int i = 0; i < hotViews.Length; i++)
            if (hotViews[i] != null) hotViews[i].Detach();
    }

    bool HotPlacement(int index, string id, bool preferred, YardGridItem ignore, out bool rotated)
    {
        rotated = preferred;
        if (packGrid == null || string.IsNullOrEmpty(id) || index < 0 || index >= HotCount) return false;
        int w, h;
        YardItemShapes.Size(id, preferred, out w, out h);
        if (packGrid.CanPlace(index, 0, w, h, ignore)) return true;
        if (w == h) return false;
        YardItemShapes.Size(id, !preferred, out w, out h);
        if (!packGrid.CanPlace(index, 0, w, h, ignore)) return false;
        rotated = !preferred;
        return true;
    }

    bool PutHotStack(int index, Stack stack)
    {
        EnsureGrid();
        if (index < 0 || index >= HotCount) return false;
        YardGridItem existing = HotItem(index);
        if (stack == null)
        {
            if (existing != null)
            {
                Stack cached = hotViews[index];
                if (cached != null && cached.gridItem == existing) cached.Detach();
                packGrid.Remove(existing);
            }
            hotViews[index] = null;
            return true;
        }
        if (existing != null && stack.gridItem == existing) return true;

        bool preferred = stack == hand ? handRotated : stack.rotated;
        bool rotated;
        if (!HotPlacement(index, stack.id, preferred, existing, out rotated)) return false;

        var item = new YardGridItem
        {
            id = stack.id, count = stack.count, x = index, y = 0, rotated = rotated,
            fill = stack.fill, durability = stack.durability
        };
        if (existing != null)
        {
            if (hotViews[index] != null) hotViews[index].Detach();
            packGrid.Remove(existing);
        }
        stack.Detach();
        // If this same wrapper was already in another hotbar cell, remove its former item.
        packGrid.Items.Add(item);
        stack.gridItem = item;
        stack.gridOwner = this;
        stack.rotated = rotated;
        hotViews[index] = stack;
        return true;
    }

    void DropHandOnHotbar(int index)
    {
        YardGridItem existing = HotItem(index);
        bool rotated;
        if (existing != null && existing.id == hand.id && Stacks(hand.id))
        {
            int add = Mathf.Min(Mathf.Max(0, StackLimit - existing.count), hand.count);
            existing.count += add;
            hand.count -= add;
            if (hand.count <= 0) ClearHand();
            return;
        }
        if (!HotPlacement(index, hand.id, handRotated, existing, out rotated)) return;

        Stack displaced = existing != null ? CloneStack(hot[index]) : null;
        bool displacedRotated = existing != null && existing.rotated;
        int displacedX = existing != null ? existing.x : index;
        if (existing != null) PutHotStack(index, null);

        Stack incoming = new Stack
        {
            id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability, rotated = rotated
        };
        PutHotStack(index, incoming);
        ClearHand();
        if (displaced != null)
        {
            hand = displaced;
            handRotated = displacedRotated;
            SetGridOrigin(displacedX, 0, displacedRotated);
            dragging = true;
        }
    }

    void SetGridOrigin(int x, int y, bool rotated)
    {
        originKind = HandOrigin.Grid;
        originGrid = packGrid;
        originChest = null;
        originX = x;
        originY = y;
        originRotated = rotated;
        loot = null;
    }

    bool FindLowerOrTop(string id, bool lowerOnly, out int x, out int y, out bool rotated)
    {
        for (int r = lowerOnly ? 1 : 0; r < packGrid.Rows; r++)
        {
            for (int orientation = 0; orientation < 2; orientation++)
            {
                int w, h;
                YardItemShapes.Size(id, orientation == 1, out w, out h);
                if (orientation == 1 && w == h) continue;
                for (int c = 0; c < packGrid.Cols; c++)
                {
                    if (!packGrid.CanPlace(c, r, w, h)) continue;
                    x = c; y = r; rotated = orientation == 1;
                    return true;
                }
            }
        }
        x = y = 0;
        rotated = false;
        return false;
    }

    void AddOverflow(string id, int count, int fill, int durability, bool rotated = false)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return;
        pendingOverflow.Add(new YardGridItem { id = id, count = count, fill = fill, durability = durability, rotated = rotated });
    }

    void RestoreOrOverflow(string id, int count, int fill, int durability, bool stacks, int limit)
    {
        RestoreOrOverflow(id, count, fill, durability);
    }

    void RestoreOrOverflow(string id, int count, int fill, int durability)
    {
        if (!packGrid.TryAutoPlace(id, count, fill, durability, Stacks(id), StackLimit))
            AddOverflow(id, count, fill, durability);
    }

    static YardGridItem SavedItem(YardSave.GridItemData d)
    {
        return new YardGridItem
        {
            id = d.id, count = d.count, x = d.x, y = d.y, rotated = d.rotated,
            fill = d.hasFill ? d.fill : -1, durability = d.hasDurability ? d.durability : -1
        };
    }

    bool ValidSavedItem(string id, int count)
    {
        return !string.IsNullOrEmpty(id) && count > 0 && defs.ContainsKey(id);
    }

    bool PlaceInTopRow(YardGridItem item, int preferred)
    {
        for (int attempt = -1; attempt < HotCount; attempt++)
        {
            int c = attempt < 0 ? preferred : attempt;
            if (c < 0 || c >= HotCount) continue;
            bool rotated;
            if (!HotPlacement(c, item.id, item.rotated, null, out rotated)) continue;
            item.x = c;
            item.y = 0;
            item.rotated = rotated;
            return packGrid.Place(item);
        }
        return false;
    }

    void RestoreGridItems(YardSave.Slot slot)
    {
        var remaining = new List<YardGridItem>();
        if (slot.version >= 4 && slot.hasGridPack)
        {
            if (slot.gridBag != null)
                foreach (YardSave.GridItemData d in slot.gridBag)
                    if (d != null && ValidSavedItem(d.id, d.count)) remaining.Add(SavedItem(d));
        }
        else if (slot.bag != null)
        {
            foreach (YardSave.SlotItem d in slot.bag)
                if (d != null && ValidSavedItem(d.id, d.count))
                    remaining.Add(new YardGridItem
                    {
                        id = d.id, count = d.count, x = -1, y = -1,
                        fill = d.hasFill ? d.fill : -1, durability = d.hasDurability ? d.durability : -1
                    });
        }

        var first = new List<YardGridItem>();
        if (slot.hot != null)
        {
            var savedHot = new List<YardSave.SlotItem>();
            foreach (YardSave.SlotItem d in slot.hot)
                if (d != null && ValidSavedItem(d.id, d.count)) savedHot.Add(d);
            savedHot.Sort((a, b) => a.slot.CompareTo(b.slot));
            foreach (YardSave.SlotItem d in savedHot)
            {
                var item = new YardGridItem
                {
                    id = d.id, count = d.count,
                    fill = d.hasFill ? d.fill : -1, durability = d.hasDurability ? d.durability : -1
                };
                if (!PlaceInTopRow(item, d.slot)) first.Add(item);
            }
        }

        var unplaced = new List<YardGridItem>();
        foreach (YardGridItem item in first)
        {
            int x, y;
            bool rotated;
            if (packGrid.FindSpot(item.id, out x, out y, out rotated))
            {
                item.x = x; item.y = y; item.rotated = rotated;
                packGrid.Place(item);
            }
            else pendingOverflow.Add(item);
        }

        foreach (YardGridItem item in remaining)
        {
            // On migration, put old backpack items below the former hotbar items when possible.
            if (!slot.unifiedHotbar && item.y == 0)
            {
                unplaced.Add(item);
                continue;
            }
            if (!packGrid.Place(item)) unplaced.Add(item);
        }

        foreach (YardGridItem item in unplaced)
        {
            int x, y;
            bool rotated;
            // Keep remaining hotbar cells free while there is room below them.
            if (!slot.unifiedHotbar && FindLowerOrTop(item.id, true, out x, out y, out rotated))
            {
                item.x = x; item.y = y; item.rotated = rotated;
                packGrid.Place(item);
            }
            else if (packGrid.FindSpot(item.id, out x, out y, out rotated))
            {
                item.x = x; item.y = y; item.rotated = rotated;
                packGrid.Place(item);
            }
            else pendingOverflow.Add(item);
        }
    }

    public void QueueLoadedOverflow(string id, int count, int fill, int durability, bool rotated)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return;
        pendingOverflow.Add(new YardGridItem { id = id, count = count, fill = fill, durability = durability, rotated = rotated });
    }

    // Called after the saved world containers    // Called after the saved world containers have been restored.
    public void SpawnLoadedOverflow()
    {
        if (pendingOverflow.Count == 0) return;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Vector2 feet = player != null ? player.Feet() : Vector2.zero;

        // Loose drops preserve each item's fill and durability without capacity limits.
        Vector2 at = player != null ? FindDropPosition(player) : feet;
        foreach (YardGridItem item in pendingOverflow)
        {
            Def def;
            defs.TryGetValue(item.id, out def);
            Sprite sprite = def != null ? (IsEmptySkin(def, item.fill) ? def.emptySprite : def.sprite) : null;
            Color color = def != null ? def.color : Color.white;
            Vector2 candidate = player != null ? FindDropPosition(player) : at;
            YardTwig.SpawnDropped(candidate, item.id, item.count, item.fill, item.durability, sprite, color);
        }
        pendingOverflow.Clear();
    }
}
