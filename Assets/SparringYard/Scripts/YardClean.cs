using UnityEngine;
using UnityEngine.SceneManagement;

// Cleanliness and basic illness stat. Drops with chopping, mining, and fighting,
// restores by washing in natural water, and rolls daily illness checks.
public class YardClean : MonoBehaviour
{
    public static YardClean Current { get; private set; }

    public float Value { get; private set; }
    public float Max { get { return Mathf.Max(1f, Tuning().maxCleanliness); } }
    public bool ShowIndicator { get { return Value < Tuning().indicatorThreshold; } }
    public bool IsDirty { get { return Value <= Tuning().dirtyThreshold; } }
    public bool IsIll { get { return illnessMinutesLeft > 0.01f; } }
    public float IllnessMinutesLeft { get { return illnessMinutesLeft; } }
    public int LastCheckedDay { get { return lastCheckedDay; } }

    // Future merchant price hooks (merchant is on hold; ready when it lands).
    public static float MerchantBuyMultiplier
    {
        get { return Current != null && Current.IsDirty ? (1f + Tuning().dirtyPricePenalty) : 1f; }
    }

    public static float MerchantSellMultiplier
    {
        get { return Current != null && Current.IsDirty ? Mathf.Max(0.1f, 1f - Tuning().dirtyPricePenalty) : 1f; }
    }

    public static float StaminaMaxPenalty
    {
        get { return Current != null && Current.IsIll ? Mathf.Clamp01(Tuning().illnessStaminaPenalty) : 0f; }
    }

    float illnessMinutesLeft;
    int lastCheckedDay = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardClean>() != null) return;
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        new GameObject("YardClean").AddComponent<YardClean>();
    }

    static YardTuning.CleanlinessGroup Tuning()
    {
        return YardTuning.Current.cleanliness ?? new YardTuning.CleanlinessGroup();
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
        YardTuning.CleanlinessGroup g = Tuning();
        Value = Mathf.Clamp(g.startCleanliness, 0f, Max);
        illnessMinutesLeft = 0f;
        lastCheckedDay = YardTime.Current != null ? YardTime.Current.Day : 1;
        RefreshStamina();
    }

    public void Restore(float cleanliness, float illnessMinutes, int checkedDay)
    {
        Value = Mathf.Clamp(cleanliness, 0f, Max);
        illnessMinutesLeft = Mathf.Max(0f, illnessMinutes);
        int currentDay = YardTime.Current != null ? YardTime.Current.Day : 1;
        lastCheckedDay = checkedDay > 0 ? checkedDay : currentDay;
        RefreshStamina();
    }

    public void AddDirt(float amount)
    {
        if (amount <= 0f) return;
        Value = Mathf.Clamp(Value - amount, 0f, Max);
    }

    public static void OnChopTree()
    {
        if (Current != null) Current.AddDirt(Tuning().dirtPerTreeHit);
    }

    public static void OnHitBoulder()
    {
        if (Current != null) Current.AddDirt(Tuning().dirtPerBoulderHit);
    }

    public static void OnCombatHit()
    {
        if (Current != null) Current.AddDirt(Tuning().dirtPerCombatHit);
    }

    public static void OnSleepRough()
    {
        if (Current != null) Current.AddDirt(Tuning().dirtPerRoughSleep);
    }

    public static void OnEatRawMeat()
    {
        if (Current == null) return;
        YardTuning.CleanlinessGroup g = Tuning();
        float chance = Mathf.Max(0f, g.rawMeatIllnessChancePercent);
        if (Current.IsDirty) chance += Mathf.Max(0f, g.dirtyRawMeatExtraChancePercent);
        if (Random.Range(0f, 100f) < chance) Current.ContractIllness();
    }

    public void Wash()
    {
        Value = Max;
        YardHud.ShowMessage("Washed clean.");
    }

    public void ContractIllness()
    {
        YardTuning.CleanlinessGroup g = Tuning();
        float mins = Mathf.Max(1f, g.illnessDurationHours * 60f);
        bool wasIll = IsIll;
        if (illnessMinutesLeft < mins) illnessMinutesLeft = mins;
        RefreshStamina();
        if (!wasIll) YardHud.ShowMessage("You feel ill.");
    }

    void HandleForwardMinutes(float minutes)
    {
        if (minutes <= 0f) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;

        if (illnessMinutesLeft > 0f)
        {
            illnessMinutesLeft = Mathf.Max(0f, illnessMinutesLeft - minutes);
            if (illnessMinutesLeft <= 0f) RefreshStamina();
        }

        YardTime clock = YardTime.Current;
        if (clock != null && clock.Day > lastCheckedDay)
        {
            int daysPassed = clock.Day - lastCheckedDay;
            lastCheckedDay = clock.Day;
            YardTuning.CleanlinessGroup g = Tuning();
            float chance = IsDirty ? g.dirtyDailyIllnessChancePercent : g.cleanDailyIllnessChancePercent;
            for (int d = 0; d < daysPassed; d++)
            {
                if (!IsIll && Random.Range(0f, 100f) < Mathf.Max(0f, chance))
                {
                    ContractIllness();
                    break;
                }
            }
        }
    }

    static void RefreshStamina()
    {
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker != null && walker.Stamina != null) walker.Stamina.RefreshMaximum();
    }
}
