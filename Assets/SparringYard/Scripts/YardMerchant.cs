using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Test merchant near the starting spot. E opens a trade window beside the pack,
// using the same click, right-click, and shift-click controls as the chest.
[DefaultExecutionOrder(110)]
public class YardMerchant : MonoBehaviour
{
    const int StockSlots = 20;
    const float Slot = 70f;
    const float Gap = 8f;

    static YardMerchant current;

    SpriteRenderer body;
    TopDownWalker player;
    float tile;
    bool open;
    int purse;
    string[] stock = new string[StockSlots];

    GameObject panel;
    Text prompt;
    Text purseText;
    Text message;
    Font font;
    Image[] icons = new Image[StockSlots];
    Text[] marks = new Text[StockSlots];
    Text[] prices = new Text[StockSlots];

    public bool IsOpen { get { return open; } }

    public static YardMerchant Opened()
    {
        return current != null && current.open ? current : null;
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
        if (scene.name != YardSave.YardScene) return;
        if (Object.FindObjectOfType<YardMerchant>() != null) return;
        var go = new GameObject("Merchant");
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<YardMerchant>();
    }

    void Awake()
    {
        current = this;
    }

    void Start()
    {
        body = GetComponent<SpriteRenderer>();
        player = Object.FindObjectOfType<TopDownWalker>();
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector3 origin = player != null ? player.transform.position : Vector3.zero;
        Vector2 offset = YardTuning.Current.merchant.offsetTiles;
        transform.position = origin + new Vector3(offset.x * tile, offset.y * tile, 0f);

        Sprite art = Resources.Load<Sprite>("PeasantIdle/south/frame_000");
        if (art != null)
        {
            body.sprite = art;
            // Visible peasant body is about 127 px tall. Match the player's two-tile height.
            YardFit.FitPixels(transform, transform, 127f, art.pixelsPerUnit);
            body.color = new Color(0.72f, 0.82f, 1f, 1f);
        }
        else
        {
            body.sprite = Fallback();
            transform.localScale = new Vector3(tile * 0.7f, tile * 1.6f, 1f);
        }

        string[] ids = { "bread", "skin", "tonic", "starter", "twig", "thatch" };
        for (int i = 0; i < ids.Length; i++) stock[i] = ids[i];
        purse = Mathf.Max(0, YardTuning.Current.merchant.purse);
        BuildUi();
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        bool near = Near();
        if (Input.GetKeyDown(KeyCode.E) && !YardCamp.ClaimedE)
        {
            YardChest chest = Object.FindObjectOfType<YardChest>();
            bool chestBusy = chest != null && (chest.IsOpen || ChestNear(chest));
            if (open) Close();
            else if (near && !chestBusy) Open();
        }
        if (prompt != null) prompt.gameObject.SetActive(!open && near && !ChestBlocking());
        if (open && panel != null) AlignToPack();
    }

    void LateUpdate()
    {
        if (body == null || player == null) return;
        float foot = body.bounds.min.y;
        bool behind = player.Feet().y >= foot;
        SpriteRenderer playerBody = player.GetComponentInChildren<SpriteRenderer>();
        int playerOrder = playerBody != null ? playerBody.sortingOrder : YardFit.FootOrder(player.Feet().y);
        body.sortingOrder = behind ? playerOrder + 4 : playerOrder - 4;
    }

    bool Near()
    {
        if (player == null) return false;
        float range = Mathf.Max(0.2f, YardTuning.Current.merchant.interactRangeTiles);
        return Vector2.Distance(transform.position, player.transform.position) <= tile * range;
    }

    bool ChestNear(YardChest chest)
    {
        if (chest == null || player == null) return false;
        return Vector2.Distance(chest.transform.position, player.transform.position) <= tile * 1.25f;
    }

    bool ChestBlocking()
    {
        YardChest chest = Object.FindObjectOfType<YardChest>();
        return chest != null && (chest.IsOpen || (ChestNear(chest) && Near()));
    }

    public void Open()
    {
        if (open) return;
        open = true;
        purse = Mathf.Max(0, YardTuning.Current.merchant.purse);
        if (panel != null) panel.SetActive(true);
        SetMessage("");
        Paint();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null)
        {
            pack.SetSellPricesVisible(true);
            if (!pack.IsOpen) pack.SetOpen(true);
        }
        AlignToPack();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        if (panel != null) panel.SetActive(false);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null)
        {
            pack.SetSellPricesVisible(false);
            if (pack.IsOpen) pack.SetOpen(false);
        }
    }

    public string StockId(int index)
    {
        if (index < 0 || index >= StockSlots) return null;
        return stock[index];
    }

    public void PaintTrade()
    {
        Paint();
    }

    public void CloseFromKey()
    {
        Close();
    }

    public void NotifyPackClosed()
    {
        if (!open) return;
        open = false;
        if (panel != null) panel.SetActive(false);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.SetSellPricesVisible(false);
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
        float gridW = 5f * Slot + 4f * Gap;
        float gridH = 4f * Slot + 3f * Gap;
        rt.sizeDelta = new Vector2(gridW + 32f, gridH + 32f);
        rt.anchoredPosition = pr.anchoredPosition + new Vector2(0f, -(pr.sizeDelta.y + 8f));
    }

    public int BuyPrice(string id)
    {
        YardTuning.MerchantGroup m = YardTuning.Current.merchant;
        if (id == "bread") return m.sellBread;
        if (id == "skin") return m.sellWaterSkin;
        if (id == "tonic") return m.sellHealthPotion;
        if (id == "starter") return m.sellFireStarter;
        if (id == "twig") return m.sellTwig;
        if (id == "thatch") return m.sellThatch;
        return -1;
    }

    public int SellPrice(string id)
    {
        YardTuning.MerchantGroup m = YardTuning.Current.merchant;
        if (id == "log") return m.buyLog;
        if (id == "stone") return m.buyStone;
        if (id == "flint") return m.buyFlint;
        if (id == "twig") return m.buyTwig;
        if (id == "thatch") return m.buyThatch;
        return -1;
    }

    public string SellPriceLabel(string id)
    {
        int price = SellPrice(id);
        if (price < 0) return null;
        string label = YardPack.FormatCopper(price);
        if (id == "twig") return label + "/" + Mathf.Max(1, YardTuning.Current.merchant.buyTwigCount);
        return label;
    }

    int Payout(string id, int count, out int sold)
    {
        sold = 0;
        int price = SellPrice(id);
        if (price < 0 || count <= 0) return -1;
        if (id == "twig")
        {
            int per = Mathf.Max(1, YardTuning.Current.merchant.buyTwigCount);
            sold = count - (count % per);
            if (sold <= 0) return 0;
            return (sold / per) * price;
        }
        sold = count;
        return price * count;
    }

    public void Click(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !open) return;
        if (!pack.HasHeldItem) TakeStock(index, false);
        else if (pack.HeldFromMerchant) ReturnMerchantHeld(pack);
        else SellHeld(pack, false);
        pack.RefreshTrade();
    }

    public void AltClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !open) return;
        if (!pack.HasHeldItem || pack.CanAddHeldFromMerchant(index, stock[index])) TakeStock(index, true);
        else if (pack.HeldFromMerchant) ReturnMerchantHeld(pack);
        else SellHeld(pack, true);
        pack.RefreshTrade();
    }

    public void ShiftClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !open || pack.HasHeldItem) return;
        if (index < 0 || index >= StockSlots || string.IsNullOrEmpty(stock[index])) return;
        BuyIntoPack(pack, stock[index], 1);
        pack.RefreshTrade();
    }

    public bool HandlePackClick(string area, int index, bool right, bool shift)
    {
        if (!open) return false;
        if (area != "bag" && area != "hot") return false;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return false;
        if (shift)
        {
            if (!pack.HasHeldItem) SellSlot(pack, area, index);
            pack.RefreshTrade();
            return true;
        }
        if (pack.HeldFromMerchant)
        {
            BuyHeldInto(pack, area, index, right);
            pack.RefreshTrade();
            return true;
        }
        return false;
    }

    void TakeStock(int index, bool one)
    {
        if (index < 0 || index >= StockSlots || string.IsNullOrEmpty(stock[index])) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return;
        if (one && pack.CanAddHeldFromMerchant(index, stock[index]))
        {
            pack.AddHeldFromMerchant(index);
            return;
        }
        if (pack.HasHeldItem) return;
        pack.HoldFromMerchant(stock[index], 1, index);
    }

    void ReturnMerchantHeld(YardPack pack)
    {
        pack.ReturnHeldItems();
    }

    void BuyHeldInto(YardPack pack, string area, int index, bool one)
    {
        if (!pack.CanAcceptBought(area, index))
        {
            pack.ReturnHeldItems();
            SetMessage("That slot can't take this.");
            return;
        }
        int count = one ? 1 : pack.HeldCount;
        int price = BuyPrice(pack.HeldId);
        if (price < 0)
        {
            pack.ReturnHeldItems();
            return;
        }
        int cost = price * count;
        if (pack.CountCoins() < cost)
        {
            pack.ReturnHeldItems();
            SetMessage("Not enough coins.");
            return;
        }
        int[] before = pack.CaptureCoinCounts();
        if (cost > 0 && !pack.TryRemoveCoins(cost))
        {
            pack.ReturnHeldItems();
            SetMessage("Your pack has no room for the change.");
            return;
        }
        int placed = pack.PlaceBought(area, index, one);
        if (placed <= 0)
        {
            if (cost > 0) pack.RestoreCoinCounts(before);
            pack.ReturnHeldItems();
            SetMessage("Your pack is full.");
            return;
        }
        purse += price * placed;
        SetMessage("Bought " + placed + " for " + YardPack.FormatCopper(price * placed) + ".");
    }

    void BuyIntoPack(YardPack pack, string id, int count)
    {
        int price = BuyPrice(id);
        if (price < 0 || count <= 0) return;
        int cost = price * count;
        if (pack.CountCoins() < cost)
        {
            SetMessage("Not enough coins.");
            return;
        }
        if (!pack.CanReceive(id, count))
        {
            SetMessage("Your pack is full.");
            return;
        }
        int[] before = pack.CaptureCoinCounts();
        if (cost > 0 && !pack.TryRemoveCoins(cost))
        {
            SetMessage("Your pack has no room for the change.");
            return;
        }
        if (!pack.ReceiveAtTop(id, count))
        {
            if (cost > 0) pack.RestoreCoinCounts(before);
            SetMessage("Your pack is full.");
            return;
        }
        purse += cost;
        SetMessage("Bought " + count + " for " + YardPack.FormatCopper(cost) + ".");
    }

    void SellHeld(YardPack pack, bool one)
    {
        string id = pack.HeldId;
        int count = one ? 1 : pack.HeldCount;
        int sold;
        int payout = Payout(id, count, out sold);
        if (payout < 0)
        {
            pack.ReturnHeldItems();
            SetMessage("The merchant doesn't buy that.");
            return;
        }
        if (sold <= 0)
        {
            SetMessage("The merchant buys twigs in pairs.");
            return;
        }
        if (payout > purse)
        {
            pack.ReturnHeldItems();
            SetMessage("The merchant doesn't have enough coins.");
            return;
        }
        string area = pack.HeldOriginArea;
        int origin = pack.HeldOriginIndex;
        pack.ConsumeHeldTrade(sold);
        if (!pack.CreditCoins(payout, area, origin))
        {
            pack.Give(id, sold);
            SetMessage("Your pack is full.");
            return;
        }
        purse -= payout;
        SetMessage("Sold " + sold + " for " + YardPack.FormatCopper(payout) + ".");
    }

    void SellSlot(YardPack pack, string area, int index)
    {
        string id;
        int count;
        if (!pack.PeekCarried(area, index, out id, out count)) return;
        int sold;
        int payout = Payout(id, count, out sold);
        if (payout < 0)
        {
            SetMessage("The merchant doesn't buy that.");
            return;
        }
        if (sold <= 0)
        {
            SetMessage("The merchant buys twigs in pairs.");
            return;
        }
        if (payout > purse)
        {
            SetMessage("The merchant doesn't have enough coins.");
            return;
        }
        if (!pack.TakeFromSlot(area, index, sold)) return;
        if (!pack.CreditCoins(payout, area, index))
        {
            pack.Give(id, sold);
            SetMessage("Your pack is full.");
            return;
        }
        purse -= payout;
        SetMessage("Sold " + sold + " for " + YardPack.FormatCopper(payout) + ".");
    }

    void SetMessage(string text)
    {
        if (message != null) message.text = text ?? "";
    }

    void Paint()
    {
        if (purseText != null) purseText.text = "Purse: " + YardPack.FormatCopper(purse);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        for (int i = 0; i < StockSlots; i++)
        {
            bool filled = !string.IsNullOrEmpty(stock[i]);
            if (icons[i] != null) icons[i].gameObject.SetActive(filled);
            if (!filled)
            {
                if (marks[i] != null) marks[i].text = "";
                if (prices[i] != null) prices[i].text = "";
                continue;
            }
            if (pack != null) pack.PaintItem(stock[i], icons[i], marks[i], 1);
            if (prices[i] != null)
            {
                int price = BuyPrice(stock[i]);
                prices[i].text = price >= 0 ? YardPack.FormatCopper(price) : "";
            }
        }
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

        var canvasGo = new GameObject("MerchantCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        prompt = MakeText("Prompt", canvasGo.transform, "E  Trade", 22, TextAnchor.MiddleCenter);
        var pr = prompt.rectTransform;
        pr.anchorMin = new Vector2(0.5f, 0f);
        pr.anchorMax = new Vector2(0.5f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 118f);
        pr.sizeDelta = new Vector2(280f, 32f);
        prompt.raycastTarget = false;
        prompt.gameObject.SetActive(false);

        var root = NewImage("Trade", canvasGo.transform);
        var rt = root.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(5f * Slot + 4f * Gap + 32f, 4f * Slot + 3f * Gap + 32f);
        root.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        var rim = root.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);
        panel = root.gameObject;

        purseText = MakeText("Purse", panel.transform, "Purse: 60", 16, TextAnchor.MiddleLeft);
        purseText.rectTransform.anchorMin = new Vector2(0f, 1f);
        purseText.rectTransform.anchorMax = new Vector2(0f, 1f);
        purseText.rectTransform.pivot = new Vector2(0f, 0f);
        purseText.rectTransform.anchoredPosition = new Vector2(8f, 4f);
        purseText.rectTransform.sizeDelta = new Vector2(180f, 22f);
        purseText.color = new Color(0.98f, 0.82f, 0.32f, 1f);
        purseText.raycastTarget = false;

        message = MakeText("Message", panel.transform, "", 16, TextAnchor.MiddleRight);
        message.rectTransform.anchorMin = new Vector2(1f, 1f);
        message.rectTransform.anchorMax = new Vector2(1f, 1f);
        message.rectTransform.pivot = new Vector2(1f, 0f);
        message.rectTransform.anchoredPosition = new Vector2(-8f, 4f);
        message.rectTransform.sizeDelta = new Vector2(320f, 22f);
        message.color = new Color(0.96f, 0.90f, 0.72f, 1f);
        message.raycastTarget = false;

        float gridH = 4f * Slot + 3f * Gap;
        float height = gridH + 32f;
        for (int i = 0; i < StockSlots; i++)
        {
            int col = i % 5;
            int row = i / 5;
            var frame = NewImage("Slot" + i, root.transform);
            var fr = frame.rectTransform;
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(0f, 0f);
            fr.pivot = new Vector2(0.5f, 0.5f);
            fr.anchoredPosition = new Vector2(16f + col * (Slot + Gap) + Slot * 0.5f, height - 16f - row * (Slot + Gap) - Slot * 0.5f);
            fr.sizeDelta = new Vector2(Slot, Slot);
            frame.color = new Color(0.227f, 0.227f, 0.227f, 1f);
            var click = frame.gameObject.AddComponent<MerchantSlot>();
            click.merchant = this;
            click.index = i;

            var icon = NewImage("Icon", frame.transform);
            icon.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
            icon.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
            icon.rectTransform.offsetMin = Vector2.zero;
            icon.rectTransform.offsetMax = Vector2.zero;
            icon.raycastTarget = false;
            icons[i] = icon;

            Text mark = MakeText("Mark", icon.transform, "", 28, TextAnchor.MiddleCenter);
            mark.rectTransform.anchorMin = Vector2.zero;
            mark.rectTransform.anchorMax = Vector2.one;
            mark.rectTransform.offsetMin = Vector2.zero;
            mark.rectTransform.offsetMax = Vector2.zero;
            mark.raycastTarget = false;
            marks[i] = mark;

            Text price = MakeText("Price", frame.transform, "", 14, TextAnchor.LowerLeft);
            price.rectTransform.anchorMin = Vector2.zero;
            price.rectTransform.anchorMax = Vector2.one;
            price.rectTransform.offsetMin = new Vector2(4f, 2f);
            price.rectTransform.offsetMax = new Vector2(-2f, 0f);
            price.color = new Color(0.98f, 0.82f, 0.32f, 1f);
            price.raycastTarget = false;
            prices[i] = price;
        }
        panel.SetActive(false);
        Paint();
    }

    static Sprite Fallback()
    {
        var tex = new Texture2D(16, 32, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[16 * 32];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0.45f, 0.55f, 0.75f, 1f);
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 16f, 32f), new Vector2(0.5f, 0f), 64f);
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

public class MerchantSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    public YardMerchant merchant;
    public int index;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (merchant == null) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift) merchant.ShiftClick(index);
            else merchant.Click(index);
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
            merchant.AltClick(index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (merchant == null) return;
        string id = merchant.StockId(index);
        if (string.IsNullOrEmpty(id)) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ShowName(pack.ItemName(id), (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.HideName();
    }
}
