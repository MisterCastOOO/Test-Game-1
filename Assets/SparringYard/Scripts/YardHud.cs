using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class YardHud : MonoBehaviour
{
    Image fill;
    Texture2D fillTex;
    Texture2D thirstTex;
    Texture2D hungerTex;
    Texture2D staminaTex;
    Texture2D sleepTex;
    Texture2D warmthTex;
    Text warmthWarning;
    Text cleanStatus;
    Text mindStatus;
    static readonly Color StaminaColor = new Color(222f / 255f, 196f / 255f, 62f / 255f, 1f);
    float shown = -1f;
    float thirstShown = -1f;
    float hungerShown = -1f;
    float staminaShown = -1f;
    float sleepShown = -1f;
    float warmthShown = -1f;
    Text messageText;
    float messageUntil;
    static string pendingMessage;
    static YardHud messageHud;
    Text woundsText;
    string woundsShown = "";
    readonly Image[] woundIcons = new Image[3];
    Text woundTip;
    TopDownWalker player;
    YardStatusPanel statusPanel;

    // The whole inner slot, including the bottom lip and the grey track on the right.
    // Outer rows are inset so the caps stay round.
    static readonly int[] RowLeft = { 21, 20, 20, 20, 20, 20, 20, 20, 21 };
    static readonly int[] RowRight = { 152, 153, 154, 154, 154, 154, 154, 153, 152 };
    const int RowY = 8;
    const int SlotRight = 154;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardHud>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardHud");
        go.AddComponent<YardHud>();
    }

    public static void ShowMessage(string message)
    {
        Debug.Log(message);
        YardHud hud = messageHud != null ? messageHud : Object.FindObjectOfType<YardHud>();
        if (hud != null && hud.messageText != null) hud.DisplayMessage(message);
        else pendingMessage = message;
    }

    void DisplayMessage(string message)
    {
        messageText.text = message;
        messageText.gameObject.SetActive(true);
        YardTuning.SkillBooksGroup tuning = YardTuning.Current.skillBooks;
        float seconds = tuning != null ? tuning.messageSeconds : 3f;
        messageUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
    }

    void BuildMessages()
    {
        messageHud = this;
        var canvasGo = new GameObject("MessageCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var go = new GameObject("Message");
        go.transform.SetParent(canvasGo.transform, false);
        messageText = go.AddComponent<Text>();
        messageText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (messageText.font == null) messageText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        messageText.fontSize = 28;
        messageText.fontStyle = FontStyle.Bold;
        messageText.alignment = TextAnchor.UpperRight;
        messageText.color = new Color(0.98f, 0.94f, 0.80f, 1f);
        messageText.raycastTarget = false;
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.08f, 0.08f, 0.05f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
        var rt = messageText.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = YardTuning.Current.statusPanel.messagePosition;
        rt.sizeDelta = new Vector2(800f, 80f);
        go.SetActive(false);
        if (pendingMessage != null)
        {
            DisplayMessage(pendingMessage);
            pendingMessage = null;
        }
    }

    void Start()
    {
        BuildSkills();
        BuildMessages();
        statusPanel = gameObject.AddComponent<YardStatusPanel>();
        // The compact panel replaces the old survival bars. Skills and messages remain.
        if (statusPanel != null) return;
        Sprite[] bars = Resources.LoadAll<Sprite>("UI");
        if (bars == null || bars.Length == 0) return;
        Sprite bar = bars[0];

        var canvasGo = new GameObject("HealthCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var root = new GameObject("HealthBar");
        root.transform.SetParent(canvasGo.transform, false);
        var rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(1f, 1f);
        rootRt.anchorMax = new Vector2(1f, 1f);
        rootRt.pivot = new Vector2(1f, 1f);
        rootRt.anchoredPosition = new Vector2(-28f, -24f);
        rootRt.sizeDelta = new Vector2(483f, 75f);

        fillTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        fillTex.filterMode = FilterMode.Point;
        fillTex.wrapMode = TextureWrapMode.Clamp;
        var fillSprite = Sprite.Create(fillTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        fill = MakeLayer(root.transform, "HealthFill", fillSprite);
        MakeLayer(root.transform, "HealthFrame", bar);
        Paint(fillTex, 1f, new Color(205f / 255f, 34f / 255f, 29f / 255f, 1f));

        var thirstRoot = new GameObject("ThirstBar");
        thirstRoot.transform.SetParent(canvasGo.transform, false);
        var thirstRt = thirstRoot.AddComponent<RectTransform>();
        thirstRt.anchorMin = new Vector2(1f, 1f);
        thirstRt.anchorMax = new Vector2(1f, 1f);
        thirstRt.pivot = new Vector2(1f, 1f);
        thirstRt.anchoredPosition = new Vector2(-28f, -108f);
        thirstRt.sizeDelta = new Vector2(483f, 75f);

        thirstTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        thirstTex.filterMode = FilterMode.Point;
        thirstTex.wrapMode = TextureWrapMode.Clamp;
        var thirstSprite = Sprite.Create(thirstTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        MakeLayer(thirstRoot.transform, "ThirstFill", thirstSprite);
        MakeLayer(thirstRoot.transform, "ThirstFrame", bar);
        MakeTitle(thirstRoot.transform, "Thirst");
        Paint(thirstTex, 0.5f, new Color(46f / 255f, 126f / 255f, 196f / 255f, 1f));

        var hungerRoot = new GameObject("HungerBar");
        hungerRoot.transform.SetParent(canvasGo.transform, false);
        var hungerRt = hungerRoot.AddComponent<RectTransform>();
        hungerRt.anchorMin = new Vector2(1f, 1f);
        hungerRt.anchorMax = new Vector2(1f, 1f);
        hungerRt.pivot = new Vector2(1f, 1f);
        hungerRt.anchoredPosition = new Vector2(-28f, -192f);
        hungerRt.sizeDelta = new Vector2(483f, 75f);

        hungerTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        hungerTex.filterMode = FilterMode.Point;
        hungerTex.wrapMode = TextureWrapMode.Clamp;
        var hungerSprite = Sprite.Create(hungerTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        MakeLayer(hungerRoot.transform, "HungerFill", hungerSprite);
        MakeLayer(hungerRoot.transform, "HungerFrame", bar);
        MakeTitle(hungerRoot.transform, "Hunger");
        Paint(hungerTex, 1f, new Color(196f / 255f, 122f / 255f, 42f / 255f, 1f));

        var staminaRoot = new GameObject("StaminaBar");
        staminaRoot.transform.SetParent(canvasGo.transform, false);
        var staminaRt = staminaRoot.AddComponent<RectTransform>();
        staminaRt.anchorMin = new Vector2(1f, 1f);
        staminaRt.anchorMax = new Vector2(1f, 1f);
        staminaRt.pivot = new Vector2(1f, 1f);
        staminaRt.anchoredPosition = new Vector2(-28f, -276f);
        staminaRt.sizeDelta = new Vector2(483f, 75f);

        staminaTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        staminaTex.filterMode = FilterMode.Point;
        staminaTex.wrapMode = TextureWrapMode.Clamp;
        var staminaSprite = Sprite.Create(staminaTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        MakeLayer(staminaRoot.transform, "StaminaFill", staminaSprite);
        MakeLayer(staminaRoot.transform, "StaminaFrame", bar);
        MakeTitle(staminaRoot.transform, "Stamina");
        Paint(staminaTex, 1f, StaminaColor);

        // Sleep bar, same frame and label style, stacked under Stamina.
        var sleepRoot = new GameObject("SleepBar");
        sleepRoot.transform.SetParent(canvasGo.transform, false);
        var sleepRt = sleepRoot.AddComponent<RectTransform>();
        sleepRt.anchorMin = new Vector2(1f, 1f);
        sleepRt.anchorMax = new Vector2(1f, 1f);
        sleepRt.pivot = new Vector2(1f, 1f);
        sleepRt.anchoredPosition = new Vector2(-28f, -360f);
        sleepRt.sizeDelta = new Vector2(483f, 75f);

        sleepTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        sleepTex.filterMode = FilterMode.Point;
        sleepTex.wrapMode = TextureWrapMode.Clamp;
        var sleepSprite = Sprite.Create(sleepTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        MakeLayer(sleepRoot.transform, "SleepFill", sleepSprite);
        MakeLayer(sleepRoot.transform, "SleepFrame", bar);
        MakeTitle(sleepRoot.transform, "Sleep");
        Paint(sleepTex, 1f, SleepColor);
        // Active wounds, just left of the health bar.
        var woundsGo = new GameObject("Wounds");
        woundsGo.transform.SetParent(canvasGo.transform, false);
        woundsText = woundsGo.AddComponent<Text>();
        woundsText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (woundsText.font == null) woundsText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        woundsText.fontSize = 24;
        woundsText.fontStyle = FontStyle.Bold;
        woundsText.alignment = TextAnchor.UpperRight;
        woundsText.horizontalOverflow = HorizontalWrapMode.Overflow;
        woundsText.verticalOverflow = VerticalWrapMode.Overflow;
        woundsText.color = new Color(0.96f, 0.62f, 0.58f, 1f);
        woundsText.raycastTarget = false;
        woundsText.text = "";
        var woundsOutline = woundsGo.AddComponent<Outline>();
        woundsOutline.effectColor = new Color(0.08f, 0.12f, 0.05f, 1f);
        woundsOutline.effectDistance = new Vector2(2f, -2f);
        var wrt = woundsText.rectTransform;
        wrt.anchorMin = new Vector2(1f, 1f);
        wrt.anchorMax = new Vector2(1f, 1f);
        wrt.pivot = new Vector2(1f, 1f);
        wrt.anchoredPosition = new Vector2(-525f, -30f);
        wrt.sizeDelta = new Vector2(420f, 110f);

        // Wound icons at their native size, just left of the health bar.
        string[] woundArt = { "WoundUI/Cut", "WoundUI/Bruise", "WoundUI/Fracture" };
        for (int i = 0; i < woundIcons.Length; i++)
        {
            var iconGo = new GameObject("Wound" + (YardWounds.Wound)i);
            iconGo.transform.SetParent(canvasGo.transform, false);
            var icon = iconGo.AddComponent<Image>();
            Sprite oldWound = Resources.Load<Sprite>(woundArt[i]);
            Sprite cozyWound = YardCozyArt.WoundIcon(i);
            icon.sprite = cozyWound != null ? cozyWound : oldWound;
            icon.color = Color.white;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var irt = icon.rectTransform;
            irt.anchorMin = new Vector2(1f, 1f);
            irt.anchorMax = new Vector2(1f, 1f);
            irt.pivot = new Vector2(1f, 1f);
            if (cozyWound != null)
                irt.sizeDelta = new Vector2(48f, 48f);
            else if (icon.sprite != null)
                irt.sizeDelta = new Vector2(icon.sprite.rect.width, icon.sprite.rect.height);
            woundIcons[i] = icon;
            iconGo.SetActive(false);
        }

        var tipGo = new GameObject("WoundTooltip");
        tipGo.transform.SetParent(canvasGo.transform, false);
        woundTip = tipGo.AddComponent<Text>();
        woundTip.font = woundsText.font;
        woundTip.fontSize = 20;
        woundTip.fontStyle = FontStyle.Bold;
        woundTip.alignment = TextAnchor.UpperRight;
        woundTip.horizontalOverflow = HorizontalWrapMode.Overflow;
        woundTip.verticalOverflow = VerticalWrapMode.Overflow;
        woundTip.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        woundTip.raycastTarget = false;
        woundTip.text = "";
        var tipOutline = tipGo.AddComponent<Outline>();
        tipOutline.effectColor = new Color(0.08f, 0.12f, 0.05f, 1f);
        tipOutline.effectDistance = new Vector2(2f, -2f);
        var trt = woundTip.rectTransform;
        trt.anchorMin = new Vector2(1f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(1f, 1f);
        trt.anchoredPosition = new Vector2(-525f, -80f);
        trt.sizeDelta = new Vector2(420f, 32f);

        // Warmth bar, placeholder color using the same bar frame, stacked under Sleep.
        var warmthRoot = new GameObject("WarmthBar");
        warmthRoot.transform.SetParent(canvasGo.transform, false);
        var warmthRt = warmthRoot.AddComponent<RectTransform>();
        warmthRt.anchorMin = new Vector2(1f, 1f);
        warmthRt.anchorMax = new Vector2(1f, 1f);
        warmthRt.pivot = new Vector2(1f, 1f);
        warmthRt.anchoredPosition = new Vector2(-28f, -444f);
        warmthRt.sizeDelta = new Vector2(483f, 75f);

        warmthTex = new Texture2D(161, 25, TextureFormat.RGBA32, false);
        warmthTex.filterMode = FilterMode.Point;
        warmthTex.wrapMode = TextureWrapMode.Clamp;
        var warmthSprite = Sprite.Create(warmthTex, new Rect(0f, 0f, 161f, 25f), new Vector2(0.5f, 0.5f), 100f);
        MakeLayer(warmthRoot.transform, "WarmthFill", warmthSprite);
        MakeLayer(warmthRoot.transform, "WarmthFrame", bar);
        MakeTitle(warmthRoot.transform, "Warmth");
        Paint(warmthTex, 1f, WarmthColor);

        var warnGo = new GameObject("WarmthWarning");
        warnGo.transform.SetParent(canvasGo.transform, false);
        warmthWarning = warnGo.AddComponent<Text>();
        warmthWarning.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (warmthWarning.font == null) warmthWarning.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        warmthWarning.fontSize = 24;
        warmthWarning.fontStyle = FontStyle.Bold;
        warmthWarning.alignment = TextAnchor.UpperRight;
        warmthWarning.color = new Color(0.62f, 0.86f, 1f, 1f);
        warmthWarning.raycastTarget = false;
        var wOut = warnGo.AddComponent<Outline>();
        wOut.effectColor = new Color(0.06f, 0.10f, 0.18f, 1f);
        wOut.effectDistance = new Vector2(2f, -2f);
        var warmthWarnRt = warmthWarning.rectTransform;
        warmthWarnRt.anchorMin = new Vector2(1f, 1f);
        warmthWarnRt.anchorMax = new Vector2(1f, 1f);
        warmthWarnRt.pivot = new Vector2(1f, 1f);
        warmthWarnRt.anchoredPosition = new Vector2(-28f, -524f);
        warmthWarnRt.sizeDelta = new Vector2(260f, 32f);
        warnGo.SetActive(false);

        var statusGo = new GameObject("CleanStatus");
        statusGo.transform.SetParent(canvasGo.transform, false);
        cleanStatus = statusGo.AddComponent<Text>();
        cleanStatus.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (cleanStatus.font == null) cleanStatus.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        cleanStatus.fontSize = 24;
        cleanStatus.fontStyle = FontStyle.Bold;
        cleanStatus.alignment = TextAnchor.UpperRight;
        cleanStatus.color = new Color(0.86f, 0.74f, 0.50f, 1f);
        cleanStatus.raycastTarget = false;
        var cOut = statusGo.AddComponent<Outline>();
        cOut.effectColor = new Color(0.08f, 0.08f, 0.05f, 1f);
        cOut.effectDistance = new Vector2(2f, -2f);
        var crt = cleanStatus.rectTransform;
        crt.anchorMin = new Vector2(1f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-28f, -556f);
        crt.sizeDelta = new Vector2(360f, 36f);
        statusGo.SetActive(false);

        var mindGo = new GameObject("MindStatus");
        mindGo.transform.SetParent(canvasGo.transform, false);
        mindStatus = mindGo.AddComponent<Text>();
        mindStatus.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (mindStatus.font == null) mindStatus.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        mindStatus.fontSize = 24;
        mindStatus.fontStyle = FontStyle.Bold;
        mindStatus.alignment = TextAnchor.UpperRight;
        mindStatus.color = new Color(0.84f, 0.92f, 0.80f, 1f);
        mindStatus.raycastTarget = false;
        var mOut = mindGo.AddComponent<Outline>();
        mOut.effectColor = new Color(0.08f, 0.08f, 0.05f, 1f);
        mOut.effectDistance = new Vector2(2f, -2f);
        var mrt = mindStatus.rectTransform;
        mrt.anchorMin = new Vector2(1f, 1f);
        mrt.anchorMax = new Vector2(1f, 1f);
        mrt.pivot = new Vector2(1f, 1f);
        mrt.anchoredPosition = new Vector2(-28f, -592f);
        mrt.sizeDelta = new Vector2(360f, 36f);
        mindStatus.text = "Mind: Steady";
    }

    void UpdateWounds()
    {
        YardWounds wounds = YardWounds.Current;
        const float right = -525f;
        const float gap = 6f;

        // Measure first so the active icons sit together, left to right, against the health bar.
        float total = 0f;
        for (int i = 0; i < woundIcons.Length; i++)
        {
            if (wounds != null && woundIcons[i].sprite != null &&
                wounds.HudLine((YardWounds.Wound)i).Length > 0)
            {
                if (total > 0f) total += gap;
                total += woundIcons[i].rectTransform.sizeDelta.x;
            }
        }

        string fallback = "";
        string tip = "";
        float x = right - total;
        for (int i = 0; i < woundIcons.Length; i++)
        {
            Image icon = woundIcons[i];
            RectTransform rt = icon.rectTransform;
            string line = wounds != null ? wounds.HudLine((YardWounds.Wound)i) : "";
            bool show = line.Length > 0 && icon.sprite != null;
            if (icon.gameObject.activeSelf != show) icon.gameObject.SetActive(show);
            if (show)
            {
                x += rt.sizeDelta.x;
                var pos = new Vector2(x, -50f);
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
                x += gap;

                Vector2 local;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, Input.mousePosition, null, out local))
                {
                    Rect area = rt.rect;
                    if (local.x >= area.x && local.x <= area.x + area.width &&
                        local.y >= area.y && local.y <= area.y + area.height)
                        tip = line;
                }
            }
            else if (line.Length > 0)
            {
                if (fallback.Length > 0) fallback += "\n";
                fallback += line;
            }
        }

        float textRight = total > 0f ? right - total - 10f : right;
        var textPos = new Vector2(textRight, -30f);
        if (woundsText.rectTransform.anchoredPosition != textPos)
            woundsText.rectTransform.anchoredPosition = textPos;
        if (fallback != woundsShown)
        {
            woundsShown = fallback;
            woundsText.text = fallback;
        }
        if (woundTip.text != tip) woundTip.text = tip;
    }

    static readonly Color SleepColor = new Color(140f / 255f, 96f / 255f, 190f / 255f, 1f);
    static readonly Color WarmthColor = new Color(224f / 255f, 108f / 255f, 44f / 255f, 1f);

    static Image MakeLayer(Transform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return img;
    }

    static void MakeTitle(Transform parent, string value)
    {
        var go = new GameObject(value);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = value;
        text.fontSize = 36;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.raycastTarget = false;
        var rt = text.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.08f, 0.12f, 0.05f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    void Update()
    {
        UpdateSkills();
        if (messageText != null && messageText.gameObject.activeSelf && Time.unscaledTime >= messageUntil)
            messageText.gameObject.SetActive(false);
        if (statusPanel != null) return;
        if (woundsText != null) UpdateWounds();
        if (fillTex == null || thirstTex == null || hungerTex == null) return;
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        if (staminaTex != null && player != null && player.Stamina != null)
        {
            // Show against base stamina so a reduced maximum is visible.
            float baseMax = YardTuning.Current.stamina.maxStamina;
            float stamina = baseMax > 0f ? Mathf.Clamp01(player.Stamina.Current / baseMax) : 0f;
            if (Mathf.Abs(stamina - staminaShown) >= 0.001f ||
                ((stamina == 0f || stamina == 1f) && stamina != staminaShown))
            {
                staminaShown = stamina;
                Paint(staminaTex, stamina, StaminaColor);
            }
        }
        float frac = 1f;
        float thirst = 0.5f;
        float hunger = 1f;
        if (player != null && player.maxHealth > 0)
            frac = Mathf.Clamp01((float)player.Health / player.maxHealth);
        if (player != null && player.maxThirst > 0)
            thirst = Mathf.Clamp01((float)player.Thirst / player.maxThirst);
        if (player != null && player.maxHunger > 0)
            hunger = Mathf.Clamp01((float)player.Hunger / player.maxHunger);
        if (Mathf.Abs(frac - shown) >= 0.001f)
        {
            shown = frac;
            Paint(fillTex, frac, new Color(205f / 255f, 34f / 255f, 29f / 255f, 1f));
        }
        if (Mathf.Abs(thirst - thirstShown) >= 0.001f)
        {
            thirstShown = thirst;
            Paint(thirstTex, thirst, new Color(46f / 255f, 126f / 255f, 196f / 255f, 1f));
        }
        if (Mathf.Abs(hunger - hungerShown) >= 0.001f)
        {
            hungerShown = hunger;
            Paint(hungerTex, hunger, new Color(196f / 255f, 122f / 255f, 42f / 255f, 1f));
        }
        if (sleepTex != null)
        {
            float sleep = 1f;
            if (player != null && player.maxSleep > 0)
                sleep = Mathf.Clamp01(player.Sleep / player.maxSleep);
            if (Mathf.Abs(sleep - sleepShown) >= 0.001f)
            {
                sleepShown = sleep;
                Paint(sleepTex, sleep, SleepColor);
            }
        }
        if (warmthTex != null && YardWarmth.Current != null)
        {
            float w = Mathf.Clamp01(YardWarmth.Current.Value / YardWarmth.Current.Max);
            if (Mathf.Abs(w - warmthShown) >= 0.001f || ((w == 0f || w == 1f) && w != warmthShown))
            {
                warmthShown = w;
                Paint(warmthTex, w, WarmthColor);
            }
            if (warmthWarning != null)
            {
                bool showWarn = YardWarmth.Current.IsCold;
                if (warmthWarning.gameObject.activeSelf != showWarn)
                    warmthWarning.gameObject.SetActive(showWarn);
                if (showWarn)
                    warmthWarning.text = YardWarmth.Current.IsFreezing ? "FREEZING" : "COLD";
            }
        }
        if (cleanStatus != null && YardClean.Current != null)
        {
            YardClean c = YardClean.Current;
            bool show = c.ShowIndicator || c.IsIll;
            if (cleanStatus.gameObject.activeSelf != show)
                cleanStatus.gameObject.SetActive(show);
            if (show)
            {
                string label = "";
                if (c.ShowIndicator)
                    label = (c.IsDirty ? "Dirty" : "Grimy") + " (" + Mathf.RoundToInt(c.Value) + "%)";
                if (c.IsIll)
                    label = string.IsNullOrEmpty(label) ? "Ill" : (label + "  |  Ill");
                cleanStatus.text = label;
                cleanStatus.color = c.IsIll
                    ? new Color(0.76f, 0.90f, 0.48f, 1f)
                    : new Color(0.86f, 0.74f, 0.50f, 1f);
            }
        }
        if (mindStatus != null && YardMind.Current != null)
        {
            YardMind m = YardMind.Current;
            mindStatus.text = "Mind: " + m.StateLabel + " (" + Mathf.RoundToInt(m.Value) + ")";
            if (m.IsLow) mindStatus.color = new Color(0.95f, 0.48f, 0.42f, 1f);
            else if (m.IsUneasy) mindStatus.color = new Color(0.95f, 0.82f, 0.48f, 1f);
            else mindStatus.color = new Color(0.84f, 0.92f, 0.80f, 1f);
        }
    }

    void Paint(Texture2D tex, float frac, Color ink)
    {
        var clear = new Color(0f, 0f, 0f, 0f);
        var grey = new Color(58f / 255f, 58f / 255f, 58f / 255f, 1f);
        int tip = frac <= 0f ? 19 : 20 + Mathf.RoundToInt(134f * frac);
        for (int y = 0; y < 25; y++)
        {
            for (int x = 0; x < 161; x++)
                tex.SetPixel(x, y, clear);
        }
        for (int i = 0; i < RowLeft.Length; i++)
        {
            int inset = SlotRight - RowRight[i];
            int right = tip - inset;
            int texY = 24 - (RowY + i);
            for (int x = RowLeft[i]; x <= RowRight[i]; x++)
                tex.SetPixel(x, texY, x <= right ? ink : grey);
        }
        tex.Apply();
    }
}

// Skills panel and level-up message. Drawn with plain shapes until final UI art exists.
public partial class YardHud
{
    GameObject skillsRoot;
    GameObject levelRoot;
    Text levelText;
    Font skillsFont;
    readonly Text[] skillLevels = new Text[4];
    readonly Text[] skillXp = new Text[4];
    readonly RectTransform[] skillFills = new RectTransform[4];
    float levelTime;
    const float SkillBarWidth = 604f;

    void BuildSkills()
    {
        skillsFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (skillsFont == null) skillsFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("SkillsCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var backdrop = new GameObject("SkillsBackdrop");
        backdrop.transform.SetParent(canvasGo.transform, false);
        var shade = backdrop.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.35f);
        shade.raycastTarget = true;
        var full = shade.rectTransform;
        full.anchorMin = Vector2.zero;
        full.anchorMax = Vector2.one;
        full.offsetMin = Vector2.zero;
        full.offsetMax = Vector2.zero;
        skillsRoot = backdrop;

        GameObject panel = SkillBox(backdrop.transform, "SkillsPanel", new Vector2(0f, 0f), new Vector2(660f, 480f),
            new Color(0.10f, 0.11f, 0.09f, 0.96f));
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        var rim = panel.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);

        Text title = SkillText(panel.transform, "SKILLS", 30, new Vector2(28f, -18f), new Vector2(300f, 42f), TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        Text close = SkillText(panel.transform, "K: close", 18, new Vector2(430f, -18f), new Vector2(202f, 42f), TextAnchor.MiddleRight);
        close.color = new Color(0.75f, 0.74f, 0.66f, 1f);

        for (int i = 0; i < YardSkills.All.Length; i++)
        {
            float y = -82f - i * 96f;
            SkillText(panel.transform, YardSkills.Name(YardSkills.All[i]), 24,
                new Vector2(28f, y), new Vector2(230f, 32f), TextAnchor.MiddleLeft);
            skillLevels[i] = SkillText(panel.transform, "", 22,
                new Vector2(260f, y), new Vector2(150f, 32f), TextAnchor.MiddleLeft);
            skillXp[i] = SkillText(panel.transform, "", 20,
                new Vector2(412f, y), new Vector2(220f, 32f), TextAnchor.MiddleRight);
            GameObject track = SkillBox(panel.transform, "XpTrack", new Vector2(28f, y - 40f),
                new Vector2(SkillBarWidth, 24f), new Color(58f / 255f, 58f / 255f, 58f / 255f, 1f));
            GameObject fill = SkillBox(track.transform, "XpFill", Vector2.zero,
                new Vector2(0f, 24f), new Color(0.55f, 0.68f, 0.32f, 1f));
            skillFills[i] = fill.GetComponent<RectTransform>();
        }
        skillsRoot.SetActive(false);

        levelRoot = SkillBox(canvasGo.transform, "LevelUp", new Vector2(0f, -36f), new Vector2(560f, 60f),
            new Color(0.10f, 0.11f, 0.09f, 0.94f));
        var lrt = levelRoot.GetComponent<RectTransform>();
        lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f);
        lrt.pivot = new Vector2(0.5f, 1f);
        lrt.anchoredPosition = new Vector2(0f, -36f);
        var lrim = levelRoot.AddComponent<Outline>();
        lrim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        lrim.effectDistance = new Vector2(3f, -3f);
        levelText = SkillText(levelRoot.transform, "", 28, Vector2.zero, new Vector2(560f, 60f), TextAnchor.MiddleCenter);
        levelText.fontStyle = FontStyle.Bold;
        levelRoot.SetActive(false);
    }

    void UpdateSkills()
    {
        if (skillsRoot == null) return;
        bool show = YardSkills.IsOpen;
        if (skillsRoot.activeSelf != show) skillsRoot.SetActive(show);
        if (show)
        {
            for (int i = 0; i < YardSkills.All.Length; i++)
            {
                YardSkill skill = YardSkills.All[i];
                int level = YardSkills.GetLevel(skill);
                int xp = YardSkills.GetXp(skill);
                int need = YardSkills.XpToNext(skill);
                bool max = level >= YardSkills.MaxLevel;
                skillLevels[i].text = "Level " + level;
                skillXp[i].text = max ? "Max level" : xp + " / " + need + " XP";
                float frac = max ? 1f : Mathf.Clamp01((float)xp / need);
                skillFills[i].sizeDelta = new Vector2(SkillBarWidth * frac, 24f);
            }
        }

        if (levelTime > 0f)
        {
            levelTime -= Time.unscaledDeltaTime;
            if (levelTime > 0f) return;
            levelRoot.SetActive(false);
        }
        string message;
        if (YardSkills.TakeMessage(out message))
        {
            levelText.text = message;
            levelTime = Mathf.Max(0.1f, YardTuning.Current.skills.levelUpMessageSeconds);
            levelRoot.SetActive(true);
        }
    }

    static GameObject SkillBox(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        var rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    Text SkillText(Transform parent, string value, int size, Vector2 pos, Vector2 sizeDelta, TextAnchor align)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = skillsFont;
        text.text = value;
        text.fontSize = size;
        text.alignment = align;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        return text;
    }
}
