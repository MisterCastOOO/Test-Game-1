using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Six-part body injury system (head, torso, left arm, right arm, left leg, right leg).
// Each body part can hold a cut (bleeds until bandaged), bruise (heals over time),
// or fracture (heavy hits; needs a splint, then heals over time).
// Bleeding and healing follow the game clock, so the [ and ] time skips move them along too.
public class YardWounds : MonoBehaviour
{
    public static YardWounds Current { get; private set; }

    public enum Wound { Cut = 0, Bruise = 1, Fracture = 2 }
    public enum BodyPart { Head = 0, Torso = 1, LeftArm = 2, RightArm = 3, LeftLeg = 4, RightLeg = 5 }
    public enum PartCondition { Healthy = 0, Hurt = 1, Critical = 2 }

    public const int PartCount = 6;

    class PartState
    {
        public bool cut;
        public float bleedAcc;
        public bool bruise;
        public float bruiseLeft;
        public bool fracture;
        public bool splinted;
        public float fractureLeft;

        public bool Any { get { return cut || bruise || fracture; } }
        public int Count { get { return (cut ? 1 : 0) + (bruise ? 1 : 0) + (fracture ? 1 : 0); } }
    }

    readonly PartState[] parts = new PartState[PartCount];
    float seenMinutes = -1f;

    public bool HasCut { get { for (int i = 0; i < PartCount; i++) if (parts[i].cut) return true; return false; } }
    public bool HasBruise { get { for (int i = 0; i < PartCount; i++) if (parts[i].bruise) return true; return false; } }
    public bool HasFracture { get { for (int i = 0; i < PartCount; i++) if (parts[i].fracture) return true; return false; } }
    public bool FractureSplinted
    {
        get
        {
            bool any = false;
            for (int i = 0; i < PartCount; i++)
            {
                if (!parts[i].fracture) continue;
                any = true;
                if (!parts[i].splinted) return false;
            }
            return any;
        }
    }
    public bool Any { get { for (int i = 0; i < PartCount; i++) if (parts[i].Any) return true; return false; } }

    void EnsureParts()
    {
        for (int i = 0; i < PartCount; i++)
            if (parts[i] == null) parts[i] = new PartState();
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
        EnsureParts();
        Current = this;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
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
    public void Advance(float delta)
    {
        EnsureParts();
        if (delta <= 0f) return;
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player != null && !player.Alive) return;

        float every = Mathf.Max(0.01f, w.bleedEveryMinutes);
        for (int i = 0; i < PartCount; i++)
        {
            PartState p = parts[i];
            if (p.cut)
            {
                p.bleedAcc += delta;
                while (p.cut && p.bleedAcc >= every)
                {
                    p.bleedAcc -= every;
                    if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
                    if (player != null) player.LoseHealth(w.bleedDamage);
                    if (player != null && !player.Alive) return;
                }
            }

            if (p.bruise)
            {
                p.bruiseLeft -= delta;
                if (p.bruiseLeft <= 0f)
                {
                    p.bruise = false;
                    p.bruiseLeft = 0f;
                }
            }

            if (p.fracture && p.splinted)
            {
                p.fractureLeft -= delta;
                if (p.fractureLeft <= 0f)
                {
                    p.fracture = false;
                    p.splinted = false;
                    p.fractureLeft = 0f;
                }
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

    public static bool CanRollFracture(int amount)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        return amount >= w.fractureMinDamage;
    }

    public static Wound RollWoundKind(int amount, float unitRoll)
    {
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        float cutW = Mathf.Max(0f, w.cutWeight);
        float bruiseW = Mathf.Max(0f, w.bruiseWeight);
        float fractureW = CanRollFracture(amount) ? Mathf.Max(0f, w.fractureWeight) : 0f;
        float total = cutW + bruiseW + fractureW;
        if (total <= 0f) return Wound.Cut;
        float roll = Mathf.Clamp01(unitRoll) * total;
        if (roll < cutW) return Wound.Cut;
        if (roll < cutW + bruiseW) return Wound.Bruise;
        return Wound.Fracture;
    }

    // Called from TopDownWalker.Hit after a combat hit. Harder hits that leave the player alive are more likely to wound.
    public void OnCombatHit(int amount, bool aliveAfter)
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        if (!aliveAfter || amount <= 0) return;
        int forced = w.debugForceWound;
        if (forced <= 0 && Random.Range(0f, 100f) >= WoundChancePercent(amount)) return;

        Wound kind = (forced >= 1 && forced <= 3)
            ? (Wound)(forced - 1)
            : RollWoundKind(amount, Random.Range(0f, 1f));
        BodyPart part = (BodyPart)Random.Range(0, PartCount);
        Apply(part, kind);
    }

    // Backwards-compatible overload: maps generic wounds to a sensible default part.
    public void Apply(Wound kind)
    {
        Apply(kind == Wound.Fracture ? BodyPart.RightLeg : BodyPart.Torso, kind);
    }

    // At most one wound of each type per body part; the same type again refreshes it.
    public void Apply(BodyPart part, Wound kind)
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState p = parts[(int)part];
        if (kind == Wound.Cut)
        {
            p.cut = true;
            p.bleedAcc = 0f;
        }
        else if (kind == Wound.Bruise)
        {
            p.bruise = true;
            p.bruiseLeft = w.bruiseHealHours * 60f;
        }
        else
        {
            p.fracture = true;
            p.splinted = false;
            p.fractureLeft = 0f;
        }
    }

    // Use one bandage or splint. Treats the first matching body part and returns true if consumed.
    public bool TryTreat(string itemId)
    {
        EnsureParts();
        for (int i = 0; i < PartCount; i++)
            if (TryTreat((BodyPart)i, itemId)) return true;
        return false;
    }

    public bool TryTreat(BodyPart part, string itemId)
    {
        EnsureParts();
        PartState p = parts[(int)part];
        if (itemId == "bandage")
        {
            if (!p.cut) return false;
            p.cut = false;
            p.bleedAcc = 0f;
            return true;
        }
        if (itemId == "splint")
        {
            if (!p.fracture || p.splinted) return false;
            p.splinted = true;
            p.fractureLeft = YardTuning.Current.wounds.splintedFractureHealHours * 60f;
            return true;
        }
        return false;
    }

    public PartCondition ConditionOf(BodyPart part)
    {
        EnsureParts();
        PartState p = parts[(int)part];
        if (!p.Any) return PartCondition.Healthy;
        if ((p.fracture && !p.splinted) || p.Count >= 2) return PartCondition.Critical;
        return PartCondition.Hurt;
    }

    public bool HasInjury(BodyPart part) { EnsureParts(); return parts[(int)part].Any; }
    public bool HasCutOn(BodyPart part) { EnsureParts(); return parts[(int)part].cut; }
    public bool HasBruiseOn(BodyPart part) { EnsureParts(); return parts[(int)part].bruise; }
    public bool HasFractureOn(BodyPart part) { EnsureParts(); return parts[(int)part].fracture; }
    public bool HasUnsplintedFractureOn(BodyPart part) { EnsureParts(); PartState p = parts[(int)part]; return p.fracture && !p.splinted; }

    public Wound PrimaryWoundOn(BodyPart part)
    {
        EnsureParts();
        PartState p = parts[(int)part];
        if (p.fracture) return Wound.Fracture;
        if (p.cut) return Wound.Cut;
        return Wound.Bruise;
    }

    public int TotalInjuryCount()
    {
        EnsureParts();
        int total = 0;
        for (int i = 0; i < PartCount; i++) total += parts[i].Count;
        return total;
    }

    // ---- Body-part gameplay effects ----

    // Legs: slower walking; unsplinted fractures slow more and stack across both legs.
    public float SpeedMultiplier()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        float m = 1f;
        for (int i = (int)BodyPart.LeftLeg; i <= (int)BodyPart.RightLeg; i++)
        {
            PartState p = parts[i];
            if (p.fracture && !p.splinted) m *= 1f - w.fractureSlowPercent / 100f;
            else if (p.Any) m *= 1f - w.bruiseSlowPercent / 100f;
        }
        return Mathf.Clamp(m, Mathf.Clamp01(w.minSpeedPercent / 100f), 1f);
    }

    // A fractured leg cannot sprint until splinted.
    public bool CanRun()
    {
        EnsureParts();
        return !HasUnsplintedFractureOn(BodyPart.LeftLeg) && !HasUnsplintedFractureOn(BodyPart.RightLeg);
    }

    // Head: slower stamina regen. Torso fracture while overloaded also slows stamina regen.
    public float StaminaRegenMultiplier(bool overloaded = false)
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        float m = 1f;
        PartState head = parts[(int)BodyPart.Head];
        if (head.fracture && !head.splinted) m *= 1f - w.headFractureStaminaRegenPenaltyPercent / 100f;
        else if (head.Any) m *= 1f - w.headStaminaRegenPenaltyPercent / 100f;

        if (overloaded && HasUnsplintedFractureOn(BodyPart.Torso))
            m *= 1f - w.torsoFractureOverloadRegenPenaltyPercent / 100f;
        return Mathf.Clamp(m, 0.2f, 1f);
    }

    // Head fracture: dizziness sway while sprinting.
    public bool HasHeadFractureDizziness()
    {
        return HasUnsplintedFractureOn(BodyPart.Head);
    }

    // Torso: lower max stamina.
    public float StaminaMaxPenaltyFraction()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState torso = parts[(int)BodyPart.Torso];
        if (torso.fracture && !torso.splinted) return Mathf.Clamp01(w.torsoFractureMaxStaminaPenaltyPercent / 100f);
        if (torso.Any) return Mathf.Clamp01(w.torsoMaxStaminaPenaltyPercent / 100f);
        return 0f;
    }

    // Torso fracture: lower effective carry weight limit.
    public float CarryLimitMultiplier()
    {
        EnsureParts();
        if (!HasUnsplintedFractureOn(BodyPart.Torso)) return 1f;
        return Mathf.Clamp(1f - YardTuning.Current.wounds.torsoFractureCarryLimitPenaltyPercent / 100f, 0.4f, 1f);
    }

    // Right arm (weapon arm): slower swing.
    public float AttackSpeedMultiplier()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState arm = parts[(int)BodyPart.RightArm];
        if (arm.fracture && !arm.splinted) return Mathf.Clamp(1f - w.rightArmFractureSwingSlowPercent / 100f, 0.4f, 1f);
        if (arm.Any) return Mathf.Clamp(1f - w.rightArmSwingSlowPercent / 100f, 0.4f, 1f);
        return 1f;
    }

    // Right arm (weapon arm): less melee damage.
    public float AttackDamageMultiplier()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState arm = parts[(int)BodyPart.RightArm];
        if (arm.fracture && !arm.splinted) return Mathf.Clamp(1f - w.rightArmFractureDamagePenaltyPercent / 100f, 0.3f, 1f);
        if (arm.Any) return Mathf.Clamp(1f - w.rightArmDamagePenaltyPercent / 100f, 0.3f, 1f);
        return 1f;
    }

    // Left arm: worse blocking (higher stamina cost, lower damage reduction).
    public float BlockStaminaCostMultiplier()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState arm = parts[(int)BodyPart.LeftArm];
        if (arm.fracture && !arm.splinted) return 1f + Mathf.Max(0f, w.leftArmFractureBlockCostIncreasePercent) / 100f;
        if (arm.Any) return 1f + Mathf.Max(0f, w.leftArmBlockCostIncreasePercent) / 100f;
        return 1f;
    }

    public float BlockDamageReductionMultiplier()
    {
        EnsureParts();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        PartState arm = parts[(int)BodyPart.LeftArm];
        if (arm.fracture && !arm.splinted) return Mathf.Clamp(1f - w.leftArmFractureBlockReductionPenaltyPercent / 100f, 0.2f, 1f);
        if (arm.Any) return Mathf.Clamp(1f - w.leftArmBlockReductionPenaltyPercent / 100f, 0.2f, 1f);
        return 1f;
    }

    // Ready hook for two-handed tools when any items are flagged as two-handed.
    public bool HasFracturedArm()
    {
        return HasUnsplintedFractureOn(BodyPart.LeftArm) || HasUnsplintedFractureOn(BodyPart.RightArm);
    }

    public void ClearAll()
    {
        EnsureParts();
        for (int i = 0; i < PartCount; i++)
        {
            PartState p = parts[i];
            p.cut = p.bruise = p.fracture = p.splinted = false;
            p.bleedAcc = p.bruiseLeft = p.fractureLeft = 0f;
        }
    }

    // ---- Save / Load / Legacy Migration ----

    public void CaptureTo(YardSave.Slot slot)
    {
        if (slot == null) return;
        EnsureParts();
        slot.hasBodyInjuries = true;
        slot.bodyInjuries = new List<YardSave.BodyInjuryData>(PartCount);
        for (int i = 0; i < PartCount; i++)
        {
            PartState p = parts[i];
            if (!p.Any) continue;
            slot.bodyInjuries.Add(new YardSave.BodyInjuryData
            {
                part = i,
                cut = p.cut,
                bleedAcc = p.bleedAcc,
                bruise = p.bruise,
                bruiseLeft = p.bruiseLeft,
                fracture = p.fracture,
                splinted = p.splinted,
                fractureLeft = p.fractureLeft
            });
        }
    }

    public void RestoreFrom(YardSave.Slot slot)
    {
        ClearAll();
        if (slot == null) return;
        if (slot.hasBodyInjuries)
        {
            if (slot.bodyInjuries == null) return;
            for (int i = 0; i < slot.bodyInjuries.Count; i++)
            {
                YardSave.BodyInjuryData d = slot.bodyInjuries[i];
                if (d == null || d.part < 0 || d.part >= PartCount) continue;
                PartState p = parts[d.part];
                p.cut = d.cut;
                p.bleedAcc = Mathf.Max(0f, d.bleedAcc);
                p.bruise = d.bruise;
                p.bruiseLeft = Mathf.Max(0f, d.bruiseLeft);
                p.fracture = d.fracture;
                p.splinted = d.fracture && d.splinted;
                p.fractureLeft = p.splinted ? Mathf.Max(0f, d.fractureLeft) : 0f;
            }
            return;
        }

        // Migrate any legacy generic wounds sensibly: cut/bruise -> Torso, fracture -> RightLeg.
        if (slot.legacyCut || slot.legacyBruise || slot.legacyFracture)
        {
            MigrateLegacyWounds(slot.legacyCut, slot.legacyBruise, slot.legacyFracture,
                slot.legacySplinted, slot.legacyBruiseLeft, slot.legacyFractureLeft);
        }
    }

    public void MigrateLegacyWounds(bool cut, bool bruise, bool fracture, bool splinted, float bruiseLeft, float fractureLeft)
    {
        ClearAll();
        YardTuning.WoundsGroup w = YardTuning.Current.wounds;
        if (cut) parts[(int)BodyPart.Torso].cut = true;
        if (bruise)
        {
            parts[(int)BodyPart.Torso].bruise = true;
            parts[(int)BodyPart.Torso].bruiseLeft = bruiseLeft > 0f ? bruiseLeft : w.bruiseHealHours * 60f;
        }
        if (fracture)
        {
            parts[(int)BodyPart.RightLeg].fracture = true;
            parts[(int)BodyPart.RightLeg].splinted = splinted;
            parts[(int)BodyPart.RightLeg].fractureLeft = splinted
                ? (fractureLeft > 0f ? fractureLeft : w.splintedFractureHealHours * 60f)
                : 0f;
        }
    }

    // ---- Display / Tooltip Helpers ----

    public static string PartDisplayName(BodyPart part)
    {
        switch (part)
        {
            case BodyPart.Head: return "Head";
            case BodyPart.Torso: return "Torso";
            case BodyPart.LeftArm: return "Left Arm";
            case BodyPart.RightArm: return "Right Arm";
            case BodyPart.LeftLeg: return "Left Leg";
            case BodyPart.RightLeg: return "Right Leg";
            default: return part.ToString();
        }
    }

    public static string PartAssetKey(BodyPart part)
    {
        switch (part)
        {
            case BodyPart.Head: return "head";
            case BodyPart.Torso: return "torso";
            case BodyPart.LeftArm: return "left_arm";
            case BodyPart.RightArm: return "right_arm";
            case BodyPart.LeftLeg: return "left_leg";
            case BodyPart.RightLeg: return "right_leg";
            default: return "torso";
        }
    }

    public static string PartEffectNote(BodyPart part, bool unsplintedFracture)
    {
        switch (part)
        {
            case BodyPart.Head:
                return unsplintedFracture ? "Slower stamina regen; dizzy when sprinting" : "Slower stamina regen";
            case BodyPart.Torso:
                return unsplintedFracture ? "Lower max stamina; lower carry limit & slower heavy regen" : "Lower max stamina";
            case BodyPart.RightArm:
                return "Slower swing and less melee damage";
            case BodyPart.LeftArm:
                return "Worse blocking";
            case BodyPart.LeftLeg:
            case BodyPart.RightLeg:
                return unsplintedFracture ? "Slower walking; cannot sprint" : "Slower walking";
            default:
                return "";
        }
    }

    public string PartTooltip(BodyPart part)
    {
        EnsureParts();
        PartState p = parts[(int)part];
        string title = PartDisplayName(part);
        if (!p.Any) return title + ": Healthy";
        var lines = new List<string>();
        lines.Add(title + " (" + ConditionOf(part) + ")");
        if (p.cut) lines.Add("- Cut (bleeding — use bandage)");
        if (p.bruise) lines.Add("- Bruise (heals in " + HoursMinutes(p.bruiseLeft) + ")");
        if (p.fracture)
            lines.Add(p.splinted
                ? "- Fracture (splinted, heals in " + HoursMinutes(p.fractureLeft) + ")"
                : "- Fracture (use splint)");
        lines.Add(PartEffectNote(part, p.fracture && !p.splinted));
        return string.Join("\n", lines);
    }

    public string PartSummaryLine(BodyPart part)
    {
        EnsureParts();
        PartState p = parts[(int)part];
        if (!p.Any) return "";
        var items = new List<string>();
        if (p.cut) items.Add("Cut (bleeding)");
        if (p.bruise) items.Add("Bruise (" + HoursMinutes(p.bruiseLeft) + ")");
        if (p.fracture) items.Add(p.splinted ? "Splinted fracture (" + HoursMinutes(p.fractureLeft) + ")" : "Fracture (needs splint)");
        return PartDisplayName(part) + ": " + string.Join(", ", items);
    }

    static string HoursMinutes(float minutes)
    {
        int total = Mathf.Max(1, Mathf.CeilToInt(minutes));
        int h = total / 60;
        int m = total % 60;
        if (h > 0 && m > 0) return h + "h " + m + "m";
        if (h > 0) return h + "h";
        return m + "m";
    }

    // Backwards-compatible HUD helpers for legacy YardHud / status text.
    public string HudLine(Wound kind)
    {
        EnsureParts();
        var hitParts = new List<string>();
        float minTime = float.MaxValue;
        bool allSplinted = true;
        for (int i = 0; i < PartCount; i++)
        {
            PartState p = parts[i];
            if (kind == Wound.Cut && p.cut) hitParts.Add(PartDisplayName((BodyPart)i));
            else if (kind == Wound.Bruise && p.bruise)
            {
                hitParts.Add(PartDisplayName((BodyPart)i));
                if (p.bruiseLeft < minTime) minTime = p.bruiseLeft;
            }
            else if (kind == Wound.Fracture && p.fracture)
            {
                hitParts.Add(PartDisplayName((BodyPart)i));
                if (!p.splinted) allSplinted = false;
                else if (p.fractureLeft < minTime) minTime = p.fractureLeft;
            }
        }
        if (hitParts.Count == 0) return "";
        string where = string.Join(", ", hitParts);
        if (kind == Wound.Cut) return "Cut [" + where + "] (bleeding — bandage)";
        if (kind == Wound.Bruise) return "Bruise [" + where + "] (" + HoursMinutes(minTime) + ")";
        return allSplinted
            ? "Fracture [" + where + "] (splinted, " + HoursMinutes(minTime) + ")"
            : "Fracture [" + where + "] (needs splint)";
    }

    public string HudText()
    {
        string text = "";
        for (int i = 0; i < PartCount; i++)
        {
            string line = PartSummaryLine((BodyPart)i);
            if (line.Length > 0) text += line + "\n";
        }
        return text;
    }
}
