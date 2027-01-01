using UnityEngine;
using UnityEngine.SceneManagement;

// Player mental state (0..100). Drops from starving, being hurt, being alone at night,
// and killing; recovers near a lit campfire, from cooked food, and from sleeping.
// Below the low threshold, swings deviate and stamina drains faster. No lighting changes.
public class YardMind : MonoBehaviour
{
    public static YardMind Current { get; private set; }

    public float Value { get; private set; }
    public float Max { get { return Mathf.Max(1f, Tuning().maxMentalState); } }
    public bool IsLow { get { return Value < Tuning().lowThreshold; } }
    public bool IsUneasy { get { return Value >= Tuning().lowThreshold && Value < Tuning().uneasyThreshold; } }

    public string StateLabel
    {
        get
        {
            if (IsLow) return "Shaken";
            if (IsUneasy) return "Uneasy";
            return "Steady";
        }
    }

    public static float StaminaDrainMultiplier
    {
        get
        {
            if (Current == null || !Current.IsLow) return 1f;
            return Mathf.Max(1f, Tuning().lowStaminaDrainMultiplier);
        }
    }

    public static Vector2 ApplyAimDeviation(Vector2 aim)
    {
        if (Current == null || !Current.IsLow) return aim;
        float maxDeg = Mathf.Max(0f, Tuning().maxAimDeviationDegrees);
        if (maxDeg <= 0f) return aim;
        float deg = Random.Range(-maxDeg, maxDeg);
        float rad = deg * Mathf.Deg2Rad;
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);
        Vector2 v = new Vector2(aim.x * c - aim.y * s, aim.x * s + aim.y * c);
        return v.sqrMagnitude > 0.0001f ? v.normalized : aim;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardMind>() != null) return;
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        new GameObject("YardMind").AddComponent<YardMind>();
    }

    static YardTuning.MentalStateGroup Tuning()
    {
        return YardTuning.Current.mentalState ?? new YardTuning.MentalStateGroup();
    }

    void Awake()
    {
        Current = this;
        ResetToStart();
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

    public void ResetToStart()
    {
        YardTuning.MentalStateGroup g = Tuning();
        Value = Mathf.Clamp(g.startMentalState, 0f, Max);
    }

    public void SetValue(float v)
    {
        Value = Mathf.Clamp(v, 0f, Max);
    }

    public void Change(float delta)
    {
        Value = Mathf.Clamp(Value + delta, 0f, Max);
    }

    public static void OnKillAnimal()
    {
        if (Current != null) Current.Change(-Mathf.Max(0f, Tuning().animalKillDrop));
    }

    public static void OnKillSkeleton()
    {
        if (Current != null) Current.Change(-Mathf.Max(0f, Tuning().skeletonKillDrop));
    }

    public static void OnKillPerson()
    {
        if (Current != null) Current.Change(-Mathf.Max(0f, Tuning().personKillDrop));
    }

    public static void OnEatCookedFood()
    {
        if (Current != null) Current.Change(Mathf.Max(0f, Tuning().cookedFoodRecover));
    }

    public static void OnSleepUntilMorning()
    {
        if (Current != null) Current.Change(Mathf.Max(0f, Tuning().sleepRecover));
    }

    static bool IsNightHour(int hour, YardTuning.MentalStateGroup g)
    {
        int start = Mathf.Clamp(g.nightStartHour, 0, 23);
        int end = Mathf.Clamp(g.nightEndHour, 0, 23);
        if (start > end) return hour >= start || hour < end;
        return hour >= start && hour < end;
    }

    void HandleForwardMinutes(float minutes)
    {
        if (minutes <= 0f) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;
        YardTime clock = YardTime.Current;
        if (clock == null) return;

        YardTuning.MentalStateGroup g = Tuning();

        // Night is judged hour by hour across the elapsed span, so sleeping or skipping
        // through the night counts the night hours that actually passed.
        float nightHours = 0f;
        float end = clock.GameMinutes;
        float cursor = Mathf.Max(0f, end - minutes);
        int guard = 0;
        while (cursor < end - 0.0001f && guard++ < 20000)
        {
            float next = Mathf.Min(end, (Mathf.Floor(cursor / 60f) + 1f) * 60f);
            if (next <= cursor + 0.0001f) next = end;
            int hour = Mathf.FloorToInt(cursor / 60f) % 24;
            if (IsNightHour(hour, g)) nightHours += (next - cursor) / 60f;
            cursor = next;
        }

        float hours = minutes / 60f;
        float delta = 0f;

        if (walker.Hunger <= g.starvingThreshold)
            delta -= Mathf.Max(0f, g.starvingDrainPerHour) * hours;

        if (walker.Health <= g.hurtThreshold)
            delta -= Mathf.Max(0f, g.hurtDrainPerHour) * hours;

        bool nearFire = YardCamp.LitCampfireNearPlayer(g.campfireRangeTiles);
        if (nearFire)
            delta += Mathf.Max(0f, g.campfireRecoverPerHour) * hours;
        else
            delta -= Mathf.Max(0f, g.nightAloneDrainPerHour) * nightHours;

        if (Mathf.Abs(delta) > 0.0001f)
            Value = Mathf.Clamp(Value + delta, 0f, Max);
    }
}
