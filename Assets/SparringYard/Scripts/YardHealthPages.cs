using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Builds and updates the Health and Stats pages inside the Inventory window.
public class YardHealthPages : MonoBehaviour
{
    static readonly Color CozyInk = new Color(0.20f, 0.12f, 0.06f, 1f);
    static readonly Color LightInk = new Color(0.94f, 0.90f, 0.80f, 1f);
    static readonly Color YellowColor = new Color(0.949f, 0.808f, 0.180f, 1f);
    static readonly Color RedColor = new Color(0.729f, 0.204f, 0.165f, 1f);
    static readonly Color HealthyColor = new Color(0.45f, 0.72f, 0.34f, 1f);

    // Exact bounding boxes (x, y, w, h) in 88x150 native pixels from HealthUI/body_*_healthy.png.
    static readonly Rect[] PartRectsNative =
    {
        new Rect(29f, 2f, 30f, 34f),   // Head
        new Rect(28f, 34f, 32f, 66f),  // Torso
        new Rect(57f, 40f, 23f, 68f),  // LeftArm (character's left, viewer's right)
        new Rect(8f, 40f, 23f, 68f),   // RightArm (character's right, viewer's left)
        new Rect(44f, 96f, 21f, 54f),  // LeftLeg
        new Rect(23f, 96f, 21f, 54f),  // RightLeg
    };

    static readonly Vector2[] PartCentersNative =
    {
        new Vector2(44.0f, 19.0f),  // Head
        new Vector2(44.0f, 67.0f),  // Torso
        new Vector2(68.5f, 74.0f),  // LeftArm
        new Vector2(19.5f, 74.0f),  // RightArm
        new Vector2(54.5f, 123.0f), // LeftLeg
        new Vector2(33.5f, 123.0f), // RightLeg
    };

    class StatRowUi
    {
        public string key;
        public string displayName;
        public RectTransform rowRt;
        public Image icon;
        public Text iconLetter;
        public Text nameText;
        public Image barFill;
        public RectTransform barTrack;
        public Text valueText;
        public Text statusText;
        public Color fallbackColor;
        public string tip;
    }

    GameObject healthRoot;
    GameObject statsRoot;
    RectTransform healthRootRt;
    RectTransform statsRootRt;
    RectTransform bodyCanvasRt;
    Font font;
    bool cozyUi;
    int activeTab;

    readonly Image[] bodyPartImages = new Image[YardWounds.PartCount];
    readonly Image[] bodyFallbackImages = new Image[YardWounds.PartCount];
    readonly RectTransform[] woundPins = new RectTransform[YardWounds.PartCount];
    readonly Image[] woundPinIcons = new Image[YardWounds.PartCount];
    Text conditionTitle;
    Text treatHint;
    RectTransform conditionViewport;
    float conditionScroll;
    Text conditionBody;
    RectTransform healthTooltip;
    Text healthTooltipText;

    readonly StatRowUi[] statRows = new StatRowUi[9];
    RectTransform statsViewport;
    RectTransform statsContent;
    float statsScroll;
    float statsMaxScroll;
    RectTransform statsTooltip;
    Text statsTooltipText;

    public void Build(Transform backdrop, Font uiFont, float left, float top, float width, float height)
    {
        font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        cozyUi = YardCozyArt.UiEnabled;

        BuildHealthPage(backdrop, left, top, width, height);
        BuildStatsPage(backdrop, left, top, width, height);
        SetActiveTab(0);
    }

    public void SetActiveTab(int tab)
    {
        activeTab = tab;
        if (healthRoot != null) healthRoot.SetActive(tab == 1);
        if (statsRoot != null) statsRoot.SetActive(tab == 2);
        if (tab == 1 || tab == 2) Refresh();
    }

    void BuildHealthPage(Transform parent, float left, float top, float width, float height)
    {
        healthRoot = new GameObject("HealthPage", typeof(RectTransform));
        healthRoot.transform.SetParent(parent, false);
        healthRootRt = healthRoot.GetComponent<RectTransform>();
        PlaceTopLeft(healthRootRt, left, top, width, height);

        float gap = 12f;
        float bodyPanelW = Mathf.Floor((width - gap) * (226f / 439f));
        float condPanelW = Mathf.Max(120f, width - gap - bodyPanelW);
        Color ink = cozyUi ? CozyInk : LightInk;

        // Left: Body figure panel
        Image bodyPanel = MakePanel(healthRoot.transform, "BodyPanel", 0f, 0f, bodyPanelW, height);
        Text bodyTitle = MakeText(bodyPanel.transform, "BodyTitle", "Body Condition", 18, TextAnchor.MiddleCenter, ink);
        PlaceTopLeft(bodyTitle.rectTransform, 8f, 6f, bodyPanelW - 16f, 26f);

        float availW = bodyPanelW - 24f;
        float availH = height - 44f;
        float bodyScale = Mathf.Min(availW / 88f, availH / 150f);
        float canvasW = 88f * bodyScale;
        float canvasH = 150f * bodyScale;
        float canvasX = (bodyPanelW - canvasW) * 0.5f;
        float canvasY = 34f + (availH - canvasH) * 0.5f;

        var bodyGo = new GameObject("BodyCanvas", typeof(RectTransform));
        bodyGo.transform.SetParent(bodyPanel.transform, false);
        bodyCanvasRt = bodyGo.GetComponent<RectTransform>();
        PlaceTopLeft(bodyCanvasRt, canvasX, canvasY, canvasW, canvasH);

        // Stack all 6 body-part sprites on the same 88x150 canvas.
        for (int i = 0; i < YardWounds.PartCount; i++)
        {
            var part = (YardWounds.BodyPart)i;
            Image img = MakeBox(bodyCanvasRt, "Body_" + YardWounds.PartAssetKey(part), 0f, 0f, canvasW, canvasH, Color.white);
            img.preserveAspect = true;
            bodyPartImages[i] = img;

            Rect nr = PartRectsNative[i];
            Image fb = MakeBox(bodyCanvasRt, "Fallback_" + YardWounds.PartAssetKey(part),
                nr.x * bodyScale, nr.y * bodyScale, nr.width * bodyScale, nr.height * bodyScale, HealthyColor);
            bodyFallbackImages[i] = fb;
        }

        // Wound pins (18x18 native) + 16x16 wound icon centered on each body part.
        Sprite pinSprite = YardInventoryArt.GetHealth("wound_pin");
        float pinSize = 18f * bodyScale;
        float iconSize = 16f * bodyScale;
        for (int i = 0; i < YardWounds.PartCount; i++)
        {
            Vector2 c = PartCentersNative[i];
            Image pinImg = MakeBox(bodyCanvasRt, "WoundPin_" + i,
                c.x * bodyScale - pinSize * 0.5f, c.y * bodyScale - pinSize * 0.5f, pinSize, pinSize, RedColor);
            if (pinSprite != null)
            {
                pinImg.sprite = pinSprite;
                pinImg.color = Color.white;
            }
            woundPins[i] = pinImg.rectTransform;

            Image iconImg = MakeBox(pinImg.transform, "WoundIcon",
                (pinSize - iconSize) * 0.5f, (pinSize - iconSize) * 0.5f, iconSize, iconSize, Color.white);
            woundPinIcons[i] = iconImg;
            pinImg.gameObject.SetActive(false);
        }

        // Right: Condition & Wounds panel
        Image condPanel = MakePanel(healthRoot.transform, "ConditionPanel", bodyPanelW + gap, 0f, condPanelW, height);
        conditionTitle = MakeText(condPanel.transform, "ConditionTitle", "Condition & Wounds", 18, TextAnchor.MiddleLeft, ink);
        PlaceTopLeft(conditionTitle.rectTransform, 14f, 8f, condPanelW - 28f, 26f);

        Image conditionView = MakeBox(condPanel.transform, "ConditionViewport", 14f, 40f, condPanelW - 28f,
            Mathf.Max(1f, height - 80f), new Color(0f, 0f, 0f, 0f));
        conditionView.gameObject.AddComponent<RectMask2D>();
        conditionViewport = conditionView.rectTransform;

        conditionBody = MakeText(conditionViewport, "ConditionBody", "", 15, TextAnchor.UpperLeft, ink);
        conditionBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        conditionBody.verticalOverflow = VerticalWrapMode.Overflow;
        PlaceTopLeft(conditionBody.rectTransform, 0f, 0f, condPanelW - 28f, height - 80f);

        treatHint = MakeText(condPanel.transform, "TreatHint",
            "Use a Bandage for cuts, or a Splint for fractures.", 13, TextAnchor.LowerLeft,
            cozyUi ? new Color(0.32f, 0.22f, 0.14f, 1f) : new Color(0.75f, 0.74f, 0.66f, 1f));
        treatHint.horizontalOverflow = HorizontalWrapMode.Wrap;
        treatHint.verticalOverflow = VerticalWrapMode.Overflow;
        PlaceTopLeft(treatHint.rectTransform, 14f, height - 58f, condPanelW - 28f, 40f);
        LayoutHealthContent();

        // Hover tooltip on Health page
        healthTooltip = MakeTooltip(healthRoot.transform, "HealthTooltip", 260f, 120f, out healthTooltipText);
    }

    void BuildStatsPage(Transform parent, float left, float top, float width, float height)
    {
        statsRoot = new GameObject("StatsPage", typeof(RectTransform));
        statsRoot.transform.SetParent(parent, false);
        statsRootRt = statsRoot.GetComponent<RectTransform>();
        PlaceTopLeft(statsRootRt, left, top, width, height);

        Image panel = MakePanel(statsRoot.transform, "StatsPanel", 0f, 0f, width, height);
        panel.sprite = null;
        panel.color = new Color(0.12f, 0.09f, 0.06f, 1f);
        Color ink = new Color(0.98f, 0.94f, 0.84f, 1f);

        Text header = MakeText(panel.transform, "StatsTitle", "Survival Stats", 24, TextAnchor.MiddleLeft, ink);
        header.fontStyle = FontStyle.Bold;
        PlaceTopLeft(header.rectTransform, 12f, 6f, width - 24f, 32f);

        string[] keys = { "health", "stamina", "mana", "hunger", "thirst", "sleep", "warmth", "cleanliness", "mental" };
        string[] names = { "Health", "Stamina", "Mana", "Hunger", "Thirst", "Sleep", "Warmth", "Cleanliness", "Mental State" };
        string[] letters = { "H", "S", "M", "F", "T", "Z", "W", "C", "M" };
        Color[] fallbacks =
        {
            new Color(0.80f, 0.22f, 0.20f, 1f),
            new Color(0.45f, 0.72f, 0.34f, 1f),
            new Color(0.26f, 0.52f, 0.88f, 1f),
            new Color(0.78f, 0.48f, 0.18f, 1f),
            new Color(0.20f, 0.52f, 0.78f, 1f),
            new Color(0.46f, 0.44f, 0.76f, 1f),
            new Color(0.88f, 0.44f, 0.20f, 1f),
            new Color(0.32f, 0.72f, 0.68f, 1f),
            new Color(0.68f, 0.46f, 0.78f, 1f)
        };

        float listTop = 44f;
        bool wide = width >= 940f;
        float minRow = wide ? 34f : 46f;
        float rowH = Mathf.Clamp((height - listTop - 8f) / 9f, minRow, wide ? 48f : 56f);
        float padX = 8f;
        float rowW = width - padX * 2f;
        float total = 9f * rowH;
        float viewH = Mathf.Max(1f, height - listTop - 8f);
        statsMaxScroll = Mathf.Max(0f, total - viewH);
        statsScroll = 0f;
        statsViewport = panel.rectTransform;

        Image viewport = MakeBox(panel.transform, "StatsViewport", 0f, listTop, width, viewH, new Color(0f, 0f, 0f, 0f));
        viewport.gameObject.AddComponent<RectMask2D>();
        statsViewport = viewport.rectTransform;
        var contentGo = new GameObject("StatsContent", typeof(RectTransform));
        contentGo.transform.SetParent(statsViewport, false);
        statsContent = contentGo.GetComponent<RectTransform>();
        PlaceTopLeft(statsContent, 0f, 0f, width, total);

        float iconSize = 26f;
        Sprite frameSprite = YardInventoryArt.GetStatus("bar_frame_compact_9slice");
        if (frameSprite == null) frameSprite = YardInventoryArt.GetStatus("bar_frame_9slice");
        Sprite bgSprite = YardInventoryArt.GetStatus("bar_bg");

        for (int i = 0; i < 9; i++)
        {
            float y = i * rowH;
            Image rowBg = MakeBox(statsContent, "StatRow_" + keys[i], padX, y, rowW, rowH - 2f,
                i % 2 == 0 ? new Color(0.20f, 0.14f, 0.09f, 1f) : new Color(0.16f, 0.11f, 0.07f, 1f));
            var rrt = rowBg.rectTransform;

            Image icon = MakeBox(rrt, "Icon", 6f, (rowH - 2f - iconSize) * 0.5f, iconSize, iconSize, fallbacks[i]);
            Text letter = MakeText(icon.transform, "Letter", letters[i], 14, TextAnchor.MiddleCenter, Color.white);
            PlaceTopLeft(letter.rectTransform, 0f, 0f, iconSize, iconSize);

            Text nameTxt = MakeText(rrt, "Name", names[i], 20, TextAnchor.MiddleLeft, ink);
            Text valTxt = MakeText(rrt, "Value", "", 19, TextAnchor.MiddleRight, ink);
            Text stTxt = MakeText(rrt, "Status", "", 19, TextAnchor.MiddleRight, ink);
            nameTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            valTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            stTxt.horizontalOverflow = HorizontalWrapMode.Overflow;

            float localBarX, barY, barW, barH;
            float innerLeft = 6f + iconSize + 10f;
            if (wide)
            {
                float nameW = 170f;
                float valueW = 200f;
                float statusW = 135f;
                localBarX = innerLeft + nameW + 8f;
                barW = rowW - localBarX - valueW - statusW - 28f;
                barH = 20f;
                barY = (rowH - 2f - barH) * 0.5f;
                PlaceTopLeft(nameTxt.rectTransform, innerLeft, 0f, nameW, rowH - 2f);
                PlaceTopLeft(valTxt.rectTransform, localBarX + barW + 10f, 0f, valueW, rowH - 2f);
                PlaceTopLeft(stTxt.rectTransform, rowW - 8f - statusW, 0f, statusW, rowH - 2f);
            }
            else
            {
                // Two lines keep large text readable without widening the inventory.
                float topH = 27f;
                float statusW = 130f;
                localBarX = innerLeft;
                barH = Mathf.Min(14f, rowH - topH - 7f);
                barY = topH + (rowH - 2f - topH - barH) * 0.5f;
                float valueW = 190f;
                barW = Mathf.Max(60f, rowW - 8f - innerLeft - valueW - 10f);
                PlaceTopLeft(nameTxt.rectTransform, innerLeft, 0f, rowW - innerLeft - statusW - 12f, topH);
                PlaceTopLeft(stTxt.rectTransform, rowW - 8f - statusW, 0f, statusW, topH);
                PlaceTopLeft(valTxt.rectTransform, rowW - 8f - valueW, 24f, valueW, rowH - 25f);
            }

            if (frameSprite != null)
            {
                Image frame = MakeBox(rrt, "Frame", localBarX, barY, barW, barH, Color.white);
                frame.sprite = frameSprite;
                frame.type = Image.Type.Sliced;
            }
            float inset = frameSprite != null ? (wide ? 4f : 2f) : 1f;
            float trackW = Mathf.Max(4f, barW - 2f * inset);
            float trackH = Mathf.Max(4f, barH - 2f * inset);
            Image track = MakeBox(rrt, "Track", localBarX + inset, barY + inset, trackW, trackH, new Color(0.20f, 0.18f, 0.16f, 1f));
            if (bgSprite != null) { track.sprite = bgSprite; track.color = Color.white; }
            Image fill = MakeBox(track.transform, "Fill", 0f, 0f, trackW, trackH, fallbacks[i]);

            statRows[i] = new StatRowUi
            {
                key = keys[i],
                displayName = names[i],
                rowRt = rrt,
                icon = icon,
                iconLetter = letter,
                nameText = nameTxt,
                barFill = fill,
                barTrack = track.rectTransform,
                valueText = valTxt,
                statusText = stTxt,
                fallbackColor = fallbacks[i]
            };
        }

        statsTooltip = MakeTooltip(statsRoot.transform, "StatsTooltip", 280f, 100f, out statsTooltipText);
    }

    public void Refresh()
    {
        if (activeTab == 1) RefreshHealth();
        else if (activeTab == 2) RefreshStats();
    }

    void RefreshHealth()
    {
        YardWounds wounds = YardWounds.Current;
        YardClean clean = YardClean.Current;
        bool hasAnyArt = YardInventoryArt.GetHealth("body_head_healthy") != null;

        Sprite woundIcon = YardInventoryArt.GetStatus("icon_wound");
        for (int i = 0; i < YardWounds.PartCount; i++)
        {
            var part = (YardWounds.BodyPart)i;
            YardWounds.PartCondition cond = wounds != null ? wounds.ConditionOf(part) : YardWounds.PartCondition.Healthy;
            string condKey = cond == YardWounds.PartCondition.Critical ? "critical"
                : cond == YardWounds.PartCondition.Hurt ? "hurt" : "healthy";
            Sprite sp = hasAnyArt ? YardInventoryArt.GetHealth("body_" + YardWounds.PartAssetKey(part) + "_" + condKey) : null;

            bodyPartImages[i].gameObject.SetActive(sp != null);
            if (sp != null) bodyPartImages[i].sprite = sp;

            bodyFallbackImages[i].gameObject.SetActive(sp == null);
            if (sp == null)
            {
                bodyFallbackImages[i].color = cond == YardWounds.PartCondition.Critical ? RedColor
                    : cond == YardWounds.PartCondition.Hurt ? YellowColor : HealthyColor;
            }

            bool injured = wounds != null && wounds.HasInjury(part);
            woundPins[i].gameObject.SetActive(injured);
            if (injured)
            {
                Sprite wIcon = woundIcon;
                if (wIcon == null)
                {
                    YardWounds.Wound primary = wounds.PrimaryWoundOn(part);
                    string path = primary == YardWounds.Wound.Cut ? "WoundUI/Cut"
                        : primary == YardWounds.Wound.Bruise ? "WoundUI/Bruise" : "WoundUI/Fracture";
                    wIcon = Resources.Load<Sprite>(path);
                }
                woundPinIcons[i].sprite = wIcon;
                woundPinIcons[i].color = wIcon != null ? Color.white : Color.clear;
            }
        }

        // Right panel summary
        var lines = new List<string>();
        if (clean != null && clean.IsIll)
            lines.Add("Illness: Active (" + Mathf.CeilToInt(clean.IllnessMinutesLeft / 60f) + "h left) — lowers max stamina.");

        if (wounds == null || !wounds.Any)
        {
            lines.Add("Status: Healthy");
            lines.Add("No active body-part injuries.");
        }
        else
        {
            lines.Add("Active Injuries (" + wounds.TotalInjuryCount() + "):");
            for (int i = 0; i < YardWounds.PartCount; i++)
            {
                var part = (YardWounds.BodyPart)i;
                if (!wounds.HasInjury(part)) continue;
                lines.Add("• " + wounds.PartSummaryLine(part));
                lines.Add("   " + YardWounds.PartEffectNote(part, wounds.HasUnsplintedFractureOn(part)));
            }
        }
        string conditionText = string.Join("\n", lines);
        if (conditionBody.text != conditionText)
        {
            conditionBody.text = conditionText;
            conditionScroll = 0f;
        }
        LayoutHealthContent();

        // Hover tooltip over body parts
        string tip = null;
        Vector2 local;
        if (bodyCanvasRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(bodyCanvasRt, Input.mousePosition, null, out local))
        {
            float w = bodyCanvasRt.sizeDelta.x;
            float h = bodyCanvasRt.sizeDelta.y;
            if (local.x >= 0f && local.x <= w && local.y <= 0f && local.y >= -h)
            {
                float nx = (local.x / Mathf.Max(1f, w)) * 88f;
                float ny = (-local.y / Mathf.Max(1f, h)) * 150f;
                for (int i = 0; i < YardWounds.PartCount; i++)
                {
                    if (InRect(PartRectsNative[i], new Vector2(nx, ny)))
                    {
                        tip = wounds != null
                            ? wounds.PartTooltip((YardWounds.BodyPart)i)
                            : YardWounds.PartDisplayName((YardWounds.BodyPart)i) + ": Healthy";
                        break;
                    }
                }
            }
        }
        ShowTooltip(healthRootRt, healthTooltip, healthTooltipText, tip);
    }

    void LayoutHealthContent()
    {
        if (conditionViewport == null || conditionBody == null || treatHint == null || healthRootRt == null) return;
        float height = healthRootRt.sizeDelta.y;
        float width = conditionViewport.sizeDelta.x;
        float hintHeight = Mathf.Ceil(treatHint.preferredHeight);
        if (hintHeight <= 0f) hintHeight = 36f;
        hintHeight += 4f;

        // Keep the wrapped treatment hint inside the panel and above the window frame.
        float bottom = 18f;
        // The backdrop stretches to fill the inventory window; the window root stores its actual size.
        if (healthRootRt.parent != null && healthRootRt.parent.parent != null)
        {
            RectTransform parent = healthRootRt.parent.parent as RectTransform;
            if (parent != null)
            {
                YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
                float pageBottom = -healthRootRt.anchoredPosition.y + height;
                float safeWindowBottom = parent.sizeDelta.y - Mathf.Max(40f, YardPack.PackBottomInset(g));
                bottom = Mathf.Max(bottom, pageBottom - safeWindowBottom);
            }
        }
        float hintTop = height - bottom - hintHeight;
        PlaceTopLeft(treatHint.rectTransform, 14f, hintTop, width, hintHeight);

        float viewHeight = Mathf.Max(1f, hintTop - 8f - 40f);
        conditionViewport.sizeDelta = new Vector2(width, viewHeight);
        float bodyHeight = Mathf.Ceil(conditionBody.preferredHeight) + 2f;
        float maxScroll = Mathf.Max(0f, bodyHeight - viewHeight);

        Vector2 mouse;
        if (maxScroll > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(conditionViewport, Input.mousePosition, null, out mouse)
            && InRect(conditionViewport.rect, mouse))
            conditionScroll -= Input.mouseScrollDelta.y * 32f;
        conditionScroll = Mathf.Clamp(conditionScroll, 0f, maxScroll);
        PlaceTopLeft(conditionBody.rectTransform, 0f, -conditionScroll, width, Mathf.Max(viewHeight, bodyHeight));
    }

    void RefreshStats()
    {
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;

        YardWarmth warmth = YardWarmth.Current;
        YardClean clean = YardClean.Current;
        YardMind mind = YardMind.Current;
        YardMana mana = YardMana.Current;

        SetStatRow(0, player.Health, player.maxHealth, false, "Healthy", "Low", "Critical",
            "Combat hits, bleeding, starvation, dehydration and freezing drain health.");

        float stam = player.Stamina != null ? player.Stamina.Current : 0f;
        float stamMax = player.Stamina != null ? player.Stamina.Max : 100f;
        SetStatRow(1, stam, stamMax, false, "Ready", "Low", "Winded",
            "Used for sprinting, swinging and blocking. Head and torso injuries affect stamina.");

        bool manaUnlocked = mana != null && mana.Unlocked;
        if (manaUnlocked)
            SetStatRow(2, mana.Value, mana.Max, false, "Ready", "Low", "Empty",
                "Regenerates slowly, faster near a lit campfire, and slower with low mental state.");
        else
            SetLockedManaRow(2);

        SetStatRow(3, player.Hunger, player.maxHunger, false, "Fed", "Hungry", "Starving",
            "Eat food to restore. Health drains when starving (<= 10%).");

        SetStatRow(4, player.Thirst, player.maxThirst, false, "Hydrated", "Thirsty", "Dehydrated",
            "Drink water to restore. Health drains when dehydrated (<= 10%).");

        SetStatRow(5, player.Sleep, player.maxSleep, false, "Rested", "Tired", "Exhausted",
            "Sleep at night beside a lit campfire or bed. Exhaustion slows movement and drains health (<= 10%).");

        if (warmth != null)
            SetStatRow(6, warmth.Value, warmth.Max, false, "Warm", "Cold", "Freezing",
                "Stand near a lit campfire or wear a cloak. Freezing drains health (<= 10%).");

        if (clean != null)
        {
            string normalLabel = clean.IsIll ? "Ill" : "Clean";
            SetStatRow(7, clean.Value, clean.Max, clean.IsIll, normalLabel, "Dirty", "Filthy",
                clean.IsIll ? "Ill: max stamina reduced. Wash in natural water to keep clean."
                    : "Wash in natural water. Low cleanliness risks illness.");
        }

        if (mind != null)
            SetStatRow(8, mind.Value, mind.Max, false, "Steady", "Uneasy", "Distressed",
                "Campfires, cooked food and sleep improve mental state.");

        // Hover tooltip over stat rows
        bool inStatsView = false;
        Vector2 viewPoint;
        if (statsViewport != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(statsViewport, Input.mousePosition, null, out viewPoint))
            inStatsView = InRect(statsViewport.rect, viewPoint);
        if (inStatsView && statsMaxScroll > 0f)
            statsScroll -= Input.mouseScrollDelta.y * 48f;
        statsScroll = Mathf.Clamp(statsScroll, 0f, statsMaxScroll);
        if (statsContent != null) statsContent.anchoredPosition = new Vector2(0f, statsScroll);

        string tip = null;
        for (int i = 0; i < statRows.Length; i++)
        {
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(statRows[i].rowRt, Input.mousePosition, null, out local))
            {
                Rect r = statRows[i].rowRt.rect;
                if (inStatsView && InRect(r, local))
                {
                    tip = statRows[i].tip;
                    break;
                }
            }
        }
        ShowTooltip(statsRootRt, statsTooltip, statsTooltipText, tip);
    }

    void SetStatRow(int i, float value, float max, bool forceRedStatus, string okLabel, string yellowLabel, string redLabel, string desc)
    {
        StatRowUi row = statRows[i];
        float frac = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        int pct = Mathf.RoundToInt(frac * 100f);
        YardStatusPanel.WarningLevel lvl = YardStatusPanel.StatWarningLevel(value, max);
        if (forceRedStatus && lvl < YardStatusPanel.WarningLevel.Red) lvl = YardStatusPanel.WarningLevel.Red;

        Sprite iconSprite = YardInventoryArt.GetStatus("icon_" + row.key);
        if (iconSprite != null)
        {
            row.icon.sprite = iconSprite;
            row.icon.color = Color.white;
            row.iconLetter.gameObject.SetActive(false);
        }
        else
        {
            row.icon.sprite = null;
            row.icon.color = row.fallbackColor;
            row.iconLetter.gameObject.SetActive(true);
        }

        row.barFill.rectTransform.sizeDelta = new Vector2(row.barTrack.sizeDelta.x * frac, row.barTrack.sizeDelta.y);
        string fillName = lvl == YardStatusPanel.WarningLevel.Red ? "bar_fill_warning_red"
            : lvl == YardStatusPanel.WarningLevel.Yellow ? "bar_fill_warning_yellow"
            : "bar_fill_" + row.key;
        Sprite fillSprite = YardInventoryArt.GetStatus(fillName) ?? YardInventoryArt.GetStatus("bar_fill_" + row.key);
        if (fillSprite != null)
        {
            row.barFill.sprite = fillSprite;
            row.barFill.color = Color.white;
        }
        else
        {
            row.barFill.sprite = null;
            row.barFill.color = lvl == YardStatusPanel.WarningLevel.Red ? RedColor
                : lvl == YardStatusPanel.WarningLevel.Yellow ? YellowColor : row.fallbackColor;
        }

        Color activeInk = new Color(0.98f, 0.94f, 0.84f, 1f);
        row.nameText.color = activeInk;
        row.valueText.color = activeInk;
        row.valueText.text = Mathf.RoundToInt(value) + " / " + Mathf.RoundToInt(max) + " (" + pct + "%)";
        row.statusText.text = lvl == YardStatusPanel.WarningLevel.Red ? redLabel
            : lvl == YardStatusPanel.WarningLevel.Yellow ? yellowLabel : okLabel;
        row.statusText.color = lvl == YardStatusPanel.WarningLevel.Red ? new Color(1f, 0.55f, 0.48f, 1f)
            : lvl == YardStatusPanel.WarningLevel.Yellow ? YellowColor
            : new Color(0.98f, 0.94f, 0.84f, 1f);
        row.tip = row.displayName + ": " + row.valueText.text + " — " + row.statusText.text + "\n" + desc;
    }

    void SetLockedManaRow(int i)
    {
        StatRowUi row = statRows[i];
        Sprite lockedIcon = YardInventoryArt.GetStatus("icon_mana_locked");
        if (lockedIcon != null)
        {
            row.icon.sprite = lockedIcon;
            row.icon.color = Color.white;
            row.iconLetter.gameObject.SetActive(false);
        }
        else
        {
            row.icon.sprite = null;
            row.icon.color = new Color(0.40f, 0.40f, 0.42f, 1f);
            row.iconLetter.gameObject.SetActive(true);
        }
        row.barFill.rectTransform.sizeDelta = new Vector2(0f, row.barTrack.sizeDelta.y);
        row.valueText.text = "Locked";
        row.statusText.text = "No spell yet";
        Color locked = new Color(0.78f, 0.78f, 0.80f, 1f);
        row.nameText.color = locked;
        row.valueText.color = locked;
        row.statusText.color = locked;
        row.tip = "Mana: Locked\nUnlocks when you learn your first spell.";
    }

    void ShowTooltip(RectTransform rootRt, RectTransform tipRt, Text tipTxt, string text)
    {
        bool show = !string.IsNullOrEmpty(text);
        if (tipRt.gameObject.activeSelf != show) tipRt.gameObject.SetActive(show);
        if (!show) return;
        if (tipTxt.text != text) tipTxt.text = text;
        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, Input.mousePosition, null, out local))
        {
            float x = Mathf.Clamp(local.x + 16f, 4f, Mathf.Max(4f, rootRt.sizeDelta.x - tipRt.sizeDelta.x - 4f));
            float y = Mathf.Clamp(-local.y + 16f, 4f, Mathf.Max(4f, rootRt.sizeDelta.y - tipRt.sizeDelta.y - 4f));
            tipRt.anchoredPosition = new Vector2(x, -y);
        }
    }

    RectTransform MakeTooltip(Transform parent, string name, float w, float h, out Text text)
    {
        Image box = MakeBox(parent, name, 0f, 0f, w, h, new Color(0.12f, 0.11f, 0.09f, 0.96f));
        if (!YardInventoryArt.Apply(box, "extras/tooltip_9slice", true))
        {
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.38f, 0.26f, 1f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
        text = MakeText(box.transform, "Text", "", 14, TextAnchor.UpperLeft, cozyUi ? CozyInk : LightInk);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        PlaceTopLeft(text.rectTransform, 12f, 10f, w - 24f, h - 20f);
        box.gameObject.SetActive(false);
        return box.rectTransform;
    }

    Image MakePanel(Transform parent, string name, float x, float y, float w, float h)
    {
        Image img = MakeBox(parent, name, x, y, w, h, cozyUi ? new Color(0.84f, 0.76f, 0.60f, 0.35f) : new Color(0.14f, 0.15f, 0.12f, 0.85f));
        Sprite tile = YardInventoryArt.GetCozy("inner_panel_tile");
        if (tile != null)
        {
            img.sprite = tile;
            img.type = Image.Type.Tiled;
            img.color = Color.white;
        }
        return img;
    }

    static Image MakeBox(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        PlaceTopLeft(img.rectTransform, x, y, w, h);
        return img;
    }

    Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = size;
        txt.alignment = align;
        txt.color = color;
        txt.text = content;
        txt.raycastTarget = false;
        return txt;
    }

    static bool InRect(Rect r, Vector2 p)
    {
        return p.x >= r.x && p.x <= r.x + r.width && p.y >= r.y && p.y <= r.y + r.height;
    }

    static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }
}

public class YardInventoryTabClick : MonoBehaviour, IPointerClickHandler
{
    public YardPack pack;
    public int tabIndex;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (pack != null) pack.SelectTab(tabIndex);
    }
}
