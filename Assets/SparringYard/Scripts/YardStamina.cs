using UnityEngine;

// The player's stamina. TopDownWalker drives this every frame, in real seconds.
public class YardStamina : MonoBehaviour
{
    TopDownWalker walker;
    YardPack cachedPack;
    float current;
    float max;
    float restTime;
    bool initialized;
    bool defenseSpent;
    bool hasSleep;
    float sleep;

    public float Current { get { Ensure(); return current; } }
    public float Max { get { Ensure(); return max; } }
    public bool Winded { get; private set; }
    public bool CanExert { get { Ensure(); return !Winded && current > 0f; } }

    static YardTuning.StaminaGroup Tuning { get { return YardTuning.Current.stamina; } }

    void Ensure()
    {
        if (initialized) return;
        walker = GetComponent<TopDownWalker>();
        initialized = true;
        restTime = Tuning.regenDelaySeconds;
        max = CalculateMax();
        current = max;
    }

    static float Penalty(float value)
    {
        YardTuning.StaminaGroup t = Tuning;
        if (value <= t.severeThreshold) return t.severePenalty;
        if (value <= t.lowThreshold) return t.lowPenalty;
        return 0f;
    }

    float CalculateMax()
    {
        YardTuning.StaminaGroup t = Tuning;
        float penalty = 0f;
        if (walker != null) penalty += Penalty(walker.Hunger);
        if (hasSleep) penalty += Penalty(sleep);
        penalty += YardClean.StaminaMaxPenalty;
        if (YardWounds.Current != null) penalty += YardWounds.Current.StaminaMaxPenaltyFraction();
        float fraction = Mathf.Max(t.minimumMaxFraction, 1f - penalty);
        return Mathf.Max(0f, t.maxStamina) * Mathf.Clamp01(fraction);
    }

    public void RefreshMaximum()
    {
        Ensure();
        max = CalculateMax();
        if (current > max) current = max;
        CheckRecovery();
    }

    void CheckRecovery()
    {
        if (!Winded) return;
        float needed = Mathf.Min(Mathf.Max(0f, Tuning.recoverAt), max);
        if (current > 0f && current >= needed) Winded = false;
    }

    void Spend(float amount)
    {
        float scaled = Mathf.Max(0f, amount) * YardMind.StaminaDrainMultiplier;
        current = Mathf.Max(0f, current - scaled);
        restTime = 0f;
        if (current <= 0f) Winded = true;
    }

    // Charge once when a swing starts. A swing with a little stamina left uses what remains.
    public bool TrySwing(bool gathering)
    {
        Ensure();
        RefreshMaximum();
        if (!CanExert) return false;
        Spend(gathering ? Tuning.chopCost : Tuning.attackCost);
        return true;
    }

    // A block must pay its whole cost. Otherwise the caller breaks the block.
    public bool TryBlock(float cost)
    {
        Ensure();
        RefreshMaximum();
        cost = Mathf.Max(0f, cost);
        if (current < cost) return false;
        Spend(cost);
        defenseSpent = true;
        return true;
    }

    public void BreakBlock()
    {
        Ensure();
        Spend(current);
        defenseSpent = true;
    }

    public void Run(float seconds)
    {
        Ensure();
        if (seconds <= 0f) return;
        if (!CanExert) return;
        // Later hook: low mental state will increase stamina drain.
        Spend(Tuning.runPerSecond * seconds);
    }

    public void Tick(float seconds, bool exerted)
    {
        Ensure();
        RefreshMaximum();
        if (seconds <= 0f) return;
        if (defenseSpent)
        {
            defenseSpent = false;
            exerted = true;
        }
        if (exerted)
        {
            restTime = 0f;
            return;
        }
        float before = restTime;
        restTime += seconds;
        float delay = Mathf.Max(0f, Tuning.regenDelaySeconds);
        float recoverSeconds = Mathf.Clamp(restTime - delay, 0f, seconds);
        if (before >= delay) recoverSeconds = seconds;
        if (recoverSeconds > 0f)
        {
            if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
            bool overloaded = cachedPack != null && cachedPack.CarryLoadLevel >= 1;
            float regenMul = YardWounds.Current != null ? YardWounds.Current.StaminaRegenMultiplier(overloaded) : 1f;
            current = Mathf.Min(max, current + Mathf.Max(0f, Tuning.regenPerSecond) * regenMul * recoverSeconds);
        }
        CheckRecovery();
    }

    // For the later sleep need. Until it exists, only hunger affects maximum stamina.
    public void SetSleep(float value)
    {
        Ensure();
        hasSleep = true;
        sleep = value;
        RefreshMaximum();
    }

    // Restore stamina from a save. Restore hunger first so the maximum is correct.
    public void Restore(float value, bool winded)
    {
        Ensure();
        RefreshMaximum();
        current = Mathf.Clamp(value, 0f, max);
        Winded = winded || current <= 0f;
        restTime = 0f;
        CheckRecovery();
    }
}
