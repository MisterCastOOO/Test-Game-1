using UnityEngine;
using UnityEngine.UI;

public class YardHud : MonoBehaviour
{
    Image fill;
    Texture2D fillTex;
    float shown = -1f;

    // The whole inner slot, including the bottom lip and the grey track on the right.
    // Outer rows are inset so the caps stay round.
    static readonly int[] RowLeft = { 21, 21, 20, 20, 20, 20, 20, 20, 21 };
    static readonly int[] RowRight = { 152, 153, 154, 154, 154, 154, 154, 153, 152 };
    const int RowY = 8;
    const int SlotRight = 154;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Object.FindObjectOfType<YardHud>() != null) return;
        var go = new GameObject("YardHud");
        go.AddComponent<YardHud>();
    }

    void Start()
    {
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
        Paint(1f);
    }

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

    void Update()
    {
        if (fillTex == null) return;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        float frac = 1f;
        if (player != null && player.maxHealth > 0)
            frac = Mathf.Clamp01((float)player.Health / player.maxHealth);
        if (Mathf.Abs(frac - shown) < 0.001f) return;
        Paint(frac);
    }

    void Paint(float frac)
    {
        shown = frac;
        var clear = new Color(0f, 0f, 0f, 0f);
        var grey = new Color(58f / 255f, 58f / 255f, 58f / 255f, 1f);
        var red = new Color(205f / 255f, 34f / 255f, 29f / 255f, 1f);
        int tip = frac <= 0f ? 19 : 20 + Mathf.RoundToInt(134f * frac);
        for (int y = 0; y < 25; y++)
        {
            for (int x = 0; x < 161; x++)
                fillTex.SetPixel(x, y, clear);
        }
        for (int i = 0; i < RowLeft.Length; i++)
        {
            int inset = SlotRight - RowRight[i];
            int right = tip - inset;
            int texY = 24 - (RowY + i);
            for (int x = RowLeft[i]; x <= RowRight[i]; x++)
                fillTex.SetPixel(x, texY, x <= right ? red : grey);
        }
        fillTex.Apply();
    }
}
