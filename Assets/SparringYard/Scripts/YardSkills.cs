using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum YardSkill
{
    Woodcutting,
    Mining,
    Combat,
    Cooking
}

// Level and XP for each skill. Lives for the current yard scene.
// Read input before the campfire and other windows so the skills panel can claim it.
[DefaultExecutionOrder(-30)]
public class YardSkills : MonoBehaviour
{
    public static readonly YardSkill[] All =
    {
        YardSkill.Woodcutting, YardSkill.Mining, YardSkill.Combat, YardSkill.Cooking
    };

    static YardSkills current;
    readonly int[] levels = new int[4];
    readonly int[] xp = new int[4];
    readonly Queue<string> messages = new Queue<string>();
    bool open;
    int changedFrame = -1;

    public static bool IsOpen { get { return current != null && current.open; } }
    // Also swallow input on the frame the panel closes.
    public static bool BlocksInput
    {
        get { return YardPauseMenu.BlocksInput || (current != null && (current.open || current.changedFrame == Time.frameCount)); }
    }

    static YardTuning.SkillsGroup T { get { return YardTuning.Current.skills; } }
    public static int MaxLevel { get { return Mathf.Max(0, T.maxLevel); } }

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
        Ensure();
    }

    static YardSkills Ensure()
    {
        if (current == null)
        {
            var go = new GameObject("YardSkills");
            current = go.AddComponent<YardSkills>();
        }
        return current;
    }

    void Awake()
    {
        current = this;
        int start = Mathf.Clamp(T.startingLevel, 0, MaxLevel);
        for (int i = 0; i < levels.Length; i++) levels[i] = start;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    public static string Name(YardSkill skill)
    {
        switch (skill)
        {
            case YardSkill.Woodcutting: return "Woodcutting";
            case YardSkill.Mining: return "Mining";
            case YardSkill.Combat: return "Combat";
            case YardSkill.Cooking: return "Cooking";
            default: return skill.ToString();
        }
    }

    static bool Valid(YardSkill skill)
    {
        return (int)skill >= 0 && (int)skill < All.Length;
    }

    public static void ApplyStartingLevels(int[] starting)
    {
        if (starting == null) return;
        YardSkills s = Ensure();
        for (int i = 0; i < s.levels.Length && i < starting.Length; i++)
        {
            s.levels[i] = Mathf.Clamp(starting[i], 0, MaxLevel);
            s.xp[i] = 0;
        }
    }

    public static void Export(out int[] outLevels, out int[] outXps)
    {
        YardSkills s = Ensure();
        outLevels = (int[])s.levels.Clone();
        outXps = (int[])s.xp.Clone();
    }

    public static void Import(int[] inLevels, int[] inXps)
    {
        YardSkills s = Ensure();
        for (int i = 0; i < s.levels.Length; i++)
        {
            s.levels[i] = (inLevels != null && i < inLevels.Length) ? Mathf.Clamp(inLevels[i], 0, MaxLevel) : 0;
            s.xp[i] = (inXps != null && i < inXps.Length) ? Mathf.Max(0, inXps[i]) : 0;
        }
    }

    public static int GetLevel(YardSkill skill)
    {
        if (!Valid(skill)) return 0;
        if (current == null) return Mathf.Clamp(T.startingLevel, 0, MaxLevel);
        return current.levels[(int)skill];
    }

    public static int GetXp(YardSkill skill)
    {
        if (!Valid(skill) || current == null) return 0;
        return current.xp[(int)skill];
    }

    public static int XpToNext(YardSkill skill)
    {
        long need = (long)Mathf.Max(1, T.xpForFirstLevel) * ((long)GetLevel(skill) + 1L);
        return (int)System.Math.Min((long)int.MaxValue, need);
    }

    public static void Gain(YardSkill skill)
    {
        AddXp(skill, T.xpPerAction);
    }

    public static void AddXp(YardSkill skill, int amount)
    {
        if (!Valid(skill) || amount <= 0) return;
        YardSkills s = Ensure();
        int i = (int)skill;
        if (s.levels[i] >= MaxLevel) return;
        int before = s.levels[i];
        int scaled = Mathf.Max(1, Mathf.RoundToInt(amount * YardCharacterData.SkillXpMultiplier()));
        long total = (long)s.xp[i] + scaled;
        while (s.levels[i] < MaxLevel)
        {
            int need = XpToNext(skill);
            if (total < need) break;
            total -= need;
            s.levels[i]++;
        }
        if (s.levels[i] >= MaxLevel) total = 0;
        s.xp[i] = (int)total;
        if (s.levels[i] > before)
            s.messages.Enqueue(Name(skill) + " reached level " + s.levels[i] + "!");
    }

    // 1 at level 0. Each level adds the tuning table's percentage.
    public static float Multiplier(YardSkill skill)
    {
        return 1f + GetLevel(skill) * Mathf.Max(0f, T.bonusPercentPerLevel) / 100f;
    }

    // Axe swings use woodcutting; pickaxe swings use mining.
    public static float ToolSpeed()
    {
        if (Multiplier(YardSkill.Woodcutting) == 1f && Multiplier(YardSkill.Mining) == 1f) return 1f;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return 1f;
        string id = pack.SelectedItemId();
        if (id == "axe") return Multiplier(YardSkill.Woodcutting);
        if (id == "pick") return Multiplier(YardSkill.Mining);
        return 1f;
    }

    // Shared check for recipes and future spells. A requirement of 0 means no requirement.
    public static bool Meets(YardSkill skill, int requiredLevel)
    {
        return requiredLevel <= 0 || GetLevel(skill) >= requiredLevel;
    }

    public static string Requirement(YardSkill skill, int requiredLevel)
    {
        return "Requires " + Name(skill) + " level " + requiredLevel;
    }

    public static bool TakeMessage(out string message)
    {
        message = null;
        if (current == null || current.messages.Count == 0) return false;
        message = current.messages.Dequeue();
        return true;
    }

    void Update()
    {
        if (YardPauseMenu.BlocksInput) return;
        if (!Input.GetKeyDown(KeyCode.K)) return;
        if (YardWorldMap.BlocksInput) return;
        if (open)
        {
            SetOpen(false);
            return;
        }
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player != null && !player.Alive) return;

        // Close the other windows first, returning any item held by the cursor.
        YardAct.Hide();
        YardCamp fire = YardCamp.Opened();
        if (fire != null) fire.Close();
        YardChest chest = YardChest.Relevant();
        if (chest != null && chest.IsOpen) chest.CloseFromKey();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
        SetOpen(true);
    }

    void SetOpen(bool value)
    {
        open = value;
        changedFrame = Time.frameCount;
    }
}
