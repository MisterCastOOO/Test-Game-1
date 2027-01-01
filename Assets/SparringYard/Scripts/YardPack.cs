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
        public Sprite singleSprite;
        public bool stack;
        public bool usable;
    }

    class Stack
    {
        public string id;
        public int count;
    }

    class SlotView
    {
        public Image frame;
        public Image icon;
        public Text mark;
        public Text count;
        public Text price;
        public string area;
        public int index;
    }

    static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
    readonly Stack[] bag = new Stack[BagCount];
    readonly Stack[] hot = new Stack[HotCount];
    Stack weapon;
    Stack armor;
    Stack hand;
    Text tip;
    Text coinText;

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
    bool fromMerchant;
    int merchantIndex;
    bool showSellPrices;
    int chestIndex;
    RectTransform panelRt;

    public bool IsOpen { get { return open; } }

    public RectTransform PanelRoot { get { return panelRt; } }

    public void SetOpen(bool value)
    {
        if (!value)
        {
            YardMerchant trade = YardMerchant.Opened();
            if (trade != null) trade.NotifyPackClosed();
        }
        if (hand != null) ReturnHeld();
        open = value;
        if (sheet != null) sheet.SetActive(open);
        HideName();
        Refresh();
    }

    public void ShiftClick(string area, int index)
    {
        YardMerchant trade = YardMerchant.Opened();
        if (trade != null && trade.HandlePackClick(area, index, false, true)) return;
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
        if (!MoveToTop(slot.id, slot.count, area, index)) return;
        Set(area, index, null);
        Refresh();
    }

    public void ShiftFromChest(int index)
    {
        if (hand != null) return;
        YardChest chest = Object.FindObjectOfType<YardChest>();
        string id;
        int count;
        if (chest == null || !chest.Peek(index, out id, out count)) return;
        if (!CanMoveToTop(id, count, null, -1)) return;
        if (!chest.Lift(index, out id, out count)) return;
        if (!MoveToTop(id, count, null, -1)) chest.Restore(index, id, count);
        Refresh();
    }

    public void Click(string area, int index)
    {
        YardMerchant trade = YardMerchant.Opened();
        if (trade != null && trade.HandlePackClick(area, index, false, false)) return;
        if (hand == null) TakeAll(area, index);
        else DropOnPack(area, index);
        Refresh();
    }

    public void AltClick(string area, int index)
    {
        YardMerchant trade = YardMerchant.Opened();
        if (trade != null && trade.HandlePackClick(area, index, true, false)) return;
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
        fromMerchant = false;
        dragging = true;
        Set(area, index, null);
    }

    void TakeAllChest(int index)
    {
        YardChest chest = Object.FindObjectOfType<YardChest>();
        string id;
        int count;
        if (chest == null || !chest.Lift(index, out id, out count)) return;
        hand = new Stack { id = id, count = count };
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
            hand = new Stack { id = slot.id, count = 0 };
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
        if (!chest.LiftOne(index, out id)) return;
        if (hand != null && hand.id != id)
        {
            chest.Restore(index, id, 1);
            return;
        }
        if (hand == null)
        {
            hand = new Stack { id = id, count = 0 };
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
        if (hand == null || !chest.PlaceOne(index, hand.id)) return;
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
            if (player == null || !player.Drink(def.drink)) return false;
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
        defs["skin"] = new Def { name = "Water skin", kind = "water", drink = YardTuning.Current.consumables.waterSkinThirst, color = new Color(0.23f, 0.48f, 0.72f), mark = "W", stack = true, usable = true };
        defs["bread"] = new Def { name = "Bread", kind = "food", food = YardTuning.Current.consumables.breadHunger, color = new Color(0.72f, 0.48f, 0.22f), mark = "B", stack = true, usable = true };
        defs["twig"] = new Def { name = "Twig", kind = "material", color = new Color(0.55f, 0.36f, 0.18f), mark = "l", stack = true };
        defs["log"] = new Def { name = "Log", kind = "material", color = new Color(0.45f, 0.28f, 0.14f), mark = "L", stack = true };
        defs["thatch"] = new Def { name = "Thatch", kind = "material", color = new Color(0.72f, 0.62f, 0.28f), mark = "h", stack = true };
        defs["flint"] = new Def { name = "Flint", kind = "material", color = new Color(0.35f, 0.36f, 0.38f), mark = "f", stack = true };
        defs["starter"] = new Def { name = "Fire starter", kind = "tool", color = new Color(0.85f, 0.55f, 0.22f), mark = "F", stack = true };
        defs[CopperId] = new Def { name = "Copper coins", kind = "currency", color = new Color(0.72f, 0.42f, 0.22f), mark = "c", stack = true, usable = false };
        defs[SilverId] = new Def { name = "Silver coins", kind = "currency", color = new Color(0.78f, 0.80f, 0.84f), mark = "s", stack = true, usable = false };
        defs[GoldId] = new Def { name = "Gold coins", kind = "currency", color = new Color(0.95f, 0.76f, 0.20f), mark = "g", stack = true, usable = false };
        defs["camp"] = new Def { name = "Campfire", kind = "place", color = new Color(0.55f, 0.32f, 0.16f), mark = "C", stack = true };
        defs["tonic"].sprite = Resources.Load<Sprite>("Items/HealthPotion");
        defs["stone"].sprite = Resources.Load<Sprite>("Items/Stone");
        defs["axe"].sprite = Resources.Load<Sprite>("Items/Axe");
        defs["pick"].sprite = Resources.Load<Sprite>("Items/Pickaxe");
        defs["skin"].sprite = Resources.Load<Sprite>("Items/WaterSkin");
        defs["bread"].sprite = Resources.Load<Sprite>("Items/Bread");
        defs["twig"].sprite = Resources.Load<Sprite>("Items/Twig");
        defs["log"].sprite = Resources.Load<Sprite>("Items/Log");
        defs["thatch"].sprite = Resources.Load<Sprite>("Items/Thatch");
        defs["flint"].sprite = Resources.Load<Sprite>("Items/Flint");
        defs["starter"].sprite = Resources.Load<Sprite>("Items/Starter");
        defs["camp"].sprite = Resources.Load<Sprite>("World/CampFresh");
        defs[CopperId].sprite = Resources.Load<Sprite>("Items/CoinCopper");
        defs[SilverId].sprite = Resources.Load<Sprite>("Items/CoinSilver");
        defs[GoldId].sprite = Resources.Load<Sprite>("Items/CoinGold");
        defs[CopperId].singleSprite = Resources.Load<Sprite>("Items/CoinCopperSingle");
        defs[SilverId].singleSprite = Resources.Load<Sprite>("Items/CoinSilverSingle");
        defs[GoldId].singleSprite = Resources.Load<Sprite>("Items/CoinGoldSingle");
    }

    void Start()
    {
        armor = new Stack { id = "mail", count = 1 };
        hot[0] = new Stack { id = "tonic", count = 3 };
        bag[0] = new Stack { id = "tonic", count = 1 };
        AddCoins(YardTuning.Current.coins.startingCoins);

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
            YardMerchant merchant = YardMerchant.Opened();
            if (merchant != null)
            {
                merchant.CloseFromKey();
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

        coinText = MakeText("Coins", backdrop.transform, "Coins: 0", 18, TextAnchor.LowerRight);
        coinText.rectTransform.anchorMin = new Vector2(1f, 0f);
        coinText.rectTransform.anchorMax = new Vector2(1f, 0f);
        coinText.rectTransform.pivot = new Vector2(1f, 0f);
        coinText.rectTransform.anchoredPosition = new Vector2(-pad, 8f);
        coinText.rectTransform.sizeDelta = new Vector2(260f, 24f);
        coinText.color = new Color(0.98f, 0.82f, 0.32f, 1f);
        coinText.raycastTarget = false;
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

        Text price = MakeText("Price", frame.transform, "", 14, TextAnchor.UpperRight);
        price.rectTransform.anchorMin = Vector2.zero;
        price.rectTransform.anchorMax = Vector2.one;
        price.rectTransform.offsetMin = new Vector2(0f, 0f);
        price.rectTransform.offsetMax = new Vector2(-4f, -2f);
        price.color = new Color(0.98f, 0.82f, 0.32f, 1f);
        price.raycastTarget = false;
        price.gameObject.SetActive(false);

        var view = new SlotView { frame = frame, icon = icon, mark = mark, count = count, price = price, area = area, index = index };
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
            Set(area, index, new Stack { id = hand.id, count = 1 });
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
            if (chest != null) chest.Restore(chestIndex, displaced.id, displaced.count);
        }
        else Set(originArea, originIndex, displaced);
        ClearHand();
    }

    void DropOnChest(YardChest chest, int index)
    {
        string displacedId;
        int displacedCount;
        if (chest == null || hand == null || !chest.Place(index, hand.id, hand.count, out displacedId, out displacedCount))
        {
            ReturnHeld();
            return;
        }
        if (!string.IsNullOrEmpty(displacedId))
        {
            if (fromChest) chest.Restore(chestIndex, displacedId, displacedCount);
            else Set(originArea, originIndex, new Stack { id = displacedId, count = displacedCount });
        }
        ClearHand();
    }

    void ReturnHeld()
    {
        if (hand == null)
        {
            dragging = false;
            fromChest = false;
            fromMerchant = false;
            return;
        }
        if (fromMerchant)
        {
            ClearHand();
            return;
        }
        if (fromChest)
        {
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null) chest.Restore(chestIndex, hand.id, hand.count);
            else Give(hand.id, hand.count);
        }
        else
        {
            if (originIndex < 0)
            {
                if (Give(hand.id, hand.count)) ClearHand();
                return;
            }
            Stack occupied = Get(originArea, originIndex);
            if (occupied == null) Set(originArea, originIndex, hand);
            else if (occupied.id == hand.id && defs[hand.id].stack) occupied.count += hand.count;
            else Give(hand.id, hand.count);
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

    bool MoveToTop(string id, int count, string skipArea, int skipIndex)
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
        Stack made = new Stack { id = id, count = count };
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
        fromMerchant = false;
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

    public const string CopperId = "copper";
    public const string SilverId = "silver";
    public const string GoldId = "gold";

    public static bool IsCoin(string id)
    {
        return id == CopperId || id == SilverId || id == GoldId;
    }

    // Exchange rates from the tuning table. Kept at 1 or more so the math never divides by zero.
    public static int CopperPerSilver { get { return Mathf.Max(1, YardTuning.Current.coins.copperPerSilver); } }
    public static int SilverPerGold { get { return Mathf.Max(1, YardTuning.Current.coins.silverPerGold); } }
    public static int CopperPerGold { get { return CopperPerSilver * SilverPerGold; } }

    // A copper value written as gold, silver and copper, for example "1g 2s 5c".
    // Parts that are zero are left out. Zero is "0c".
    public static string FormatCopper(int copperValue)
    {
        if (copperValue <= 0) return "0c";
        int gold = copperValue / CopperPerGold;
        int rest = copperValue % CopperPerGold;
        int silver = rest / CopperPerSilver;
        int copper = rest % CopperPerSilver;
        string text = "";
        if (gold > 0) text += gold + "g";
        if (silver > 0) text += (text.Length > 0 ? " " : "") + silver + "s";
        if (copper > 0) text += (text.Length > 0 ? " " : "") + copper + "c";
        return text;
    }

    // The single-coin sprite is used when a stack holds exactly one coin.
    // Stacks of two or more use the pile sprite.
    static Sprite CoinSprite(Def def, int count)
    {
        if (count == 1 && def.singleSprite != null) return def.singleSprite;
        return def.sprite;
    }

    public static Sprite GroundCoinSprite(string id, int count)
    {
        string metal = id == CopperId ? "CoinCopper" : id == SilverId ? "CoinSilver" : id == GoldId ? "CoinGold" : null;
        if (metal == null) return null;
        Sprite sprite = count == 1 ? Resources.Load<Sprite>("Items/" + metal + "Single") : null;
        if (sprite == null) sprite = Resources.Load<Sprite>("Items/" + metal);
        return sprite;
    }

    // True when a coin stack lifted onto the cursor still belongs to the player.
    // Coins lifted from the chest do not.
    bool HandIsPlayers()
    {
        return hand != null && !fromChest && !fromMerchant;
    }

    // Coins of one kind the player carries in the pack and hotbar. Coins lifted from either
    // onto the cursor still belong to the player. Chest coins, including those lifted from
    // the chest, are not counted until they are placed in the pack or hotbar.
    int CarriedCoins(string id)
    {
        long total = Count(id);
        if (HandIsPlayers() && hand.id == id) total += hand.count;
        return total > int.MaxValue ? (int)int.MaxValue : (int)total;
    }

    // Total value, in copper, of the copper, silver and gold coins the player carries.
    public int CountCoins()
    {
        long total = CarriedCoins(CopperId)
            + (long)CarriedCoins(SilverId) * CopperPerSilver
            + (long)CarriedCoins(GoldId) * CopperPerGold;
        return total > int.MaxValue ? (int)int.MaxValue : (int)total;
    }

    static void SplitCopper(int copperValue, out int gold, out int silver, out int copper)
    {
        gold = copperValue / CopperPerGold;
        int rest = copperValue % CopperPerGold;
        silver = rest / CopperPerSilver;
        copper = rest % CopperPerSilver;
    }

    // True when a copper value, given as the fewest coins (gold first), would fit.
    // Does not change the inventory.
    public bool CanAddCoins(int amount)
    {
        if (amount <= 0) return false;
        long total = CountCoins();
        if (hand != null && (fromChest || fromMerchant) && IsCoin(hand.id)) total += hand.count;
        if (total + amount > int.MaxValue) return false;
        Stack[] bagCopy = CopySlots(bag);
        Stack[] hotCopy = CopySlots(hot);
        bool fits = PlaceValue(amount, false);
        RestoreSlots(bagCopy, hotCopy, null, false);
        return fits;
    }

    // Adds a copper value as the fewest coins possible, gold first. All or none.
    public bool AddCoins(int amount)
    {
        if (!CanAddCoins(amount)) return false;
        PlaceValue(amount, false);
        Refresh();
        return true;
    }

    // Pays a copper value from the coins the player has and gives change back automatically.
    // Copper is spent first, then silver, then gold, so large coins are only broken when
    // needed. Change comes back as the fewest coins. Removes everything or nothing: fails
    // if the total value is too low or the change would not fit. Zero succeeds unchanged.
    public bool TryRemoveCoins(int amount)
    {
        if (amount < 0) return false;
        if (amount == 0) return true;
        if (CountCoins() < amount) return false;

        int copper = CarriedCoins(CopperId);
        int silver = CarriedCoins(SilverId);
        int gold = CarriedCoins(GoldId);
        int perSilver = CopperPerSilver;
        int perGold = CopperPerGold;

        int useCopper = Mathf.Min(copper, amount);
        int left = amount - useCopper;
        int useSilver = 0;
        int useGold = 0;
        if (left > 0)
        {
            int silverNeeded = (left + perSilver - 1) / perSilver;
            if (silver >= silverNeeded) useSilver = silverNeeded;
            else
            {
                useSilver = silver;
                int left2 = left - useSilver * perSilver;
                useGold = (left2 + perGold - 1) / perGold;
                if (useGold > gold) return false;
            }
        }
        long paid = useCopper + (long)useSilver * perSilver + (long)useGold * perGold;
        long change = paid - amount;

        Stack[] bagCopy = CopySlots(bag);
        Stack[] hotCopy = CopySlots(hot);
        Stack handCopy = hand == null ? null : new Stack { id = hand.id, count = hand.count };
        bool handWasPlayers = HandIsPlayers();
        bool draggingCopy = dragging;
        bool fromChestCopy = fromChest;
        bool fromMerchantCopy = fromMerchant;

        bool ok = RemoveCoinsOfKind(CopperId, useCopper) && RemoveCoinsOfKind(SilverId, useSilver) && RemoveCoinsOfKind(GoldId, useGold);
        if (ok && change > 0) ok = PlaceValue((int)change, false);
        if (!ok)
        {
            RestoreSlots(bagCopy, hotCopy, handCopy, handWasPlayers || handCopy == null);
            dragging = draggingCopy;
            fromChest = fromChestCopy;
            fromMerchant = fromMerchantCopy;
            return false;
        }
        Refresh();
        return true;
    }

    // Exact coin counts, for putting a payment back the way it was if a trade fails afterwards.
    public int[] CaptureCoinCounts()
    {
        return new int[] { CarriedCoins(CopperId), CarriedCoins(SilverId), CarriedCoins(GoldId) };
    }

    public void RestoreCoinCounts(int[] counts)
    {
        if (counts == null || counts.Length < 3) return;
        RemoveCoinsOfKind(CopperId, CarriedCoins(CopperId));
        RemoveCoinsOfKind(SilverId, CarriedCoins(SilverId));
        RemoveCoinsOfKind(GoldId, CarriedCoins(GoldId));
        PlaceCoins(GoldId, counts[2], true);
        PlaceCoins(SilverId, counts[1], true);
        PlaceCoins(CopperId, counts[0], true);
        Refresh();
    }

    bool RemoveCoinsOfKind(string id, int amount)
    {
        if (amount <= 0) return true;
        int left = Drain(bag, id, amount);
        left = Drain(hot, id, left);
        if (left > 0 && HandIsPlayers() && hand.id == id)
        {
            int take = Mathf.Min(left, hand.count);
            hand.count -= take;
            left -= take;
            if (hand.count <= 0) ClearHand();
        }
        return left == 0;
    }

    // Places a copper value as the fewest coins, gold first.
    bool PlaceValue(int copperValue, bool allowHotbar)
    {
        int gold, silver, copper;
        SplitCopper(copperValue, out gold, out silver, out copper);
        if (!PlaceCoins(GoldId, gold, allowHotbar)) return false;
        if (!PlaceCoins(SilverId, silver, allowHotbar)) return false;
        if (!PlaceCoins(CopperId, copper, allowHotbar)) return false;
        return true;
    }

    // Merges into an existing stack of that coin in the pack, then the hotbar,
    // otherwise uses an empty pack slot (and an empty hotbar slot if allowed).
    bool PlaceCoins(string id, int count, bool allowHotbar)
    {
        if (count <= 0) return true;
        Stack stack = FindCoinStack(id);
        if (stack != null)
        {
            stack.count += count;
            return true;
        }
        int empty = FindEmptyBagSlot();
        if (empty >= 0)
        {
            bag[empty] = new Stack { id = id, count = count };
            return true;
        }
        if (allowHotbar)
        {
            for (int i = 0; i < hot.Length; i++)
            {
                if (hot[i] != null) continue;
                hot[i] = new Stack { id = id, count = count };
                return true;
            }
        }
        return false;
    }

    Stack FindCoinStack(string id)
    {
        for (int i = 0; i < bag.Length; i++)
            if (bag[i] != null && bag[i].id == id) return bag[i];
        for (int i = 0; i < hot.Length; i++)
            if (hot[i] != null && hot[i].id == id) return hot[i];
        return null;
    }

    static Stack[] CopySlots(Stack[] slots)
    {
        var copy = new Stack[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null) copy[i] = new Stack { id = slots[i].id, count = slots[i].count };
        return copy;
    }

    void RestoreSlots(Stack[] bagCopy, Stack[] hotCopy, Stack handCopy, bool restoreHand)
    {
        for (int i = 0; i < bag.Length; i++)
            bag[i] = bagCopy[i] == null ? null : new Stack { id = bagCopy[i].id, count = bagCopy[i].count };
        for (int i = 0; i < hot.Length; i++)
            hot[i] = hotCopy[i] == null ? null : new Stack { id = hotCopy[i].id, count = hotCopy[i].count };
        if (restoreHand)
            hand = handCopy == null ? null : new Stack { id = handCopy.id, count = handCopy.count };
    }

    int FindEmptyBagSlot()
    {
        for (int i = 0; i < bag.Length; i++)
            if (bag[i] == null) return i;
        return -1;
    }

    // Shows the coins actually carried, for example "Coins: 1g 2s 5c".
    void RefreshCoins()
    {
        if (coinText == null) return;
        int gold = CarriedCoins(GoldId);
        int silver = CarriedCoins(SilverId);
        int copper = CarriedCoins(CopperId);
        string text = "";
        if (gold > 0) text += gold + "g";
        if (silver > 0) text += (text.Length > 0 ? " " : "") + silver + "s";
        if (copper > 0 || text.Length == 0) text += (text.Length > 0 ? " " : "") + copper + "c";
        string value = "Coins: " + text;
        if (coinText.text != value) coinText.text = value;
    }


    public bool HasHeldItem { get { return hand != null; } }
    public bool HeldFromMerchant { get { return hand != null && fromMerchant; } }
    public string HeldOriginArea { get { return originArea; } }
    public int HeldOriginIndex { get { return originIndex; } }

    public void RefreshTrade()
    {
        Refresh();
        YardMerchant merchant = YardMerchant.Opened();
        if (merchant != null) merchant.PaintTrade();
    }

    public void SetSellPricesVisible(bool value)
    {
        showSellPrices = value;
        Refresh();
    }

    public bool PeekCarried(string area, int index, out string id, out int count)
    {
        id = null;
        count = 0;
        if (area != "bag" && area != "hot") return false;
        if (index < 0 || (area == "bag" && index >= bag.Length) || (area == "hot" && index >= hot.Length)) return false;
        Stack slot = Get(area, index);
        if (slot == null) return false;
        id = slot.id;
        count = slot.count;
        return true;
    }

    public void HoldFromMerchant(string id, int count, int index)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return;
        hand = new Stack { id = id, count = count };
        fromMerchant = true;
        fromChest = false;
        merchantIndex = index;
        originArea = "merchant";
        originIndex = index;
        dragging = true;
        Refresh();
    }

    public bool CanAddHeldFromMerchant(int index, string id)
    {
        return hand != null && fromMerchant && merchantIndex == index && hand.id == id;
    }

    public void AddHeldFromMerchant(int index)
    {
        if (hand == null || !fromMerchant || merchantIndex != index) return;
        hand.count++;
        Refresh();
    }

    public void ReturnHeldItems()
    {
        ReturnHeld();
        Refresh();
    }

    public bool CanAcceptBought(string area, int index)
    {
        if (hand == null || !fromMerchant) return false;
        if (area != "bag" && area != "hot") return false;
        if (index < 0 || (area == "bag" && index >= bag.Length) || (area == "hot" && index >= hot.Length)) return false;
        Stack slot = Get(area, index);
        if (slot == null) return true;
        return slot.id == hand.id && defs.ContainsKey(hand.id) && defs[hand.id].stack;
    }

    public int PlaceBought(string area, int index, bool one)
    {
        if (!CanAcceptBought(area, index)) return 0;
        int placed = one ? 1 : hand.count;
        if (placed > hand.count) placed = hand.count;
        Stack slot = Get(area, index);
        if (slot == null) Set(area, index, new Stack { id = hand.id, count = placed });
        else slot.count += placed;
        hand.count -= placed;
        if (hand.count <= 0) ClearHand();
        Refresh();
        return placed;
    }

    public bool CanReceive(string id, int count)
    {
        if (count <= 0 || string.IsNullOrEmpty(id) || !defs.ContainsKey(id)) return false;
        return CanMoveToTop(id, count, null, -1);
    }

    public bool ReceiveAtTop(string id, int count)
    {
        if (!CanReceive(id, count)) return false;
        return MoveToTop(id, count, null, -1);
    }

    public void ConsumeHeldTrade(int count)
    {
        if (hand == null || count <= 0) return;
        hand.count -= count;
        if (hand.count <= 0) ClearHand();
        Refresh();
    }

    public bool TakeFromSlot(string area, int index, int count)
    {
        string id;
        int have;
        if (!PeekCarried(area, index, out id, out have) || count <= 0 || have < count) return false;
        Stack slot = Get(area, index);
        slot.count -= count;
        if (slot.count <= 0) Set(area, index, null);
        Refresh();
        return true;
    }

    // Pays the player a copper value from a sale, as the fewest coins, gold first.
    // If the pack has no room, the coins can go into the hotbar slot the goods came from,
    // or any empty hotbar slot. All or none.
    public bool CreditCoins(int amount, string preferArea, int preferIndex)
    {
        if (amount <= 0) return true;
        if (CanAddCoins(amount) && AddCoins(amount)) return true;
        if (!CanAddCoins(amount) && CountCoins() + (long)amount > int.MaxValue) return false;
        Stack[] bagCopy = CopySlots(bag);
        Stack[] hotCopy = CopySlots(hot);
        int gold, silver, copper;
        SplitCopper(amount, out gold, out silver, out copper);
        bool ok = CreditKind(GoldId, gold, preferArea, preferIndex)
            && CreditKind(SilverId, silver, preferArea, preferIndex)
            && CreditKind(CopperId, copper, preferArea, preferIndex);
        if (!ok)
        {
            RestoreSlots(bagCopy, hotCopy, null, false);
            return false;
        }
        Refresh();
        return true;
    }

    bool CreditKind(string id, int count, string preferArea, int preferIndex)
    {
        if (count <= 0) return true;
        if (PlaceCoins(id, count, false)) return true;
        if (preferArea == "hot" && preferIndex >= 0 && preferIndex < hot.Length && hot[preferIndex] == null)
        {
            hot[preferIndex] = new Stack { id = id, count = count };
            return true;
        }
        return PlaceCoins(id, count, true);
    }

    public Sprite ItemSprite(string id)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def)) return null;
        return def.sprite;
    }

    public bool Give(string id, int count)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return false;
        if (IsCoin(id))
        {
            // Picked-up coins keep their kind: 20 copper stay 20 copper.
            if (!PlaceCoins(id, count, false)) return false;
            Refresh();
            return true;
        }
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
                bag[i] = new Stack { id = id, count = count };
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

    void Refresh()
    {
        foreach (var view in views)
            Paint(view, Get(view.area, view.index));
        HighlightHotbar();
        RefreshCoins();
        if (hand == null || !defs.ContainsKey(hand.id)) return;
        Def def = defs[hand.id];
        ApplyIcon(handIcon, handMark, def, hand.count);
        handRt.sizeDelta = def.sprite != null ? new Vector2(48f, 48f) : new Vector2(36f, 36f);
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

    public bool PaintItem(string id, Image icon, Text mark)
    {
        return PaintItem(id, icon, mark, 0);
    }

    // count picks the single-coin sprite when a coin stack holds exactly one coin.
    public bool PaintItem(string id, Image icon, Text mark, int count)
    {
        Def def;
        if (icon == null || !defs.TryGetValue(id, out def)) return false;
        if (mark == null) return false;
        ApplyIcon(icon, mark, def, count);
        RectTransform rt = icon.rectTransform;
        if (def.sprite != null)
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
        if (!filled)
        {
            if (view.price != null) view.price.gameObject.SetActive(false);
            return;
        }
        Def def = defs[stack.id];
        ApplyIcon(view.icon, view.mark, def, stack.count);
        RectTransform rt = view.icon.rectTransform;
        if (def.sprite != null)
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
        if (view.price != null)
        {
            string label = null;
            if (showSellPrices && (view.area == "bag" || view.area == "hot"))
            {
                YardMerchant merchant = YardMerchant.Opened();
                if (merchant != null) label = merchant.SellPriceLabel(stack.id);
            }
            view.price.text = label ?? "";
            view.price.gameObject.SetActive(!string.IsNullOrEmpty(label));
        }
    }

    void ApplyIcon(Image icon, Text mark, Def def, int count)
    {
        Sprite sprite = CoinSprite(def, count);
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
