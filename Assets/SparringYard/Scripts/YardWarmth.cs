using UnityEngine;
using UnityEngine.SceneManagement;

// Survival warmth stat driven by YardTime, YardWeather (rain/storm), night hours, and lit campfires.
public class YardWarmth : MonoBehaviour
{
    public static YardWarmth Current { get; private set; }

    public float Value { get; private set; }
    public float Max { get { return Mathf.Max(1f, Tuning().maxWarmth); } }
    public bool IsCold { get { return Value <= Tuning().coldWarningThreshold; } }
    float FreezingLimit
    {
        get
        {
            float limit = Max * Mathf.Clamp(Tuning().freezingThresholdPercent, 0f, 100f) / 100f;
            return limit <= 0f ? 0.01f : limit + 0.0001f;
        }
    }
    public bool IsFreezing { get { return Value <= FreezingLimit; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardWarmth>() != null) return;
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        new GameObject("YardWarmth").AddComponent<YardWarmth>();
    }

    static YardTuning.WarmthGroup Tuning()
    {
        return YardTuning.Current.warmth ?? new YardTuning.WarmthGroup();
    }

    void Awake()
    {
        Current = this;
        YardTuning.WarmthGroup g = Tuning();
        Value = Mathf.Clamp(g.startWarmth, 0f, Max);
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

    public void SetValue(float v)
    {
        Value = Mathf.Clamp(v, 0f, Max);
    }

    public void ResetToStart()
    {
        YardTuning.WarmthGroup g = Tuning();
        Value = Mathf.Clamp(g.startWarmth, 0f, Max);
    }

    static bool IsColdNight(int hour, YardTuning.WarmthGroup g)
    {
        int start = Mathf.Clamp(g.coldStartHour, 0, 23);
        int end = Mathf.Clamp(g.coldEndHour, 0, 23);
        if (start > end) return hour >= start || hour < end;
        return hour >= start && hour < end;
    }

    static bool WearingWarmCloak()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        return pack != null && pack.EquippedArmorId == "hideCloak";
    }

    void HandleForwardMinutes(float minutes)
    {
        if (minutes <= 0f) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;
        YardTime clock = YardTime.Current;
        if (clock == null) return;

        // Walk the elapsed time in small steps so a long skip (sleep, ]) uses the night,
        // rain, and storm conditions of each part of the skip instead of only the end.
        float end = clock.GameMinutes;
        float cursor = Mathf.Max(0f, end - minutes);
        const float stepMinutes = 5f;
        int guard = 0;
        while (cursor < end - 0.0001f && guard++ < 20000)
        {
            float next = Mathf.Min(end, cursor + stepMinutes);
            // Stop at the next whole hour so night start and end are not blurred.
            float nextHour = (Mathf.Floor(cursor / 60f) + 1f) * 60f;
            if (nextHour > cursor + 0.0001f && nextHour < next) next = nextHour;
            Step(walker, cursor, next - cursor);
            cursor = next;
        }
    }

    void Step(TopDownWalker walker, float atMinutes, float minutes)
    {
        if (minutes <= 0f) return;
        YardTuning.WarmthGroup g = Tuning();
        float hours = minutes / 60f;
        int hour = Mathf.FloorToInt(atMinutes / 60f) % 24;
        float deltaPerHour;

        if (YardCamp.LitCampfireNearPlayer(g.campfireRangeTiles))
        {
            deltaPerHour = g.campfireRecoverPerHour;
        }
        else
        {
            float drain = 0f;
            if (IsColdNight(hour, g)) drain += Mathf.Max(0f, g.nightDrainPerHour);
            YardWeatherKind weather = YardWeather.Current != null ? YardWeather.Current.KindAt(atMinutes + 0.0001f) : YardWeatherKind.Clear;
            if (weather == YardWeatherKind.Storm) drain += Mathf.Max(0f, g.stormDrainPerHour);
            else if (weather == YardWeatherKind.Rain) drain += Mathf.Max(0f, g.rainDrainPerHour);

            if (drain > 0f)
            {
                if (WearingWarmCloak()) drain *= Mathf.Clamp01(g.cloakDrainMultiplier);
                drain *= YardWetClothing.HeatLossMultiplier;
                deltaPerHour = -drain;
            }
            else
            {
                deltaPerHour = Mathf.Max(0f, g.mildDayRecoverPerHour);
            }
        }

        float before = Value;
        Value = Mathf.Clamp(Value + deltaPerHour * hours, 0f, Max);

        float freezingLimit = FreezingLimit;
        if (Value <= freezingLimit && g.freezingHealthDrainPerHour > 0f)
        {
            // Only the part of this step spent at or below the freezing threshold drains health.
            float freezingHours = hours;
            if (before > freezingLimit && deltaPerHour < 0f)
                freezingHours = Mathf.Clamp(hours - (before - freezingLimit) / -deltaPerHour, 0f, hours);
            if (freezingHours > 0f)
                walker.DrainHealth(g.freezingHealthDrainPerHour * freezingHours);
        }
    }
}
