using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Terraria-style list. Sits under the pack, or under the chest when that is open.
[DefaultExecutionOrder(200)]
public partial class YardCraft : MonoBehaviour
{
    class Recipe
    {
        public YardRepairChoice repair;
        public string id;
        public string[] needs;
        public int[] counts;
        // Optional skill requirement. A required level of 0 means anyone can craft it.
        public YardSkill requiredSkill;
        public int requiredLevel;
        public int output = 1;
        // Basic recipes are known from the start. Others must be learned from books or trainers.
        public bool knownByDefault = true;
        public bool needsLitCampfire;
        public bool needsWorkbench;
    }

    static bool SkillLocked(Recipe r)
    {
        return !YardSkills.Meets(r.requiredSkill, r.requiredLevel);
    }

    static bool HasIngredients(YardPack pack, Recipe r)
    {
        for (int i = 0; i < r.needs.Length; i++)
            if (pack.Count(r.needs[i]) < r.counts[i]) return false;
        return true;
    }

    static YardCraft current;
    readonly Recipe[] recipes =
    {
        new Recipe { id = "camp", needs = new[] { "twig", "thatch" }, counts = new[] { 6, 2 } },
        new Recipe { id = "campWall", needs = new[] { "log", "thatch" }, counts = new[] { 1, 1 } },
        new Recipe { id = "campDoor", needs = new[] { "log", "thatch" }, counts = new[] { 2, 2 } },
        new Recipe { id = "campBed", needs = new[] { "log", "thatch" }, counts = new[] { 2, 6 } },
        new Recipe { id = "starter", needs = new[] { "flint", "stone" }, counts = new[] { 1, 1 } },
        new Recipe { id = "shield", needs = new[] { "log", "twig", "thatch" }, counts = new[] { 0, 0, 0 } },
        new Recipe { id = "crudeAxe", needs = new[] { "stick", "stone", "thatch" }, counts = new[] { 2, 2, 1 } },
        new Recipe { id = "crudePick", needs = new[] { "stick", "stone", "thatch" }, counts = new[] { 2, 3, 1 } },
        new Recipe { id = "hoe", needs = new[] { "twig", "stone", "thatch" }, counts = new[] { 3, 2, 1 } },
        new Recipe { id = "stick", needs = new[] { "log" }, counts = new[] { 1 }, output = 2 },
        new Recipe { id = "dagger", needs = new[] { "twig", "flint", "thatch" }, counts = new[] { 1, 1, 1 } },
        new Recipe { id = "spear", needs = new[] { "twig", "flint", "thatch" }, counts = new[] { 3, 1, 1 } },
        new Recipe { id = "workbench", needs = new[] { "log" }, counts = new[] { 10 } },
        new Recipe { id = "chest", needs = new[] { "log" }, counts = new[] { 8 }, needsWorkbench = true },
        new Recipe { id = "dryingRack", needs = new[] { "stick", "thatch" }, counts = new[] { 6, 3 } },
        new Recipe { id = "snare", needs = new[] { "twig", "thatch" }, counts = new[] { 2, 2 } },
        new Recipe { id = "caltrops", needs = new[] { "stone", "stick" }, counts = new[] { 3, 1 } },
        new Recipe { id = "hideCloak", needs = new[] { "hide", "thatch" }, counts = new[] { 2, 1 } },
        // Provisional ingredients until the final meals, leather, armor, and bows exist.
        new Recipe { id = "heartyMeal", needs = new[] { "bread" }, counts = new[] { 1 }, knownByDefault = false, needsLitCampfire = true },
        new Recipe { id = "leatherArmor", needs = new[] { "leather" }, counts = new[] { 3 }, knownByDefault = false },
        new Recipe { id = "bow", needs = new[] { "log", "bowstring" }, counts = new[] { 1, 1 }, knownByDefault = false },
        new Recipe { id = "bandage", needs = new[] { "thatch" }, counts = new[] { 2 } },
        new Recipe { id = "splint", needs = new[] { "twig", "thatch" }, counts = new[] { 2, 1 } },
        // Arrows: known from the start. Costs and output come from YardTuning (Bow group).
        new Recipe { id = "arrow", needs = new[] { "stick", "flint" }, counts = new[] { 1, 1 }, output = 4 }
    };

    Font font;
    GameObject root;
    RectTransform rootRt;
    readonly List<GameObject> rows = new List<GameObject>();
    readonly HashSet<GameObject> cozyTallRows = new HashSet<GameObject>();
    readonly Dictionary<GameObject, string> craftHoverDetails = new Dictionary<GameObject, string>();
    GameObject craftTooltip;
    Text craftTooltipText;
    string shown = "";
    GameObject knownPanel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardCraft>() != null) return;
        if (YardSave.InMenu()) return;
        new GameObject("YardCraft").AddComponent<YardCraft>();
    }

    void Awake()
    {
        current = this;
        // Each newly loaded yard starts with only the basic recipes. A save loader
        // running later (Start or after) can restore the saved ids with YardKnownRecipes.Restore.
        YardKnownRecipes.Clear();
        YardTuning.SkillBooksGroup books = YardTuning.Current.skillBooks;
        if (books == null) books = new YardTuning.SkillBooksGroup();
        // Recipe costs come from the tuning table.
        YardTuning.CraftingGroup crafting = YardTuning.Current.crafting;
        foreach (Recipe r in recipes)
        {
            if (r.id == "camp") r.counts = new[] { crafting.campfireTwigs, crafting.campfireThatch };
            else if (r.id == "starter") r.counts = new[] { crafting.starterFlint, crafting.starterStones };
            else if (r.id == "shield")
            {
                YardTuning.DefenseGroup defense = YardTuning.Current.defense;
                r.counts = new[] { defense.shieldLogs, defense.shieldTwigs, defense.shieldThatch };
            }
            else if (r.id == "crudeAxe") r.counts = new[] { crafting.crudeAxeSticks, crafting.crudeAxeStones, crafting.crudeAxeThatch };
            else if (r.id == "crudePick") r.counts = new[] { crafting.crudePickaxeSticks, crafting.crudePickaxeStones, crafting.crudePickaxeThatch };
            else if (r.id == "stick")
            {
                r.counts = new[] { crafting.sticksCraftingLogs };
                r.output = Mathf.Max(1, crafting.sticksPerLogCraft);
            }
            else if (r.id == "workbench") r.counts = new[] { Mathf.Max(1, crafting.workbenchLogs) };
            else if (r.id == "chest") r.counts = new[] { Mathf.Max(1, crafting.chestLogs) };
        }
        YardTuning.WeaponsGroup weapons = YardTuning.Current.weapons;
        foreach (Recipe r in recipes)
        {
            if (r.id == "dagger") r.counts = new[] { weapons.daggerTwigs, weapons.daggerFlint, weapons.daggerThatch };
            else if (r.id == "spear") r.counts = new[] { weapons.spearTwigs, weapons.spearFlint, weapons.spearThatch };
            else if (r.id == "heartyMeal") r.counts = new[] { Mathf.Max(1, books.heartyMealBread) };
            else if (r.id == "leatherArmor") r.counts = new[] { Mathf.Max(1, books.leatherArmorLeather) };
            else if (r.id == "bow") r.counts = new[] { Mathf.Max(1, books.bowLogs), Mathf.Max(1, books.bowStrings) };
            else if (r.id == "bandage") r.counts = new[] { YardTuning.Current.wounds.bandageThatch };
            else if (r.id == "splint") r.counts = new[] { YardTuning.Current.wounds.splintTwigs, YardTuning.Current.wounds.splintThatch };
            else if (r.id == "hoe")
            {
                YardTuning.FarmingGroup farm = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
                r.counts = new[] { Mathf.Max(1, farm.hoeTwigCost), Mathf.Max(1, farm.hoeStoneCost), Mathf.Max(1, farm.hoeThatchCost) };
            }
            else if (r.id == "campWall")
            {
                YardTuning.CampBuildGroup cb = YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
                r.counts = new[] { Mathf.Max(1, cb.wallLogs), Mathf.Max(1, cb.wallThatch) };
            }
            else if (r.id == "campDoor")
            {
                YardTuning.CampBuildGroup cb = YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
                r.counts = new[] { Mathf.Max(1, cb.doorLogs), Mathf.Max(1, cb.doorThatch) };
            }
            else if (r.id == "campBed")
            {
                YardTuning.CampBuildGroup cb = YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
                r.counts = new[] { Mathf.Max(1, cb.bedLogs), Mathf.Max(1, cb.bedThatch) };
            }
            else if (r.id == "campChest")
            {
                YardTuning.CampBuildGroup cb = YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
                r.counts = new[] { Mathf.Max(1, cb.chestLogs) };
            }
            else if (r.id == "campBench")
            {
                YardTuning.CampBuildGroup cb = YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
                r.counts = new[] { Mathf.Max(1, cb.workbenchLogs) };
            }
            else if (r.id == "hideCloak")
            {
                YardTuning.WarmthGroup w = YardTuning.Current.warmth ?? new YardTuning.WarmthGroup();
                r.counts = new[] { Mathf.Max(1, w.hideCloakHides), Mathf.Max(1, w.hideCloakThatch) };
            }
            else if (r.id == "arrow")
            {
                YardTuning.BowGroup bowTune = YardTuning.Current.bow;
                r.counts = new[] { Mathf.Max(1, bowTune.arrowRecipeSticks), Mathf.Max(1, bowTune.arrowRecipeFlint) };
                r.output = Mathf.Max(1, bowTune.arrowsPerCraft);
            }
        }
    }

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var canvasGo = new GameObject("CraftCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 125;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("CraftRoot");
        root.transform.SetParent(canvasGo.transform, false);
        rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.sizeDelta = new Vector2(520f, 150f);
        var bg = root.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0f);
        bg.raycastTarget = true;
        root.AddComponent<RectMask2D>();
        Text title = Label(root.transform, "Crafting", 20, new Vector2(16f, -8f), new Vector2(200f, 28f), TextAnchor.MiddleLeft);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(0f, 1f);
        title.rectTransform.pivot = new Vector2(0f, 1f);
        var toggle = new GameObject("KnownRecipesToggle");
        toggle.transform.SetParent(root.transform, false);
        var trt = toggle.AddComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = new Vector2(100f, -8f);
        trt.sizeDelta = new Vector2(150f, 28f);
        var toggleImage = toggle.AddComponent<Image>();
        if (!YardInventoryArt.Apply(toggleImage, "crafting/craft_button_normal_9slice", true))
            toggleImage.color = new Color(0.227f, 0.227f, 0.227f, 1f);
        var toggleClick = toggle.AddComponent<YardKnownRecipesClick>();
        toggleClick.craft = this;
        Label(toggle.transform, "Known recipes", 16, Vector2.zero, new Vector2(150f, 28f), TextAnchor.MiddleCenter);

        craftScrollLabel = Label(root.transform, "", 14, new Vector2(260f, -8f), new Vector2(Mathf.Max(0f, CraftAreaWidth() - 266f), 28f), TextAnchor.MiddleRight);
        craftScrollLabel.gameObject.SetActive(false);

        knownPanel = new GameObject("KnownRecipes");
        knownPanel.transform.SetParent(canvasGo.transform, false);
        var krt = knownPanel.AddComponent<RectTransform>();
        krt.anchorMin = new Vector2(0f, 1f);
        krt.anchorMax = new Vector2(0f, 1f);
        krt.pivot = new Vector2(0f, 1f);
        krt.anchoredPosition = new Vector2(28f, -24f);
        krt.sizeDelta = new Vector2(420f, 150f);
        var kbg = knownPanel.AddComponent<Image>();
        if (!YardInventoryArt.Apply(kbg, "window/window_frame_9slice", true))
        {
            kbg.color = new Color(0.10f, 0.11f, 0.09f, 0.96f);
            var krim = knownPanel.AddComponent<Outline>();
            krim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
            krim.effectDistance = new Vector2(3f, -3f);
        }
        knownPanel.SetActive(false);
        knownPanelVisible = false;

        root.SetActive(false);
    }

    bool knownPanelVisible;
    string knownShown = "";

    public void ToggleKnownRecipes()
    {
        knownPanelVisible = !knownPanelVisible;
        knownScroll = 0f;
        knownShown = "";
    }

    void ShowKnownRecipes(YardPack pack)
    {
        if (knownPanel == null) return;
        if (knownPanel.activeSelf != knownPanelVisible) knownPanel.SetActive(knownPanelVisible);
        if (!knownPanelVisible) return;
        string sig = string.Join(",", YardKnownRecipes.Capture());
        if (sig == knownShown && knownPanel.transform.childCount > 0)
        {
            LayoutKnownRecipes(pack);
            return;
        }
        knownShown = sig;
        for (int i = 0; i < knownPanel.transform.childCount; i++)
        {
            GameObject child = knownPanel.transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        // A dark interior keeps all of the light recipe text readable on the cozy parchment frame.
        var interiorGo = new GameObject("KnownRecipesInterior", typeof(RectTransform));
        interiorGo.transform.SetParent(knownPanel.transform, false);
        var interiorRt = interiorGo.GetComponent<RectTransform>();
        interiorRt.anchorMin = Vector2.zero;
        interiorRt.anchorMax = Vector2.one;
        interiorRt.offsetMin = new Vector2(14f, 14f);
        interiorRt.offsetMax = new Vector2(-14f, -14f);
        var interior = interiorGo.AddComponent<Image>();
        interior.color = new Color(0.12f, 0.08f, 0.06f, 1f);
        interior.raycastTarget = false;

        var viewportGo = new GameObject("KnownRecipesViewport", typeof(RectTransform));
        viewportGo.transform.SetParent(knownPanel.transform, false);
        knownViewport = viewportGo.GetComponent<RectTransform>();
        knownViewport.anchorMin = knownViewport.anchorMax = new Vector2(0f, 1f);
        knownViewport.pivot = new Vector2(0f, 1f);
        knownViewport.anchoredPosition = new Vector2(0f, -48f);
        viewportGo.AddComponent<RectMask2D>();

        var contentGo = new GameObject("KnownRecipesContent", typeof(RectTransform));
        contentGo.transform.SetParent(knownViewport, false);
        knownContent = contentGo.GetComponent<RectTransform>();
        knownContent.anchorMin = knownContent.anchorMax = new Vector2(0f, 1f);
        knownContent.pivot = new Vector2(0f, 1f);
        knownContent.anchoredPosition = Vector2.zero;
        Label(knownPanel.transform, "KNOWN RECIPES", 22, new Vector2(24f, -14f), new Vector2(380f, 28f), TextAnchor.MiddleLeft);
        float y = -4f;
        int learnedCount = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool basic = pass == 1;
            if (basic)
            {
                if (learnedCount == 0)
                {
                    Label(knownContent, "Read a skill book to learn a new recipe.", 16, new Vector2(24f, y), new Vector2(372f, 28f), TextAnchor.MiddleLeft);
                    y -= 32f;
                }
                y -= 8f;
            }
            Label(knownContent, basic ? "Basic recipes" : "Learned recipes", 16,
                new Vector2(24f, y), new Vector2(372f, 26f), TextAnchor.MiddleLeft);
            y -= 28f;
            foreach (Recipe r in recipes)
            {
                if (r.knownByDefault != basic || !IsKnown(r)) continue;
                if (!basic) learnedCount++;
                Label(knownContent, pack.ItemName(r.id), 18, new Vector2(24f, y), new Vector2(372f, 24f), TextAnchor.MiddleLeft);
                y -= 24f;
                var ingredients = new List<string>();
                for (int i = 0; i < r.needs.Length; i++)
                    ingredients.Add(r.counts[i] + " " + pack.ItemName(r.needs[i]));
                string line = string.Join(", ", ingredients);
                if (r.needsWorkbench) line += "   (near a workbench)";
                if (r.needsLitCampfire) line += "   (near a lit campfire)";
                Text detail = Label(knownContent, line, 14, new Vector2(24f, y), new Vector2(372f, 22f), TextAnchor.MiddleLeft);
                detail.color = new Color(1f, 0.96f, 0.86f, 1f);
                detail.fontSize = 16;
                y -= 30f;
            }
        }
        knownContentHeight = -y + 4f;
        knownContent.sizeDelta = new Vector2(420f, knownContentHeight);
        knownFooter = Label(knownPanel.transform, "Scroll to see more", 14, Vector2.zero, new Vector2(380f, 22f), TextAnchor.MiddleCenter);
        LayoutKnownRecipes(pack);
    }

    RectTransform knownViewport;
    RectTransform knownContent;
    Text knownFooter;
    float knownContentHeight;
    float knownScroll;

    void LayoutKnownRecipes(YardPack pack)
    {
        RectTransform rt = knownPanel.GetComponent<RectTransform>();
        const float edge = 12f;
        const float width = 420f;
        float sw = Mathf.Max(1f, Screen.width);
        float sh = Mathf.Max(1f, Screen.height);
        RectTransform anchor = pack.PanelRoot;
        float x = rt.anchoredPosition.x;
        float top = -rt.anchoredPosition.y;
        if (anchor != null)
        {
            x = anchor.anchoredPosition.x + anchor.sizeDelta.x * anchor.localScale.x + 16f;
            top = -anchor.anchoredPosition.y;
        }
        float scale = Mathf.Min(1f, Mathf.Max(0.1f, sw - 2f * edge) / width);
        float panelWidth = width;
        if (YardCozyArt.UiEnabled && anchor != null)
        {
            // Sit beside the centered inventory. A chest or body takes the right side.
            float invLeft = anchor.anchoredPosition.x;
            float invRight = invLeft + anchor.sizeDelta.x * anchor.localScale.x;
            Rect sideRect;
            bool sideOpen = YardWindowFit.SideOpen(out sideRect);
            float leftSpace = invLeft - 16f - edge;
            float rightSpace = sw - edge - (invRight + 16f);
            bool placedBelow = false;
            if (sideOpen)
            {
                float below = sideRect.y + sideRect.height + 8f;
                float roomBelow = sh - edge - below;
                if (roomBelow >= 180f && sideRect.width >= 260f)
                {
                    panelWidth = Mathf.Min(width, sideRect.width);
                    x = sideRect.x;
                    top = below;
                    placedBelow = true;
                }
            }
            if (!placedBelow)
            {
                bool useLeft = sideOpen || rightSpace < 300f;
                float space = useLeft ? leftSpace : rightSpace;
                panelWidth = Mathf.Min(width, Mathf.Max(160f, space));
                scale = panelWidth / width;
                x = useLeft ? invLeft - 16f - panelWidth : invRight + 16f;
                top = -anchor.anchoredPosition.y;
            }
            else scale = panelWidth / width;
        }
        else if (x + width * scale > sw - edge)
        {
            float rightSpace = sw - edge - x;
            float leftSpace = anchor != null ? anchor.anchoredPosition.x - 16f - edge : 0f;
            if (leftSpace >= width * scale)
                x = anchor.anchoredPosition.x - 16f - width * scale;
            else if (rightSpace >= 300f)
                scale = Mathf.Min(scale, rightSpace / width);
        }
        top = Mathf.Max(edge, top);
        Rect blocked = YardStatusPanel.HudAndClockScreenRect();
        if (YardTime.Current != null)
        {
            // Always leave the top-right HUD and clock visible, accounting for the final clamped position.
            float possibleX = Mathf.Clamp(x, edge, Mathf.Max(edge, sw - edge - width * scale));
            float estimatedBottom = top + Mathf.Min(knownContentHeight + 56f, sh) * scale;
            if (possibleX + width * scale > blocked.x && possibleX < blocked.x + blocked.width &&
                top < blocked.y + blocked.height + 8f && estimatedBottom > blocked.y)
                top = Mathf.Min(blocked.y + blocked.height + 8f, Mathf.Max(edge, sh - edge - 120f));
        }
        float maxHeight = Mathf.Max(100f, (sh - edge - top) / scale);
        bool scrolling = knownContentHeight + 64f > maxHeight;
        float footer = scrolling ? 42f : 16f;
        float height = Mathf.Min(knownContentHeight + 48f + footer, maxHeight);
        rt.sizeDelta = new Vector2(width, height);
        rt.localScale = new Vector3(scale, scale, 1f);
        x = Mathf.Clamp(x, edge, Mathf.Max(edge, sw - edge - panelWidth * scale));
        top = Mathf.Clamp(top, edge, Mathf.Max(edge, sh - edge - height * scale));
        rt.anchoredPosition = new Vector2(x, -top);

        float viewHeight = Mathf.Max(1f, height - 48f - footer);
        knownViewport.sizeDelta = new Vector2(width, viewHeight);
        float maxScroll = Mathf.Max(0f, knownContentHeight - viewHeight);
        Vector3 mouse = Input.mousePosition;
        if (maxScroll > 0f && mouse.x >= x && mouse.x <= x + panelWidth * scale &&
            sh - mouse.y >= top && sh - mouse.y <= top + height * scale)
            knownScroll -= Input.mouseScrollDelta.y * 54f;
        knownScroll = Mathf.Clamp(knownScroll, 0f, maxScroll);
        knownContent.anchoredPosition = new Vector2(0f, knownScroll);
        if (knownFooter != null)
        {
            knownFooter.gameObject.SetActive(maxScroll > 0f);
            knownFooter.rectTransform.anchoredPosition = new Vector2(20f, -(height - 40f));
        }
    }

    void LateUpdate()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool show = pack != null && pack.IsOpen && pack.IsInventoryTab && root != null && !YardSkills.IsOpen && !YardWorldMap.IsOpen;
        if (root != null && root.activeSelf != show) root.SetActive(show);
        if (knownPanel != null && !show && knownPanel.activeSelf) knownPanel.SetActive(false);
        if (!show)
        {
            if (craftTooltip != null && craftTooltip.activeSelf) craftTooltip.SetActive(false);
            return;
        }
        ShowKnownRecipes(pack);
        // Chest sits beside the pack grid now, so crafting stays cleanly under the pack.
        RectTransform under = pack.PanelRoot;
        if (under != null)
        {
            YardTuning.GridInventoryGroup gg = YardTuning.Current.gridInventory;
            float cy = YardPack.CraftTop(gg);
            float contentL = YardPack.PackContentInset(gg);
            float scale = Mathf.Max(0.001f, under.localScale.x);
            rootRt.anchoredPosition = under.anchoredPosition + new Vector2(contentL * scale, -cy * scale);
            rootRt.localScale = under.localScale;
            // Keep the crafting area inside the inventory frame and above the bottom hint.
            float bottom = under.sizeDelta.y - YardPack.PackBottomInset(gg);
            float margin = Mathf.Max(0f, YardTuning.Current.qaFixes.windowScreenMargin);
            float screenBottom = -rootRt.anchoredPosition.y;
            craftAreaHeight = Mathf.Max(0f, Mathf.Min(bottom - cy, (Screen.height - margin - screenBottom) / scale));
            craftAreaWidth = Mathf.Max(0f, under.sizeDelta.x - 2f * contentL);
        }
        string sig = Signature(pack);
        if (sig != shown) Rebuild(pack);
        LayoutCraftRows(true);
        UpdateCraftTooltip();
    }

    static float CraftTextWidth(string value, int size)
    {
        if (string.IsNullOrEmpty(value)) return 0f;
        float width = 0f;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == ' ') width += 0.28f;
            else if ("iljtfrI.,:;'|!()".IndexOf(c) >= 0) width += 0.32f;
            else if ("mwMW@".IndexOf(c) >= 0) width += 0.86f;
            else if (char.IsUpper(c)) width += 0.68f;
            else width += 0.55f;
        }
        return width * size;
    }

    static string EllipsizeCraftText(string value, int size, float width)
    {
        if (CraftTextWidth(value, size) <= width) return value;
        for (int n = value.Length - 1; n > 0; n--)
        {
            string cut = value.Substring(0, n).TrimEnd() + "...";
            if (CraftTextWidth(cut, size) <= width) return cut;
        }
        return "";
    }

    void UpdateCraftTooltip()
    {
        string detail = null;
        RectTransform hovered = null;
        if (YardCozyArt.UiEnabled && craftHoverDetails.Count > 0)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                GameObject row = rows[i];
                string text;
                if (row == null || !row.activeSelf || !craftHoverDetails.TryGetValue(row, out text)) continue;
                RectTransform rowRt = row.GetComponent<RectTransform>();
                Vector2 local;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rowRt, Input.mousePosition, null, out local) &&
                    local.x >= rowRt.rect.x && local.x <= rowRt.rect.x + rowRt.rect.width &&
                    local.y >= rowRt.rect.y && local.y <= rowRt.rect.y + rowRt.rect.height)
                {
                    detail = text;
                    hovered = rowRt;
                    break;
                }
            }
        }
        if (detail == null || hovered == null)
        {
            if (craftTooltip != null && craftTooltip.activeSelf) craftTooltip.SetActive(false);
            return;
        }
        if (craftTooltip == null)
        {
            craftTooltip = new GameObject("CraftTooltip");
            craftTooltip.transform.SetParent(root.transform.parent, false);
            RectTransform tipRt = craftTooltip.AddComponent<RectTransform>();
            tipRt.anchorMin = tipRt.anchorMax = new Vector2(0f, 1f);
            tipRt.pivot = new Vector2(0f, 1f);
            Image bg = craftTooltip.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.08f, 0.05f, 0.97f);
            bg.raycastTarget = false;
            craftTooltipText = Label(craftTooltip.transform, "", 15, new Vector2(10f, -6f), new Vector2(400f, 22f), TextAnchor.UpperLeft);
            craftTooltipText.color = new Color(0.96f, 0.93f, 0.82f, 1f);
        }
        float scale = Mathf.Max(0.001f, rootRt.localScale.x);
        float width = Mathf.Min(Mathf.Max(160f, CraftTextWidth(detail, 15) + 20f), Mathf.Max(160f, Screen.width - 16f));
        int lines = Mathf.Max(1, Mathf.CeilToInt(CraftTextWidth(detail, 15) / Mathf.Max(1f, width - 20f)));
        float height = (lines + 1) * 19f + 12f;
        if (lines == 1) height = 22f + 12f;
        RectTransform tip = craftTooltip.GetComponent<RectTransform>();
        tip.sizeDelta = new Vector2(width, height);
        craftTooltipText.rectTransform.sizeDelta = new Vector2(width - 20f, height - 12f);
        craftTooltipText.text = detail;
        float x = rootRt.anchoredPosition.x + hovered.anchoredPosition.x * scale;
        float y = rootRt.anchoredPosition.y + hovered.anchoredPosition.y * scale + height + 4f;
        if (y > 0f) y = rootRt.anchoredPosition.y + (hovered.anchoredPosition.y - hovered.sizeDelta.y) * scale - 4f;
        x = Mathf.Clamp(x, 8f, Mathf.Max(8f, Screen.width - width - 8f));
        tip.anchoredPosition = new Vector2(x, y);
        if (!craftTooltip.activeSelf) craftTooltip.SetActive(true);
        craftTooltip.transform.SetAsLastSibling();
    }

    string Signature(YardPack pack)
    {
        var parts = new List<string>();
        for (int i = 0; i < recipes.Length; i++)
        {
            Recipe r = recipes[i];
            string state = Can(pack, r) ? "1" : (HasIngredients(pack, r) && SkillLocked(r) ? "2" : "0");
            parts.Add(state + (r.requiredLevel > 0 ? ":" + (int)r.requiredSkill + ":" + r.requiredLevel + ";" : ""));
        }
        return string.Join("", parts) + "|" + string.Join(",", YardKnownRecipes.Capture()) + RepairSignature(pack)
            + "|" + YardCozyArt.UiEnabled + (YardCozyArt.UiEnabled ? "|" + Mathf.RoundToInt(CraftColumnWidth()) : "");
    }

    void Rebuild(YardPack pack)
    {
        shown = Signature(pack);
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].SetActive(false);
            Destroy(rows[i]);
        }
        rows.Clear();
        cozyTallRows.Clear();
        craftRowHeights.Clear();
        craftHoverDetails.Clear();
        if (craftTooltip != null) craftTooltip.SetActive(false);
        int n = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (!Can(pack, recipes[i]) && !(HasIngredients(pack, recipes[i]) && SkillLocked(recipes[i]))) continue;
            rows.Add(Row(pack, i, n));
            n++;
        }
        n = AddRepairRows(pack, n);
        if (n == 0)
        {
            Text empty = Label(root.transform, "Nothing you can craft", 18, new Vector2(16f, -52f), new Vector2(360f, 28f), TextAnchor.MiddleLeft);
            empty.color = new Color(0.75f, 0.74f, 0.66f, 1f);
            empty.rectTransform.anchorMin = new Vector2(0f, 1f);
            empty.rectTransform.anchorMax = new Vector2(0f, 1f);
            empty.rectTransform.pivot = new Vector2(0f, 1f);
            rows.Add(empty.gameObject);
        }
        rootRt.sizeDelta = new Vector2(CraftAreaWidth(), 190f);
        WrapCraftRows(n);
    }


    static float CraftAreaWidth()
    {
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        float width = pack != null && pack.PanelRoot != null ? pack.PanelRoot.sizeDelta.x : g.windowWidth;
        return width - 2f * YardPack.PackContentInset(g);
    }

    static float CraftColumnWidth()
    {
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        int cols = Mathf.Max(1, g.craftColumns);
        return (CraftAreaWidth() - (cols - 1) * 8f) / cols;
    }

    static float CraftColumnPitch()
    {
        return CraftColumnWidth() + 8f;
    }

    GameObject Row(YardPack pack, int recipe, int slot)
    {
        return BuildRow(pack, recipes[recipe], recipe, slot);
    }

    GameObject BuildRow(YardPack pack, Recipe r, int recipe, int slot)
    {
        var go = new GameObject("Recipe" + recipe);
        go.transform.SetParent(root.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(slot * CraftColumnPitch(), -32f);
        rt.sizeDelta = new Vector2(CraftColumnWidth(), YardTuning.Current.gridInventory.craftRowHeight);
        go.AddComponent<RectMask2D>();
        var hit = go.AddComponent<Image>();
        if (!YardInventoryArt.Apply(hit, "crafting/recipe_row_normal_9slice", true))
            hit.color = new Color(0.227f, 0.227f, 0.227f, 1f);
        if (r.repair != null)
        {
            var repairClick = go.AddComponent<YardRepairClick>();
            repairClick.choice = r.repair;
        }
        else
        {
            var click = go.AddComponent<YardCraftClick>();
            click.index = recipe;
        }

        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(go.transform, false);
        var icon = iconGo.AddComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        Sprite sprite = pack.ItemSprite(r.id);
        if (sprite != null)
        {
            icon.sprite = sprite;
            icon.color = Color.white;
        }
        else icon.color = new Color(0.72f, 0.48f, 0.22f, 1f);
        var irt = icon.rectTransform;
        irt.anchorMin = new Vector2(0f, 0.5f);
        irt.anchorMax = new Vector2(0f, 0.5f);
        irt.pivot = new Vector2(0f, 0.5f);
        irt.anchoredPosition = new Vector2(6f, 0f);
        irt.sizeDelta = new Vector2(24f, 24f);

        string title = pack.ItemName(r.id);
        if (r.output > 1) title = r.output + " x " + title;
        Text name = Label(go.transform, title, 15, new Vector2(34f, -3f), new Vector2(110f, 24f), TextAnchor.MiddleLeft);
        name.gameObject.name = "RecipeName";
        name.rectTransform.anchorMin = new Vector2(0f, 1f);
        name.rectTransform.anchorMax = new Vector2(0f, 1f);
        name.rectTransform.pivot = new Vector2(0f, 1f);
        if (r.repair != null)
        {
            name.text = "Repair " + pack.ItemName(r.id);
            name.fontSize = YardTuning.Current.durability.repairTitleFontSize;
            name.rectTransform.sizeDelta = new Vector2(110f, 24f);
        }
        Text cost = Label(go.transform, Cost(pack, r).Replace("\n", "  "), 12, new Vector2(146f, -3f), new Vector2(CraftColumnWidth() - 150f, 24f), TextAnchor.MiddleLeft);
        cost.gameObject.name = "Cost";
        cost.rectTransform.anchorMin = new Vector2(0f, 1f);
        cost.rectTransform.anchorMax = new Vector2(0f, 1f);
        cost.rectTransform.pivot = new Vector2(0f, 1f);
        cost.color = new Color(0.96f, 0.93f, 0.82f, 1f);
        cost.fontSize = Mathf.Max(cost.fontSize, 15);
        bool station = r.needsWorkbench || r.needsLitCampfire;
        if (station)
        {
            cost.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, CraftColumnWidth() - 180f), 24f);
            AddStationBadge(go.transform, pack, r.needsWorkbench ? "workbench" : "camp", r.needsWorkbench ? "W" : "F");
        }
        if (YardCozyArt.UiEnabled)
        {
            const int minFont = 14;
            string fullCost = cost.text ?? "";
            string fullName = name.text ?? "";
            cost.horizontalOverflow = HorizontalWrapMode.Overflow;
            cost.verticalOverflow = VerticalWrapMode.Overflow;
            float avail = Mathf.Max(0f, cost.rectTransform.sizeDelta.x);
            if (CraftTextWidth(fullCost, cost.fontSize) > avail)
            {
                if (CraftTextWidth(fullCost, minFont) <= avail)
                {
                    cost.fontSize = minFont;
                }
                else
                {
                    // Use a taller row: recipe name above, ingredients across the remaining width below.
                    cozyTallRows.Add(go);
                    rt.sizeDelta = new Vector2(CraftColumnWidth(), Mathf.Max(44f, YardTuning.Current.gridInventory.craftRowHeight));
                    avail = Mathf.Max(0f, CraftColumnWidth() - 34f - (station ? 34f : 6f));
                    name.rectTransform.anchoredPosition = new Vector2(34f, -2f);
                    name.rectTransform.sizeDelta = new Vector2(avail, 20f);
                    cost.rectTransform.anchoredPosition = new Vector2(34f, -22f);
                    cost.rectTransform.sizeDelta = new Vector2(avail, 20f);
                    while (cost.fontSize > minFont && CraftTextWidth(fullCost, cost.fontSize) > avail)
                        cost.fontSize--;
                }
            }
            // Keep the full ingredient list. LayoutCraftRows wraps it to the row width so it is not clipped at 720p.
            cost.text = fullCost;
            cost.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (cozyTallRows.Contains(go))
                name.text = fullName;
            if (cost.text != fullCost || name.text != fullName)
                craftHoverDetails[go] = fullName + ": " + fullCost;
        }
        if (SkillLocked(r))
        {
            if (!YardInventoryArt.Apply(hit, "crafting/recipe_row_disabled_9slice", true))
                hit.color = new Color(0.16f, 0.16f, 0.16f, 1f);
            icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 0.5f);
            cost.color = new Color(0.90f, 0.62f, 0.48f, 1f);
        }
        return go;
    }

    string Cost(YardPack pack, Recipe r)
    {
        if (r.repair != null)
        {
            return r.repair.location + " (" + r.repair.remaining + "/" + r.repair.max + ")\n"
                + r.counts[0] + " Stone, " + r.counts[1] + " Thatch";
        }
        var bits = new List<string>();
        for (int i = 0; i < r.needs.Length; i++)
            bits.Add(r.counts[i] + " " + pack.ItemName(r.needs[i]));
        if (SkillLocked(r)) bits.Insert(0, YardSkills.Requirement(r.requiredSkill, r.requiredLevel));
        return string.Join("\n", bits);
    }

    static bool IsKnown(Recipe r)
    {
        return r.knownByDefault || YardKnownRecipes.Contains(r.id);
    }

    public static bool Knows(string recipeId)
    {
        if (current == null) return YardKnownRecipes.Contains(recipeId);
        foreach (Recipe r in current.recipes)
            if (r.id == recipeId) return IsKnown(r);
        return false;
    }

    public static bool IsLearnable(string recipeId)
    {
        if (current == null || string.IsNullOrEmpty(recipeId)) return false;
        foreach (Recipe r in current.recipes)
            if (r.id == recipeId) return !r.knownByDefault;
        return false;
    }

    void AddStationBadge(Transform parent, YardPack pack, string stationItemId, string fallbackMark)
    {
        var badge = new GameObject("StationBadge");
        badge.transform.SetParent(parent, false);
        var brt = badge.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(1f, 1f);
        brt.anchorMax = new Vector2(1f, 1f);
        brt.pivot = new Vector2(1f, 1f);
        brt.anchoredPosition = new Vector2(-6f, -6f);
        brt.sizeDelta = new Vector2(24f, 24f);
        var bg = badge.AddComponent<Image>();
        bg.color = new Color(0.12f, 0.13f, 0.11f, 0.92f);
        bg.raycastTarget = false;

        Sprite stSprite = pack != null ? pack.ItemSprite(stationItemId) : null;
        if (stSprite != null)
        {
            var iconGo = new GameObject("StationIcon");
            iconGo.transform.SetParent(badge.transform, false);
            var img = iconGo.AddComponent<Image>();
            img.sprite = stSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var irt = img.rectTransform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2f, 2f);
            irt.offsetMax = new Vector2(-2f, -2f);
        }
        else
        {
            Text t = Label(badge.transform, fallbackMark, 13, Vector2.zero, new Vector2(24f, 24f), TextAnchor.MiddleCenter);
            t.color = new Color(0.95f, 0.85f, 0.55f, 1f);
        }
    }

    bool Can(YardPack pack, Recipe r)
    {
        if (!IsKnown(r)) return false;
        YardTuning.CraftingGroup crafting = YardTuning.Current.crafting;
        if (r.needsWorkbench)
        {
            float range = crafting != null ? crafting.workbenchStationRangeTiles : 4f;
            if (!YardWorkbench.PlayerNear(range)) return false;
        }
        if (r.needsLitCampfire)
        {
            float range = crafting != null ? crafting.campfireStationRangeTiles : 4f;
            if (!YardCamp.LitCampfireNearPlayer(range)) return false;
        }
        return !SkillLocked(r) && HasIngredients(pack, r);
    }

    public bool TryCraft(string recipeId)
    {
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].id != recipeId) continue;
            int before = 0;
            YardPack pack = Object.FindObjectOfType<YardPack>();
            if (pack != null) before = pack.Count(recipeId);
            Make(i);
            pack = Object.FindObjectOfType<YardPack>();
            return pack != null && pack.Count(recipeId) > before;
        }
        return false;
    }

    public void Make(int index)
    {
        if (index < 0 || index >= recipes.Length) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.Holding || YardSkills.BlocksInput || YardWorldMap.BlocksInput) return;
        Recipe r = recipes[index];
        if (!IsKnown(r)) return;
        if (!Can(pack, r)) return;
        var spent = new List<string>();
        var spentN = new List<int>();
        for (int i = 0; i < r.needs.Length; i++)
        {
            if (!pack.Consume(r.needs[i], r.counts[i]))
            {
                for (int k = 0; k < spent.Count; k++) pack.Give(spent[k], spentN[k]);
                return;
            }
            spent.Add(r.needs[i]);
            spentN.Add(r.counts[i]);
        }
        if (!pack.Give(r.id, r.output))
        {
            for (int k = 0; k < spent.Count; k++) pack.Give(spent[k], spentN[k]);
            return;
        }
        shown = "";
    }

    Text Label(Transform parent, string value, int size, Vector2 pos, Vector2 sizeDelta, TextAnchor align)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = align;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        return text;
    }
}

public class YardKnownRecipesClick : MonoBehaviour, IPointerClickHandler
{
    public YardCraft craft;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (craft != null) craft.ToggleKnownRecipes();
    }
}

public class YardCraftClick : MonoBehaviour, IPointerClickHandler
{
    public int index;

    public void OnPointerClick(PointerEventData eventData)
    {
        YardCraft craft = Object.FindObjectOfType<YardCraft>();
        if (craft == null) return;
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            craft.TogglePin(index);
            return;
        }
        if (eventData.button != PointerEventData.InputButton.Left) return;
        craft.Make(index);
    }
}
