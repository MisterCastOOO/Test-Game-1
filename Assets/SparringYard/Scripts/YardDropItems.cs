using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Dropping from the pack, hotbar, equipment and chest.
// Ctrl + right-click drops an item in its slot. Right-click while holding an item still rotates it.
public partial class YardPack
{
    YardGrid dropGrid;
    YardGridItem dropGridItem;
    string dropArea;
    int dropSlot;
    Stack dropStack;
    bool dropPending;
    bool dropFromCursor;
    int dropAmount;
    int dropOpenedFrame = -1;
    GameObject dropCanvas;
    Text dropAmountText;
    Text dropErrorText;

    Stack dropDragItem;
    Vector2 dropDragStart;
    int dropDragFrame = -1;

    static YardTuning.DropItemsGroup DropT
    {
        get
        {
            YardTuning.DropItemsGroup t = YardTuning.Current.dropItems;
            return t != null ? t : new YardTuning.DropItemsGroup();
        }
    }

    public static int DropConsumedClickFrame = -1;
    public bool DropPickerOpen { get { return dropPending; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDropInput() { DropConsumedClickFrame = -1; }

    // Check before either Update runs so an outside click used for dropping cannot also attack
    // or place the selected hotbar item.
    public static bool DropBlocksWorldClick()
    {
        if (DropConsumedClickFrame == Time.frameCount) return true;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !pack.open) return false;
        if (pack.dropPending) return true;
        return pack.hand != null && pack.OutsideDropWindows(Input.mousePosition);
    }

    public static bool DropModifier
    {
        get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); }
    }

    public void BeginDropGesture(bool wasEmpty)
    {
        if (!open || !wasEmpty || hand == null) return;
        dropDragItem = hand;
        dropDragStart = Input.mousePosition;
        dropDragFrame = Time.frameCount;
    }

    public bool DropGridRightClick(YardGrid grid, IYardGridOwner chest, int x, int y)
    {
        if (dropPending) return true;
        if (!open || hand != null || !DropModifier) return false;
        YardGridItem item = grid.ItemAt(x, y);
        if (item == null) return true;
        ResetDropPicker();
        dropGrid = grid;
        dropGridItem = item;
        dropStack = new Stack { id = item.id, count = item.count, fill = item.fill, durability = item.durability };
        BeginDropRequest();
        return true;
    }

    public bool DropSlotRightClick(string area, int index)
    {
        if (dropPending) return true;
        if (!open || hand != null || !DropModifier) return false;
        Stack item = GetSlot(area, index);
        if (item == null) return true;
        ResetDropPicker();
        dropArea = area;
        dropSlot = index;
        dropStack = item;
        BeginDropRequest();
        return true;
    }

    static bool InsideDropPanel(RectTransform panel, Vector2 screen)
    {
        if (panel == null || !panel.gameObject.activeSelf) return false;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, screen, null, out local)) return false;
        Rect r = panel.rect;
        return local.x >= r.x && local.x <= r.x + r.width && local.y >= r.y && local.y <= r.y + r.height;
    }

    bool OutsideDropWindows(Vector2 screen)
    {
        if (InsideDropPanel(panelRt, screen)) return false;
        foreach (YardChest chest in Object.FindObjectsOfType<YardChest>())
            if (chest.IsOpen && InsideDropPanel(chest.PanelRoot, screen)) return false;
        // Crafting, campfires and other interface windows are not the ground.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
        return true;
    }

    void UpdateDropInput()
    {
        if (dropPending)
        {
            if (Time.frameCount != dropOpenedFrame && Input.GetKeyDown(KeyCode.Escape)) { YardInteract.ConsumeEsc(); CancelDropPicker(); }
            return;
        }
        if (!open)
        {
            dropDragItem = null;
            return;
        }
        if (dropDragItem != null && dropDragItem != hand) dropDragItem = null;
        if (hand == null) return;

        Vector2 mouse = Input.mousePosition;
        bool releasedDrag = false;
        if (dropDragItem != null && Time.frameCount != dropDragFrame)
        {
            if (Input.GetMouseButtonUp(0))
            {
                releasedDrag = Vector2.Distance(mouse, dropDragStart) >= DropT.dragThresholdPixels;
                dropDragItem = null;
            }
            else if (!Input.GetMouseButton(0) && !Input.GetMouseButtonDown(0))
                dropDragItem = null;
        }

        // Also support the existing click-to-pick-up, click-to-place controls.
        bool outsideClick = Time.frameCount != dropDragFrame && Input.GetMouseButtonDown(0);
        if (!(releasedDrag || outsideClick) || !OutsideDropWindows(mouse)) return;

        DropConsumedClickFrame = Time.frameCount;
        ResetDropPicker();

        if (hand.count > 1)
        {
            // Put a stack back in its container while choosing an amount, when possible.
            // Saving during the choice then keeps the stack in its original container.
            if (BindDropToOriginal())
            {
                BeginDropRequest();
                return;
            }
        }
        dropFromCursor = true;
        dropStack = hand;
        BeginDropRequest();
    }

    bool BindDropToOriginal()
    {
        if (hand == null) return false;
        if (originKind == HandOrigin.Grid && originGrid != null)
        {
            int w, h;
            YardItemShapes.Size(hand.id, originRotated, out w, out h);
            YardGridItem bound = null;
            if (originGrid.CanPlace(originX, originY, w, h))
            {
                bound = new YardGridItem
                {
                    id = hand.id, count = hand.count, x = originX, y = originY,
                    rotated = originRotated, fill = hand.fill, durability = hand.durability
                };
                originGrid.Items.Add(bound);
            }
            if (bound == null) return false;
            IYardGridOwner oc = originChest;
            dropGrid = originGrid;
            dropGridItem = bound;
            dropStack = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
            ClearHand();
            RefreshAll(oc);
            return true;
        }
        if (originKind == HandOrigin.Hot && originIndex >= 0 && originIndex < HotCount && hot[originIndex] == null)
        {
            hot[originIndex] = hand;
            dropArea = "hot";
            dropSlot = originIndex;
            dropStack = hand;
            ClearHand();
            Refresh();
            return true;
        }
        if (originKind == HandOrigin.Equip && originEquip != YardEquipSlot.None && GetEquip(originEquip) == null)
        {
            SetEquip(originEquip, hand);
            dropArea = YardItemShapes.SlotKey(originEquip);
            dropSlot = 0;
            dropStack = hand;
            ClearHand();
            Refresh();
            return true;
        }
        return false;
    }

    int PendingDropCount()
    {
        if (dropGridItem != null)
            return dropGrid != null && dropGrid.Items.Contains(dropGridItem) ? dropGridItem.count : 0;
        if (dropStack == null) return 0;
        if (dropFromCursor) return hand == dropStack ? hand.count : 0;
        return GetSlot(dropArea, dropSlot) == dropStack ? dropStack.count : 0;
    }

    void BeginDropRequest()
    {
        int count = PendingDropCount();
        if (count <= 0)
        {
            ResetDropPicker();
            return;
        }
        HideName();
        YardAct.Hide();
        dropAmount = 1;
        if (count == 1)
        {
            CommitDrop(1);
            return;
        }
        dropPending = true;
        dropOpenedFrame = Time.frameCount;
        BuildDropPicker(count);
    }

    void CommitDrop(int amount)
    {
        int available = PendingDropCount();
        if (available <= 0 || dropStack == null)
        {
            ResetDropPicker();
            Refresh();
            return;
        }
        amount = Mathf.Clamp(amount, 1, available);
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null)
        {
            if (dropErrorText != null) dropErrorText.text = "Cannot drop this item right now.";
            else ResetDropPicker();
            return;
        }

        string id = dropGridItem != null ? dropGridItem.id : dropStack.id;
        int fill = dropGridItem != null ? dropGridItem.fill : dropStack.fill;
        int durability = dropGridItem != null ? dropGridItem.durability : dropStack.durability;
        Def def;
        defs.TryGetValue(id, out def);
        Sprite sprite = null;
        Color color = Ink;
        if (def != null)
        {
            sprite = IsEmptySkin(def, fill) ? def.emptySprite : def.sprite;
            color = def.color;
        }
        Vector2 pos = FindDropPosition(player);
        YardTwig.SpawnDropped(pos, id, amount, fill, durability, sprite, color);

        if (dropGridItem != null)
        {
            dropGridItem.count -= amount;
            if (dropGridItem.count <= 0) dropGrid.Remove(dropGridItem);
        }
        else if (dropFromCursor)
        {
            dropStack.count -= amount;
            if (dropStack.count <= 0) ClearHand();
        }
        else
        {
            dropStack.count -= amount;
            if (dropStack.count <= 0) SetSlot(dropArea, dropSlot, null);
        }
        bool returnRemainder = dropFromCursor && hand != null;
        ResetDropPicker();
        if (returnRemainder) ReturnDropCursorSafely();
        RefreshDropViews();
    }

    Vector2 FindDropPosition(TopDownWalker player)
    {
        YardTuning.DropItemsGroup t = DropT;
        float tileSize = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 feet = player.Feet();
        Vector2[] directions =
        {
            new Vector2(0f, -1f), new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f),
            new Vector2(1f, -1f), new Vector2(-1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f)
        };
        Vector2 fallback = feet;
        bool haveFallback = false;
        for (int i = 0; i < directions.Length; i++)
        {
            Vector2 candidate = feet + directions[i].normalized * (tileSize * t.distanceTiles);
            if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(candidate)) continue;
            if (!haveFallback)
            {
                fallback = candidate;
                haveFallback = true;
            }
            bool occupied = false;
            for (int j = 0; j < YardTwig.ActiveDrops.Count; j++)
            {
                YardTwig d = YardTwig.ActiveDrops[j];
                if (d != null && !d.IsCollected && Vector2.Distance(d.GroundPos, candidate) < tileSize * t.separationTiles)
                {
                    occupied = true;
                    break;
                }
            }
            if (!occupied) return candidate;
        }
        return fallback;
    }

    void CancelDropPicker()
    {
        if (dropPending)
        {
            DropConsumedClickFrame = Time.frameCount;
            bool cursor = dropFromCursor;
            ResetDropPicker();
            if (cursor && hand != null)
            {
                ReturnDropCursorSafely();
            }
            RefreshDropViews();
        }
    }

    void ReturnDropCursorSafely()
    {
        if (hand == null) return;
        // The normal return merges or uses existing origin slots. Only call it when a place exists.
        if (OriginAcceptsDropReturn())
        {
            ReturnHeld();
            return;
        }
        if (packGrid.TryAutoPlace(hand.id, hand.count, hand.fill, hand.durability, Stacks(hand.id), StackLimit))
        {
            ClearHand();
            RefreshDropViews();
        }
        // Otherwise leave the item on the cursor rather than losing it.
    }

    bool OriginAcceptsDropReturn()
    {
        if (hand == null) return false;
        if (originKind == HandOrigin.Grid && originGrid != null)
        {
            int w, h;
            YardItemShapes.Size(hand.id, originRotated, out w, out h);
            return originGrid.CanPlace(originX, originY, w, h) ||
                originGrid.CanAutoPlace(hand.id, hand.count, Stacks(hand.id), StackLimit);
        }
        if (originKind == HandOrigin.Hot && originIndex >= 0 && originIndex < HotCount)
            return hot[originIndex] == null ||
                (hot[originIndex].id == hand.id && Stacks(hand.id) && hot[originIndex].count + hand.count <= StackLimit);
        if (originKind == HandOrigin.Equip && originEquip != YardEquipSlot.None)
            return GetEquip(originEquip) == null;
        if (originKind == HandOrigin.LegacyStore && loot != null) return true;
        return false;
    }

    void ResetDropPicker()
    {
        if (dropPending) DropConsumedClickFrame = Time.frameCount;
        dropPending = false;
        dropFromCursor = false;
        dropGrid = null;
        dropGridItem = null;
        dropStack = null;
        dropArea = null;
        dropDragItem = null;
        if (dropCanvas != null)
        {
            dropCanvas.SetActive(false);
            Destroy(dropCanvas);
        }
        dropCanvas = null;
        dropAmountText = null;
        dropErrorText = null;
    }

    void RefreshDropViews()
    {
        Refresh();
        foreach (YardChest chest in Object.FindObjectsOfType<YardChest>()) chest.RefreshGridUi();
    }

    void CheckDropLifecycle()
    {
        if (YardDeath.InDeath)
        {
            dropDragItem = null;
            if (dropPending) ResetDropPicker();
        }
        else if (dropPending && (!open || PendingDropCount() <= 0))
            ResetDropPicker();
    }

    void BuildDropPicker(int count)
    {
        YardTuning.DropItemsGroup t = DropT;
        dropCanvas = new GameObject("DropAmountCanvas");
        dropCanvas.transform.SetParent(transform, false);
        Canvas canvas = dropCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = t.canvasOrder;
        CanvasScaler scaler = dropCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = t.uiScale;
        dropCanvas.AddComponent<GraphicRaycaster>();

        Image shade = NewImage("Blocker", dropCanvas.transform, null);
        shade.color = t.shadeColor;
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = Vector2.zero;
        shade.rectTransform.offsetMax = Vector2.zero;
        shade.raycastTarget = true;

        Image panel = NewImage("DropAmount", shade.transform, null);
        panel.color = t.panelColor;
        RectTransform pr = panel.rectTransform;
        pr.anchorMin = new Vector2(0.5f, 0.5f);
        pr.anchorMax = pr.anchorMin;
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = Vector2.zero;
        pr.sizeDelta = new Vector2(t.panelWidth, t.panelHeight);

        string name = ItemName(dropStack.id);
        DropLabel(panel.transform, "Drop " + (name != null ? name : dropStack.id), t.titleY);
        dropAmountText = DropLabel(panel.transform, "", t.amountY);
        dropErrorText = DropLabel(panel.transform, "", t.errorY);

        DropButton(panel.transform, "-", t.minusX, t.amountY, t.smallButtonWidth, () =>
        {
            dropAmount = Mathf.Max(1, dropAmount - 1);
            UpdateDropAmount();
        });
        DropButton(panel.transform, "+", t.plusX, t.amountY, t.smallButtonWidth, () =>
        {
            dropAmount = Mathf.Min(PendingDropCount(), dropAmount + 1);
            UpdateDropAmount();
        });
        DropButton(panel.transform, "Drop", t.leftActionX, t.actionY, t.actionWidth, () => CommitDrop(dropAmount));
        DropButton(panel.transform, "All", 0f, t.actionY, t.actionWidth, () => CommitDrop(PendingDropCount()));
        DropButton(panel.transform, "Cancel", t.rightActionX, t.actionY, t.actionWidth, CancelDropPicker);
        UpdateDropAmount();
    }

    void UpdateDropAmount()
    {
        if (dropAmountText != null) dropAmountText.text = dropAmount + " / " + PendingDropCount();
    }

    Text DropLabel(Transform parent, string value, float y)
    {
        YardTuning.DropItemsGroup t = DropT;
        Text label = MakeText("Label", parent, value, t.fontSize, TextAnchor.MiddleCenter);
        RectTransform rt = label.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = rt.anchorMin;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(t.panelWidth, t.buttonHeight);
        label.raycastTarget = false;
        return label;
    }

    void DropButton(Transform parent, string label, float x, float y, float width, UnityEngine.Events.UnityAction action)
    {
        YardTuning.DropItemsGroup t = DropT;
        Image image = NewImage(label, parent, null);
        image.color = t.buttonColor;
        RectTransform rt = image.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = rt.anchorMin;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, t.buttonHeight);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() =>
        {
            if (!dropPending) return;
            DropConsumedClickFrame = Time.frameCount;
            action();
        });
        DropLabel(image.transform, label, 0f);
    }
}

public partial class YardTwig
{
    bool droppedByPlayer;
    int droppedCount = 1;
    int droppedFill = -1;
    bool waitForPlayerLeave;
    Vector2 droppedLanding;

    public static void SpawnDropped(Vector2 pos, string id, int count, int fill, int durability, Sprite sprite, Color color)
    {
        YardTuning.DropItemsGroup t = YardTuning.Current.dropItems != null
            ? YardTuning.Current.dropItems : new YardTuning.DropItemsGroup();
        YardSave.DropData data = new YardSave.DropData
        {
            id = id,
            spritePath = "",
            lengthTiles = t.iconLengthTiles,
            x = pos.x,
            y = pos.y,
            count = count,
            hasDurability = true,
            durability = durability,
            droppedByPlayer = true,
            hasDropFill = true,
            dropFill = fill,
            waitForPlayerLeave = true
        };
        YardTwig drop = Restore(data);
        if (drop != null) drop.ApplyDroppedVisual(sprite, color);
    }

    bool RestoreDroppedData(YardSave.DropData data)
    {
        if (!data.droppedByPlayer) return false;
        droppedByPlayer = true;
        droppedCount = Mathf.Max(1, data.count);
        droppedFill = data.hasDropFill ? data.dropFill : -1;
        waitForPlayerLeave = data.waitForPlayerLeave;
        droppedLanding = new Vector2(data.x, data.y);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null)
        {
            Sprite sprite;
            Color color;
            pack.GetDroppedVisual(data.id, droppedFill, out sprite, out color);
            ApplyDroppedVisual(sprite, color);
        }
        return true;
    }

    void ApplyDroppedVisual(Sprite sprite, Color color)
    {
        if (body == null) return;
        if (sprite != null)
        {
            body.sprite = sprite;
            body.color = Color.white;
        }
        else
        {
            YardTuning.DropItemsGroup t = YardTuning.Current.dropItems != null
                ? YardTuning.Current.dropItems : new YardTuning.DropItemsGroup();
            if (droppedPlaceholder == null)
            {
                int size = Mathf.Max(1, t.placeholderPixels);
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                Color[] pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                droppedPlaceholder = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), t.placeholderPixelsPerUnit);
            }
            body.sprite = droppedPlaceholder;
            body.color = color;
        }
        Sprite shown = body.sprite;
        float longest = Mathf.Max(shown.rect.width, shown.rect.height) / Mathf.Max(1f, shown.pixelsPerUnit);
        float scale = (tile * lengthTiles) / Mathf.Max(0.0001f, longest);
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    static Sprite droppedPlaceholder;

    bool DroppedPickupBlocked(float distance)
    {
        if (!droppedByPlayer) return false;
        if (YardDeath.InDeath) return true;
        if (!waitForPlayerLeave) return false;
        if (distance > tile * DropPickupRadius)
        {
            waitForPlayerLeave = false;
            // Pick up on a later approach, through the normal pickup flow.
            return true;
        }
        return true;
    }

    static float DropPickupRadius
    {
        get
        {
            return YardTuning.Current.dropItems != null ? YardTuning.Current.dropItems.pickupRadiusTiles
                : new YardTuning.DropItemsGroup().pickupRadiusTiles;
        }
    }
}

public partial class YardPack
{
    public void GetDroppedVisual(string id, int fill, out Sprite sprite, out Color color)
    {
        sprite = null;
        color = Ink;
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def)) return;
        sprite = IsEmptySkin(def, fill) ? def.emptySprite : def.sprite;
        color = def.color;
    }
}
