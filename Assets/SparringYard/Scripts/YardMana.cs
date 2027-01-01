using UnityEngine;
using UnityEngine.SceneManagement;

// Player mana stat. Hidden on the minimal HUD until the player learns a first spell (Unlocked).
// Regenerates slowly over game time, faster near a lit campfire, and slower with low mental state.
public class YardMana : MonoBehaviour
{
    public static YardMana Current { get; private set; }

    public float Value { get; private set; }
    public float Max { get { return Mathf.Max(1f, Tuning().maxMana); } }
    public bool Unlocked { get; private set; }

    float seenMinutes = -1f;

    static YardTuning.ManaGroup Tuning()
    {
        return YardTuning.Current != null && YardTuning.Current.mana != null
            ? YardTuning.Current.mana
            : new YardTuning.ManaGroup();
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
        if (YardSave.InMenu()) return;
        if (Object.FindObjectOfType<YardMana>() == null)
            new GameObject("YardMana").AddComponent<YardMana>();
    }

    void Awake()
    {
        Current = this;
        ResetToStart();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public void ResetToStart()
    {
        Value = Max;
        Unlocked = false;
        seenMinutes = YardTime.Current != null ? YardTime.Current.GameMinutes : -1f;
    }

    public void Unlock()
    {
        Unlocked = true;
    }

    public void SetValue(float v)
    {
        Value = Mathf.Clamp(v, 0f, Max);
    }

    public void Restore(float value, bool unlocked)
    {
        Unlocked = unlocked;
        Value = Mathf.Clamp(value, 0f, Max);
        seenMinutes = YardTime.Current != null ? YardTime.Current.GameMinutes : -1f;
    }

    public bool Spend(float amount)
    {
        if (!Unlocked || amount <= 0f) return false;
        if (Value < amount) return false;
        Value = Mathf.Max(0f, Value - amount);
        return true;
    }

    public bool NearLitCampfire()
    {
        YardTuning.ManaGroup g = Tuning();
        return YardCamp.LitCampfireNearPlayer(g.campfireRangeTiles);
    }

    void Update()
    {
        YardTime clock = YardTime.Current;
        if (clock == null) return;
        float now = clock.GameMinutes;
        if (seenMinutes < 0f)
        {
            seenMinutes = now;
            return;
        }
        float deltaMinutes = now - seenMinutes;
        seenMinutes = now;
        if (deltaMinutes <= 0f) return;

        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player != null && !player.Alive) return;

        Advance(deltaMinutes / 60f);
    }

    public void Advance(float hours)
    {
        if (hours <= 0f) return;
        YardTuning.ManaGroup g = Tuning();
        float rate = NearLitCampfire() ? Mathf.Max(0f, g.campfireRegenPerHour) : Mathf.Max(0f, g.baseRegenPerHour);
        if (YardMind.Current != null && YardMind.Current.IsLow)
            rate *= Mathf.Clamp01(g.lowMentalMultiplier);
        if (rate > 0f && Value < Max)
            Value = Mathf.Min(Max, Value + rate * hours);
    }
}
