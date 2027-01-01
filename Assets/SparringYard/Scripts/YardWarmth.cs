using UnityEngine;
using UnityEngine.SceneManagement;

// Survival warmth stat driven by YardTime, YardWeather (rain/storm), night hours, and lit campfires.
public class YardWarmth : MonoBehaviour
{
    public static YardWarmth Current { get; private set; }

    public float Value { get; private set; }
    public float Max { get { return Mathf.Max(1f, Tuning().maxWarmth); } }
    public bool IsCold { get { return Value <= Tuning().coldWarningThreshold; } }
    public bool IsFreezing { get { return Value <= 0.01f; } }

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

        YardTuning.WarmthGroup g = Tuning();
        float hours = minutes / 60f;
        float deltaPerHour;

        if (YardCamp.LitCampfireNearPlayer(g.campfireRangeTiles))
        {
            deltaPerHour = g.campfireRecoverPerHour;
        }
        else
        {
            float drain = 0f;
            if (IsColdNight(clock.Hour, g)) drain += Mathf.Max(0f, g.nightDrainPerHour);
            if (YardWeather.IsStorming) drain += Mathf.Max(0f, g.stormDrainPerHour);
            else if (YardWeather.IsRaining) drain += Mathf.Max(0f, g.rainDrainPerHour);

            if (drain > 0f)
            {
                if (WearingWarmCloak()) drain *= Mathf.Clamp01(g.cloakDrainMultiplier);
                deltaPerHour = -drain;
            }
            else
            {
                deltaPerHour = Mathf.Max(0f, g.mildDayRecoverPerHour);
            }
        }

        Value = Mathf.Clamp(Value + deltaPerHour * hours, 0f, Max);

        if (Value <= 0.01f && g.freezingHealthDrainPerHour > 0f)
        {
            walker.DrainHealth(g.freezingHealthDrainPerHour * hours);
        }
    }
}
