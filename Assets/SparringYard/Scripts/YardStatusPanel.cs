using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Compact survival panel. Placeholder icons stay in use until StatusUI art is approved.
public class YardStatusPanel : MonoBehaviour
{
    static readonly string[] Keys = { "health", "hunger", "thirst", "stamina", "warmth", "cleanliness", "mental", "sleep" };
    static readonly string[] Names = { "Health", "Hunger", "Thirst", "Stamina", "Warmth", "Cleanliness", "Mental state", "Sleep" };
    static readonly string[] Letters = { "H", "F", "T", "S", "W", "C", "M", "Z" };

    class Row
    {
        public GameObject root;
        public Image icon;
        public Image bar;
        public bool hasCozyFill;
        public Text letter;
        public Text value;
        public string tip;
        public readonly Sprite[] art = new Sprite[3];
    }

    YardTuning.StatusPanelGroup t;
    RectTransform panel;
    RectTransform tooltip;
    Text tooltipText;
    Font font;
    TopDownWalker player;
    readonly Row[] rows = new Row[8];
    Row wound;
    Row notoriety;
    Row illness;

    void Start()
    {
        t = YardTuning.Current.statusPanel ?? new YardTuning.StatusPanelGroup();
        if (YardCozyArt.UiEnabled)
        {
            // The cozy 9-slice frame draws a ~37 px border, so keep content inside it and make bars tall enough to read.
            t = JsonUtility.FromJson<YardTuning.StatusPanelGroup>(JsonUtility.ToJson(t, false));
            t.padding = Mathf.Max(t.padding, 40f);
            t.rowHeight = Mathf.Max(t.rowHeight, 32f);
            // Main frame is 12 px tall drawn at 2x.
            t.barHeight = 24f;
            t.width = Mathf.Max(t.width, 230f) + 64f;
            t.textColor = new Color(0.20f, 0.12f, 0.06f, 1f);
        }
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("StatusPanelCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = t.sortingOrder;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = t.referenceResolution;
        scaler.matchWidthOrHeight = t.scaleMatch;
        canvasGo.AddComponent<GraphicRaycaster>();

        float height = t.padding * 2f + t.rowHeight * (rows.Length + 1) + t.gap;
        Image border = Box(canvasGo.transform, "StatusPanel", 0f, 0f, t.width, height, t.borderColor);
        panel = border.rectTransform;
        panel.anchorMin = panel.anchorMax = t.anchor;
        panel.pivot = new Vector2(t.anchor.x, 1f);
        panel.anchoredPosition = t.position;
        border.raycastTarget = true;
        if (!YardInventoryArt.Apply(border, "window/window_frame_9slice", true))
        {
            Box(panel, "Background", t.borderWidth, t.borderWidth,
                t.width - 2f * t.borderWidth, height - 2f * t.borderWidth, t.backgroundColor);
        }

        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = MakeStat(i);
        }
        float indicatorY = t.padding + t.rowHeight * rows.Length + t.gap;
        float indicatorStep = IconSize() + t.indicatorTextWidth + t.indicatorSpacing * 2f;
        wound = MakeIndicator("wound", "W", t.padding, indicatorY);
        illness = MakeIndicator("illness", "!", t.padding + indicatorStep, indicatorY);
        notoriety = MakeIndicator("notoriety", "N", t.padding + indicatorStep * 2f, indicatorY);

        // Tooltip grows away from the screen edge, to the left for the default top-right panel.
        bool leftSide = t.anchor.x < 0.5f;
        Image tipBorder = Box(panel, "Tooltip", 0f, 0f, t.tooltipWidth, t.tooltipHeight, t.borderColor);
        tooltip = tipBorder.rectTransform;
        tooltip.anchorMin = tooltip.anchorMax = new Vector2(leftSide ? 1f : 0f, 1f);
        tooltip.pivot = new Vector2(leftSide ? 0f : 1f, 1f);
        if (!YardInventoryArt.Apply(tipBorder, "extras/tooltip_9slice", true))
        {
            Box(tooltip, "Background", t.borderWidth, t.borderWidth,
                t.tooltipWidth - 2f * t.borderWidth, t.tooltipHeight - 2f * t.borderWidth, t.backgroundColor);
        }
        tooltipText = Label(tooltip, "Text", t.padding, t.padding,
            t.tooltipWidth - 2f * t.padding, t.tooltipHeight - 2f * t.padding,
            t.tooltipFontSize, TextAnchor.UpperLeft, t.textColor);
        tooltip.gameObject.SetActive(false);
        Refresh();
    }

    float IconSize() { return t.smallIcons ? 16f : 24f; }

    Row MakeStat(int i)
    {
        float y = t.padding + i * t.rowHeight;
        var row = new Row();
        row.root = new GameObject(Names[i], typeof(RectTransform));
        row.root.transform.SetParent(panel, false);
        Place((RectTransform)row.root.transform, 0f, y, t.width, t.rowHeight);
        float size = IconSize();
        row.icon = Box(row.root.transform, "Icon", t.padding, (t.rowHeight - size) / 2f, size, size, t.normalColor);
        row.letter = Label(row.icon.transform, "Letter", 0f, 0f, size, size, t.iconFontSize, TextAnchor.MiddleCenter, t.iconTextColor);
        AddLetterOutline(row.letter);
        row.letter.text = Letters[i];
        float barX = t.padding + size + t.gap;
        float barWidth = Mathf.Max(1f, t.width - barX - t.gap - t.valueWidth - t.padding);
        float barY = (t.rowHeight - t.barHeight) / 2f;
        Sprite cozyFrame = YardInventoryArt.GetStatus("bar_frame_9slice");
        bool mainFrame = cozyFrame != null;
        if (cozyFrame == null) cozyFrame = YardInventoryArt.GetStatus("bar_frame_compact_9slice");
        // The frames have dark solid centers, so draw the frame first and the background and fill on top.
        if (cozyFrame != null)
        {
            Image frameImg = Box(row.root.transform, "Frame", barX, barY, barWidth, t.barHeight, Color.white);
            frameImg.sprite = cozyFrame;
            frameImg.type = Image.Type.Sliced;
        }
        // Fill area starts at 3 (main) or 2 (compact) art px, drawn at 2x.
        float inset = cozyFrame == null ? 0f : mainFrame ? 6f : 4f;
        Image track = Box(row.root.transform, "Track", barX + inset, barY + inset, barWidth - 2f * inset, t.barHeight - 2f * inset, t.trackColor);
        Sprite cozyBg = YardInventoryArt.GetStatus("bar_bg");
        if (cozyBg != null) { track.sprite = cozyBg; track.color = Color.white; track.type = Image.Type.Simple; }
        row.bar = Box(track.transform, "Fill", 0f, 0f, barWidth - 2f * inset, t.barHeight - 2f * inset, t.normalColor);
        Sprite cozyFill = YardInventoryArt.GetStatus("bar_fill_" + Keys[i]);
        if (cozyFill != null) { row.bar.sprite = cozyFill; row.bar.color = Color.white; row.bar.type = Image.Type.Simple; row.hasCozyFill = true; }
        else if (YardCozyArt.UiEnabled) { row.bar.color = t.normalColor; row.hasCozyFill = false; }
        row.value = Label(row.root.transform, "Value", t.width - t.padding - t.valueWidth, 0f,
            t.valueWidth, t.rowHeight, t.fontSize, TextAnchor.MiddleRight, t.textColor);
        LoadArt(row, Keys[i]);
        return row;
    }

    Row MakeIndicator(string key, string letter, float x, float y)
    {
        var row = new Row();
        row.root = new GameObject(key, typeof(RectTransform));
        row.root.transform.SetParent(panel, false);
        Place((RectTransform)row.root.transform, x, y, IconSize() + t.indicatorTextWidth, t.rowHeight);
        float size = IconSize();
        row.icon = Box(row.root.transform, "Icon", 0f, (t.rowHeight - size) / 2f, size, size, t.lowColor);
        row.letter = Label(row.icon.transform, "Letter", 0f, 0f, size, size, t.iconFontSize, TextAnchor.MiddleCenter, t.iconTextColor);
        AddLetterOutline(row.letter);
        row.letter.text = letter;
        row.value = Label(row.root.transform, "Count", size + t.indicatorSpacing, 0f,
            t.indicatorTextWidth, t.rowHeight, t.fontSize, TextAnchor.MiddleLeft, t.textColor);
        LoadArt(row, key);
        row.root.SetActive(false);
        return row;
    }

    void LoadArt(Row row, string key)
    {
        Sprite cozyIcon = YardInventoryArt.GetStatus("icon_" + key);
        if (cozyIcon != null)
        {
            row.art[0] = cozyIcon;
            row.art[1] = cozyIcon;
            row.art[2] = cozyIcon;
            return;
        }
        if (!t.useApprovedStatusArt) return;
        string[] states = { "", "_low", "_crit" };
        string size = t.smallIcons ? "_16" : "_24";
        Sprite normal = Resources.Load<Sprite>("StatusUI/icon_" + key + size);
        row.art[0] = normal;
        for (int i = 1; i < states.Length; i++)
        {
            Sprite sprite = Resources.Load<Sprite>("StatusUI/icon_" + key + states[i] + size);
            row.art[i] = sprite != null ? sprite : normal;
        }
    }

    void Update()
    {
        if (panel != null) Refresh();
    }

    void Refresh()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        bool visible = player != null;
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        if (!visible) return;

        YardTuning tune = YardTuning.Current;
        YardWounds wounds = YardWounds.Current;
        YardClean clean = YardClean.Current;
        YardWarmth warm = YardWarmth.Current;
        YardMind mind = YardMind.Current;
        YardStamina stamina = player.Stamina;

        int s = Level(player.Health, player.maxHealth);
        SetStat(0, player.Health, player.maxHealth, s,
            s == 0 ? "Healthy" : s == 1 ? "Injured" : "Gravely injured",
            player.Health <= 0 ? "You have died." : s == 0 ? "No health penalty." : "Heal with a potion or sleep beside a lit campfire.");

        s = Level(player.Hunger, player.maxHunger);
        bool starving = player.Hunger <= tune.survival.starvationThreshold;
        if (starving) s = 2;
        bool lowHunger = player.Hunger <= tune.stamina.lowThreshold;
        if (lowHunger && s == 0) s = 1;
        SetStat(1, player.Hunger, player.maxHunger, s,
            starving ? "Starving" : s > 0 ? "Hungry" : "Fed",
            (starving ? "Losing health. " : "") + (lowHunger ? "Maximum stamina is reduced. " : "") +
            (starving || lowHunger ? "Eat food to recover." : "No hunger penalty."));

        s = Level(player.Thirst, player.maxThirst);
        bool dehydrated = player.Thirst <= tune.survival.starvationThreshold;
        if (dehydrated) s = 2;
        SetStat(2, player.Thirst, player.maxThirst, s,
            dehydrated ? "Dehydrated" : s > 0 ? "Thirsty" : "Hydrated",
            dehydrated ? "Losing health. Refill your water skin at natural water and drink." :
            s > 0 ? "Drink from your water skin, or refill it at natural water." : "No thirst penalty.");

        if (stamina != null)
        {
            float baseMax = tune.stamina.maxStamina;
            s = Level(stamina.Current, baseMax);
            if (stamina.Winded) s = 2;
            SetStat(3, stamina.Current, baseMax, s,
                stamina.Winded ? "Winded" : s > 0 ? "Tired" : "Ready",
                stamina.Winded ? "Cannot attack, block or run until stamina recovers." :
                "Attacks, blocking, gathering and running use stamina. Current maximum: " +
                Mathf.RoundToInt(stamina.Max) + ".");
        }
        else SetStat(3, 0f, 1f, 0, "Unavailable", "Stamina is not available.");

        float warmth = warm != null ? warm.Value : 0f;
        float warmthMax = warm != null ? warm.Max : 1f;
        s = warm != null ? Level(warmth, warmthMax) : 0;
        if (warm != null && warm.IsCold && s == 0) s = 1;
        if (warm != null && warm.IsFreezing) s = 2;
        SetStat(4, warmth, warmthMax, s,
            warm == null ? "Unavailable" : warm.IsFreezing ? "Freezing" : warm.IsCold ? "Cold" : s > 0 ? "Cooling" : "Warm",
            warm != null && warm.IsFreezing ? "Losing health. Stand near a lit campfire." :
            s > 0 ? "Warm up beside a lit campfire or wear a warm cloak." : "No warmth penalty.");

        float cleanliness = clean != null ? clean.Value : 0f;
        s = clean != null ? Level(cleanliness, clean.Max) : 0;
        if (clean != null && (clean.IsDirty || clean.ShowIndicator) && s == 0) s = 1;
        SetStat(5, cleanliness, clean != null ? clean.Max : 1f, s,
            clean == null ? "Unavailable" : clean.IsDirty ? "Dirty" : clean.ShowIndicator || s > 0 ? "Grimy" : "Clean",
            clean != null && clean.IsDirty ? "Higher risk of illness and worse merchant prices. Wash in natural water." :
            s > 0 ? "Wash in natural water to get clean." : "No cleanliness penalty.");

        float mental = mind != null ? mind.Value : 0f;
        s = mind != null ? Level(mental, mind.Max) : 0;
        if (mind != null && mind.IsUneasy && s == 0) s = 1;
        if (mind != null && mind.IsLow) s = 2;
        SetStat(6, mental, mind != null ? mind.Max : 1f, s,
            mind != null ? mind.StateLabel : "Unavailable",
            mind != null && mind.IsLow ? "Aim wobbles and stamina drains faster. Campfires, cooked food and sleep help." :
            "Campfires, cooked food and sleep improve mental state.");

        s = Level(player.Sleep, player.maxSleep);
        if (player.Exhausted) s = 2;
        else if (player.Sleep <= tune.stamina.lowThreshold && s == 0) s = 1;
        SetStat(7, player.Sleep, player.maxSleep, s,
            player.Exhausted ? "Exhausted" : s > 0 ? "Sleepy" : "Rested",
            player.Exhausted ? "Moving slower. Sleep at night beside a lit campfire or in a bed." :
            player.Sleep <= tune.stamina.lowThreshold ? "Maximum stamina is reduced. Sleep at night to recover." :
            s > 0 ? "Sleep at night to recover." : "No sleep penalty.");

        int cuts = wounds != null && wounds.HasCut ? 1 : 0;
        int count = wounds == null ? 0 : cuts + (wounds.HasBruise ? 1 : 0) + (wounds.HasFracture ? 1 : 0);
        bool wounded = wounds != null && wounds.Any;
        wound.root.SetActive(wounded);
        if (wounded)
        {
            int ws = wounds.HasFracture && !wounds.FractureSplinted ? 2 : 1;
            PaintIndicator(wound, ws, count.ToString());
            wound.tip = "Wound\n" + wounds.HudText().Trim() +
                "\n" + (cuts > 0 ? "Bleeding loses health; use a bandage. " : "") +
                (wounds.HasBruise ? "Bruises slow movement. " : "") +
                (wounds.HasFracture && !wounds.FractureSplinted ? "Fracture slows movement and prevents running; use a splint." : "");
        }

        bool ill = clean != null && clean.IsIll;
        illness.root.SetActive(ill);
        if (ill)
        {
            PaintIndicator(illness, 1, "");
            illness.tip = "Ill\nMaximum stamina is reduced.\nRemaining: " +
                Mathf.CeilToInt(clean.IllnessMinutesLeft / 60f) + " game hour(s).";
        }

        bool notorious = YardTuning.ForestOnly.notoriety && YardNotoriety.Value > 0f;
        if (notoriety != null)
        {
            notoriety.root.SetActive(notorious);
            if (notorious)
            {
                PaintIndicator(notoriety, YardNotoriety.RefusesService ? 2 : YardNotoriety.IsKnownCriminal ? 1 : 0,
                    Mathf.RoundToInt(YardNotoriety.Value).ToString());
                notoriety.tip = "Notoriety\n" + YardNotoriety.StatusText();
            }
        }

        UpdateTooltip();
    }

    int Level(float value, float max)
    {
        float frac = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        if (frac <= t.criticalThreshold) return 2;
        if (frac <= t.lowThreshold) return 1;
        return 0;
    }

    Color StateColor(int state)
    {
        return state == 2 ? t.criticalColor : state == 1 ? t.lowColor : t.normalColor;
    }

    void SetStat(int i, float value, float max, int state, string name, string effect)
    {
        Row row = rows[i];
        float frac = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        float full = Mathf.Max(1f, t.width - (t.padding + IconSize() + t.gap) - t.gap - t.valueWidth - t.padding);
        RectTransform fillParent = row.bar.rectTransform.parent as RectTransform;
        if (YardCozyArt.UiEnabled && fillParent != null)
            row.bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, fillParent.sizeDelta.x * frac), fillParent.sizeDelta.y);
        else
            row.bar.rectTransform.sizeDelta = new Vector2(full * frac, t.barHeight);
        row.bar.color = row.hasCozyFill ? Color.white : StateColor(state);
        PaintIcon(row, state);
        string text = Mathf.RoundToInt(value).ToString();
        if (row.value.text != text) row.value.text = text;
        row.tip = Names[i] + ": " + name + "\n" + effect;
    }

    void PaintIcon(Row row, int state)
    {
        Sprite sprite = row.art[state];
        row.icon.sprite = sprite;
        row.icon.color = sprite != null ? t.artTint : StateColor(state);
        bool placeholder = sprite == null;
        if (row.letter.gameObject.activeSelf != placeholder) row.letter.gameObject.SetActive(placeholder);
    }

    void PaintIndicator(Row row, int state, string value)
    {
        PaintIcon(row, state);
        if (row.value.text != value) row.value.text = value;
    }

    void UpdateTooltip()
    {
        string tip = null;
        float top = 0f;
        if (!YardPauseMenu.IsOpen && !YardWorldMap.BlocksInput && !YardDeath.InDeath && !YardSleep.IsSleeping)
        {
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, Input.mousePosition, null, out local))
            {
                float x = local.x - panel.rect.x;
                float y = panel.rect.y + panel.rect.height - local.y;
                if (x >= t.padding && x <= t.width - t.padding)
                {
                    float ry = y - t.padding;
                    if (ry >= 0f && ry < t.rowHeight * rows.Length && t.rowHeight > 0f)
                    {
                        int index = Mathf.FloorToInt(ry / t.rowHeight);
                        tip = rows[index].tip;
                        top = t.padding + index * t.rowHeight;
                    }
                    float iy = t.padding + t.rowHeight * rows.Length + t.gap;
                    float step = IconSize() + t.indicatorTextWidth + t.indicatorSpacing * 2f;
                    if (y >= iy && y < iy + t.rowHeight)
                    {
                        top = iy;
                        if (wound.root.activeSelf && x < t.padding + step) tip = wound.tip;
                        else if (illness.root.activeSelf && x >= t.padding + step && x < t.padding + 2f * step) tip = illness.tip;
                        else if (notoriety != null && notoriety.root.activeSelf && x >= t.padding + 2f * step && x < t.padding + 3f * step) tip = notoriety.tip;
                    }
                }
            }
        }

        bool show = !string.IsNullOrEmpty(tip);
        if (tooltip.gameObject.activeSelf != show) tooltip.gameObject.SetActive(show);
        if (show)
        {
            tooltipText.text = tip;
            float maxTop = Mathf.Max(0f, panel.sizeDelta.y - t.tooltipHeight);
            tooltip.anchoredPosition = new Vector2(t.anchor.x < 0.5f ? t.gap : -t.gap, -Mathf.Min(top, maxTop));
        }
    }

    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // Dark outline so the placeholder letters stay readable on green, yellow and red icons.
    static void AddLetterOutline(Text letter)
    {
        if (letter == null) return;
        Outline outline = letter.gameObject.AddComponent<Outline>();
        outline.effectColor = YardTuning.Current.statusPanel.iconOutlineColor;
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
