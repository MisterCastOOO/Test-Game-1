using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Pin a recipe and track its missing materials on the HUD.
// Right-click a recipe in the crafting list to pin or unpin it.
public partial class YardCraft
{
    public static string PinnedRecipe { get; private set; }

    public void TogglePin(int index)
    {
        if (index < 0 || index >= recipes.Length) return;
        Recipe r = recipes[index];
        if (r == null || r.repair != null || !IsKnown(r)) return;
        PinnedRecipe = PinnedRecipe == r.id ? null : r.id;
        YardHud.ShowMessage(PinnedRecipe == null ? "Recipe unpinned." : "Pinned recipe: " + RecipeName(r.id));
    }

    public static void SetPinned(string id)
    {
        PinnedRecipe = string.IsNullOrEmpty(id) ? null : id;
    }

    static string RecipeName(string id)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        string name = pack != null ? pack.ItemName(id) : null;
        return string.IsNullOrEmpty(name) ? id : name;
    }

    // Lines describing the pinned recipe and how many of each material are still missing.
    public static string PinnedText()
    {
        if (string.IsNullOrEmpty(PinnedRecipe)) return null;
        YardCraft craft = Object.FindObjectOfType<YardCraft>();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (craft == null || pack == null) return null;
        Recipe r = null;
        foreach (Recipe candidate in craft.recipes)
            if (candidate.id == PinnedRecipe) { r = candidate; break; }
        if (r == null || !IsKnown(r)) return null;
        var sb = new System.Text.StringBuilder();
        sb.Append("Pinned: ").Append(RecipeName(r.id));
        bool missing = false;
        for (int i = 0; i < r.needs.Length; i++)
        {
            if (r.counts[i] <= 0) continue;
            int have = pack.Count(r.needs[i]);
            int need = r.counts[i];
            sb.Append("\n").Append(RecipeName(r.needs[i])).Append(" ").Append(Mathf.Min(have, need)).Append("/").Append(need);
            if (have < need) { sb.Append("  (need ").Append(need - have).Append(")"); missing = true; }
        }
        if (!missing) sb.Append("\nReady to craft");
        return sb.ToString();
    }
}

public class YardPinnedRecipeHud : MonoBehaviour
{
    Text label;
    GameObject canvasGo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) { YardCraft.SetPinned(null); return; }
        if (scene.name != YardSave.YardScene) return;
        if (FindObjectOfType<YardPinnedRecipeHud>() != null) return;
        new GameObject("YardPinnedRecipeHud").AddComponent<YardPinnedRecipeHud>();
    }

    void Update()
    {
        string text = YardTuning.Current.pinnedRecipe.enabled ? YardCraft.PinnedText() : null;
        if (text == null)
        {
            if (canvasGo != null) canvasGo.SetActive(false);
            return;
        }
        if (canvasGo == null) Build();
        canvasGo.SetActive(true);
        label.text = text;
    }

    void Build()
    {
        canvasGo = new GameObject("PinnedRecipeCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var go = new GameObject("PinnedRecipe", typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        var bg = go.AddComponent<Image>();
        bg.color = new Color(0.10f, 0.08f, 0.06f, 0.82f);
        bg.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = YardTuning.Current.pinnedRecipe.hudPosition;
        rt.sizeDelta = YardTuning.Current.pinnedRecipe.hudSize;
        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        label = textGo.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 20;
        label.alignment = TextAnchor.UpperLeft;
        label.color = new Color(0.98f, 0.94f, 0.82f, 1f);
        label.raycastTarget = false;
        var trt = label.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(10f, 6f);
        trt.offsetMax = new Vector2(-10f, -6f);
    }
}
