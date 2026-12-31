using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Terraria-style list. Sits under the pack, or under the chest when that is open.
[DefaultExecutionOrder(200)]
public class YardCraft : MonoBehaviour
{
    class Recipe
    {
        public string id;
        public string[] needs;
        public int[] counts;
        // Basic recipes are known from the start. Others must be learned from books or trainers.
        public bool knownByDefault = true;
        public bool needsLitCampfire;
    }

    static YardCraft current;
    readonly Recipe[] recipes =
    {
        new Recipe { id = "camp", needs = new[] { "twig", "thatch" }, counts = new[] { 6, 2 } },
        new Recipe { id = "starter", needs = new[] { "flint", "stone" }, counts = new[] { 1, 1 } },
        // Provisional ingredients until the final meals, leather, armor, and bows exist.
        new Recipe { id = "heartyMeal", needs = new[] { "bread" }, counts = new[] { 1 }, knownByDefault = false, needsLitCampfire = true },
        new Recipe { id = "leatherArmor", needs = new[] { "leather" }, counts = new[] { 3 }, knownByDefault = false },
        new Recipe { id = "bow", needs = new[] { "log", "bowstring" }, counts = new[] { 1, 1 }, knownByDefault = false }
    };

    Font font;
    GameObject root;
    RectTransform rootRt;
    readonly List<GameObject> rows = new List<GameObject>();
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
            else if (r.id == "heartyMeal") r.counts = new[] { Mathf.Max(1, books.heartyMealBread) };
            else if (r.id == "leatherArmor") r.counts = new[] { Mathf.Max(1, books.leatherArmorLeather) };
            else if (r.id == "bow") r.counts = new[] { Mathf.Max(1, books.bowLogs), Mathf.Max(1, books.bowStrings) };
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
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("CraftRoot");
        root.transform.SetParent(canvasGo.transform, false);
        rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.sizeDelta = new Vector2(520f, 150f);
        var bg = root.AddComponent<Image>();
        bg.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        var rim = root.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);
        Text title = Label(root.transform, "CRAFT", 22, new Vector2(16f, -8f), new Vector2(200f, 28f), TextAnchor.MiddleLeft);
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
        toggleImage.color = new Color(0.227f, 0.227f, 0.227f, 1f);
        var toggleClick = toggle.AddComponent<YardKnownRecipesClick>();
        toggleClick.craft = this;
        Label(toggle.transform, "Known recipes", 16, Vector2.zero, new Vector2(150f, 28f), TextAnchor.MiddleCenter);

        knownPanel = new GameObject("KnownRecipes");
        knownPanel.transform.SetParent(canvasGo.transform, false);
        var krt = knownPanel.AddComponent<RectTransform>();
        krt.anchorMin = new Vector2(0f, 1f);
        krt.anchorMax = new Vector2(0f, 1f);
        krt.pivot = new Vector2(0f, 1f);
        krt.anchoredPosition = new Vector2(28f, -24f);
        krt.sizeDelta = new Vector2(420f, 150f);
        var kbg = knownPanel.AddComponent<Image>();
        kbg.color = new Color(0.10f, 0.11f, 0.09f, 0.96f);
        var krim = knownPanel.AddComponent<Outline>();
        krim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        krim.effectDistance = new Vector2(3f, -3f);
        knownPanel.SetActive(false);
        knownPanelVisible = false;

        root.SetActive(false);
    }

    bool knownPanelVisible;
    string knownShown = "";

    public void ToggleKnownRecipes()
    {
        knownPanelVisible = !knownPanelVisible;
        knownShown = "";
    }

    void ShowKnownRecipes(YardPack pack)
    {
        if (knownPanel == null) return;
        if (knownPanel.activeSelf != knownPanelVisible) knownPanel.SetActive(knownPanelVisible);
        if (!knownPanelVisible) return;
        RectTransform anchor = pack.PanelRoot;
        if (anchor != null)
            knownPanel.GetComponent<RectTransform>().anchoredPosition =
                anchor.anchoredPosition + new Vector2(anchor.sizeDelta.x + 16f, 0f);
        string sig = string.Join(",", YardKnownRecipes.Capture());
        if (sig == knownShown && knownPanel.transform.childCount > 0) return;
        knownShown = sig;
        for (int i = 0; i < knownPanel.transform.childCount; i++)
            Destroy(knownPanel.transform.GetChild(i).gameObject);
        Label(knownPanel.transform, "KNOWN RECIPES", 22, new Vector2(16f, -8f), new Vector2(388f, 28f), TextAnchor.MiddleLeft);
        float y = -44f;
        int learnedCount = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool basic = pass == 1;
            if (basic)
            {
                if (learnedCount == 0)
                {
                    Label(knownPanel.transform, "Read a skill book to learn a new recipe.", 16, new Vector2(16f, y), new Vector2(388f, 28f), TextAnchor.MiddleLeft);
                    y -= 32f;
                }
                y -= 8f;
            }
            Label(knownPanel.transform, basic ? "Basic recipes" : "Learned recipes", 16,
                new Vector2(16f, y), new Vector2(388f, 26f), TextAnchor.MiddleLeft);
            y -= 28f;
            foreach (Recipe r in recipes)
            {
                if (r.knownByDefault != basic || !IsKnown(r)) continue;
                if (!basic) learnedCount++;
                Label(knownPanel.transform, pack.ItemName(r.id), 18, new Vector2(16f, y), new Vector2(388f, 24f), TextAnchor.MiddleLeft);
                y -= 24f;
                var ingredients = new List<string>();
                for (int i = 0; i < r.needs.Length; i++)
                    ingredients.Add(r.counts[i] + " " + pack.ItemName(r.needs[i]));
                string line = string.Join(", ", ingredients);
                if (r.needsLitCampfire) line += "   (near a lit campfire)";
                Text detail = Label(knownPanel.transform, line, 14, new Vector2(16f, y), new Vector2(388f, 22f), TextAnchor.MiddleLeft);
                detail.color = new Color(0.75f, 0.74f, 0.66f, 1f);
                y -= 30f;
            }
        }
        knownPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(420f, -y + 10f);
    }

    void LateUpdate()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool show = pack != null && pack.IsOpen && root != null;
        if (root != null && root.activeSelf != show) root.SetActive(show);
        if (knownPanel != null && !show && knownPanel.activeSelf) knownPanel.SetActive(false);
        if (!show) return;
        ShowKnownRecipes(pack);
        RectTransform under = pack.PanelRoot;
        foreach (YardChest chest in Object.FindObjectsOfType<YardChest>())
        {
            if (!chest.IsOpen || chest.PanelRoot == null) continue;
            under = chest.PanelRoot;
            break;
        }
        if (under != null)
            rootRt.anchoredPosition = under.anchoredPosition + new Vector2(0f, -under.sizeDelta.y - 10f);
        string sig = Signature(pack);
        if (sig != shown) Rebuild(pack);
    }

    string Signature(YardPack pack)
    {
        var parts = new List<string>();
        for (int i = 0; i < recipes.Length; i++)
            parts.Add(Can(pack, recipes[i]) ? "1" : "0");
        parts.Add("|");
        parts.Add(string.Join(",", YardKnownRecipes.Capture()));
        return string.Join("", parts);
    }

    void Rebuild(YardPack pack)
    {
        shown = Signature(pack);
        for (int i = 0; i < rows.Count; i++) Destroy(rows[i]);
        rows.Clear();
        int n = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (!Can(pack, recipes[i])) continue;
            rows.Add(Row(pack, i, n));
            n++;
        }
        if (n == 0)
        {
            Text empty = Label(root.transform, "Nothing you can craft", 18, new Vector2(16f, -52f), new Vector2(360f, 28f), TextAnchor.MiddleLeft);
            empty.color = new Color(0.75f, 0.74f, 0.66f, 1f);
            empty.rectTransform.anchorMin = new Vector2(0f, 1f);
            empty.rectTransform.anchorMax = new Vector2(0f, 1f);
            empty.rectTransform.pivot = new Vector2(0f, 1f);
            rows.Add(empty.gameObject);
        }
        rootRt.sizeDelta = new Vector2(Mathf.Max(360f, 16f + n * 250f), 150f);
    }

    GameObject Row(YardPack pack, int recipe, int slot)
    {
        Recipe r = recipes[recipe];
        var go = new GameObject("Recipe" + recipe);
        go.transform.SetParent(root.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f + slot * 250f, -40f);
        rt.sizeDelta = new Vector2(230f, 96f);
        var hit = go.AddComponent<Image>();
        hit.color = new Color(0.227f, 0.227f, 0.227f, 1f);
        var click = go.AddComponent<YardCraftClick>();
        click.index = recipe;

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
        irt.anchoredPosition = new Vector2(8f, 6f);
        irt.sizeDelta = new Vector2(52f, 52f);

        Text name = Label(go.transform, pack.ItemName(r.id), 18, new Vector2(68f, -8f), new Vector2(150f, 24f), TextAnchor.MiddleLeft);
        name.rectTransform.anchorMin = new Vector2(0f, 1f);
        name.rectTransform.anchorMax = new Vector2(0f, 1f);
        name.rectTransform.pivot = new Vector2(0f, 1f);
        Text cost = Label(go.transform, Cost(pack, r), 14, new Vector2(68f, -34f), new Vector2(154f, 48f), TextAnchor.UpperLeft);
        cost.rectTransform.anchorMin = new Vector2(0f, 1f);
        cost.rectTransform.anchorMax = new Vector2(0f, 1f);
        cost.rectTransform.pivot = new Vector2(0f, 1f);
        cost.color = new Color(0.75f, 0.74f, 0.66f, 1f);
        return go;
    }

    string Cost(YardPack pack, Recipe r)
    {
        var bits = new List<string>();
        for (int i = 0; i < r.needs.Length; i++)
            bits.Add(r.counts[i] + " " + pack.ItemName(r.needs[i]));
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

    bool Can(YardPack pack, Recipe r)
    {
        if (!IsKnown(r)) return false;
        if (r.needsLitCampfire && !YardCamp.LitCampfireNearPlayer()) return false;
        for (int i = 0; i < r.needs.Length; i++)
            if (pack.Count(r.needs[i]) < r.counts[i]) return false;
        return true;
    }

    public void Make(int index)
    {
        if (index < 0 || index >= recipes.Length) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.Holding) return;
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
        if (!pack.Give(r.id, 1))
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
        if (eventData.button != PointerEventData.InputButton.Left) return;
        YardCraft craft = Object.FindObjectOfType<YardCraft>();
        if (craft != null) craft.Make(index);
    }
}
