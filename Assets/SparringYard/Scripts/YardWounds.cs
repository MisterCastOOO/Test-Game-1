using UnityEngine;
using UnityEngine.SceneManagement;

// Active wounds and their treatments (card: Heavy hits cause wounds that need bandages or splints).
// A heavy combat hit can cause a cut (bleeds until bandaged), a bruise (slightly slower, heals on its own),
// or a fracture (much slower and cannot run until splinted; a splinted fracture heals after a while).
// Bleeding and healing follow the game clock, so the [ and ] time skips move them along too.
// All numbers come from the Wounds group in the YardTuning table.
public class YardWounds : MonoBehaviour
{
    public static YardWounds Current { get; private set; }

    public enum Wound { Cut = 0, Bruise = 1, Fracture = 2 }

    bool cut;
    bool bruise;
    bool fracture;
    bool splinted;
    float bruiseLeft;     // game minutes until the bruise heals
    float fractureLeft;   // game minutes until a splinted fracture heals
    float bleedAcc;       // game minutes since the last bleed tick
    float seenMinutes = -1f;

    public bool HasCut { get { return cut; } }
    public bool HasBruise { get { return bruise; } }
    public bool HasFracture { get { return fracture; } }
    public bool FractureSplinted { get { return fracture && splinted; } }
    public bool Any { get { return cut || bruise || fracture; } }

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
        if (Object.FindObjectOfType<YardWounds>() == null)
            new GameObject("YardWounds").AddComponent<YardWounds>();
        // Testing only. Normal skeleton spawning stays off (SkeletonEnemy.Spawn is empty).
        if (YardTuning.Current.wounds.debugSpawnTestSkeleton && Object.FindObjectOfType<SkeletonEnemy>() == null)
        {
            var go = new GameObject("Skeleton (test)");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            go.AddComponent<CircleCollider2D>();
            go.AddComponent<SkeletonEnemy>();
        }
    }

    void Awake()
    {
        Current = this;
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
        float delta = now - seenMinutes;
        seenMinutes = now;
        if (delta > 0f) Advance(delta);
    }

    // Move bleeding and healing forward by game minutes.
    void Advance(float delta)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player != null && !player.Alive) return;

        if (cut)
        {
            bleedAcc += delta;
            float every = Mathf.Max(0.01f, w.bleedEveryMinutes);
            while (cut && bleedAcc >= every)
            {
                bleedAcc -= every;
                if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
                if (player != null) player.LoseHealth(w.bleedDamage);
                if (player != null && !player.Alive) return;
            }
        }

        if (bruise)
        {
            bruiseLeft -= delta;
            if (bruiseLeft <= 0f)
            {
                bruise = false;
                bruiseLeft = 0f;
            }
        }

        if (fracture && splinted)
        {
            fractureLeft -= delta;
            if (fractureLeft <= 0f)
            {
                fracture = false;
                splinted = false;
                fractureLeft = 0f;
            }
        }
    }

    // Wound chance in percent. Rises linearly between the tunable damage points and stays within the limits.
    public static float WoundChancePercent(int amount)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        if (amount <= 0 || amount <= w.woundMinDamage) return 0f;
        float chance;
        if (amount <= w.woundLightDamage)
        {
            float t = (amount - w.woundMinDamage) / Mathf.Max(0.001f, w.woundLightDamage - w.woundMinDamage);
            chance = Mathf.Lerp(0f, w.woundLightChancePercent, Mathf.Clamp01(t));
        }
        else
        {
            float t = (amount - w.woundLightDamage) / Mathf.Max(0.001f, w.woundMaxDamage - w.woundLightDamage);
            chance = Mathf.Lerp(w.woundLightChancePercent, w.woundMaxChancePercent, Mathf.Clamp01(t));
        }
        return Mathf.Clamp(chance, 0f, 100f);
    }

    // Called from TopDownWalker.Hit after a combat hit. Harder hits that leave the player alive are more likely to wound.
    public void OnCombatHit(int amount, bool aliveAfter)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        if (!aliveAfter) return;
        if (amount <= 0) return;
        int forced = w.debugForceWound;
        if (forced <= 0 && Random.Range(0f, 100f) >= WoundChancePercent(amount)) return;

        Wound kind;
        if (forced >= 1 && forced <= 3)
        {
            kind = (Wound)(forced - 1);
        }
        else
        {
            float cutW = Mathf.Max(0f, w.cutWeight);
            float bruiseW = Mathf.Max(0f, w.bruiseWeight);
            float fractureW = Mathf.Max(0f, w.fractureWeight);
            float total = cutW + bruiseW + fractureW;
            if (total <= 0f) return;
            float roll = Random.Range(0f, total);
            if (roll < cutW) kind = Wound.Cut;
            else if (roll < cutW + bruiseW) kind = Wound.Bruise;
            else kind = Wound.Fracture;
        }
        Apply(kind);
    }

    // At most one wound of each type; the same type again refreshes it.
    public void Apply(Wound kind)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        if (kind == Wound.Cut)
        {
            cut = true;
            bleedAcc = 0f;
        }
        else if (kind == Wound.Bruise)
        {
            bruise = true;
            bruiseLeft = w.bruiseHealHours * 60f;
        }
        else
        {
            fracture = true;
            splinted = false;
            fractureLeft = 0f;
        }
    }

    // Use one bandage or splint. Returns true only if it treated a matching wound (so it should be consumed).
    public bool TryTreat(string itemId)
    {
        if (itemId == "bandage")
        {
            if (!cut) return false;
            cut = false;
            bleedAcc = 0f;
            return true;
        }
        if (itemId == "splint")
        {
            if (!fracture || splinted) return false;
            splinted = true;
            fractureLeft = YardTuning.Current.wounds.splintedFractureHealHours * 60f;
            return true;
        }
        return false;
    }

    // Movement speed multiplier from wounds, never below the minimum.
    public float SpeedMultiplier()
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        float m = 1f;
        if (bruise) m *= 1f - w.bruiseSlowPercent / 100f;
        if (fracture && !splinted) m *= 1f - w.fractureSlowPercent / 100f;
        return Mathf.Clamp(m, Mathf.Clamp01(w.minSpeedPercent / 100f), 1f);
    }

    // An unsplinted fracture stops the player from running.
    public bool CanRun()
    {
        return !(fracture && !splinted);
    }

    public void ClearAll()
    {
        cut = bruise = fracture = splinted = false;
        bruiseLeft = fractureLeft = bleedAcc = 0f;
    }

    static string HoursMinutes(float minutes)
    {
        int m = Mathf.Max(0, Mathf.CeilToInt(minutes));
        return (m / 60) + "h " + (m % 60).ToString("00") + "m";
    }

    // Lines shown beside the health bar.
    public string HudText()
    {
        string s = "";
        for (int i = 0; i < 3; i++)
        {
            string line = HudLine((Wound)i);
            if (line.Length > 0) s += line + "\n";
        }
        return s.TrimEnd('\n');
    }

    // The description of one active wound, or an empty string when the player doesn't have it.
    public string HudLine(Wound kind)
    {
        if (kind == Wound.Cut && cut) return "Cut: bleeding";
        if (kind == Wound.Bruise && bruise) return "Bruise: " + HoursMinutes(bruiseLeft);
        if (kind == Wound.Fracture && fracture)
            return splinted ? "Fracture (splinted): " + HoursMinutes(fractureLeft) : "Fracture: needs splint";
        return "";
    }
}
