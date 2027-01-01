using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class YardPack : MonoBehaviour
{
    const int BagCount = 20;
    const int HotCount = 5;
    const float Slot = 70f;
    const float Gap = 8f;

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
    }

    class Stack
    {
        public string id;
        public int count;
        // Drinks left in this one water skin. -1 means "not set yet", which counts as full.
        // Other items ignore it. Water skins do not stack, so each skin keeps its own amount.
        public int fill = -1;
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
    }

    static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
    readonly Stack[] bag = new Stack[BagCount];
    readonly Stack[] hot = new Stack[HotCount];
    Stack weapon;
    Stack armor;
    Stack hand;
    Text tip;

    readonly List<SlotView> views = new List<SlotView>();
    GameObject sheet;
    RectTransform handRt;
    Image handIcon;
    Text handMark;
    Text handName;
    Text handCount;
    Font font;
    bool open;
    bool dragging;
    string originArea;
    int originIndex;
    bool fromChest;
    int chestIndex;
    RectTransform panelRt;

    public bool IsOpen { get { return open; } }

    public RectTransform PanelRoot { get { return panelRt; } }

    public void SetOpen(bool value)
    {
        if (hand != null) ReturnHeld();
        open = value;
        if (sheet != null) sheet.SetActive(open);
        HideName();
        Refresh();
    }

    public void ShiftClick(string area, int index)
    {
        if (hand != null) return;
        if (area != "bag" && area != "hot") return;
        Stack slot = Get(area, index);
        if (slot == null) return;
        YardCamp camp = YardCamp.Opened();
        if (camp != null && camp.AcceptShift(slot.id, slot.count))
        {
            Set(area, index, null);
            Refresh();
            return;
        }
        if (!MoveToTop(slot.id, slot.count, area, index, slot.fill)) return;
        Set(area, index, null);
        Refresh();
    }

    public void ShiftFromChest(int index)
    {
        if (hand != null) return;
        YardChest chest = Object.FindObjectOfType<YardChest>();
        string id;
        int count;
        int fill;
        if (chest == null || !chest.Peek(index, out id, out count)) return;
        if (!CanMoveToTop(id, count, null, -1)) return;
        if (!chest.Lift(index, out id, out count, out fill)) return;
        if (!MoveToTop(id, count, null, -1, fill)) chest.Restore(index, id, count, fill);
        Refresh();
    }

    public void Click(string area, int index)
    {
        if (hand == null) TakeAll(area, index);
        else DropOnPack(area, index);
        Refresh();
    }

    public void AltClick(string area, int index)
    {
        if (CanTakeAnother(area, index)) TakeOne(area, index);
        else PlaceOneOn(area, index);
        Refresh();
    }

    public void ClickChest(int index)
    {
        if (hand == null) TakeAllChest(index);
        else
        {
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null) DropOnChest(chest, index);
        }
        Refresh();
    }

    public void AltClickChest(int index)
    {
        YardChest chest = Object.FindObjectOfType<YardChest>();
        if (chest == null) return;
        if (CanTakeAnotherChest(chest, index)) TakeOneChest(chest, index);
        else PlaceOneChest(chest, index);
        Refresh();
    }

    void TakeAll(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return;
        hand = slot;
        originArea = area;
        originIndex = index;
        fromChest = false;
        dragging = true;
        Set(area, index, null);
    }

    void TakeAllChest(int index)
    {
        YardChest chest = Object.FindObjectOfType<YardChest>();
        string id;
        int count;
        int fill;
        if (chest == null || !chest.Lift(index, out id, out count, out fill)) return;
        hand = new Stack { id = id, count = count, fill = fill };
        fromChest = true;
        chestIndex = index;
        dragging = true;
    }

    bool CanTakeAnother(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return false;
        if (hand == null) return true;
        if (fromChest || area != originArea || index != originIndex) return false;
        return hand.id == slot.id;
    }

    bool CanTakeAnotherChest(YardChest chest, int index)
    {
        string id;
        int count;
        if (!chest.Peek(index, out id, out count)) return false;
        if (hand == null) return true;
        if (!fromChest || index != chestIndex) return false;
        return hand.id == id;
    }

    void TakeOne(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return;
        if (hand != null && hand.id != slot.id) return;
        if (hand == null)
        {
            hand = new Stack { id = slot.id, count = 0, fill = slot.fill };
            originArea = area;
            originIndex = index;
            fromChest = false;
            dragging = true;
        }
        hand.count++;
        slot.count--;
        if (slot.count <= 0) Set(area, index, null);
    }

    void TakeOneChest(YardChest chest, int index)
    {
        string id;
        int fill;
        if (!chest.LiftOne(index, out id, out fill)) return;
        if (hand != null && hand.id != id)
        {
            chest.Restore(index, id, 1, fill);
            return;
        }
        if (hand == null)
        {
            hand = new Stack { id = id, count = 0, fill = fill };
            fromChest = true;
            chestIndex = index;
            dragging = true;
        }
        hand.count++;
    }

    void PlaceOneOn(string area, int index)
    {
        if (hand == null || !TryPlaceOne(area, index)) return;
        hand.count--;
        if (hand.count <= 0) ClearHand();
    }

    void PlaceOneChest(YardChest chest, int index)
    {
        if (hand == null || !chest.PlaceOne(index, hand.id, hand.fill)) return;
        hand.count--;
        if (hand.count <= 0) ClearHand();
    }

    public string SelectedItemId()
    {
        if (selectedHot < 0 || selectedHot >= hot.Length) return null;
        Stack slot = hot[selectedHot];
        return slot == null ? null : slot.id;
    }

    public bool UseSelected()
    {
        if (hand != null) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || !defs.ContainsKey(slot.id)) return true;
        Def def = defs[slot.id];
        if (def.usable) return !ConsumeSelected();
        return def.kind == "weapon";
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
            // The skin is reusable: a drink uses one of its drinks and the skin stays.
            if (SkinDrinks(slot) <= 0) return false;
            if (player == null || !player.Drink(def.drink)) return false;
            slot.fill = SkinDrinks(slot) - 1;
            Refresh();
            return true;
        }
        else if (def.kind == "food")
        {
            if (player == null || !player.Eat(def.food)) return false;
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

    static readonly Color SlotColor = new Color(0.227f, 0.227f, 0.227f, 1f);
    static readonly Color SlotHover = new Color(0.32f, 0.33f, 0.30f, 1f);
    static readonly Color SlotSelected = new Color(0.46f, 0.40f, 0.18f, 1f);
    static readonly Color Ink = new Color(0.96f, 0.94f, 0.88f, 1f);
    int selectedHot;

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
        defs["skin"] = new Def { name = "Water skin", kind = "water", drink = YardTuning.Current.consumables.waterSkinThirst, color = new Color(0.23f, 0.48f, 0.72f), mark = "W", stack = false, usable = true };
        defs["bread"] = new Def { name = "Bread", kind = "food", food = YardTuning.Current.consumables.breadHunger, color = new Color(0.72f, 0.48f, 0.22f), mark = "B", stack = true, usable = true };
        defs["twig"] = new Def { name = "Twig", kind = "material", color = new Color(0.55f, 0.36f, 0.18f), mark = "l", stack = true };
        defs["log"] = new Def { name = "Log", kind = "material", color = new Color(0.45f, 0.28f, 0.14f), mark = "L", stack = true };
        defs["thatch"] = new Def { name = "Thatch", kind = "material", color = new Color(0.72f, 0.62f, 0.28f), mark = "h", stack = true };
        defs["flint"] = new Def { name = "Flint", kind = "material", color = new Color(0.35f, 0.36f, 0.38f), mark = "f", stack = true };
        defs["starter"] = new Def { name = "Fire starter", kind = "tool", color = new Color(0.85f, 0.55f, 0.22f), mark = "F", stack = true };
        defs["camp"] = new Def { name = "Campfire", kind = "place", color = new Color(0.55f, 0.32f, 0.16f), mark = "C", stack = true };
        defs["tonic"].sprite = Resources.Load<Sprite>("Items/HealthPotion");
        defs["stone"].sprite = Resources.Load<Sprite>("Items/Stone");
        defs["axe"].sprite = Resources.Load<Sprite>("Items/Axe");
        defs["pick"].sprite = Resources.Load<Sprite>("Items/Pickaxe");
        defs["skin"].sprite = Resources.Load<Sprite>("Items/WaterSkin");
        defs["skin"].emptySprite = Resources.Load<Sprite>("Items/WaterSkinEmpty");
        defs["bread"].sprite = Resources.Load<Sprite>("Items/Bread");
        defs["twig"].sprite = Resources.Load<Sprite>("Items/Twig");
        defs["log"].sprite = Resources.Load<Sprite>("Items/Log");
        defs["thatch"].sprite = Resources.Load<Sprite>("Items/Thatch");
        defs["flint"].sprite = Resources.Load<Sprite>("Items/Flint");
        defs["starter"].sprite = Resources.Load<Sprite>("Items/Starter");
        defs["camp"].sprite = Resources.Load<Sprite>("World/CampFresh");
    }

    void Start()
    {
        armor = new Stack { id = "mail", count = 1 };
        hot[0] = new Stack { id = "tonic", count = 3 };
        bag[0] = new Stack { id = "tonic", count = 1 };

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("PackCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        BuildPack(canvasGo.transform);
        BuildHand(canvasGo.transform);
        sheet.SetActive(false);
        Refresh();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            YardCamp fire = YardCamp.Opened();
            if (fire != null)
            {
                fire.Close();
                return;
            }
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null && chest.IsOpen)
            {
                chest.CloseFromKey();
                return;
            }
            SetOpen(!open);
        }
        for (int i = 0; i < HotCount; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                if (selectedHot == i) ConsumeSelected();
                else selectedHot = i;
                Refresh();
            }
        }
        if (handRt != null)
        {
            bool show = hand != null;
            handRt.gameObject.SetActive(show);
            if (show)
            {
                RectTransform canvasRt = handRt.parent as RectTransform;
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Input.mousePosition, null, out local);
                handRt.anchoredPosition = local + new Vector2(18f, -18f);
            }
        }
    }

    void BuildPack(Transform canvas)
    {
        const float pad = 16f;
        const float equipW = 110f;
        const float gapCol = 16f;
        float gridW = HotCount * Slot + (HotCount - 1) * Gap;
        float gridH = 4 * Slot + 3 * Gap;
        float width = pad + equipW + gapCol + gridW + pad;
        float height = 12f + Slot + 26f + gridH + 36f;

        var rootGo = new GameObject("PackRoot");
        rootGo.transform.SetParent(canvas, false);
        var rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.anchoredPosition = new Vector2(28f, -24f);
        rootRt.sizeDelta = new Vector2(width, height);
        panelRt = rootRt;

        var backdrop = NewImage("Pack", rootGo.transform, null);
        var brt = backdrop.rectTransform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;
        backdrop.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        var rim = backdrop.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);
        sheet = backdrop.gameObject;

        float gridLeft = pad;
        float hotY = height - 12f - Slot * 0.5f;
        for (int i = 0; i < HotCount; i++)
        {
            float x = gridLeft + i * (Slot + Gap) + Slot * 0.5f;
            SlotView view = MakeSlot(rootGo.transform, "hot", i, new Vector2(x, hotY));
            Text key = MakeText("Key", view.frame.transform, (i + 1).ToString(), 16, TextAnchor.UpperLeft);
            var krt = key.rectTransform;
            krt.anchorMin = Vector2.zero;
            krt.anchorMax = Vector2.one;
            krt.offsetMin = new Vector2(4f, 0f);
            krt.offsetMax = new Vector2(0f, -2f);
            key.color = new Color(1f, 1f, 1f, 0.55f);
            key.raycastTarget = false;
        }

        Text title = MakeText("Title", backdrop.transform, "PACK", 28, TextAnchor.MiddleLeft);
        title.rectTransform.anchorMin = new Vector2(0f, 0f);
        title.rectTransform.anchorMax = new Vector2(0f, 0f);
        title.rectTransform.pivot = new Vector2(0f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(pad + gridW + gapCol, hotY);
        title.rectTransform.sizeDelta = new Vector2(equipW, 34f);
        title.raycastTarget = false;

        Text hint = MakeText("Hint", backdrop.transform, "1-5 selects a slot    Left click uses it", 16, TextAnchor.LowerLeft);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(pad, 8f);
        hint.rectTransform.sizeDelta = new Vector2(-pad * 2f, 24f);
        hint.color = new Color(0.75f, 0.74f, 0.66f, 1f);
        hint.raycastTarget = false;

        float equipX = pad + gridW + gapCol + equipW * 0.5f;
        float bagTop = hotY - Slot * 0.5f - 26f - Slot * 0.5f;
        MakeEquip(backdrop.transform, "ARMOR", "armor", new Vector2(equipX, bagTop));

        int n = 0;
        for (int row = 0; row < 4; row++)
        {
            for (int col = 0; col < HotCount; col++)
            {
                float x = gridLeft + col * (Slot + Gap) + Slot * 0.5f;
                float y = bagTop - row * (Slot + Gap);
                MakeSlot(backdrop.transform, "bag", n, new Vector2(x, y));
                n++;
            }
        }
    }

    void MakeEquip(Transform parent, string label, string area, Vector2 center)
    {
        Text text = MakeText(label, parent, label, 16, TextAnchor.LowerCenter);
        text.rectTransform.anchorMin = new Vector2(0f, 0f);
        text.rectTransform.anchorMax = new Vector2(0f, 0f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.anchoredPosition = new Vector2(center.x, center.y + Slot * 0.5f + 2f);
        text.rectTransform.sizeDelta = new Vector2(100f, 20f);
        text.raycastTarget = false;
        MakeSlot(parent, area, 0, center);
    }

    SlotView MakeSlot(Transform parent, string area, int index, Vector2 center)
    {
        var frame = NewImage(area + index, parent, null);
        var rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        rt.sizeDelta = new Vector2(Slot, Slot);
        frame.color = SlotColor;
        var click = frame.gameObject.AddComponent<PackSlot>();
        click.pack = this;
        click.area = area;
        click.index = index;

        var icon = NewImage("Icon", frame.transform, null);
        icon.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
        icon.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
        icon.rectTransform.offsetMin = Vector2.zero;
        icon.rectTransform.offsetMax = Vector2.zero;
        icon.raycastTarget = false;

        Text mark = MakeText("Mark", icon.transform, "", 28, TextAnchor.MiddleCenter);
        mark.rectTransform.anchorMin = Vector2.zero;
        mark.rectTransform.anchorMax = Vector2.one;
        mark.rectTransform.offsetMin = Vector2.zero;
        mark.rectTransform.offsetMax = Vector2.zero;
        mark.raycastTarget = false;

        Text count = MakeText("Count", frame.transform, "", 16, TextAnchor.LowerRight);
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = new Vector2(0f, 2f);
        count.rectTransform.offsetMax = new Vector2(-4f, 0f);
        count.raycastTarget = false;

        // Small blue water bar along the bottom of the slot, shown only for a water skin.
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
        handIcon = NewImage("Hand", canvas, null);
        handRt = handIcon.rectTransform;
        handRt.anchorMin = new Vector2(0.5f, 0.5f);
        handRt.anchorMax = new Vector2(0.5f, 0.5f);
        handRt.pivot = new Vector2(0f, 1f);
        handRt.sizeDelta = new Vector2(36f, 36f);
        handIcon.raycastTarget = false;
        handMark = MakeText("Mark", handIcon.transform, "", 20, TextAnchor.MiddleCenter);
        handMark.rectTransform.anchorMin = Vector2.zero;
        handMark.rectTransform.anchorMax = Vector2.one;
        handMark.rectTransform.offsetMin = Vector2.zero;
        handMark.rectTransform.offsetMax = Vector2.zero;
        handMark.raycastTarget = false;
        handName = MakeText("Name", handIcon.transform, "", 16, TextAnchor.MiddleLeft);
        handName.rectTransform.anchorMin = new Vector2(1f, 0.5f);
        handName.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        handName.rectTransform.pivot = new Vector2(0f, 0.5f);
        handName.rectTransform.anchoredPosition = new Vector2(6f, 0f);
        handName.rectTransform.sizeDelta = new Vector2(160f, 24f);
        handName.alignment = TextAnchor.MiddleLeft;
        handName.raycastTarget = false;
        handCount = MakeText("Count", handIcon.transform, "", 16, TextAnchor.LowerRight);
        handCount.rectTransform.anchorMin = Vector2.zero;
        handCount.rectTransform.anchorMax = Vector2.one;
        handCount.rectTransform.offsetMin = new Vector2(0f, -2f);
        handCount.rectTransform.offsetMax = new Vector2(4f, 0f);
        handCount.raycastTarget = false;
        tip = MakeText("Tip", canvas, "", 18, TextAnchor.MiddleLeft);
        tip.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        tip.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        tip.rectTransform.pivot = new Vector2(0f, 0f);
        tip.rectTransform.sizeDelta = new Vector2(220f, 24f);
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
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, slot.position);
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out local);
        tip.text = itemName;
        tip.rectTransform.anchoredPosition = local + new Vector2(slot.rect.width * 0.5f + 8f, 0f);
        tip.gameObject.SetActive(true);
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
            view.frame.color = FrameColor(area, index, over);
            slot = view.frame.rectTransform;
        }
        if (!over || slot == null)
        {
            HideName();
            return;
        }
        Stack held = Get(area, index);
        ShowName(held == null ? null : ItemName(held.id), slot);
    }

    void CancelDrag()
    {
        if (dragging) ReturnHeld();
    }

    bool TryPlaceOne(string area, int index)
    {
        if (hand == null || !Accepts(area, hand)) return false;
        Stack slot = Get(area, index);
        if (slot == null)
        {
            Set(area, index, new Stack { id = hand.id, count = 1, fill = hand.fill });
            return true;
        }
        if (slot.id == hand.id && defs[hand.id].stack)
        {
            slot.count++;
            return true;
        }
        return false;
    }

    void DropOnPack(string area, int index)
    {
        if (!fromChest && area == originArea && index == originIndex)
        {
            ReturnHeld();
            return;
        }
        if (!Accepts(area, hand))
        {
            ReturnHeld();
            return;
        }
        Stack slot = Get(area, index);
        if (slot == null)
        {
            Set(area, index, hand);
            ClearHand();
            return;
        }
        if (slot.id == hand.id && defs[hand.id].stack)
        {
            slot.count += hand.count;
            ClearHand();
            return;
        }
        Stack displaced = slot;
        Set(area, index, hand);
        if (fromChest)
        {
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null) chest.Restore(chestIndex, displaced.id, displaced.count, displaced.fill);
        }
        else Set(originArea, originIndex, displaced);
        ClearHand();
    }

    void DropOnChest(YardChest chest, int index)
    {
        string displacedId;
        int displacedCount;
        int displacedFill;
        if (chest == null || hand == null || !chest.Place(index, hand.id, hand.count, hand.fill, out displacedId, out displacedCount, out displacedFill))
        {
            ReturnHeld();
            return;
        }
        if (!string.IsNullOrEmpty(displacedId))
        {
            if (fromChest) chest.Restore(chestIndex, displacedId, displacedCount, displacedFill);
            else Set(originArea, originIndex, new Stack { id = displacedId, count = displacedCount, fill = displacedFill });
        }
        ClearHand();
    }

    void ReturnHeld()
    {
        if (hand == null)
        {
            dragging = false;
            fromChest = false;
            return;
        }
        if (fromChest)
        {
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null) chest.Restore(chestIndex, hand.id, hand.count, hand.fill);
            else Give(hand.id, hand.count, hand.fill);
        }
        else
        {
            if (originIndex < 0)
            {
                if (Give(hand.id, hand.count, hand.fill)) ClearHand();
                return;
            }
            Stack occupied = Get(originArea, originIndex);
            if (occupied == null) Set(originArea, originIndex, hand);
            else if (occupied.id == hand.id && defs[hand.id].stack) occupied.count += hand.count;
            else Give(hand.id, hand.count, hand.fill);
        }
        ClearHand();
    }

    bool CanMoveToTop(string id, int count, string skipArea, int skipIndex)
    {
        int hotIndex;
        int bagIndex;
        bool merge;
        return FindTop(id, skipArea, skipIndex, out hotIndex, out bagIndex, out merge);
    }

    bool MoveToTop(string id, int count, string skipArea, int skipIndex, int fill = -1)
    {
        int hotIndex;
        int bagIndex;
        bool merge;
        if (!FindTop(id, skipArea, skipIndex, out hotIndex, out bagIndex, out merge)) return false;
        if (merge)
        {
            if (hotIndex >= 0) hot[hotIndex].count += count;
            else bag[bagIndex].count += count;
            return true;
        }
        Stack made = new Stack { id = id, count = count, fill = fill };
        if (hotIndex >= 0) hot[hotIndex] = made;
        else bag[bagIndex] = made;
        return true;
    }

    bool FindTop(string id, string skipArea, int skipIndex, out int hotIndex, out int bagIndex, out bool merge)
    {
        hotIndex = -1;
        bagIndex = -1;
        merge = false;
        int limit = RankOf(skipArea, skipIndex);
        bool stackable = defs.ContainsKey(id) && defs[id].stack;
        for (int i = 0; i < hot.Length; i++)
        {
            if (RankOf("hot", i) >= limit) break;
            if (stackable && hot[i] != null && hot[i].id == id)
            {
                hotIndex = i;
                merge = true;
                return true;
            }
            if (hot[i] == null)
            {
                hotIndex = i;
                return true;
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (RankOf("bag", i) >= limit) break;
            if (stackable && bag[i] != null && bag[i].id == id)
            {
                bagIndex = i;
                merge = true;
                return true;
            }
            if (bag[i] == null)
            {
                bagIndex = i;
                return true;
            }
        }
        return false;
    }

    int RankOf(string area, int index)
    {
        if (area == "hot") return index;
        if (area == "bag") return hot.Length + index;
        return int.MaxValue;
    }

    void ClearHand()
    {
        hand = null;
        dragging = false;
        fromChest = false;
    }

    public bool Holding { get { return hand != null; } }
    public string HeldId { get { return hand == null ? null : hand.id; } }
    public int HeldCount { get { return hand == null ? 0 : hand.count; } }

    public void SetHeld(string id, int count)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return;
        hand = new Stack { id = id, count = count };
        dragging = true;
        fromChest = false;
        originArea = "bag";
        originIndex = -1;
        Refresh();
    }

    public void ClearHeld()
    {
        ClearHand();
        Refresh();
    }

    public int Count(string id)
    {
        int n = 0;
        for (int i = 0; i < bag.Length; i++)
            if (bag[i] != null && bag[i].id == id) n += bag[i].count;
        for (int i = 0; i < hot.Length; i++)
            if (hot[i] != null && hot[i].id == id) n += hot[i].count;
        return n;
    }

    public bool Consume(string id, int count)
    {
        if (count <= 0) return true;
        if (Count(id) < count) return false;
        int left = Drain(bag, id, count);
        left = Drain(hot, id, left);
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
        return def.sprite;
    }

    public bool Give(string id, int count, int fill = -1)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return false;
        Def def = defs[id];
        if (def.stack)
        {
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].id == id)
                {
                    bag[i].count += count;
                    Refresh();
                    return true;
                }
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (bag[i] == null)
            {
                bag[i] = new Stack { id = id, count = count, fill = fill };
                Refresh();
                return true;
            }
        }
        return false;
    }

    void Use(string area, int index)
    {
        if (hand != null) return;
        Stack slot = Get(area, index);
        if (slot == null || !defs.ContainsKey(slot.id)) return;
        Def def = defs[slot.id];
        if (def.kind == "potion")
        {
            TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
            if (player == null || !player.Heal(def.heal)) return;
            slot.count--;
            if (slot.count <= 0) Set(area, index, null);
            Refresh();
            return;
        }
        if (def.kind != "weapon" && def.kind != "armor") return;
        if (area == def.kind) return;
        Stack worn = Get(def.kind, 0);
        if (worn != null && !Accepts(area, worn)) return;
        Set(def.kind, 0, slot);
        Set(area, index, worn);
    }

    bool Accepts(string area, Stack stack)
    {
        if (stack == null || !defs.ContainsKey(stack.id)) return false;
        if (area == "bag" || area == "hot") return true;
        return defs[stack.id].kind == area;
    }

    Stack Get(string area, int index)
    {
        if (area == "bag") return bag[index];
        if (area == "hot") return hot[index];
        if (area == "weapon") return weapon;
        return armor;
    }

    void Set(string area, int index, Stack stack)
    {
        if (area == "bag") bag[index] = stack;
        else if (area == "hot") hot[index] = stack;
        else if (area == "weapon") weapon = stack;
        else if (area == "armor") armor = stack;
    }

    // Drinks a full water skin holds.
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

    static bool IsSkin(Stack stack)
    {
        return stack != null && stack.id == "skin";
    }

    // True if the pack, hotbar, or cursor holds at least one water skin.
    public bool HasWaterSkin()
    {
        if (IsSkin(hand)) return true;
        for (int i = 0; i < bag.Length; i++) if (IsSkin(bag[i])) return true;
        for (int i = 0; i < hot.Length; i++) if (IsSkin(hot[i])) return true;
        return false;
    }

    // True if the pack, hotbar, or cursor holds a water skin that is not full.
    public bool HasRefillableWaterSkin()
    {
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) return true;
        for (int i = 0; i < bag.Length; i++)
            if (IsSkin(bag[i]) && SkinDrinks(bag[i]) < SkinCapacity) return true;
        for (int i = 0; i < hot.Length; i++)
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) < SkinCapacity) return true;
        return false;
    }

    // Fills every water skin in the pack, hotbar, and on the cursor. Returns how many were not full.
    public int RefillWaterSkins()
    {
        int filled = 0;
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) { hand.fill = SkinCapacity; filled++; }
        for (int i = 0; i < bag.Length; i++)
            if (IsSkin(bag[i]) && SkinDrinks(bag[i]) < SkinCapacity) { bag[i].fill = SkinCapacity; filled++; }
        for (int i = 0; i < hot.Length; i++)
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) < SkinCapacity) { hot[i].fill = SkinCapacity; filled++; }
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

    void Refresh()
    {
        foreach (var view in views)
        {
            Paint(view, Get(view.area, view.index));
            PaintWater(view, Get(view.area, view.index));
        }
        HighlightHotbar();
        if (hand == null || !defs.ContainsKey(hand.id)) return;
        Def def = defs[hand.id];
        ApplyIcon(handIcon, handMark, def, hand.fill);
        handRt.sizeDelta = handIcon.sprite != null ? new Vector2(48f, 48f) : new Vector2(36f, 36f);
        handName.text = def.name;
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
                view.frame.color = FrameColor("hot", view.index, false);
        }
    }

    Color FrameColor(string area, int index, bool over)
    {
        if (area == "hot" && index == selectedHot)
            return over ? new Color(0.56f, 0.48f, 0.22f, 1f) : SlotSelected;
        return over ? SlotHover : SlotColor;
    }

    public bool PaintItem(string id, Image icon, Text mark, int fill = -1)
    {
        Def def;
        if (icon == null || !defs.TryGetValue(id, out def)) return false;
        if (mark == null) return false;
        ApplyIcon(icon, mark, def, fill);
        RectTransform rt = icon.rectTransform;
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
        return true;
    }

    void Paint(SlotView view, Stack stack)
    {
        bool filled = stack != null && defs.ContainsKey(stack.id);
        view.icon.gameObject.SetActive(filled);
        view.count.gameObject.SetActive(filled && stack.count > 1);
        if (!filled) return;
        Def def = defs[stack.id];
        ApplyIcon(view.icon, view.mark, def, stack.fill);
        RectTransform rt = view.icon.rectTransform;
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
        view.count.text = stack.count.ToString();
    }

    // True when an empty water skin has its own icon. If that icon failed to load, the normal one is used.
    static bool IsEmptySkin(Def def, int fill)
    {
        return fill == 0 && def.emptySprite != null;
    }

    void ApplyIcon(Image icon, Text mark, Def def, int fill = -1)
    {
        Sprite sprite = IsEmptySkin(def, fill) ? def.emptySprite : def.sprite;
        if (sprite != null)
        {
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
        if (pack == null) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool pocket = area == "bag" || area == "hot";
            if (shift && pocket) pack.ShiftClick(area, index);
            else pack.Click(area, index);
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
