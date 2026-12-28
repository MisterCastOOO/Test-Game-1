using UnityEngine;
using UnityEngine.UI;

public class YardHud : MonoBehaviour
{
    Image fill;
    float fillWidth;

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

        var imgGo = new GameObject("HealthBar");
        imgGo.transform.SetParent(canvasGo.transform, false);
        var img = imgGo.AddComponent<Image>();
        img.sprite = bar;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-28f, -24f);
        rt.sizeDelta = new Vector2(483f, 75f);

        // The painted red sits inside the frame, from x 7-117 and y 8-15 on the 161x25 art.
        float left = 7f / 161f * rt.sizeDelta.x;
        float top = 8f / 25f * rt.sizeDelta.y;
        fillWidth = 111f / 161f * rt.sizeDelta.x;
        float fillHeight = 8f / 25f * rt.sizeDelta.y;
        MakeStrip(imgGo.transform, "HealthEmpty", new Color(0.16f, 0.07f, 0.06f, 1f), left, top, fillWidth, fillHeight);
        fill = MakeStrip(imgGo.transform, "HealthFill", new Color(0.80f, 0.13f, 0.11f, 1f), left, top, fillWidth, fillHeight);
    }

    static Image MakeStrip(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return img;
    }

    void Update()
    {
        if (fill == null) return;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        float frac = 1f;
        if (player != null && player.maxHealth > 0)
            frac = Mathf.Clamp01((float)player.Health / player.maxHealth);
        var rt = fill.rectTransform;
        rt.sizeDelta = new Vector2(fillWidth * frac, rt.sizeDelta.y);
    }
}
