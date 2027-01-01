using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class YardHud : MonoBehaviour
{
    Image fill;
    Texture2D fillTex;
    Texture2D thirstTex;
    Texture2D hungerTex;
    Texture2D staminaTex;
    Texture2D sleepTex;
    static readonly Color StaminaColor = new Color(222f / 255f, 196f / 255f, 62f / 255f, 1f);
    float shown = -1f;
    float thirstShown = -1f;
    float hungerShown = -1f;
    float staminaShown = -1f;
    float sleepShown = -1f;
    TopDownWalker player;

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
    }

    static readonly Color SleepColor = new Color(140f / 255f, 96f / 255f, 190f / 255f, 1f);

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
