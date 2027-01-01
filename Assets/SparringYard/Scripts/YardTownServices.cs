using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Town services in generated towns, paid in items (coins are on hold).
// - The blacksmith and the farmer teach recipes, which unlock in the existing crafting list.
// - The innkeeper runs a tavern: rents a bed for the night and sells food.
// Stand next to one of them and press E. In the window: 1-4 choose, Enter confirm, E or Esc close.
public class YardTownServices : MonoBehaviour
{
    public static YardTownServices Current { get; private set; }

    class Offer
    {
        public string label;
        public string recipeId;   // trainer offer
        public string itemId;     // food offer
        public int itemCount;
        public bool bed;
        public string costId;
        public int costCount;
    }

    TopDownWalker player;
    YardRoutine openNpc;
    string openRole;
    int selected;
    readonly List<Offer> offers = new List<Offer>();
    GameObject canvasGo;
    Text panelText;
    Text promptText;
    string message = "";

    public static YardTuning.TownServicesGroup T
    {
        get
        {
            if (YardTuning.Current.townServices == null) YardTuning.Current.townServices = new YardTuning.TownServicesGroup();
            return YardTuning.Current.townServices;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.townServices) return;
        if (FindObjectOfType<YardTownServices>() != null) return;
        new GameObject("YardTownServices").AddComponent<YardTownServices>();
    }

    void Awake() { Current = this; }
    void OnDestroy() { if (Current == this) Current = null; }

    static float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    static string RoleOf(YardRoutine npc)
    {
        if (npc == null || string.IsNullOrEmpty(npc.NpcId) || !npc.NpcId.StartsWith("town_")) return null;
        string name = npc.DisplayName;
        if (name == "Blacksmith" || name == "Farmer" || name == "Innkeeper") return name;
        return null;
    }

    public static bool TryNearestServiceDistance(Vector2 playerPos, out float distance)
    {
        distance = 0f;
        if (Current == null || Current.openNpc != null) return false;
        float best = Mathf.Max(0.5f, T.interactRangeTiles) * Tile;
        bool found = false;
        foreach (YardRoutine npc in YardRoutine.ActiveNpcs)
        {
            if (RoleOf(npc) == null || npc.IsHiddenAtHome) continue;
            float d = Vector2.Distance(playerPos, npc.transform.position);
            if (d <= best) { best = d; found = true; }
        }
        distance = best;
        return found;
    }

    YardRoutine NearestServiceNpc()
    {
        if (player == null) return null;
        YardRoutine best = null;
        float bestD = Mathf.Max(0.5f, T.interactRangeTiles) * Tile;
        foreach (YardRoutine npc in YardRoutine.ActiveNpcs)
        {
            if (RoleOf(npc) == null || npc.IsHiddenAtHome) continue;
            float d = Vector2.Distance(player.Feet(), npc.transform.position);
            if (d <= bestD) { bestD = d; best = npc; }
        }
        return best;
    }

    void BuildOffers(string role)
    {
        offers.Clear();
        YardTuning.TownServicesGroup t = T;
        if (role == "Blacksmith")
        {
            offers.Add(new Offer { label = "Learn: Leather armor", recipeId = "leatherArmor", costId = t.blacksmithArmorCostId, costCount = t.blacksmithArmorCost });
            offers.Add(new Offer { label = "Learn: Bow", recipeId = "bow", costId = t.blacksmithBowCostId, costCount = t.blacksmithBowCost });
        }
        else if (role == "Farmer")
        {
            offers.Add(new Offer { label = "Learn: Hearty campfire meal", recipeId = "heartyMeal", costId = t.farmerMealCostId, costCount = t.farmerMealCost });
        }
        else if (role == "Innkeeper")
        {
            offers.Add(new Offer { label = "Rent a bed for the night", bed = true, costId = t.bedCostId, costCount = t.bedCost });
            offers.Add(new Offer { label = "Buy bread", itemId = "bread", itemCount = 1, costId = t.breadCostId, costCount = t.breadCost });
            offers.Add(new Offer { label = "Buy cooked meat", itemId = "cookedmeat", itemCount = 1, costId = t.cookedMeatCostId, costCount = t.cookedMeatCost });
        }
    }

    void Update()
    {
        if (!YardTuning.ForestOnly.townServices) return;
        if (!T.enabled) return;
        if (player == null) player = FindObjectOfType<TopDownWalker>();

        if (openNpc != null)
        {
            if (openNpc == null || openNpc.IsHiddenAtHome
                || player == null || Vector2.Distance(player.Feet(), openNpc.transform.position) > (T.interactRangeTiles + 1.5f) * Tile)
            {
                Close();
            }
            else if (Input.GetKeyDown(KeyCode.Escape)) { YardInteract.ConsumeEsc(); Close(); }
            else if (Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.ClosedWindow)) { YardInteract.ConsumeE(); Close(); }
            else
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) selected = 0;
                if (Input.GetKeyDown(KeyCode.Alpha2)) selected = 1;
                if (Input.GetKeyDown(KeyCode.Alpha3)) selected = 2;
                if (Input.GetKeyDown(KeyCode.Alpha4)) selected = 3;
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Confirm();
            }
            Draw();
            return;
        }

        YardRoutine npc = NearestServiceNpc();
        if (npc != null && Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.Service) && !YardInteract.BlocksWorldE
            && !YardContracts.AnyWindowOpen)
        {
            YardInteract.ConsumeE();
            if (YardNotoriety.RefusesService)
            {
                YardHud.ShowMessage(RoleOf(npc) + ": We don't serve criminals here.");
                return;
            }
            openNpc = npc;
            openRole = RoleOf(npc);
            selected = 0;
            message = "";
            BuildOffers(openRole);
        }
        EnsureUi();
        bool show = npc != null && openNpc == null;
        Show(promptText, show);
        if (show) promptText.text = "Press E to talk to the " + RoleOf(npc) + (RoleOf(npc) == "Innkeeper" ? " (tavern)" : " (trainer)");
    }

    static string ItemName(string id)
    {
        switch (id)
        {
            case "hide": return "hide";
            case "log": return "log";
            case "stone": return "stone";
            case "rawmeat": return "raw meat";
            case "twig": return "twig";
            default: return id;
        }
    }

    static int Price(Offer o)
    {
        return YardNotoriety.PriceFor(Mathf.Max(0, o.costCount));
    }

    static string CostText(Offer o)
    {
        int price = Price(o);
        string itemName = ItemName(o.costId);
        bool noPlural = itemName.EndsWith("s");
        return price + " " + itemName + (price == 1 || noPlural ? "" : "s");
    }

    void Confirm()
    {
        if (offers.Count == 0) return;
        selected = Mathf.Clamp(selected, 0, offers.Count - 1);
        Offer o = offers[selected];
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null) return;

        if (o.recipeId != null && (YardKnownRecipes.Contains(o.recipeId) || !YardCraft.IsLearnable(o.recipeId)))
        {
            message = "You already know this recipe.";
            return;
        }
        if (o.bed)
        {
            if (!YardSleep.IsNight()) { message = "The bed can only be rented at night."; return; }
            if (YardSleep.IsSleeping) return;
        }
        int cost = Price(o);
        if (pack.Count(o.costId) < cost)
        {
            message = "You need " + CostText(o) + ".";
            return;
        }
        if (cost > 0) pack.Consume(o.costId, cost);

        if (o.recipeId != null)
        {
            YardKnownRecipes.Learn(o.recipeId);
            message = "Learned. The recipe is now in your crafting list.";
        }
        else if (o.itemId != null)
        {
            // Refuse before taking payment if the bought item would not fit in the pack.
            if (!pack.CanFit(o.itemId, Mathf.Max(1, o.itemCount)))
            {
                if (cost > 0) pack.Give(o.costId, cost);
                message = "Your pack has no room for that. Nothing was bought.";
                return;
            }
            pack.Give(o.itemId, Mathf.Max(1, o.itemCount));
            message = "Bought " + o.label.Replace("Buy ", "") + ".";
        }
        else if (o.bed)
        {
            Close();
            YardSleep.BeginAtTavern();
        }
    }

    public bool IsWindowOpen { get { return openNpc != null; } }
    public static bool AnyWindowOpen { get { return Current != null && Current.IsWindowOpen; } }
    public void CloseWindow() { Close(); }

    void Close()
    {
        openNpc = null;
        openRole = null;
        if (panelText != null) Show(panelText, false);
    }

    void EnsureUi()
    {
        if (canvasGo != null) return;
        canvasGo = new GameObject("TownServicesCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 262;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        panelText = MakeText("Panel", new Vector2(0.5f, 0.5f), new Vector2(680f, 330f), Vector2.zero, 24, TextAnchor.UpperLeft, true);
        promptText = MakeText("Prompt", new Vector2(0.5f, 0f), new Vector2(700f, 40f), new Vector2(0f, 160f), 24, TextAnchor.MiddleCenter, false);
    }

    Text MakeText(string name, Vector2 anchor, Vector2 size, Vector2 offset, int fontSize, TextAnchor align, bool panel)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        if (panel)
        {
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.11f, 0.07f, 0.94f);
            bg.raycastTarget = false;
        }
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = offset;
        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var text = textGo.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.alignment = align;
        text.color = new Color(0.98f, 0.94f, 0.82f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(18f, 12f);
        trt.offsetMax = new Vector2(-18f, -12f);
        go.SetActive(false);
        return text;
    }

    static void Show(Text t, bool on)
    {
        if (t != null && t.transform.parent.gameObject.activeSelf != on) t.transform.parent.gameObject.SetActive(on);
    }

    void Draw()
    {
        if (openNpc == null) return;
        EnsureUi();
        Show(panelText, true);
        Show(promptText, false);
        YardPack pack = FindObjectOfType<YardPack>();
        var sb = new System.Text.StringBuilder();
        sb.Append(openRole == "Innkeeper" ? "Tavern - Innkeeper" : openRole + " - Skill trainer").Append("\n\n");
        for (int i = 0; i < offers.Count; i++)
        {
            Offer o = offers[i];
            sb.Append(i == selected ? "> " : "   ").Append(i + 1).Append(". ").Append(o.label);
            sb.Append("   Cost: ").Append(CostText(o));
            if (o.recipeId != null && YardKnownRecipes.Contains(o.recipeId)) sb.Append("   (already learned)");
            sb.Append("\n");
        }
        if (pack != null && offers.Count > 0)
        {
            var seen = new HashSet<string>();
            sb.Append("\nYou have:");
            foreach (Offer o in offers)
                if (seen.Add(o.costId)) sb.Append("  ").Append(pack.Count(o.costId)).Append(" ").Append(ItemName(o.costId));
            sb.Append("\n");
        }
        if (!string.IsNullOrEmpty(message)) sb.Append("\n").Append(message).Append("\n");
        sb.Append("\n1-4 choose    Enter confirm    E or Esc close");
        panelText.text = sb.ToString();
    }
}
