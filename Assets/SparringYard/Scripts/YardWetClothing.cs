using UnityEngine;
using UnityEngine.UI;

// Wet clothing from rain speeds heat loss. Clothing dries by a lit fire or under shelter.
public class YardWetClothing : MonoBehaviour
{
    static YardWetClothing current;
    float wet; // 0 dry .. 1 soaked
    float lastMinutes = -1f;
    Text label;
    GameObject canvasGo;

    public static YardTuning.WetClothingGroup T
    {
        get
        {
            if (YardTuning.Current.wetClothing == null) YardTuning.Current.wetClothing = new YardTuning.WetClothingGroup();
            return YardTuning.Current.wetClothing;
        }
    }

    public static float Wetness { get { return current != null ? current.wet : 0f; } }

    public static float HeatLossMultiplier
    {
        get
        {
            if (!T.enabled || current == null) return 1f;
            return 1f + Mathf.Max(0f, T.maxExtraHeatLoss) * Mathf.Clamp01(current.wet);
        }
    }

    public static void SetWetness(float value)
    {
        if (current == null) current = FindObjectOfType<YardWetClothing>();
        if (current != null) current.wet = Mathf.Clamp01(value);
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
        if (FindObjectOfType<YardWetClothing>() != null) return;
        current = new GameObject("YardWetClothing").AddComponent<YardWetClothing>();
    }

    void Awake() { current = this; }

    void Update()
    {
        if (!T.enabled) { Hide(); return; }
        float now = YardTime.Current != null ? YardTime.Current.GameMinutes : 0f;
        if (lastMinutes < 0f) lastMinutes = now;
        float hours = Mathf.Max(0f, now - lastMinutes) / 60f;
        lastMinutes = now;
        if (hours > 0f && hours < 48f) Advance(hours);
        Show();
    }

    void Advance(float hours)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        bool sheltered = player != null && YardBuild.IsSheltered(player.transform.position);
        bool fire = YardCamp.LitCampfireNearPlayer(Mathf.Max(0.1f, T.fireRangeTiles));
        bool raining = YardWeather.IsRaining || YardWeather.IsStorming;
        if (fire) wet -= Mathf.Max(0f, T.fireDryPerHour) * hours;
        else if (sheltered) wet -= Mathf.Max(0f, T.shelterDryPerHour) * hours;
        else if (raining) wet += Mathf.Max(0f, T.wetPerHour) * hours;
        else wet -= Mathf.Max(0f, T.openAirDryPerHour) * hours;
        wet = Mathf.Clamp01(wet);
    }

    void Hide() { if (canvasGo != null) canvasGo.SetActive(false); }

    void Show()
    {
        if (wet < T.showAbove)
        {
            Hide();
            return;
        }
        if (canvasGo == null) Build();
        canvasGo.SetActive(true);
        label.text = wet >= 0.66f ? "Soaked" : "Wet";
    }

    void Build()
    {
        canvasGo = new GameObject("WetClothingCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var go = new GameObject("WetLabel", typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 22;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = new Color(0.55f, 0.78f, 1f, 1f);
        label.raycastTarget = false;
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        var rt = label.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = T.labelPosition;
        rt.sizeDelta = new Vector2(160f, 32f);
    }
}
