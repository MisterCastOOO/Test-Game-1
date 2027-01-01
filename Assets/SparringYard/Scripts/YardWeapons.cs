using UnityEngine;
using UnityEngine.UI;

// Weapon types for the "Each weapon type attacks differently" card.
// The selected hotbar item decides the attack. Empty hands punch, and the pickaxe
// keeps the baseline swing. All numbers come from YardTuning (Weapons group).
public enum YardWeaponType
{
    Punch,
    Pickaxe,
    Sword,
    AxeMace,
    Dagger,
    Spear,
    Bow
}

public struct YardWeaponStats
{
    public YardWeaponType type;
    public string itemId;
    public int damage;
    public float attackSeconds;
    public float hitContactSeconds;
    // Circle hit area, in tiles. Ignored for the spear.
    public float hitRadiusTiles;
    public float hitAheadTiles;
    // Spear thrust, in tiles.
    public float spearReachTiles;
    public float spearHalfWidthTiles;
    public bool thrust;
    // True when an axe swing is aimed at a tree it can chop. Gathering keeps the baseline timing.
    public bool gathering;

    public bool IsWeaponSkill
    {
        get { return type == YardWeaponType.Sword || type == YardWeaponType.AxeMace || type == YardWeaponType.Dagger || type == YardWeaponType.Spear || type == YardWeaponType.Bow; }
    }
}

public static class YardWeapons
{
    public static bool IsAxe(string id)
    {
        // crudeAxe arrives with card/crude-tools; harmless to list it here.
        return id == "axe" || id == "crudeAxe";
    }

    public static YardWeaponType TypeOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return YardWeaponType.Punch;
        if (id == "sword") return YardWeaponType.Sword;
        if (IsAxe(id) || id == "mace") return YardWeaponType.AxeMace;
        if (id == "dagger") return YardWeaponType.Dagger;
        if (id == "spear") return YardWeaponType.Spear;
        if (id == "bow") return YardWeaponType.Bow;
        if (id == "pick" || id == "crudePick") return YardWeaponType.Pickaxe;
        return YardWeaponType.Punch;
    }

    static YardWeaponStats Baseline(YardWeaponType type, string id)
    {
        YardTuning.CombatGroup c = YardTuning.Current.combat;
        YardTuning.WeaponsGroup w = YardTuning.Current.weapons;
        return new YardWeaponStats
        {
            type = type,
            itemId = id,
            damage = c.swingDamage,
            attackSeconds = Mathf.Max(0.05f, c.attackSeconds),
            hitContactSeconds = c.hitContactSeconds,
            hitRadiusTiles = w.baselineHitRadiusTiles,
            hitAheadTiles = w.baselineHitAheadTiles
        };
    }

    // gathering: an axe swing aimed at a tree. It keeps the baseline attack length and hit time.
    public static YardWeaponStats StatsFor(string id, bool gathering)
    {
        YardTuning.WeaponsGroup w = YardTuning.Current.weapons;
        YardWeaponType type = TypeOf(id);
        YardWeaponStats s;
        switch (type)
        {
            case YardWeaponType.Sword:
                s = Baseline(type, id);
                s.damage = w.swordDamage;
                s.attackSeconds = Mathf.Max(0.05f, w.swordAttackSeconds);
                s.hitContactSeconds = w.swordHitContactSeconds;
                s.hitRadiusTiles = w.swordHitRadiusTiles;
                s.hitAheadTiles = w.swordHitAheadTiles;
                break;
            case YardWeaponType.AxeMace:
                if (gathering && IsAxe(id))
                {
                    s = Baseline(type, id);
                    s.gathering = true;
                    break;
                }
                s = Baseline(type, id);
                s.damage = w.axeMaceDamage;
                s.attackSeconds = Mathf.Max(0.05f, w.axeMaceAttackSeconds);
                s.hitContactSeconds = w.axeMaceHitContactSeconds;
                s.hitRadiusTiles = w.axeMaceHitRadiusTiles;
                s.hitAheadTiles = w.axeMaceHitAheadTiles;
                break;
            case YardWeaponType.Dagger:
                s = Baseline(type, id);
                s.damage = w.daggerDamage;
                s.attackSeconds = Mathf.Max(0.05f, w.daggerAttackSeconds);
                s.hitContactSeconds = w.daggerHitContactSeconds;
                s.hitRadiusTiles = w.daggerHitRadiusTiles;
                s.hitAheadTiles = w.daggerHitAheadTiles;
                break;
            case YardWeaponType.Spear:
                s = Baseline(type, id);
                s.damage = w.spearDamage;
                s.attackSeconds = Mathf.Max(0.05f, w.spearAttackSeconds);
                s.hitContactSeconds = w.spearHitContactSeconds;
                s.spearReachTiles = w.spearReachTiles;
                s.spearHalfWidthTiles = w.spearHalfWidthTiles;
                s.thrust = true;
                break;
            case YardWeaponType.Bow:
                s = Baseline(type, id);
                s.damage = YardTuning.Current.bow.bowDamage;
                s.attackSeconds = Mathf.Max(0.05f, YardTuning.Current.bow.bowShotSeconds);
                s.hitContactSeconds = YardTuning.Current.bow.bowReleaseSeconds;
                break;
            default:
                s = Baseline(type, id);
                break;
        }
        s.hitContactSeconds = Mathf.Clamp(s.hitContactSeconds, 0f, s.attackSeconds);
        return s;
    }

    public static string SelectedId()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        return pack != null ? pack.ActiveWeaponId() : null;
    }
}

// Weapon skills: Dagger, Sword, Axe and mace, Spear, Bow. Kept apart from the general
// Combat skill (card/skill-xp), which punches keep using.
// Only a hit on a living enemy or animal gives XP, once per swing. The practice dummy,
// misses and gathering give none. Levels raise that weapon type's damage.
public class YardWeaponSkills : MonoBehaviour
{
    public static readonly YardWeaponType[] All =
    {
        YardWeaponType.Dagger, YardWeaponType.Sword, YardWeaponType.AxeMace, YardWeaponType.Spear, YardWeaponType.Bow
    };

    static YardWeaponSkills current;
    readonly int[] level = new int[All.Length];
    readonly int[] xp = new int[All.Length];
    string message;
    float messageUntil;

    static YardTuning.WeaponsGroup T { get { return YardTuning.Current.weapons; } }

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
        Ensure();
    }

    public static YardWeaponSkills Ensure()
    {
        if (current != null) return current;
        current = Object.FindObjectOfType<YardWeaponSkills>();
        if (current == null) current = new GameObject("YardWeaponSkills").AddComponent<YardWeaponSkills>();
        return current;
    }

    void Awake()
    {
        if (current == null) current = this;
        int start = Mathf.Clamp(T.weaponSkillStartLevel, 0, MaxLevel);
        for (int i = 0; i < level.Length; i++) level[i] = start;
    }

    static int Index(YardWeaponType type)
    {
        for (int i = 0; i < All.Length; i++) if (All[i] == type) return i;
        return -1;
    }

    public static int MaxLevel { get { return Mathf.Max(0, T.weaponSkillMaxLevel); } }

    public static string Name(YardWeaponType type)
    {
        switch (type)
        {
            case YardWeaponType.Dagger: return "Dagger";
            case YardWeaponType.Sword: return "Sword";
            case YardWeaponType.AxeMace: return "Axe and mace";
            case YardWeaponType.Spear: return "Spear";
            case YardWeaponType.Bow: return "Bow";
        }
        return "";
    }

    public static int GetLevel(YardWeaponType type)
    {
        int i = Index(type);
        return i < 0 ? 0 : Ensure().level[i];
    }

    public static int GetXp(YardWeaponType type)
    {
        int i = Index(type);
        return i < 0 ? 0 : Ensure().xp[i];
    }

    // XP needed to go from this level to the next.
    public static int XpToNext(YardWeaponType type)
    {
        int lvl = GetLevel(type);
        return Mathf.Max(1, T.weaponSkillXpForFirstLevel) * (lvl + 1);
    }

    public static float Multiplier(YardWeaponType type)
    {
        if (Index(type) < 0) return 1f;
        return 1f + GetLevel(type) * T.weaponSkillDamagePercentPerLevel / 100f;
    }

    public static int DamageWithSkill(YardWeaponStats s)
    {
        if (!s.IsWeaponSkill) return s.damage;
        float m = Multiplier(s.type);
        return m == 1f ? s.damage : Mathf.RoundToInt(s.damage * m);
    }

    // One successful hit on a living enemy or animal, once per swing.
    public static void AwardHit(YardWeaponType type)
    {
        int i = Index(type);
        if (i < 0) return;
        Ensure().AddXp(i, Mathf.Max(0, T.weaponSkillXpPerHit));
    }

    public static void AwardKill(YardWeaponType type, int amount)
    {
        int i = Index(type);
        if (i < 0 || amount <= 0) return;
        Ensure().AddXp(i, amount);
    }

    void AddXp(int i, int amount)
    {
        if (level[i] >= MaxLevel) return;
        xp[i] += amount;
        bool up = false;
        while (level[i] < MaxLevel && xp[i] >= Mathf.Max(1, T.weaponSkillXpForFirstLevel) * (level[i] + 1))
        {
            xp[i] -= Mathf.Max(1, T.weaponSkillXpForFirstLevel) * (level[i] + 1);
            level[i]++;
            up = true;
        }
        if (level[i] >= MaxLevel) xp[i] = 0;
        if (up)
        {
            message = Name(All[i]) + " skill reached level " + level[i] + "!";
            messageUntil = Time.unscaledTime + Mathf.Max(0.1f, T.weaponSkillMessageSeconds);
        }
    }

    // Save support for when this branch is combined with card/continue-save.
    public static void Export(out int[] levels, out int[] xps)
    {
        YardWeaponSkills s = Ensure();
        levels = (int[])s.level.Clone();
        xps = (int[])s.xp.Clone();
    }

    static bool combatMigrated;

    // Copy any existing general Combat XP into each weapon skill once (when no weapon skills were saved yet).
    public static void MigrateFromCombatOnce()
    {
        if (combatMigrated) return;
        combatMigrated = true;
        int combatLvl = YardSkills.GetLevel(YardSkill.Combat);
        int combatXp = YardSkills.GetXp(YardSkill.Combat);
        if (combatLvl <= 0 && combatXp <= 0) return;
        YardWeaponSkills s = Ensure();
        for (int i = 0; i < s.level.Length; i++)
        {
            if (s.level[i] == 0 && s.xp[i] == 0)
            {
                s.level[i] = Mathf.Clamp(combatLvl, 0, MaxLevel);
                s.xp[i] = Mathf.Max(0, combatXp);
            }
        }
    }

    public static void Import(int[] levels, int[] xps)
    {
        YardWeaponSkills s = Ensure();
        for (int i = 0; i < s.level.Length; i++)
        {
            if (levels != null && i < levels.Length) s.level[i] = Mathf.Clamp(levels[i], 0, MaxLevel);
            if (xps != null && i < xps.Length) s.xp[i] = Mathf.Max(0, xps[i]);
        }
    }

    // Level-up message at the top of the screen, drawn with the same UI text as the pack.
    UnityEngine.UI.Text banner;

    void LateUpdate()
    {
        bool show = !string.IsNullOrEmpty(message) && Time.unscaledTime <= messageUntil;
        if (!show)
        {
            if (banner != null && banner.gameObject.activeSelf) banner.gameObject.SetActive(false);
            return;
        }
        if (banner == null) BuildBanner();
        if (banner == null) return;
        banner.text = message;
        if (!banner.gameObject.activeSelf) banner.gameObject.SetActive(true);
    }

    void BuildBanner()
    {
        var canvasGo = new GameObject("WeaponSkillCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var go = new GameObject("LevelUp");
        go.transform.SetParent(canvasGo.transform, false);
        banner = go.AddComponent<UnityEngine.UI.Text>();
        banner.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (banner.font == null) banner.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        banner.fontSize = 30;
        banner.alignment = TextAnchor.MiddleCenter;
        banner.color = new Color(1f, 0.92f, 0.6f);
        banner.raycastTarget = false;
        banner.horizontalOverflow = HorizontalWrapMode.Overflow;
        var rt = banner.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -120f);
        rt.sizeDelta = new Vector2(900f, 44f);
    }
}
