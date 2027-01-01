using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Minimal top-right HUD (Health, Stamina, and hidden Mana until first spell)
// plus survival warning badges to its left with hover tooltips.
public class YardStatusPanel : MonoBehaviour
{
    public enum WarningLevel { None = 0, Yellow = 1, Red = 2 }

    const float NativeScale = 2f;
    const float NativeMargin = 6f;
    const float NativeWidth = 146f;
    const float NativeHeightNoMana = 38f;
    const float NativeHeightWithMana = 52f;
    const float NativeRowYStart = 5f;
    const float NativeRowStep = 14f;
    const float NativeIconX = 5f;
    const float NativeIconSize = 14f;
    const float NativeBarX = 21f;
    const float NativeBarYOffset = 2f;
    const float NativeBarW = 94f;
    const float NativeBarH = 10f;
    const float NativeWarnGap = 5f;
    const float NativeWarnSize = 14f;
    const float NativeWarnGrowSize = 18f;
    const float NativeWarnStep = 17f;

    public const float YellowThresholdPercent = 30f;
    public const float RedThresholdPercent = 10f;

    static readonly Color YellowColor = new Color(0.949f, 0.808f, 0.180f, 1f); // #f2ce2e
    static readonly Color RedColor = new Color(0.729f, 0.204f, 0.165f, 1f);    // #ba342a
    static readonly Color CozyInk = new Color(0.20f, 0.12f, 0.06f, 1f);

    public static float CurrentHudWidth { get; private set; } = NativeWidth * NativeScale;
    public static float CurrentHudHeight { get; private set; } = NativeHeightNoMana * NativeScale;
    static YardStatusPanel statusInstance;

    // Bounds of the HUD, warning badges and clock, in screen pixels from the top-left.
    public static Rect HudAndClockScreenRect()
    {
        Rect clock = YardTime.ClockScreenRect();
        YardStatusPanel st = statusInstance;
        if (st == null || st.hudRoot == null || !st.gameObject.activeInHierarchy) return clock;
        float scale = st.hudCanvas != null && st.hudCanvas.scaleFactor > 0.0001f ? st.hudCanvas.scaleFactor : 1f;
        float right = Screen.width + st.hudRoot.anchoredPosition.x * scale;
        float top = -st.hudRoot.anchoredPosition.y * scale;
        float left = right - st.panel.sizeDelta.x * scale;
        float bottom = top + st.panel.sizeDelta.y * scale;
        foreach (BadgeSlot badge in st.badges)
        {
            if (badge.img == null || !badge.img.gameObject.activeSelf) continue;
            left = Mathf.Min(left, right + badge.hitRect.x * scale - 2f);
            bottom = Mathf.Max(bottom, top - badge.hitRect.y * scale + 2f);
        }
        float x = Mathf.Min(left, clock.x);
        float y = Mathf.Min(top, clock.y);
        float r = Mathf.Max(right, clock.x + clock.width);
        float b = Mathf.Max(bottom, clock.y + clock.height);
        return new Rect(x, y, r - x, b - y);
    }

    public static WarningLevel StatWarningLevel(float value, float max)
    {
        if (max <= 0f) return WarningLevel.Red;
        float pct = Mathf.Clamp01(value / max) * 100f;
        if (pct <= RedThresholdPercent + 0.0001f) return WarningLevel.Red;
        if (pct <= YellowThresholdPercent + 0.0001f) return WarningLevel.Yellow;
        return WarningLevel.None;
    }

    class BarRow
    {
        public string key;
        public string displayName;
        public string letter;
        public GameObject root;
        public Image icon;
        public Text iconLetter;
        public Image bar;
        public RectTransform barTrack;
        public Text value;
        public string tip;
        public Color fallbackColor;
    }

    class BadgeSlot
    {
        public RectTransform rt;
        public Image img;
        public Text letter;
        public string tip;
        public Rect hitRect;
    }

    struct ActiveWarning
    {
        public string key;
        public string letter;
        public WarningLevel level;
        public bool growsAtRed;
        public bool isWound;
        public string tip;
    }

    YardTuning.StatusPanelGroup t;
    RectTransform hudRoot;
    RectTransform panel;
    Image panelBg;
    RectTransform tooltip;
    Text tooltipText;
    Image tooltipBg;
    const float TipPadding = 18f;
    Canvas hudCanvas;
    Font font;
    TopDownWalker player;
    bool cozyUi;
    bool showingMana;

    readonly BarRow[] rows = new BarRow[3];
    readonly List<BadgeSlot> badges = new List<BadgeSlot>(8);
    readonly List<ActiveWarning> activeWarnings = new List<ActiveWarning>(8);

    void Start()
    {
        t = YardTuning.Current.statusPanel ?? new YardTuning.StatusPanelGroup();
        cozyUi = YardCozyArt.UiEnabled;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("StatusPanelCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        hudCanvas = canvas;
        statusInstance = this;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = t.sortingOrder;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = t.referenceResolution;
        scaler.matchWidthOrHeight = t.scaleMatch;
        canvasGo.AddComponent<GraphicRaycaster>();

        var rootGo = new GameObject("MinimalHudRoot", typeof(RectTransform));
        rootGo.transform.SetParent(canvasGo.transform, false);
        hudRoot = rootGo.GetComponent<RectTransform>();
        hudRoot.anchorMin = hudRoot.anchorMax = new Vector2(1f, 1f);
        hudRoot.pivot = new Vector2(1f, 1f);
        float margin = NativeMargin * NativeScale;
        hudRoot.anchoredPosition = new Vector2(-margin, -margin);
        hudRoot.sizeDelta = new Vector2(NativeWidth * NativeScale, NativeHeightNoMana * NativeScale);

        float panelW = NativeWidth * NativeScale;
        float panelH = NativeHeightNoMana * NativeScale;
        CurrentHudWidth = panelW;
        CurrentHudHeight = panelH;

        Image border = Box(hudRoot, "StatusPanel", 0f, 0f, panelW, panelH, t.borderColor);
        panel = border.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = Vector2.zero;
        border.raycastTarget = true;
        if (!YardInventoryArt.Apply(border, "window/window_frame_9slice", true))
        {
            panelBg = Box(panel, "Background", t.borderWidth, t.borderWidth,
                panelW - 2f * t.borderWidth, panelH - 2f * t.borderWidth, t.backgroundColor);
        }

        rows[0] = MakeBarRow(0, "health", "Health", "H", new Color(0.80f, 0.22f, 0.20f, 1f));
        rows[1] = MakeBarRow(1, "stamina", "Stamina", "S", new Color(0.45f, 0.72f, 0.34f, 1f));
        rows[2] = MakeBarRow(2, "mana", "Mana", "M", new Color(0.26f, 0.52f, 0.88f, 1f));
        rows[2].root.SetActive(false);

        for (int i = 0; i < 8; i++)
            badges.Add(MakeBadgeSlot(i));

        // High-contrast tooltip, sized to its text.
        float tipW = 380f;
        float tipH = 130f;
        Image tipBorder = Box(hudRoot, "Tooltip", 0f, 0f, tipW, tipH, new Color(0.86f, 0.76f, 0.58f, 1f));
        tooltip = tipBorder.rectTransform;
        tooltip.anchorMin = tooltip.anchorMax = new Vector2(1f, 1f);
        tooltip.pivot = new Vector2(1f, 1f);
        tooltip.anchoredPosition = new Vector2(0f, -(panelH + 8f));
        tooltipBg = Box(tooltip, "Background", 2f, 2f, tipW - 4f, tipH - 4f, new Color(0.07f, 0.05f, 0.04f, 0.98f));
        tooltipText = Label(tooltip, "Text", TipPadding, TipPadding, tipW - 2f * TipPadding, tipH - 2f * TipPadding,
            21, TextAnchor.UpperLeft, new Color(1f, 0.97f, 0.89f, 1f));
        tooltipText.fontStyle = FontStyle.Bold;
        tooltip.gameObject.SetActive(false);

        Refresh();
    }

    BarRow MakeBarRow(int index, string key, string displayName, string letter, Color fallbackColor)
    {
        float y = (NativeRowYStart + index * NativeRowStep) * NativeScale;
        float rowH = NativeRowStep * NativeScale;
        float panelW = NativeWidth * NativeScale;
        var row = new BarRow
        {
            key = key,
            displayName = displayName,
            letter = letter,
            fallbackColor = fallbackColor
        };

        row.root = new GameObject("Row_" + key, typeof(RectTransform));
        row.root.transform.SetParent(panel, false);
        Place((RectTransform)row.root.transform, 0f, y, panelW, rowH);

        float iconSize = NativeIconSize * NativeScale;
        float iconX = NativeIconX * NativeScale;
        row.icon = Box(row.root.transform, "Icon", iconX, 0f, iconSize, iconSize, fallbackColor);
        row.iconLetter = Label(row.icon.transform, "Letter", 0f, 0f, iconSize, iconSize, 15, TextAnchor.MiddleCenter, t.iconTextColor);
        AddOutline(row.iconLetter);
        row.iconLetter.text = letter;

        Sprite iconSprite = YardInventoryArt.GetStatus("icon_" + key);
        if (iconSprite != null)
        {
            row.icon.sprite = iconSprite;
            row.icon.color = Color.white;
            row.iconLetter.gameObject.SetActive(false);
        }

        float barX = NativeBarX * NativeScale;
        float barY = NativeBarYOffset * NativeScale;
        float barW = NativeBarW * NativeScale;
        float barH = NativeBarH * NativeScale;

        Sprite frameSprite = YardInventoryArt.GetStatus("bar_frame_compact_9slice");
        if (frameSprite == null) frameSprite = YardInventoryArt.GetStatus("bar_frame_9slice");
        if (frameSprite != null)
        {
            Image frameImg = Box(row.root.transform, "Frame", barX, barY, barW, barH, Color.white);
            frameImg.sprite = frameSprite;
            frameImg.type = Image.Type.Sliced;
        }
        float inset = frameSprite != null ? 2f * NativeScale : 1f;
        float trackW = Mathf.Max(2f, barW - 2f * inset);
        float trackH = Mathf.Max(2f, barH - 2f * inset);
        Image track = Box(row.root.transform, "Track", barX + inset, barY + inset, trackW, trackH, t.trackColor);
        Sprite bgSprite = YardInventoryArt.GetStatus("bar_bg");
        if (bgSprite != null)
        {
            track.sprite = bgSprite;
            track.color = Color.white;
        }
        row.barTrack = track.rectTransform;
        row.bar = Box(track.transform, "Fill", 0f, 0f, trackW, trackH, fallbackColor);

        // Keep the number inside the bar's fill area, clear of the bar frame.
        row.value = Label(row.root.transform, "Value", barX + inset + 4f, barY + inset, trackW - 8f, trackH,
            13, TextAnchor.MiddleCenter, new Color(1f, 0.98f, 0.92f, 1f));
        row.value.fontStyle = FontStyle.Bold;
        row.value.horizontalOverflow = HorizontalWrapMode.Overflow;
        AddOutline(row.value);
        Shadow shadow = row.value.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 1f);
        shadow.effectDistance = new Vector2(0f, -1f);
        row.value.GetComponent<Outline>().effectDistance = new Vector2(1f, -1f);
        return row;
    }

    BadgeSlot MakeBadgeSlot(int index)
    {
        float size = NativeWarnSize * NativeScale;
        Image img = Box(hudRoot, "WarnBadge_" + index, 0f, 0f, size, size, YellowColor);
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        Text letter = Label(img.transform, "Letter", 0f, 0f, size, size, 14, TextAnchor.MiddleCenter, t.iconTextColor);
        AddOutline(letter);
        img.gameObject.SetActive(false);

        return new BadgeSlot { rt = rt, img = img, letter = letter };
    }

    void Update()
    {
        Refresh();
    }

    void Refresh()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;

        YardMana mana = YardMana.Current;
        bool unlockMana = mana != null && mana.Unlocked;
        if (unlockMana != showingMana)
        {
            showingMana = unlockMana;
            rows[2].root.SetActive(showingMana);
            float h = (showingMana ? NativeHeightWithMana : NativeHeightNoMana) * NativeScale;
            float w = NativeWidth * NativeScale;
            panel.sizeDelta = new Vector2(w, h);
            hudRoot.sizeDelta = new Vector2(w, h);
            CurrentHudWidth = w;
            CurrentHudHeight = h;
            if (panelBg != null)
                panelBg.rectTransform.sizeDelta = new Vector2(w - 2f * t.borderWidth, h - 2f * t.borderWidth);
        }

        // 0: Health
        UpdateBar(rows[0], player.Health, player.maxHealth,
            "Health: " + player.Health + " / " + player.maxHealth + " (" + Pct(player.Health, player.maxHealth) + "%)");

        // 1: Stamina
        float stam = player.Stamina != null ? player.Stamina.Current : 0f;
        float stamMax = player.Stamina != null ? player.Stamina.Max : 100f;
        string stamNote = player.Stamina != null && player.Stamina.Winded ? "\nWinded — wait to recover." : "";
        UpdateBar(rows[1], stam, stamMax,
            "Stamina: " + Mathf.RoundToInt(stam) + " / " + Mathf.RoundToInt(stamMax) + " (" + Pct(stam, stamMax) + "%)" + stamNote);

        // 2: Mana (only when unlocked)
        if (showingMana && mana != null)
        {
            UpdateBar(rows[2], mana.Value, mana.Max,
                "Mana: " + Mathf.RoundToInt(mana.Value) + " / " + Mathf.RoundToInt(mana.Max) + " (" + Pct(mana.Value, mana.Max) + "%)");
        }

        RefreshWarnings();
        UpdateTooltip();
    }

    void UpdateBar(BarRow row, float value, float max, string tip)
    {
        float frac = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        WarningLevel lvl = StatWarningLevel(value, max);
        row.bar.rectTransform.sizeDelta = new Vector2(row.barTrack.sizeDelta.x * frac, row.barTrack.sizeDelta.y);

        string fillName = lvl == WarningLevel.Red ? "bar_fill_warning_red"
            : lvl == WarningLevel.Yellow ? "bar_fill_warning_yellow"
            : "bar_fill_" + row.key;
        Sprite fillSprite = YardInventoryArt.GetStatus(fillName);
        if (fillSprite == null && lvl != WarningLevel.None)
            fillSprite = YardInventoryArt.GetStatus("bar_fill_" + row.key);

        if (fillSprite != null)
        {
            row.bar.sprite = fillSprite;
            row.bar.color = Color.white;
        }
        else
        {
            row.bar.sprite = null;
            row.bar.color = lvl == WarningLevel.Red ? RedColor : lvl == WarningLevel.Yellow ? YellowColor : row.fallbackColor;
        }

        string text = Mathf.RoundToInt(value).ToString();
        if (row.value.text != text) row.value.text = text;
        row.tip = tip;
    }

    void RefreshWarnings()
    {
        activeWarnings.Clear();

        // Survival stats (30% yellow, 10% red)
        AddStatWarning("hunger", "F", player.Hunger, player.maxHunger, "Hungry", "Starving", false,
            "Hunger", "Health drains while starving. Eat food to recover.");
        AddStatWarning("thirst", "T", player.Thirst, player.maxThirst, "Thirsty", "Dehydrated", false,
            "Thirst", "Health drains while dehydrated. Drink water to recover.");
        AddStatWarning("sleep", "Z", player.Sleep, player.maxSleep, "Tired", "Exhausted", false,
            "Sleep", "Exhaustion slows movement and drains health. Sleep beside a lit campfire or bed at night.");

        YardWarmth warmth = YardWarmth.Current;
        if (warmth != null)
            AddStatWarning("warmth", "W", warmth.Value, warmth.Max, "Cold", "Freezing", false,
                "Warmth", "Health drains when freezing. Warm up by a lit campfire.");

        YardClean clean = YardClean.Current;
        if (clean != null)
        {
            AddStatWarning("cleanliness", "C", clean.Value, clean.Max, "Dirty", "Filthy", true,
                "Cleanliness", "Low cleanliness risks illness. Wash in natural water.");
            if (clean.IsIll)
            {
                activeWarnings.Add(new ActiveWarning
                {
                    key = "illness",
                    letter = "!",
                    level = WarningLevel.Red,
                    growsAtRed = false,
                    tip = "Ill\nMaximum stamina is reduced.\nRemaining: " +
                        Mathf.CeilToInt(clean.IllnessMinutesLeft / 60f) + " game hour(s)."
                });
            }
        }

        YardMind mind = YardMind.Current;
        if (mind != null)
            AddStatWarning("mental", "M", mind.Value, mind.Max, "Uneasy", "Distressed", true,
                "Mental State", "Low mental state slows mana regen and drains stamina faster.");

        YardWounds wounds = YardWounds.Current;
        if (wounds != null && wounds.Any)
        {
            bool severe = wounds.HasCut || (wounds.HasFracture && !wounds.FractureSplinted);
            activeWarnings.Add(new ActiveWarning
            {
                key = "wound",
                letter = "W",
                level = severe ? WarningLevel.Red : WarningLevel.Yellow,
                growsAtRed = false,
                isWound = true,
                tip = "Injuries (" + wounds.TotalInjuryCount() + ")\n" + wounds.HudText().Trim() + "\nOpen Inventory > Health for details."
            });
        }

        // Red priority: red badges closest to the HUD panel, then yellow badges.
        activeWarnings.Sort((a, b) => b.level.CompareTo(a.level));

        bool pulseBeat = Mathf.Sin(Time.unscaledTime * 5.5f) > 0f;
        float panelW = NativeWidth * NativeScale;
        float gap = NativeWarnGap * NativeScale;
        float step = NativeWarnStep * NativeScale;
        float baseSize = NativeWarnSize * NativeScale;
        float growSize = NativeWarnGrowSize * NativeScale;
        float rowCenterY = (NativeRowYStart + NativeIconSize * 0.5f) * NativeScale;

        for (int i = 0; i < badges.Count; i++)
        {
            BadgeSlot slot = badges[i];
            if (i >= activeWarnings.Count)
            {
                if (slot.img.gameObject.activeSelf) slot.img.gameObject.SetActive(false);
                slot.tip = null;
                continue;
            }

            ActiveWarning w = activeWarnings[i];
            if (!slot.img.gameObject.activeSelf) slot.img.gameObject.SetActive(true);

            bool isRed = w.level == WarningLevel.Red;
            float size = (isRed && w.growsAtRed) ? growSize : baseSize;
            float centerX = -(panelW + gap + baseSize * 0.5f + i * step);
            slot.rt.anchoredPosition = new Vector2(centerX, -rowCenterY);
            slot.rt.sizeDelta = new Vector2(size, size);
            float pulseScale = (isRed && w.growsAtRed && pulseBeat) ? 1.07f : 1f;
            slot.rt.localScale = new Vector3(pulseScale, pulseScale, 1f);
            slot.hitRect = new Rect(centerX - size * 0.5f, -rowCenterY - size * 0.5f, size, size);
            slot.tip = w.tip;

            Sprite sp = ResolveWarningSprite(w, pulseBeat);
            if (sp != null)
            {
                slot.img.sprite = sp;
                slot.img.color = Color.white;
                if (slot.letter.gameObject.activeSelf) slot.letter.gameObject.SetActive(false);
            }
            else
            {
                slot.img.sprite = null;
                slot.img.color = isRed
                    ? (pulseBeat ? new Color(0.82f, 0.38f, 0.34f, 1f) : RedColor)
                    : YellowColor;
                if (!slot.letter.gameObject.activeSelf) slot.letter.gameObject.SetActive(true);
                slot.letter.text = w.letter;
                slot.letter.rectTransform.sizeDelta = new Vector2(size, size);
            }
        }
    }

    static Sprite ResolveWarningSprite(ActiveWarning w, bool pulseBeat)
    {
        if (w.isWound) return YardInventoryArt.GetStatus("icon_wound");
        if (w.level == WarningLevel.Yellow)
            return YardInventoryArt.GetStatus("warning_" + w.key + "_yellow");

        // Red badge: pulses. Cleanliness and mental use *_red_grow at red.
        if (w.growsAtRed)
        {
            Sprite grow = YardInventoryArt.GetStatus("warning_" + w.key + "_red_grow");
            if (grow != null) return grow;
        }
        if (pulseBeat)
        {
            Sprite pulse = YardInventoryArt.GetStatus("warning_" + w.key + "_red_pulse");
            if (pulse != null) return pulse;
        }
        return YardInventoryArt.GetStatus("warning_" + w.key + "_red");
    }

    void AddStatWarning(string key, string letter, float value, float max, string yellowLabel, string redLabel,
        bool growsAtRed, string displayName, string hint)
    {
        WarningLevel lvl = StatWarningLevel(value, max);
        if (lvl == WarningLevel.None) return;
        string label = lvl == WarningLevel.Red ? redLabel : yellowLabel;
        string tip = label + "\n" + displayName + ": " + Mathf.RoundToInt(value) + " / " + Mathf.RoundToInt(max) +
            " (" + Pct(value, max) + "%)\n" + hint;
        activeWarnings.Add(new ActiveWarning
        {
            key = key,
            letter = letter,
            level = lvl,
            growsAtRed = growsAtRed,
            tip = tip
        });
    }

    void UpdateTooltip()
    {
        string tip = null;
        if (!YardPauseMenu.IsOpen && !YardWorldMap.BlocksInput && !YardDeath.InDeath && !YardSleep.IsSleeping)
        {
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRoot, Input.mousePosition, null, out local))
            {
                // Check warning badges first.
                for (int i = 0; i < badges.Count; i++)
                {
                    BadgeSlot slot = badges[i];
                    if (slot.tip == null || !slot.img.gameObject.activeSelf) continue;
                    if (InRect(slot.hitRect, local))
                    {
                        tip = slot.tip;
                        break;
                    }
                }

                // Check HUD bars.
                if (tip == null)
                {
                    float w = panel.sizeDelta.x;
                    float h = panel.sizeDelta.y;
                    if (local.x >= -w && local.x <= 0f && local.y <= 0f && local.y >= -h)
                    {
                        float fromTop = -local.y - NativeRowYStart * NativeScale;
                        int rowIdx = Mathf.FloorToInt(fromTop / (NativeRowStep * NativeScale));
                        int visibleRows = showingMana ? 3 : 2;
                        if (rowIdx >= 0 && rowIdx < visibleRows)
                            tip = rows[rowIdx].tip;
                    }
                }
            }
        }

        bool show = !string.IsNullOrEmpty(tip);
        if (tooltip.gameObject.activeSelf != show) tooltip.gameObject.SetActive(show);
        if (show)
        {
            tooltip.SetAsLastSibling();
            float scale = hudCanvas != null && hudCanvas.scaleFactor > 0.0001f ? hudCanvas.scaleFactor : 1f;
            const float margin = 8f;
            float tipW = Mathf.Min(380f, Mathf.Max(1f, (Screen.width - 2f * margin) / scale));
            tooltipText.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, tipW - 2f * TipPadding), tooltipText.rectTransform.sizeDelta.y);
            if (tooltipText.text != tip) tooltipText.text = tip;
            float textH = Mathf.Ceil(tooltipText.preferredHeight);
            float tipH = Mathf.Min(textH + 2f * TipPadding, Mathf.Max(1f, (Screen.height - 2f * margin) / scale));
            tooltip.sizeDelta = new Vector2(tipW, tipH);
            tooltipBg.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, tipW - 4f), Mathf.Max(0f, tipH - 4f));
            tooltipText.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, tipW - 2f * TipPadding), Mathf.Max(1f, tipH - 2f * TipPadding));

            float hudRight = Screen.width + hudRoot.anchoredPosition.x * scale;
            float hudTop = -hudRoot.anchoredPosition.y * scale;
            float w = tipW * scale;
            float h = tipH * scale;
            float left = hudRight - w;
            float top = hudTop + (panel.sizeDelta.y + 8f) * scale;
            if (YardTime.Current != null)
            {
                Rect clock = YardTime.ClockScreenRect();
                if (left < clock.x + clock.width && left + w > clock.x &&
                    top < clock.y + clock.height + margin && top + h > clock.y)
                    top = Mathf.Max(top, clock.y + clock.height + margin);
            }
            left = Mathf.Clamp(left, margin, Mathf.Max(margin, Screen.width - margin - w));
            top = Mathf.Clamp(top, margin, Mathf.Max(margin, Screen.height - margin - h));
            tooltip.anchoredPosition = new Vector2((left + w - hudRight) / scale, -(top - hudTop) / scale);
        }
    }

    static bool InRect(Rect r, Vector2 p)
    {
        return p.x >= r.x && p.x <= r.x + r.width && p.y >= r.y && p.y <= r.y + r.height;
    }

    static int Pct(float value, float max)
    {
        return max > 0f ? Mathf.RoundToInt(Mathf.Clamp01(value / max) * 100f) : 0;
    }

    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void AddOutline(Text text)
    {
        if (text == null) return;
        Outline outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.04f, 0.03f, 1f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
    }

    static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        Place(image.rectTransform, x, y, w, h);
        return image;
    }

    Text Label(Transform parent, string name, float x, float y, float w, float h, int size, TextAnchor align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        Place(text.rectTransform, x, y, w, h);
        return text;
    }
}
