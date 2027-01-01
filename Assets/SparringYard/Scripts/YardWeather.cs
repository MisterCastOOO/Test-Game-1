using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum YardWeatherKind
{
    Clear = 0,
    Rain = 1,
    Fog = 2,
    Storm = 3
}

// Seeded, deterministic weather driven by YardTime. Uses a simple placeholder overlay
// (animated rain streaks and translucent fog/storm tint) with no lighting changes.
public class YardWeather : MonoBehaviour
{
    public static YardWeather Current { get; private set; }

    public static YardWeatherKind CurrentKind
    {
        get { return Current != null ? Current.kind : YardWeatherKind.Clear; }
    }

    public static bool IsRaining
    {
        get { return CurrentKind == YardWeatherKind.Rain || CurrentKind == YardWeatherKind.Storm; }
    }

    public static bool IsStorming
    {
        get { return CurrentKind == YardWeatherKind.Storm; }
    }

    public static bool IsFoggy
    {
        get { return CurrentKind == YardWeatherKind.Fog; }
    }

    public static float SightMultiplier
    {
        get
        {
            if (CurrentKind != YardWeatherKind.Fog) return 1f;
            YardTuning.WeatherGroup g = Tuning();
            return Mathf.Clamp(g.fogSightMultiplier, 0.1f, 1f);
        }
    }

    public static string DisplayName
    {
        get
        {
            switch (CurrentKind)
            {
                case YardWeatherKind.Rain: return "Rain";
                case YardWeatherKind.Fog: return "Fog";
                case YardWeatherKind.Storm: return "Storm";
                default: return "Clear";
            }
        }
    }

    YardWeatherKind kind = YardWeatherKind.Clear;
    int lastSlot = -1;
    readonly Dictionary<YardCamp, float> campRainExposure = new Dictionary<YardCamp, float>();

    // Placeholder overlay UI (kept below HUD sorting orders, raycastTarget = false).
    Canvas overlayCanvas;
    Image tintOverlay;
    RectTransform streaksRoot;
    readonly List<RectTransform> streaks = new List<RectTransform>();
    readonly List<float> streakSpeeds = new List<float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardWeather>() != null) return;
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        new GameObject("YardWeather").AddComponent<YardWeather>();
    }

    static YardTuning.WeatherGroup Tuning()
    {
        return YardTuning.Current.weather ?? new YardTuning.WeatherGroup();
    }

    void Awake()
    {
        Current = this;
    }

    void OnEnable()
    {
        YardTime.OnForwardMinutes += HandleForwardMinutes;
    }

    void OnDisable()
    {
        YardTime.OnForwardMinutes -= HandleForwardMinutes;
        if (Current == this) Current = null;
    }

    void Start()
    {
        BuildOverlay();
        RefreshFromClock();
        ApplyVisuals();
    }

    void Update()
    {
        RefreshFromClock();
        AnimateOverlay();
    }

    public void RefreshFromClock()
    {
        YardTime time = YardTime.Current;
        if (time == null) return;
        YardTuning.WeatherGroup g = Tuning();
        float intervalMinutes = Mathf.Max(15f, g.rollIntervalHours * 60f);
        float startMinutes = YardTuning.Current.time.startHour * 60f;
        float elapsed = time.GameMinutes - startMinutes;
        int slot = elapsed < intervalMinutes ? 0 : Mathf.FloorToInt(elapsed / intervalMinutes);
        if (slot == lastSlot) return;
        lastSlot = slot;
        YardWeatherKind next = EvaluateSlot(slot);
        if (next != kind)
        {
            kind = next;
            ApplyVisuals();
        }
    }

    YardWeatherKind EvaluateSlot(int slot)
    {
        // A new game starts clear for its first weather period.
        if (slot <= 0) return YardWeatherKind.Clear;
        YardTuning.WeatherGroup g = Tuning();
        int seed = YardChunks.Current != null ? YardChunks.Current.WorldSeed : YardWorldGen.LegacySeed;
        uint h = Hash(seed, slot);
        int clearW = Mathf.Max(0, g.clearChancePercent);
        int rainW = Mathf.Max(0, g.rainChancePercent);
        int fogW = Mathf.Max(0, g.fogChancePercent);
        int stormW = Mathf.Max(0, g.stormChancePercent);
        int total = clearW + rainW + fogW + stormW;
        if (total <= 0) return YardWeatherKind.Clear;
        int roll = (int)(h % (uint)total);
        if (roll < clearW) return YardWeatherKind.Clear;
        roll -= clearW;
        if (roll < rainW) return YardWeatherKind.Rain;
        roll -= rainW;
        if (roll < fogW) return YardWeatherKind.Fog;
        return YardWeatherKind.Storm;
    }

    static uint Hash(int seed, int slot)
    {
        unchecked
        {
            uint x = (uint)seed * 374761393u + (uint)slot * 668265263u + 0x9E3779B9u;
            x = (x ^ (x >> 13)) * 1274126177u;
            return x ^ (x >> 16);
        }
    }

    void HandleForwardMinutes(float minutes)
    {
        if (minutes <= 0f) return;
        RefreshFromClock();
        if (!IsRaining)
        {
            if (campRainExposure.Count > 0) campRainExposure.Clear();
            return;
        }
        YardTuning.WeatherGroup g = Tuning();
        float limit = Mathf.Max(0.5f, g.rainExtinguishMinutes);
        var active = YardCamp.ActiveCamps;
        for (int i = 0; i < active.Count; i++)
        {
            YardCamp camp = active[i];
            if (camp == null || !camp.IsLit || camp.IsSheltered)
            {
                if (camp != null) campRainExposure.Remove(camp);
                continue;
            }
            float exposed = 0f;
            campRainExposure.TryGetValue(camp, out exposed);
            exposed += minutes;
            if (exposed >= limit)
            {
                camp.ExtinguishKeepFuel();
                campRainExposure.Remove(camp);
            }
            else
            {
                campRainExposure[camp] = exposed;
            }
        }
    }

    public int CaptureKind()
    {
        return (int)kind;
    }

    public void RestoreKind(int savedKind)
    {
        if (savedKind >= 0 && savedKind <= 3) kind = (YardWeatherKind)savedKind;
        lastSlot = -1;
        RefreshFromClock();
        ApplyVisuals();
    }

    void BuildOverlay()
    {
        var canvasGo = new GameObject("WeatherOverlayCanvas");
        canvasGo.transform.SetParent(transform, false);
        overlayCanvas = canvasGo.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 25;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var tintGo = new GameObject("WeatherTint");
        tintGo.transform.SetParent(canvasGo.transform, false);
        tintOverlay = tintGo.AddComponent<Image>();
        tintOverlay.raycastTarget = false;
        tintOverlay.color = new Color(0f, 0f, 0f, 0f);
        var trt = tintOverlay.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        var rootGo = new GameObject("RainStreaks");
        rootGo.transform.SetParent(canvasGo.transform, false);
        streaksRoot = rootGo.AddComponent<RectTransform>();
        streaksRoot.anchorMin = Vector2.zero;
        streaksRoot.anchorMax = Vector2.one;
        streaksRoot.offsetMin = Vector2.zero;
        streaksRoot.offsetMax = Vector2.zero;

        YardTuning.WeatherGroup g = Tuning();
        int count = Mathf.Clamp(g.stormRainDrops, 20, 140);
        for (int i = 0; i < count; i++)
        {
            var dropGo = new GameObject("Drop" + i);
            dropGo.transform.SetParent(streaksRoot, false);
            var img = dropGo.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(0.78f, 0.88f, 0.98f, 0.42f);
            var drt = img.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f);
            drt.anchorMax = new Vector2(0f, 0f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            float x = ((i * 197) % 1920);
            float y = ((i * 313) % 1080);
            drt.anchoredPosition = new Vector2(x, y);
            drt.sizeDelta = new Vector2(2f, 22f);
            drt.localRotation = Quaternion.Euler(0f, 0f, -12f);
            streaks.Add(drt);
            streakSpeeds.Add(780f + (i % 5) * 95f);
        }
        streaksRoot.gameObject.SetActive(false);
    }

    void ApplyVisuals()
    {
        if (tintOverlay == null || streaksRoot == null) return;
        YardTuning.WeatherGroup g = Tuning();
        switch (kind)
        {
            case YardWeatherKind.Rain:
                tintOverlay.color = new Color(0.18f, 0.26f, 0.36f, Mathf.Clamp01(g.rainTintAlpha));
                streaksRoot.gameObject.SetActive(true);
                SetVisibleDrops(Mathf.Clamp(g.rainDrops, 10, streaks.Count), -12f, 22f);
                break;
            case YardWeatherKind.Storm:
                tintOverlay.color = new Color(0.12f, 0.18f, 0.28f, Mathf.Clamp01(g.stormTintAlpha));
                streaksRoot.gameObject.SetActive(true);
                SetVisibleDrops(Mathf.Clamp(g.stormRainDrops, 20, streaks.Count), -20f, 28f);
                break;
            case YardWeatherKind.Fog:
                tintOverlay.color = new Color(0.80f, 0.84f, 0.86f, Mathf.Clamp01(g.fogTintAlpha));
                streaksRoot.gameObject.SetActive(false);
                break;
            default:
                tintOverlay.color = new Color(0f, 0f, 0f, 0f);
                streaksRoot.gameObject.SetActive(false);
                break;
        }
    }

    void SetVisibleDrops(int visible, float angleDeg, float length)
    {
        for (int i = 0; i < streaks.Count; i++)
        {
            bool on = i < visible;
            streaks[i].gameObject.SetActive(on);
            if (!on) continue;
            streaks[i].sizeDelta = new Vector2(2f, length);
            streaks[i].localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        }
    }

    void AnimateOverlay()
    {
        if (streaksRoot == null || !streaksRoot.gameObject.activeSelf) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float windX = kind == YardWeatherKind.Storm ? -340f : -150f;
        float mult = kind == YardWeatherKind.Storm ? 1.35f : 1f;
        for (int i = 0; i < streaks.Count; i++)
        {
            RectTransform rt = streaks[i];
            if (!rt.gameObject.activeSelf) continue;
            Vector2 p = rt.anchoredPosition;
            p.x += windX * dt;
            p.y -= streakSpeeds[i] * mult * dt;
            if (p.y < -30f) p.y += 1120f;
            if (p.x < -30f) p.x += 1960f;
            rt.anchoredPosition = p;
        }
    }
}
